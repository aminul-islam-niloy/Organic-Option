# 04.1 — Customer app (`customer-app`)

Audience: shoppers. Platform: Ionic + Angular (Android/iOS via Capacitor) and the same build as a responsive PWA.
Role: `customer`. Guest browsing is allowed; login is required for cart, checkout, favorites, reviews.

## Screens and use cases

| # | Screen | Use cases | API (controller/action) | Rules |
|---|---|---|---|---|
| C1 | Splash / location | Ask GPS permission or pick area; remember last location | — | |
| C2 | Home | Banners/campaigns (Ramadan, Eid, new customer), categories in two rows beside a "where we deliver" card (saved default address, else the nearest shop's area; on its right the weather now, the time and the next three days, a tap opens `/weather`; the button "Within 5 km" changes the distance of all product rows) with Locate me and Daily price list (full list page `/prices`, grouped by category), section headings as cards (the cheapest-delivery card has the rider art and a same-route tip: each shop is charged its own delivery), nearby shops, **your usual picks** (signed in: the categories you order most, products nearest first), most popular near you, low prices, cheapest delivery (shops inside the first distance tier — titled "Free delivery" when that tier is ৳0), fresh today, expiring soon deals, market price ticker | `PublicCatalog/Home`, `PublicShop/Nearby`, `PublicCatalog/SearchProducts` (sort popular / price / nearest + radius), `CustomerOrder/FrequentCategories`, `Lookup/DeliveryCharges`, `PublicContent/MarketPrices`, `PublicWeather/Forecast` | BR-11, BR-14, BR-64, BR-103, BR-104 |
| C3 | Search & filter | Wide screens: left sidebar with search, distance (the same choice as in the top bar), order (ascending / descending — `direction`, null = the sort's natural order), price range (min/max + quick ranges), favourite shops (multi-select: the customer's favourites first, then the best-rated nearby, 5 in all — `shopIds`), quantity needed (1–6, 12+, multi-select — `quantities`: products orderable in that amount: stock ≥ q and min order ≤ q); categories (art icons, arrows, wheel scroll) and sort tabs (nearest, newest, price, expiring, popular) above the results; phones fold the filters behind a toggle | `PublicCatalog/SearchProducts`, `CustomerFavorite/GetAll`, `PublicShop/Nearby` | BR-11, BR-103 |
| C4 | Category | Illustrated scene with the category name on a sign (stall, tree, pond, barn, paddy, hives); item cards wrap (no sideways scroll; more than 4 items: smaller cards, one-line description); wide screens: left sidebar with the selected item (Clear) and the shops selling it — all shops of the category when nothing is selected — two per row (phones: one swipeable row); products on the right, newest first, 12 per page, next 12 on scroll | `PublicCatalog/SearchProducts` | |
| C5a | Shops near you (`/shops`) | Every shop around the customer: search by name, distance (500 m – 30+ km, default 7 km = `Shop.NearbyRadiusKm`), sort nearest / top rated, open now, category; list (infinite scroll) or map (customer's position, the radius circle, a pin per shop — its logo or the first letter of its name, open green / closed grey — click for a popup with open/closed, reviews, distance, address and Visit shop). Reached from the top bar ("Shops near you", its panel's All shops / View on map) and the home banner (See all / View on map) | `PublicShop/Nearby` (`sort`, `openOnly`, `categoryId`, `searchValue`, `radiusKm`) | BR-11 |
| C5 | Shop | Shop info, open/closed, rating, distance, products, reviews, favorite toggle | `PublicShop/Get`, `PublicShop/Products`, `PublicShop/Reviews`, `CustomerFavorite/Toggle` | BR-65, BR-71 |
| C6 | Product detail | Images, price, discount, unit, stock, freshness (harvested/expires), shop link, add to cart with quantity. Beside the price: what this product adds to the delivery of the cart, or that it comes separately. When it would cost more delivery: the same goods from the shop of the cart or a shop on the way, each with what it adds | `PublicCatalog/GetProduct`, `CustomerCart/Add`, `PublicCatalog/SameWay` | BR-11, BR-12, BR-89, BR-98 |
| C7 | Cart | Items grouped by shop, change quantity, remove, see per-shop subtotal; invalid items flagged. One block for each time a rider comes: which shops go together, the charge of each further shop, and why something comes separately. Under the lines: goods that add little or nothing to this delivery | `CustomerCart/Get`, `Update`, `Remove`, `Clear`, `PublicCatalog/SameWay` | BR-10, BR-11, BR-98, BR-99 |
| C8 | Checkout | Choose/add address (map pin), see delivery charge quote per shop, choose COD, Card or bKash, note, place order. Shops far from each other become several orders ("part 1 of 2") with one payment | `CustomerAddress/*`, `CustomerPayment/Options`, `CustomerCheckout/Quote`, `CustomerCheckout/PlaceOrder` | BR-12–BR-17, BR-20/21, BR-95, BR-98, BR-99 |
| C8a | Coupon | Type a code or choose from the coupons for the cart, with the saving or the reason why not; coupons on the shop page and (platform) on the home page can be chosen before; code and saving on the order, slip and e-mail | `CustomerCoupon/ForMyCart`, `PublicCoupon/GetAll`, `couponCode` in `Quote` and `PlaceOrder` | BR-87 |
| C9 | Payment | Redirect to Stripe Checkout (in-app browser on mobile); return page polls payment status. bKash, Nagad and other local ways open the page of SSLCommerz. A payment that is being checked, and money that goes back, are said in plain words on the order | `CustomerPayment/CreateSession`, `CustomerPayment/Status` | BR-21, BR-106 |
| C9a | bKash payment (`/orders/:id/payment`) | Steps for Send Money or Payment, number, amount and order number with copy buttons, time left, form for TrxID and own number; then "we are checking your payment"; after a rejection the reason and the form again; for a cancelled order the form for money sent before, and "in your wallet". Refreshes by itself | `CustomerPayment/Status`, `CustomerPayment/SubmitManual` | BR-95 |
| C10 | My orders | List with status chips; filter active/completed/cancelled | `CustomerOrder/GetAll` | |
| C11 | Order detail & tracking | Timeline (status history), shop orders, items, charges, rider name/phone/vehicle once assigned, live rider location on map while on delivery, delivery OTP, cancel button when allowed. When the shop brings the goods to a hub: where they are (on the way to the hub, at the hub since) and the pin of the hub on the map; a hint when the rider carries more orders (BR-96, BR-97). Parts of one checkout link to each other. The customer can give the code to the rider, type the rider's code, or confirm a delivery with photo later | `CustomerOrder/Get`, `CustomerOrder/Track`, `CustomerOrder/Cancel` | BR-02, BR-17, BR-43, BR-99, BR-102 |
| C12 | Review | Rate shop(s) of a delivered order | `CustomerReview/Create` | BR-70 |
| C13 | Favorites | Favorite shops list | `CustomerFavorite/GetAll` | BR-71 |
| C14 | Notifications | Inbox, unread badge, mark read/all read | `Notification/*` + SignalR | BR-74 |
| C15 | Articles & tips (`/blog`, `/blog/:id`) | Published articles for customers with a picture on every card; the article fills the page; comments with the answers of the team, everybody can write one (a guest gives a name and waits for the check); market price list | `PublicContent/Blogs`, `Blog`, `Comments`, `AddComment`, `DeleteComment`, `MarketPrices` | BR-72/73, BR-119 |
| C16 | Profile | Name, phone, avatar, language (en/bn), addresses, change password, logout, delete account request | `Profile/*`, `CustomerAddress/*`, `Authentication/ChangePassword` | |
| C17 | Help centre (`/help`, `/help/tickets`, `/help/tickets/:id`; help icon in the top bar, chat bubble on every page) | Search the questions, write to us (also from an order), chat with customer service with photos, my requests, mark as solved + stars; guests with name + e-mail and the link from the e-mail; feedback | `Support/Info`, `Create`, `Mine`, `Get`, `Reply`, `UploadPhoto`, `Resolve`; `PublicContent/Faq`, `Page`, `Feedback/Create` | BR-83 |
| C18 | Become a seller / rider | Shortcut that opens the farmer/rider app store link or calls onboarding | `Onboarding/Apply` | auth §4.4 |
| C20 | Request order (`/requests`, `/requests/new`, `/requests/:id`) | Own list without picking products: rows of name (category suggestion), quantity, unit, expected price; address; as soon as possible or a delivery time; "Who gets the list?": shops nearby, one shop (by distance and name) or a hub; with one shop the tick "make it an order when the shop says yes"; live estimate (subtotal, delivery ৳min–max, total); my requests with the shops' quotes side by side → accept → payment → normal order page. Entry: top bar, home card, empty search ("Can't find it? Request it"), shop page. An offer shows the shop's own name for the goods next to the one asked for; an offer from a hub's own shop carries the name of the hub, without stars | `CustomerOrderRequest/Options`, `Estimate`, `Create`, `GetAll`, `Get`, `Cancel`, `AcceptQuote` | BR-46, BR-105, BR-14, BR-107 |
| C19 | Auth | Login, register, confirm e-mail by the link of the mail, send that mail again, forgot password, choose a new password (the same pages in all four apps) | `Authentication/*` with `appType = Customer` | auth §4 |
| C21 | Reports (`/reports`) | Orders, spending and wallet for a period: print, CSV, PDF; slip of one order on its page | `CustomerReport/Get`, `Csv`, `Pdf` | BR-84 |
| C22 | Flash sale (`/sales`, `?campaign=`) | All products in a flash sale, nearest first, campaigns on top with countdown; row and campaigns on Home; countdown and quantity left on cards and the product page; split price in cart and checkout | `PublicSale/Campaigns`, `PublicCatalog/SearchProducts` (`onSale`, `saleCampaignId`) | public (BR-88) |
| C23 | Delivery time and pre-order | Checkout: as soon as possible or a day and time with the saving; badge and ready day on card, product page and cart line; the time on the order list and detail | `CustomerCheckout/Slots`, `Quote`, `PlaceOrder` (`slot`) | BR-91 |
| C24 | All categories (`/categories`) | Every category as a drawing, in sections; opened from "Categories" in the top bar | `Lookup/Categories` | |
| C25 | Goods to give back (`/complaints/:id`) | After an approved return: who brings the goods (a rider, I, or the shop), state, and the refund when the shop has them | `CustomerComplaint/Get` | BR-110 |
| C26 | Take money out (`/wallet`) | Refund money to bKash, Nagad, Rocket or a bank; bonus money stays for orders; history and cancel | `CustomerWallet/RequestWithdrawal`, `Withdrawals`, `CancelWithdrawal` | BR-51, BR-114, BR-118 |

## Key flows

**Place order (COD)**
1. Cart → Checkout loads saved addresses and calls `Quote` with the selected address.
2. Customer confirms → `PlaceOrder { addressId | pin, paymentMethod: CashOnDelivery, note }`.
3. API validates all items (BR-11), reserves stock (BR-13), computes charges (BR-14), creates Order/ShopOrders/
   Items, clears the cart, notifies farmers, starts dispatch → returns `{ orderId, orderNo, status: Placed }`.
4. App shows the order tracking page; SignalR events update status (rider assigned → on delivery → delivered).

**Place order (Card)**: same, but status `PendingPayment`; app calls `CreateSession`, opens `checkoutUrl`,
then polls `Status` until `Paid` (webhook) or `Failed/Cancelled`; customer can retry payment within 30 minutes.

**Place order (bKash)**: same, but `CreateSession` answers `manual: true` and the app opens its own payment page. The customer
pays in the bKash app and sends `SubmitManual { orderId, transactionId, senderNumber }`; the page then waits for the
decision of an admin (live message, and every 20 seconds).

**Cancel**: allowed per BR-02; reason required; refund pending for paid orders.

## Validation messages (examples)

- "Some items in your cart are no longer available" (with item list) — BR-11.
- "Only 3.5 kg of Tomato left in stock" — BR-13.
- "Please choose a delivery location" — BR-15.

## Non-functional

- First contentful paint < 2 s on 4G for home; product lists paged (20 per page, infinite scroll).
- Without internet (BR-101): the app opens, the newest 20 orders can be read with delivery code, rider and phone number, with a line that
  says how old they are. "I have received the goods" is kept on the phone and sent later. Placing an order needs internet; the button says so.
- Bangla and English UI text (ngx-translate JSON files in the shared library).
