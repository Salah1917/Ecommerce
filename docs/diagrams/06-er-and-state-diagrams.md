# 06 — ER & State Machine Diagrams

## Entity-relationship diagrams (one per SQL database)

```mermaid
erDiagram
  USER_IDENTITIES {
    uuid id PK
    string email UK
    string password_hash
    string full_name
    string role
    string status
    int failed_login_attempts
    datetime lockout_until
  }
  OTP_CODES {
    uuid id PK
    uuid user_id FK
    string code_hash
    string purpose
    int attempt_count
    datetime expires_at
    datetime consumed_at
  }
  REFRESH_TOKENS {
    uuid id PK
    uuid user_id FK
    uuid family_id
    string token_hash UK
    datetime revoked_at
    string revoked_reason
    uuid replaced_by_token_id
    datetime expires_at
  }
  PASSWORD_RESET_TOKENS {
    uuid id PK
    uuid user_id FK
    string token_hash UK
    datetime expires_at
    datetime used_at
  }
  LOGIN_ATTEMPTS {
    uuid id PK
    uuid user_id FK
    string email
    string ip_address
    string outcome
    datetime attempted_at
  }
  USER_IDENTITIES ||--o{ OTP_CODES : receives
  USER_IDENTITIES ||--o{ REFRESH_TOKENS : owns
  USER_IDENTITIES ||--o{ PASSWORD_RESET_TOKENS : requests
  USER_IDENTITIES ||--o{ LOGIN_ATTEMPTS : attempts
```

```mermaid
erDiagram
  USER_PROFILES {
    uuid id PK
    string email UK
    string full_name
    string role
    string status
    string phone
    string avatar_url
  }
  ADDRESSES {
    uuid id PK
    uuid user_id FK
    string label
    string street
    string city
    string state
    string zip
    string country
    bool is_default
  }
  AUDIT_LOGS {
    uuid id PK
    uuid user_id FK
    uuid actor_id
    string action
    string details
    datetime created_at
  }
  USER_PROFILES ||--o{ ADDRESSES : has
  USER_PROFILES ||--o{ AUDIT_LOGS : subject
```

```mermaid
erDiagram
  CATEGORIES {
    uuid id PK
    string name
    string slug UK
    uuid parent_id FK
    int sort_order
  }
  PRODUCTS {
    uuid id PK
    string name
    string slug UK
    string description
    decimal price
    uuid category_id FK
    string status
    decimal avg_rating
    int review_count
    int version
  }
  PRODUCT_VARIANTS {
    uuid id PK
    uuid product_id FK
    string sku UK
    string size
    string color
    decimal price
    int stock
  }
  PRODUCT_IMAGES {
    uuid id PK
    uuid product_id FK
    string url
    string alt_text
    int sort_order
  }
  STOCK_RESERVATIONS {
    uuid id PK
    uuid order_id UK
    string status
    datetime expires_at
  }
  STOCK_RESERVATION_ITEMS {
    uuid id PK
    uuid reservation_id FK
    uuid variant_id FK
    uuid product_id FK
    int quantity
    decimal unit_price
  }
  CATEGORIES ||--o{ PRODUCTS : contains
  CATEGORIES ||--o{ CATEGORIES : parent
  PRODUCTS ||--o{ PRODUCT_VARIANTS : has
  PRODUCTS ||--o{ PRODUCT_IMAGES : has
  STOCK_RESERVATIONS ||--o{ STOCK_RESERVATION_ITEMS : lines
```

```mermaid
erDiagram
  ORDERS {
    uuid id PK
    uuid user_id FK
    string status
    decimal subtotal
    decimal discount
    decimal total
    string currency
    uuid reservation_id
    string payment_intent_id
    uuid address_id
    string tracking_number
  }
  ORDER_ITEMS {
    uuid id PK
    uuid order_id FK
    uuid product_id FK
    uuid variant_id FK
    string product_name
    int quantity
    decimal unit_price
    decimal line_total
  }
  ORDER_STATUS_HISTORY {
    uuid id PK
    uuid order_id FK
    string from_status
    string to_status
    uuid admin_user_id FK
    string reason
  }
  ORDER_SAGA_STATES {
    uuid id PK
    uuid order_id FK
    string state
    datetime expires_at
    string failure_reason
  }
  IDEMPOTENCY_RECORDS {
    uuid id PK
    uuid user_id FK
    string key UK
    string request_hash
    uuid order_id FK
    string response_json
  }
  ORDERS ||--o{ ORDER_ITEMS : lines
  ORDERS ||--o{ ORDER_STATUS_HISTORY : transitions
  ORDERS ||--|| ORDER_SAGA_STATES : saga
```

```mermaid
erDiagram
  PAYMENTS {
    uuid id PK
    uuid order_id FK
    uuid user_id FK
    decimal amount
    string currency
    string status
    string provider
    string payment_intent_id UK
    string client_secret
    string last4
  }
  REFUNDS {
    uuid id PK
    uuid payment_id FK
    string provider_refund_id
    decimal amount
    string currency
    string reason
    string status
  }
  STRIPE_WEBHOOK_EVENTS {
    uuid id PK
    string stripe_event_id UK
    string event_type
    datetime processed_at
  }
  PAYMENTS ||--o{ REFUNDS : refunds
```

```mermaid
erDiagram
  NOTIFICATION_PREFERENCES {
    uuid id PK
    uuid user_id UK
    string recipient_email
    bool email_order_updates
    bool email_promotions
    bool sms_alerts
  }
  NOTIFICATION_LOGS {
    uuid id PK
    string event_id
    string notification_type
    uuid user_id FK
    string recipient
    string subject
    string channel
    string status
    string provider_message_id
  }
  NOTIFICATION_PREFERENCES ||--o{ NOTIFICATION_LOGS : gates
```

## State machines

```mermaid
stateDiagram-v2
  [*] --> PendingPayment
  PendingPayment --> Paid : payment succeeded
  PendingPayment --> Cancelled : payment failed / timeout / admin
  PendingPayment --> Disputed
  Paid --> Shipped : admin dispatch
  Paid --> Cancelled : admin cancel + refund
  Paid --> Disputed
  Shipped --> Delivered
  Shipped --> Cancelled : admin only
  Shipped --> Disputed
  Delivered --> Disputed
  Cancelled --> Disputed
  Disputed --> [*]
  Delivered --> [*]
```

```mermaid
stateDiagram-v2
  [*] --> Pending : PaymentIntent created
  Pending --> Succeeded : payment_intent.succeeded
  Pending --> Failed : payment_intent.payment_failed
  Succeeded --> PartiallyRefunded : partial refund confirmed
  Succeeded --> Refunded : full refund confirmed
  PartiallyRefunded --> Refunded
  Failed --> [*]
  Refunded --> [*]
```

```mermaid
stateDiagram-v2
  [*] --> Reserved : ReserveStock
  Reserved --> Committed : payment succeeded
  Reserved --> Released : failure / cancellation
  Reserved --> Expired : 15 min expiry sweeper
  Committed --> [*]
  Released --> [*]
  Expired --> [*]
```

```mermaid
stateDiagram-v2
  [*] --> Pending : registered
  Pending --> Active : OTP verified
  Active --> Suspended : admin suspend
  Active --> Banned : admin ban
  Suspended --> Active : admin reinstate
  Suspended --> Banned : admin ban
  Banned --> Active : admin reinstate
```
