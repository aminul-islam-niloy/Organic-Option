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
- **BR-02** A customer cancels at once while the order is `PendingPayment`, or `Placed` and no shop has accepted
  it yet (BR-37). A paid card order becomes `PaymentStatus = RefundPending` (admin refunds).
- **BR-02a** Once a shop accepted, and only **until a rider accepts** (order `Placed`), the customer can only
  **request** cancellation with a reason (`CustomerOrder/RequestCancel`; one open request per order). The shops of the
  order and the admins are notified (`cancel_requested`). While the request is open no rider is searched: a pending
  offer is withdrawn, dispatch / worker retries / admin manual assignment skip the order, a rider cannot accept it. A
  shop of the order (`FarmerOrder/AnswerCancel`) or an admin (`AdminOrder/AnswerCancel`) approves — the whole order is
  cancelled as in BR-03 — or declines with a note the customer sees (`cancel_request_declined`). Nobody answered
  within `Shop.AcceptTimeoutMinutes` → declined automatically (worker `sales.cancel_request_expiry`,
  `cancel_request_expired`) and the rider search goes on. After a decline the customer may ask again.
  **Once a rider accepted (`RiderAssigned`, `OnDelivery`) the customer cannot cancel or request it at all** — only the
  rider can (BR-45); problems after delivery are complaints / returns (BR-44).
- **BR-44 (owner 2026-12-06; defaults until the owner changes them)** Complaints and returns, one per shop part of a
  delivered order, within `Complaint.WindowHours` (24) of delivery (`CustomerComplaint/Create`, items + quantities,
  reason, note, then 1–5 photos). Perishable goods ("kacha mal": categories with `IsReturnable = false`, the default)
  are **complaint-only** — no goods come back. A **return** is possible only when every item's category is returnable.
  The shop accepts or disputes (note required) — `FarmerComplaint/Answer`; an admin decides (`AdminComplaint/Decide`):
  reject with a note, or approve with who is at fault (platform / shop / rider / customer), the refund (≤ the items'
  value) and an action on the shop (none / warning / fine). The fine is taken from the farmer wallet at once; this many
  fines (`Complaint.FinesBeforeSuspension`, 3) within `Complaint.FineWindowDays` (90) suspend the shop. A complaint is
  refunded at once; a return waits until the shop (or an admin) confirms the goods are back. Refund → customer wallet;
  it is paid by whoever is at fault (farmer / rider wallet, else the platform). Return delivery charge: paid by the
  farmer when the shop is at fault, otherwise kept from the customer's refund. Rider pickup of returns: later (part I).
  A fine, refund or return charge may take a farmer / rider wallet below zero — a debt paid off by later earnings;
  the platform wallet may go negative (it pays refunds nobody else owes). Withdrawals still need the balance.
  Returnable by default: crops & grains, honey & oil, spices (admin can change per category). The customer sees
  refunds in `CustomerWallet/Get` + `Transactions`.
- **BR-46 (owner 2026-12-08; draft, defaults until the owner answers OD-7…OD-10 — not built yet, RQ-09)** Request
  order. A signed-in customer sends a list without choosing products or using the cart: per line a name (optional
  category), quantity, unit and the unit price they expect (> 0), up to `OrderRequest.MaxLines` (20) lines, a delivery
  address (saved or pin), a note and either "any shop nearby" (within `OrderRequest.RadiusKm`, shops that sell one of
  the requested categories) or one chosen shop; at most `OrderRequest.MaxOpenPerCustomer` (3) open requests.
  **Estimate** (also for guests, nothing saved): subtotal = Σ quantity × expected price; delivery = BR-14 with the
  category's delivery class (else from the unit) — for a chosen shop its distance, otherwise a range from the nearest
  to the farthest eligible open shop; total = subtotal + delivery. Always labelled an estimate. Shops get
  `order_request_new` and may **quote** within `OrderRequest.OpenHours` (24): per line can supply / quantity / unit
  price (optionally linked to one of their products); the delivery charge is computed by the API from the shop's
  location (BR-14), never typed. A quote is valid `OrderRequest.QuoteValidHours` (6). The customer accepts one quote →
  a normal order of that shop (BR-10…BR-17 except the cart): lines without a product reserve no stock, the shop order is
  accepted at once (BR-37 — the quote is the shop's yes), payment and dispatch as usual (BR-38 with the line weights);
  the other quotes close. The expected price is only a guide (OD-8). Unanswered requests and quotes expire (worker
  `sales.order_request_expiry`); the customer may cancel an open request at any time.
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
  `Delivery(Assigned)`, order `RiderAssigned` (ShopOrders are already `Preparing`/`ReadyForPickup` — BR-37); notifies farmers and customer. A unique
  index on `Deliveries.OrderId` guarantees one rider per order.
- **BR-35** Decline or expiry (worker every 10 s): offer `Declined/Expired`, next rider is tried immediately.
- **BR-36** No eligible rider: retry every 60 s; after `Dispatch.MaxAttempts` offers or 30 minutes the admins
  get an alert; admin can assign a rider manually or cancel.
- **BR-37** Shop acceptance (standard flow, 2026-12-06): a new order (after payment for card orders) waits for
  every shop in it — ShopOrder `Pending` ("waiting for the shop"), the farmer gets "new order". Accept →
  `Preparing`, `AcceptedAt` set, customer notified "shop confirmed"; the rider search (BR-30…) starts only when
  **no** ShopOrder of the order is `Pending` (also for admin manual assignment). Reject (reason required) or no
  answer within `Shop.AcceptTimeoutMinutes` (default 10, clock from the order's latest move to `Placed`; worker
  job `sales.shop_accept_expiry` every 30 s) cancels the **whole** order through `CancelAsync` (stock back, a
  paid order becomes `refund_pending`); customer gets "not confirmed" with the shop and reason, the other shops
  "cancelled". Mark ready and release need an accepted ShopOrder; a re-dispatch puts released ShopOrders back to
  `Preparing`, never to `Pending`.
- **BR-38** Bag fit: the order's load decides the rider bag. Load (kg) = kg and litre as they are, grams / 1000,
  pieces × `Dispatch.LoadKgPerPiece` (0.5), dozens × `Dispatch.LoadKgPerDozen` (0.75). Up to
  `Dispatch.BagMediumMaxKg` (8) a medium bag, up to `Dispatch.BagLargeMaxKg` (20) a large bag, above that — or any
  livestock item (category delivery class) — a container. A rider is eligible only when the bag of the shift fits
  (container ⊇ large ⊇ medium); among eligible riders the nearest gets the offer (BR-32).
  Load, bag and BR-47's cold-box need are worked out once at the first rider search and stored on the order
  (`Orders.LoadKg`, `RequiredBag`, `NeedsColdBox`), so retries cost one indexed rider query each.
- **BR-47 Cold chain (owner 2026-12-08)** Riders declare a cold (insulated / frozen) box per shift (`HasColdBox`, like
  the bag). An order **needs a cold box** only when a product with `RequiresPreservation` travels further than
  `Dispatch.ColdBoxMinDistanceKm` (5 km, shop → customer); then only cold-box riders get the offer (no fallback: the
  order waits, admins are alerted after `Dispatch.MaxAttempts`, manual assignment stays possible). Short trips go in any
  bag. For orders that do not need the box, cold-box riders count `Dispatch.ColdBoxSparePenaltyKm` (1.5 km) further
  away so they stay free for cold orders. Offers and the active delivery show `needsColdBox`.
  One pending offer per rider is enforced by a unique partial index (`UX_DeliveryOffers_RiderId_Pending`): two
  dispatchers can never put two offers on one rider; the loser retries next round.
- **BR-48 Freshness timer (owner 2026-12-08)** When a shop accepts an order with perishable (category not returnable)
  or cold goods, `ShopOrders.HandOverBy` = accepted + `Shop.FreshHandOverMinutes` (45); the farmer board shows the
  countdown until release. Past it, worker `sales.fresh_handover_reminder` (every 60 s, 200 per run, partial index)
  sends one `hand_over_due` reminder to the farmer and the admins.

## 5. Delivery

- **BR-40** Farmer releases a ShopOrder only when it was accepted (BR-37) and a rider is assigned; release sets `ReleasedAt`; when every
  ShopOrder of the order is released → order `OnDelivery`, delivery `PickedUp`, customer notified "on the way".
- **BR-41** Rider confirms delivery (with the customer's OTP when `Delivery.RequireOtp = true`): delivery
  `Delivered`, order `Delivered`, ShopOrders `Delivered`, COD payment recorded, wallet postings (BR-50), rider
  free for new offers, customer invited to review each shop.
- **BR-42** Rider reports failure with a reason → order `DeliveryFailed`; admin decides (re-dispatch, return to
  shop, cancel + restock). No wallet postings happen for failed deliveries.
- **BR-45** Rider cancel (owner 2026-12-06). After accepting, the rider can give the delivery up only for a reason
  (`RiderDelivery/Cancel`, `RiderCancelReason` + optional note, stored on `Deliveries.CancelReason`):
  - `accident` — any time. The rider's shift ends (no new offers). Nothing handed over yet → the delivery row is
    removed, the order goes back to `Placed` and the next rider is searched at once (customer, shops and admins get
    `order_rider_changed`). Goods already on board → as below.
  - `wrong_product` — wrong or bad product from the shop, only before the pickup is complete (delivery `Assigned`).
    Shop at fault.
  - `items_lost` — goods lost after they were handed over. Rider at fault.
  Every case except the accident before pickup makes the delivery `Failed` and the order `DeliveryFailed` (BR-42):
  customer, shops and admins are told the reason and an admin decides (re-dispatch, cancel + refund). The reason tells
  who is at fault for the fines / deductions of BR-44 (applied by the admin, part J). No wallet postings happen here.
- **BR-43** While on shift the rider app sends its location every 15–30 s (`POST /api/RiderShift/Location`);
  the customer sees the rider position (live `RiderLocation`) from rider assigned — on the way to the shop — until
  delivered, with an ETA (to the shop + to the customer while collecting; straight to the customer once on delivery).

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
