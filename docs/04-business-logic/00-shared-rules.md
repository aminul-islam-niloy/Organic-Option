# 04.0 — Shared business rules

Rules used by more than one app. Every rule has a code (`BR-xx`) so tests, handlers and tickets can refer to it.

## 1. Order lifecycle

```mermaid
stateDiagram-v2
  [*] --> PendingPayment: checkout with Card
  [*] --> Placed: checkout with COD
  PendingPayment --> Placed: payment succeeded (webhook)
  PendingPayment --> Cancelled: customer cancels / payment expired (30 min)
  Placed --> RiderAssigned: rider accepts offer
  Placed --> Cancelled: customer/admin cancels, or no rider after MaxAttempts and admin cancels
  RiderAssigned --> OnDelivery: every ShopOrder released by its farmer
  RiderAssigned --> Cancelled: admin cancels (before any release)
  OnDelivery --> Delivered: rider confirms delivery
  OnDelivery --> DeliveryFailed: rider reports failure (customer unreachable/refused)
  Delivered --> [*]
```

ShopOrder (one per shop in an order): `Pending → Preparing (rider assigned) → ReadyForPickup (farmer, optional)
→ Released (handed to rider) → Delivered`; `Cancelled` with the order.

- **BR-01** Every status change writes an `OrderStatusHistories` row and a notification to the affected parties.
- **BR-02** A customer may cancel while the order is `PendingPayment`, `Placed` or `RiderAssigned` and no
  ShopOrder is `Released`. A paid card order becomes `PaymentStatus = RefundPending` (admin refunds).
- **BR-03** Cancelling restores stock (`StockMovement SaleCancelled`) and cancels pending offers and the delivery.

## 2. Checkout and pricing

- **BR-10** The cart may contain products from several shops; the order is split into one `ShopOrder` per shop.
- **BR-11** A product is orderable only if: product `Active` and `IsAvailable`, not expired (`ExpiresAt > now`),
  shop `Active` and `IsOpen`, quantity ≥ `MinOrderQuantity` and ≤ `StockQuantity`.
- **BR-12** Unit price at checkout = `UnitPrice × (1 − DiscountPercent/100)`, rounded to 2 decimals; prices are
  snapshotted into `OrderItems` (later product edits do not change existing orders).
- **BR-13** Stock is reserved at checkout: `StockQuantity −= qty`, `SoldQuantity += qty`, `StockMovement Sale`,
  all in the same transaction as the order; a concurrent update (xmin conflict) is retried once, then the
  customer gets "stock changed, please review your cart".
- **BR-14 Delivery charge** (legacy-compatible, rules from `config.DeliveryChargeRules`):
  1. For each shop: `d = haversine(delivery location, shop location)` in km.
  2. `base(d)`: ≤5 → 50, ≤10 → 100, ≤20 → 150, ≤50 → 200, >50 → 300.
  3. For each item, `extra(item)` by category delivery class and unit:
     - `Livestock` sold per `Item` → `qty × 1000`.
     - `Liquid` class or `Liter` unit → ≤5: 0, ≤40: 50, ≤100: 100, ≤500: 300, ≤1000: 500, >1000: 800.
     - everything else (`Item`, `Kg`, `Gram` converted to kg, `Dozen` as items) → ≤5: 0, ≤40: 50, ≤100: 100,
       ≤500: 200, ≤1000: 400, >1000: 600.
  4. `shopCharge = max over items(base(d) + extra(item))`.
  5. `order.DeliveryCharge = Σ shopCharge`; `ShopOrder.DeliveryCharge = shopCharge`.
  The checkout screen calls a **quote** endpoint that runs exactly the same calculator.
- **BR-15** Delivery location comes from the chosen saved address (or a one-off pin); it is required.
- **BR-16** Order number from a PostgreSQL sequence: `OO-yyMMdd-NNNNNN`.
- **BR-17** `DeliveryOtp` (4 digits) is generated per order and shown only to the customer.

## 3. Payment

- **BR-20** COD: order goes straight to `Placed`; rider collects `Order.Total` on delivery; `Payment(Cash,
  Succeeded)` recorded at delivery confirmation.
- **BR-21** Card (Stripe Checkout): order `PendingPayment`; API creates a Checkout Session in **BDT minor
  units** (`amount × 100`) and returns `CheckoutUrl`; the **webhook** (`checkout.session.completed`, signature
  verified) marks `Payment Succeeded`, `PaymentStatus Paid`, order `Placed` and starts dispatch. The success
  redirect only shows a status page; it never changes data.
- **BR-22** Unpaid `PendingPayment` orders older than 30 minutes are cancelled by the worker (stock restored).
- **BR-23** Mobile banking (SSLCommerz hosted page: bKash/Nagad/Rocket/cards, sandbox in dev): order `PendingPayment`;
  `CustomerPayment/CreateSession` returns the gateway URL; SSLCommerz posts to `PaymentWebhook/SslCommerzReturn` (browser,
  then redirect to the app) and `PaymentWebhook/SslCommerzIpn` (server). Both re-validate `val_id` with the SSLCommerz
  validation API and require the validated amount to equal the payment amount.
- **BR-24** Currency is Bangladeshi taka only (BDT, ৳); amounts carry no currency field.

## 4. Dispatch (rider offers)

- **BR-30** Dispatch starts when an order becomes `Placed`. The **pickup anchor** is the shop of the first
  ShopOrder (the one with the highest subtotal when there are several).
- **BR-31** Eligible riders: role `rider`, `RiderProfile.VerificationStatus = Approved`, user `Active`,
  `IsOnShift`, no active delivery, `Wallet.CashInHand ≤ Rider.CashInHandLimit`, location updated within the last
  10 minutes, within `Dispatch.SearchRadiusKm` of the anchor shop, and not already offered this order
  (declined/expired).
- **BR-32** The nearest eligible rider gets one `DeliveryOffer` (`ExpiresAt = now + OfferTimeoutSeconds`), pushed
  by SignalR and stored as a notification. Only one pending offer per order and per rider at a time.
- **BR-33** Offer content: shop name(s) and addresses, customer area (exact address only after accept), distance
  rider→shop and shop→customer, ETA `= distance / AverageSpeedKmh × 60 + HandlingMinutes`, estimated earning
  `= DeliveryCharge × RiderSharePercent / 100`, item summary, COD amount to collect.
- **BR-34** Accept: offer must be `Pending` and not expired, order still `Placed`, rider still eligible. Creates
  `Delivery(Assigned)`, order `RiderAssigned`, ShopOrders `Preparing`; notifies farmers and customer. A unique
  index on `Deliveries.OrderId` guarantees one rider per order.
- **BR-35** Decline or expiry (worker every 10 s): offer `Declined/Expired`, next rider is tried immediately.
- **BR-36** No eligible rider: retry every 60 s; after `Dispatch.MaxAttempts` offers or 30 minutes the admins
  get an alert; admin can assign a rider manually or cancel.

## 5. Delivery

- **BR-40** Farmer releases a ShopOrder only when a rider is assigned; release sets `ReleasedAt`; when every
  ShopOrder of the order is released → order `OnDelivery`, delivery `PickedUp`, customer notified "on the way".
- **BR-41** Rider confirms delivery (with the customer's OTP when `Delivery.RequireOtp = true`): delivery
  `Delivered`, order `Delivered`, ShopOrders `Delivered`, COD payment recorded, wallet postings (BR-50), rider
  free for new offers, customer invited to review each shop.
- **BR-42** Rider reports failure with a reason → order `DeliveryFailed`; admin decides (re-dispatch, return to
  shop, cancel + restock). No wallet postings happen for failed deliveries.
- **BR-43** While on shift the rider app sends its location every 15–30 s (`POST /api/RiderShift/Location`);
  the customer sees rider position while the order is `OnDelivery`.

## 6. Money (wallet ledger)

- **BR-50 Postings on `Delivered`** (single transaction, `WalletTransactions` row per movement):
  - Farmer wallet (per ShopOrder): `+ FarmerEarning` where `FarmerEarning = Subtotal − Discount − Commission`,
    `Commission = Subtotal × Commission.FarmerPercent / 100`.
  - Platform wallet: `+ Commission` and `+ (DeliveryCharge − RiderEarning)`.
  - Rider wallet: `+ RiderEarning` to `Balance`; for COD also `CashInHand += Order.Total` (`CashCollected`).
- **BR-51** Withdrawals only from `Balance` (never `CashInHand`). Amount ≥ `Withdrawal.MinAmount` and
  ≤ `Balance − pending withdrawals`. One pending request per wallet.
- **BR-52** Withdrawal flow: `Pending → Approved → Paid` (admin records payout reference; balance is debited at
  **Paid**) or `Rejected/Cancelled`.
- **BR-53** Rider COD settlement: rider submits a `CashDeposit` (bKash/bank/cash at office); admin confirms →
  `CashInHand −= amount` (`CashDeposited`). Admin may also settle by netting: debit rider `Balance` and reduce
  `CashInHand` by the same amount.
- **BR-54** Balances are changed only through the ledger service; `Wallets` use xmin concurrency.

## 7. Catalog, inventory and shops

- **BR-60** A farmer has one shop (MVP). Shop is `PendingApproval` until an admin approves the farmer profile;
  products can be prepared but are invisible to customers until the shop is `Active`.
- **BR-61** Product images: up to 6, jpeg/png/webp (checked by magic bytes), ≤ 10 MB each, stored via `IFileStorage` (S3-compatible: SeaweedFS locally); first image = primary.
- **BR-62** `ExpiresAt` must be in the future at creation (legacy rule). The worker sets `Status = Expired` when
  it passes and notifies the farmer 24 h and 2 h before expiry (time-based inventory, report §5.3.5).
- **BR-63** Restock/adjust creates a `StockMovement`; sold/unsold/time-based reports are computed from movements
  and order items.
- **BR-64** Nearby shops: `Active` shops within `Shop.NearbyRadiusKm` (default 7 km) of the given point, sorted
  by distance; anonymous users pass a point, signed-in users default to their default address.
- **BR-65** Shop rating = average of visible reviews; recomputed when a review is added/hidden.

## 8. Reviews, favorites, content, notifications

- **BR-70** A customer can review a shop once per delivered order containing that shop; rating 1–5, comment ≤ 1000.
- **BR-71** Favorites are per customer and shop (no duplicates).
- **BR-72** Blog posts are written by admins (and approved farmers in phase 2); `Audience` decides which apps
  show them; only `Published` posts are public.
- **BR-73** Market prices are maintained daily by admins and shown in all apps.
- **BR-74** Notifications: stored in DB (text rendered in the recipient's language), pushed via SignalR group
  `user:{sub}` and FCM to the user's registered devices (offers are data-only high-priority pushes so the rider app can
  show the 60 s offer screen).

| Event | Customer | Farmer | Rider | Admin |
|---|---|---|---|---|
| Order placed | ✓ confirmation | ✓ new order (per shop) | | |
| Offer created | | | ✓ (60 s) | |
| Rider assigned | ✓ | ✓ prepare | | |
| ShopOrder released | | | ✓ pickup confirmed | |
| On delivery | ✓ track | | | |
| Delivered | ✓ review prompt | ✓ revenue credited | ✓ earning credited | |
| Delivery failed | ✓ | ✓ | | ✓ |
| No rider found | ✓ delay notice | | | ✓ alert |
| Product expiring | | ✓ | | |
| Withdrawal approved/paid/rejected | | ✓ | ✓ | |
| Withdrawal requested, cash deposit submitted | | | | ✓ |
| Farmer/rider approved/rejected | | ✓ | ✓ | |
