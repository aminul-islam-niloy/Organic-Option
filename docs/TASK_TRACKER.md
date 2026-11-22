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
> **Still blocked**: everything behind login (Keycloak client secrets not issued yet).

## Phase P0 — Foundation

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| DOC-001…008 | Project understanding, architecture, auth, database, business logic (4 apps), frontend, migration, API docs | P0 | ✅ | `docs/` |
| DOC-009 | CLAUDE.md + backend/frontend skills | P0 | ✅ | `.claude/skills/*` |
| OPS-001 | Legacy MVC app moved to `legacy/OrganicOption.Mvc` | P0 | ✅ | reference only |
| OPS-003 | Keycloak realm builder (CodePack pattern); official image, no custom theme | P0 | ✅ | `keycloak/realm/build_realm.py` |
| OPS-005 | Install PostGIS 3.7 on local PostgreSQL 18 | P0 | ✅ | installed 2026-11-23 (checksum verified) |
| OPS-006 | Keycloak clients `organic-option-api` + `backend-admin` on auth-lite.communitrader.com, realm `organic-option-dev` | P0 | ⏸ | waiting for client id/secret |
| OPS-002 | Local docker-compose (PostGIS + Keycloak) | P0 | ⏸ | files exist in `deploy/`; deployment work skipped for now (owner, 22 Nov) |
| OPS-004 | Rotate leaked legacy secrets (Google, Stripe, SMTP in git history) | P0 | ⬜ | owner action |
| BE-001 | Solution, central packages, project references | P0 | ✅ | `backend/OrganicOption.sln` |
| BE-002 | Shared kernel (BaseController, mediator, exceptions, middleware, paging, BaseMapper, enum catalogue) | P0 | ✅ | |
| BE-003 | Domain entities + enums (8 schemas, 34 tables) | P0 | ✅ | |
| BE-004 | Common: ICoreService, ICoreDbContext, integration contracts, settings, pricing, geo | P0 | ✅ | |
| BE-005 | Persistence: CoreDbContext, configs, audit, soft delete, xmin, sequence, PostGIS, enum CHECKs | P0 | ✅ | |
| BE-006 | Seed: categories (en/bn), tags, delivery-charge rules, settings, platform wallet | P0 | ✅ | `HasData` |
| BE-007 | Migrations + idempotent SQL (`001_initial_create`, `002_geo_helper_functions`) | P0 | ✅ | applied to local DB |
| BE-008 | WebApi composition (Serilog, NSwag `/api`, CORS, health, rate limits, SignalR, uploads, request culture) | P0 | ✅ | ran locally |
| BE-009 | Keycloak JWT validation (reference settings) + role policies + realm_access transformation | P0 | 🧪 | |
| BE-010 | Unit tests: pricing, geo, enums, order rules, texts | P0 | ✅ | 48 tests |
| BE-011 | Worker project (CodePack ScheduledJob + advisory lock) | P0 | ✅ | 4 jobs, ran against local DB |

## Phase P1 — Core commerce

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| BE-020 | Login / refresh / logout (appType role check, login log, device revoke) | P1 | 🧪 | |
| BE-021 | Registration per app (Keycloak admin API, role, profile, verify e-mail, compensation) | P1 | 🧪 | |
| BE-022 | Profile, addresses (PostGIS), location, avatar, locale sync to Keycloak | P1 | 🧪 | |
| BE-023 | Forgot password / resend verification / change password | P1 | 🧪 | |
| BE-024 | Onboarding: apply for farmer / rider app | P1 | 🧪 | |
| BE-025 | Device registration for push (CodePack device model) | P1 | 🧪 | |
| BE-026 | Lookup option sets (CodePack style, en/bn labels) + categories/tags | P1 | ✅ | option sets verified live |
| BE-027 | Language without Keycloak: X-Locale/Accept-Language → profile locale; Bangla error messages; FluentValidation bn | P1 | ✅ | unit + live tested |
| BE-028 | API-sent bilingual verification / password-reset e-mails with one-time tokens (`UserActionTokens`) | P1 | 🧪 | Mailtrap credentials needed |
| BE-029 | Account deactivation, admin force logout, login audit, admin category/tag lists | P2 | 🧪 | |
| BE-030 | Public catalog: home, search (trigram ILIKE, PostGIS radius/nearest), product detail | P1 | ✅ | verified live |
| BE-031 | Public shops: nearby (ST_DWithin + ST_Distance), detail, reviews | P1 | ✅ | verified live |
| BE-032 | Farmer profile + shop (create/update/open/images) | P1 | 🧪 | |
| BE-033 | Farmer products CRUD, stock adjust, availability, images | P1 | 🧪 | |
| BE-034 | Farmer inventory: by expiry, movements, sold/unsold | P1 | 🧪 | |
| BE-035 | Farmer sales report + dashboard | P2 | 🧪 | |
| BE-036 | Admin catalog: categories, tags, product block | P1 | 🧪 | |
| BE-037 | File storage: local disk (dev) + S3 (reference AwsSettings, shared-bucket prefix) | P1 | 🧪 | |
| BE-040 | Server-side cart | P1 | 🧪 | |
| BE-041 | Delivery-charge calculator + quote | P1 | ✅ | legacy parity unit-tested |
| BE-042 | Place order (stock reservation, split per shop, sequence no., OTP) | P1 | 🧪 | |
| BE-043 | Customer orders: list, detail, track, cancel | P1 | 🧪 | |
| BE-044 | Farmer order board | P1 | 🧪 | |
| BE-045 | Farmer mark ready / release | P1 | 🧪 | |
| BE-046 | Admin orders: list, detail, cancel, re-dispatch | P1 | 🧪 | |
| BE-050 | Notifications: DB + SignalR + FCM, en/bn texts, list/unread/mark read | P1 | 🧪 | |

## Phase P2 — Delivery & money

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| BE-051 | Rider profile + admin verification | P1 | 🧪 | |
| BE-052 | Shifts + live location (PostGIS) | P1 | 🧪 | |
| BE-053 | Dispatch: nearest eligible rider via PostGIS, offer, notify | P1 | 🧪 | |
| BE-054 | Offer current/accept/decline + worker expiry & retry | P1 | 🧪 | |
| BE-055 | Rider delivery: active, confirm (OTP, COD), failure, history, monthly performance | P1 | 🧪 | |
| BE-056 | Customer live tracking | P2 | 🧪 | realtime only from API process |
| BE-057 | Admin dispatch monitor + manual assign | P2 | 🧪 | |
| BE-060 | Stripe test-mode checkout, webhook, status, unpaid expiry job | P1 | 🧪 | needs `sk_test`/`whsec` + Stripe CLI |
| BE-061 | Admin payments + mark refunded | P2 | 🧪 | |
| BE-063 | SSLCommerz gateway (bKash/Nagad/Rocket), return + IPN with server validation | P2 | 🧪 | sandbox store id/password needed |
| BE-069 | BDT only: currency columns removed, ৳ constant | P1 | ✅ | |
| BE-064 | Wallet ledger + postings on delivery | P1 | 🧪 | |
| BE-065 | Withdrawals: request/list/cancel | P1 | 🧪 | |
| BE-066 | Admin withdrawals: approve/reject/paid | P1 | 🧪 | |
| BE-067 | Rider cash deposits + admin confirm + netting | P1 | 🧪 | |
| BE-068 | Admin wallet ledger + adjustment | P2 | 🧪 | |

## Phase P3 — Admin, content, platform

| ID | Task | Pri | Status | Notes |
|---|---|---|---|---|
| BE-070 | Reviews (after delivery) + rating recompute + admin hide | P2 | 🧪 | |
| BE-071 | Favorite shops | P2 | 🧪 | |
| BE-080 | Blog / farmer aid | P2 | 🧪 | |
| BE-081 | Market prices (+copy previous day) | P2 | 🧪 | |
| BE-082 | Feedback + admin response e-mail (Mailtrap) | P2 | 🧪 | |
| BE-085 | Admin users: list, status, roles, create admin, reset e-mail | P1 | 🧪 | |
| BE-086 | Farmer & rider verification queue | P1 | 🧪 | |
| BE-087 | Admin dashboard | P2 | 🧪 | |
| BE-088 | Platform settings + delivery-charge rules | P2 | 🧪 | |
| BE-089 | Product expiry job + warnings | P2 | ✅ | verified live (bn text) |
| BE-090 | PostGIS for shops, riders, addresses, orders | P2 | ✅ | in initial migration |
| BE-093 | FCM push (HTTP v1, CodePack sender) | P2 | 🧪 | needs Firebase project |
| INT-001 | Integration pass: import realm, set Keycloak secrets, smoke-test every authenticated controller | P0 | 🔄 | DB + public endpoints verified; auth flows wait for Keycloak |
| BE-096 | Integration tests (Testcontainers PostGIS + Keycloak) | P2 | ⬜ | needs Docker |
| BE-097 | NSwag client generation into `frontend/projects/api-services` (Debug build, like the reference) | P1 | ✅ | 39 services, token `ORGANIC_API_BASE_URL` |
| BE-098 | API/worker Dockerfiles, CI, Helm | P2 | ⏸ | skipped for now |
| BE-100 | Redis SignalR backplane so worker events reach clients in realtime | P2 | ⬜ | |
| BE-101 | Localized API error messages (en/bn) | P3 | ✅ | see BE-027 |
| BE-092 | Notification e-mails (order placed/paid/delivered/cancelled, payouts, account decisions) in user language | P3 | 🧪 | |
| BE-094 | Gateway refunds | P3 | ⬜ | |
| BE-095 | Multi-order batching for riders | P3 | ⬜ | |
| BE-099 | k6 load test (checkout + dispatch) | P3 | ⬜ | |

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
