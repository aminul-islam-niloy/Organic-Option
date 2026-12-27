# 04.3 — Rider app (`rider-app`)

Audience: delivery riders. Platform: Ionic + Angular (Capacitor) on Android/iOS, also usable in a phone browser;
phone first (390 px), works on a laptop. Role: `rider`. Bangla by default, large touch targets, one page per tab with
animated sheets (`oo-sheet`: bottom sheet on phones, modal on desktop) instead of many pages.

Tabs: **Shift** (`/shift`) · **Delivery** (`/delivery`) · **History** (`/history`) · **Wallet** (`/wallet`) · **More**
(`/more`). The Shift tab shows a badge while an offer waits, the Delivery tab while a delivery is active.

## Onboarding

| Step | Screen / states | API | Rules |
|---|---|---|---|
| R0 | Register (`appType = Rider`) or apply from an existing account. "Create account" is on the login page (`/auth/register`); an admin can invite a rider by e-mail (link valid 48 hours) | `Authentication/Register`, `Onboarding/Apply` | auth §4.3–4.4 |
| R1 | **No rider profile** (`RiderProfile/Get` → 404): the Shift tab shows an onboarding card (SVG rider, 3 steps: profile → verification → go online) and opens the **profile sheet**: NID (10–17 digits), date of birth (≥ 18), phone, address (district, area, house/road), default vehicle, bag, cold box, driving licence (required for motorcycle / car / truck). Name and e-mail come from the account | `RiderProfile/Upsert` | BR-31 |
| R2 | **Pending**: card "documents being checked" with the submitted details and *Edit*. **Rejected**: the admin's reason + *Fix and resubmit* (saving puts the profile back to pending). **Suspended**: blocked card, contact support. Approved → the shift screen. Live: a `verification_*` notification reloads the profile | `RiderProfile/Get` | BR-31 |

Nothing that needs an approved rider (`RiderOffer/*`, `RiderShift/Start`) is called before approval — those answer 403
and the interceptor would show an error toast.

## Screens and use cases

| # | Screen | Use cases and states | API | Rules |
|---|---|---|---|---|
| R3 | Shift (`/shift`, home) | Status hero with an animated online / offline switch, "online since", vehicle · bag · cold-box chips, cash in hand vs limit bar (deposit link when over), *receiving offers* or the blocked reason (not approved · cash over limit · offline · location stale — translated in the app), today's deliveries / earnings, this month, rating. **Go online sheet**: vehicle (motorised needs a licence on the profile), bag (medium · large · container), cold-box toggle, current location (must be found) → start. **Go offline**: confirm sheet (refused by the API while a delivery is active — its message is shown). Active delivery banner → `/delivery`. With a limit of working hours: hours worked today, and when the time is used up from when the rider can go online again | `RiderShift/Current`, `RiderShift/Start`, `RiderShift/End`, `RiderProfile/Dashboard` | BR-31, BR-47, BR-53, BR-108 |
| R3a | Location sharing | While on shift the app sends its position every 30 s (`LocationService.locate()` → `RiderShift/Location`), at once after going online and when the app returns to the foreground; the hero shows "location shared hh:mm" or a warning with *Locate again*. In the installed app the position is also shared with the phone locked (`@capgo/background-geolocation`, only during the shift; written, not yet tried on a phone); in a browser the page must stay open. The API keeps a position only during a shift or a delivery and answers `false` otherwise, so the phone stops | `RiderShift/Location` | BR-43 |
| R4 | Offer | When an offer exists a sheet pops up on every tab (and a prominent card stays on the Shift tab): countdown ring from the server's `expiresAt`, pickup shop(s) with area and item count, cold-goods badge per shop, drop-off area, distance to the shop, ETA, estimated earning, cash to collect (COD), load kg + bag, *needs cold box*; vibration (+ short tone after the first tap) on a new offer. *Accept* → `/delivery`; *Decline*; at 0 s it closes as expired. "Offer no longer available" (409) is shown and the offer refetched. Live: SignalR `OfferCreated` (refetch) / `OfferWithdrawn` (close), reconnect refetch, 10 s polling fallback while online | `RiderOffer/Current` (204 = none), `RiderOffer/Accept/{offerId}`, `RiderOffer/Decline/{offerId}` | BR-32–BR-35, BR-38, BR-47 |
| R5 | Active delivery (`/delivery`) | Steps: go to the shop(s) → shop hands over (each shop: preparing / ready / released ✓) → go to the customer → deliver. Map (Leaflet) with the shop(s), the customer and the rider's own position; *Navigate* (Google Maps directions URL) to the next stop; *Call* shop / customer (`tel:`); items per shop, customer name, address, note; earning, cash to collect, cold-box badge. No delivery → empty state with a link to the Shift tab. Live: `OrderStatusChanged`, `NotificationReceived` (e.g. "released"), reconnect, 20 s polling | `RiderDelivery/Active` (204 = none) | BR-40, BR-43 |
| R6 | Confirm delivery (sheet) | Enabled once every shop released (delivery `picked_up`). `proofMode` `code_or_photo`: the customer's 4-digit code, or a photo of the goods at the door (`RiderDelivery/UploadProof` first); `code`: only the code; `none`: nothing; or the rider shows `riderCode` and the customer types it (BR-102); COD: "I collected ৳X" must be ticked → confirm; success → earning toast, back to the Shift tab | `RiderDelivery/Confirm` | BR-41, BR-50 |
| R7 | Report a problem (sheet) | Customer unreachable · refused · wrong address · shop closed (preset chips, text in the rider's language) + note → delivery failed, admins decide | `RiderDelivery/ReportFailure` | BR-42 |
| R8 | Give up the delivery (sheet) | Reasons from the `rider_cancel_reason` option set — accident (any time; the shift ends), wrong product from the shop (before the pickup is complete), items lost (after hand-over) — + note. The API decides what is allowed when; its message is shown in the sheet | `RiderDelivery/Cancel` | BR-45 |
| R9 | History (`/history`) | Square icon tabs Today · This week · This month · All with counts; cards: order no, status, date, drop-off area, distance, earning, cash collected; load more (20 per page); SVG empty state | `RiderDelivery/History` (`period` daily / weekly / monthly) | |
| R10 | Earnings & performance (top of History) | This month: deliveries, failed, earnings, km; bar chart of the last 6 months' earnings (SVG) | `RiderProfile/Performance?months=6`, `RiderProfile/Dashboard` | |
| R11 | Wallet (`/wallet`) | Balance (withdrawable), cash in hand (owed to the platform), ledger — shared `IonicWalletPage` (wallet slice) | `RiderWallet/Get`, `RiderWallet/Transactions` | BR-50, BR-53 |
| R12 | Withdraw | Request payout from balance, history, cancel pending (wallet slice) | `RiderWallet/RequestWithdrawal`, `Withdrawals`, `CancelWithdrawal` | BR-51, BR-52 |
| R13 | Deposit cash | Submit COD deposit (method, reference), history (wallet slice) | `RiderWallet/SubmitCashDeposit`, `RiderWallet/CashDeposits` | BR-53 |
| R14 | Rider guide | Blog posts with audience Rider (not built yet); weather for 7 days with advice for the road (`/weather`, also at the top of the shift page) | `PublicContent/*`, `PublicWeather/Forecast` | BR-72, BR-104 |
| R15 | Notifications | Offers, release confirmations, withdrawal/deposit status, verification result — shared notifications page; links: `/offers/*` → Shift, `/orders/*` → Delivery, `/wallet` → Wallet | `Notification/*` + SignalR | BR-74 |
| R16 | Profile & help (`/more`, `/profile`, `/help`) | Help centre with chat (same pages as C17, BR-83; an accident goes to the front of the queue). Shared account page (photo, name, phone, language, password, close account) + link to the **rider profile** page (verification status, NID, date of birth, phone, address, vehicle / bag / cold-box defaults, licence; edit in the profile sheet). On the profile: card "best riders" with what is reached, what is missing and the advantages (more orders at once, longer working time) | `Profile/*`, `RiderProfile/Get`, `RiderProfile/Upsert` | BR-108 |
| R17 | Agreement (`/agreement`) | Read the text with the own share %, sign, signed copies as PDF; needed before going online | `RiderAgreement/Get`, `Sign`, `Signed`, `Pdf` | BR-86 |
| R18 | Reports (`/reports`) | Deliveries, earnings, withdrawals, wallet for a period: print, CSV, PDF | `RiderReport/Get`, `Csv`, `Pdf` | BR-84 |
| R19 | Past offers (`/history/offers`) | Offers of a period with the answer (accepted, declined, time over, withdrawn) and the share accepted; withdrawn ones do not count | `RiderOffer/History`, `Summary` | BR-31 |
| R20 | Several orders on one way (`/delivery`) | With one order the page offers a second and third one that fit the way (goods at the same shop or hub, addresses at most 2 km apart, bag and cash limit kept): "take along". A switcher on top shows every order, the nearest address next; the badge on the tab counts them. Accident ends all of them | `RiderDelivery/ActiveAll`, `Route?deliveryId=`, `Nearby`, `TakeAlong` | BR-97 |
| R21 | Pickup at a collection hub (`/delivery`) | The stop shows the hub (address, phone, hours, note) and the order number on the pack. The rider presses "I took the goods" after a question; no farmer has to be there | `RiderDelivery/CollectFromHub` | BR-96 |
| R22 | Trips back to a shop (`/returns`) | Returns near me with the fixed pay, take one, picked up, given back; goods of my own failed delivery that I have to bring back. The shop confirms, then the pay is in the wallet | `RiderReturnTrip/Nearby`, `Mine`, `Move` | BR-110, BR-111 |
| R23 | Rider details (`/profile`) | New NID, birth date, licence or motor vehicle wait for the admin; the old ones count until then. No licence for bicycle, van and boat | `RiderProfile/Upsert` | BR-117 |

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

- Several orders on the same way at once, up to `Dispatch.BatchMaxOrders` (BR-97, BR-100); a top rider may take more (BR-108).
- No offers while: not approved, offline, location stale (>10 min), cash in hand above the limit, or
  suspended.
- Cannot end a shift with an active delivery.
- Earnings = delivery charge × rider share (default 100 %, legacy behaviour); visible before accepting.
- Withdrawals only from balance; cash in hand must be deposited (BR-51, BR-53).
- Without internet (BR-101, BR-102): running deliveries, route and the own code can be read. "Goods taken" (with a photo when the shop has no
  internet), "delivered" with code or photo, and problems are kept on the phone and sent later in the right order. Going online or offline
  and accepting an offer need internet. News that come too late (order cancelled or with another rider) go to an admin.

## Known gaps (2026-12-22)

- Background location (screen off) is written but not tried on a real phone: the Android and iPhone apps come later
  (test list: `projects/rider-app/NATIVE-LOCATION.md` in the frontend repository).
- Registration from the rider app: the shared login page shows "Create account" only for customers.
- `RiderShift/Current.blockedReason` comes in the language of the rider (2026-12-24); the reason of a failed delivery is
  the text the rider app sends (preset chips in the rider's language).
