# 02 — Activity & Swimlane Flow Diagrams

## End-to-end checkout, payment & saga compensation

```mermaid
flowchart TD
  A[Shopper submits order with Idempotency-Key] --> B{Key replay?}
  B -->|same payload| C[Return stored order response]
  B -->|key reused, different payload| C2[409 Conflict]
  B -->|new| D[Order reads cart + address internally]
  D --> E[ReserveStock command to ProductService]
  E --> F{Stock available?}
  F -->|no| G[StockReservationFailed -> 422, no order]
  F -->|yes| H[Persist order PendingPayment + saga AwaitingPayment]
  H --> I[Initiate PaymentIntent internal]
  I --> J{Initiated?}
  J -->|no / unavailable| K[Compensate: cancel order, release stock]
  J -->|yes| L[(FORK outbox events)]
  L --> M[OrderCreated]
  L --> N[CartCleared]
  M --> O[Notification email]
  N --> P[Cart Redis dropped]
  L --> Q[Shopper pays with client_secret]
  Q --> R{Stripe webhook}
  R -->|payment_intent.succeeded| S[PaymentSucceeded -> order Paid]
  S --> T[CommitStock -> saga Completed]
  R -->|payment_intent.payment_failed| U[PaymentFailed -> release stock]
  U --> V[Order Cancelled, saga Failed]
  Q --> W{15 min timeout?}
  W -->|yes, sweeper| V
```

## Registration, OTP, login lockout & refresh rotation

```mermaid
flowchart TD
  A[Register email + password] --> B[Create Pending identity, BCrypt hash]
  B --> C[Publish UserRegistered + OtpRequested]
  C --> D[Email OTP]
  D --> E{OTP valid and unexpired?}
  E -->|no, attempts left| D
  E -->|yes| F[Status Active]
  F --> G[Login]
  G --> H{Password ok?}
  H -->|no| I[Record attempt, increment counter]
  I --> J{Failures >= 5?}
  J -->|yes| K[LockoutUntil set -> 422]
  J -->|no| G
  H -->|yes| L[Issue access + refresh family]
  L --> M[Refresh request]
  M --> N{Token current and unrevoked?}
  N -->|yes| O[Rotate: revoke old, issue new in family]
  N -->|revoked token replayed| P[Reuse detected: revoke entire family]
  O --> M
```

## Admin media upload pipeline

```mermaid
flowchart TD
  A[Admin multipart upload] --> B{Size within limit?}
  B -->|no| B1[413 Payload Too Large]
  B -->|yes| C{Content-Type allowed?}
  C -->|no| C1[400 Unsupported type]
  C -->|yes| D{Magic bytes match declared type?}
  D -->|no| D1[400 Content mismatch]
  D -->|yes| E[Store original in MinIO products bucket]
  E --> F[SkiaSharp: decode + resize]
  F --> G[Encode 300x300 WebP rendition]
  F --> H[Encode 800x800 WebP rendition]
  G --> I[Store renditions, return keys + signed URL]
  H --> I
```

## Gateway request pipeline

```mermaid
flowchart TD
  A[Request to gateway :3000] --> B{CORS preflight?}
  B -->|yes| C[Answer preflight, stop]
  B -->|no| D[Assign or propagate X-Request-Id]
  D --> E{Rate limit tier available?}
  E -->|no| E1[429 + Retry-After + X-RateLimit headers]
  E -->|yes| F{Route policy}
  F -->|public| G[Strip client X-User headers]
  F -->|authenticated / admin| H{JWT valid and role ok?}
  H -->|no| H1[401 / 403 ProblemDetails]
  H -->|yes| I[Strip spoofed identity, mint trusted X-User-Id / X-User-Role]
  G --> J[Route: notification-settings pinned, admin fan-out by owner]
  I --> J
  J --> K{Downstream result}
  K -->|2xx-4xx| L[Pass through with X-Request-Id]
  K -->|5xx / unreachable| M[502 ProblemDetails]
```
