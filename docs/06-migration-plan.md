# 06 — Migration plan (MVC monolith → clean architecture Web API)

## 1. Strategy

Rebuild, don't refactor in place: the legacy MVC app stays read-only in `legacy/OrganicOption.Mvc` as the
functional reference. Business rules are ported feature by feature into commands/queries with unit tests, the
schema is redesigned for PostgreSQL. **No data migration** (owner, 2026-12-22): Organic Option is new development —
there is no live old site and no data to move; the database starts empty (seed data, demo data only for local tests).

## 2. Phases

| Phase | Goal | Exit criteria |
|---|---|---|
| **P0 Foundation** | Docs, tracker, skills; backend solution with shared kernel, persistence, Keycloak auth, Swagger, health; docker-compose (Postgres + Keycloak realm) | Solution builds; initial migration generated; login works against Keycloak; unit tests green |
| **P1 Core commerce** | Catalog, shops, products, cart, checkout with delivery charge, COD orders, farmer order board/release, notifications | A customer can order from two shops with COD and both farmers can release (API-level e2e) |
| **P2 Delivery & money** | Rider onboarding, shifts, location, dispatch offers + worker expiry, delivery confirm, wallet ledger, withdrawals, cash deposits, Stripe card payments + webhook | Full order lifecycle including wallet postings verified by integration tests |
| **P3 Admin & content** | Admin endpoints (users, verification, orders, dispatch monitor, payments, finance), blog, market prices, feedback, reviews, dashboards, settings | Every legacy admin feature has an API equivalent |
| **P4 Frontend** | Angular workspace, shared libs, four apps (customer → farmer → rider → admin) | Apps run separately against the API |
| **P5 Data migration** | **Dropped** (owner, 2026-12-22): new development — no old site, no data to move | — |
| **P6 Enhancements** | SSLCommerz (bKash/Nagad), FCM push, Google Maps routing, PostGIS, refunds, multi-order batching, recommendations | per ticket |

## 3. Legacy feature → new module checklist

| Legacy controller/action | New module / endpoint | Tracker |
|---|---|---|
| Customer/Home Index, ProductDetail, ProductCategory, Products | `PublicCatalog/*` | BE-030 |
| Customer/Home Cart, Remove, RemoveToCart (session) | `CustomerCart/*` | BE-040 |
| Customer/Order Checkout GET/POST, delivery charge | `CustomerCheckout/Quote`, `PlaceOrder` | BE-041, BE-042 |
| Customer/Order CreatePayment, PaymentPage | `CustomerPayment/CreateSession`, webhook | BE-060 |
| Customer/Order UserOrders, OrderTracking, DeleteUserOrder | `CustomerOrder/GetAll`, `Track`, `Cancel` | BE-043 |
| Customer/Favorites | `CustomerFavorite/*` | BE-071 |
| Customer/Blog (CRUD) | `PublicContent/Blogs`, `AdminBlog/*` | BE-080 |
| Customer/Feedback | `Feedback/Create`, `AdminFeedback/*` | BE-082 |
| Customer/Notifications | `Notification/*` + SignalR | BE-050 |
| Customer/User, UserProfile, Account | `Profile/*`, `AdminUser/*` | BE-022, BE-085 |
| Customer/Language | frontend i18n + `Profile.PreferredLanguage` | FE |
| Farmer/FarmerShop Create/Edit/EditOpenStatus/Delete/Shop/AllShop/FarmerShop(nearby) | `FarmerShop/*`, `PublicShop/Nearby` | BE-031, BE-032 |
| Farmer/FarmerShop AddProduct/EditProduct/ProductDelete/ProductDetails | `FarmerProduct/*` | BE-033 |
| Farmer/FarmerShop CreateReview | `CustomerReview/Create` | BE-070 |
| Farmer/Inventory ShowAllProducts, ShowAllProductsByTime, ShowSoldProducts, ShowMostSoldProduct | `FarmerInventory/*`, `FarmerReport/*` | BE-034, BE-035 |
| Farmer/Inventory MyDailyOrders, WeeklyOrders, MonthlyOrders, AllOrdersGroupedByDate, AllOrdersWithOrderTakenCondition, OrderDetails | `FarmerOrder/GetAll`, `Get` | BE-044 |
| Farmer/Inventory ReleaseOrder | `FarmerOrder/Release` | BE-045 |
| Farmer/Inventory Wallet, FarmerRevenueDetails, RequestWithdraw, WithdrawHistory, CashoutRevenue | `Wallet/*`, `Withdrawal/*` | BE-064, BE-065 |
| Rider/Rider Create/Edit/RiderExist/RiderDashboard/RiderRevenueDetails | `RiderProfile/*`, `RiderDashboard/*` | BE-051 |
| Rider/Rider EditShift, UpdateShift | `RiderShift/Start`, `End`, `Location` | BE-052 |
| Rider/RiderOffer MyOffer, CreateDeliveryForAcceptedOrder | `RiderOffer/Current`, `Accept`, `Decline` + dispatch | BE-053, BE-054 |
| Rider/RiderDelivery Index, Details, RunningDeliveries, DeliveredOrders, ConfirmDelivery, RiderRevenue | `RiderDelivery/*` | BE-055 |
| Rider/Rider RequestWithdraw, WithdrawHistory, AdminWithdrawHistory | `Withdrawal/*`, `AdminWithdrawal/*` | BE-065 |
| Admin/ProductTypes, SpecialTag, Products | `AdminCategory/*`, `AdminTag/*`, `AdminProduct/*` | BE-036 |
| Admin/ProductPrice | `AdminMarketPrice/*`, `PublicContent/MarketPrices` | BE-081 |
| Admin/Role | `AdminUser/AssignRole` (Keycloak) | BE-085 |
| Admin/Wallet AdminViewWithdrawals, ApproveWithdraw, ConfirmWithdraw, AllWithdrawals, CardOrders | `AdminWithdrawal/*`, `AdminPayment/*` | BE-066, BE-061 |
| Customer/Order AllOrders (+filters), OrderDetails, CardOrders, CashOrders, DisplayOrdersOnList, Delete | `AdminOrder/*`, `AdminPayment/*`, `AdminDispatch/*` | BE-046, BE-061 |
| User/Deshboard (charts, revenue, rider dues, farmers, riders, lockout) | `AdminDashboard/*`, `AdminRider/CashDues`, `AdminUser/SetStatus`, `FarmerDashboard`, `RiderDashboard` | BE-087 |
| Identity pages (register/login/confirm email/2FA/external login) | Keycloak + `Authentication/*` | BE-020, BE-021 |

## 4. Data migration (P5) — not needed

Owner decision 2026-12-22: Organic Option is new development. There is no live old site and no legacy data to move,
so there is no migrator, rehearsal or cut-over. The database starts empty: reference data comes from the seed
(`SeedData*.cs`); local testing uses `backend/tests/e2e/seed_dev_users.py` and `seed_demo_shops.py`. The legacy code
is only a feature reference (§3). The earlier ETL plan is in git history.

## 5. Risks

| Risk | Mitigation |
|---|---|
| Keycloak not reachable from mobile networks | Backend-mediated login (only API is public); health checks |
| Dispatch logic under real load | Advisory locks, unique delivery per order, load test with k6 (BE-099) |
| Payment webhook missed | Reconciliation job polling Stripe for sessions `PendingPayment` > 10 min |
| Leaked legacy secrets | Rotate before any deployment |
