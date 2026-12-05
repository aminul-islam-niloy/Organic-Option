# Prompt — from demo to a real product (customer, farmer, rider, admin)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It is large on purpose: the session works through the parts **in order**, finishes and verifies one part before the
next, and keeps `docs/TASK_TRACKER.md` current so a later session can resume where this one stopped.

```text
Turn Organic Option from a demo into a real product. Work through parts A–J below in order. Finish one part
(backend + frontend + verification + tracker) before starting the next. If the session runs low on room, stop at a
part boundary, update the tracker, and tell me where to resume.

Read first:
1. `CLAUDE.md` (both repositories), then the skills `.claude/skills/organic-option-backend` and
   `.claude/skills/organic-option-frontend` (load with the Skill tool).
2. `docs/04-business-logic/00-shared-rules.md` … `04-admin-app.md` (screens C*, F*, R*, A*, rules BR-xx),
   `docs/07-api-conventions.md` (routes, errors, realtime events), `docs/TASK_TRACKER.md` (what exists, 🧪 items).
3. The existing code before adding anything: the backend already has cart, checkout, COD / Stripe / SSLCommerz
   payments, multiple product images (`ProductImage`), reviews, favourites, order cancel, order tracking, rider
   offers and delivery (delivery OTP), wallets and withdrawals, worker jobs (`delivery.dispatch`,
   `sales.unpaid_order_expiry`, `catalog.product_expiry`, `content.notification_retention`), FCM push, SignalR
   (`/hubs/notify`) and SMTP e-mail (`AccountEmailService`). Reuse them; extend, do not duplicate.

Rules:
- No subagents. Do not git commit or push unless I ask; never add a Co-Authored-By / Claude line to commits.
- No deployment files. `projects/api-services` is generated (Debug build of the WebApi) — never edit it.
- Tracker: ✅ only for what you built AND ran against the live stack; 🧪 for written but not run. New rows per part.
- en + bn for every text (parity check), BDT only, Bangla-capable font. Phone first, then laptop (1366) and wide.
- Customer look stays: square cards with a light border, rounded banners (`--oo-banner-radius`), full-width
  container, art/SVG scenes. Verify every screen in a real browser (Playwright, `channel: 'chrome'`) at 390, 1366
  and 1920 wide, en and bn, 0 console errors; look at the screenshots, do not only count elements.
- Personal data: never log it; `[Encrypted]` for identifiers; the AI help center sees only the signed-in user's data.
- External services (AI, e-mail, SMS, map tiles, payment gateways) only through interfaces in Common with an
  Infrastructure implementation and settings in appsettings (local) / environment variables (shared). Each one
  must work in a "disabled / log only" mode so the stack runs without keys.

Decisions (use these defaults unless I said otherwise; list any you had to change):
- E-mail: SMTP through `IEmailSender`; local = Mailtrap sandbox; production = Brevo free tier (300/day) over SMTP.
- OTP login: e-mail OTP first (free); SMS through an `ISmsSender` with a log-only implementation now, a Bangladeshi
  gateway (e.g. SSL Wireless / BulkSMSBD) later. OTP: 6 digits, 5 minutes, 5 tries, rate limited, hashed at rest.
- AI help center: Claude API (latest Sonnet model) behind `IAssistantModel`; retrieval with pgvector in PostgreSQL
  (embeddings behind `IEmbeddingModel`). Disabled mode answers from the FAQ by keyword search.
- Refunds: COD / cash → customer wallet credit; card → gateway refund (BE-094) or wallet credit, admin decides.
- Demo product photos: only images with a licence that allows it (own photos, or Unsplash / Pexels licence),
  stored in SeaweedFS through the API; record source and licence in the seed script.

A. Real demo data (backend `tests/e2e/`)
   - Extend `seed_demo_shops.py` (or a new `seed_demo_catalog.py`): every demo shop gets a logo and cover; 6–12 real
     products per shop across all 12 categories, each with 3–5 photos, full description, unit, price, discount,
     stock, min order, harvest/expiry dates, tags; a few reviews with ratings from demo customers; some delivered
     orders so "popular" and ratings are real. Re-runnable.
   - BE-102 image variants (thumbnail / medium WebP on upload) so lists load small images.

B. Customer — product detail and cart
   - Product page (C6): gallery with thumbnails, hover zoom on desktop (lens or zoom pane), swipe + pinch on phones,
     full-screen viewer; price, discount, unit, stock, freshness, quantity stepper, add to cart / buy now; shop card
     (logo, rating, distance, open, visit); tabs: description, details, shop reviews and product reviews with rating
     breakdown; related products and "more from this shop".
   - Quick cart: right-side drawer on laptop (opens on add to cart, from the top-bar cart icon), bottom sheet on
     phones; per-shop groups, quantity edit, remove, delivery charge per shop, subtotal, "Checkout". Full cart page
     (C7) stays. Signed-out cart kept locally and merged after login.

C. Customer — checkout, payment, order e-mail
   - Checkout (C8) in few steps on one page: address (saved addresses + map pin + add new), delivery quote per shop,
     payment method (COD, card, mobile banking), notes, place order. Payment (C9): redirect / return pages for the
     gateways, clear success / failure / retry states.
   - Order confirmation e-mail (en/bn by the user's language, HTML template): items, totals, delivery address, order
     number and a tracking link; also e-mails for delivered, cancelled and refunded.

D. Customer — orders, realtime tracking, notifications
   - My orders (C10) and order detail (C11) with the status timeline.
   - Realtime tracking: map (reuse `oo-shops-map` / Leaflet) with shop, customer and the rider's live position from
     SignalR `RiderLocation` + `OrderStatusChanged`; ETA text; delivery OTP shown to the customer.
   - BE-100: events raised in the worker must reach clients (Redis backplane, or the worker calls the API) — choose,
     record the decision as an ADR, and test it end to end.
   - Notification center (C14): list, unread badge in the top bar, mark read, push (FCM) + in-app toast, deep links.

E. Customer — cancel, return, refund, reviews
   - Cancel request: direct before the shop prepares; after that a request the shop / admin answers.
   - Return / refund request after delivery (new backend: request entity, reasons, photos, statuses, farmer and admin
     review, rider pickup task, refund through the wallet ledger or the gateway). Rules in `00-shared-rules.md`.
   - Reviews (C12) for delivered items and the shop.

F. Customer — account
   - Login / register / forgot password redesigned with the animated SVG farm scenes of the category pages
     (shared component, light motion, reduced-motion respected).
   - Login with OTP (e-mail, SMS later) next to password; password reset by e-mail link or OTP.
   - Profile (C16): name, phone, photo, language, addresses (map pin), change password, favourites (C13),
     notification settings, delete account request.

G. Customer — AI help center (C17)
   - Chat page + floating button. Retrieval over: FAQ / policies (admin-managed), the catalog (products, shops,
     prices, stock), and the signed-in user's own orders.
   - Tool use: search products, show product cards in the chat, add to cart, show the cart, start checkout,
     place an order **only after an explicit confirm button** (never from text alone), track an order, request a
     cancel or return. Every tool runs as the signed-in user through the existing commands (same validation).
   - Guardrails: no other user's data, refuses off-topic, hands over to a human (Feedback) when unsure. Log
     conversations without personal data; rate limit; cost cap setting. Tests for the tools and the refusal cases.

H. Farmer app (F0–F19) — plan first, then build
   - Write the screen plan in `04-business-logic/02-farmer-app.md` (update it), then build: onboarding and approval
     state, dashboard, shop settings (logo, cover, hours, open/closed), products with multi-image upload and
     drafts, quick stock / price edit, inventory with expiry, realtime order board (new order sound + push),
     prepare / release, returns to handle, reviews to answer, sales reports, wallet and withdraw.
   - Worker + realtime alerts: product expiring soon / expired, low stock, new order, order waiting too long.
   - Payment request: the farmer asks for a payout from the wallet; admin approves and records the transfer.

I. Rider app (R0–R16) — plan first, then build
   - Update `03-rider-app.md`, then build: onboarding and approval, shift on/off, background location (Capacitor),
     full-screen realtime offer with accept / decline and countdown, active delivery with map and navigation link,
     pickup and delivery OTP, report problem, return pickups, history, earnings, wallet, cash deposit, withdraw.

J. Admin app (A1–A22) — the money and control screens first
   - Payment requests / withdrawals approval, cash deposits, refunds and returns, failed deliveries, riders live
     map, product moderation (images, details), FAQ / help-center knowledge base, AI conversation review, settings.

Verification for every part: `dotnet build` 0 warnings, unit tests, the e2e scripts (`e2e_flow.py`,
`e2e_scenarios.py` — add steps for new flows), `npm run build:all` 0 warnings, `npm test`, browser checks with
screenshots. Report per part: what was built, what was verified (how), what was not, and the changed files in
both repositories.
```
