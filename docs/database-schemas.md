# Database Schemas

Conventions: SQL Server per service; `Guid` PKs; snake_case tables/columns;
enum statuses stored as strings (`Active`, `PendingPayment`, …);
`created_at`/`updated_at` are `DateTimeOffset` UTC. Create databases with
`scripts/init-databases.sql`, then apply EF migrations
(`scripts/migrate-databases.sh`) — schemas below are the migrated result.

## AuthDb

| Table | Columns (type notes) |
|---|---|
| `user_identities` | `id` PK, `email` unique, `password_hash` (BCrypt-12), `full_name`, `role` (`customer`/`admin`), `status` (`Pending/Active/Suspended/Banned`), `failed_login_attempts`, `lockout_until?`, `created_at`, `updated_at`, `last_login_at?` |
| `otp_codes` | `id`, `user_id` FK, `code_hash`, `purpose`, `attempt_count`, `consumed_at?`, `expires_at` |
| `refresh_tokens` | `id`, `user_id` FK, `family_id`, `token_hash` unique, `revoked_at?`, `revoked_reason?`, `replaced_by_token_id?`, `created_by_ip?`, `expires_at` |
| `password_reset_tokens` | `id`, `user_id` FK, `token_hash` unique, `requested_by_ip?`, `used_at?`, `expires_at` |
| `login_attempts` | `id`, `user_id?`, `email`, `ip_address`, `user_agent?`, `outcome` (`success`/`failed`/`locked`), `attempted_at` |

## UserDb

| Table | Columns |
|---|---|
| `user_profiles` | `id` (= identity Guid), `email` unique, `full_name`, `role`, `status`, `phone?`, `avatar_url?`, `created_at`, `updated_at` |
| `addresses` | `id`, `user_id` FK→profiles, `label`, `street`, `city`, `state`, `zip`, `country`, `is_default`, timestamps |
| `audit_logs` | `id`, `user_id` (subject), `actor_id`, `action`, `details?`, `created_at` |

## ProductDb

| Table | Columns |
|---|---|
| `categories` | `id`, `name`, `slug` unique, `parent_id?` self-FK, `sort_order`, timestamps |
| `products` | `id`, `name`, `slug` unique, `description`, `price`, `category_id` FK, `status` (`Draft/Active/Deleted`), `avg_rating`, `review_count`, `tags` (serialized list), `version` int (search ordering), `deleted_at?`, timestamps |
| `product_variants` | `id`, `product_id` FK, `sku` unique, `size?`, `color?`, `price`, `stock`, timestamps |
| `product_images` | `id`, `product_id` FK, `url`, `alt_text?`, `sort_order` |
| `stock_reservations` | `id`, `order_id` unique, `status` (`Reserved/Committed/Released/Expired`), `expires_at`, timestamps |
| `stock_reservation_items` | `id`, `reservation_id` FK, `variant_id`, `product_id`, `quantity`, `unit_price` |

## OrderDb

| Table | Columns |
|---|---|
| `orders` | `id`, `user_id`, `status` (`PendingPayment/Paid/Shipped/Delivered/Cancelled/Disputed`), `subtotal`, `discount`, `total`, `currency`, `coupon_code?`, `reservation_id?`, `payment_intent_id?`, address snapshot (`address_id`, `address_label`, `street`, `city`, `state`, `zip`, `country`), `tracking_number?`, `carrier?`, `cancel_reason?`, timestamps + `paid_at?/shipped_at?/delivered_at?/cancelled_at?` |
| `order_items` | `id`, `order_id` FK, `product_id`, `variant_id`, `product_name`, `variant_label`, `sku?`, `quantity`, `unit_price`, `line_total` |
| `order_status_history` | `id`, `order_id` FK, `from_status?`, `to_status`, `admin_user_id?`, `reason?`, `created_at` |
| `order_saga_states` | `id`, `order_id` unique FK, `state` (`AwaitingPayment/Completed/Failed/Expired`), `expires_at`, `completed_at?`, `failure_reason?`, timestamps |
| `idempotency_records` | `id`, `user_id`+`key` unique, `request_hash`, `order_id`, `response_json`, `created_at` |
| `outbox_messages` (MassTransit EF) | `sequence`, `envelope`, `occurred_at`, `processed_at?` — transactional outbox rows |

## PaymentDb

| Table | Columns |
|---|---|
| `payments` | `id`, `order_id`, `user_id`, `amount`, `currency`, `status` (`Pending/Succeeded/Failed/PartiallyRefunded/Refunded`), `provider` (`stripe`), `payment_intent_id?` unique, `client_secret?`, `last4?`, `failure_reason?`, timestamps + `succeeded_at?/failed_at?` |
| `refunds` | `id`, `payment_id` FK, `provider_refund_id?`, `amount`, `currency`, `reason?`, `status` (`Pending/Succeeded/Failed`), `completed_at?` |
| `stripe_webhook_events` | `id`, `stripe_event_id` unique, `event_type`, `processed_at` |
| `outbox_messages` | MassTransit EF outbox |

## NotificationDb

| Table | Columns |
|---|---|
| `notification_preferences` | `id`, `user_id` unique, `recipient_email?`, `email_order_updates`, `email_promotions`, `sms_alerts`, `updated_at` |
| `notification_logs` | `id`, `event_id`, `notification_type`, `user_id?`, `recipient`, `subject`, `channel` (`email`), `is_promotional`, `status` (`Pending/Sent/Failed/Skipped`), `provider_message_id?`, `error?`, `sent_at?` — unique on (`event_id`, `notification_type`, `recipient`) |

## Redis data model

| Key pattern | Type | TTL | Owner / notes |
|---|---|---|---|
| `cart:{user_id}` | Hash: field=variant Guid → JSON `{product_id, variant_id, quantity, price_snapshot, added_at}` | 7 days sliding | CartService; cleared on `CartCleared` |
| `user:profile:{user_id:N}` | String (JSON profile) | cache-managed | UserService; invalidated on update/status change |
| product catalog keys | String/sorted sets, version-prefixed | version-bumped | ProductService; invalidated on publish/update/delete |
| `rl:auth:{ip}`, `rl:user:{id}`, `rl:admin:{id}`, `rl:ip:{ip}` | Sorted set of timestamps | 60s window | Gateway sliding-window limiter (Lua) |

## Elasticsearch

| Item | Value |
|---|---|
| Index | `products_v1` (versioned; reindex swaps) behind alias **`products`** |
| Document | `id`, `slug`, `name`, `description`, `category_id`, `category_slug`, `price`, `tags[]`, `variants[{variant_id, sku, size, color, price, stock}]`, `version`, `updated_at` |
| Updates | `ProductCreated/Updated/Deleted` consumed idempotently; stale `version` writes ignored |

## MinIO / S3

| Bucket | Contents | Access |
|---|---|---|
| `products` | Originals + 300×300 (`thumb_300`) and 800×800 (`large_800`) WebP renditions, keyed by media key | Public read by key; uploads admin-only; presigned URLs for private reads |
| `avatars`, `banners` | Reserved buckets (created by MediaService initializer) | Same policy when enabled |
