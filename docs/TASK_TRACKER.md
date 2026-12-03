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
| BE-102 | Image variants (thumbnail/medium WebP) on upload for high-quality photos | P2 | ⬜ | now: full image only; apps should resize before upload |
| BE-040 | Server-side cart | P1 | ✅ | |
| BE-041 | Delivery-charge calculator + quote | P1 | ✅ | legacy parity unit-tested |
| BE-042 | Place order (stock reservation, split per shop, sequence no., OTP) | P1 | ✅ | |
| BE-043 | Customer orders: list, detail, track, cancel | P1 | 🧪 | list/detail/track verified; cancel not yet |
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
| BE-054 | Offer current/accept/decline + worker expiry & retry | P1 | 🧪 | accept verified; decline/expiry not yet |
| BE-055 | Rider delivery: active, confirm (OTP, COD), failure, history, monthly performance | P1 | 🧪 | confirm verified; failure/history not yet |
| BE-056 | Customer live tracking | P2 | 🧪 | realtime only from API process |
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
| INT-002 | Edge-case pass (`backend/tests/e2e/e2e_scenarios.py`): cancel, decline, failed delivery + re-dispatch, offer expiry, admin cancel, gateway-less payments, admin screens | P1 | ✅ | 46 steps; found + fixed re-dispatch exclusion bug |
| PERF-001 | Response compression (br/gzip) + output caching for public lists (lookup 1 h, catalog 10 min, home 60 s, content 5 min), evicted by an EF interceptor on admin changes | P1 | ✅ | verified live |
| PERF-002 | Perf data set + EXPLAIN + indexes (orders by date, delivered-date, trigram order search, products newest), SQL-side dashboard aggregation, capped catalog count, indexed text search | P1 | ✅ | migration `PerformanceIndexes` (003) |
| SEC-001 | Encrypt NID + driving licence at rest (AES-256-GCM, `[Encrypted]` + EF converter, startup backfill) | P1 | ✅ | key `Security:FieldEncryptionKey`; migration `EncryptPersonalData` (004) |
| SEC-002 | Decide: encrypt payout account numbers (withdrawals) too | P2 | ⬜ | same mechanism, one attribute |
| BE-096 | Integration tests (Testcontainers PostGIS + Keycloak) | P2 | ⬜ | needs Docker |
| BE-097 | NSwag client generation into `frontend/projects/api-services` (Debug build, like the reference) | P1 | ✅ | 39 services, token `ORGANIC_API_BASE_URL` |
| BE-098 | API/worker Dockerfiles, CI, Helm | P2 | ⏸ | skipped for now |
| BE-100 | Redis SignalR backplane so worker events reach clients in realtime | P2 | ⬜ | |
| BE-101 | Localized API error messages (en/bn) | P3 | ✅ | see BE-027 |
| BE-092 | Notification e-mails (order placed/paid/delivered/cancelled, payouts, account decisions) in user language | P3 | 🧪 | |
| BE-094 | Gateway refunds | P3 | ⬜ | |
| BE-095 | Multi-order batching for riders | P3 | ⬜ | |
| BE-099 | Load test (catalog, quote, orders, dispatch) | P3 | ✅ | Python load tester, results in the verification note; k6 later for CI |
| BE-103 | Redis: distributed output cache + SignalR backplane + rate limits when the API runs on more than one instance; live rider positions (GEO) and popular searches (sorted set) if needed | P2 | ⬜ | not needed for a single instance (PostGIS answers nearby in ~10–20 ms) |

## Phase P4 — Frontend (Angular monorepo) — not started

| ID | Task | Pri | Status |
|---|---|---|---|
| FE-001 | Workspace: 4 apps + api-services + application-core + application-share | P1 | ⬜ |
| FE-003 | application-core: identity, interceptor, guards, env, token storage, SignalR, push (Capacitor), i18n en/bn, option-set cache | P1 | ⬜ |
| FE-004 | application-share: ng-zorro module, Bootstrap grid, shared components, pipes, theme | P1 | ⬜ |
| FE-010/011 | customer-app (Ionic) | P1/P2 | ⬜ |
| FE-020/021 | farmer-app (Ionic) | P1/P2 | ⬜ |
| FE-030/031 | rider-app (Ionic + background location + push) | P1/P2 | ⬜ |
| FE-040/041 | admin-app (ng-zorro) | P1/P2 | ⬜ |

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
