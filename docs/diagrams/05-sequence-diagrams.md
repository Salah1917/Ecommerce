# 05 — Sequence Diagrams

## Auth: register → OTP → login → refresh rotation → reuse revocation

```mermaid
sequenceDiagram
  participant U as Shopper
  participant GW as ApiGateway
  participant A as AuthService
  participant N as NotificationService
  U->>GW: POST /api/auth/register
  GW->>A: forward (auth tier 30/min/IP)
  A->>A: create Pending identity, BCrypt hash
  A--)N: UserRegistered + OtpRequested (outbox)
  N-->>U: OTP email via SMTP
  U->>GW: POST /api/auth/verify-otp
  GW->>A: forward
  A->>A: OTP consumed, status Active
  U->>GW: POST /api/auth/login
  A->>A: verify password, reset failures
  A-->>U: access_token + refresh_token family F
  U->>GW: POST /api/auth/refresh (rt1)
  A->>A: revoke rt1, issue rt2 in family F
  A-->>U: new token pair
  rect rgb(255, 230, 230)
    U->>GW: POST /api/auth/refresh (rt1 replayed by attacker)
    A->>A: rt1 already revoked -> reuse detected
    A->>A: revoke entire family F
    A-->>U: 401
  end
```

## Checkout → Stripe → webhook → paid (plus failure compensation)

```mermaid
sequenceDiagram
  participant U as Shopper
  participant GW as ApiGateway
  participant O as OrderService
  participant P as ProductService
  participant PAY as PaymentService
  participant ST as Stripe
  participant MQ as RabbitMQ Bus
  U->>GW: POST /api/orders + Idempotency-Key
  GW->>O: JWT validated, X-User-Id minted
  O->>O: read cart + address (internal APIs)
  O->>P: ReserveStock command
  P->>P: atomic decrement hold, StockReservation Reserved
  P-->>O: StockReserved
  O->>O: persist order PendingPayment + saga, outbox OrderCreated + CartCleared
  O->>PAY: POST /api/payments/initiate (internal key)
  PAY->>ST: PaymentIntents.create
  ST-->>PAY: pi id + client_secret
  PAY-->>O: initiation ok
  O-->>U: 201 order + client_secret
  U->>ST: confirm card payment
  ST->>GW: POST /api/payments/webhook payment_intent.succeeded
  GW->>PAY: forward public webhook route
  PAY->>PAY: verify signature, dedupe event id
  PAY--)MQ: PaymentSucceeded (outbox)
  MQ-->>O: consume PaymentSucceeded
  O->>P: CommitStock
  O->>O: order Paid, saga Completed
  O--)MQ: OrderPaid
  Note over ST,PAY: Failure path: payment_intent.payment_failed
  ST->>PAY: payment_intent.payment_failed
  PAY--)MQ: PaymentFailed
  MQ-->>O: release stock, cancel order, saga Failed
```

## Paid-order cancellation → restock → refund

```mermaid
sequenceDiagram
  participant ADM as Admin
  participant GW as ApiGateway
  participant O as OrderService
  participant P as ProductService
  participant PAY as PaymentService
  participant ST as Stripe
  ADM->>GW: PUT /api/admin/orders/{id}/status Cancelled
  GW->>O: admin policy, fan-out to order-service
  O->>O: state machine allows Paid->Cancelled, history row
  O->>PAY: POST /api/payments/refund (internal)
  PAY->>ST: Refunds.create(payment_intent)
  ST-->>PAY: refund pending
  ST->>GW: POST /api/payments/webhook charge.refunded
  GW->>PAY: forward
  PAY->>PAY: verify, dedupe, refund Succeeded
  PAY--)MQ: PaymentRefunded event published
  O->>P: POST stock/restock (internal)
  P->>P: variant stock increased, reservation amended
  O--)O: OrderCancelled event, notification email
```

## Admin publish → outbox → search upsert + cache invalidation

```mermaid
sequenceDiagram
  participant ADM as Admin
  participant GW as ApiGateway
  participant PR as ProductService
  participant MQ as RabbitMQ Bus
  participant SE as SearchService
  participant ES as Elasticsearch
  participant RD as Redis cache
  ADM->>GW: POST /api/admin/products/{id}/publish
  GW->>PR: admin policy
  PR->>PR: status Active, version++
  PR--)MQ: ProductCreated / ProductUpdated (outbox, same tx)
  MQ-->>SE: consume event
  SE->>ES: index document if version newer (alias products)
  SE->>RD: bump/invalidate cached catalog keys
  PR->>RD: invalidate product + list caches
```
