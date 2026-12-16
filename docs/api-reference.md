# API Reference

All public traffic enters through the gateway (`http://localhost:3000`).
JSON is `snake_case` in both directions. Errors are RFC 7807 `ProblemDetails`
(`type`, `title`, `status`, `detail`, plus `errors` on validation failures).

**Auth columns.** `Public` = no token (gateway applies the auth-IP tier).
`User` = any valid JWT (`authenticated` policy; direct service calls use the
same JWT). `Admin` = JWT with `role=admin`. `Internal` = `X-Internal-Api-Key`
only, **not routed by the gateway** — calling them via `:3000` returns 404.

**Rate tiers (gateway).** `auth` 30/min/IP on `/api/auth/*`, `user` 100/min,
`admin` 500/min, `public` 100/min/IP elsewhere. Every response carries
`X-RateLimit-Limit/Remaining/Reset`; `429` adds `Retry-After`.
`X-Request-Id` is echoed when supplied, generated otherwise.

## Gateway plane

| Method & path | Auth | Tier | Notes |
|---|---|---|---|
| `GET /health` | Public | public | `{gateway, services:{auth,user,product,cart,order,payment,notification,search,media}}` |
| `GET /ready` | Public | public | Readiness of the gateway itself |
| `GET /metrics` | Public | public | prometheus-net exposition |
| Admin fan-out `GET /api/admin/users` etc. | Admin | admin | Routed to owning service (below) |

## AuthService (`/api/auth`)

| Method & path | Auth | Tier | Request → Response (snake_case) |
|---|---|---|---|
| `POST /api/auth/register` | Public | auth | `{email, password, full_name}` → `201 {user_id, email, status:"pending"}` |
| `POST /api/auth/verify-otp` | Public | auth | `{email, code}` → `200` activates account |
| `POST /api/auth/resend-otp` | Public | auth | `{email}` → `200` (uniform, anti-enumeration) |
| `POST /api/auth/login` | Public | auth | `{email, password}` → `200 {access_token, refresh_token, token_type, expires_in}` |
| `POST /api/auth/refresh` | Public | auth | `{refresh_token}` → `200` rotated pair; reuse ⇒ family revoked |
| `POST /api/auth/logout` | Public | auth | `{refresh_token}` → `204` |
| `POST /api/auth/logout-all` | User | user | → `204` all sessions revoked |
| `POST /api/auth/forgot-password` | Public | auth | `{email}` → `200` uniform |
| `POST /api/auth/reset-password` | Public | auth | `{token, new_password}` → `200`, all sessions revoked |
| `POST /api/internal/auth/users/{userId}/revoke-tokens` | Internal | — | `200` on ban/suspend (UserService) |

## UserService (`/api/users`, `/api/admin/users`)

| Method & path | Auth | Notes |
|---|---|---|
| `GET /api/users/me` · `PUT /api/users/me` | User | Own profile |
| `POST /api/users/me/addresses` · `PUT …/{addressId}` · `DELETE …/{addressId}` | User | Own addresses only; foreign/`404` otherwise |
| `GET /api/users/me/notification-settings` · `PUT …` | User | NotificationService; gateway-pinned before `/api/users/*` |
| `GET /api/admin/users?page&per_page&search&status` | Admin | Paged list |
| `PUT /api/admin/users/{userId}/status` `{status}` | Admin | `active/suspended/banned`; audit-logged |
| `GET /api/internal/users/{userId}/addresses/{addressId}` | Internal | OrderService checkout read |

## ProductService (`/api/products`, `/api/categories`, `/api/admin/*`)

| Method & path | Auth | Notes |
|---|---|---|
| `GET /api/categories` | Public | Category tree |
| `GET /api/products?page&per_page&category&search&sort` | Public | Published only |
| `GET /api/products/{slug}` | Public | Detail incl. variants/images |
| `POST /api/admin/categories` · `PUT …/{id}` · `DELETE …/{id}` | Admin | `409` on duplicate slug |
| `POST /api/admin/products` | Admin | Draft; `{name, description, price, category_id, variants[], images[], tags[]}` |
| `PUT /api/admin/products/{id}` | Admin | Emits `ProductUpdated` when active |
| `POST /api/admin/products/{id}/publish` | Admin | `Draft → Active`, emits `ProductCreated` |
| `DELETE /api/admin/products/{id}` | Admin | Soft-delete, emits `ProductDeleted` |
| `POST /api/internal/products/stock/reserve` | Internal | `{order_id, items[{variant_id, quantity}]}` → `{reservation_id, …}` or `StockReservationFailed` |
| `POST /api/internal/products/stock/release` · `…/commit` | Internal | `{order_id, reservation_id[, reason]}` |
| `POST /api/internal/products/stock/restock` | Internal | Refund path returns committed units |
| `GET /api/internal/products/variants?ids=…` | Internal | Price/stock snapshots for cart/orders |

## CartService (`/api/cart`)

| Method & path | Auth | Notes |
|---|---|---|
| `GET /api/cart` | User | Lines with price snapshots; empty ⇒ `200 []` |
| `POST /api/cart/items` `{variant_id, quantity}` | User | Validates against ProductService |
| `PUT /api/cart/items/{variantId}` `{quantity}` | User | `0` removes the line |
| `DELETE /api/cart/items/{variantId}` · `DELETE /api/cart` | User | Line / whole cart |
| `GET /api/internal/carts/{userId}` | Internal | OrderService checkout read |

## OrderService (`/api/orders`, `/api/admin/orders`)

| Method & path | Auth | Notes |
|---|---|---|
| `POST /api/orders` `{address_id, coupon_code?}` + `Idempotency-Key` | User | `201` order + `client_secret` when payment required; replay on same key+payload, `409` on key reuse with different payload |
| `GET /api/orders?page&per_page&status` | User | Own orders |
| `GET /api/orders/{orderId}` | User | Own order or `404` |
| `GET /api/admin/orders?page&per_page&status&search` | Admin | All orders |
| `PUT /api/admin/orders/{orderId}/status` `{status, tracking_number?, carrier?, reason?}` | Admin | State-machine checked (`422` on illegal transition) |

## PaymentService (`/api/payments`)

| Method & path | Auth | Notes |
|---|---|---|
| `POST /api/payments/initiate` `{order_id, amount, currency, user_id}` | Internal | Creates Stripe PaymentIntent → `{payment_id, client_secret, status}` |
| `POST /api/payments/refund` `{order_id, amount?, reason?}` | Internal | Full when amount omitted |
| `POST /api/payments/webhook` (raw body + `Stripe-Signature`) | Public★ | ★Only payment route the gateway exposes; HMAC-verified, deduped. Events: `payment_intent.succeeded`, `payment_intent.payment_failed`, `charge.refunded` |

## NotificationService (`/api/users/me/notification-settings`)

| Method & path | Auth | Notes |
|---|---|---|
| `GET /api/users/me/notification-settings` | User | Defaults returned when unconfigured |
| `PUT /api/users/me/notification-settings` `{email_order_updates, email_promotions, sms_alerts, recipient_email}` | User | Gates FR-7 delivery |

## SearchService (`/api/search`, `/api/admin/search`)

| Method & path | Auth | Notes |
|---|---|---|
| `GET /api/search?q&category&page&per_page&sort&min_price&max_price` | Public | `sort ∈ relevance, price_asc, price_desc, newest, rating` |
| `GET /api/search/suggest?q=…` | Public | Prefix suggestions |
| `POST /api/admin/search/reindex` | Admin | Rebuild index from ProductService |

## MediaService (`/api/media`)

| Method & path | Auth | Notes |
|---|---|---|
| `POST /api/media/upload` (multipart `file`, `alt_text?`) | Admin | Magic-byte + size validated; → `{key, url, renditions:{thumbnail_300, large_800}}`, `413` oversize, `415/400` invalid type |
| `GET /api/media/signed-url?key=…&expiry_minutes=…` | User | Short-lived presigned MinIO URL |
| `GET /api/media/{**key}` | Public | Original/rendition bytes |

## Status-code catalogue

| Code | Meaning here |
|---|---|
| `400` | Validation failures (`errors` dictionary), malformed JSON, bad webhook signature |
| `401` | Missing/expired/invalid JWT, bad refresh token, expired/reused OTP or reset token |
| `403` | Authenticated but not admin; missing/wrong `X-Internal-Api-Key` |
| `404` | Entity absent or not owned by caller (existence is not leaked); any `/api/internal/*` or payment-initiate/refund via gateway |
| `409` | Duplicate slug, `Idempotency-Key` reuse with different payload, duplicate webhook already processed (acknowledged) |
| `413` | Media upload exceeds `Media__MaxUploadBytes` |
| `422` | Business-rule violations: illegal order transition, insufficient stock, locked account, inactive product |
| `429` | Gateway rate tier exceeded (`Retry-After`, `X-RateLimit-*`) |
| `502` | Gateway received a 5xx from a downstream service |
| `503` | Downstream unavailable/circuit open (Polly), payment initiation unavailable (saga compensates) |
