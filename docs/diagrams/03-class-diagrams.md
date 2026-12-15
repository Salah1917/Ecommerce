# 03 — UML Class Diagrams

## AuthService & UserService (`AuthDb`, `UserDb`, shared `UserStatus`)

```mermaid
classDiagram
  class UserIdentity {
    +Guid Id
    +string Email
    +string PasswordHash
    +string FullName
    +string Role
    +UserStatus Status
    +int FailedLoginAttempts
    +DateTimeOffset? LockoutUntil
    +Register()
    +RecordFailedLogin()
    +IsLockedOut()
  }
  class OtpCode {
    +Guid Id
    +Guid UserId
    +string CodeHash
    +string Purpose
    +int AttemptCount
    +DateTimeOffset ExpiresAt
    +DateTimeOffset? ConsumedAt
  }
  class RefreshToken {
    +Guid Id
    +Guid UserId
    +Guid FamilyId
    +string TokenHash
    +DateTimeOffset? RevokedAt
    +string? RevokedReason
    +Guid? ReplacedByTokenId
    +IsUsable()
    +Revoke(reason)
  }
  class PasswordResetToken {
    +Guid Id
    +Guid UserId
    +string TokenHash
    +DateTimeOffset ExpiresAt
    +DateTimeOffset? UsedAt
  }
  class LoginAttempt {
    +Guid Id
    +Guid? UserId
    +string Email
    +string IpAddress
    +string Outcome
    +DateTimeOffset AttemptedAt
  }
  class UserProfile {
    +Guid Id
    +string Email
    +string FullName
    +string Role
    +UserStatus Status
    +string? Phone
    +string? AvatarUrl
  }
  class Address {
    +Guid Id
    +Guid UserId
    +string Label
    +string Street
    +string City
    +string Zip
    +string Country
    +bool IsDefault
  }
  class AuditLog {
    +Guid Id
    +Guid UserId
    +Guid ActorId
    +string Action
    +string? Details
  }
  UserIdentity "1" --> "*" RefreshToken : owns sessions
  UserIdentity "1" --> "*" OtpCode
  UserIdentity "1" --> "*" PasswordResetToken
  UserIdentity "1" --> "*" LoginAttempt
  UserProfile "1" --> "*" Address
  UserProfile "1" --> "*" AuditLog
```

## ProductService (`ProductDb`)

```mermaid
classDiagram
  class Category {
    +Guid Id
    +string Name
    +string Slug
    +Guid? ParentId
    +int SortOrder
  }
  class Product {
    +Guid Id
    +string Name
    +string Slug
    +string Description
    +decimal Price
    +Guid CategoryId
    +ProductStatus Status
    +decimal AvgRating
    +int ReviewCount
    +List~string~ Tags
    +int Version
    +Publish()
    +SoftDelete()
  }
  class ProductVariant {
    +Guid Id
    +Guid ProductId
    +string Sku
    +string? Size
    +string? Color
    +decimal Price
    +int Stock
  }
  class ProductImage {
    +Guid Id
    +Guid ProductId
    +string Url
    +string? AltText
    +int SortOrder
  }
  class StockReservation {
    +Guid Id
    +Guid OrderId
    +StockReservationStatus Status
    +DateTimeOffset ExpiresAt
    +Reserve()
    +Commit()
    +Release()
    +Expire()
  }
  class StockReservationItem {
    +Guid Id
    +Guid ReservationId
    +Guid VariantId
    +Guid ProductId
    +int Quantity
    +decimal UnitPrice
  }
  Category "1" --> "*" Product
  Category "0..1" --> "*" Category : parent
  Product "1" --> "*" ProductVariant
  Product "1" --> "*" ProductImage
  StockReservation "1" --> "*" StockReservationItem
```

## OrderService (`OrderDb`)

```mermaid
classDiagram
  class Order {
    +Guid Id
    +Guid UserId
    +OrderStatus Status
    +decimal Subtotal
    +decimal Discount
    +decimal Total
    +string Currency
    +Guid? ReservationId
    +string? PaymentIntentId
    +Guid AddressId
    +string? TrackingNumber
    +TransitionTo(OrderStatus)
  }
  class OrderItem {
    +Guid Id
    +Guid OrderId
    +Guid ProductId
    +Guid VariantId
    +int Quantity
    +decimal UnitPrice
    +decimal LineTotal
  }
  class OrderStatusHistory {
    +Guid Id
    +Guid OrderId
    +OrderStatus? FromStatus
    +OrderStatus ToStatus
    +Guid? AdminUserId
    +string? Reason
  }
  class OrderSagaState {
    +Guid Id
    +Guid OrderId
    +OrderSagaStatus State
    +DateTimeOffset ExpiresAt
    +DateTimeOffset? CompletedAt
    +string? FailureReason
  }
  class OrderStateMachine {
    <<static>>
    +CanTransition(from, to) bool
  }
  class IdempotencyRecord {
    +Guid Id
    +Guid UserId
    +string Key
    +string RequestHash
    +Guid OrderId
    +string ResponseJson
  }
  Order "1" --> "*" OrderItem
  Order "1" --> "*" OrderStatusHistory
  Order "1" --> "1" OrderSagaState
  OrderStateMachine --> Order : guards
```

## PaymentService & NotificationService

```mermaid
classDiagram
  class Payment {
    +Guid Id
    +Guid OrderId
    +Guid UserId
    +decimal Amount
    +string Currency
    +PaymentStatus Status
    +string? PaymentIntentId
    +string? ClientSecret
    +string? Last4
    +MarkSucceeded()
    +MarkFailed(reason)
  }
  class Refund {
    +Guid Id
    +Guid PaymentId
    +string? ProviderRefundId
    +decimal Amount
    +string? Reason
    +RefundStatus Status
    +Complete()
  }
  class StripeWebhookEvent {
    +Guid Id
    +string StripeEventId
    +string EventType
    +DateTimeOffset ProcessedAt
  }
  class NotificationLog {
    +Guid Id
    +string EventId
    +string NotificationType
    +Guid? UserId
    +string Recipient
    +string Subject
    +NotificationDeliveryStatus Status
    +string? Error
  }
  class NotificationPreference {
    +Guid Id
    +Guid UserId
    +string? RecipientEmail
    +bool EmailOrderUpdates
    +bool EmailPromotions
    +bool SmsAlerts
    +Allows(type) bool
  }
  Payment "1" --> "*" Refund
  NotificationPreference --> NotificationLog : gates
```

## Shared building blocks

```mermaid
classDiagram
  class EcommerceContracts {
    <<events + commands + enums>>
    +OrderCreated
    +OrderPaid
    +PaymentSucceeded
    +PaymentRefunded
    +ProductCreated
    +ProductOutOfStock
    +UserRegistered
    +ReserveStock
    +ReleaseStock
    +CommitStock
    +CartCleared
  }
  class ServiceDefaultsExtensions {
    <<static>>
    +AddEcommerceJwtAuthentication()
    +AddEcommerceInternalApiKey()
    +AddEcommerceMassTransit()
    +MapServiceEndpoints()
  }
  class InternalApiKeyDefaults {
    <<static>>
    +Scheme = InternalApiKey
    +Policy = InternalService
    +ClaimType = internal_service
  }
  ServiceDefaultsExtensions --> EcommerceContracts : wires outbox publishing
  InternalApiKeyDefaults --> ServiceDefaultsExtensions
```
