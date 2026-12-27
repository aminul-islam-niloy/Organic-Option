# 04.4 — Admin app (`admin-app`)

Audience: platform operators. Platform: Angular desktop web app (ng-zorro-antd tables/forms + Bootstrap grid),
no Ionic. Roles: `admin` (operations) and `super-admin` (admins, settings, destructive actions).

## Screens and use cases

| # | Screen | Use cases | API | Role |
|---|---|---|---|---|
| A1 | Dashboard | KPIs: orders today/month, GMV, delivery revenue, commission, active riders online, pending verifications, pending withdrawals, rider cash in hand total, orders waiting for a rider; charts: daily revenue, order status distribution, top shops/products | `AdminDashboard/Summary`, `AdminDashboard/RevenueChart` | admin |
| A2 | Users | Grid of all users (search, role, status), detail, suspend/activate, add/remove app role, send password reset, force logout | `AdminUser/GetAll`, `Get`, `SetStatus`, `AssignRole`, `RemoveRole`, `SendPasswordReset` | admin |
| A3 | Admins | Create admin, remove admin role | `AdminUser/CreateAdmin` | super-admin |
| A4 | Farmer verification | Queue of pending farmer profiles + shop; approve/reject with reason; suspend | `AdminFarmer/GetAll`, `Approve`, `Reject`, `Suspend` | admin |
| A5 | Shops | All shops, status, products count, rating, revenue; suspend/activate; open shop detail | `AdminShop/GetAll`, `Get`, `SetStatus` | admin |
| A6 | Rider verification | Pending riders with NID/licence; approve/reject; suspend | `AdminRider/GetAll`, `Approve`, `Reject`, `Suspend` | admin |
| A7 | Riders live | Online riders on a map, active deliveries, cash in hand per rider (legacy "Payable riders due") | `AdminRider/Online`, `AdminRider/CashDues` | admin |
| A8 | Catalog setup | Categories (name en/bn, delivery class, icon, order), tags | `AdminCategory/*`, `AdminTag/*` | admin |
| A9 | Products moderation | Search all products, block/unblock | `AdminProduct/GetAll`, `SetStatus` | admin |
| A10 | Orders | All orders with filters (date range: current month / previous month / specific day as in legacy, status, payment method, shop, customer); order detail with timeline, rider, payments, the other parts of the same checkout and the proof of delivery (code or photo with time and place) | `AdminOrder/GetAll`, `AdminOrder/Get` | admin (BR-99, BR-102) |
| A11 | Dispatch monitor | Orders waiting for rider, offer attempts, manual assign to rider, cancel | `AdminDispatch/Waiting`, `AdminDispatch/Assign`, `AdminOrder/Cancel` | admin |
| A12 | Failed deliveries | The same rider tries once more, another rider when the goods are back, or cancel; with or without pay for the trip. A rider who does not move: give the order to another one | `AdminOrder/Redispatch`, `TakeFromRider`, `Cancel` | admin (BR-42, BR-110 … BR-112) |
| A13 | Payments | Card payments (legacy "CardOrders"), COD payments ("CashOrders"), refunds pending → mark refunded. Tab "To check" (`?tab=check`): bKash payments, oldest first, with customer, amount, sender number and TrxID; confirm (with a question) or reject with a reason; number on the dashboard. SSLCommerz: risky payments wait here for a yes or no; "Refund" sends the money back through SSLCommerz, and the row shows "on its way", done or refused with the reason | `AdminPayment/GetAll`, `MarkRefunded`, `Review`, `Refund` | admin (BR-95, BR-106) |
| A14 | Withdrawals | Queue (pending/approved), approve, reject (reason), mark paid (reference); history with monthly totals | `AdminWithdrawal/GetAll`, `Approve`, `Reject`, `MarkPaid` | admin |
| A15 | Cash deposits | Rider COD deposits: confirm/reject; netting settlement | `AdminCashDeposit/GetAll`, `Confirm`, `Reject`, `SettleByNetting` | admin |
| A16 | Wallets | Any wallet ledger; manual adjustment with reason | `AdminWallet/Get`, `AdminWallet/Adjust` | super-admin |
| A17 | Blog / farmer aid | Create/edit/publish/archive posts in English and Bangla (one is enough), audience, category, branch, cover image upload; pages (terms, privacy …) and questions | `AdminContent/*` | admin |
| A18 | Market prices | Daily price list per product/unit/market; copy yesterday's list | `AdminMarketPrice/*` | admin |
| A19 | Reviews | Hide/unhide reviews | `AdminReview/GetAll`, `SetHidden` | admin |
| A20 | Feedback | Inbox with search, change status, respond (the e-mail is in the language of the person) | `AdminSupport/Feedbacks`, `RespondFeedback` | support, admin |
| A23 | Customer service (`/support`) | Queue by status with counts, mine / nobody yet, search and filters; conversation with photos, team notes, answers taken from the help centre, assign, priority, topic, solve; the person, their orders and other requests beside it | `AdminSupport/GetAll`, `Counts`, `Get`, `Answer`, `UploadPhoto`, `Update`, `Agents`, `Answers` | support, admin |
| A21 | Settings | Platform settings (commission, rider share, dispatch timeout/radius, cash limit, min withdrawal, OTP, bKash number and kind of account) and delivery-charge rules | `AdminSettings/*` | super-admin |
| A22 | Audit | Login logs, order status history search | `AdminAudit/*` | super-admin |
| A24 | Coupons (`/coupons`) | Coupons paid by the platform (all shops or one, also free delivery); coupons of the shops to look at, stop or start | `AdminCoupon/GetAll`, `Save`, `Change` | admin (BR-87) |
| A25 | Reports (`/reports`) | All reports, for the whole marketplace or one shop: print, CSV, PDF; product import for a shop on `/products` | `AdminReport/Get`, `Csv`, `Pdf`, `AdminProduct/Import/{shopId}` | admin (BR-84, BR-85) |
| A26 | Commission and agreements | Percent and signed agreements on the shop and rider sheet (new percent from a day), percent at the approval, texts with versions under Content → Agreements | `AdminAgreement/*` | admin (BR-86) |
| A27 | Flash sales (`/sales`) | Campaigns: make, change, stop, start, delete; all flash sales of the shops to look at or stop, filter by shop | `AdminSale/Campaigns`, `SaveCampaign`, `ChangeCampaign`, `GetAll`, `Change` | admin (BR-88) |
| A28 | Request orders (`/order-requests`) | List by status with search, detail with the offers, whom it was sent to (shops nearby, one shop, a hub) and the wanted time, cancel an abusive request | `AdminOrderRequest/GetAll`, `Get`, `Cancel` | admin (BR-46) |
| A29 | Featured shops (tab on `/shops`) | Feature a shop from a day until a day with its place, change, end | `AdminShop/SetFeatured` | admin (BR-90) |
| A30 | Delivery times (Settings) | Add, change, switch off, delete; orders planned per time | `AdminDeliverySlot/GetAll`, `Save`, `Delete` | admin (BR-91) |
| A31 | Collection hubs (`/hubs`) | Add and change hubs (names, phone, hours, address, pin on the map, note), switch off when no goods wait there; hub of a shop on the shop sheet (nearest first); the hub line on order and dispatch: on the way, at the hub, taken. No rider can be assigned before the goods are there. The own shop of a hub: open it with a person who runs it, choose another person, close it, open it again, show it to customers or hide it. A hub nobody ever used can be deleted | `AdminHub/GetAll`, `Save`, `ForShop`, `SetForShop`, `OpenShop`, `SetShopManager`, `SetShopOpen`, `ShowShop`, `Delete` | admin (BR-96, BR-107) |
| A32 | Best shops and riders (`/top`) | Two lists (shops, riders) with the numbers of the last days and since / until when they have the reward; search; only the best or all. Goals and advantages are in Settings → "Best shops and riders" | `AdminTop/Shops`, `Riders`, `AdminSettings/*` | admin (BR-108) |
| A33 | Goods on their way back (`/returns`) | List with state and age; who brings them; confirm for the shop. Tab "Lost or spoiled" with the number of open cases: what happened, the goods, what the shop would have earned; pay it, pay less or nothing with a reason. "They will not come back" on an open trip leads to the same form | `AdminGoodsReturn/GetAll`, `Arrange`, `Confirm`, `Losses`, `Loss`, `DecideLoss` | admin (BR-110, BR-120) |
| A34 | Certificates to check | Picture, PDF or page of the issuer; yes, or no with a reason | `AdminVerification/Certificates`, `ReviewCertificate` | admin (BR-116) |
| A35 | Changed NID, licence, vehicle | Old and new value side by side; yes or no with a reason | `AdminVerification/Changes`, `ReviewChange` | admin (BR-117) |
| A36 | New farmer or rider (on Users) | Name, e-mail, phone, language; the person gets a link for the password (48 hours). A known e-mail: give the role on the user instead | `AdminUser/InvitePartner` | admin |
| A37 | Comments (tab of Content) | Check, hide, answer as the Organic Option team | `AdminContent/Comments`, `AnswerComment`, `ModerateComment` | admin (BR-119) |
| A38 | Notifications (`/notifications`) | The admin's own messages as a page: filter, read, open the place they are about | `Notification/*` | admin |

## Rules specific to admins

- Every admin write is audited (`LastModifiedBy`), and money actions (approve/paid/confirm/adjust) store the
  admin id on the record.
- Approving a farmer sets `FarmerProfile Approved` and the shop `Active`; rejecting requires a reason and
  notifies the user.
- A bKash payment is confirmed only after the TrxID, the amount and the sender were found in the bKash app. A confirmed
  payment cannot be undone; for an order cancelled meanwhile the money goes to the customer's wallet (BR-95).
- Withdrawal `MarkPaid` debits the wallet; it fails if the balance is insufficient (BR-51/52).
- Manual rider assignment still checks rider eligibility except the distance limit.
- Settings changes take effect for new orders only (charges are snapshotted).
- Admins cannot change their own roles or suspend themselves; the last super-admin cannot be removed.
