# Verifying a backend change

## Build and unit tests (always)

```bash
cd backend
dotnet build OrganicOption.sln -nologo -v q 2>&1 | grep -E " error |warning NU|Error\(s\)"
dotnet test tests/OrganicOption.UnitTests -nologo -v q
# rules that need the database (transactions, locks, indexes, geo): own PostGIS + Redis containers, needs Docker
dotnet test tests/OrganicOption.IntegrationTests -nologo -v q -p:NSwag=false   # without Redis: --filter "FullyQualifiedName!~RedisTests"
```

Add unit tests for every pure rule you touch (pricing, money split, status rules, enum values, texts).

## Schema

```bash
dotnet ef migrations add <Name> -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Infrastructure/OrganicOption.Infrastructure.Persistence -o Migrations
dotnet ef migrations script --idempotent -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Infrastructure/OrganicOption.Infrastructure.Persistence -o database/migrations/NNN_<name>.sql
```

Check the SQL: CHECK constraints for new enum columns, partial unique indexes on soft-deleted tables, geography
columns with GIST, no accidental column drops. Never apply to a shared database without the owner's go-ahead.

## Live stack (integration pass, INT-001)

Local PostgreSQL 18 (`localhost`, `postgres`, database `OrganicOption_Dev`) needs PostGIS. Credentials are in the
appsettings files (local build). Keycloak secrets: fill `Keycloak:ClientSecret` / `Keycloak:AdminSecret` when issued.

```bash
dotnet run --project src/Api/OrganicOption.WebApi          # applies migrations on start (Database:MigrateOnStartup)
# without PostGIS: Database__MigrateOnStartup=false dotnet run ... (non-DB endpoints only)
```

`psql` is at `C:\Program Files\PostgreSQL\18\bin\psql.exe`.

Smoke test in Swagger (`/api`): register (customer, farmer, rider) → verify e-mail in Mailtrap → login per app →
farmer profile + shop → admin approves → product → customer cart → quote → place COD order → rider shift + location
→ offer accept → farmer release → rider confirm → wallets show the postings. Stripe: `stripe listen --forward-to
https://localhost:5002/api/PaymentWebhook/Stripe` with test card 4242 4242 4242 4242.

## Report

State what was built, what was run (build/tests/migration/live), results, and what was not verified.
