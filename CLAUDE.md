# Organic Option — repository guide

Farmer-to-customer marketplace with its own rider network. Being rebuilt from a legacy ASP.NET Core 6 MVC app
(`legacy/OrganicOption.Mvc`, reference only — do not modify) into:

- `backend/` — ASP.NET Core 10 Web API + worker, clean architecture (Communitrader patterns), PostgreSQL + PostGIS, Keycloak.
- `keycloak/` — realm builder (`realm/build_realm.py`, CodePack Studio pattern); official Keycloak image, no custom theme.
- `frontend/` — Angular monorepo with four apps (customer, farmer, rider: Ionic; admin: ng-zorro). Not started yet.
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
cd backend
dotnet build OrganicOption.sln
dotnet test tests/OrganicOption.UnitTests
dotnet ef migrations add <Name> -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Infrastructure/OrganicOption.Infrastructure.Persistence -o Migrations
dotnet ef migrations script --idempotent -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Infrastructure/OrganicOption.Infrastructure.Persistence -o database/migrations/NNN_<name>.sql
dotnet run --project src/Api/OrganicOption.WebApi      # Swagger UI: https://localhost:7001/api
# Every Debug build of the WebApi regenerates openapi/v1.json and ../frontend/projects/api-services/organic-api-service.ts (NSwag); skip with -p:NSwag=false
dotnet run --project src/Worker/OrganicOption.Worker
python ../keycloak/realm/build_realm.py                # regenerate the realm JSON
```

Use the skill `.claude/skills/organic-option-backend` for any backend change and
`.claude/skills/organic-option-frontend` for frontend work.
