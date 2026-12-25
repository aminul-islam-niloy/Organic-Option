# 08 Shared delivery and work without internet

Owner request of 2026-12-25. Everything on this page is built (BE-145 to BE-149, FE-077 to FE-082). The exact rules are BR-98 to BR-102 in
[`00-shared-rules.md`](04-business-logic/00-shared-rules.md); this page holds the reasons and decisions. What was checked live and what was not
is in the [task tracker](TASK_TRACKER.md).

Aim of the owner: a low delivery charge, because goods that go the same way travel together.

## 1. What the owner asked, and the answer in short

| Question | Answer |
|---|---|
| Two shops near each other, one order: is the charge the same as for one shop? | No. One full charge, plus a small amount for each further shop (৳10 when it is near), plus the size of the goods. Not two full charges as today |
| Two products of one shop? | One distance charge. Only quantity and size can raise it (works like this today, BR-14 and BR-89) |
| Who sets the amounts? | The admin, in the same table as the delivery charges of today |
| The shops of one cart are far from each other. How can a rider accept that? | The checkout splits the cart into several deliveries. Each one is an order of its own with its own rider, code and cash |
| Does a rider collect the money of the whole cart? | No. Each rider collects only the goods and the charge of the own delivery |
| The internet is gone? | Farmer, rider and customer app keep working with saved data. Changes wait on the phone and go out by themselves later |
| A farmer changes the same product on two phones? | Stock changes are added up. For a price, the farmer is asked when both phones changed it. Nothing is overwritten silently |

## 2. BR-98: shops close to each other go in one delivery

**Which shops go together.** The shop with the highest subtotal is the first stop (as in BR-30). Every other shop of the cart
joins when

- it is not further from the first stop than the last step of the new table (3 km by default),
- all goods together fit one rider's bag (BR-38), and
- the delivery has at most `Delivery.MaxShopsPerDelivery` shops (3).

What is left forms the next delivery in the same way. The same cart always gives the same result.

**The charge of one delivery**

```
charge = distance charge of the shop that is furthest from the customer
       + amount for each further shop, by its distance to the first stop      (new)
       + size of the goods: largest in full, the others reduced (BR-89), over all shops together
```

It is never higher than the sum of separate deliveries. If the admin sets amounts that would make it higher, the lower sum counts.

**New rule type `extra_stop`** in `config.DeliveryChargeRules`, edited on the page the admin already uses. First values:

| Distance between the shops | Amount for the further shop |
|---|---|
| up to 1 km | ৳10 |
| up to 2 km | ৳20 |
| up to 3 km | ৳30 |
| more | own delivery (BR-99) |

**Example.** Arif sells a farm chicken, Hasib a deshi chicken 600 m away. The customer lives 3 km from both.
Today: ৳50 + ৳50 = ৳100. New: ৳50 + ৳10 = **৳60**. With 1 litre of mustard oil and 5 kg of tomatoes from the same two shops it
stays ৳60, because up to 5 kg or 5 litres cost nothing extra. With 20 kg of tomatoes the size adds ৳50.

(Only the category "Cattle" has the class livestock with ৳1,000 for each animal. "Eggs & Poultry" counts as standard goods.)

**Where it is shown**

| Who | Where | Text |
|---|---|---|
| Customer | product page, add to cart, cart | "+৳10 delivery for this product", from `PublicCatalog/DeliveryEstimate`, which already accepts one more product |
| Customer | cart, checkout | one block for each delivery: its shops, distance charge, further shops, size, sum |
| Farmer | order card | "goes together with 1 more shop", without the other shop's prices |
| Rider | offer, delivery page | "2 shops · you earn ৳60 (৳50 + ৳10 for the second shop)" |

The rider's share is the same percent as today, so the ৳10 reaches the rider too.

**Admin choice:** `Delivery.SharedDeliveryEnabled` switches the rule off; then the charge is counted as today.

## 3. BR-99: shops far from each other become several deliveries

**Decision:** one cart, several **orders**. The checkout makes one order for each delivery of BR-98. All of them carry the same
`CheckoutId`.

Why not one order with several riders: today everything hangs on "one order = one rider" (unique index on `Deliveries.OrderId`,
status, code, cash, tracking, complaint, refund). With separate orders all of this stays right without a change, and one shop
that says no does not cancel the goods of the others.

- The checkout says it before the order is placed: "Your goods come in 2 deliveries, because the shops are 14 km apart". It shows
  the charge of each. The customer can take out a shop there.
- Each order has its own number, code, rider, status and complaint. The order page links to the other parts: "Part 1 of 2".
- **Cash:** each rider collects `AmountDue` of the own order and nothing else.
- **Card and bKash:** the customer pays once for all parts. `Payments` gets `CheckoutId`; success places every order of that
  checkout. If a part is cancelled later, only its amount is refunded.
- **Coupon and wallet:** a shop's coupon belongs to the order with that shop. A platform coupon and the wallet part are divided by the
  amount of the orders; the last one takes the rest of the rounding, so the sum is always exact.
- The hand-in of the same cart twice is still caught: `ClientRequestId` belongs to the checkout, not to one part.
- Delivery time (BR-91): one time for all parts. Minimum order of coupons and the invite bonus count the whole checkout once.

## 4. BR-100: orders on the same way go to the same rider first

This is about orders of **different customers** (BR-97 today: only the same shop or hub).

- An order also fits when its shop is at most `Dispatch.BatchPickupKm` (1 km) from a pickup the rider still has in front.
- A waiting order that fits a rider who is on the way is shown to this rider first, for `Dispatch.SameWaySeconds` (20). After
  that the normal search starts. A busy rider is never forced: no answer only means that the order goes on.
- The offer says what it brings and what it costs: "+৳50 · 400 m from your way · 2 kg".
- All limits of BR-97 stay: number of orders, bag, cold box, cash limit.

## 5. BR-101: work without internet

### Where the data lies

| | Decision |
|---|---|
| Storage | **IndexedDB** behind one interface `OfflineStore` in `application-core/offline`. It works in the browser and in the installed app. SQLite needs a native plugin that the web apps cannot use without a large extra download; it can take the place of IndexedDB behind the same interface when the phone apps are built |
| Whose data | A database for each user and app. Log-out deletes it. When changes still wait, the app asks first |
| App files | `push-sw.js` also keeps the files of the app, so that it opens without internet: files with a hash from the cache, `index.html` from the network first. The dev server does not use it |
| Session | A refresh that fails because of the network does not log anybody out (already so in `IdentityService`) |
| Age | Every page with saved data says "No internet. Saved at 10:32" |

### How changes are sent

Each change gets a number made on the phone (`operationId`, a UUID) and the time it was made, and waits in a list on the phone. When the
internet is back, the app sends the list in the order it was made.

```
POST /api/Sync/Push
{ deviceId, operations: [ { operationId, kind, occurredAt, payload } ] }          up to 50 at once
→ [ { operationId, status: applied | already_applied | conflict | rejected, message, current } ]
POST /api/Sync/Photo/{operationId}      the picture of an operation, after it
```

Table `identity.SyncOperations`: `OperationId` (primary key), user, device, kind, `OccurredAt`, `ReceivedAt`, status, answer. The same
number a second time gives the first answer and changes nothing. That is what makes a lost answer or a second try harmless.
Every operation runs in its own transaction through the command that already exists, so all rules and rights stay the same.

### Two phones of one farmer

| Change | Rule |
|---|---|
| Stock | Sent as a **difference** (+5, −3), never as a new number. Two phones and the orders of customers add up in any sequence. If it would go below 0 it stops at 0 and the farmer is told. Goes through `IStockService` with its lock (BR-82) |
| Price, name, discount, dates, on sale | Sent as "was → is" for each field. Server still has "was": taken over. Server has "is" already: done. Anything else: **conflict** |
| Conflict | The farmer sees both: "Price: ৳80 from your other phone at 10:05, ৳75 from this phone at 09:40", and chooses. Until then the server value is valid |
| New product | `ClientRequestId` = `operationId`: never twice. Pictures follow in the background. The product appears for customers after the sync |
| Deleted on the other phone | The change is rejected with the reason. The farmer can save it as a new product |

No lock on the server while a phone is offline: a phone that never comes back would block the product for ever.

### What works without internet

| App | Read | Change | Not possible |
|---|---|---|---|
| **Farmer** | products, prices, stock, best-before times (counted on the phone), orders, sales of each day (90 days) | add and change products, price, stock, on / off sale | accept an order, hand over goods, withdrawal. Reason: other people wait for the answer at that moment |
| **Rider** | all running deliveries: addresses, phones, goods, cash, last route | "I took the goods" at a hub, confirm delivery with proof, report a problem | new offers, take along, end of shift |
| **Customer** | running and last 20 orders: number, shops, goods, amount, code, name and phone of the rider | "I have received the goods" | place, pay or cancel an order |

If a farmer is offline when the rider stands in the shop: the rider confirms "I took the goods" with a photo. This works like the hub
(BR-96) and counts as the hand-over; the farmer gets a message. The order does not hang on the farmer's internet.

## 6. BR-102: proof of a delivery

The rider needs one of two things. The admin decides with `Delivery.ProofMode`: `none` (today), `code_or_photo` (new default),
`code`.

1. **Code of the customer.** Every order already has its own 4-digit code (BR-17). It is saved in the customer's app, so it can be
   shown without internet.
2. **Photo** of the goods at the door, with time and position. Reduced on the phone to at most 1600 px. Kept for
   `Delivery.ProofKeepDays` (30), seen only by the customer of the order, the rider and admins.

Without internet:

- The rider types the code or takes a photo, ticks "I collected ৳194" and is finished. The phone cannot check the code itself, and the app
  says so: 4 digits stored on the phone could be guessed.
- The server checks the code at the sync. Right: delivered, with the time of the hand-over. Wrong: the rider is asked for a photo. A
  delivery with a photo only is delivered too, and marked "to look at" for the admin.
- `occurredAt` is only accepted between the pickup and now. The 24 hours for a complaint start when the server knows about it.
- Money moves once: confirming again is harmless, because the delivery is already "delivered".

**The customer has internet, the rider has not:** the customer presses "I have received the goods". The order shows this at once
(`Orders.CustomerReceivedAt`), and rider and admin see it. The money still moves only when the rider's confirmation arrives, or when an admin
confirms it. Otherwise a customer could put cash on the rider's account that was never paid.

**The order changed while the rider was offline** (cancelled or given to another rider by an admin): the confirmation is not lost. It comes
as a conflict to the admin with code, photo and time.

## 7. Work plan (done, kept for the order of the steps)

Do one step after the other; each one is useful alone. Backend first, then the build that makes the API client, then the screens.

| Step | Rows | What | Proof |
|---|---|---|---|
| 1 | BE-145, FE-077 | BR-98: groups, charge, admin table, estimate, offer. Migration 031 | unit tests for grouping and charge (near, far, chain of shops, too heavy, never above separate), `e2e_shared_delivery.py`, Chrome |
| 2 | BE-146, FE-078 | BR-99: several orders from one checkout, one payment. Migration 032 | sums exact with coupon and wallet, one shop rejects, card and bKash for two parts, two riders with their own cash |
| 3 | BE-147 | `Sync/Push`, `SyncOperations`, product operations. Migration 033 | integration tests: same operation twice, two phones, stock with orders in between |
| 4 | FE-079 | `OfflineStore`, waiting list, sync service, app files in the service worker, farmer pages | Chrome with the network switched off, two browser profiles as two phones |
| 5 | BE-148, FE-080 | BR-102 and the rider app without internet. Migration 034 | network off after the pickup, deliver, network on: money once, right time |
| 6 | FE-081 | Customer app without internet, "I have received the goods" | network off after ordering: code and rider are there |
| 7 | BE-149, FE-082 | BR-100 same way first | two customers, two shops 500 m apart, one rider |

Watch out for:

- Everything that reads `ShopOrder.DeliveryCharge` as "the charge of this shop": with BR-98 the amounts of a delivery are divided. The further
  shop carries its extra amount, the first one the rest, so that the sum per order stays right (reports, commission, refund of one shop).
- `DeliveryEstimate` and the checkout must use the same calculator (they do today). Keep it so.
- Integration tests for steps 1 and 2 need the real PostGIS container, not only unit tests.
