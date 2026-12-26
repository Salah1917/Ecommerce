# Architecture

## Service boundaries

Each service owns its data exclusively — no cross-service SQL joins, no shared
tables. Others interact only via HTTP APIs or integration events.

| Service | Boundary | Store |
|---|---|---|
| ApiGateway | Edge: routing, JWT, rate limit, CORS, health aggregation | Redis (rate windows) |
| AuthService | Identities, credentials, tokens, OTP, lockout | `AuthDb` |
| UserService | Profiles, addresses, admin status, audit | `UserDb` + Redis profile cache |
| ProductService | Catalog, variants, stock reservations | `ProductDb` + Redis cache |
| CartService | Per-user carts with price snapshots | Redis only |
| OrderService | Checkout saga, orders, idempotency | `OrderDb` |
| PaymentService | Stripe intents/webhooks/refunds | `PaymentDb` |
| NotificationService | Email delivery + preferences | `NotificationDb` + SMTP/MailHog |
| SearchService | Read-optimised product index | Elasticsearch (`products` alias) |
| MediaService | Upload validation, renditions, signed URLs | MinIO (`products` bucket) |

## Synchronous HTTP (internal)

Service-to-service calls use `X-Internal-Api-Key` (scheme `InternalApiKey`,
policy `InternalService`) and are **never routed by the gateway**:

- Order → Cart `GET /api/internal/carts/{userId}`; Order → User
  `GET /api/internal/users/{userId}/addresses/{addressId}`
- Order → Product `POST /api/internal/products/stock/reserve|release|commit|restock`,
  `GET /api/internal/products/variants`
- Order → Payment `POST /api/payments/initiate|refund` (internal policy)
- User → Auth `POST /api/internal/auth/users/{userId}/revoke-tokens`
- Cart → Product (catalog reads for price validation)

## Asynchronous events (MassTransit + EF outbox)

Every service registers MassTransit over RabbitMQ with the EF Core outbox
(`Messaging__UseOutbox=true`): events are written in the same transaction as
the owning aggregate, then dispatched — at-least-once, effectively-once for
consumers that dedupe.

| Event | Publisher → Consumers | Purpose |
|---|---|---|
| `UserRegistered`, `OtpRequested`, `PasswordResetRequested` | Auth → User, Notification | Provision profile; deliver OTP/reset email |
| `UserStatusChanged` | User → Auth, Notification | Revoke tokens; notify user |
| `ProductCreated/Updated/Deleted`, `ProductOutOfStock` | Product → Search, Notification | Indexing; low-stock alerts |
| `StockReserved`, `StockReservationFailed` | Product → Order | Saga outcome |
| `OrderCreated` (+ `CartCleared` fork) | Order → Notification, Cart | Confirmation email; drop cart |
| `OrderPaid/Shipped/Delivered/Cancelled` | Order → Notification | Lifecycle emails |
| `PaymentSucceeded/Failed/Refunded` | Payment → Order, Notification | Saga completion/compensation; emails |

Stock commands (`ReserveStock`, `ReleaseStock`, `CommitStock`) travel the same
bus contract surface (`Ecommerce.Contracts.Commands`).

## Caching & rate limiting

- **Cart**: Redis hash `cart:{user_id}`, JSON line per variant field,
  sliding 7-day TTL refreshed on write.
- **Profile**: `user:profile:{id:N}`, invalidated on profile/status change.
- **Catalog**: versioned keys bumped on publish/update/delete (no stale lists).
- **Gateway rate windows**: Redis sorted sets `rl:auth:{ip}`, `rl:user:{id}`,
  `rl:admin:{id}`, `rl:ip:{ip}` — 60s sliding windows, Lua-evaluated; an
  in-memory store is used only in `Testing`/no-Redis fallback.

## Request pipeline (gateway)

CORS preflight → `X-Request-Id` assign/propagate → Redis rate limit
(`429` + `Retry-After`) → JWT policy (`401`/`403`) → strip client `X-User-*`,
mint trusted `X-User-Id`/`X-User-Role` → YARP route (admin fan-out by owner;
`/api/users/me/notification-settings` pinned before `/api/users/*`) →
downstream 5xx normalised to `502` with `ProblemDetails`. See
[02-activity-and-flow-diagrams.md](diagrams/02-activity-and-flow-diagrams.md).

## DevOps Hand-off Guide

> Reference for whoever owns Compose/CI/monitoring. The baseline stack lives in
> `docker-compose.yml`, `docker-compose.monitoring.yml`, and
> `docker-compose.prod.yml`; monitoring configs are under `monitoring/`; the
> table below is the contract those files satisfy.

**Images & ports.** Every service container listens on `8080`. Gateway is the
only edge entry: host `3000 → 8080`. Direct-debug host ports: auth 5001,
user 5002, product 5003, order 5004, payment 5005, cart 5006, search 5007,
media 5008 (all `→ 8080`); notification stays internal-only with no published
host port. Infra: SQL Server `1434 → 1433`, Redis `6379`,
RabbitMQ `5672` + UI `15672`, Elasticsearch `9200`, MinIO `9000` + console
`9001`, MailHog `1025`/`8025`.

**Databases.** Create before first boot: `AuthDb`, `UserDb`, `ProductDb`,
`OrderDb`, `PaymentDb`, `NotificationDb` (`scripts/init-databases.sql`).
Services do **not** auto-migrate — run `scripts/migrate-databases.sh` (or an
equivalent one-shot `dotnet ef database update` per service) after creation.
Elasticsearch: index `products_v1` aliased `products`. MinIO buckets created
by MediaService on boot (`products`, `avatars`, `banners`).

**Required environment variables** (`Section__Key` naming). Shared:
`ConnectionStrings__DefaultConnection` (per-service database),
`Jwt__Secret` (≥32 chars, identical everywhere incl. gateway),
`Jwt__Issuer=ecommerce-auth`, `Jwt__Audience=ecommerce-api`,
`InternalApi__Key` (identical on internal callers/callees),
`RabbitMq__Host/Port/VirtualHost/Username/Password`, `Redis__Url`,
`Messaging__UseOutbox=true`. Gateway adds `Services__Auth|User|Product|Cart|Order|Payment|Notification|Search|Media`
(base URLs), `RateLimiting__AuthPerMinute=30`, `RateLimiting__UserPerMinute=100`,
`RateLimiting__AdminPerMinute=500`, `Cors__AllowedOrigins__0…`.
Payment adds `Stripe__SecretKey` and `Stripe__WebhookSecret`. Notification adds
`Smtp__Host/Port/Username/Password/From/FromName/UseSsl/OpsRecipient`.
Search adds `Elasticsearch__Url` and `Elasticsearch__ProductsIndex`. Media adds
`Minio__Endpoint/AccessKey/SecretKey/ProductsBucket/AvatarsBucket/BannersBucket`
and `Media__MaxUploadBytes`.

**Health & readiness.** Every service exposes `GET /health` (self),
`GET /ready` (dependencies), `GET /metrics` on `:8080`. The gateway's
`/health` aggregates all nine downstreams. Compose healthchecks poll `/health`
on the nine services and `/ready` on the gateway; startup order: infra
(healthy) → `db-init`/migrations → services → gateway. **Scraping**: Prometheus
targets each service + gateway at `:8080`
with a `service` label; metric names are the prometheus-net defaults
(`http_requests_received_total{code,method}`, `http_request_duration_seconds_bucket`,
`process_working_set_bytes`, `process_cpu_seconds_total`, gateway
`gateway_rate_limit_rejected_total{tier}`).
