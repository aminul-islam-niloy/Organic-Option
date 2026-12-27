# Organic Option — repository guide

Farmer-to-customer marketplace with its own rider network. New development: there is no live old site and no data to
migrate (owner). The old ASP.NET Core 6 MVC code in `legacy/OrganicOption.Mvc` is a feature reference only — do not
modify. Parts:

- `backend/` — ASP.NET Core 10 Web API + worker, clean architecture (Communitrader patterns), PostgreSQL + PostGIS, Keycloak.
- Keycloak lives in its own repo: `D:\Web Application\keycloak` (realm builder + render script + docker compose; official image, no theme).
- Frontend lives in its own git repository: `D:\Web Application\organic-option-web-apps` — Angular 22 monorepo with four
  separately built and deployed apps (customer, farmer, rider: Ionic; admin: ng-zorro). It has its own CLAUDE.md.
- `docs/` — architecture, auth, database, business logic per app, migration plan, **TASK_TRACKER.md**.

## Working rules (owner instructions)

- **Never spawn subagents** and **never `git commit`/push**; leave changes in the working tree and list them.
- Deployment files (Dockerfiles, Helm, CI) are skipped for now unless asked.
- Update `docs/TASK_TRACKER.md` in the same change as the work; be honest about what was verified (🧪 vs ✅).
- Local build: credentials live in the appsettings files (owner decision). Shared environments use environment variables. Legacy keys in git history must be rotated.
- Language (en/bn) is handled by the API, not Keycloak; currency is BDT (৳) only.

## Which pattern comes from where

| Concern | Follow |
|---|---|
| Layers, controllers (`BaseController`, `api/[controller]/[action]`), mediator commands/queries with nested `Handler`, `ICoreService`, `BaseMapper`, FluentValidation, Keycloak config keys, DB naming (PascalCase tables per schema, audit + soft delete) | Communitrader Core (`D:\Vonome Software and Systems\Communitrader\Application Service`) |
| Enums / option lists (snake_case values, `[OptionSet]` + `[EnumLabel(en,bn)]`, `Lookup/Options`), worker `ScheduledJob`, FCM push + device registration, Keycloak realm builder (no theme) | CodePack Studio (`D:\Web Application\CodePack Studio`) — but **not** its minimal-API endpoints |
| Angular workspace layout, identity service/interceptor, NSwag client | `communitradet-web-apps` (`projects/application-core`) |

## Commands

```bash
# Everything at once (PostgreSQL check, Docker, Keycloak, SeaweedFS, API, worker, 4 apps); -Hidden logs to logs/*.log
powershell -ExecutionPolicy Bypass -File scripts/start-all.ps1        # stop: scripts/stop-all.ps1 [-Docker]
cd backend
dotnet build OrganicOption.sln
dotnet test tests/OrganicOption.UnitTests
dotnet test tests/OrganicOption.IntegrationTests -p:NSwag=false   # needs Docker (own PostGIS + Redis containers, ~1 min); while the API runs add --artifacts-path <temp folder>; without Redis: --filter "FullyQualifiedName!~RedisTests"
dotnet ef migrations add <Name> -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Infrastructure/OrganicOption.Infrastructure.Persistence -o Migrations
dotnet ef migrations script --idempotent -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Infrastructure/OrganicOption.Infrastructure.Persistence -o database/migrations/NNN_<name>.sql
dotnet run --project src/Api/OrganicOption.WebApi      # Swagger UI: https://localhost:5002/api
# Every Debug build of the WebApi regenerates openapi/v1.json and ../organic-option-web-apps/projects/api-services/organic-api-service.ts (NSwag); skip with -p:NSwag=false
dotnet run --project src/Worker/OrganicOption.Worker
# Keycloak (separate repo): cd "D:/Web Application/keycloak" && python realm/render_realm.py organic-option .env && docker compose up -d
# Object storage (S3-compatible, SeaweedFS): cd infra/object-storage && docker compose up -d   # :8333
# Mail catcher (Mailpit, all local e-mails): cd infra/mail && docker compose up -d   # SMTP :1025, inbox http://localhost:8025
# Road router (OSRM, BR-78; Bangladesh graph built once by prepare.ps1, ~1.3 GB on disk, read with --mmap so it needs little memory, gitignored; started by start-all.ps1): cd infra/routing && docker compose up -d   # :5005; without it the API draws straight lines
# bKash/Nagad through SSLCommerz: sandbox store in appsettings.json; while it is set nobody pays by hand, so e2e_bkash.py and e2e_shared_delivery.py need a second API with SslCommerz__StoreId="" (OO_API=http://localhost:<port>/api)
# Stripe test keys: dotnet user-secrets (WebApi); card payments complete via CustomerPayment/Confirm without the Stripe CLI
# Local login accounts (customer@/farmer@/rider@organicoption.local, list in D:/Web Application/LOCAL_LOGINS.md): python tests/e2e/seed_dev_users.py "D:/Web Application/keycloak/.env"
# Demo shops around Dhaka (0.3–41 km, for /shops, distance filter, map): python tests/e2e/seed_demo_shops.py "D:/Web Application/keycloak/.env"
# Demo shops in all 64 districts (turns old suspended test shops into 256 shops with products; again = fresh dates and stock): python tests/e2e/seed_district_shops.py "D:/Web Application/keycloak/.env"
# Demo sale (campaign + flash sales of the demo shops, for /sales; run again when the sales have ended): python tests/e2e/seed_demo_sales.py "D:/Web Application/keycloak/.env"
# Pictures for articles without one (drawn by the script; needs Pillow and PyMuPDF): python tests/e2e/seed_article_covers.py "D:/Web Application/keycloak/.env"
# Banner of the demo campaign + sample certificates of demo shops: python tests/e2e/seed_demo_extras.py "D:/Web Application/keycloak/.env"
# E2E (API + worker running): python tests/e2e/e2e_flow.py "D:/Web Application/keycloak/.env"; same for tests/e2e/e2e_scenarios.py, e2e_help_moderation.py, e2e_tracking_reminders.py (up to 6 min), e2e_support.py, e2e_complaints.py, e2e_cart_rush.py (100 customers at once, ~40 s), e2e_reports.py, e2e_agreement.py, e2e_coupons.py, e2e_sales.py, e2e_gaps.py, e2e_order_requests.py, e2e_shared_delivery.py, e2e_offline_sync.py, e2e_same_way.py, e2e_suggestions.py, e2e_hub_shop.py, e2e_top.py, e2e_shop_delivery.py, e2e_shop_extras.py [delivery] [featured] [offers] [suspend], e2e_slots.py, e2e_hubs.py, e2e_vip.py, e2e_rewards.py, e2e_sign_in.py, e2e_bkash.py, e2e_pictures.py (needs Pillow), e2e_accounts.py <links|password|apply|close|users>, e2e_open_points.py, e2e_phone.py [account] [orders], e2e_work_reminders.py, e2e_virus.py (needs ClamAV and a second API, see its head), e2e_admin_ops.py <dispatch|payments|charges|mails>; wait ~45 s between scripts (sign-in limit), afterwards hide_test_shops.py
# Work status page http://localhost:4300: python scripts/status_monitor.py   # plan of the session: reset | now "title" "detail" | step "title" doing|done|todo|waiting ["note"]; keep it up to date
# Keycloak: change a running realm without a new import (clients, session times): python "D:/Web Application/keycloak/realm/sync_realm.py"
# Web push (Firebase): the key file is in secure/ (never in git); browser push needs a visible Chrome window. seed_demo_shops.py needs Pillow
# Optional Redis: cd infra/redis && docker compose up -d, then start API + worker with ConnectionStrings__Redis=127.0.0.1:6379
# What is still open: python scripts/tracker_status.py [--short | --area rq | --status todo | --priority P1 | --md | --json]
```

Use the skill `.claude/skills/organic-option-backend` for any backend change and
`.claude/skills/organic-option-frontend` for frontend work (the same skill is copied into the frontend repository).
