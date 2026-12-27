# 04.0 — Shared business rules

One order from start to end through the three apps: [`05-order-cycle.md`](05-order-cycle.md).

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
- **BR-02a** Once a shop accepted, and **until the first goods leave a shop** (order `Placed` or `RiderAssigned`; changed
  2026-12-27), the customer can only **request** cancellation with a reason (`CustomerOrder/RequestCancel`; one open request per order). The shops of the
  order, the rider who is on the way and the admins are notified (`cancel_requested`). While the request is open no rider is searched: a pending
  offer is withdrawn, dispatch / worker retries / admin manual assignment skip the order, a rider cannot accept it. A
  shop of the order (`FarmerOrder/AnswerCancel`) or an admin (`AdminOrder/AnswerCancel`) approves — the whole order is
  cancelled as in BR-03 — or declines with a note the customer sees (`cancel_request_declined`). Nobody answered
  within 10 minutes (or `Shop.AcceptTimeoutMinutes`, when that is less) → declined automatically (worker `sales.cancel_request_expiry`,
  `cancel_request_expired`) and the rider search goes on. After a decline the customer may ask again.
  A shop that hands its goods over while a request is open answers it with "no": the goods have left. A yes while a rider is on
  the way pays the rider for the trip (BR-111). **Once goods have left a shop the customer cannot cancel or request it** — only the
  rider can give up (BR-45) or an admin cancel (BR-110); problems after delivery are complaints / returns (BR-44).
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
  farmer when the shop is at fault, otherwise kept from the customer's refund. How the goods get back to the shop: BR-110.
  A fine, refund or return charge may take a farmer / rider wallet below zero — a debt paid off by later earnings;
  the platform wallet may go negative (it pays refunds nobody else owes). Withdrawals still need the balance.
  Returnable in the local database (2026-12-26): crops & grains and spices; honey & oil is complaint only there. The admin sets it per category. The customer sees
  refunds in `CustomerWallet/Get` + `Transactions`.
- **BR-46 Request order (owner 2026-12-08; built 2026-12-24, RQ-09; the defaults of OD-7…OD-10 apply until the owner
  answers)** A signed-in customer sends a list without choosing products or using the cart: per line a name (optional
  category), quantity, unit and the unit price they expect (> 0), up to `OrderRequest.MaxLines` (20) lines, a delivery
  address (saved or pin), a note and either "any shop nearby" (within the distance the customer chose, 0.5 to 50 km, kept with
  the request as `RadiusKm`; without a choice `OrderRequest.RadiusKm`, 7 km; shops that sell one of the requested categories) or one chosen shop; at most `OrderRequest.MaxOpenPerCustomer` (3) open requests.
  **Estimate** (also for guests, nothing saved): subtotal = Σ quantity × expected price; delivery = BR-14 with the
  category's delivery class (else from the unit) — for a chosen shop its distance, otherwise a range from the nearest
  to the farthest eligible open shop; total = subtotal + delivery. Always labelled an estimate. Shops get
  `order_request_new` and may **quote** within `OrderRequest.OpenHours` (24): per line can supply / quantity / unit
  price (optionally linked to one of their products); the delivery charge is computed by the API from the shop's
  location (BR-14), never typed. A quote is valid `OrderRequest.QuoteValidHours` (6). The customer accepts one quote →
  a normal order of that shop (BR-10…BR-17 except the cart): lines without a product reserve no stock, the shop order is
  accepted at once (BR-37 — the quote is the shop's yes), payment and dispatch as usual (BR-38 with the line weights);
  the other quotes close. The expected price is only a guide (OD-8). Unanswered requests and quotes expire (worker
  `sales.order_request_expiry`, every minute); the customer may cancel an open request at any time, an admin may cancel an
  abusive one. A shop has one quote per request and can change it until it is accepted. Delivery time, one shop, a hub and
  the order without a second tap: BR-105.
  **The shop's own name for the goods (owner 2026-12-25):** per line the shop may write what it really gives, for example the
  brand or model (at most 150 letters; `OrderRequestQuoteItems.Name`). Both sides see it next to the asked name, and it is
  the name in the order. Empty = as asked. With one of the shop's products the product's own name counts. An offer in which
  the shop wrote another name never becomes an order by itself: the customer looks at it first.
  The own shop of a hub (BR-107) gets the lists for its hub and the lists for shops nearby, whatever the category is.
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
  4. `shopCharge = base(d) + largest extra(item) + Σ other extras × (1 − reduction)` (BR-89; with the default reduction of
     100 % this is the old rule `max over items(base(d) + extra(item))`).
  5. `order.DeliveryCharge = Σ ShopOrder.DeliveryCharge`. With one shop that is `shopCharge`. Several shops: BR-98.
  The checkout screen calls a **quote** endpoint that runs exactly the same calculator.
- **BR-89 Further products of one shop, live charge (RQ-03, RQ-04)** One trip carries all goods of a shop, so only the
  product with the largest extra charge pays it in full. Each further product pays its own extra charge minus
  `Delivery.FurtherItemDiscountPercent` (100 = free, the default; an admin sets 0–100). The distance is charged once per
  shop, and once for all shops that go in one delivery (BR-98). The app shows the charge while the customer fills the cart and on the product page
  (`PublicCatalog/DeliveryEstimate`: position + cart lines + optionally one more product, no login, nothing saved). It uses
  the same calculator as the checkout; the final charge depends on the address chosen there.
- **BR-98 Shops close to each other go in one delivery (BE-145, 2026-12-25)**
  1. *Groups* (`DeliveryPlanner`): the shop with the highest subtotal before discounts is the first stop (same subtotal: the
     smaller id). The others join it, the nearest first, when the distance to the first stop is within the last active step of
     the rule type `extra_stop`, the goods together need no larger rider than one of the shops needs alone or fit a bag
     (`Dispatch.BagLargeMaxKg`, BR-38), and the delivery has at most `Delivery.MaxShopsPerDelivery` (3) shops. The shops that are
     left form the next delivery in the same way. The same cart always gives the same groups.
  2. *Charge*: distance charge of the shop that is furthest from the customer + for each further shop the `extra_stop` amount of
     its distance to the first stop (৳10 / 20 / 30 up to 1 / 2 / 3 km) + size of all goods together (BR-89). When that is more
     than the shops one by one, the amounts of the further shops are lowered until it is the same.
  3. `ShopOrder.DeliveryCharge`: a further shop carries its extra amount, the first stop the rest. The sum is the order's charge.
  4. An admin edits the steps in the table of the delivery charges. A step needs a distance ("up to"), it has no delivery class and
     is never per unit. Without an active step nobody joins. `Delivery.SharedDeliveryEnabled` = false: one order for the cart and
     every shop with its own charge, as before.
  5. The estimate says what one more product adds to the delivery (`adding.more`) and with how many shops it goes. The farmer sees
     how many other shops go along, without their prices. The rider sees the number of shops and which part of the earning is for
     the further ones; the share is the same percent.
  6. *Suggestions* (BE-158, 2026-12-25): while products are chosen, the app shows goods that add little to the delivery
     (`PublicCatalog/SameWay`: position + cart lines, or the saved cart of a signed-in customer when no lines are sent; no login, nothing
     saved). They come from the shops of the cart (`same_shop`) and from shops that can join one of its deliveries (`same_way`); what
     would need one more delivery is left out. `adds` is counted for the smallest quantity that can be ordered, by the same code as the
     estimate. Only goods customers can order now (BR-11), without pre-orders.
     - With a product the customer looks at: goods of the same category, only when they add less than that product.
     - Without one: anything that is not in the cart yet.
     - Order: what it adds, then (with a product) how similar the name is in steps of 0.1, then the shops of the cart, then BR-103.
     - Looked at are up to 50 products of the cart's shops and 50 of the shops within the last `extra_stop` step around the first
       stops: the most similar names, without a product the first ones by BR-103. The answer has 6 of them, 12 at most.
     - Empty cart: nothing. Shared delivery switched off or no active step: only the shops of the cart.
- **BR-99 Shops far from each other become several orders (BE-146, 2026-12-25)** The checkout makes one order for each delivery of
  BR-98. They have the same `CheckoutId`, and "part 1 of 2". Everything after the checkout is per order: number, code, rider, cash,
  status, complaint, cancel, and the messages about it. One shop that says no ends only its own order.
  1. *Exact sums*: a shop's coupon belongs to the order with that shop. A platform coupon goes to the orders by the goods it counts for
     (free delivery: by the delivery charge), the wallet by the order total. The last part takes the rest of the rounding.
  2. *Counted once*: the minimum and the uses of a coupon, the first order of an invited friend and the stamp (BR-93) look at the whole
     checkout. A coupon can be used again when all its orders are cancelled. The bonus waits until no order of the checkout is on
     the way or can still get a complaint.
  3. *Delivery time* (BR-91): one time for all parts; each part takes a place, and all must fit.
  4. *Handed in twice*: `ClientRequestId` belongs to the checkout. The same one again, also at the same moment, gives the same orders.
  5. *Payment*: card and bKash are paid once for all orders that wait. `sales.PaymentOrders` holds what the payment pays for each order.
     Success places all of them, and an unpaid checkout ends as a whole (BR-22). An order that is cancelled gives back its own
     amount only: before the bKash check to the wallet, after the payment through the admin's refund list, with its own reference.
- **BR-91 Delivery times and pre-order (RQ-02, 2026-12-24)** A planned delivery is cheaper than one as soon as possible.
  1. An admin keeps the delivery times (`delivery.DeliverySlots`: from, until, highest number of orders per day or no
     limit, on / off). Default: 8–11, 11–14, 15–18 and 18–21, Bangladesh time.
  2. At checkout the customer takes "as soon as possible" or a time today or in the next `Delivery.SlotDaysAhead` (3)
     days. It must begin at least `Delivery.SlotLeadMinutes` (120) from now, have a free place, and end before the goods
     expire. When the order is placed the time is locked, so two customers cannot take the last place. A cancelled order
     gives its place back.
  3. A chosen time takes `Delivery.SlotDiscountPercent` (20) off the delivery charge of every shop in the order, before
     the coupon. The rider's share is a percent of the charge after this saving.
  4. The order keeps its time and saving, also when an admin changes or deletes the slot later.
  5. The shop is asked to accept at once (BR-37), but packs later: `Delivery.SlotDispatchMinutes` (60) before the time the
     shop gets "pack now" (worker `sales.scheduled_packing`, every minute), the rider search starts, and only then the
     freshness timer (BR-48) runs.
  6. **Pre-order:** a farmer can offer a product that is not ready yet (`Products.AvailableFrom`, at most
     `Order.PreOrderMaxDays` (30) ahead; it must not expire before the end of that day). Its stock is sold like any other
     stock, but the whole cart then needs a time on or after the latest ready day. From that day on it is a normal product.
- **BR-15** Delivery location comes from the chosen saved address (or a one-off pin); it is required.
- **BR-16** Order number from a PostgreSQL sequence: `OO-yyMMdd-NNNNNN`.
- **BR-17** `DeliveryOtp` (4 digits) is generated per order and shown only to the customer.

## 3. Payment

- **BR-20** COD: order goes straight to `Placed`; rider collects the order's `AmountDue` (total − wallet, BR-92) on delivery; `Payment(Cash,
  Succeeded)` recorded at delivery confirmation.
- **BR-21** Card (Stripe Checkout): order `PendingPayment`; API creates a Checkout Session in **BDT minor
  units** (`amount × 100`) and returns `CheckoutUrl`; the **webhook** (`checkout.session.completed`, signature
  verified) marks `Payment Succeeded`, `PaymentStatus Paid`, order `Placed` and starts dispatch. The success
  redirect only shows a status page; it never changes data.
- **BR-22** Unpaid `PendingPayment` orders older than 30 minutes (`Payment.PendingTimeoutMinutes`) are cancelled by the
  worker (stock restored). A bKash payment that is being checked stops this clock (BR-95).
- **BR-23** Mobile banking (SSLCommerz hosted page: bKash/Nagad/Rocket/cards, sandbox in dev): order `PendingPayment`;
  `CustomerPayment/CreateSession` returns the gateway URL; SSLCommerz posts to `PaymentWebhook/SslCommerzReturn` (browser,
  then redirect to the app) and `PaymentWebhook/SslCommerzIpn` (server). Both re-validate `val_id` with the SSLCommerz
  validation API and require the validated amount to equal the payment amount. Used only when the SSLCommerz keys are
  configured; until then BR-95.
- **BR-106 SSLCommerz: payments that hang, refunds, risky payments (owner 2026-12-25)** Stripe stays the way to pay by card;
  SSLCommerz is the way for bKash, Nagad and the others.
  1. *Paid but never came back:* the customer's payment page and the worker ask SSLCommerz how a waiting payment ended (by our
     payment ID). Paid → the order is placed; failed → the customer can try again; not finished, unknown or no answer → nothing
     changes. Before an order is cancelled because the time to pay is over (BR-22), it is asked once more.
  2. *Paid too late, or twice:* money that arrives for a cancelled order, or a second time for the same order, is never dropped.
     It becomes a refund.
  3. *Refund:* an admin presses one button in the payments list. It is saved before it is sent and is never sent twice by
     itself, because SSLCommerz pays a repeated request a second time (tried in the sandbox). No answer → "unknown": an admin
     looks into the SSLCommerz panel and decides. The worker follows an accepted refund until the money is back, and the
     customer gets a message.
  4. *Risky:* SSLCommerz marks some paid payments as risky. Such an order waits as "being checked" like a bKash payment by hand
     (BR-95): an admin confirms it, or rejects it and the money goes back.
- **BR-95 bKash by hand with a transaction ID (owner 2026-12-25)** The customer sends the money in the bKash app and writes the
  transaction ID (TrxID); an admin looks it up in the bKash app and confirms or rejects it. The way to pay stays
  `mobile_banking` in every case. Which way is used is only a matter of configuration: SSLCommerz keys set → its page (BR-23);
  else a bKash number in the settings → by hand; else "coming soon". The payment has a provider column, so a second provider
  such as Nagad can be added later; only bKash is built.
  1. *Settings:* `Payment.BkashNumber` (empty = off), `Payment.BkashAccountKind` (`personal` = "Send Money", `merchant` =
     "Payment"; the steps the customer sees differ), `Payment.CheckReminderHours` (2). To go from a personal to a merchant
     account, change the number and the kind; nothing else. Number and kind are not saved with an order: an order that already
     waits shows the new ones at once. So keep the old account open and look into it too until payments sent to it are checked.
  2. *Order:* saved as `PendingPayment`, stock is held and the wallet's part (BR-92) is taken as with a card. The payment page
     shows the steps, our number, the exact amount, the order number as reference, the time left and the form (TrxID and the
     number it was sent from). The same for an accepted offer of a request order (BR-46).
  3. *TrxID:* 8 to 12 letters and digits; saved in upper case and without spaces. It can be used once in the whole platform
     (unique index), except when the earlier one was rejected. The same ID sent twice for the same order counts once.
  4. *Being checked:* order `PendingPayment`, payment status `checking`. The order does not expire. Admins get a message at once,
     and one reminder for all late payments after the set hours, repeated after the same time while they wait.
  5. *Confirm:* the same completion as a card payment (placed, shops told, rider search). The time for the shop to accept (BR-37)
     starts now, not when the order was made. Only the first decision counts, the second admin gets an error. Who and when
     are saved.
  6. *Reject:* with a reason the customer reads. The order waits again, the time to pay (BR-22) starts again, and another TrxID
     can be sent. If a wrong amount arrived: send it back in bKash, then reject.
  7. *Cancel:* the customer can cancel before and after the TrxID was sent, as with a card payment in progress. Stock, coupon and
     the wallet's part go back at once. The payment stays in the list to check: confirmed → the money goes to the customer's
     wallet, the order stays cancelled; rejected → nothing more. So no money is lost, and stock is not held for an order nobody
     wants.
  8. *Too late:* a customer who paid just before the time was over can still send the TrxID for the cancelled order. After the
     check the money goes to the wallet, never back into the order.
  9. *Rider:* collects nothing. An order that is cancelled after it was confirmed is refunded as every paid order (BR-03).
- **BR-92 Pay with the wallet (RQ-08a, 2026-12-24)** A customer can pay an order, or a part of it, with the money in the
  wallet (refunds, bonuses). The rest is paid in cash or by card. The money leaves the wallet when the order is placed and
  comes back once when the order is cancelled. When nothing is left to pay, the payment method is "wallet" and the order is
  paid. The farmer and the rider earn as always; the rider collects only the rest (`AmountDue`). A card payment that comes
  in after the order was cancelled is marked `refund_pending`: an admin sends it back to the card and writes the reference.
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
- **BR-36** No eligible rider: retry every 60 s; after `Dispatch.MaxAttempts` (20) tries the admins
  and the customer get an alert; admin can assign a rider manually or cancel. After `Dispatch.StopAfterAttempts` tries the automatic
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

- **BR-96 Collection hubs (RQ-01, 2026-12-25)** A hub is a place in a village or an area where farmers bring packed
  goods and riders fetch them, so a rider does not have to visit every farm.
  - An admin keeps the hubs: name in both languages, address, position, phone, opening hours, note, active or not. A shop
    belongs to one hub or to none; the admin sees the nearest hubs as a suggestion. A hub with waiting goods cannot be
    switched off.
  - For each order part the farmer chooses "the rider comes to me" (as always) or "I bring it to the hub". The hub is
    possible when the shop has an active hub and the goods are neither alive nor in need of cold. The farmer can change the
    choice until a rider has accepted (`FarmerOrder/Accept?way=`, `SetDeliveryWay`, `MarkAtHub`); an open offer is taken back. The
    third way is to bring it to the customer (BR-105).
  - The search for a rider (BR-30) starts when every part is ready: accepted, and brought to the hub where that was chosen.
    The distance to the rider counts from the hub.
  - At the hub nobody hands the goods over, so the rider confirms "I took it" for each part (`RiderDelivery/CollectFromHub`);
    that is the release of the part, and the farmer gets the message `order_taken_from_hub`. The reminder of BR-48 stops when
    the goods are at the hub.
  - The customer sees "at the hub" on the order and on the map. Prices do not change: delivery charge and the rider's earning are
    still counted from the shop, because the customer agreed to that price.
  - A hub that was never used (no shop, no order part, no list) can be deleted; every other hub can only be switched off.
  - A hub can have a shop of its own: BR-107.
- **BR-107 A hub that also sells (owner 2026-12-25)** An admin can give a hub one shop of its own. It works like a farmer's shop
  (products, stock, orders, lists of customers), but it belongs to the platform.
  1. **Manager.** The admin chooses an active account that has no shop yet. It gets the farmer role and is approved at once,
     without an application. The admin can choose somebody else later: products, lists and orders stay with the shop, and the
     person before is no approved farmer any more (a shop of their own goes through the normal check).
  2. **Name, phone and place** are those of the hub and follow it. The manager writes only the description and the notice. The
     opening hours are those of the hub.
  3. **Hidden from customers** until an admin shows it (`Shops.ShownToCustomers`). A hidden shop and its products are nowhere for
     customers and guests: no list, map, search, home page, category, product page, sale, coupon or favourite, and its goods cannot
     be put in the cart or ordered. The condition is in one place (`PublicShops`). Lists of customers, running orders, the farmer app and the
     admin pages work as always. Only the shop of a hub can be hidden.
  4. **No reviews**, shown or not. The apps show no rating (`canReview = false`).
  5. **Money.** The commission is always 100 %: nothing to agree, sign or change. The manager's wallet has no movements from the
     shop. When the hub shop is at fault for a complaint, the platform pays the refund and the way back; it cannot be fined.
  6. **Delivery.** The goods are at the hub already, so there is nothing to choose: a rider always takes them there. "Ready" of the
     manager means "at the hub" (BR-96): the rider search starts, and the rider confirms "I took it". Goods that may not lie at a
     hub (cold or alive) are handed to the rider by the manager, as in every shop. A hub shop never delivers itself, because the
     cash would land in the manager's wallet.
  7. **Lists (BR-46, BR-105).** A list for one hub goes to the farmer shops of the hub and to its own shop, also when it has only that
     one. A list for shops nearby reaches it too. A hidden hub shop cannot be chosen by name. The offer shows the name of the hub.
  8. **Closing.** The admin closes the shop with a reason and opens it again. The hub can be switched off only after its shop is
     closed, and the shop opens only while the hub is on.
- **BR-97 Several orders on one way (BE-095, 2026-12-25)** A rider who has accepted an order and has not yet left the
  last pickup sees other waiting orders that fit on the same way, and can take them along.
  - An order fits when all its goods wait at places the rider goes to anyway (same hub or same shop), its address is at most
    `Dispatch.BatchDropOffKm` (2 km) from an address already taken, all loads together fit the bag, the cold-box rule is
    kept, the cash of all orders stays within the rider's limit, and nobody else has an offer for it.
  - At most `Dispatch.BatchMaxOrders` orders at the same time (3; 1 = off).
  - Every order stays its own delivery with its own code, cash, earning and history. The app shows the nearest address
    first; the rider can choose another (`RiderDelivery/Nearby`, `TakeAlong`, `ActiveAll`). New offers come only when all of
    them are finished. The customer reads that the rider has more orders, because the arrival time can move.
  - An accident (BR-45) ends all of them: goods still at the shop or hub get a new rider, goods on board count as failed.
- **BR-100 Orders on the same way first (BE-149, 2026-12-25)** More of BR-97; all its limits stay.
  - An order also fits when its shop or hub is at most `Dispatch.BatchPickupKm` (1 km) from a pickup the rider still has in
    front.
  - A waiting order that fits a rider who is on the way is offered to this rider first and alone, for
    `Dispatch.SameWaySeconds` (20; 0 = off). Then, or after a "no", the normal search (BR-30) starts. Each rider is asked once
    per search; it is not counted as a try of the search.
  - No answer has no bad effect: such an offer is not in the rider's offer history or acceptance share unless it was taken.
  - The offer tells the extra earning, the metres from the rider's way and the kilograms (`isSameWay`, `metersFromWay`).
- **BR-105 "Send your list" to one shop or one hub, for a chosen time, and a shop that delivers itself (owner 2026-12-25)**
  1. *Who gets the list:* nobody chosen → the shops nearby, as in BR-46. Or one shop, found by distance or name. Or one hub: every
     active shop that belongs to it (BR-96), whatever the distance. Shop and hub exclude each other. Live animals cannot go
     through a hub.
  2. *When:* as soon as possible, or a delivery time as in the checkout (BR-91) with the same saving. The shops have to answer
     first, so a time must start at least one hour later than the checkout asks for. The place in that time is taken when the
     offer is accepted; when it is full by then, the customer is told (409).
  3. *An order at once:* with one chosen shop and cash on delivery the customer can agree beforehand (ticked at the start). If
     the shop then offers everything, no price is higher than asked and the delivery costs no more than estimated, the offer is the
     order (`order_request_ordered`). In every other case it stays an offer and the customer decides.
  4. *Who brings the goods:* the shop chooses for each order: a rider comes (as always), to the hub, or it brings them to the customer
     itself. The choice can be made with the offer, when accepting (`FarmerOrder/Accept?way=`) and later (`SetDeliveryWay`) until a
     rider has the order or the shop has left. A list for a hub starts with "to the hub". Only orders with one shop; the admin can
     switch it off for all (`Delivery.ShopCanDeliver`).
  5. *The shop delivers:* it sees name, phone, address, note and the cash to collect. "I leave now" (`StartDelivery`) makes the
     order `OnDelivery` and tells the customer (`shop_on_the_way`); not before the packing time of BR-91 and not while a cancel request
     is open. At the door the customer's code is always needed (`ConfirmDelivery`), whatever the setting for riders says; after five
     wrong codes the order waits 15 minutes. "Could not deliver" needs a reason (`DeliveryFailed`); the admin decides (BR-42), and
     sending it again means a rider.
  6. *Money:* the farmer gets the goods as in BR-50 and the rider's share of the delivery charge, the platform the rest. The shop
     keeps the cash; it is taken off its wallet (`cash_kept`), so the balance can be below zero until the next earning.

## 5. Delivery

- **BR-40** Farmer releases a ShopOrder only when it was accepted (BR-37) and a rider is assigned; release sets `ReleasedAt`; when every
  ShopOrder of the order is released → order `OnDelivery`, delivery `PickedUp`, customer notified "on the way".
- **BR-41** Rider confirms delivery (with the customer's code or a photo, BR-102): delivery
  `Delivered`, order `Delivered`, ShopOrders `Delivered`, COD payment recorded, wallet postings (BR-50), rider
  free for new offers, customer invited to review each shop.
- **BR-42** Rider reports failure with a reason → order `DeliveryFailed`; an admin decides: the same rider tries once more, another
  rider when the goods are back in the shop, or cancel. The goods come back by BR-110, the rider's pay for the trip is BR-111.
- **BR-110 Goods on their way back (owner 2026-12-27)** One record (`GoodsReturns`) per shop part, for two cases:
  1. *Return of a customer* (BR-44, approved). The admin, or later the customer, chooses who brings the goods: a rider near takes the
     trip (the pay is fixed and shown before), the customer brings them, or the shop fetches them.
  2. *Not delivered:* the rider could not deliver, or an admin cancelled the order while the rider had the goods. The same rider brings
     them back. Goods the rider reported as lost have no way back; their record has the status `lost` from the start.
  - Only the shop (or an admin) ends it: "the goods are back" and whether they can be sold. Before that the stock does not go up, a
    return is not refunded and the rider is not paid. Goods that cannot be sold are booked in and out again (`Expired`).
  - "Send out again" with another rider is refused while goods are away. "The same rider tries again" is possible at once.
  - An admin may cancel an order until it is delivered. Goods still in the shop go back to the stock at once, goods on the road when
    the shop has them.
  - The customer reads on the order and on the complaint who brings the goods and whom to call: the rider who took the trip, else the
    shop. The pay of the rider and the notes of the team are not shown.
  - An admin can change who brings the goods. A rider who comes instead of the customer or the shop gets the normal pay for
    a return when no amount is typed. The rider of a failed delivery is paid by BR-111 only: when the goods go to somebody else, what was decided is paid at once.
  - The shop sees name, phone and address of the customer only while it has to fetch the goods itself, and never the pay of the rider.
    Riders near see the area and the district until one takes the trip.
  - What the shop gets for goods that were lost or spoiled on the way: BR-120.
- **BR-111 Pay for a trip without a delivery (owner 2026-12-27)** The rider gets `Rider.FailedTripPercent` (50) % of the earning of the
  delivery, once, from the platform (`trip_pay`). Proposed: yes; no after an accident or lost goods. The admin can decide otherwise
  (`PayRider`) when sending the order out again or cancelling it. While the rider still has the goods, the money waits for the shop's
  "they are back".
- **BR-120 The shop is paid for lost or spoiled goods (2026-12-27)** When goods were lost or spoiled on the road, the platform pays the
  shop what it would have earned with them: the price of the lines after discounts, without the delivery, less the shop's commission on the
  day the goods were gone, rounded as at a delivery (BR-50). An admin decides; nothing is paid by itself.
  1. *When:* the rider lost the goods, or had an accident, or the shop has them again and said "cannot be sold". It does not matter what
     happens with the order: when it is sent out again the shop packs new goods and earns with those only, so the first ones can be paid.
  2. *Never:* goods that can be sold again; goods that were delivered, so also every return of a customer (the shop keeps its earning, or
     it was at fault and pays the refund, BR-44); the own shop of a hub (its sales belong to the platform, BR-107).
  3. The admin may pay less, or 0 = nothing, and then writes a reason. The reason is for the team only. Never more than the proposed amount.
  4. Once for the same goods: one decision per `GoodsReturns` row (`finance.GoodsCompensations`, unique). Ledger type
     `goods_compensation`: plus in the shop's wallet, minus in the platform's. The shop gets a message (`goods_loss_paid`) when it was
     paid, none for 0.
  5. *Goods that do not come back:* the way back (BR-110) is still open, but an admin knows that nothing will come. The decision ends that
     way with the status `lost`, and the order can be sent out again. The rider gets no money for the trip by itself; what was already
     decided is paid only after an accident (BR-111). After an accident the case is in the list at once.
  6. *Stock:* the decision pays money only. The goods leave the stock when the order is cancelled or sent out again; when it was
     cancelled before, at the moment the goods are marked as lost.
  7. The cases stand on the page "Goods coming back" (tab "Lost or spoiled") and count in the work list of the dashboard (BR-113).
  8. The rider is not charged by this rule: a refund with the rider at fault (BR-44) and the wallet correction of an admin exist for that.
- **BR-112 A rider who does not move (owner 2026-12-27)** Nothing picked up `Dispatch.PickupReminderMinutes` (20) minutes after accepting: the
  rider is reminded once. After `Dispatch.SlowAlertMinutes` (40) minutes the admins are told once, and an admin can give the order to
  another rider (`AdminOrder/TakeFromRider`); the first one is not asked again for this order.
- **BR-113 Work that waits too long (owner 2026-12-27)** The admin dashboard lists what waits (`WaitingWorkKind`: failed deliveries, goods
  on their way back or lost (BR-120), complaints, refunds, payments, payouts, cash deposits, new accounts, changed documents, certificates, comments …),
  the oldest first. Once per `Work.ReminderHours` (24, 0 = off) the admins get one message with everything older than that, and a shop
  one reminder for a complaint it has not answered or goods it has not confirmed.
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
  who is at fault for the fines / deductions of BR-44 (applied by the admin, part J). For the way back of the goods see BR-110, for the
  rider's pay BR-111.
- **BR-43** While on shift the rider app sends its location every 15–30 s (`POST /api/RiderShift/Location`);
  the customer sees the rider position (live `RiderLocation`) from rider assigned — on the way to the shop — until
  delivered, with an ETA (to the shop + to the customer while collecting; straight to the customer once on delivery).

- **BR-101 Work without internet (BE-147, 2026-12-25)** Farmer, rider and customer apps keep changes on the phone and send them later
  with `Sync/Push`, 1 to 50 at a time, oldest first.
  - Every change has a number made by the phone. The same number again, also at the same moment, gives the first answer and does
    nothing (`already_applied`). A number of another user is refused.
  - Every change runs alone, with the same rules and rights as in the app. One that is refused does not stop the others. When the
    server itself has a problem, the call answers 503, nothing is noted for the change that was running, and the phone sends the
    same list again.
  - Product fields: "it was → it is". The server still has the old value → written; it has the new value already → done; else a
    conflict for this field, and the farmer chooses. The other fields are written. Dates are compared to the millisecond.
  - Photos come after the change (`Sync/Photo/{operationId}`), several for a product. The same photo again is not saved twice.
  - Stock is told as a difference, so what customers bought in the meantime stays counted. It stops at 0.
  - The rider can say "I took the goods" at a shop too, because the farmer may be offline; the farmer is told
    (`order_taken_from_shop`).
  - A time of the phone in the future counts as now. The list is kept for 90 days.
- **BR-102 Proof of delivery (BE-148, 2026-12-25)** `Delivery.ProofMode`: `code_or_photo` (default), `code`, `none`.
  - With `code_or_photo` the customer's code or a photo of the goods at the door (with time and place) confirms the delivery. A
    delivery without the right code is marked "to look at" for the admin (`AdminOrder/GetAll` `proofToCheck`, `CheckProof`).
  - After 5 wrong codes only a photo works for 15 minutes.
  - The photo is private: only the customer of the order, its rider and admins can open it (`DeliveryProof/Photo`). It is deleted
    after `Delivery.ProofKeepDays` (30); code, time and place stay.
  - A phone without internet confirms later (BR-101). The hand-over time of the phone counts when it lies between pickup and now;
    otherwise the nearer of the two. The customer's time to complain (BR-44) starts when the server hears of it
    (`Orders.DeliveryReportedAt`).
  - Confirmed twice, the money moves once. When the order was cancelled or given to another rider in the meantime, nothing
    changes; code, photo and time are kept and the admins are told.
  - The other way round (owner, 2026-12-25): every delivery has a rider's code too, never the same as the customer's. The rider shows
    it (`riderCode` in the active delivery), the customer types it (`CustomerOrder/Received`, or `order_received` without internet), and
    the delivery is confirmed as if the rider had typed the customer's code. The same limit of 5 wrong codes. The customer's app never
    gets the rider's code, the rider's app never the customer's.
  - "I have received the goods" without a code is seen by customer, rider and admin and moves no money.
  - After a photo the customer is asked to confirm the goods (`confirm_goods_received`, `pleaseConfirmReceived` until the time to
    complain is over). When the customer confirms, the mark "to look at" goes away; else it stays for the admin. Goods not received: a
    complaint, as always.
  - The shop's own delivery (BR-105) always needs the customer's code and has no rider's code.

## 6. Money (wallet ledger)

- **BR-50 Postings on `Delivered`** (single transaction, `WalletTransactions` row per movement):
  - Farmer wallet (per ShopOrder): `+ FarmerEarning` where `FarmerEarning = Subtotal − Discount − Commission`,
    `Commission = (Subtotal − Discount) × the shop's own % / 100` (BR-86).
  - Platform wallet: `+ Commission` and `+ (DeliveryCharge − RiderEarning)`.
  - Rider wallet: `+ RiderEarning` to `Balance`; for COD also `CashInHand += Order.Total` (`CashCollected`).
- **BR-51** Withdrawals only from `Balance` (never `CashInHand`). Amount ≥ `Withdrawal.MinAmount` and ≤ `Balance`. One open request
  per wallet.
- **BR-52** Withdrawal flow: `Pending → Approved → Paid` (admin records payout reference) or `Rejected/Cancelled`.
- **BR-114 The money leaves the balance with the request (owner 2026-12-27)** So it cannot be spent twice and a later fine cannot take it.
  A request that is rejected, or cancelled by its owner, gives it back at once (`withdrawal_reversal`). Requests from before this rule
  are taken at "paid", as they were.
- **BR-115 Four eyes for a large payout (owner 2026-12-27)** From `Withdrawal.SecondAdminFrom` (৳5,000; 0 = off) on, another admin than the
  one who approved marks it as paid. With only one active admin the rule rests.
- **BR-118 Customers take refund money out (owner 2026-12-27)** With the same steps and the same smallest amount, to bKash, Nagad, Rocket or
  a bank account, not in cash. Bonus money (invitation, stamp card, coupons) can only be spent on orders. Orders use up the bonus first, counted in
  the order of time; what comes back from such an order (cancelled, complaint) is a bonus again up to what the order had used. The wallet shows
  how much can be paid out. An account cannot be closed while a payout or goods on their way back are open.
- **BR-109 Payout once a week (owner 2026-12-25)** A farmer can ask for one payout in `Withdrawal.FarmerEveryDays` (7) days, counted in
  days of Bangladesh from the last request: Monday this week, Monday next week. A rejected or cancelled request does not
  count; 0 switches the limit off. The wallet names the next possible day (`NextWithdrawalOn`). Riders have no such limit. The
  payout goes to a mobile account, a bank account or is paid in cash (BR-52).
- **BR-108 Rewards for the best shops and riders (owner 2026-12-25)** Once a day, from 8 in the morning, the worker looks at the last
  `Top.Days` (30) days of Bangladesh. `Top.Enabled` switches everything on or off.
  1. **Top shop:** open, at least `Top.ShopOrders` (30) delivered orders, a rating of at least `Top.ShopMinRating` (4.5) from at least 5
     reviews (all visible ones, as customers see it) and no fine in these days (BR-44).
  2. **Top rider:** approved, at least `Top.RiderDeliveries` (60) deliveries, at least `Top.RiderMinAccepted` (80) % of the offers accepted
     and no delivery given up because the goods were lost. Offers count as in the rider's own summary: declined and missed ones are
     against the rider, withdrawn ones and those on the same way (BR-100) are not. An accident, a wrong product and a failed
     delivery (customer not there) are not the rider's fault.
  3. Each day the condition is met, the reward goes on until today + 7 days. So nobody loses it from one day to the next. The person
     gets a message when it is won and when it ends.
  4. **The shop** pays `Top.ShopCommissionOff` (2) percentage points less commission, never below 0. This counts when the percent is
     stored on the order, at the delivery (BR-86), and in every expected earning. The agreed percent, the agreement and its signature
     stay as they are. A shop with 100 % (the own shop of a hub, BR-107) or 0 % gets no reward: it has nothing to save. With 0 points
     only riders are rewarded.
  5. **The rider** may carry `Top.RiderExtraOrders` (1) orders more at the same time than `Dispatch.BatchMaxOrders` (BR-97; not when that
     is 1) and may work `Top.RiderExtraHours` (2) hours more per day than the others.
  6. **Working time:** `Rider.MaxHoursPerDay` (0 = no limit). Counted are the shifts of the day in Bangladesh, online or on a delivery;
     a shift over midnight counts for each day with its part. When the time is used up, going online is refused until midnight, no
     offer and no further order comes, and an admin cannot assign one either. An offer that is already open can still be accepted, and a
     running delivery is always finished.
  7. Shop and rider see their own numbers beside the needed ones (`top` in "my shop" and "my rider profile"); customers do not see
     them. Admins see lists of the best shops and riders (`AdminTop`), on request of all with their numbers.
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
- **BR-72** Articles are written by admins (and approved farmers in phase 2); `Audience` decides which apps
  show them; only `Published` ones are public. Every article needs a picture (2026-12-27).
- **BR-119 Comments on articles (owner 2026-12-27)** Anybody may write a comment (at most 1,000 characters; one account 20 a day). Signed-in people are
  shown at once, a guest gives a name and waits for an admin. A comment with a banned word waits too. The answer of the team stands
  under the comment and its writer is told. Writers can delete their own comment, admins can hide one.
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
- **BR-116 Certificates (owner 2026-12-27)** A farmer can add certificates for a product or for the whole shop (organic, BSTI, laboratory
  test …), at most 50 a shop: a picture or PDF up to 10 MB, a web page of the issuer (shown as a QR code), or both; number and last day
  if there are any. An admin checks each one and every later change; "no" needs a reason. Customers see verified ones that are not
  over, and the product or shop has the badge "Certified".
- **BR-117 Changed identity data (owner 2026-12-27)** When an approved farmer changes the NID, or an approved rider the NID, birth date,
  licence or a first motorcycle, car or truck, the new values wait for an admin (`ProfileChanges`); until then the old ones count and the person goes on
  working. Bicycle, van and boat need no licence, so a change to one of them counts at once. With a licence an admin has checked, the rider may
  change the vehicle at once, in the profile and at the start of a shift. An admin's decision names the version that was on the screen; if the
  owner changed the data meanwhile it is refused (also for certificates, BR-116).
- **BR-121 Money is booked once (2026-12-27)** Every entry of a wallet carries the key of its event (order part and kind, delivery, refund …),
  and the database refuses the same key twice in one wallet. A correction or a cash netting carries the number of the form the admin opened,
  so a double click counts once. Entries are final: the database refuses to change or delete them, also with plain SQL; a mistake is
  corrected with a new entry. When two events write to the same wallet at the same moment the row is locked and the second one is tried
  again, up to four times.
- **BR-122 Money check (2026-12-27)** Every night after 2:00 the worker compares all money with itself, in one picture of the database:
  balance and cash of every wallet with its entries; total of every delivered order with its parts, its delivery charge and its coupons;
  payments with the orders they pay; earning of shop and rider; cash taken at the door; withdrawals; handed-in cash. When one taka
  differs the admins get a message. The result is kept 90 days (at most 200 differences each). An admin can also press "Check now".
- **BR-123 Two people for a big correction (2026-12-27, OD-13)** A correction of a wallet from `Wallet.CorrectionSecondAdminFrom` (৳1,000) on
  waits until another super admin says yes; the one who asked cannot. Smaller ones are booked at once. Together with BR-115 (approving and
  paying a withdrawal are done by two people) nobody can move much money alone.
- **BR-124 Work log (2026-12-27)** Money work of admins (withdrawals, refunds, corrections, cash, complaints, coupons) and every changed setting
  is written down: who, when, what, the old and the new value, the amount. Nobody can change or delete a line, also not with SQL.
- **BR-125 All money in one place (2026-12-27)** Finance shows every entry of all wallets with filters (time, kind, wallet, person or order) and
  as CSV or PDF, and three sums: what came in, where it went, what is open now (what the platform owes, what others owe it, cash with riders).
- **BR-126 Private and safe files (2026-12-27)** Every picture is written new, so the place where it was taken and anything hidden in the file
  is gone. Pictures of support, complaints and hand-overs and signatures lie in a private place; people who may see them get a link that works
  one to two hours. A PDF (only for certificates) goes through the virus scanner; one with a program or another file inside is refused, and
  without an answer of the scanner no PDF is taken. Then a photo of the paper still works.
- **BR-127 Addresses without the server (2026-12-27)** The database keeps the address of a file without the name of the server (`~/…`), so the
  pictures can move to another server by changing one setting (`AwsSettings:PublicBaseUrl`).
- **BR-128 Limits per person (2026-12-27)** At most 100 uploads and 10 requests for money in 10 minutes. After 10 different wrong coupon codes
  in 10 minutes the person has to wait. Sign-in stays at 30 tries a minute for one address.
- **BR-129 Backup (2026-12-27)** Once a day (`Backup:Hour`, 3:00) the worker saves the database and all new files to `Backup:Folder` and keeps
  14 days. A picture that was deleted leaves the backup after these days too. When a backup fails the admins get a message. How to put it
  back: [10-server.md](../10-server.md).
- **BR-130 Phone number instead of e-mail (2026-12-27, OD-16, OD-17)** Customers, farmers and riders can open an account and sign in with a mobile number
  and a code by SMS; e-mail and password still work, admins and support use only these.
  1. *Number:* one form for all (`+8801XXXXXXXXX`). One confirmed number belongs to one account; the same account can be customer, farmer
     and rider. A number in the profile counts only after the code; until then it is only a number to call.
  2. *Code:* 6 digits, 5 minutes, 5 tries, a new one after a minute, at most 10 a day for a number and 100 for an address
     (`Sms.CodesPerNumberPerDay`, `Sms.CodesPerAddressPerDay`). Only a hash is saved. The right code opens the next step (name, new password)
     for 15 minutes.
  3. *Unknown number:* at sign-in the person goes on to "What is your name?". For a forgotten password the answer is the same for known and
     unknown numbers, but only a known one gets an SMS.
  4. *Password and e-mail* are not needed and can be added later. An e-mail counts only after its link was opened; from then on it can be used
     to sign in. A new password by code ends all other sessions.
  5. *Closing the account* frees the number. `SignIn.PhoneEnabled` switches everything off, and so does a missing SMS provider.
- **BR-131 SMS for important messages (2026-12-27, OD-12)** An SMS costs money, so it goes only to people without a confirmed e-mail and without push
  ("when needed"); everybody can choose always or never in the notification settings.
  1. *Kinds:* order confirmed (customer), new order (shop) and withdrawal paid are on; account approved or suspended, order cancelled and delivered
     are off. An admin switches each kind (`Sms.*`). Codes are always sent.
  2. *Text:* in the language of the person and short, because a Bangla SMS holds 70 characters and an English one 160.
  3. *Sending:* the worker sends every 20 seconds; after a mistake again in 1, 5 and 30 minutes, never later than 6 hours after the event.
  4. *Limit:* `Sms.MonthlyLimit` (5,000 a month). The admins hear at 80 % and at 100 %; then only codes are sent, up to twice the limit.
     The cost is an estimate from `Sms.Price` (৳0.35 for each part).
  5. *Admin page:* Settings → SMS shows number and cost of the month and every SMS with its state. Codes are shown as dots.
- **BR-77 Product moderation** A new product is on sale at once; the check comes afterwards ("On sale, not checked yet" in the admin app).
  Every new listing, every change of name / description / category and every new photo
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
- **BR-83 Help centre and customer service (owner 2026-12-23)** Every app has a help icon in its top bar. It opens a page
  with questions and answers, news / tips, terms and privacy (all edited by the admin, English + Bangla), and **Write to
  us**. A chat bubble at the bottom right of every page opens "Write to us" too, or the requests when an answer is unread.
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
- **BR-103 Order of products (owner 2026-12-25)** Every list of products has the same order: nearest shop, then newest day, then
  lowest price, then highest discount, then best rating of the shop. "Same distance" means the same 0.1 km as on the card, "same
  day" the same day in Bangladesh, and the price is what the customer pays now (a running sale counts). When the customer picks
  another order (price, newest, popular, expiring), that comes first and this rule decides between equal ones.
  - Home and search show only products within the chosen distance: 5 km at the start, from 500 m to 30+ km or any distance. The
    choice is made at the top of "Shops near you" in the top bar, in the location card on Home or beside the search results, and
    is kept on the device. Nothing within it: the page says so and offers the next wider distance.
  - Categories, shops and sales are ordered by distance but not cut off. On Home "Popular near you" and "Low prices" keep their
    own order inside the distance. Featured shops keep the order of the admin.
- **BR-104 Weather (owner 2026-12-25)** `PublicWeather/Forecast` gives the weather now, for 24 hours and for 7 days (days in
  Bangladesh time), with advice for customers, farmers and riders in English or Bangla.
  - Data: Norwegian Meteorological Institute (free, also for a business; the name and the licence CC BY 4.0 stand on the page).
    Our API asks for it with a position rounded to 0.1° (about 11 km) and nothing about the person. An answer is kept at least 30
    minutes, and the last one up to 6 hours when the service is down. Settings: section `Weather`; the service wants to know who
    asks, so `Weather:UserAgent` gets the name or web address of the live service before the launch.
  - Limits for the advice: some rain from 1 mm a day, much rain from 11 mm, heavy rain from 44 mm, heat from 36 °C (danger from
    40 °C), cold from 10 °C, strong wind from 39 km/h, fog, thunder, and cool damp days for late blight of potato and tomato.
  - Shown on the location card of Home, at the top of the start pages of farmer and rider, on the news page, and on `/weather`.
    Without a known place the weather of Dhaka is shown, with a button to use the own location.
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
- **BR-94 VIP customers (RQ-11, 2026-12-24)** A shop marks customers as VIP by hand (with a private note), or by a rule:
  this many delivered orders, or this much paid for goods, in the last 90 days. One of the two is enough. What the farmer
  set by hand always wins, also "never VIP". VIP customers see a badge on the shop page and can use coupons that are only
  for VIPs; the farmer sees the badge on the orders board. Customers never see the note or the rule of others.
- **BR-93 Bonuses for customers (RQ-08, 2026-12-24)** Paid by the platform into the customer's wallet; 0 switches a part
  off, and that is the default. *Invite a friend:* the friend enters the code before the first order; after that order both
  get their bonus. The first order needs a minimum of goods, one person can earn only so many invitations a month, and
  there is no bonus when the friend's order uses a phone number the inviter has used. *Frequent orders:* every delivered
  order above a minimum gives a stamp, a full card gives the bonus and starts again. A bonus is paid when the time for
  complaints is over (`HoursAfterDelivery`), so a returned order earns nothing.
- **BR-90 Featured shops (RQ-06, 2026-12-24)** An admin can feature an active shop from a day until a day (Bangladesh
  days, both included, or without an end) with a place in the row. Featured shops have their own row on the customer home
  page (within 50 km), a badge on the shop card and a filter on the shops page, sorted by place and then by distance. Being
  featured never changes distances, delivery charges or the normal order of the shop lists and never hides other shops.
  Only active shops appear, and closed ones are shown as closed.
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
