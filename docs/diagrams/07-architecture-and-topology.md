# 07 — Architecture & Topology (C4 Context, Container, Event Topology)

## C4 Level 1 — System context

```mermaid
flowchart LR
  Shopper((Shopper / Customer))
  Admin((Administrator))
  StripeExt((Stripe))
  SMTPext((SMTP Provider))
  Shopper -->|"HTTPS REST via gateway"| SYS[E-Commerce Backend System]
  Admin -->|"HTTPS REST admin APIs via gateway"| SYS
  StripeExt -->|"Signed webhooks"| SYS
  SYS -->|"SMTP email"| SMTPext
  SYS -->|"PaymentIntents / refunds"| StripeExt
```

## C4 Level 2 — Containers

```mermaid
flowchart TB
  subgraph EDGE["Edge"]
    GW[YARP ApiGateway<br/>JWT, rate limit, CORS, health]
  end
  subgraph SVC["Services :8080"]
    AUTH[AuthService]
    USR[UserService]
    PRD[ProductService]
    CRT[CartService]
    ORD[OrderService]
    PAY[PaymentService]
    NOT[NotificationService]
    SRC[SearchService]
    MED[MediaService]
  end
  subgraph DATA["Data stores"]
    SQL[(SQL Server<br/>AuthDb UserDb ProductDb OrderDb PaymentDb NotificationDb)]
    RED[(Redis<br/>cart profiles rate windows)]
    RAB[(RabbitMQ<br/>MassTransit exchanges)]
    ELS[(Elasticsearch<br/>products alias)]
    MIN[(MinIO<br/>products bucket)]
  end
  GW --> AUTH
  GW --> USR
  GW --> PRD
  GW --> CRT
  GW --> ORD
  GW --> NOT
  GW --> SRC
  GW --> MED
  GW -.->|"POST /api/payments/webhook only"| PAY
  ORD -->|"internal sync calls"| CRT
  ORD -->|"internal sync calls"| PAY
  ORD -->|"internal sync calls"| PRD
  SVC -->|"outbox events"| RAB
  RAB -->|"consumers"| SVC
  AUTH & USR & PRD & ORD & PAY & NOT --> SQL
  CRT & USR & PRD --> RED
  SRC --> ELS
  MED --> MIN
  GW --> RED
```

## Event topology

```mermaid
flowchart LR
  AUTH[AuthService] -->|"UserRegistered OtpRequested PasswordResetRequested"| BUS{{RabbitMQ}}
  BUS --> USR[UserService]
  BUS --> NOT[NotificationService]
  PRD[ProductService] -->|"ProductCreated Updated Deleted OutOfStock + stock results"| BUS
  BUS --> SRC[SearchService]
  BUS --> NOT
  BUS --> ORD[OrderService]
  ORD -->|"OrderCreated Paid Shipped Delivered Cancelled + CartCleared"| BUS
  BUS --> CRT[CartService]
  PAY[PaymentService] -->|"PaymentSucceeded Failed Refunded"| BUS
  USR -->|"UserStatusChanged"| BUS
```

## Checkout runtime topology (sync + async mesh)

```mermaid
flowchart LR
  GW[YARP Gateway] --> ORD[OrderService]
  ORD -->|"internal: cart read"| CRT[CartService]
  ORD -->|"internal: address read"| USR[UserService]
  ORD -->|"ReserveStock"| PRD[ProductService]
  ORD -->|"internal: initiate"| PAY[PaymentService]
  PAY --> ST[Stripe]
  ST -->|"webhook via gateway"| GW
  ORD -->|"outbox"| BUS{{RabbitMQ}}
  BUS --> NOT[NotificationService]
  BUS --> CRT
```
