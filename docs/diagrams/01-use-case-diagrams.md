# 01 — Use Case Diagrams

Mermaid has no native UML use-case syntax, so actors are plain nodes and use
cases are ellipses in `flowchart` form — visually equivalent, render-safe.

## Guest / Shopper

```mermaid
flowchart LR
  Guest((Guest))
  Shopper((Registered Shopper))
  Guest --> UC1((Register))
  Shopper --> UC2((Verify OTP))
  Guest --> UC3((Login))
  Shopper --> UC4((Refresh Token))
  Shopper --> UC5((Logout / Logout All))
  Guest --> UC6((Browse / Filter Catalog))
  Shopper --> UC6
  Guest --> UC7((Search / Suggestions))
  Shopper --> UC7
  Guest --> UC8((View Product Details))
  Shopper --> UC8
  Shopper --> UC9((Manage Cart))
  Shopper --> UC10((Checkout and Pay))
  Shopper --> UC11((View Order History / Details))
  Shopper --> UC12((Manage Addresses))
  Shopper --> UC13((Manage Notification Preferences))
  Guest --> UC14((Forgot / Reset Password))
  Shopper --> UC14
```

## Admin

```mermaid
flowchart LR
  Admin((Administrator))
  Admin --> A1((List and Search Users))
  Admin --> A2((Ban / Suspend / Reactivate User))
  Admin --> A3((Revoke User Tokens))
  Admin --> A4((Manage Categories))
  Admin --> A5((Manage Products / Variants / Stock))
  Admin --> A6((Publish / Delete Product))
  Admin --> A7((Upload Media Assets))
  Admin --> A8((List All Orders))
  Admin --> A9((Update Order Status / Tracking))
  Admin --> A10((Cancel Paid Order and Refund))
  Admin --> A11((Mark Order Disputed))
  Admin --> A12((Trigger Search Reindex))
```

## External actors

```mermaid
flowchart LR
  Stripe((Stripe))
  SMTP((SMTP / MailKit))
  MinIO((MinIO S3))
  ES((Elasticsearch))
  GW((API Gateway))
  Stripe -->|"payment_intent.succeeded webhook"| GW
  Stripe -->|"payment_intent.payment_failed webhook"| GW
  Stripe -->|"charge.refunded webhook"| GW
  SMTP -->|"deliver transactional + promo email"| ES2[NotificationService]
  MinIO -->|"store originals + renditions"| GW
  ES -->|"serve search reads"| GW
```
