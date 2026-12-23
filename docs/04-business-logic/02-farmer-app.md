# 04.2 — Farmer app (`farmer-app`)

Audience: farmers selling produce. Platform: Ionic + Angular, mobile-first (Android first, report future work
"mobile application for farmers"), also usable in the browser. Role: `farmer`. Low digital literacy is
expected: large buttons, Bangla by default, few steps per task, voice-friendly labels, clear status colours.

## Onboarding

| Step | Description | API | Rules |
|---|---|---|---|
| F0 | Register (`appType = Farmer`) or apply from an existing account | `Authentication/Register`, `Onboarding/Apply` | auth §4.3–4.4 |
| F1 | Verify email, log in | `Authentication/Login` | |
| F2 | Farmer profile: NID, farm name, experience, phone | `FarmerProfile/Upsert` | |
| F3 | Create shop: name, description, cover photo, contact, address + map pin | `FarmerShop/Create` | BR-60 |
| F4 | Wait for approval (status banner); can already add products as hidden drafts | `FarmerProfile/Get` | BR-60 |

## Screens and use cases

| # | Screen | Use cases | API | Rules |
|---|---|---|---|---|
| F5 | Dashboard | Today's orders, pending releases, revenue today/week/month, wallet balance, expiring products, low stock, rating | `FarmerDashboard/Summary` | |
| F6 | Shop settings | Edit shop, open/close toggle (vacation), cover/logo, location | `FarmerShop/Get`, `Update`, `SetOpen` | BR-60 |
| F7 | Products | List with stock, price, expiry countdown, status filter (active/hidden/expired) | `FarmerProduct/GetAll` | |
| F8 | Add/Edit product | Name, category, tag, unit, unit price, discount %, stock, min order, preservation flag, harvested/expiry time, campaigns, images | `FarmerProduct/Upsert`, `FarmerProduct/UploadImage`, `DeleteImage` | BR-61, BR-62 |
| F9 | Quick stock / price update | Restock, adjust (with reason), mark unavailable | `FarmerProduct/AdjustStock`, `SetAvailability` | BR-63 |
| F10 | Inventory (time-based) | Products ordered by remaining time; sold vs unsold; stock movement history | `FarmerInventory/ByExpiry`, `FarmerInventory/Movements`, `FarmerInventory/SoldUnsold` | BR-62, BR-63 |
| F11 | Order board | Tabs: New (waiting for the shop, countdown to `acceptBy`) · Preparing · Ready · Handed over · All; each card shows items to pack (cold-chain icon), customer area, payment method, earning, rider name/phone/vehicle or "looking for a rider"; live on notifications / status changes | `FarmerOrder/GetAll`, `FarmerOrder/Get` | BR-37, BR-40 |
| F12 | Accept / prepare / release | Accept or reject (reason) a new order within `Shop.AcceptTimeoutMinutes`; mark ready for pickup; when the rider arrives, release (needs an assigned rider) | `FarmerOrder/Accept`, `FarmerOrder/Reject`, `FarmerOrder/MarkReady`, `FarmerOrder/Release` | BR-37, BR-40 |
| F13 | Sales reports | Daily / weekly / monthly orders and revenue, most-sold products, monthly performance chart | `FarmerReport/Sales`, `FarmerReport/TopProducts`, `FarmerReport/Monthly` | |
| F14 | Wallet | Balance, ledger (order revenue, commission, withdrawals) | `Wallet/Get`, `Wallet/Transactions` | BR-50 |
| F15 | Withdraw | Request (amount, method bKash/Nagad/bank, account), history, cancel pending | `Withdrawal/Request`, `Withdrawal/GetAll`, `Withdrawal/Cancel` | BR-51, BR-52 |
| F16 | Reviews | Shop reviews and rating | `FarmerShop/Reviews` | |
| F17 | Farmer aid & prices | Blog posts with audience Farmer (crop disease, best practices), daily market prices | `PublicContent/*` | BR-72/73 |
| F18 | Notifications | New order, rider assigned, expiring product, withdrawal status | `Notification/*` + SignalR | BR-74 |
| F19 | Profile & help | Profile, language, password; help centre with chat (same pages as C17, topics for shops), feedback | `Profile/*`, `Support/Info`, `Create`, `Mine`, `Get`, `Reply`, `UploadPhoto`, `Resolve`; `PublicContent/Faq`, `Page`, `Feedback/Create` | BR-83 |
| F20 | Coupons (`/coupons`) | List by state with uses and money given, make and change (percent or taka, highest amount, smallest order, own products, first order, days, limits, shown or only with the code), stop, start, delete unused ones | `FarmerCoupon/GetAll`, `Save`, `Change` | BR-87 |
| F21 | Agreement (`/agreement`) | Read the text with the own commission %, sign with name and drawn signature, signed copies as PDF; banner while it is not signed | `FarmerAgreement/Get`, `Sign`, `Signed`, `Pdf` | BR-86 |
| F22 | Reports to print and save (`/reports/export`) | Orders, sales, products, stock, withdrawals, wallet … for a period (up to 366 days): print, CSV, PDF; order slip on the orders board (area only, no phone or street); product import from CSV on the products page | `FarmerReport/Get`, `Csv`, `Pdf`, `FarmerProduct/Import`, `ImportSample` | BR-84, BR-85 |
| F23 | Flash sale (`/sales`, `?id=`, `?product=`) | Campaigns to join; own sales by state with sold quantity and amount; make and change (product, price with the allowed range, limits, times), stop, delete | `FarmerSale/GetAll`, `PriceGuide`, `Save`, `Change`, `Campaigns` | farmer (BR-88) |

## Key flows

**Fulfil an order**
1. Order placed → farmer gets "New order OO-… (3 items)"; card appears under *New*.
2. Rider accepts → card moves to *Preparing* with rider details; farmer packs (perishables flagged
   "needs preservation").
3. Optional *Mark ready* notifies the rider.
4. Rider arrives → farmer taps *Release* → ShopOrder `Released`. When all shops released, the customer is told
   the order is on the way.
5. Delivery confirmed → farmer sees "Revenue credited ৳X" and the wallet balance increases.

**Time-based inventory**: the inventory screen sorts by `ExpiresAt`; products within 24 h are orange, within 2 h
red, expired grey (hidden from customers automatically). Farmers can extend expiry or discount to sell faster.

## Rules specific to farmers

- Can only see and change their own shop, products and shop orders (ownership checks).
- Cannot release a ShopOrder without an assigned rider; cannot release twice.
- Cannot delete a product that appears in an active order; deletion is soft and hides the product.
- Price changes never affect existing orders (snapshot, BR-12).
- Suspended farmer/shop: products hidden, no new orders, existing orders continue.
