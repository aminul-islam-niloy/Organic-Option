# Organic Option — development task tracker

Status: ✅ done (builds, unit tests green) · 🧪 code complete, **not yet run against live PostgreSQL / Keycloak / Stripe / FCM** · 🔄 in progress · ⬜ to do · ⏸ deferred
Priority: **P0** foundation · **P1** MVP must-have · **P2** should-have for launch · **P3** after launch

Update this file in the same change as the work. Phases: `06-migration-plan.md`.

> Verification (2026-11-22): build 0 errors / 0 warnings; `dotnet test` 55/55; initial migration regenerated
> (35 tables). **Live run** against local PostgreSQL 18 (`OrganicOption_Dev`): API starts, `/health/ready` Healthy,
> Swagger 154 operations / 39 controllers (`backend/openapi/v1.json`), 401 on protected endpoints, Bangla option lists,
> Bangla validation errors, 503 when Keycloak is not configured. **2026-11-23**: PostGIS 3.7 installed; the API
> applied migrations `InitialCreate` + `GeoHelperFunctions` (35 tables, seed data). Verified with temporary test data
> (removed afterwards): nearby shops via ST_DWithin (4.46 km in, excluded at 2 km), shop/product detail, trigram search,
> home, Bangla categories/404, enum CHECK rejects invalid values, worker jobs run under advisory locks and created a
> Bangla expiry notification. Fixed on the live run: `Point.X/Y` on geography → `GeoSql` + `geo_lat/geo_lon` SQL helpers.
> **2026-12-04**: Keycloak 26.4.7 runs in Docker (production mode) with the production realm `organic-option`;
> the end-to-end scenario `backend/tests/e2e/e2e_flow.py` passed against the real stack (register 3 apps → farmer/rider
> approval → products → cart/quote/COD order → dispatch offer → accept → release → deliver → wallets → review →
> withdrawal paid → cash deposit). Bug found and fixed: checkout charged delivery once per product instead of once
> per shop (grouping by Shop instance on untracked queries) — regression test added.
> **2026-12-04 (performance, storage, security)**: build 0/0, `dotnet test` 64/64. S3-compatible storage (SeaweedFS
> 4.56 in Docker, `infra/object-storage`) verified: 5 MB JPEG upload ~1.5 s, public read with immutable cache header,
> renamed PDF rejected. Compression (br/gzip) + output cache (vary by locale, evicted on admin change) verified live.
> Perf DB `OrganicOption_Perf` (`backend/database/perf/seed_perf.sql`: 21k users, 1k shops, 50k products, 100k orders,
> 200k items): every probed endpoint ≤ 72 ms median single-user; load test 50 clients × 15 s: all scenarios p95 < 500 ms
> (cached 45–85 ms, search 270–500 ms, nearby/quote/my-orders 125–170 ms). Dispatch: ~0.8 s per 100 orders per tick.
> `backend/tests/e2e/e2e_scenarios.py` (46 steps) passed: cancel, decline→next rider, failed delivery→admin re-dispatch,
> offer expiry via worker, admin cancel, gateway-less card/mobile banking, admin screens. Bug fixed: re-dispatch never
> found a rider (riders from the previous round stayed excluded). NID / driving licence now encrypted at rest.

## Phase P0 — Foundation

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| DOC-001…008 | Project understanding, architecture, auth, database, business logic (4 apps), frontend, migration, API docs | P0 | ✅ | `docs/` |
| DOC-009 | CLAUDE.md + backend/frontend skills | P0 | ✅ | `.claude/skills/*` |
| OPS-001 | Legacy MVC app moved to `legacy/OrganicOption.Mvc` | P0 | ✅ | reference only |
| OPS-003 | Keycloak realm builder (CodePack pattern); official image, no custom theme | P0 | ✅ | separate repo `D:\Web Application\keycloak` |
| OPS-005 | Install PostGIS 3.7 on local PostgreSQL 18 | P0 | ✅ | installed 2026-11-23 (checksum verified) |
| OPS-006 | Production realm `organic-option` with clients `organic-option-api` + `backend-admin` (local Keycloak :8180) | P0 | ✅ | rendered by `realm/render_realm.py` from `.env` (Keycloak repo) |
| OPS-002 | Local docker-compose: Keycloak 26.4 (official image, production mode) on local PostgreSQL | P0 | ✅ | `D:\Web Application\keycloak\docker-compose.yml`, secrets in its `.env` |
| OPS-004 | Rotate leaked legacy secrets (Google, Stripe, SMTP in git history) | P0 | ⬜ | owner action |
| BE-001 | Solution, central packages, project references | P0 | ✅ | `backend/OrganicOption.sln` |
| BE-002 | Shared kernel (BaseController, mediator, exceptions, middleware, paging, BaseMapper, enum catalogue) | P0 | ✅ | |
| BE-003 | Domain entities + enums (8 schemas, 34 tables) | P0 | ✅ | |
| BE-004 | Common: ICoreService, ICoreDbContext, integration contracts, settings, pricing, geo | P0 | ✅ | |
| BE-005 | Persistence: CoreDbContext, configs, audit, soft delete, xmin, sequence, PostGIS, enum CHECKs | P0 | ✅ | |
| BE-006 | Seed: categories (en/bn), tags, delivery-charge rules, settings, platform wallet | P0 | ✅ | `HasData` |
| BE-007 | Migrations + idempotent SQL (`001_initial_create`, `002_geo_helper_functions`) | P0 | ✅ | applied to local DB |
| BE-008 | WebApi composition (Serilog, NSwag `/api`, CORS, health, rate limits, SignalR, uploads, request culture) | P0 | ✅ | ran locally |
| BE-009 | Keycloak JWT validation (reference settings) + role policies + realm_access transformation | P0 | ✅ | |
| BE-010 | Unit tests: pricing, geo, enums, order rules, texts | P0 | ✅ | 48 tests |
| BE-011 | Worker project (CodePack ScheduledJob + advisory lock) | P0 | ✅ | 4 jobs, ran against local DB |

## Phase P1 — Core commerce

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| BE-020 | Login / refresh / logout (appType role check, login log, device revoke) | P1 | ✅ | |
| BE-021 | Registration per app (Keycloak admin API, role, profile, verify e-mail, compensation) | P1 | ✅ | |
| BE-022 | Profile, addresses (PostGIS), location, avatar, locale sync to Keycloak | P1 | ✅ | |
| BE-023 | Forgot password / resend verification / change password | P1 | 🧪 | |
| BE-024 | Onboarding: apply for farmer / rider app | P1 | 🧪 | |
| BE-025 | Device registration for push (CodePack device model) | P1 | 🧪 | |
| BE-026 | Lookup option sets (CodePack style, en/bn labels) + categories/tags | P1 | ✅ | option sets verified live |
| BE-027 | Language without Keycloak: X-Locale/Accept-Language → profile locale; Bangla error messages; FluentValidation bn | P1 | ✅ | unit + live tested |
| BE-028 | API-sent bilingual verification / password-reset e-mails with one-time tokens (`UserActionTokens`) | P1 | 🧪 | Mailtrap credentials needed |
| BE-029 | Account deactivation, admin force logout, login audit, admin category/tag lists | P2 | 🧪 | |
| BE-030 | Public catalog: home, search (trigram ILIKE, PostGIS radius/nearest), product detail | P1 | ✅ | verified live |
| BE-031 | Public shops: nearby (ST_DWithin + ST_Distance), detail, reviews | P1 | ✅ | verified live |
| BE-032 | Farmer profile + shop (create/update/open/images) | P1 | ✅ | |
| BE-033 | Farmer products CRUD, stock adjust, availability, images | P1 | ✅ | |
| BE-034 | Farmer inventory: by expiry, movements, sold/unsold | P1 | 🧪 | |
| BE-035 | Farmer sales report + dashboard | P2 | 🧪 | |
| BE-036 | Admin catalog: categories, tags, product block | P1 | 🧪 | |
| BE-037 | File storage: local disk + S3-compatible (AWS / SeaweedFS / MinIO / R2 via `ServiceUrl` + path style, bucket auto-create) | P1 | ✅ | SeaweedFS verified live; images ≤ 10 MB, magic-byte check |
| OPS-007 | Local S3-compatible object storage: SeaweedFS 4.56 (Apache-2.0) in Docker — MinIO images no longer public | P1 | ✅ | `infra/object-storage/docker-compose.yml`, S3 on :8333, capacity = disk |
| OPS-009 | `start-all.ps1` fixes: the Docker probe threw under `$ErrorActionPreference = 'Stop'` (PowerShell 5.1 turns redirected native stderr into an error) so Docker Desktop was never started; Keycloak (`9100`) and SeaweedFS (`9333`) secondary ports removed from their compose files — a host port inside a range Windows reserves at boot (`netsh interface ipv4 show excludedportrange`) made Docker drop **every** port of the container (8180 / 8333 unreachable); the script now warns with that hint | P1 | ✅ | full start from Docker stopped run 2026-12-06; Keycloak repo `docker-compose.yml` changed too |
| OPS-008 | One-command local stack: `scripts/start-all.ps1` (PostgreSQL check → Docker Desktop → Keycloak + SeaweedFS → build → API + worker → 4 Angular apps; skips what already runs; `-Hidden` logs to `logs/`), `scripts/stop-all.ps1 [-Docker]`; all local credentials in `D:\Web Application\LOCAL_LOGINS.md` (outside git) | P1 | ✅ | full stop → start cycle run 2026-12-04, all ports ready |
| BE-102 | Image variants (thumbnail/medium WebP) on upload for high-quality photos | P2 | ⬜ | now: full image only; apps should resize before upload |
| BE-040 | Server-side cart | P1 | ✅ | |
| BE-041 | Delivery-charge calculator + quote | P1 | ✅ | legacy parity unit-tested |
| BE-042 | Place order (stock reservation, split per shop, sequence no., OTP) | P1 | ✅ | |
| BE-043 | Customer orders: list, detail, track, cancel | P1 | ✅ | cancel verified (INT-002: stock restored, offer withdrawn, second cancel 400) |
| BE-044 | Farmer order board | P1 | ✅ | |
| BE-045 | Farmer mark ready / release | P1 | ✅ | |
| BE-046 | Admin orders: list, detail, cancel, re-dispatch | P1 | 🧪 | |
| BE-050 | Notifications: DB + SignalR + FCM, en/bn texts, list/unread/mark read | P1 | ✅ | |

## Phase P2 — Delivery & money

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| BE-051 | Rider profile + admin verification | P1 | ✅ | |
| BE-052 | Shifts + live location (PostGIS) | P1 | ✅ | |
| BE-053 | Dispatch: nearest eligible rider via PostGIS, offer, notify | P1 | ✅ | |
| BE-054 | Offer current/accept/decline + worker expiry & retry | P1 | ✅ | accept, decline → next rider, expiry → next rider verified (INT-002) |
| BE-055 | Rider delivery: active, confirm (OTP, COD), failure, history, monthly performance | P1 | 🧪 | confirm verified; failure/history not yet |
| BE-056 | Customer live tracking | P2 | 🧪 | `RiderLocation` comes from the rider's location ping (API); worker events now relayed (BE-100); rider-on-map not yet seen in the app |
| BE-057 | Admin dispatch monitor + manual assign | P2 | 🧪 | |
| BE-060 | Stripe test-mode checkout, webhook, status, unpaid expiry job | P1 | 🧪 | needs `sk_test`/`whsec` + Stripe CLI |
| BE-061 | Admin payments + mark refunded | P2 | 🧪 | |
| BE-063 | SSLCommerz gateway (bKash/Nagad/Rocket), return + IPN with server validation | P2 | 🧪 | sandbox store id/password needed |
| BE-069 | BDT only: currency columns removed, ৳ constant | P1 | ✅ | |
| BE-064 | Wallet ledger + postings on delivery | P1 | ✅ | |
| BE-065 | Withdrawals: request/list/cancel | P1 | ✅ | |
| BE-066 | Admin withdrawals: approve/reject/paid | P1 | ✅ | |
| BE-067 | Rider cash deposits + admin confirm + netting | P1 | ✅ | |
| BE-068 | Admin wallet ledger + adjustment | P2 | 🧪 | |

## Phase P3 — Admin, content, platform

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| BE-070 | Reviews (after delivery) + rating recompute + admin hide | P2 | ✅ | |
| BE-071 | Favorite shops | P2 | 🧪 | |
| BE-080 | Blog / farmer aid | P2 | 🧪 | |
| BE-081 | Market prices (+copy previous day) | P2 | 🧪 | |
| BE-082 | Feedback + admin response e-mail (Mailtrap) | P2 | 🧪 | |
| BE-085 | Admin users: list, status, roles, create admin, reset e-mail | P1 | 🧪 | |
| BE-086 | Farmer & rider verification queue | P1 | ✅ | |
| BE-087 | Admin dashboard | P2 | ✅ | |
| BE-088 | Platform settings + delivery-charge rules | P2 | 🧪 | |
| BE-089 | Product expiry job + warnings | P2 | ✅ | verified live (bn text) |
| BE-090 | PostGIS for shops, riders, addresses, orders | P2 | ✅ | in initial migration |
| BE-093 | FCM push (HTTP v1, CodePack sender) | P2 | 🧪 | needs Firebase project |
| INT-001 | Integration pass on the real stack (`backend/tests/e2e/e2e_flow.py`) | P0 | ✅ | core flow passed; see 🧪 rows for untested paths |
| INT-002 | Edge-case pass (`backend/tests/e2e/e2e_scenarios.py`): cancel, decline, failed delivery + re-dispatch, offer expiry, admin cancel, gateway-less payments, admin screens, realtime events (BE-100/113) | P1 | ✅ | 59 steps (2026-12-06); setup now cancels `placed` orders left by earlier test runs (they were offered to this run's riders → the known flaky re-dispatch step); card step accepts configured Stripe test keys (pending_payment, not dispatched) |
| PERF-001 | Response compression (br/gzip) + output caching for public lists (lookup 1 h, catalog 10 min, home 60 s, content 5 min), evicted by an EF interceptor on admin changes | P1 | ✅ | verified live |
| PERF-002 | Perf data set + EXPLAIN + indexes (orders by date, delivered-date, trigram order search, products newest), SQL-side dashboard aggregation, capped catalog count, indexed text search | P1 | ✅ | migration `PerformanceIndexes` (003) |
| SEC-001 | Encrypt NID + driving licence at rest (AES-256-GCM, `[Encrypted]` + EF converter, startup backfill) | P1 | ✅ | key `Security:FieldEncryptionKey`; migration `EncryptPersonalData` (004) |
| SEC-002 | Decide: encrypt payout account numbers (withdrawals) too | P2 | ⬜ | same mechanism, one attribute |
| BE-096 | Integration tests (Testcontainers PostGIS + Keycloak) | P2 | ⬜ | needs Docker |
| BE-097 | NSwag client generation into `organic-option-web-apps/projects/api-services` (sibling repo; Debug build, like the reference) | P1 | ✅ | 39 services, token `ORGANIC_API_BASE_URL` |
| BE-098 | API/worker Dockerfiles, CI, Helm | P2 | ⏸ | skipped for now |
| BE-100 | Worker events reach clients in realtime: PostgreSQL `LISTEN/NOTIFY` relay (ADR-17) — worker `PostgresRealtimePublisher` → `pg_notify('organic_realtime')` → `PostgresRealtimeRelay` hosted service in every API instance → hub groups; `Realtime:Relay` = `Postgres` / `None`; payload ≤ 7900 bytes else skipped + logged | P1 | ✅ | live 2026-12-06: `e2e_scenarios.py` riders on SignalR (stdlib SSE client `tests/e2e/signalr_sse.py`) received worker-raised OfferWithdrawn + OfferCreated + NotificationReceived on offer expiry |
| BE-101 | Localized API error messages (en/bn) | P3 | ✅ | see BE-027 |
| BE-092 | Notification e-mails (order placed/paid/delivered/cancelled, payouts, account decisions) in user language | P3 | 🧪 | |
| BE-094 | Gateway refunds | P3 | ⬜ | |
| BE-095 | Multi-order batching for riders | P3 | ⬜ | |
| BE-099 | Load test (catalog, quote, orders, dispatch) | P3 | ✅ | Python load tester, results in the verification note; k6 later for CI |
| BE-103 | Redis: distributed output cache + SignalR backplane + rate limits when the API runs on more than one instance; live rider positions (GEO) and popular searches (sorted set) if needed | P2 | ⬜ | not needed for a single instance (PostGIS answers nearby in ~10–20 ms) |
| BE-105 | `GET api/CustomerOrder/FrequentCategories?take=` — the signed-in customer's most-ordered categories (distinct orders per category, newest breaks ties; cancelled, failed and unpaid orders ignored; deleted products still count) for the home "usual picks" row | P1 | ✅ | live: 401 for guests; e2e_scenarios checks a cancelled order does not count and a placed one does |
| BE-106 | Two new seeded categories: Dates & Desserts (`dates-desserts`, খেজুর ও মিষ্টি) and Cakes (`cakes`, কেক) — 12 in total; EF migrations `DatesDessertsCategory`, `CakesCategory`, SQL `005_dates_desserts_category.sql`, `006_cakes_category.sql` | P1 | ✅ | applied locally at API start; `PublicCatalog/Categories` returns 12 |
| BE-107 | `PublicCatalog/SearchProducts` filters for the search sidebar: `shopIds` (multi-select), `quantities` (orderable amounts: stock ≥ q and min order ≤ q, any of them), `direction` (asc / desc for every sort; null keeps each sort's natural order, price still honours `IsDescending`) | P1 | 🧪 | verified live through the app (shop filter 25 → 2, quantity 100 → 3, price desc order); no unit test or e2e step yet |
| BE-108 | `PublicShop/Nearby`: `sort` (`nearest` default, `rating`: best average rating, then review count, then distance) and `openOnly`; `ShopCardModel.AddressLine` (additive, filled by Nearby, shown in the map popup); demo data `backend/tests/e2e/seed_demo_shops.py` (14 approved shops `shop01..14@organicoption.local` around Dhaka, 0.3–41 km from Dhanmondi, 3 closed, 2–3 products each in their own categories; re-runnable, waits on the login rate limit) | P1 | 🧪 | verified live through the app (radius 0.5/1/2/7/15/50 km → 1/2/8/13/30/35 shops, open-only 13 → 11, rating order); no unit test or e2e step yet |
| BE-109 | Local e-mail without an account: MailKit 5 `SmtpEmailSender` (no auth when no user name; STARTTLS / SSL on 465 / none), Mailpit catcher `infra/mail/docker-compose.yml` (SMTP :1025, inbox http://localhost:8025) started/stopped by `scripts/start-all.ps1` / `stop-all.ps1`; SendGrid later only needs the `Smtp` settings | P1 | ✅ | live: order e-mails captured in Mailpit by e2e_flow and the purchase run |
| BE-110 | Order e-mails with the full order (`OrderEmails`: items per shop, totals, payment, delivery address, link to the order; en/bn with Bangla digits) for order placed / paid / delivered / cancelled sent to the order's customer | P1 | ✅ | checked in Mailpit (en + bn) |
| BE-111 | `POST api/CustomerPayment/Confirm/{orderId}`: after Stripe returns the customer, the API looks the Checkout Session up at Stripe (server to server, BR-21 still holds — the browser's word is never trusted) and completes the payment through the same idempotent `PaymentCompletion` as the webhook; works locally without the Stripe CLI. Stripe test keys from the legacy app are in `dotnet user-secrets` (not in git) | P1 | ✅ | live: test card 4242 → order paid and placed; keys are legacy test keys → rotate |
| BE-112 | Fix: `DispatchService.TryDispatchAsync` raced with the worker's 10 s dispatch round (both update the just-placed order) → `DbUpdateConcurrencyException` surfaced as 409 to Confirm (and could hit COD PlaceOrder after the order was saved). A lost race now returns `AlreadyPending` and detaches the stale entries | P1 | ✅ | reproduced live, fixed, card flow re-run green; no unit test for the race |
| BE-113 | Realtime consistency: `OrderStatusChanged` published after **every** saved status change by `OrderStatusRealtimeInterceptor` (EF, reads new `OrderStatusHistory` rows; receivers customer + shop owners + assigned rider; was only 3 of 14 call sites, so worker cancels, farmer release, payment completion were silent) — the 3 hand-written publishes removed; `OrderWorkflow.CancelAsync` now sends `OfferWithdrawn` to riders whose pending offer it cancels; `NotificationReceived.type` snake_case like REST (was PascalCase); "on delivery" notification links to `/orders/{id}` (customer app has no `/track` route) | P1 | ✅ | live: 10 new realtime checks in `e2e_scenarios.py` (59 steps) + `e2e_flow.py` 28/28; `dotnet test` 64/64 |
| BE-114 | Standard order flow (owner, 2026-12-06): **shop acceptance** BR-37 — new orders wait for every shop (`pending` = "waiting for the shop"), `FarmerOrder/Accept/{id}` → preparing (+ `AcceptedAt`, customer "shop confirmed", then dispatch), `FarmerOrder/Reject` (reason) or no answer in `Shop.AcceptTimeoutMinutes` (10; worker `sales.shop_accept_expiry` every 30 s) cancels the whole order; dispatch, worker retries and admin manual assignment skip orders with a pending shop; mark ready / release need acceptance; farmer list gets `acceptedAt` + `acceptBy`. **Bag fit** BR-38 — `OrderLoad` estimates kg (units, piece/dozen weights) → medium / large / container (livestock → container); only riders whose shift bag fits get offers, nearest first. New notification types `order_accepted_by_shop`, `order_not_accepted` (en/bn). Migration 007 (`ShopOrders.AcceptedAt`, 5 settings, notification CHECK; existing pending shop orders backfilled as accepted) | P1 | 🧪 | live (browser): accept → customer toast + preparing; reject with Bangla reason → order cancelled, customer alert toast with the reason; expiry job: order left unanswered was cancelled by the worker after 10 min ("Not confirmed in time by Green Valley Farm"). Bag filter not exercised live; **`e2e_flow.py` / `e2e_scenarios.py` / scratch Playwright scripts still dispatch without accepting → they need an accept step** (tests deferred by the owner) |
| BE-115 | Notifications in the reader's language: `Notifications.Args` (JSON string array, migration 008) — `Notification/GetAll` renders title/message in the request language (X-Locale), realtime `NotificationReceived` carries `texts.en` / `texts.bn`; old rows keep their stored text | P1 | 🧪 | live: bn toast with the reject reason; list language switch not screenshotted |
| BE-116 | Rider position shared from **rider assigned** (on the way to the shop), not only after pickup: `RiderLocation` realtime + tracking query (BR-43 updated) — the customer's "collecting your order" ETA can now show | P1 | 🧪 | builds; not re-run live |
| BE-117 | Favourite products (C13): `FavoriteProducts` (shop schema, unique user+product, migration 009), `CustomerFavorite/ToggleProduct/{id}`, `CustomerFavorite/Products` (cards, out-of-stock stay listed), `CustomerFavorite/Ids` (product + shop ids to fill the hearts); favourite shops already existed (`Toggle`, `GetAll`) | P1 | ✅ | live: toggled from the shop page, listed on /favorites |
| BE-118 | Cancel requests BR-02a: customer cancels directly only before any shop accepted (was: until released); afterwards `CustomerOrder/RequestCancel` (reason; one open request — partial unique index, 409), shops + admins notified (`cancel_requested`); `FarmerOrder/AnswerCancel` (by shop order) / `AdminOrder/AnswerCancel` (by order): approve cancels the whole order (stock back, refund_pending when paid), decline needs a note → customer `cancel_request_declined`; order detail gets `canRequestCancel` + `cancelRequest`, farmer board `cancelRequestReason`. `OrderCancelRequests` table, migration 010 | P1 | ✅ | live (scratch script, 25 checks): direct cancel before accept; after accept direct cancel 400, request, duplicate 409, Bangla reason on the farmer board, decline without note 422, decline with note seen by the customer, new request, admin approve → cancelled, stock back to 50. Not in `e2e_scenarios.py` yet (tests deferred) |
| BE-119 | Owner rule 2026-12-06: **after a rider accepts, the customer cannot cancel** (BR-02a narrowed: request only while `placed`); while a cancel request is open no rider is searched (pending offer withdrawn — `IOrderWorkflow.WithdrawPendingOffersAsync`, dispatch `WaitingForCancelAnswer`, worker retry, admin assign and rider accept refuse); unanswered requests declined after `Shop.AcceptTimeoutMinutes` by worker `sales.cancel_request_expiry` (`cancel_request_expired`). **Rider cancel BR-45** `RiderDelivery/Cancel` (`accident` / `wrong_product` / `items_lost` + note): accident before pickup → rider offline, order back to placed, re-dispatch at once (`order_rider_changed`); otherwise delivery failed → admin decides; `Deliveries.CancelReason` (migration 011) records who is at fault | P1 | 🧪 | builds (0 errors), client regenerated; **not run** — owner asked for code only this time. To check next: request → offer withdrawn, decline → rider found, rider accepted → customer request 400, each rider reason, expiry (backdate `RequestedAt`) |
| BE-120 | **Backend done, paused before the UI (owner 2026-12-06)** Complaints & returns BR-44: `OrderComplaints` / `OrderComplaintItems` / `OrderComplaintPhotos`, `ProductCategories.IsReturnable`, wallet owner `customer`, transaction types `fine` / `return_charge`, settings `Complaint.WindowHours` (24) / `FinesBeforeSuspension` (3) / `FineWindowDays` (90), 7 notification types; `ComplaintFeatures.cs` (customer create + photos + list/detail, farmer list/answer/confirm return, admin list/decide/confirm return, `ComplaintSettlement` wallet postings + suspension), controllers `CustomerComplaint`, `FarmerComplaint`, `AdminComplaint`; order detail `canComplain`, `complaintUntil`, `complaints`, item `id` + `isReturnable`; admin category `isReturnable` | P1 | 🧪 | `dotnet build` 0 errors; migration `ComplaintsAndReturns` + `012_complaints_and_returns.sql`; migrations 010–012 applied to the dev DB by the API on start (history + new tables + 3 settings checked in psql); client regenerated, all 4 apps build. **Endpoints not exercised yet; no UI yet** (customer report-a-problem + my complaints, farmer complaints tab; admin UI in part J). Note: `dotnet ef database update` fails locally — the design-time factory uses the `organic_system` login whose password differs; migrations are applied by the API at start |
| BE-104 | Public delivery-charge tiers `GET api/Lookup/DeliveryCharges` (active rules or the legacy defaults, same tiers as `DeliveryChargeCalculator`; output-cached, evicted when an admin changes a rule) | P1 | ✅ | verified live; used by the customer app for estimates before checkout |

## Phase P4 — Frontend (Angular monorepo) — foundation built

Separate repository `D:\Web Application\organic-option-web-apps` (own git repo). Angular 22.3.2 / CLI 22.3.0 /
TypeScript 6.0.3, Ionic 9.0.15, Capacitor 9.0, ng-zorro-antd 22.2.1, ngx-translate 18.1, SignalR 11, Bootstrap 5.3.9
(exact pins, peer dependencies checked).

> Verification (2026-12-04): `npm run build:all` — 4 production builds, 0 errors / 0 warnings (initial ≈ 377 kB
> transfer for the Ionic apps, 304 kB admin); `npm test` 18/18 (session timing, ApiError mapping, ৳/date formatting).
> Live run against the real stack (API https://localhost:5002 + Keycloak + worker + SeaweedFS, users from
> `e2e_flow.py` and the super admin) with headless Chrome on a 390×844 phone and a 1440×900 desktop viewport,
> 54/54 checks: login in every app; Home / Farmer dashboard / Rider shift (`RiderOffer/Current` 204 handled) /
> Admin summary load real data; Bearer + `X-Locale` on every call; switching to bn re-fetches option labels
> (e.g. `Cancelled` → `বাতিল`, `Active` → `সক্রিয়`); a broken access token gives 401 → exactly one
> `RefreshToken` → retry succeeds; logout clears the stored session; customer account in the rider and admin apps →
> 403 "This account is not registered for the … app." shown on the login page; phone = bottom tab bar, desktop =
> side menu; no console errors, no CORS failures (existing `Cors` config already allows 4201–4204).
> NSwag: a Debug build of the WebApi regenerates the client into the new repository (byte-identical).
>
> Second pass (2026-12-04, guest-first customer app + location): `build:all` 0 warnings (initial transfer 401 kB
> customer, 324/325 kB farmer/rider, 261 kB admin, after `"sideEffects": false`); `npm test` 19/19 (incl. a
> regression test that generated request classes keep their fields — needs `useDefineForClassFields: false`).
> Live, phone + desktop, 34/34 customer checks: app opens on Home without login, asks for the location and shows
> 4 nearby shops; search "Tomato"; product page; guest "add to cart" → login (`reason=login_required`) → back to the
> product; after login `Profile/UpdateLocation` 200 and `CustomerCart/SetItem` 200; cart shows the item; shop page;
> guest Cart/Orders show the login/register prompt; register page creates an account; admin login title is
> "Organic Option Admin" (was `app.undefined`). The 54-check run above re-passed (Bearer now checked only on calls
> after login, because the customer app makes public calls as a guest first).
>
> Design pass (2026-12-04, FE-012…FE-015 + BE-104): `build:all` 0 warnings (customer 405 kB, farmer/rider 326/327 kB,
> admin 263 kB initial transfer); `npm test` 23/23 (+4 delivery-estimate cases against the API's default tables);
> all 10 category scenes, shop (products + delivery tabs) and product (delivery tab) screenshotted on 390×844 and
> 1440×900 in en and bn with no console errors; re-run 54/54 four-app checks, 34/34 customer checks (selectors
> updated for the new shop/product layout) and 8/8 logins with the fixed accounts.
>
> Top bar pass (2026-12-04, FE-016): `build:all` 0 warnings (customer 413 kB, farmer/rider 321/322 kB, admin 263 kB);
> `npm test` 23/23. Live: 54/54 four-app checks (layout check now asserts: no `ion-menu`, glass top bar with
> `backdrop-filter: blur`, tab bar on phone only, nav row on desktop only; language switch and logout through the
> account hover menu), 36/36 customer checks (top-bar search suggests "টমেটো · সবজি", Enter → `/search?q=Tomato`),
> 8/8 logins; screenshots 1440×900, 1024×768 (bn), 390×844 (bn), 360×760 with every hover menu open, 0 console errors.
> Design pass 2 (2026-12-04, FE-017 + BE-105): `dotnet build` 0 warnings, 64/64 unit tests, `e2e_scenarios.py` passed
> with the two new FrequentCategories checks; `build:all` 0 warnings, `npm test` 23/23; 54/54 four-app checks and 36/36
> customer checks (only Vite warm-up aborts on the first load after a config change; re-runs clean); screenshots at
> 1920×950, 1440×900, 390×844 and 360×740 (category scenes, home guest + signed in, footer, empty states), 0 console
> errors. The local `customer@organicoption.local` account now has one cash-on-delivery test order (to show usual picks).
> Found and fixed during the run: a global `.oo-panel` class clashed with the product/shop tab panels (renamed to
> `.oo-drop-panel`).
> Home pass 3 (2026-12-04, FE-018 + BE-106): `build:all` 0 warnings, `npm test` 23/23; 53/54 four-app checks (the one
> fail is `CustomerOrder/FrequentCategories` aborted by the script's logout mid-request) and 36/36 customer checks;
> 8/8 logins; screenshots 1440×900 and 390×844 (en + bn) of home guest + signed in, delivery card, all 12 category
> scenes and `/prices`, 0 console errors. Found and fixed: the where-card pin icon was shrunk by a broad `span` rule;
> Dates & Desserts (6 items) overlapped in two rows; the delivery title was cut on phones (now wraps).
> Pass 4 (2026-12-04, FE-019 + BE-107): `dotnet build` 0 warnings, 64/64 unit tests, `e2e_scenarios.py` 48 steps passed
> (one earlier run failed "card: no stock reserved, no offer" right after an API/worker restart — a rider still had an offer
> for another order; passed on re-run); `build:all` 0 warnings, `npm test` 23/23; 53/54 four-app checks (only the known
> FrequentCategories abort at logout), 36/36 customer checks, 8/8 logins; screenshots 1920, 1366, 1280 and 390 px of
> search, home and all 12 category scenes; hover panels inside the screen at 768–1440 px; category paging 12 → 24;
> favourite shops listed first (checked with a temporary favourite, removed again), 0 console errors.
> Pass 5 (2026-12-04, FE-022 + BE-108): 64/64 unit tests; `build:all` 0 warnings (leaflet listed in
> `allowedCommonJsDependencies`), `npm test` 23/23, `verify-customer` 36/36, 53/54 four-app checks (only the known
> `FrequentCategories` abort at logout). `/shops` at 1366/1920/390: distance pills change the counts, top rated order,
> open now, map pins + circle + popup "Visit shop" → shop page, top-bar trigger / All shops / View on map and the home
> See all / View on map links land on `/shops` (`?view=map`), 0 console errors. Map pins show the shop logo (letter without one;
> checked with logos uploaded to two demo shops) and a popup with address: en + bn at 1366 and 390, popup Visit → shop page. Found and fixed: the map crashed on the
> first draw (circle bounds asked before the map had a view); the dev server needed a restart for `leaflet.css`.

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| FE-001 | Workspace: 4 apps + api-services + application-core + application-share; ports 4201–4204; `start:/build:<app>`, `build:all`; separate `dist/<app>` per app; runtime `env.json` override; `capacitor.config.ts` per mobile app | P1 | ✅ | Capacitor native projects not generated yet (🧪 config only) |
| FE-002 | Move the generated client to the new repository; NSwag output path in `nswag.json` | P1 | ✅ | `backend/.../nswag.json` → `../organic-option-web-apps/projects/api-services` |
| FE-003 | application-core: `provideOrganicCore`, `LocationService` (Capacitor Geolocation, refresh on resume/visible after 5 min, `Profile/UpdateLocation` when logged in and moved ≥ 100 m), IdentityService (signals, login per app type, Preferences storage, silent + 401 refresh with single in-flight request, logout), interceptor (Bearer, `X-Locale`, `ApiError`, 403 wrong-app), guards (auth, app role, guest, app-role-if-signed-in), LocaleService, OptionSetService, pipes (`taka`, `appDate`, `localNumber`, `optionLabel`) | P1 | ✅ | |
| FE-003a | SignalR `NotificationHubService`: one connection per app that follows the signed-in user (connect at login, switch user, stop at logout), retries forever (0/2/5/10/20 s then 30 s; the default gave up after ~42 s), typed `on(event)`, `connected`, `reconnected$` (pages refetch), library loaded lazily (kept the customer initial bundle under its 2.5 MB budget). `DeviceRegistrationService` still a stub | P1 | ✅ | live 2026-12-06: connection opened by the shell, events received; push part 🧪 (needs a Firebase project) |
| FE-028 | Notification centre C14 (shared `oo-notification-list` + customer page with footer, `IonicNotificationsPage` for farmer/rider): All / Unread, category chip + icon per type (order, delivery, product, payment, wallet, account, notice) and colour per tone (info / success / warning amber / alert red: row icon, chip, unread edge, toast border) — `notificationStyle()` in application-core (unit-tested for every `NotificationType`); mark one read on open, mark all, load more; live: `NotificationReceived` → badge +1, toast with **View** (deep link via per-app `NOTIFICATION_LINK`: farmer/rider map API routes to their tabs), list reloads; badge refetched at login, after reconnect and every 5 min; bell always in the top bar (guests → login → back), `99+` cap | P1 | ✅ | live 24/24 (1366/390/1920, en + bn): order placed → info toast + badge + row on top without reload; cancel → red alert toast ~1 s; View opens the order; 0 console errors. Notification **texts** are stored in the user's language at creation (bn account → bn texts in the en UI) |
| FE-026a | Owner design request (2026-12-06): My orders C10 — square segmented filter tabs with icons (all / active / delivered / cancelled), compact square cards (no radius) in a 960 px column, order no + total, `<hr>`, then one detail line separated by `|`: date · items · shops · delivery status and payment status joined without a gap · payment method · pay now; phone keeps one line (no thumbnail, day + month, method only on the detail page); square "load more". Notifications C14 got the same tabs (All / Unread with icons), square buttons, chips and list, same width; bn heading uses বিজ্ঞপ্তি like the top bar | P1 | ✅ | seen at 1366 and 390 (bn), 0 console errors |
| FE-029 | Order detail live tracking: refetch order + tracking on every `OrderStatusChanged` (tracking did not refresh on rider assigned — same order id) and after reconnect; ETA "about N min" (`estimateEtaMinutes`: straight line × 1.35 at 18 km/h + 4 min per shop still to visit; hidden when the rider's position is older than 10 min) | P1 | 🧪 | live: status changes, on-delivery ETA ("আনুমানিক ২০ মিনিটে পৌঁছাবে"), delivery code and delivered seen; the tracking-refresh fix not re-run; the API shares the rider position only after pickup, so the "collecting your order" ETA never shows yet (decide: share position from rider assigned?) |
| FE-032 | Farmer Orders board F11/F12 (`/orders`, was a placeholder): square tabs with icons New · Preparing · Ready · Handed over · All; compact square cards (order no, status, earning, `<hr>`, date · area · payment · items line, items with cold-chain icon), countdown "accept within m min s s" (red when time is up), Accept / Reject with an inline reason, Mark ready, Hand over to rider (enabled once a rider is assigned) or "looking for a rider", rider name/phone/vehicle; live reload on `NotificationReceived` / `OrderStatusChanged` / reconnect, pull to refresh, load more. Customer order detail: "waiting for {shops} to confirm your order" while a shop has not accepted | P1 | 🧪 | live 1366 + 390 (bn): new order appears without reload, countdown runs, accept and reject work, 0 console errors; customer waiting line not screenshotted |
| FE-033 | Owner request (2026-12-06): toasts small (340 px) in the **bottom-right** corner with a 24 px gap (phone: full width just above the tab bar), icon per notification kind in a tinted square, colour per tone (info blue, success green, warning amber, alert red) on the edge and a time bar; close (×) dismisses at once; one toast at a time; texts in the app's current language (`texts[locale]`); kind icons in a lazy chunk. Plain `show()` toasts (success / error) use the same look | P1 | ✅ | seen 1366 + 390: position measured (right 24 px, bottom 32 px, width 340), close removes it |
| FE-034 | Translations load per language as lazy chunks (`StaticTranslateLoader` dynamic import; still bundled, offline) — customer initial bundle 2.50 MB (over budget) → 2.45 MB; the notification list reloads when the language changes | P1 | ✅ | `ng build` customer/farmer/rider clean |
| FE-035 | Owner request (2026-12-06): login / register redesigned for all apps — split screen: animated SVG farm scene (rotating sun rays, drifting clouds, swaying crops, delivery bike riding by, falling leaves; no images, stops with reduced motion) with a per-app headline + three points (en/bn) on the left; square form card with a green top edge that slides in, staggered fields, logo pop; phone: short scene banner on top with the card overlapping it | P1 | ✅ | seen customer login + register and farmer login at 1366 and 390 (bn), no overflow, 0 console errors; all 4 apps build |
| FE-036 | Native push: `PushNotificationService` (`@capacitor/push-notifications` 9.0.2, lazy) — after login asks permission, registers with FCM and sends the token to `Device/Register` (no token when denied); tapping a push opens its `route` through the app's `NOTIFICATION_LINK`; no-op on the web (SignalR covers the open app); logout already removes the device on the API | P1 | 🧪 | builds; needs the owner's Firebase project files (google-services.json / GoogleService-Info.plist) and `Fcm` credentials on the API to test on a device |
| FE-037 | Owner request: favourites — `FavoritesStore` (ids after login, optimistic toggle with rollback, guests → login and back, toast saved/removed), `oo-favorite-button` (round heart over images, square labelled button, heart beat) on product cards, product page title, shop cards and shop page header ("Favourite this shop"); `/favorites` page (square tabs Products / Shops, load more), heart in the desktop top bar, account page shortcuts (orders, favourites, notifications) via route `data.links` | P1 | ✅ | live 1366 (bn): product + shop saved, listed on both tabs, 0 console errors; phone not screenshotted |
| FE-035a | Owner follow-up: auth scene is now the **full-page background**, card centred on every size, see-through (white 42 % + blur) with a green border instead of a white card, inputs/buttons translucent with borders; the app's three points shown as glass chips under the card | P1 | ✅ | seen 1366 + 390 |
| FE-035b | Owner follow-up: compact card (400 px, tighter fields, 44 px buttons, smaller logo), **winding road** rising and falling over the hills with the bike riding along it (`animateMotion`, tilts with the slope; off with reduced motion), the three points in one line at the page bottom (scroll sideways on phones). Load: the scene is `@defer (on idle)` — the form paints first, the scene chunk is ~4 KB gzip, animations only use transform/opacity (GPU), so login is not slowed | P1 | ✅ | seen register 1366, login 390; chunk sizes from the production build |
| FE-035c | Owner follow-ups on the scene: perspective road (wide in front → narrow far, generated from a centre line, both ends off-screen) that the bike rides along and shrinks on (SMIL added once the page is in the document — Ionic inserts pages after render, animations attached earlier never start); rural village: animal farm left of the road (barn, silo, hay, fence, small grazing cows, pecking hens), big fruit tree front right (tapering trunk, branches, ~290 leaves from a seeded generator, fruits, gentle sway), faded city skyline where the road leads; one small sun pinned to the top-left corner (the old SVG sun's rays turned around another point and read as a second sun; barn smoke removed too), slower clouds; split-rail fence along the farm side of the road, following its curve and shrinking with it; corn field and falling leaves removed; three small birds fly slowly between the fruit tree and the big tree and rest on each (SMIL `keyPoints`) | P1 | ✅ | seen 1917 px; bike and bird positions measured moving; all four apps build |
| FE-038 | Cancel requests UI: customer order detail — "Cancel order" before the shop accepts, "Request cancellation" afterwards (same reasons, note that the shop decides), status lines for a pending / declined request; farmer orders board — orange box with the customer's reason, Approve (cancel order) / Decline (note required). Admin answer UI comes with the admin orders screen (FE-041) | P1 | 🧪 | customer + farmer builds pass; the API flow is verified live, the two screens were not clicked through yet |
| FE-039 | Toast polish (owner): tighter card (content padding 9/11 px, smaller icon and close button), time bar on the card's bottom edge, 16 px gap above the screen edge (4 px above the phone tab bar) | P1 | ✅ | seen 1366 + 390 with the "cannot reach the server" toast; the old container margin had left an empty white strip under the text |
| FE-038a | Customer order detail: once a rider has the order the cancel buttons are gone and a line says it can no longer be cancelled (en/bn). Rider cancel UI (reason picker on the active delivery screen) comes with the rider slices FE-031 — the rider app has no active-delivery screen yet | P1 | 🧪 | customer build passes; not seen in the browser |
| FE-003b | Idle logout (30 min, off on device for customer), profile language sync via `Profile/Update` | P2 | ⬜ | |
| FE-004 | application-share: login page (all apps; fixed `app.undefined` title when used as a route), register page, login-required panel, language switcher, loading/empty/error states, unread-notification badge, theme (ng-zorro vars, Ionic colours, Bootstrap grid), Ionic responsive shell (phone tabs ↔ desktop top-bar nav, FE-016), account page, notifiers | P1 | ✅ | product-card, status-tag, map-picker, image-upload etc. come with their slices |
| FE-005 | Fixed local accounts per app (`backend/tests/e2e/seed_dev_users.py`, re-runnable): customer@ / farmer@ (approved, active shop + 3 products) / rider@organicoption.local (approved); credentials list in `D:\Web Application\LOCAL_LOGINS.md` (outside git) | P1 | ✅ | all four logins checked against the API 2026-12-04 |
| FE-010 | customer-app shell (Home · Search · Cart · Orders · Account), guest-first (no login to browse; login only for cart/orders/account), C1 location (auto on start, kept current), C2 Home (`PublicCatalog/Home` + `PublicShop/Nearby`) | P1 | ✅ | |
| FE-011a | customer-app C3/C4 Search (category chips, sort, infinite scroll), C5 Shop (details, products, reviews), C6 Product (gallery, quantity, add to cart → login when guest), C7 Cart (items per shop, quantity, subtotal), C19 Register | P1 | ✅ | checkout button disabled until C8 |
| FE-012 | Customer design pass (from the legacy pages): illustrated category scenes C3 (`/category/:slug`, SVG, transparent, animated — vegetables farm stall + baskets, fruits mango tree + mango varieties, fish pond, dairy/eggs/cattle barn, crops paddy + sacks, honey hives, meat/spices stalls); tap an item → shops selling it + its products (falls back to the whole category); home category tiles with the same art | P1 | ✅ | live on phone + desktop, en + bn; product photos still placeholders (no uploads yet) |
| FE-013 | Shop page redesign C5: storefront illustration (or cover photo) with the shop's name and colour, info card (rating, distance, delivery from ৳, call / directions / share), tabs Products (by category) · About · Reviews · Delivery; shop cards use the storefront art | P1 | ✅ | |
| FE-014 | Product page tabs C6: Details · Shop (visit shop) · Delivery (estimate for the chosen quantity: distance tier + quantity extra, mirrors the API calculator, unit-tested) · More from this shop | P1 | ✅ | estimate needs the customer's location |
| FE-015 | Side menu redesign (all Ionic apps): brand header, user card / guest welcome with Login + Register, rounded items with active state, language + logout footer | P1 | ✅ | superseded by FE-016 (side menu removed) |
| FE-017 | Customer design pass 2: category scenes full-bleed (edge to edge at any width, running under the glass top bar; the landscape is drawn past the frame so wide and tall screens are filled) with the category name + tagline set on the picture just below the sun (follows the drawing's scale via container units); site footer on every main customer page (grassy edge, brand, categories, offers, account links, promise, language); illustrated SVG empty state (empty basket) replacing the ng-zorro picture in all apps, also as ng-zorro's default empty (`provideNzConfig`); home rows: your usual picks (BE-105), most popular near you, low prices, cheapest / free delivery | P1 | ✅ | no "free delivery" rule exists — the row shows the first distance tier (৳50 within 5 km by default) and reads "Free delivery" only if an admin sets that tier to ৳0 |
| FE-018 | Customer home pass 3: `oo-home-top` (categories in two rows on ~70 % of the width, no "Categories" title; right ~30 %: where-we-deliver card with location icon — saved default address, else "Around {area}" of the nearest shop, else the location state — above Locate me and Daily price list cards; stacked on phones); all section headings as `oo-section-banner` cards (tone per section, title + subtitle on one line, See all); delivery card with `oo-rider-art` (rider on a scooter with the green leaf backpack) and a same-route tip; Daily price list page `/prices` (C2 market prices grouped by category); scenes + art for Dates & Desserts and Cakes (dates basket, sweets, cakes, cupcakes, pitha); scenes with six items stay in one row | P1 | ✅ | no market prices exist locally, so `/prices` shows the empty state until an admin publishes rates; no reverse geocoding (area name comes from the nearest shop) |
| FE-019 | Customer pass 4: category page — name sign on every scene landmark (tree, pond, barn, paddy, hives; stall already had one), title/tagline under the sun removed, item cards wrap (smaller, one-line description above 4 items), left sidebar with the selected item + its shops two per row (all shops when nothing is selected; sticky, scrolls on its own), products 12 per page with infinite scroll; scene fixes (paddy stalks and bees were drawn at the origin: CSS animation overrode their SVG transform); top bar: Categories menu 6 per row, hover menus close after a link is clicked and are shifted to stay inside the screen (`IonicShellComponent`); search page redesign (sidebar: search, order asc/desc, price range, favourite shops, quantity; category chips with art icons + arrows + wheel scroll; sort tabs in a square card; sticky sidebar that scrolls on its own); customer look: square cards with a light border (`--oo-card-radius`, `--oo-card-border`) — home section banners, home top-right cards and search sidebar cards rounded (`--oo-banner-radius`), full-width content with small side padding (56 px from 1600 px), top bar aligned with it (`--oo-shell-max`, `--oo-shell-pad`) | P1 | ✅ | product photos still show the leaf placeholder (no images in test data) |
| FE-016 | Top bar instead of a side menu (all Ionic apps): frosted-glass bar over the page (translucent + blur), new SVG logo (`oo-logo`, leaf over field rows + sun, two-tone wordmark en/bn; also on login/register) on the left, centred search, icon-only actions right (cart, orders, notifications with badge, account hover menu with profile, language, logout / login + register); desktop nav row with hover menus — Categories (all categories with their varieties), one menu per main category (varieties with art + description → `/category/:slug?item=`), Offers (fresh / expiring / popular), Shops near you (5 nearest with distance + open), Delivery (distance tiers); phone keeps the bottom tabs with a compact bar (logo badge, search, bell / Log in; back + title on detail pages); farmer/rider get their tabs as the nav row | P1 | ✅ | cart count badge not shown yet (cart state is per page; needs a shared cart store) |
| FE-023 | Customer shopping flow: app-wide `CartStore` (server cart when signed in, device cart for guests merged into the account at login), quick-cart drawer (right panel / phone bottom sheet) opened by every add, cart badge in the top bar and tabs, `oo-qty-stepper`; product cards get a round quick-add (+ / quantity in cart); cart page C7 rebuilt (shop groups, steppers, summary, clear, problems) | P1 | ✅ | Playwright purchase run (desktop): guest add → drawer → checkout → login → merge → COD + card |
| FE-024 | Product page C6 rebuilt: breadcrumb, gallery (thumbnails, hover zoom under the pointer, full-screen viewer with arrows/keys, phone swipe strip with dots), chips (sale, fresh today, expiring, cold chain), price with savings, facts, buy box (stepper, Add to cart, Buy now, line total, in-cart note, closed warning, delivery estimate), trust strip, shop card, tabs Details · Shop reviews (paged) · Delivery · More from shop, sticky buy bar on phones | P1 | 🧪 | desktop seen live; zoom not seen (test products have no photos); phone sticky bar not screenshotted |
| FE-025 | Checkout C8 `/checkout`: saved addresses as cards (default first) or a new one (label, name, phone, district, area, line, Leaflet pin picker with locate-me) saved to the address book; live per-shop quote (distance + delivery charge), payment COD / card (bKash/Nagad shown as coming soon), note, place order with `expectedTotal` (409 → re-quote); card → Stripe Checkout | P1 | ✅ | live COD + card; new-address form not exercised by the run (account already has addresses) |
| FE-026 | Payment return `/orders/:id/payment` (Confirm → paid / not paid / retry), orders list C10 (filters all/active/delivered/cancelled, pay-now badge, load more), order detail C11 (status timeline with times, live via SignalR `OrderStatusChanged`/`RiderLocation` + 20 s polling fallback, delivery code, Leaflet tracking map with shops / your place / rider, items per shop, totals, pay again, cancel with reasons, shop review after delivery, buy again) | P1 | 🧪 | placed/paid states and map seen live; rider-on-map, cancel, review and live SignalR updates not exercised yet |
| FE-027 | `valueOf(resource)` helper (application-core): Angular 22 throws when reading `value()` of a failed resource — new customer code reads through it (a failed cart fetch no longer breaks every page) | P1 | ✅ | older pages still read `.value()` after an error check |
| FE-011 | customer-app remaining slices: profile/addresses management, help centre, return/refund claims (notifications → FE-028) | P1/P2 | ⬜ | |
| FE-022 | Customer all-shops page `/shops` (C5a): sidebar with shop-name search, distance (500 m, 1, 2, 5, 7 default, 10, 15, 20, 30+ km = 50 km), sort (nearest / top rated), open now, category; list (24 per page, infinite scroll) or map view (`?view=map`, deep link `?radius=`): Leaflet 1.9 + OpenStreetMap tiles, loaded lazily (own chunk), radius circle around the customer, a pin per shop — the shop's logo, or the first letter of its name without one (green open, grey closed; name on hover; no label cards, they covered each other where shops are close) — click opens a popup: logo, open/closed, rating + reviews ("New" without), distance, address, "Visit shop"; map loads every shop of the radius (pages of 100, up to 300). Top bar "Shops near you" opens `/shops`, its panel links "All shops" and "View on map"; home "Shops near you" banner: See all + View on map | P1 | ✅ | OSM's public tiles are for development only: production needs a tile provider under its usage policy (tile requests reveal the viewed area to it) |
| FE-020 | farmer-app shell (Dashboard · Orders · Products · Wallet · More) + F5 Dashboard (`FarmerInventory/Dashboard`) | P1 | ✅ | |
| FE-021 | farmer-app onboarding + slices F0–F19 | P1/P2 | ⬜ | |
| FE-030 | rider-app shell (Shift · Delivery · History · Wallet · More) + R3 Shift (`RiderShift/Current`) and offer polling every 10 s (`RiderOffer/Current`, 204 = none) with countdown | P1 | ✅ | accept/decline, go online/offline not built; offer card rendering not seen live (no offer pending during the run) |
| FE-031 | rider-app slices R0–R16 + background location + push | P1/P2 | ⬜ | |
| FE-040 | admin-app ng-zorro layout (responsive sider, header bell/language/user menu) + A1 Dashboard (`AdminDashboard/Summary`) | P1 | ✅ | |
| FE-041 | admin-app slices A2–A22 | P1/P2 | ⬜ | |
| FE-050 | Bangla error messages for authentication failures (e.g. wrong-app 403 is English even with `X-Locale: bn`; `ErrorMessages` constants + `EnumCatalogue.Label(..., "en")` in `AuthenticationCommands`) | P2 | ⬜ | backend change; found in the FE live run |

## Owner requests 2026-12-05 (cheap delivery of fresh organic food — not fastest delivery)

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| RQ-01 | Hub management: collection hubs (area/village) where farmers drop and riders batch deliveries; admin CRUD, shops/addresses mapped to a hub | P1 | ⬜ | needs a design note first (hub entity, BR rules) |
| RQ-02 | Pre-order on the product page + delivery time slots; slower / scheduled slots cost less than "as soon as possible" | P1 | ⬜ | |
| RQ-03 | Same-shop delivery charge: the heaviest/largest item (or the big bag) pays the full charge, each further item gets a configurable reduction (e.g. 5 %, 10 %, 50 %, free) | P1 | ⬜ | extends `DeliveryChargeCalculator` + admin rules |
| RQ-04 | Live delivery charge while adding to cart / on the product page instead of the tier list | P1 | ⬜ | quote endpoint for a cart preview |
| RQ-05 | Per-shop commission (admin editable, effective date) used when payouts/payment claims are calculated after delivery | P1 | ⬜ | |
| RQ-06 | Featured shops on home and the shops page | P2 | ⬜ | |
| RQ-07 | Customer return / refund claims with reason + photo proof; farmer return management; claim reports. Owner 2026-12-06: perishables (kacha mal) are not returnable → complaint + refund + action on the shop (warning / fine from the farmer wallet / suspension); returnable goods: return delivery cost deducted from the farmer when the shop is at fault | P1 | ⬜ | rule draft BR-44; open: returnable categories, complaint window, fine amounts; gateway refund = BE-094 |
| RQ-08 | Referral (points / free delivery) and loyalty (frequent orders → delivery discount or points) | P2 | ⬜ | |

## Phase P5 — Data migration — not started

MIG-001 … MIG-007 as listed in `06-migration-plan.md` §4 (P2).

## V2 candidates (decide after launch, see ADR-14)

| ID | Task | Notes |
|---|---|---|
| V2-000 | Owner plan: move to microservices once the monolith is stable (ADR-14) | |
| V2-001 | Extract the dispatch/realtime module into its own service (gRPC to the core) if rider load needs separate scaling | boundaries already isolated (`DispatchService`, `IRealtimePublisher`) |
| V2-002 | Outbox + message bus for cross-module events | prerequisite for any service split |
| V2-003 | Separate read models for admin analytics | |

## Open business decisions

| ID | Question | Default used |
|---|---|---|
| OD-1 | Platform commission on farmer sales? | 0 % (legacy), configurable |
| OD-2 | Rider share of delivery charge? | 100 % (legacy), configurable |
| OD-3 | Credit farmer at release (legacy) or at delivery? | At delivery |
| OD-4 | Require customer OTP at delivery? | Off, configurable |
| OD-5 | More than one shop per farmer? | No (MVP) |
| OD-6 | Same Keycloak/PostgreSQL/S3 servers as Communitrader (new realm, database, bucket prefix)? | Config shape identical; values per environment |
