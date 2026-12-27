# 04.5 One order from start to end: customer, farmer and rider

This page follows one order through the three apps and shows who has to act at each step. The rules behind it are in
[`00-shared-rules.md`](00-shared-rules.md); the codes (BR-xx) point there. When the two files differ, the shared rules win.

## 1. The cycle in short

1. The **customer** puts products in the cart, chooses an address and places the order.
2. The **farmer** accepts the order within 30 minutes and starts packing.
3. The system looks for the nearest free rider. The **rider** has 60 seconds to accept the offer.
4. The rider goes to the shop. The farmer gives the goods to the rider and presses "release".
5. The rider brings the goods to the customer, who can follow the rider on the map.
6. The rider takes the cash (for cash on delivery) and confirms the delivery with the customer's code, or with a photo.
7. The system puts the money into the wallets of the farmer and the rider.
8. The customer can write a review, or complain within 24 hours. The farmer asks for the money, once a week. The rider hands
   in the collected cash and is free for the next order.

An order can have products from several shops that are close to each other. Every shop must accept, the rider visits every shop,
and the order is on its way only when the last shop has released its part. Shops that are far apart become several orders, each
with its own rider (see section 4, "Several shops in one cart").

## 2. Before the first order

| Who | Must be done first |
|---|---|
| Farmer | Account approved by an admin, agreement signed, shop active and open, at least one product in stock and not expired |
| Rider | Account approved by an admin, agreement signed, shift started with bag type, location on, cash in hand not above the limit (৳5,000) |
| Customer | Account with a confirmed e-mail address. A guest can fill the cart but must sign in at checkout |

## 3. The whole flow

```mermaid
sequenceDiagram
    autonumber
    actor C as Customer
    participant S as System (API + worker)
    actor F as Farmer
    actor R as Rider

    C->>S: Adds products to the cart
    S-->>C: Keeps the goods for 15 minutes
    C->>S: Checkout: address, delivery charge, payment method
    C->>S: Places the order
    Note over S: Stock goes down. Order: Placed<br/>(card: Awaiting payment first)
    S-->>F: New order

    alt Farmer accepts within 30 minutes
        F->>S: Accept
        Note over S: Shop part: Preparing
        S-->>C: The shop confirmed your order
    else Rejects, or gives no answer
        S-->>C: Order cancelled, stock goes back
    end

    S-->>R: Offer to the nearest free rider (60 seconds)
    alt Rider accepts
        R->>S: Accept offer
        Note over S: Order: Rider assigned
        S-->>C: Rider name and position on the map
        S-->>F: A rider is coming
    else Declines, or gives no answer
        S-->>R: Offer goes to the next rider
    end

    F->>S: Ready for pickup (optional)
    R->>F: Arrives at the shop and checks the goods
    F->>S: Release to the rider
    Note over S: All shops released:<br/>order On delivery
    S-->>C: Your order is on the way
    R->>S: Sends the position while driving
    S-->>C: Live map and arrival time
    S-->>C: Rider is close (400 m)
    R->>C: Gives the goods and takes the cash
    C-->>R: Says the 4-digit code (or types the rider's code)
    R->>S: Confirm delivery with the code, or with a photo
    Note over S: Order: Delivered
    S-->>F: Money in the wallet
    S-->>R: Delivery earning in the wallet
    S-->>C: Delivered, please write a review
```

## 4. Step by step

| Step | Who acts | Screen | What the person does | Order status after it | Shop part after it |
|---|---|---|---|---|---|
| 1 | Customer | Cart, checkout (`/cart`, `/checkout`) | Chooses the address and payment method, places the order | Placed (card: Awaiting payment, then Placed) | Waiting for the shop |
| 2 | Farmer | Orders (`/orders`) | Accepts the order | Placed | Preparing |
| 3 | Rider | Shift (`/shift`) | Accepts the offer | Rider assigned | Preparing |
| 4 | Farmer | Orders (`/orders`) | Marks the goods as ready (can be left out) | Rider assigned | Ready for pickup |
| 5 | Farmer | Orders (`/orders`) | Gives the goods to the rider and releases them | On delivery, when all shops released | Released |
| 6 | Rider | Delivery (`/delivery`) | Drives to the customer, takes the cash, confirms with the customer's code or a photo | Delivered | Delivered |

What the other two see at the same moment:

| After step | Customer | Farmer | Rider |
|---|---|---|---|
| 1 | "Order placed", can still cancel at once | New order with a 30 minute clock | Nothing yet |
| 2 | "Shop confirmed" | Packing list. Fresh goods get a 45 minute clock | An offer, if the rider is the nearest free one |
| 3 | Rider's name, phone and position | Which rider is coming | Address, phone, route to the shop and to the customer |
| 5 | "On the way", live map, arrival time | Nothing more to do for this order | Route to the customer |
| 6 | "Delivered", review and complaint buttons | Money in the wallet | Earning in the wallet, free for the next offer |

The rider sees only the area of the customer in the offer. The exact address and phone number come after accepting (BR-33).

### Several shops in one cart (BR-98, BR-99)

| Where the shops are | What the customer gets | Delivery charge |
|---|---|---|
| Up to 3 km from the first shop, together not too heavy, at most 3 shops | One order, one rider who visits every shop | Distance of the furthest shop, and a small amount for each further shop: ৳10 up to 1 km, ৳20 up to 2 km, ৳30 up to 3 km |
| Further apart, or too heavy for one rider | Several orders: "part 1 of 2", "part 2 of 2" | Each part has its own charge |

Every part is an order of its own: own number, own rider, own code, own cash. One part can be cancelled and the other one goes on.
Card and bKash are paid once for all parts. A coupon and the wallet are divided between the parts to the last paisa.

### Proof of the delivery (BR-102)

| Situation | How the delivery is confirmed |
|---|---|
| Both have internet | The customer says the 4-digit code and the rider types it. Or the other way round: the rider shows the own code and the customer types it |
| Wrong code, customer not at the phone, or one of them without internet | The rider takes a photo at the door. The order counts as delivered, the customer is asked to confirm, and until then an admin sees the photo in the list "to look at" |
| The shop brings the goods itself | Only the customer's code |

### Without internet (BR-101)

The rider's app shows the running deliveries without internet too. "Goods taken", "delivered", "cash collected" and problems are kept on
the phone and sent when the internet is back. The same message sent twice moves the money once. If the order was cancelled in the
meantime, nothing is paid, and an admin looks at it.

### Over a collection hub (BR-96)

A shop can have a hub near it. When accepting, the farmer can say "I bring it to the hub". Then the steps change like this:

1. The farmer packs, writes the order number on the pack, brings it to the hub and presses "It is at the hub now".
2. Only now the system looks for a rider, near the hub and not near the shop.
3. The rider takes the goods at the hub and presses "I took the goods". The farmer gets a message and does not have to be there.
4. The rest is the same: the drive to the customer, the cash, the confirmation, the wallets.

### Several orders on one way (BR-97, BR-100)

A rider who has an order can take up to two more along when they fit the way. An order whose shop is at most 1 km from the next
pickup is offered to this rider first, for 20 seconds. Every order keeps its own status, code, cash and
earning. The app shows the nearest address next, and the customers read that the rider carries more orders.

### The shop brings it itself (BR-105)

The farmer chooses "I bring it myself" when accepting, in an offer for a list, or later on the order. Then there is no rider:

1. Farmer: the order shows name, address, phone, directions and the cash to collect. "I leave now" makes the order *On delivery*,
   and the customer gets a message.
2. Customer: the order page says "the shop is on the way to you", shows the shop's phone number and the 4-digit code.
3. Farmer: types the code of the customer. The order is *Delivered*. Or: "Could not deliver" with a reason, and the admin decides.

The farmer earns the rider's share of the delivery charge too and keeps the cash; the cash is taken off the farmer's wallet.

### The same order on the phone

One real order from the local system (2026-12-25, cash on delivery, 1 kg of tomatoes, ৳72 + ৳50 delivery). Customer, farmer and rider
were signed in at the same time; every screen changed by itself, nobody had to load a page again.

![Steps 1 to 4: cart, checkout, order placed, new order at the farmer](images/order-1.webp)

![Steps 5 to 8: offer, way to the shop, rider assigned, hand over](images/order-2.webp)

![Steps 9 to 12: way to the customer, live map, cash and confirmation, delivered](images/order-3.webp)

![Steps 13 and 14: wallets of the farmer and the rider](images/order-4.webp)

What to look at:

1. **Farmer:** "Hand over to rider" is only active when a rider is assigned. "Mark ready" can be left out.
2. **Rider:** the page moves on by itself when the farmer hands the goods over. The rider has no button for it (only at a hub).
3. **Rider:** "Confirm delivery" needs the customer's code or a photo, and the tick "I collected the cash" when the customer pays cash.
   (The pictures were made before the code or photo became the normal way.)
4. **After it:** ৳72 in the farmer's wallet, ৳50 in the rider's wallet, and ৳122 more "cash in hand" for the rider.

## 5. Who gets which money

Nothing is paid out before the delivery. At the moment the rider confirms, all wallets change together (BR-50).

Example with cash on delivery: goods ৳500, product discount ৳50, delivery charge ৳50. The customer pays **৳500**.

| | Settings of today (commission 0 %, rider share 100 %) | With 5 % commission and 80 % rider share |
|---|---|---|
| Farmer's wallet | ৳450.00 | ৳427.50 |
| Rider's wallet | ৳50.00 | ৳40.00 |
| Platform | ৳0.00 | ৳32.50 (22.50 commission + 10.00 of the delivery charge) |
| Sum | ৳500.00 | ৳500.00 |

The rider also holds the ৳500 cash. This is "cash in hand" and belongs to the platform until the rider hands it in. It is
a separate number and can never be withdrawn. Above ৳5,000 cash in hand the rider gets no new offers.

```mermaid
flowchart LR
    C[Customer pays] -->|cash| R[Rider: cash in hand]
    C -->|card or mobile banking| P[Platform account]
    R -->|cash deposit, admin confirms| P
    P -->|withdrawal, admin pays| F[Farmer: bKash or bank]
    P -->|withdrawal, admin pays| R2[Rider: bKash or bank]
```

## 6. When something goes wrong

| Problem | What happens | Rule |
|---|---|---|
| Customer changes their mind before a shop accepted | The order is cancelled at once and the stock goes back | BR-02 |
| Customer changes their mind after a shop accepted | The customer sends a request. The shop or an admin says yes or no. No rider is searched during this time | BR-02a |
| Customer changes their mind after a rider accepted | The same request, as long as the goods are in the shop. When the answer is yes, the platform pays the rider for the trip. Later it is not possible; after the delivery the customer can complain | BR-02a, BR-111 |
| Rider accepted and does not go to the shop | A reminder after 20 minutes. After 40 minutes the admins are told and can give the order to another rider | BR-112 |
| Shop rejects or does not answer in 30 minutes | The whole order is cancelled and the customer is told why | BR-37 |
| Card or bKash payment is not finished in 30 minutes | The order is cancelled and the stock goes back | BR-22 |
| Customer paid with bKash and closed the page | The system asks SSLCommerz every minute how the payment ended and places the order by itself | BR-106 |
| SSLCommerz does not trust a payment | The order waits. An admin accepts the payment, or rejects it and the money goes back | BR-106 |
| A paid order is cancelled | An admin sends the money back: one button for bKash, Nagad and cards | BR-106 |
| Customer sent a bKash transaction ID | The order waits for an admin and does not expire; confirmed → Placed, rejected → the customer can send another ID | BR-95 |
| Rider declines or does not answer in 60 seconds | The next nearest rider gets the offer | BR-35 |
| No rider is free | The system keeps trying. After 20 tries the admin and the customer are told, and the admin can choose a rider | BR-36 |
| Rider has an accident before pickup | The order goes back to Placed and a new rider is searched | BR-45 |
| Goods are lost, or the shop gave wrong goods | Delivery failed. The admin decides: send again, or cancel and refund. Wrong goods go back to the shop first. For lost or spoiled goods the platform pays the shop what an admin decides | BR-42, BR-45, BR-110, BR-120 |
| Customer is not at home or refuses the goods | Delivery failed. The same rider tries again, or brings the goods back. When the shop says "they are back", the stock goes up, the rider gets 50 % of the earning, and another rider can be sent | BR-42, BR-110, BR-111 |
| An admin cancels while the rider has the goods | The order is cancelled, paid money goes back. The rider brings the goods back as above | BR-110 |
| Something waits for an admin or a shop for 24 hours | One message with the whole list to the admins, one reminder to the shop | BR-113 |
| Goods are bad | The customer complains within 24 hours with photos. The shop answers, the admin decides about refund and fine | BR-44 |

```mermaid
stateDiagram-v2
    [*] --> AwaitingPayment: card or mobile banking
    [*] --> Placed: cash on delivery
    AwaitingPayment --> Placed: paid
    AwaitingPayment --> Cancelled: not paid in 30 minutes
    Placed --> Cancelled: customer, shop or admin
    Placed --> RiderAssigned: shops accepted, rider accepted
    RiderAssigned --> Placed: accident before pickup, or admin takes the order from the rider
    RiderAssigned --> OnDelivery: every shop released
    RiderAssigned --> DeliveryFailed: wrong product or goods lost
    RiderAssigned --> Cancelled: admin, or the customer asked and the shop said yes
    OnDelivery --> Delivered: rider confirms
    OnDelivery --> DeliveryFailed: customer not there, goods lost
    OnDelivery --> Cancelled: admin, the goods come back
    DeliveryFailed --> OnDelivery: the same rider tries again
    DeliveryFailed --> Placed: goods are back, admin sends another rider
    DeliveryFailed --> Cancelled: admin cancels
    Delivered --> [*]
```

## 7. After the delivery the cycle starts again

- **Customer:** writes a review per shop, buys the same products again from the order page, or complains.
- **Farmer:** sees the sale in the reports, fills up the stock, and asks for a withdrawal from the wallet once a week (BR-109).
- **Rider:** gets the next offer at once while the shift is on, hands in the cash, and asks for a withdrawal.
- **Admin:** confirms cash deposits, pays withdrawals and decides about complaints and failed deliveries.

## 8. Time limits

An admin can change all of these in Settings.

| What | Default | Setting |
|---|---|---|
| Goods are kept in the cart | 15 minutes, and 10 more at checkout | `Cart.HoldMinutes`, `Cart.CheckoutHoldMinutes` |
| Online payment | 30 minutes | `Payment.PendingTimeoutMinutes` |
| Shop accepts | 30 minutes | `Shop.AcceptTimeoutMinutes` |
| Rider goes to the shop: reminder, then the admins | 20 and 40 minutes | `Dispatch.PickupReminderMinutes`, `Dispatch.SlowAlertMinutes` |
| Waiting work is reported | every 24 hours | `Work.ReminderHours` |
| Rider answers an offer | 60 seconds | `Dispatch.OfferTimeoutSeconds` |
| Shop hands over fresh goods | 45 minutes after accepting | `Shop.FreshHandOverMinutes` |
| "Rider is close" message | 400 metres from the address | `Delivery.NearbyNotifyMeters` |
| Order on the same way is offered to one rider first | 20 seconds | `Dispatch.SameWaySeconds` |
| Complaint | 24 hours after the delivery (after the system heard of it) | `Complaint.WindowHours` |
| Next payout of a farmer | 7 days after the last request | `Withdrawal.FarmerEveryDays` |
| Photos of a hand-over are kept | 30 days | `Delivery.ProofKeepDays` |
| Order for a chosen time: packing and rider search start | 60 minutes before that time | `Delivery.SlotDispatchMinutes` |

## 9. Try it on the local computer

1. Start everything with `scripts/start-all.ps1`. The test accounts are in `D:\Web Application\LOCAL_LOGINS.md`.
2. Open the three apps in three browser windows: customer `http://localhost:4201`, farmer `http://localhost:4202`,
   rider `http://localhost:4203`.
3. Rider: start the shift and allow the location. The rider must be within 10 km of the shop.
4. Customer: order a product of the farmer's shop with cash on delivery.
5. Farmer: accept the order.
6. Rider: accept the offer.
7. Farmer: release the goods.
8. Rider: type the code from the customer's order page and confirm the delivery.
9. Look at the wallets of the farmer and the rider.

`python backend/tests/e2e/e2e_flow.py "D:/Web Application/keycloak/.env"` does the same steps through the API.
