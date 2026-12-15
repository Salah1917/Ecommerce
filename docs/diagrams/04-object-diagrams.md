# 04 — UML Object Diagrams

Concrete runtime snapshots (values illustrative, shapes exact).

## 1. Active multi-item checkout (`PendingPayment`, awaiting Stripe)

```mermaid
flowchart LR
  subgraph OrderDb
    O["Order :order_id=9f2…a1 status=PendingPayment total=1398.00<br/>reservation_id=res_77… payment_intent_id=pi_3P…"]
    I1["OrderItem iPhone 15 Pro ×1 @999.00"]
    I2["OrderItem Sony WH-1000XM5 ×1 @399.00"]
    S["OrderSagaState state=AwaitingPayment expires=+15min"]
    R["IdempotencyRecord key=chk_01… hash=9be2… response_json={order…}"]
    O --> I1
    O --> I2
    O --> S
    R -->|"points to"| O
  end
  subgraph ProductDb
    SR["StockReservation res_77… status=Reserved<br/>items: variant(iphone)×1, variant(sony)×1"]
  end
  subgraph PaymentDb
    P["Payment pay_41… status=Pending amount=1398.00<br/>intent=pi_3P… client_secret=pi_3P…_secret…"]
  end
  O -.->|"reservation_id"| SR
  P -.->|"order_id / payment_intent_id"| O
```

## 2. Redis cart & gateway rate-limit snapshot

```mermaid
flowchart LR
  subgraph Redis
    C["HASH cart:7c3…e2 TTL≈7d sliding<br/>field 41aa… = {product_id, quantity:2, price_snapshot:999.00, added_at}<br/>field 88bd… = {product_id, quantity:1, price_snapshot:399.00, added_at}"]
    RL1["ZSET rl:user:7c3…e2 members=[t-58s, t-41s, t-9s …] count=63/100"]
    RL2["ZSET rl:auth:203.0.113.9 members=[…] count=12/30"]
  end
  subgraph Gateway
    MW["GatewayRateLimitMiddleware<br/>remaining=37 reset=X-Request-Id=req_61…"]
  end
  C -.->|"read at checkout"| MW
  RL1 -.-> MW
  RL2 -.-> MW
```

## 3. Outbox event → notification delivery snapshot

```mermaid
flowchart LR
  subgraph ProductDbOutbox
    OB["outbox_messages envelope=ProductOutOfStock<br/>product=MacBook Air M3 variant=MBA3-13-256 stock=0 processed_at=set"]
  end
  subgraph NotificationDb
    NL1["NotificationLog type=product_out_of_stock recipient=admin@…<br/>channel=email status=Sent provider_msg_id=smtp_9…"]
    NL2["NotificationLog type=order_paid recipient=customer@…<br/>status=Skipped error=null pref.email_order_updates=false"]
    NP["NotificationPreference user=7c3…e2 email_order_updates=false email_promotions=true"]
  end
  OB -->|"consumed via MassTransit"| NL1
  OB -->|"OrderPaid consumed"| NL2
  NP -.->|"gates NL2"| NL2
```
