# Requirements

## Functional requirements

### FR-1 — Authentication & identity lifecycle (AuthService, `AuthDb`)

- FR-1.1 Register with email/password/full name creates a `Pending` identity
  and publishes `UserRegistered` + `OtpRequested`.
- FR-1.2 Email OTP verification (`verify-otp`, `resend-otp`) activates the
  account; OTP codes are stored hashed with expiry and attempt counting.
- FR-1.3 Login verifies a BCrypt (cost 12) password hash, issues a 15-minute
  JWT access token plus a rotating refresh token (7 days, SHA-256 hashed at
  rest, grouped in a reuse-detecting token *family*).
- FR-1.4 Five failed logins lock the account (`LockoutUntil`); every attempt
  is recorded in `login_attempts`.
- FR-1.5 Refresh rotates the token; replaying a revoked token revokes the
  whole family (`RevokedReason = reuse_detected`).
- FR-1.6 `logout` revokes the presented refresh token; `logout-all` revokes
  every session; the internal `revoke-tokens` endpoint lets UserService force
  revocation on ban/suspend.
- FR-1.7 Forgot/reset password issues a single-use, hashed, expiring token
  delivered by `PasswordResetRequested` event.

### FR-2 — User profiles & addresses (UserService, `UserDb`)

- FR-2.1 Authenticated users read/update their profile (`GET/PUT /api/users/me`).
- FR-2.2 Users CRUD their own addresses (`init`, update, delete) with at most
  one default; another user's address is never exposed (404).
- FR-2.3 Profiles are materialised from `UserRegistered` events and kept in
  sync by `UserStatusChanged`; a Redis profile cache (`user:profile:{id}`).
- FR-2.4 Admins list users and change status (`admin` role only); status
  changes are audit-logged and fan out token revocation.

### FR-3 — Catalog & inventory (ProductService, `ProductDb`)

- FR-3.1 Anyone may browse categories and published products (list + by slug);
  drafts/deleted products are invisible publicly.
- FR-3.2 Admins CRUD categories and products/variants/images, and publish
  (`Draft → Active`) which emits `ProductCreated`/`ProductUpdated`.
- FR-3.3 Stock is reserved atomically per order (`ReserveStock` →
  `StockReservation` + items, 15-minute expiry); `ReleaseStock` frees it,
  `CommitStock` consumes it, internal `stock/restock` returns it on refunds.
- FR-3.4 Variant stock is never negative; insufficient stock fails the whole
  reservation with `StockReservationFailed`.

### FR-4 — Cart (CartService, Redis)

- FR-4.1 Authenticated users get/update their cart (`cart:{user_id}` Redis
  hash, sliding 7-day TTL, price snapshots per variant line).
- FR-4.2 Adding/updating lines validates variant existence/price against
  ProductService via a Polly-resilient typed `HttpClient`.
- FR-4.3 Checkout reads the cart through the internal API
  (`X-Internal-Api-Key`) and clears it on `CartCleared` events.

### FR-5 — Orders & checkout saga (OrderService, `OrderDb`)

- FR-5.1 `POST /api/orders` is idempotent (`Idempotency-Key` header):
  same key + same payload replays the stored response; same key + different
  payload is `409`.
- FR-5.2 Checkout reads cart + shipping address internally, prices from
  ProductService snapshots, and reserves stock before creating the order.
- FR-5.3 An `OrderSagaState` (`AwaitingPayment`, 15-minute expiry) drives
  compensation: payment failure/timeout releases stock and cancels the order;
  a `CheckoutTimeoutSweeper` expires abandoned checkouts.
- FR-5.4 Order lifecycle follows `OrderStateMachine`
  (`PendingPayment → Paid → Shipped → Delivered`, `Cancelled`, `Disputed`);
  every transition appends `OrderStatusHistory`.
- FR-5.5 Admins update status/tracking; paid cancellations trigger refund +
  restock flows.

### FR-6 — Payments (PaymentService, `PaymentDb`)

- FR-6.1 Payment initiation (internal only) creates a Stripe `PaymentIntent`
  and a `Pending` payment row; card data is never stored.
- FR-6.2 Only the gateway-public `POST /api/payments/webhook` accepts Stripe
  calls; signatures are verified (`Stripe-Signature`) before processing.
- FR-6.3 Webhook event ids are deduplicated (`stripe_webhook_events` unique);
  `payment_intent.succeeded` → `PaymentSucceeded` + order `Paid`;
  `.payment_failed` → `PaymentFailed` + saga compensation.
- FR-6.4 Full/partial refunds are initiated internally; `charge.refunded`
  confirms via `PaymentRefunded` and restocks committed stock.

### FR-7 — Notifications (NotificationService, `NotificationDb`)

- FR-7.1 Subscribes to order/product/user events and sends transactional +
  promotional email over SMTP (MailKit), recording every attempt in
  `notification_logs` with `Pending/Sent/Failed/Skipped` status.
- FR-7.2 Per-user preferences (`notification_preferences`) gate order updates
  and promotions; updated via `GET/PUT /api/users/me/notification-settings`
  (routed by the gateway ahead of `/api/users/*`).
- FR-7.3 Sending is idempotent per `EventId + NotificationType + Recipient`.

### FR-8 — Search (SearchService, Elasticsearch)

- FR-8.1 Public `GET /api/search` (full-text, category/price filters, sorting)
  and `GET /api/search/suggest` over the `products` index alias.
- FR-8.2 Consumes `ProductCreated/Updated/Deleted` into a versioned index
  (`products_v1`, aliased as `products`); out-of-order events are dropped by
  document version.
- FR-8.3 Admin `POST /api/admin/search/reindex` rebuilds from ProductService.

### FR-9 — Media (MediaService, MinIO)

- FR-9.1 Admins upload images (`POST /api/media/upload`, multipart) to the
  `products` bucket; validation is by content-type **and magic bytes**, with
  a size ceiling (`413` beyond it).
- FR-9.2 Uploads are normalised to 300×300 and 800×800 WebP renditions
  (SkiaSharp) alongside the original.
- FR-9.3 Authenticated users obtain short-lived signed URLs
  (`GET /api/media/signed-url`); public reads are served by key.

### FR-10 — API gateway (ApiGateway, YARP)

- FR-10.1 One public entrypoint (`:3000` → `:8080`): code-defined YARP routes,
  `authenticated` and `admin` policies, admin fan-out per owning service.
- FR-10.2 JWTs are validated at the edge; untrusted `X-User-*` headers are
  stripped and re-minted only from validated claims.
- FR-10.3 Only `POST /api/payments/webhook` is public under `/api/payments`;
  `/api/payments/initiate|refund` and all `/api/internal/*` are never routed.
- FR-10.4 Sliding-window rate limits from Redis with `X-RateLimit-*` +
  `Retry-After`: auth 30/min per IP, user 100/min, admin 500/min.
- FR-10.5 `X-Request-Id` is generated or propagated end-to-end; downstream
  5xx responses are normalised to `502`.
- FR-10.6 `/health` aggregates every downstream `/health` into
  `{gateway, services}`; `/ready` is the liveness probe; `/metrics` exposes
  prometheus-net output.

## Non-functional requirements

| Area | Requirement |
|---|---|
| Security | JWT (HS256, `Jwt__Secret` ≥ 32 chars, issuer `ecommerce-auth`, audience `ecommerce-api`); BCrypt cost-12 passwords; refresh/OTP/reset tokens hashed at rest; RBAC via `role` claim (`admin`); internal routes protected by `X-Internal-Api-Key` (`InternalApi__Key`); gateway strips spoofable identity headers; Stripe calls HMAC-verified; secrets via `Section__Key` env vars in deploys |
| Rate limiting | Edge sliding window above; auth additionally rate-limited in AuthService (`RateLimiting__AuthPermitLimit`) |
| Consistency | EF Core transactional outbox (`Messaging__UseOutbox=true`) for every published event; saga compensation for checkout; idempotency keys on order creation; webhook dedupe; stock reservations atomic per order |
| Caching | Redis: carts (7d sliding), user profiles, product catalog versioning, gateway rate-limit windows; search reads from Elasticsearch projections, never SQL |
| Resilience | Polly retry + circuit breaker on typed inter-service `HttpClient`s (e.g. Cart→Product, Order→Cart/Payment); MassTransit exponential retry with kebab-case endpoints |
| Observability | Every service: `/health` (self), `/ready`, `/metrics` (prometheus-net: `http_requests_received_total`, `http_request_duration_seconds_*`, `process_*`, gateway `gateway_rate_limit_rejected_total`); Serilog structured logs with `X-Request-Id` |
| API style | All JSON `snake_case`; errors are RFC 7807 `ProblemDetails`; statuses used: 400 validation, 401 unauthenticated, 403 forbidden/bad internal key, 404 not found, 409 conflict/idempotency mismatch, 413 payload too large, 422 business-rule violation, 429 rate limited, 502 downstream 5xx at gateway, 503 downstream unavailable |
| Data | One SQL database per service (`AuthDb`…`NotificationDb`); Guid keys; snake_case table/column names; enum statuses stored as strings; `DateTimeOffset` UTC timestamps |
