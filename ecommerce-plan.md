# E-Commerce Platform — Backend User Stories & Acceptance Criteria

> **Stack:** ASP.NET Core + Node.js &nbsp;|&nbsp; **Architecture:** Microservices &nbsp;|&nbsp; **Timeline:** 3 Weeks &nbsp;|&nbsp; **Team:** 2 Developers

---

## Team Split

| Developer | Owns | Services |
|-----------|------|----------|
| **You** | ASP.NET Core | Auth, User, Product/Catalog, Order, Payment, Notification, Search, Media |
| **Friend** | Node.js | API Gateway, Cart |
| **Friend** | DevOps | Dockerfiles, docker-compose, CI/CD, Kubernetes, Prometheus/Grafana |

---

## 📦 Epic 1: Auth Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Database:** SQL Server

---

### User Story 1.1 — User Registration

**Endpoint:** `POST /api/auth/register`
**Role:** Public
**Description:** Register a new user via email and password.

**Request Payload**
```json
{ "email": "", "password": "", "full_name": "" }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid email + password provided | `POST /api/auth/register` | Create user record, hash password (bcrypt), return 201 with user ID. Send OTP to email. |
| Email already exists in DB | `POST /api/auth/register` | Return 409 Conflict with message 'Email already registered'. |
| Missing required fields | `POST /api/auth/register` | Return 422 Unprocessable Entity with field-level validation errors. |
| Password < 8 chars or no uppercase/special char | `POST /api/auth/register` | Return 422 with specific password policy violation message. |

> 📌 **Backend Notes:** Store hashed passwords only (bcrypt, salt rounds ≥ 12). Never log raw passwords. Set account status = `pending` until email verified.

---

### User Story 1.2 — User Login

**Endpoint:** `POST /api/auth/login`
**Role:** Public
**Description:** Authenticate user and return JWT access + refresh tokens.

**Request Payload**
```json
{ "email": "", "password": "" }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid credentials, account is active + verified | `POST /api/auth/login` | Return 200 with `access_token` (JWT, 15min expiry) and `refresh_token` (httpOnly cookie, 7d expiry). |
| Invalid password | `POST /api/auth/login` | Return 401 Unauthorized. Increment failed attempt counter. Do not reveal which field is wrong. |
| Account not verified | `POST /api/auth/login` | Return 403 Forbidden with message 'Account not verified'. |
| 5 consecutive failed attempts | `POST /api/auth/login` | Lock account for 15 minutes. Return 429 Too Many Requests. |

> 📌 **Backend Notes:** JWT payload must include: `user_id`, `role`, `exp`. Use RS256 or HS256. Refresh token rotation on every use. Log login attempts with IP and timestamp.

---

### User Story 1.3 — Refresh Token

**Endpoint:** `POST /api/auth/refresh`
**Role:** Authenticated (via cookie)
**Description:** Rotate the refresh token and issue a new access token.

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid, non-expired refresh token in cookie | `POST /api/auth/refresh` | Return 200 with new `access_token`. Issue new `refresh_token`, invalidate old one (rotation). |
| Refresh token is expired or revoked | `POST /api/auth/refresh` | Return 401 Unauthorized. Clear the cookie. |
| Refresh token reuse detected (already rotated) | `POST /api/auth/refresh` | Return 401. Revoke all tokens for that user (possible breach). |

> 📌 **Backend Notes:** Implement refresh token family tracking to detect reuse attacks. Store token hashes in DB, not plain values.

---

### User Story 1.4 — Logout

**Endpoint:** `POST /api/auth/logout`
**Role:** Authenticated

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Authenticated user sends logout | `POST /api/auth/logout` | Revoke refresh token record in DB. Clear httpOnly cookie. Return 200. |
| Logout all devices requested | `POST /api/auth/logout-all` | Revoke all refresh tokens for this `user_id`. Return 200. |

> 📌 **Backend Notes:** Access tokens are stateless — they cannot be invalidated before expiry. Keep `access_token` TTL short (15 min). Logout only revokes refresh tokens.

---

### User Story 1.5 — OTP Email Verification

**Endpoints:** `POST /api/auth/verify-otp` | `POST /api/auth/resend-otp`
**Role:** Unauthenticated (pending user)

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Correct OTP submitted within expiry window | `POST /api/auth/verify-otp` | Set account status = `active`. Return 200. Invalidate OTP record. |
| Incorrect OTP submitted | `POST /api/auth/verify-otp` | Return 400. Increment attempt counter. Lock after 5 attempts. |
| OTP expired (> 10 minutes) | `POST /api/auth/verify-otp` | Return 400 with 'OTP expired'. Do not activate account. |
| Valid email, resend requested | `POST /api/auth/resend-otp` | Invalidate old OTP, generate new 6-digit OTP, 10-min TTL, resend. Limit 3 resends/hour. |

> 📌 **Backend Notes:** OTP must be 6 digits, cryptographically random. Store hashed OTP in DB. Rate-limit resend endpoint per IP and per email.

---

### User Story 1.6 — Password Reset

**Endpoints:** `POST /api/auth/forgot-password` | `POST /api/auth/reset-password`
**Role:** Public

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid registered email submitted | `POST /api/auth/forgot-password` | Generate signed reset token (UUID), store with 15-min TTL, send link to email. Return 200 regardless of email existence (prevent enumeration). |
| Valid token + new password submitted | `POST /api/auth/reset-password` | Validate token (not expired, not used), hash new password, update DB, invalidate token. Return 200. |
| Expired or already-used token | `POST /api/auth/reset-password` | Return 400 Bad Request with 'Token invalid or expired'. |

> 📌 **Backend Notes:** Tokens must be single-use. Invalidate all active refresh tokens upon successful password reset. Store token hash in DB, not plain token.

---

## 📦 Epic 2: User Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Database:** SQL Server

---

### User Story 2.1 — Get Profile

**Endpoint:** `GET /api/users/me`
**Role:** Authenticated

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid JWT in Authorization header | `GET /api/users/me` | Return 200 with `{ id, email, full_name, role, avatar_url, address[], created_at }`. |
| JWT missing or invalid | `GET /api/users/me` | Return 401 Unauthorized. |

> 📌 **Backend Notes:** Never return `password_hash`. Eager-load addresses in the same query. Cache response per `user_id` for 30 seconds.

---

### User Story 2.2 — Update Profile

**Endpoint:** `PUT /api/users/me`
**Role:** Authenticated

**Request Payload**
```json
{ "full_name": "", "phone": "", "avatar_url": "" }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid payload with updated fields | `PUT /api/users/me` | Update user record. Return 200 with updated user object. Invalidate cache. |
| Email update attempted | `PUT /api/users/me` | Return 422. Email cannot be changed via this endpoint — use a dedicated email-change flow. |
| Invalid phone format | `PUT /api/users/me` | Return 422 with field-level validation error. |

> 📌 **Backend Notes:** `avatar_url` should point to Media Service. Do not store raw base64 images in this service.

---

### User Story 2.3 — Manage Addresses

**Endpoints:** `POST /api/users/me/addresses` | `PUT /api/users/me/addresses/:id` | `DELETE /api/users/me/addresses/:id`
**Role:** Authenticated

**Request Payload**
```json
{ "label": "", "street": "", "city": "", "state": "", "zip": "", "country": "", "is_default": true }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid address payload | `POST /api/users/me/addresses` | Create address record linked to `user_id`. If `is_default=true`, unset default flag on other addresses. Return 201. |
| Address not owned by user | `PUT or DELETE /api/users/me/addresses/:id` | Return 403 Forbidden. |
| Deleting the only default address | `DELETE /api/users/me/addresses/:id` | Return 409. Require user to set another default first. |

> 📌 **Backend Notes:** Enforce max 5 saved addresses per user. Only one address can be default at a time — use a transaction when toggling.

---

### User Story 2.4 — Admin: List & Manage Users

**Endpoints:** `GET /api/admin/users` | `PUT /api/admin/users/:id/status`
**Role:** Admin

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Admin requests user list | `GET /api/admin/users` | Return paginated user list with filters: `?role=`, `?status=`, `?search=`. Include total count. |
| Admin sets user status to `banned` | `PUT /api/admin/users/:id/status` | Update status. Revoke all refresh tokens for that user. Return 200. |
| Non-admin accesses endpoint | `GET /api/admin/users` | Return 403 Forbidden. |

> 📌 **Backend Notes:** Support `?page=&per_page=` on all list endpoints. Never expose `password_hash` in any admin response. Audit-log all admin status changes.

---

## 📦 Epic 3: Product / Catalog Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Database:** SQL Server + Redis

---

### User Story 3.1 — Browse Products

**Endpoint:** `GET /api/products`
**Role:** Public

**Query Parameters:** `?category=` `?min_price=` `?max_price=` `?sort=` `?page=` `?per_page=`

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Request with no filters | `GET /api/products` | Return paginated list of active products with `{ id, name, slug, price, thumbnail_url, avg_rating, stock_status }`. |
| Filter by category + price range | `GET /api/products?category=shoes&min_price=50` | Return filtered, paginated results matching criteria. |
| `sort=price_asc` or `sort=newest` | `GET /api/products?sort=price_asc` | Return results sorted accordingly. |
| No products match filters | `GET /api/products` | Return 200 with empty array `[]`. Never return 404. |

> 📌 **Backend Notes:** Cache product list responses in Redis with a 60-second TTL. Cache key = query string hash. Invalidate on any product update. Only return products with `status='active'`.

---

### User Story 3.2 — Get Product Details

**Endpoint:** `GET /api/products/:slug`
**Role:** Public

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid product slug, product is active | `GET /api/products/:slug` | Return 200 with full product: `{ id, name, slug, description, price, images[], variants[], category, avg_rating, review_count, stock }`. |
| Slug not found or product is inactive | `GET /api/products/:slug` | Return 404 Not Found. |

> 📌 **Backend Notes:** Use slug (not ID) in public URLs for SEO. Include variant data (size, color, SKU) in the response. Cache individual product pages for 5 minutes.

---

### User Story 3.3 — Admin: Create Product

**Endpoint:** `POST /api/admin/products`
**Role:** Admin

**Request Payload**
```json
{ "name": "", "description": "", "price": 0, "category_id": "", "variants": [], "images": [] }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid product payload with at least one variant | `POST /api/admin/products` | Create product with `status='draft'`. Return 201 with full product object including generated slug. |
| Missing required fields (name, price) | `POST /api/admin/products` | Return 422 with field-level validation errors. |
| Negative price submitted | `POST /api/admin/products` | Return 422 with 'Price must be a positive number'. |
| Product published | `POST /api/admin/products/:id/publish` | Set `status='active'`. Publish event to message queue. Trigger Search service re-index. |

> 📌 **Backend Notes:** Auto-generate slug from name (URL-safe, unique). Image URLs must reference Media Service. Emit `product.created` event to RabbitMQ on publish.

---

### User Story 3.4 — Admin: Update & Delete Product

**Endpoints:** `PUT /api/admin/products/:id` | `DELETE /api/admin/products/:id`
**Role:** Admin

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid update payload | `PUT /api/admin/products/:id` | Update product fields. Return 200. Emit `product.updated` event. Invalidate Redis cache. |
| Product has active orders referencing it | `DELETE /api/admin/products/:id` | Soft delete only (set `deleted_at`). Return 200. Hard delete is forbidden. |
| Admin changes stock to 0 | `PUT /api/admin/products/:id` | Update stock. Emit `product.out_of_stock` event so Notification service can alert watchers. |

> 📌 **Backend Notes:** Always use soft delete. Emit domain events on all state changes so downstream services (Search, Notification) stay in sync.

---

### User Story 3.5 — Category Management

**Endpoints:** `GET /api/categories` | `POST /api/admin/categories` | `PUT /api/admin/categories/:id`
**Role:** Public (read) / Admin (write)

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Public user requests category tree | `GET /api/categories` | Return hierarchical category tree: `[{ id, name, slug, children[] }]`. Cache for 10 minutes. |
| Admin creates category | `POST /api/admin/categories` | Create category. Allow `parent_id` for subcategories. Return 201. |
| Category has products assigned | `DELETE /api/admin/categories/:id` | Return 409 Conflict. Reassign products first. |

> 📌 **Backend Notes:** Build nested category structure using adjacency list or nested sets. Cache the full tree in Redis. Invalidate on any category change.

---

## 📦 Epic 4: Order Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Database:** SQL Server

---

### User Story 4.1 — Place Order

**Endpoint:** `POST /api/orders`
**Role:** Authenticated Customer

**Request Payload**
```json
{ "address_id": "", "payment_method_id": "", "coupon_code": "" }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid cart, address, payment method provided | `POST /api/orders` | Create order with `status='pending_payment'`. Reserve stock. Initiate payment via Payment Service. Return 201 with `order_id` and `payment_client_secret`. |
| Cart is empty at checkout | `POST /api/orders` | Return 400 Bad Request with 'Cart is empty'. |
| Stock insufficient for one or more items at checkout | `POST /api/orders` | Return 409 Conflict with `{ unavailable_items: [] }`. Do not create order. |
| Invalid coupon code applied | `POST /api/orders` | Return 422 with 'Coupon invalid or expired'. |

> 📌 **Backend Notes:** Use a DB transaction to: (1) validate stock, (2) decrement stock, (3) create order record, (4) publish `order.created` event. If payment fails, revert stock via compensating transaction or saga.

---

### User Story 4.2 — Order State Machine

**Description:** Orders transition through a defined set of states.

**State Transitions**

| Given (Current State) | When | Then (Expected Backend Behavior) |
|----------------------|------|----------------------------------|
| `pending_payment` | Payment confirmed by webhook | Transition to `paid`. Emit `order.paid` event. |
| `paid` | Admin ships order | Transition to `shipped`. Add `tracking_number`. Emit `order.shipped` event. |
| `shipped` | Delivery confirmed | Transition to `delivered`. Emit `order.delivered` event. |
| `paid / shipped` | Customer cancels within window | Transition to `cancelled`. Restock items. Initiate refund. Emit `order.cancelled` event. |
| Any state | Fraudulent charge reported | Admin sets `status='disputed'`. Freeze refund flow. |

> 📌 **Backend Notes:** Never allow direct DB status updates — all transitions go through the state machine. Invalid transitions (e.g. `delivered -> pending`) must return 409.

---

### User Story 4.3 — Get Order History

**Endpoint:** `GET /api/orders`
**Role:** Authenticated Customer

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Authenticated customer requests order list | `GET /api/orders` | Return paginated list: `[{ order_id, status, total, item_count, created_at }]`. Sort by `created_at DESC`. |
| No orders exist | `GET /api/orders` | Return 200 with empty array `[]`. |
| Customer requests specific order detail | `GET /api/orders/:id` | Return full order: `{ items[], status, address, payment_summary, tracking_number }`. |
| Customer requests another user's order | `GET /api/orders/:id` | Return 403 Forbidden. |

> 📌 **Backend Notes:** Support `?status=` filter. Enforce row-level security — always `WHERE user_id = authenticated_user`. Admin endpoint at `GET /api/admin/orders` has broader access.

---

### User Story 4.4 — Admin: Manage Orders

**Endpoints:** `GET /api/admin/orders` | `PUT /api/admin/orders/:id/status`
**Role:** Admin

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Admin requests all orders | `GET /api/admin/orders` | Return paginated orders with filters: `?status=`, `?user_id=`, `?date_from=`, `?date_to=`. Include total revenue in meta. |
| Admin updates order status | `PUT /api/admin/orders/:id/status` | Validate state transition. Update status. Emit appropriate domain event. Return 200. |
| Admin adds tracking number | `PUT /api/admin/orders/:id/status` | Accept `{ tracking_number }` along with `status='shipped'`. Store and emit `order.shipped` with tracking. |

> 📌 **Backend Notes:** All admin order mutations must be audit-logged with `admin_user_id` and timestamp. Never allow bulk hard-delete of orders — use archival only.

---

## 📦 Epic 5: Payment Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Database:** SQL Server

---

### User Story 5.1 — Initiate Payment

**Endpoint:** `POST /api/payments/initiate`
**Role:** Internal (called by Order Service)

**Request Payload**
```json
{ "order_id": "", "amount": 0, "currency": "USD", "customer_id": "" }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid `order_id` and amount received from Order Service | `POST /api/payments/initiate` | Create Stripe PaymentIntent. Return `{ payment_intent_id, client_secret }` to Order Service. |
| Stripe API unavailable | `POST /api/payments/initiate` | Return 503 Service Unavailable. Order Service handles retry/cancel logic. |
| Amount is 0 (100% coupon discount) | `POST /api/payments/initiate` | Skip Stripe call. Mark payment as `free`. Return success immediately. |

> 📌 **Backend Notes:** Never log or store full card numbers or CVVs. All sensitive data is handled by Stripe. Store only `payment_intent_id` and `last4` for display.

---

### User Story 5.2 — Stripe Webhook Handler

**Endpoint:** `POST /api/payments/webhook`
**Role:** Public (Stripe-signed)

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| `payment_intent.succeeded` event received | `POST /api/payments/webhook` | Verify Stripe signature. Mark payment as `succeeded`. Emit `payment.succeeded` event to Order Service. |
| `payment_intent.payment_failed` event received | `POST /api/payments/webhook` | Mark payment as `failed`. Emit `payment.failed` event. Order Service will cancel and restock. |
| Invalid Stripe signature | `POST /api/payments/webhook` | Return 400. Log the attempt. Do not process. |
| Duplicate webhook event (same `event_id`) | `POST /api/payments/webhook` | Return 200 (idempotent). Do not double-process. |

> 📌 **Backend Notes:** Always verify `Stripe-Signature` header using the webhook secret. Store processed `stripe_event_id` to prevent duplicate processing (idempotency key table).

---

### User Story 5.3 — Refund

**Endpoint:** `POST /api/payments/refund`
**Role:** Internal (called by Order Service on cancellation)

**Request Payload**
```json
{ "payment_intent_id": "", "amount": 0, "reason": "" }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid `payment_intent_id` and full refund requested | `POST /api/payments/refund` | Create Stripe Refund object. Record in DB as `refund_pending`. Return 200. |
| Partial refund amount specified | `POST /api/payments/refund` | Refund only the specified amount. Supported for partial order cancellations. |
| Payment already fully refunded | `POST /api/payments/refund` | Return 409 Conflict with 'Already fully refunded'. |

> 📌 **Backend Notes:** Refund completion is asynchronous — confirmed via `charge.refunded` webhook. Store `refund_id` from Stripe for tracking. Never attempt direct DB balance manipulation.

---

## 📦 Epic 6: Notification Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Library:** MailKit + MassTransit (RabbitMQ consumer)

> ⚠️ **Moved from Node.js to ASP.NET Core.** Use MassTransit as the RabbitMQ consumer framework and MailKit for email delivery. This keeps all backend in one stack for you.

---

### User Story 6.1 — Event-Driven Email Notifications

**Role:** Internal (no HTTP endpoint — event-driven only)

**Events Consumed & Actions**

| Event | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| `user.registered` | MassTransit consumer processes event | Send OTP verification email to `user.email` via MailKit. Template: `welcome_otp`. |
| `order.paid` | MassTransit consumer processes event | Send order confirmation email with `order_id`, `items[]`, `total`. Template: `order_confirmation`. |
| `order.shipped` | MassTransit consumer processes event | Send shipping notification with `tracking_number` and carrier link. Template: `order_shipped`. |
| `payment.failed` | MassTransit consumer processes event | Send payment failure alert with retry link. Template: `payment_failed`. |
| `product.out_of_stock` | MassTransit consumer processes event | Send back-in-stock alert to users who wishlisted the product. |

> 📌 **Backend Notes:** Use MassTransit's built-in retry policy with exponential backoff (3 retries). Configure a dead-letter queue (DLQ) for permanently failed messages. Log all sent notifications with delivery status in SQL Server.

---

### User Story 6.2 — Notification Preferences

**Endpoints:** `GET /api/users/me/notification-settings` | `PUT /api/users/me/notification-settings`
**Role:** Authenticated

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| User requests their notification settings | `GET /api/users/me/notification-settings` | Return `{ email_order_updates, email_promotions, sms_alerts }` with current boolean values. |
| User disables promotional emails | `PUT /api/users/me/notification-settings` | Update preferences. Return 200. Notification Service checks this before sending promotional messages. |

> 📌 **Backend Notes:** Transactional notifications (OTP, order confirmation) cannot be disabled. Only promotional and marketing notifications are user-toggleable.

---

## 📦 Epic 7: Search Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Database:** Elasticsearch (.NET NEST client)

> ⚠️ **Moved from Node.js to ASP.NET Core.** Use the NEST / Elastic.Clients.Elasticsearch .NET SDK. The service is still event-driven — it consumes product events from RabbitMQ via MassTransit.

---

### User Story 7.1 — Full-Text Product Search

**Endpoint:** `GET /api/search`
**Role:** Public

**Query Parameters:** `?q=` `?category=` `?min_price=` `?max_price=` `?sort=` `?page=` `?per_page=`

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| User searches for 'running shoes' | `GET /api/search?q=running+shoes` | Return top matching products ranked by relevance. Include facets (categories, price ranges). |
| Partial / typo query ('runng sheos') | `GET /api/search?q=runng+sheos` | Fuzzy match using Elasticsearch `fuzziness=AUTO`. Return close matches. |
| No results found | `GET /api/search?q=xyzfoo` | Return 200 with `{ results: [], total: 0, suggestions: [] }`. |
| Autocomplete request | `GET /api/search/suggest?q=run` | Return up to 5 product name suggestions based on prefix match. |

> 📌 **Backend Notes:** Build the Elasticsearch index from `product.created` / `product.updated` events consumed via MassTransit. Index fields: `name` (analyzed), `description`, `category`, `price`, `tags`. Keep index in sync via event consumer.

---

### User Story 7.2 — Search Index Sync

**Mechanism:** MassTransit consumer (RabbitMQ)

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| `product.created` or `product.updated` event received | Consumer processes event | Upsert document in Elasticsearch index within 5 seconds. |
| `product.deleted` (soft-delete) event received | Consumer processes event | Remove document from index so it no longer appears in search results. |
| Elasticsearch is temporarily unavailable | Consumer processes event | Retry with exponential backoff. Use DLQ after 5 failures. Alert via monitoring. |

> 📌 **Backend Notes:** Never query SQL for search — always use Elasticsearch. Run a full re-index job on demand (admin endpoint: `POST /api/admin/search/reindex`).

---

## 📦 Epic 8: Media / File Service

**Owner:** You &nbsp;|&nbsp; **Framework:** ASP.NET Core &nbsp;|&nbsp; **Storage:** MinIO (.NET SDK) + ImageSharp

> ⚠️ **Moved from Node.js to ASP.NET Core.** Use the MinIO .NET SDK for S3-compatible object storage and SixLabors.ImageSharp for image processing (replaces Node's Sharp library).

---

### User Story 8.1 — Upload Product Images

**Endpoint:** `POST /api/media/upload`
**Role:** Admin

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid image file (JPEG/PNG/WebP, < 5MB) | `POST /api/media/upload` | Upload to MinIO. Generate thumbnail (300×300) and medium (800×800) variants via ImageSharp. Return `{ original_url, thumbnail_url, medium_url }`. |
| File exceeds 5MB | `POST /api/media/upload` | Return 413 Payload Too Large. |
| Non-image MIME type uploaded | `POST /api/media/upload` | Return 422 Unprocessable Entity with 'Only image files allowed'. |
| Upload request with no file | `POST /api/media/upload` | Return 400 Bad Request. |

> 📌 **Backend Notes:** Validate MIME type server-side using magic bytes, not just file extension. Use SixLabors.ImageSharp for image processing. Store objects in organized MinIO buckets: `products/`, `avatars/`, `banners/`.

---

### User Story 8.2 — Signed URL Generation

**Endpoint:** `GET /api/media/signed-url?key=`
**Role:** Authenticated

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid object key provided | `GET /api/media/signed-url?key=products/img.jpg` | Return a pre-signed MinIO URL valid for 1 hour. URL allows read-only access. |
| Key does not exist in storage | `GET /api/media/signed-url` | Return 404 Not Found. |
| Public assets (product thumbnails) requested | `GET /api/media/:key` | Serve directly via public CDN URL — no signing needed for public assets. |

> 📌 **Backend Notes:** Distinguish between private assets (user documents) requiring signed URLs and public assets (product images) served via CDN. Never expose raw MinIO credentials to clients.

---

## 📦 Epic 9: Cart Service

**Owner:** Friend &nbsp;|&nbsp; **Framework:** Node.js (Fastify) &nbsp;|&nbsp; **Database:** Redis

---

### User Story 9.1 — Add Item to Cart

**Endpoint:** `POST /api/cart/items`
**Role:** Authenticated

**Request Payload**
```json
{ "product_id": "", "variant_id": "", "quantity": 1 }
```

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid product + variant + quantity > 0 | `POST /api/cart/items` | Add or update item in Redis cart hash (key: `cart:{user_id}`). Return 200 with updated cart. |
| Product is out of stock | `POST /api/cart/items` | Return 409 Conflict with 'Product out of stock'. Validate against Product Service. |
| Quantity exceeds available stock | `POST /api/cart/items` | Return 409 with 'Only N units available'. |
| Same item already in cart | `POST /api/cart/items` | Increment quantity. Do not create duplicate entry. |

> 📌 **Backend Notes:** Store cart as Redis Hash: `key=cart:{user_id}`, `field=variant_id`, `value=JSON{qty, price_snapshot}`. Set TTL of 7 days. Validate stock in real-time via HTTP call to Product Service.

---

### User Story 9.2 — View Cart

**Endpoint:** `GET /api/cart`
**Role:** Authenticated

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Authenticated user has items in cart | `GET /api/cart` | Return `{ items: [{product, variant, qty, unit_price, subtotal}], total, item_count }`. Enrich with current product data. |
| Cart is empty | `GET /api/cart` | Return 200 with `{ items: [], total: 0, item_count: 0 }`. |
| Item in cart is now out of stock | `GET /api/cart` | Include item but flag it: `{ ...item, available: false, stock: 0 }`. |

> 📌 **Backend Notes:** Re-validate prices and stock on every cart view (call Product Service). Store `price_snapshot` at add-time for comparison. Flag price changes to the user.

---

### User Story 9.3 — Update / Remove Cart Items

**Endpoints:** `PUT /api/cart/items/:variant_id` | `DELETE /api/cart/items/:variant_id` | `DELETE /api/cart`
**Role:** Authenticated

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Valid quantity update | `PUT /api/cart/items/:variant_id` | Update quantity in Redis. Return 200 with updated cart. |
| Quantity set to 0 | `PUT /api/cart/items/:variant_id` | Remove item from cart. Return 200. |
| Remove single item | `DELETE /api/cart/items/:variant_id` | Delete field from Redis hash. Return 200. |
| Clear entire cart | `DELETE /api/cart` | Delete `cart:{user_id}` key from Redis. Return 200. |

> 📌 **Backend Notes:** Cart is cleared automatically after successful order placement — Order Service publishes a `cart.clear` event consumed by this service.

---

## 📦 Epic 10: API Gateway

**Owner:** Friend &nbsp;|&nbsp; **Framework:** Node.js (Fastify) &nbsp;|&nbsp; **Cache:** Redis (rate limiting)

---

### User Story 10.1 — Request Routing

**Role:** Infrastructure — all traffic enters here

**Routing Table**

| Method | Endpoint | Role | Routes To |
|--------|----------|------|-----------|
| ANY | `/api/auth/*` | Public | → Auth Service (ASP.NET) |
| ANY | `/api/users/*` | Authenticated | → User Service (ASP.NET) |
| ANY | `/api/products/*` | Public / Admin | → Product Service (ASP.NET) |
| ANY | `/api/cart/*` | Authenticated | → Cart Service (Node.js — same process) |
| ANY | `/api/orders/*` | Authenticated / Admin | → Order Service (ASP.NET) |
| ANY | `/api/payments/*` | Internal / Stripe | → Payment Service (ASP.NET) |
| ANY | `/api/search/*` | Public | → Search Service (ASP.NET) |
| ANY | `/api/media/*` | Auth / Public | → Media Service (ASP.NET) |

> 📌 **Backend Notes:** API Gateway validates JWT on all protected routes before proxying. It does NOT contain business logic — only routing, auth validation, rate limiting, and logging.

---

### User Story 10.2 — Rate Limiting

**Mechanism:** Redis sliding window counter

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Authenticated user makes > 100 requests/minute | Any protected endpoint | Return 429 Too Many Requests with `Retry-After` header. |
| Public IP makes > 30 requests/minute to `/api/auth/*` | Auth endpoints | Return 429. Helps prevent brute-force attacks. |
| Admin role detected | Any endpoint | Apply a higher rate limit tier (500 req/min). |

> 📌 **Backend Notes:** Use Redis with sliding window algorithm. Key by `user_id` for authenticated and by IP for public. Set limit headers: `X-RateLimit-Limit`, `X-RateLimit-Remaining`, `X-RateLimit-Reset`.

---

### User Story 10.3 — Cross-Cutting Concerns

**Acceptance Criteria**

| Given | When | Then (Expected Backend Behavior) |
|-------|------|----------------------------------|
| Any incoming request | API Gateway processes request | Attach `request_id` (UUID) header. Log method, path, `user_id`, status, duration. Forward `request_id` to downstream services. |
| Downstream service returns 5xx | API Gateway receives error | Return 502 Bad Gateway to client. Log with service name and `request_id` for tracing. |
| CORS preflight request (OPTIONS) | Any endpoint | Return proper CORS headers based on allowed origins config. Never pass preflight to downstream. |

> 📌 **Backend Notes:** Implement distributed tracing correlation via `request_id`. Log to centralized logging (ELK stack). Health check endpoint: `GET /health` returns `{ gateway: 'ok', services: { auth, user, product, cart, order, payment, search, media } }`.

---

## 📦 Epic 11: DevOps & Infrastructure

**Owner:** Friend (all DevOps across all 4 projects)

---

### Week 1 — Docker & Local Dev

**Deliverables**

- Dockerfile for each service (multi-stage for ASP.NET: `sdk` build stage → `aspnet` runtime stage; Node.js: `node:20-alpine`)
- `docker-compose.yml` with all services + SQL Server + Redis + Elasticsearch + MinIO + RabbitMQ
- `.env.example` template with all required environment variables documented
- Shared Docker network with DNS-based service discovery between all containers
- Health check endpoints on all services: `GET /health`

> 📌 **DevOps Notes:** Multi-stage Dockerfiles keep images lean — ASP.NET runtime image is ~200MB vs ~800MB SDK image. Never copy `.env` or secrets into Docker images. Use Docker secrets or env injection at runtime.

---

### Week 2 — CI/CD (GitHub Actions)

**Pipeline Stages**

| Given | When | Then (Expected Behavior) |
|-------|------|--------------------------|
| Code pushed to any branch | GitHub Actions triggers | Run lint + unit tests for changed service only (path filters). Fail fast. |
| PR opened to `main` | GitHub Actions triggers | Run full test suite + integration tests + Docker build validation for all services. |
| Merge to `main` | GitHub Actions triggers | Build all Docker images. Tag with `git SHA`. Push to container registry (GHCR). |
| Tag pushed (`v1.x.x`) | GitHub Actions triggers | Full pipeline + deploy to staging + generate release notes automatically. |

> 📌 **DevOps Notes:** Use GitHub Actions matrix to run service CI jobs in parallel (cuts total pipeline time ~70%). Cache `~/.nuget/packages` for ASP.NET and `node_modules` for Node.js between runs. Store all secrets in GitHub Secrets — never in code or `.env` files committed to the repo.

---

### Week 3 — Kubernetes & Monitoring

**Monitoring Stack**

- Prometheus: scrape `/metrics` from all ASP.NET services (via `prometheus-net` middleware) and Node.js services (via `prom-client`)
- Grafana: dashboards for request rate, error rate, p50/p95/p99 latency, RabbitMQ queue depth, Redis memory
- Alert rules: 5xx error rate > 1%, DLQ message count > 0, p95 response time > 2s, pod restart count > 3

**Kubernetes Setup**

| Component | K8s Resource | Configuration |
|-----------|-------------|---------------|
| Each microservice (ASP.NET + Node.js) | Deployment | Min 2 replicas. CPU: 200m request / 500m limit. Memory: 256Mi request / 512Mi limit. |
| SQL Server, Redis, Elasticsearch, MinIO, RabbitMQ | StatefulSet | Persistent volumes (PVC). Never put stateful workloads in Deployments. |
| API Gateway | Service (LoadBalancer) + Ingress | NGINX Ingress Controller. TLS termination via cert-manager + Let's Encrypt. |
| Config | ConfigMap | Non-sensitive config only (feature flags, timeouts). |
| Secrets | Kubernetes Secret | DB connection strings, Stripe keys, JWT secrets. Never in ConfigMaps. |

> 📌 **DevOps Notes:** Set HPA (Horizontal Pod Autoscaler) on API Gateway and Product Service — these receive the most traffic. Liveness probe: `GET /health` (restart if fails 3× in 30s). Readiness probe: `GET /ready` (remove from load balancer until ready). Use namespaces: `ecommerce-dev`, `ecommerce-staging`, `ecommerce-prod`.

---

*Confidential — For Engineering Team Only*
