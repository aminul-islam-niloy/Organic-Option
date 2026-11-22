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
| A10 | Orders | All orders with filters (date range: current month / previous month / specific day as in legacy, status, payment method, shop, customer); order detail with timeline, rider, payments | `AdminOrder/GetAll`, `AdminOrder/Get` | admin |
| A11 | Dispatch monitor | Orders waiting for rider, offer attempts, manual assign to rider, cancel | `AdminDispatch/Waiting`, `AdminDispatch/Assign`, `AdminOrder/Cancel` | admin |
| A12 | Failed deliveries | Resolve: re-dispatch, cancel with restock | `AdminOrder/ResolveFailed` | admin |
| A13 | Payments | Card payments (legacy "CardOrders"), COD payments ("CashOrders"), refunds pending → mark refunded | `AdminPayment/GetAll`, `AdminPayment/MarkRefunded` | admin |
| A14 | Withdrawals | Queue (pending/approved), approve, reject (reason), mark paid (reference); history with monthly totals | `AdminWithdrawal/GetAll`, `Approve`, `Reject`, `MarkPaid` | admin |
| A15 | Cash deposits | Rider COD deposits: confirm/reject; netting settlement | `AdminCashDeposit/GetAll`, `Confirm`, `Reject`, `SettleByNetting` | admin |
| A16 | Wallets | Any wallet ledger; manual adjustment with reason | `AdminWallet/Get`, `AdminWallet/Adjust` | super-admin |
| A17 | Blog / farmer aid | Create/edit/publish/archive posts, audience, category, cover image | `AdminBlog/*` | admin |
| A18 | Market prices | Daily price list per product/unit/market; copy yesterday's list | `AdminMarketPrice/*` | admin |
| A19 | Reviews | Hide/unhide reviews | `AdminReview/GetAll`, `SetHidden` | admin |
| A20 | Feedback | Inbox, change status, respond | `AdminFeedback/*` | admin |
| A21 | Settings | Platform settings (commission, rider share, dispatch timeout/radius, cash limit, min withdrawal, OTP) and delivery-charge rules | `AdminSettings/*` | super-admin |
| A22 | Audit | Login logs, order status history search | `AdminAudit/*` | super-admin |

## Rules specific to admins

- Every admin write is audited (`LastModifiedBy`), and money actions (approve/paid/confirm/adjust) store the
  admin id on the record.
- Approving a farmer sets `FarmerProfile Approved` and the shop `Active`; rejecting requires a reason and
  notifies the user.
- Withdrawal `MarkPaid` debits the wallet; it fails if the balance is insufficient (BR-51/52).
- Manual rider assignment still checks rider eligibility except the distance limit.
- Settings changes take effect for new orders only (charges are snapshotted).
- Admins cannot change their own roles or suspend themselves; the last super-admin cannot be removed.
