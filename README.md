# Organic Option

Direct farmer-to-customer marketplace for fresh produce with its own delivery-rider network (Bangladesh).
Version 2 is a rebuild of the original ASP.NET Core 6 MVC application into a clean-architecture Web API with
PostgreSQL + PostGIS and Keycloak, and four separately built Angular apps.

| Folder | Contents | Status |
|---|---|---|
| `backend/` | ASP.NET Core 10 Web API + worker (clean architecture), EF Core migrations, unit tests | Code complete, builds, 48 unit tests green; not yet run against a live stack |
| `D:\Web Application\keycloak` (separate repo) | Realm builder, render script, docker compose (official image, no theme) | Running locally |
| `../organic-option-web-apps` (separate git repository) | Angular monorepo: customer, farmer, rider (Ionic) and admin (ng-zorro) apps, each built and deployed separately | Foundation built (P4) |
| `docs/` | Architecture, auth, database, business logic per app, migration plan, task tracker | Current |
| `legacy/OrganicOption.Mvc/` | Original MVC application (reference only) | Frozen |

Start with [`docs/00-project-understanding.md`](docs/00-project-understanding.md), then
[`docs/01-backend-architecture.md`](docs/01-backend-architecture.md) and the
[task tracker](docs/TASK_TRACKER.md).

## Backend quick start

Requirements: .NET 10 SDK, PostgreSQL 18 with **PostGIS** (local: `localhost`, user `postgres`), Docker Desktop for
Keycloak:

```bash
cd "D:/Web Application/keycloak"                    # separate Keycloak repo
python realm/render_realm.py organic-option .env   # fills secrets into a git-ignored realm file
docker compose up -d                                # Keycloak on http://localhost:8180
```

```bash
cd infra/object-storage && docker compose up -d     # S3-compatible storage (SeaweedFS) on http://localhost:8333
```

```bash
cd backend
dotnet tool restore
dotnet run --project src/Api/OrganicOption.WebApi        # migrates the DB on start (Database:MigrateOnStartup); Swagger UI at /api
dotnet run --project src/Worker/OrganicOption.Worker     # dispatch, expiry and retention jobs
```

Local credentials are in `src/Api/OrganicOption.WebApi/appsettings.json` and `src/Worker/OrganicOption.Worker/appsettings.json`
(local build only). Development integrations: Mailtrap sandbox (SMTP), Stripe test mode, SSLCommerz sandbox, S3-compatible
object storage (SeaweedFS locally; Communitrader's `AwsSettings` shape, so AWS S3 / R2 / Oracle need config only), FCM when a Firebase project is set.
Languages: English and Bangla, handled by the API (`X-Locale` / `Accept-Language` header, saved profile language).
Currency: BDT (৳) only. End-to-end checks (API + worker running): `python backend/tests/e2e/e2e_flow.py "D:/Web Application/keycloak/.env"`
(happy path) and `python backend/tests/e2e/e2e_scenarios.py "D:/Web Application/keycloak/.env"` (edge cases).

## Security note

The legacy `appsettings.json` committed a Google OAuth client secret, a Stripe test key and SMTP credentials. They
remain in git history and must be rotated.
