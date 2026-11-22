# 04.3 — Rider app (`rider-app`)

Audience: delivery riders. Platform: Ionic + Angular on Android/iOS (Capacitor geolocation, background location
while on shift, local notifications, vibration for offers). Role: `rider`.

## Onboarding

| Step | Description | API | Rules |
|---|---|---|---|
| R0 | Register (`appType = Rider`) or apply from an existing account | `Authentication/Register`, `Onboarding/Apply` | auth §4.3–4.4 |
| R1 | Rider profile: full name, NID, date of birth, phone, address, driving licence (motorised vehicles), default vehicle and bag type | `RiderProfile/Upsert` | |
| R2 | Pending verification banner until an admin approves | `RiderProfile/Get` | BR-31 |

## Screens and use cases

| # | Screen | Use cases | API | Rules |
|---|---|---|---|---|
| R3 | Home / shift | Go online: pick vehicle (bicycle, motorcycle, van, truck, car, boat) and bag (medium, large, container); go offline; shows today's earnings, deliveries, cash in hand vs limit | `RiderShift/Start`, `RiderShift/End`, `RiderShift/Current`, `RiderDashboard/Summary` | BR-31, BR-53 |
| R4 | Location sharing | Background ping every 15–30 s while online | `RiderShift/Location` | BR-43 |
| R5 | Offer (full-screen) | 60-second countdown, pickup shop(s) with distance, drop-off area, ETA, estimated earning, COD amount, items/bag needed; Accept / Decline | `RiderOffer/Current`, `RiderOffer/Accept`, `RiderOffer/Decline` + SignalR `OfferCreated` | BR-32–BR-35 |
| R6 | Active delivery | Step view: go to shop(s) → wait for release → go to customer → deliver. Map with shop and customer pins, call shop/customer, navigation hand-off to Google Maps | `RiderDelivery/Active` | BR-40 |
| R7 | Confirm delivery | Enter customer OTP (when required), confirm COD cash collected | `RiderDelivery/Confirm` | BR-41 |
| R8 | Report problem | Customer unreachable / refused / address wrong / shop closed, with note | `RiderDelivery/ReportFailure` | BR-42 |
| R9 | History | Delivered/failed deliveries, filter daily/weekly/monthly | `RiderDelivery/History` | |
| R10 | Earnings & performance | Monthly completed deliveries and earnings chart, rating | `RiderReport/Performance` | |
| R11 | Wallet | Balance (withdrawable), cash in hand (owed to platform), ledger | `Wallet/Get`, `Wallet/Transactions` | BR-50, BR-53 |
| R12 | Withdraw | Request payout from balance, history | `Withdrawal/*` | BR-51, BR-52 |
| R13 | Deposit cash | Submit COD deposit (method, reference), history | `CashDeposit/Submit`, `CashDeposit/GetAll` | BR-53 |
| R14 | Rider guide | Blog posts with audience Rider | `PublicContent/*` | BR-72 |
| R15 | Notifications | Offers, release confirmations, withdrawal/deposit status, verification result | `Notification/*` + SignalR | BR-74 |
| R16 | Profile & help | Profile, vehicle defaults, language, password, feedback | `Profile/*`, `RiderProfile/*` | |

## Key flows

**Receive and accept an offer**
1. Rider is online with a fresh location. Dispatch picks the nearest eligible rider (BR-31) and creates an offer.
2. Rider app gets SignalR `OfferCreated` (or finds it via `RiderOffer/Current` when resuming) → full-screen
   offer with sound/vibration and a 60 s countdown computed from server `ExpiresAt`.
3. Accept → server re-checks eligibility and expiry → `Delivery` created → app opens *Active delivery*;
   farmer and customer are notified. If another rider got it first or it expired: "Offer no longer available".
4. Decline or timeout → offer goes to the next rider; rider stays online.

**Complete a delivery**
1. Go to each shop; the farmer releases the shop order (rider sees "Released by <shop>").
2. When all shops released → status *On the way*; rider navigates to the customer.
3. At the door: collect COD cash if applicable, enter OTP, confirm → earning credited, cash in hand updated,
   rider available for the next offer.

## Rules specific to riders

- One active delivery at a time (MVP). Same-route multi-order batching is a phase-3 item (BE-095).
- No offers while: not approved, offline, location stale (>10 min), cash in hand above the limit, or
  suspended.
- Cannot end a shift with an active delivery.
- Earnings = delivery charge × rider share (default 100 %, legacy behaviour); visible before accepting.
- Withdrawals only from balance; cash in hand must be deposited (BR-51, BR-53).
