# Organic Option

Direct farmer-to-customer marketplace for fresh produce with its own delivery-rider network (Bangladesh).
Version 2 is a rebuild of the original ASP.NET Core 6 MVC application into a clean-architecture Web API with
PostgreSQL + PostGIS and Keycloak, and four separately built Angular apps.

| Folder | Contents | Status |
|---|---|---|
| `backend/` | ASP.NET Core 10 Web API + worker (clean architecture), EF Core migrations, unit tests | Code complete, builds, 48 unit tests green; not yet run against a live stack |
| `keycloak/` | Realm builder (`realm/build_realm.py`) and en/bn login + e-mail theme | Ready |
| `frontend/` | Angular monorepo: customer, farmer, rider (Ionic) and admin (ng-zorro) apps | Planned |
| `docs/` | Architecture, auth, database, business logic per app, migration plan, task tracker | Current |
| `legacy/OrganicOption.Mvc/` | Original MVC application (reference only) | Frozen |

Start with [`docs/00-project-understanding.md`](docs/00-project-understanding.md), then
[`docs/01-backend-architecture.md`](docs/01-backend-architecture.md) and the
[task tracker](docs/TASK_TRACKER.md).

## Backend quick start

Requirements: .NET 10 SDK, PostgreSQL 18 with **PostGIS** (local: `localhost`, user `postgres`), Keycloak realm
`organic-option-dev` (client secrets go into `appsettings.json` when issued).

```bash
cd backend
dotnet tool restore
dotnet run --project src/Api/OrganicOption.WebApi        # migrates the DB on start (Database:MigrateOnStartup); Swagger UI at /api
dotnet run --project src/Worker/OrganicOption.Worker     # dispatch, expiry and retention jobs
```

Local credentials are in `src/Api/OrganicOption.WebApi/appsettings.json` and `src/Worker/OrganicOption.Worker/appsettings.json`
(local build only). Development integrations: Mailtrap sandbox (SMTP), Stripe test mode, SSLCommerz sandbox, local file
storage (S3 with Communitrader's `AwsSettings` shape for shared environments), FCM when a Firebase project is set.
Languages: English and Bangla, handled by the API (`X-Locale` / `Accept-Language` header, saved profile language).
Currency: BDT (৳) only.

## Security note

The legacy `appsettings.json` committed a Google OAuth client secret, a Stripe test key and SMTP credentials. They
remain in git history and must be rotated.
