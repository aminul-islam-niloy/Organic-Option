# 04.1 — Customer app (`customer-app`)

Audience: shoppers. Platform: Ionic + Angular (Android/iOS via Capacitor) and the same build as a responsive PWA.
Role: `customer`. Guest browsing is allowed; login is required for cart, checkout, favorites, reviews.

## Screens and use cases

| # | Screen | Use cases | API (controller/action) | Rules |
|---|---|---|---|---|
| C1 | Splash / location | Ask GPS permission or pick area; remember last location | — | |
| C2 | Home | Banners/campaigns (Ramadan, Eid, new customer), categories, nearby shops, fresh today, expiring soon deals, market price ticker | `PublicCatalog/Home`, `PublicShop/Nearby`, `PublicContent/MarketPrices` | BR-11, BR-64 |
| C3 | Search & filter | Text search, category, tag, price range, distance, sort (nearest, price, newest, expiring) | `PublicCatalog/SearchProducts` | BR-11 |
| C4 | Category | Products of a category | `PublicCatalog/SearchProducts` | |
| C5 | Shop | Shop info, open/closed, rating, distance, products, reviews, favorite toggle | `PublicShop/Get`, `PublicShop/Products`, `PublicShop/Reviews`, `CustomerFavorite/Toggle` | BR-65, BR-71 |
| C6 | Product detail | Images, price, discount, unit, stock, freshness (harvested/expires), shop link, add to cart with quantity | `PublicCatalog/GetProduct`, `CustomerCart/Add` | BR-11, BR-12 |
| C7 | Cart | Items grouped by shop, change quantity, remove, see per-shop subtotal; invalid items flagged | `CustomerCart/Get`, `Update`, `Remove`, `Clear` | BR-10, BR-11 |
| C8 | Checkout | Choose/add address (map pin), see delivery charge quote per shop, choose COD or Card, note, place order | `CustomerAddress/*`, `CustomerCheckout/Quote`, `CustomerCheckout/PlaceOrder` | BR-12–BR-17, BR-20/21 |
| C9 | Payment | Redirect to Stripe Checkout (in-app browser on mobile); return page polls payment status | `CustomerPayment/CreateSession`, `CustomerPayment/Status` | BR-21 |
| C10 | My orders | List with status chips; filter active/completed/cancelled | `CustomerOrder/GetAll` | |
| C11 | Order detail & tracking | Timeline (status history), shop orders, items, charges, rider name/phone/vehicle once assigned, live rider location on map while on delivery, delivery OTP, cancel button when allowed | `CustomerOrder/Get`, `CustomerOrder/Track`, `CustomerOrder/Cancel` | BR-02, BR-17, BR-43 |
| C12 | Review | Rate shop(s) of a delivered order | `CustomerReview/Create` | BR-70 |
| C13 | Favorites | Favorite shops list | `CustomerFavorite/GetAll` | BR-71 |
| C14 | Notifications | Inbox, unread badge, mark read/all read | `Notification/*` + SignalR | BR-74 |
| C15 | Blog & tips | Published posts for customers (health, news), market price list | `PublicContent/Blogs`, `PublicContent/Blog`, `PublicContent/MarketPrices` | BR-72/73 |
| C16 | Profile | Name, phone, avatar, language (en/bn), addresses, change password, logout, delete account request | `Profile/*`, `CustomerAddress/*`, `Authentication/ChangePassword` | |
| C17 | Help & feedback | Send feedback/complaint (optionally about an order) | `Feedback/Create` | |
| C18 | Become a seller / rider | Shortcut that opens the farmer/rider app store link or calls onboarding | `Onboarding/Apply` | auth §4.4 |
| C19 | Auth | Login, register, verify email notice, forgot password | `Authentication/*` with `appType = Customer` | auth §4 |

## Key flows

**Place order (COD)**
1. Cart → Checkout loads saved addresses and calls `Quote` with the selected address.
2. Customer confirms → `PlaceOrder { addressId | pin, paymentMethod: CashOnDelivery, note }`.
3. API validates all items (BR-11), reserves stock (BR-13), computes charges (BR-14), creates Order/ShopOrders/
   Items, clears the cart, notifies farmers, starts dispatch → returns `{ orderId, orderNo, status: Placed }`.
4. App shows the order tracking page; SignalR events update status (rider assigned → on delivery → delivered).

**Place order (Card)**: same, but status `PendingPayment`; app calls `CreateSession`, opens `checkoutUrl`,
then polls `Status` until `Paid` (webhook) or `Failed/Cancelled`; customer can retry payment within 30 minutes.

**Cancel**: allowed per BR-02; reason required; refund pending for paid orders.

## Validation messages (examples)

- "Some items in your cart are no longer available" (with item list) — BR-11.
- "Only 3.5 kg of Tomato left in stock" — BR-13.
- "Please choose a delivery location" — BR-15.

## Non-functional

- First contentful paint < 2 s on 4G for home; product lists paged (20 per page, infinite scroll).
- Works offline for browsing the last loaded home/cart (cache), orders require network.
- Bangla and English UI text (ngx-translate JSON files in the shared library).
