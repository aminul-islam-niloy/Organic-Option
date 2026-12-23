# 00 — Project understanding (legacy Organic Option)

Source material: `Organic Option final report.docx.md` (project report) and the legacy ASP.NET Core 6 MVC
application, now kept unchanged in `legacy/OrganicOption.Mvc/` for reference.

## 1. What the product is

Organic Option is a **direct farmer-to-customer marketplace with its own delivery network**.

| Actor | Goal |
|---|---|
| **Customer** | Find fresh produce from nearby farmer shops, order across several shops in one checkout, pay by card or cash on delivery (COD), track the order, review the shop. |
| **Farmer** | Open a shop, list perishable products with an expiry time, see stock/sales analytics, release orders to riders, receive revenue and withdraw it. |
| **Rider** | Go on shift with a vehicle and bag type, receive delivery offers from nearby shops (60-second accept window), pick up, deliver, collect COD cash, earn delivery fees, withdraw earnings. |
| **Admin / SuperAdmin** | Manage users and roles, categories/tags, all orders and payments, withdrawals, rider cash dues, blog/farmer-aid content, the daily market price list, feedback. |
| Unregistered visitor | Browse shops and products; must register to order. |

Main problems it addresses (report ch. 1–2): middlemen take margin, perishable produce gets wasted after
harvest, farmers lack digital tools, and local riders lack work.

## 2. Functional requirements (from the report, §3.5)

| ID | Requirement | Roles | Priority |
|---|---|---|---|
| FR-01 | User profile and account management | All | High |
| FR-02 | Shop management for farmers | Farmer, Admin | High |
| FR-03 | Delivery operations | Rider | Medium |
| FR-04 | Administrative tools | Admin | High |
| FR-05 | Product and order tracking | Customer, Farmer | High |
| FR-06 | Multiple payment methods (card, COD, mobile banking later) | Customer, Admin | High |
| FR-07 | Reporting and analytics | Admin | Medium |
| FR-08 | Notification system | All | Medium |
| FR-09 | Authentication and authorization | All | High |
| FR-10 | Inventory system (time-based / perishable) | Farmer | High |
| FR-11 | Farmer education (blog) and daily product price | Customer, Farmer, Admin | Medium |
| FR-12 | Shop review and feedback | Customer | Medium |
| FR-13 | Shop order management | Farmer, Admin | High |

Non-functional (§3.6): performance, security, scalability, usability, mobile responsiveness, 24/7
availability, data integrity, user help. The report's JMeter run showed 1.4 s average and 38.7 s max response
time; that is the performance baseline to beat.

Future work listed in the report (ch. 7), now part of the roadmap: SSLCommerz (bKash/Nagad) instead of
Stripe-only, Google Maps routing, Bangla language switch, refunds, a mobile app for farmers, and price
recommendation/AI.

## 3. Legacy implementation map

Single ASP.NET Core 6 MVC project, SQL Server, ASP.NET Identity + Google login, Razor views, Bootstrap/jQuery,
Stripe Checkout, session-based cart, en/bn localization, SMTP email.

| Area | Controllers | What they do |
|---|---|---|
| Customer | Home, Order, Favorites, Blog, Feedback, Notifications, User, UserProfile, Account, Language | Catalog browse, session cart, checkout + delivery charge, Stripe session, user orders, favorites, blog CRUD, feedback, notifications, admin user list (sic) |
| Farmer | FarmerShop, Inventory | Shop CRUD (cover photo stored as `byte[]`), nearby shops (radius 7 km), product add/edit with images in `wwwroot/Images`, reviews, order release, revenue, withdrawals, sold/unsold/time-based reports |
| Rider | Rider, RiderOffer, RiderDelivery | Rider profile, shift start/stop, offer screen, accept → `Delivery`, running/delivered lists, confirm delivery, revenue, withdrawals |
| Admin | Products, ProductTypes, SpecialTag, ProductPrice, Role, Wallet | Catalog lookups, daily market price, role assign, withdrawal approve/confirm, card orders |
| User | Deshboard | Role dashboards, admin revenue charts, rider dues, farmer/rider lists, lockout |

Entities: `ApplicationUser`, `Address`, `FarmerShop`, `Products`, `ProductTypes`, `SpecialTag`, `ProductImage`,
`InventoryItem`, `Order`, `OrderDetails`, `ShopReview`, `Favorite`, `RiderModel`, `Shift`, `Delivery`,
`WithdrawalHistory`, `Notification`, `BlogPost`, `FeedBack`, `ProductPrice`.

### 3.1 Business rules found in code (must be preserved)

- **Delivery charge** (`OrderController.Checkout`): group cart items by shop. For each shop:
  `max over items(baseCharge(distance(customer, shop)) + additionalCharge(item))`; total = sum of shops.
  - Distance tiers (km, haversine): ≤5 → 50, ≤10 → 100, ≤20 → 150, ≤50 → 200, >50 → 300.
  - Quantity tiers for `Item`/`Kg`: ≤5 → 0, ≤40 → 50, ≤100 → 100, ≤500 → 200, ≤1000 → 400, >1000 → 600.
  - `Liter` (dairy): ≤5 → 0, ≤40 → 50, ≤100 → 100, ≤500 → 300, ≤1000 → 500, >1000 → 800.
  - Cattle sold per item: 1000 per head.
  - Result: buying many items from one shop costs little; buying from several or distant shops costs more
    (report §1.2).
- **Rider offer**: orders not yet offered are shown to an on-shift rider for **1 minute** with shop, customer,
  estimated time `distance / 30 km/h + 7 min` and income = order delivery charge. On accept, a `Delivery` is
  created, order becomes *OrderTaken*, farmer notified.
- **Release**: when the rider arrives, the farmer releases the order → *OnDelivery*, customer notified,
  product amount credited to shop revenue.
- **Confirm delivery**: rider revenue += delivery charge; rider due += cash collected (COD); order *Delivered*.
- **Withdrawals**: farmer/rider request → admin approves → admin confirms (deducts balance) → notification.
- **Rider due**: COD cash a rider holds must be paid back to the platform after a limit.
- **Perishables**: product has creation and expiration time; farmer sees products ordered by remaining time.
- **Nearby shops**: shops within a radius (default 7 km) of the user's location.
- **Reviews** only after delivery; shop has overall rating and review count.

### 3.2 Defects and risks in the legacy code (fixed by the new design)

| # | Problem | Where | New design |
|---|---|---|---|
| L1 | Stock is never decremented at checkout (only `SoldQuantity` grows) → overselling | `UpdateFarmerStore` | Atomic stock reservation + `StockMovement` ledger |
| L2 | Order number = row count + 1 → duplicates under concurrency | `GetOrderNo` | PostgreSQL sequence |
| L3 | Stripe amount sent as `(long)total` in **USD** (not cents, wrong currency); payment never confirmed by webhook; success URL hard-coded to localhost | `CreatePayment` | Payment gateway abstraction, BDT, minor units, signed webhook |
| L4 | Rider dispatch uses a `static nextOrderIndex`, measures distance from the *current user's profile* instead of the rider, and accepts riders within **15 000 km** | `RiderOfferController` | `DeliveryOffer` table, per-rider live location, configurable radius, worker-driven 60 s expiry |
| L5 | Offer state held in session → lost on another device/app | `RiderOffer` | Server-side offers |
| L6 | Rider can withdraw `Revenue + RiderDue`, i.e. the platform's COD cash | `RequestWithdraw`, `ConfirmWithdraw` | Wallet ledger: `Balance` (withdrawable) vs `CashInHand` (owed to platform) |
| L7 | Farmer revenue credited at release even if the delivery later fails | `ReleaseOrder` | Credit on *Delivered* |
| L8 | Any farmer can release any order id (no ownership check) | `ReleaseOrder` | Ownership checks in handlers |
| L9 | Delivery-charge rules duplicated and inconsistent between checkout and rider code; category matched by string ("Cattle", "Fruits", "Dairy") | Order/RiderOffer controllers | One `DeliveryChargeCalculator`, rules in `DeliveryChargeRules` table, `ProductCategory.DeliveryClass` |
| L10 | Images saved under original file name (collisions); shop cover as `byte[]` in DB | FarmerShop | File storage service, URLs in DB |
| L11 | Cart in server session → not usable from mobile apps | `SessionExtensions` | Server-side `CartItems` per customer |
| L12 | Lists loaded fully then filtered in memory (`ToList()` then `Where`) | many | SQL filtering/paging (`AsNoTracking`, `Skip/Take`) |
| L13 | Secrets (Google client secret, Stripe key, SMTP) committed in `appsettings.json` | config | User secrets / env vars; **rotate the leaked keys** |
| L14 | Hard deletes of orders by customer/admin | Order | Cancellation status + soft delete |
| L15 | `DateTime.Now` everywhere (server local time) | all | `DateTimeOffset.UtcNow`, `timestamptz` |
| L16 | One server renders all four role UIs (report §5.4 "very difficult") | architecture | One Web API + four separately built Angular apps |

## 4. Target product

- **Backend**: one ASP.NET Core 10 Web API in clean architecture (see `01-backend-architecture.md`),
  PostgreSQL, Keycloak, SignalR notifications, a background worker for dispatch, expiry and cleanup jobs.
- **Frontend**: Angular monorepo with four apps (customer, farmer, rider, admin) built and run separately,
  sharing the API client, auth and UI libraries (`05-frontend-architecture.md`). Customer, farmer and rider
  apps use Ionic + Capacitor for mobile; admin is a desktop web app. UI: ng-zorro-antd (Ant Design) + Bootstrap grid.
- **Auth**: Keycloak realm with roles `customer`, `farmer`, `rider`, `admin`, `super-admin`
  (`02-auth-keycloak.md`).
- **Data**: new PostgreSQL schema (`03-database-design.md`) that starts empty — new development, there is no old
  site and no legacy data to migrate (owner, 2026-12-22).
