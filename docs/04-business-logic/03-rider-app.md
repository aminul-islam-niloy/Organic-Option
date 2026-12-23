# 04.3 — Rider app (`rider-app`)

Audience: delivery riders. Platform: Ionic + Angular (Capacitor) on Android/iOS, also usable in a phone browser;
phone first (390 px), works on a laptop. Role: `rider`. Bangla by default, large touch targets, one page per tab with
animated sheets (`oo-sheet`: bottom sheet on phones, modal on desktop) instead of many pages.

Tabs: **Shift** (`/shift`) · **Delivery** (`/delivery`) · **History** (`/history`) · **Wallet** (`/wallet`) · **More**
(`/more`). The Shift tab shows a badge while an offer waits, the Delivery tab while a delivery is active.

## Onboarding

| Step | Screen / states | API | Rules |
|---|---|---|---|
| R0 | Register (`appType = Rider`) or apply from an existing account. The shared login page offers "Create account" only in the customer app today (gap, see below) | `Authentication/Register`, `Onboarding/Apply` | auth §4.3–4.4 |
| R1 | **No rider profile** (`RiderProfile/Get` → 404): the Shift tab shows an onboarding card (SVG rider, 3 steps: profile → verification → go online) and opens the **profile sheet**: NID (10–17 digits), date of birth (≥ 18), phone, address (district, area, house/road), default vehicle, bag, cold box, driving licence (required for motorcycle / car / truck). Name and e-mail come from the account | `RiderProfile/Upsert` | BR-31 |
| R2 | **Pending**: card "documents being checked" with the submitted details and *Edit*. **Rejected**: the admin's reason + *Fix and resubmit* (saving puts the profile back to pending). **Suspended**: blocked card, contact support. Approved → the shift screen. Live: a `verification_*` notification reloads the profile | `RiderProfile/Get` | BR-31 |

Nothing that needs an approved rider (`RiderOffer/*`, `RiderShift/Start`) is called before approval — those answer 403
and the interceptor would show an error toast.

## Screens and use cases

| # | Screen | Use cases and states | API | Rules |
|---|---|---|---|---|
| R3 | Shift (`/shift`, home) | Status hero with an animated online / offline switch, "online since", vehicle · bag · cold-box chips, cash in hand vs limit bar (deposit link when over), *receiving offers* or the blocked reason (not approved · cash over limit · offline · location stale — translated in the app), today's deliveries / earnings, this month, rating. **Go online sheet**: vehicle (motorised needs a licence on the profile), bag (medium · large · container), cold-box toggle, current location (must be found) → start. **Go offline**: confirm sheet (refused by the API while a delivery is active — its message is shown). Active delivery banner → `/delivery` | `RiderShift/Current`, `RiderShift/Start`, `RiderShift/End`, `RiderProfile/Dashboard` | BR-31, BR-47, BR-53 |
| R3a | Location sharing | While on shift the app sends its position every 30 s (`LocationService.locate()` → `RiderShift/Location`), at once after going online and when the app returns to the foreground; the hero shows "location shared hh:mm" or a warning with *Locate again*. **Background location on a device needs a Capacitor background-geolocation plugin (not installed)** — until then the app must stay open | `RiderShift/Location` | BR-43 |
| R4 | Offer | When an offer exists a sheet pops up on every tab (and a prominent card stays on the Shift tab): countdown ring from the server's `expiresAt`, pickup shop(s) with area and item count, cold-goods badge per shop, drop-off area, distance to the shop, ETA, estimated earning, cash to collect (COD), load kg + bag, *needs cold box*; vibration (+ short tone after the first tap) on a new offer. *Accept* → `/delivery`; *Decline*; at 0 s it closes as expired. "Offer no longer available" (409) is shown and the offer refetched. Live: SignalR `OfferCreated` (refetch) / `OfferWithdrawn` (close), reconnect refetch, 10 s polling fallback while online | `RiderOffer/Current` (204 = none), `RiderOffer/Accept/{offerId}`, `RiderOffer/Decline/{offerId}` | BR-32–BR-35, BR-38, BR-47 |
| R5 | Active delivery (`/delivery`) | Steps: go to the shop(s) → shop hands over (each shop: preparing / ready / released ✓) → go to the customer → deliver. Map (Leaflet) with the shop(s), the customer and the rider's own position; *Navigate* (Google Maps directions URL) to the next stop; *Call* shop / customer (`tel:`); items per shop, customer name, address, note; earning, cash to collect, cold-box badge. No delivery → empty state with a link to the Shift tab. Live: `OrderStatusChanged`, `NotificationReceived` (e.g. "released"), reconnect, 20 s polling | `RiderDelivery/Active` (204 = none) | BR-40, BR-43 |
| R6 | Confirm delivery (sheet) | Enabled once every shop released (delivery `picked_up`). Customer's 4-digit code when `requiresOtp`; COD: "I collected ৳X" must be ticked → confirm; success → earning toast, back to the Shift tab | `RiderDelivery/Confirm` | BR-41, BR-50 |
| R7 | Report a problem (sheet) | Customer unreachable · refused · wrong address · shop closed (preset chips, text in the rider's language) + note → delivery failed, admins decide | `RiderDelivery/ReportFailure` | BR-42 |
| R8 | Give up the delivery (sheet) | Reasons from the `rider_cancel_reason` option set — accident (any time; the shift ends), wrong product from the shop (before the pickup is complete), items lost (after hand-over) — + note. The API decides what is allowed when; its message is shown in the sheet | `RiderDelivery/Cancel` | BR-45 |
| R9 | History (`/history`) | Square icon tabs Today · This week · This month · All with counts; cards: order no, status, date, drop-off area, distance, earning, cash collected; load more (20 per page); SVG empty state | `RiderDelivery/History` (`period` daily / weekly / monthly) | |
| R10 | Earnings & performance (top of History) | This month: deliveries, failed, earnings, km; bar chart of the last 6 months' earnings (SVG) | `RiderProfile/Performance?months=6`, `RiderProfile/Dashboard` | |
| R11 | Wallet (`/wallet`) | Balance (withdrawable), cash in hand (owed to the platform), ledger — shared `IonicWalletPage` (wallet slice) | `RiderWallet/Get`, `RiderWallet/Transactions` | BR-50, BR-53 |
| R12 | Withdraw | Request payout from balance, history, cancel pending (wallet slice) | `RiderWallet/RequestWithdrawal`, `Withdrawals`, `CancelWithdrawal` | BR-51, BR-52 |
| R13 | Deposit cash | Submit COD deposit (method, reference), history (wallet slice) | `RiderWallet/SubmitCashDeposit`, `RiderWallet/CashDeposits` | BR-53 |
| R14 | Rider guide | Blog posts with audience Rider (not built yet) | `PublicContent/*` | BR-72 |
| R15 | Notifications | Offers, release confirmations, withdrawal/deposit status, verification result — shared notifications page; links: `/offers/*` → Shift, `/orders/*` → Delivery, `/wallet` → Wallet | `Notification/*` + SignalR | BR-74 |
| R16 | Profile & help (`/more`, `/profile`, `/help`) | Help centre with chat (same pages as C17, BR-83; an accident goes to the front of the queue). Shared account page (photo, name, phone, language, password, close account) + link to the **rider profile** page (verification status, NID, date of birth, phone, address, vehicle / bag / cold-box defaults, licence; edit in the profile sheet) | `Profile/*`, `RiderProfile/Get`, `RiderProfile/Upsert` | |
| R17 | Agreement (`/agreement`) | Read the text with the own share %, sign, signed copies as PDF; needed before going online | `RiderAgreement/Get`, `Sign`, `Signed`, `Pdf` | BR-86 |
| R18 | Reports (`/reports`) | Deliveries, earnings, withdrawals, wallet for a period: print, CSV, PDF | `RiderReport/Get`, `Csv`, `Pdf` | BR-84 |

## Key flows

**Receive and accept an offer**
1. Rider is online with a fresh location. Dispatch picks the nearest eligible rider (BR-31) and creates an offer.
2. Rider app gets SignalR `OfferCreated` (or finds it via `RiderOffer/Current` when resuming / by polling) → offer
   sheet with vibration and the countdown computed from the server's `ExpiresAt`.
3. Accept → server re-checks eligibility and expiry → `Delivery` created → app opens *Active delivery*;
   farmer and customer are notified. If another rider got it first or it expired: "Offer no longer available".
4. Decline or timeout → offer goes to the next rider; rider stays online.

**Complete a delivery**
1. Go to each shop; the farmer releases the shop order (rider sees "Released by <shop>").
2. When all shops released → status *On the way*; rider navigates to the customer.
3. At the door: collect COD cash if applicable, enter OTP, confirm → earning credited, cash in hand updated,
   rider available for the next offer.

**Give up a delivery (BR-45)**: accident before anything was handed over → the order goes back to the rider search
and the rider goes offline; any other case → delivery failed, an admin decides.

## Rules specific to riders

- One active delivery at a time (MVP). Same-route multi-order batching is a phase-3 item (BE-095).
- No offers while: not approved, offline, location stale (>10 min), cash in hand above the limit, or
  suspended.
- Cannot end a shift with an active delivery.
- Earnings = delivery charge × rider share (default 100 %, legacy behaviour); visible before accepting.
- Withdrawals only from balance; cash in hand must be deposited (BR-51, BR-53).

## Known gaps (2026-12-22)

- Background location (app closed / screen off) needs a Capacitor background-geolocation plugin; offers on a closed
  app need FCM data pushes (push slice).
- Registration from the rider app: the shared login page shows "Create account" only for customers.
- `RiderShift/Current.blockedReason` comes in the language of the rider (2026-12-24); the reason of a failed delivery is
  the text the rider app sends (preset chips in the rider's language).
