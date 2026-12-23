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
  refunded at once; a return waits until the shop (or an admin) confirms the goods are back and says how much of each
  item is good enough to sell again (`Restock`, `StockMovement Returned`; not more than was returned). Refund → customer wallet;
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
- **BR-03** Cancelling restores stock (`StockMovement SaleCancelled`) and cancels pending offers and the delivery. The
  products are locked first, so many cancels at the same moment all count, and a second cancel changes nothing (BR-82).

## 2. Checkout and pricing

- **BR-10** The cart may contain products from several shops; the order is split into one `ShopOrder` per shop.
- **BR-11** A product is orderable only if: product `Active` and `IsAvailable`, not expired (`ExpiresAt > now`),
  shop `Active` and `IsOpen`, quantity ≥ `MinOrderQuantity` and ≤ what is free for this customer (`StockQuantity` minus
  what is kept in other customers' carts, BR-82).
- **BR-12** Unit price at checkout = `UnitPrice × (1 − DiscountPercent/100)`, rounded to 2 decimals; prices are
  snapshotted into `OrderItems` (later product edits do not change existing orders).
- **BR-13** Stock leaves the shop when the order is placed: `StockQuantity −= qty`, `SoldQuantity += qty`,
  `StockMovement Sale`, all in the same transaction as the order, with the products locked (BR-82). Before that the cart
  only keeps goods for a time. `PlaceOrder` carries a `ClientRequestId`: the same id again returns the first order.
- **BR-82 Cart holds (owner 2026-12-23)** Goods in a cart are kept for the customer for `Cart.HoldMinutes` (15; 0 = off),
  from opening the checkout for `Cart.CheckoutHoldMinutes` (10), never longer than both together without a new "keep for
  me again".
  1. A hold is only a time on the cart line (`CartItems.HeldUntil`). It is **never** taken from `StockQuantity`, so it
     ends by itself: no job has to give anything back and nothing can get lost. Free for a customer = stock − running
     holds of the others.
  2. First come, first served: with 10, 5 or 1 left and 100 customers at once exactly 10, 5 or 1 get the goods. The
     others get 409 with the reason (`CartProblemType`: sold out, only N left, in other customers' carts …).
  3. Changing the quantity does not start the time again; taking less is always possible. When the time is over the line
     stays in the cart and may be kept again if the goods are still there.
  4. Every stock change (order, cancel, return, farmer) goes through `IStockService` inside one transaction
     (`ITransactionRunner`). Lock order: the customer's cart → products sorted by id → shops, so checkouts with the same
     products in another order cannot block each other for ever. Waiting longer than 5 s → 409 "please try again".
  5. The farmer's stock always wins: if the farmer lowers it, the newest holds that no longer fit end first.
  6. A line shows its price of today, the price when it was added if it changed, and what the discount saves.
  7. Cart lines nobody touched for `Cart.KeepDays` (30) are removed (worker `sales.cart_cleanup`).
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
  get an alert; admin can assign a rider manually or cancel. After `Dispatch.StopAfterAttempts` tries the automatic
  search stops (the order stays `Placed`) and the admins are told once; assigning or re-dispatching starts it again.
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
    `Commission = (Subtotal − Discount) × the shop's own % / 100` (BR-86).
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
- **BR-75 Information pages and help centre (owner 2026-12-22)** Terms, privacy policy, refund policy, about and the
  FAQ are admin-managed per app (`Audience` flags customer / farmer / rider), English + Bangla, markdown. For one
  address (slug) the page written for fewer apps wins (rider terms over shared terms). Unpublished pages and questions
  are hidden. The seeded texts are a starting point — the owner (and a lawyer) must review them before launch.
- **BR-76 Shop notice** A shop may show one notice (≤ 1000 characters: delivery days, minimum quantities, packing …) on
  its shop page, product pages and its group in the cart. No phone numbers for selling outside the app.
- **BR-77 Product moderation** Every new listing, every change of name / description / category and every new photo
  puts the product in the admin's review queue (`ReviewedAt` empty). Names and descriptions are checked against the
  setting `Catalog.BannedTerms` (English: whole words, plural allowed; Bangla: start of a word, suffixes allowed);
  hits only flag the product — an admin decides. Admins can correct name, description and category (the farmer gets
  the note), block with a reason (hidden from customers; the farmer cannot edit it) and unblock; the farmer is notified
  each time. Editing a product sends it back to the queue.
- **BR-78 Live tracking (backend BE-126; app maps next)** After pickup the customer sees the rider on the road route from the
  shop to the address (passed part coloured); the rider gets the shortest road route to the shop and on to the
  customer, re-planned when they leave it. Routes come from our own router (OSRM on OpenStreetMap data) through the
  API, so locations never go to third parties. When the rider is within `Delivery.NearbyNotifyMeters` (400 m) of the
  address the customer gets one `rider_nearby` notification per delivery. The rider can call the customer from the
  delivery screen. Shops still to visit are taken in the order with the least total travel time (all orders tried up
  to 7 shops); a rider more than 75 m from the planned road gets a new route from where they are. Arrival times use
  the router's time but never a speed above `Dispatch.AverageSpeedKmh`, plus `Dispatch.HandlingMinutes` per shop.
- **BR-79 Farmer aid, rider tips, news & offers** Admin-written posts per app: farmers get categories such as
  diseases & remedies, seeds / medicine / tools, farming tips and farmer aid, tagged with a branch of agriculture
  (rice & crops, vegetables, fruits, fisheries, livestock, poultry, dairy, beekeeping); riders get delivery tips and
  ways to earn more; customers get news and offers. Admins also publish price ranges of farm inputs and services
  (`AgriInputPrices`: crop medicine, fertilizer, seed, feed, animal medicine, tools, machine rent, services). Feedback
  can be sent by guests and signed-in users.
- **BR-80 Expiry reminders and notification settings** A farmer is reminded once per expiry time
  (`Product.ExpiryReminderSentAt`, reset when the expiry changes) a number of hours before a product expires: the
  shop's own `ExpiryReminderHours`, else the setting `Catalog.ExpiryReminderHours` (24). Users may mute groups of
  notifications (product alerts, money, reviews, news); orders, rider offers and account notices are never muted.
- **BR-83 Help centre and customer service (owner 2026-12-23)** Every app has a help icon in its top bar: questions and
  answers, news / tips, terms and privacy (all edited by the admin, English + Bangla), and **Write to us**.
  1. A request gets a number `HC-000001` and is a chat. Status: `open` (we must answer) → `answered` → `resolved` →
     `closed`. When the person writes again it is open again; a closed one takes no more messages (409).
  2. Guests of the customer app write with name and e-mail. The link in the e-mail carries a key that opens only this
     request (`AccessKey`, stored encrypted); the app keeps the key and takes it out of the address. No photos for guests.
  3. Topic "Safety & rules" starts with high priority. The queue shows urgent, then high, then the oldest message first.
  4. New line from the person: the assigned member is told; nobody assigned → everybody in customer service; nobody
     there → the admins. A notification comes for the first unread line only; the chat itself is live
     (`SupportMessage`). Guests get the answer by e-mail.
  5. Team notes are never sent to the person. The person may mark a request as solved and give 1–5 stars.
  6. At most 10 open requests per person or guest e-mail, 20 photos per request.
  7. After `Support.AutoCloseDays` (7) quiet days an answered request counts as solved and a solved one is closed
     (worker `content.support_auto_close`, every hour).
  8. Role `support` (customer service) signs in to the admin app and sees requests and feedback only; everything else
     answers 403. A super-admin gives and takes the role or invites a new member (link to set the password by e-mail).
  9. Opening hours, phone and e-mail are settings; an empty phone or e-mail is not shown.
- **BR-84 Reports on screen, on paper and as files (owner 2026-12-23)** Every app has the same report page: choose a report
  and a period, look at it, print it, save it as CSV or PDF. One table (`ReportModel`) is the source of all four.
  1. Farmer: orders, sales by day, sales by product, wallet statement, withdrawals, product list, stock changes. Rider:
     deliveries, wallet, withdrawals, cash deposits. Customer: orders, bought products, wallet. Admin: orders, sales by
     day / shop / product, products, rider earnings, payments, withdrawals, cash deposits; some for one shop only.
     Everybody else's report: 422 or 403. The owner of the data always comes from the login, never from the request.
  2. Days are Bangladesh days, first and last included, at most 366. Without days: the last 30.
  3. Orders count by the day they were placed, sales by the day they were delivered. Cancelled orders are listed without
     amounts, so they are in no total.
  4. Account numbers show only the last four digits.
  5. At most 5,000 rows on the screen and in the PDF (then "choose a shorter period"), 50,000 in the CSV.
  6. CSV: UTF-8 with BOM (Excel shows Bangla), plain numbers and ISO days; a text that begins like a formula gets a `'`.
  7. Order slip: one order on paper. The farmer's slip has only the goods of the own shop.
- **BR-85 Product import (owner 2026-12-23)** A farmer (own shop) or an admin (any shop) brings products in from a CSV file:
  the sample file, a product list saved from this app, or a table of the old site (English or Bangla column names, comma,
  semicolon or tab, Bangla digits). Needed columns: name, category, unit, price.
  1. First a check of every line: new, update, left as it is, or mistake with the reason and the line number. Nothing is saved.
  2. Then everything is written in one transaction, or nothing. Lines with mistakes stop it unless "only the correct lines"
     is chosen. A product with the same name is changed only when "update" is chosen.
  3. New products are not on sale until the farmer says so (or chooses "put on sale at once") and wait for the admin's check
     (BR-77). Missing or past best-before dates become today + N days (7).
  4. At most 1,000 products and 2 MB per file. Photos are not imported; Excel files are saved as CSV first.
- **BR-86 Commission and agreement (owner 2026-12-23)** Every shop has its own commission % (on the goods after discount) and
  every rider an own share % of the delivery charge.
  1. The first value comes from the settings; the admin can set another one at the approval and change it later from a chosen
     day. The history is kept. A change that is worse for the person starts at least `Agreement.NoticeDays` (7) days later and
     is announced; a better one may start at once.
  2. The shop's percent at the delivery and the rider's percent when the order is taken are stored on the order; finished
     orders never change. It is taken at the delivery, so every later withdrawal already has the right amount.
  3. Farmer and rider sign an agreement (full name, drawn signature, consent). It is stored with version, percent, time, IP
     address and a frozen copy of the text; only the person and admins can open it or save it as PDF. A new percent or a new
     version of the text needs a new signature.
  4. With `Agreement.Required` on, no valid signature means: the shop is closed, no order can be accepted, no product goes on
     sale, the rider cannot go online. A running delivery is not interrupted. Signing opens the shop again.
  5. Not multi-tenant: one marketplace; everybody reads only the data of the own shop or rider id.
- **BR-87 Coupons (owner 2026-12-23)** One coupon per order, always priced by the server (quote and order).
  1. Kinds: percent (1–90 %, optional highest amount), fixed amount (the smallest order must be at least that high), free
     delivery (platform only, optional highest amount).
  2. **Who pays.** A farmer's coupon counts for the own shop and lowers what the shop gets; the commission is taken from the
     lower price. An admin's coupon (all shops or one) is paid by the platform: farmer and rider earn as without it, and the
     platform wallet gets a `coupon_cost` row at the delivery.
  3. Conditions: smallest amount of the goods it counts for (after product discounts), chosen products, first order only,
     first and last day (Bangladesh), uses in total and per customer. At most one year long.
  4. Uses are counted from the orders, under a lock on the coupon: the last use goes to exactly one customer. A cancelled
     order gives its use back.
  5. A coupon that cannot be used shows the reason ("Add ৳100 more to use it"). An order never goes through at a higher
     price than shown: if the coupon stopped in the meantime, the order is refused (409) and the customer sees the new price.
  6. The saving is kept per product line, so a refund (BR-44) is at most what the customer paid.
  7. "Shown to customers" puts it on the shop page (platform coupons: home page); hidden ones work only with the code.
     A used coupon cannot be deleted, only stopped. An admin can stop, start or delete any coupon.
  8. When nothing is left to pay, only cash on delivery can be chosen.
- **BR-88 Flash sale and campaigns (RQ-12, 2026-12-24)** A lower price for a product for a short time.
  1. The price is worked out in one place (`SaleRules.Price`) for lists, product page, cart, quote and order. A sale does not
     add up with the product's own discount: the lower price counts. A coupon (BR-87) counts on top of the sale price.
  2. Optional limits: quantity for this price, and quantity per customer. More can be bought; the part above the limit costs
     the normal price (one line, "4 kg at ৳60, 2 kg at ৳90"). What is sold is counted from the orders under the product
     lock, so it cannot be oversold; a cancelled order gives its part back.
  3. A real saving: at least 5 % (campaign: its own smallest percent) under the lowest normal price of the last 7 days, at
     most 90 % off the list price.
  4. 15 minutes to 31 days, start within 90 days. Two sales of a product never overlap (409).
  5. While it runs the price only goes down and the limits only go up. Stopping is final; deleting only while nobody bought.
  6. Campaigns are made by an admin (en + bn, smallest percent, last time to join, start, end). Shops join with their own
     products and pay the lower price themselves; the joined sales follow the times of the campaign.
  7. Starting, ending and selling out need no job. The worker (`catalog.sale_upkeep`, every minute) only sends messages:
     to customers who saved the product (`sale_started`), to the shop when it is over (`sale_ended`), to shops when a
     campaign can be joined (`sale_campaign_open`).
  8. An order never goes through at a higher price than shown: 409 and the new price, as with coupons.
- **BR-81 Farmer insights** Statistics on the shop's own delivered orders, no ML / AI model (owner). Bangladesh days.
  Forecast: needs 5 days with sales; from 4 weeks of history exponential smoothing with a weekly season, before that the
  mean of the last 2 weeks; range about 80 %. At risk: selling time ends within 72 h and at least 20 % would be left at
  the last 14 days' sales; suggested discount 10–50 % by that share. Restock: under 3 days of stock and it runs out
  before its selling time ends. Best sellers: A = first 80 % of sales, B = to 95 %, C = rest. Shop score (90 days, from
  5 orders): rating 35, accepted orders 30, no complaints 20, time to accept 15; parts without data are left out.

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
