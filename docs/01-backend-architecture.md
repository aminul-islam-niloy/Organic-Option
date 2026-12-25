# 01 — Backend architecture

The backend copies the structure and coding patterns of the Communitrader Core service
(`D:\Vonome Software and Systems\Communitrader\Application Service`): a thin Web API, a free in-house mediator,
commands and queries with nested handlers, an `ICoreService` facade over EF Core, hand-written mappers,
FluentValidation, Keycloak JWT auth, and a separate worker process. Where this project deliberately differs, the
decision is recorded in §8.

## 1. Solution layout

```
backend/
├─ OrganicOption.sln
├─ Directory.Build.props                  # net10.0, nullable, implicit usings, analyzers
├─ Directory.Packages.props               # central package versions
├─ src/
│  ├─ Shared/OrganicOption.Shared          # ≈ Vonome.Global.Shared: BaseController, Mediator, exceptions,
│  │                                       #   middleware, ResponseMessage, paging/grid models, BaseMapper
│  ├─ Domain/OrganicOption.Domain          # entities, enums, value objects, domain rules (no EF, no ASP.NET)
│  ├─ Domain/OrganicOption.Common          # ICoreService/CoreService, ICoreDbContext, integration contracts,
│  │                                       #   settings keys, pricing/geo calculators shared by features
│  ├─ Application/OrganicOption.Application# ApplicationLogic/<Feature>Logic/{Command,Queries,Model/Mappers}
│  ├─ Infrastructure/OrganicOption.Infrastructure.Persistence   # CoreDbContext, configurations, migrations, seed
│  ├─ Infrastructure/OrganicOption.Infrastructure.Integrations  # Keycloak admin/token client, Stripe, file
│  │                                                            #   storage, SignalR hub + publisher, email
│  ├─ Api/OrganicOption.WebApi             # controllers per app audience, Program.cs, auth, CORS, rate limits
│  └─ Worker/OrganicOption.Worker          # background jobs (offer expiry, dispatch retry, product expiry)
├─ tests/OrganicOption.UnitTests           # xUnit: pricing, state machine, wallet, handlers (EF in-memory/SQLite)
└─ database/                               # idempotent SQL generated from migrations, seed scripts
```

### Project references (dependency rule: arrows point inwards)

```mermaid
graph LR
  WebApi --> Application
  WebApi --> Persistence[Infrastructure.Persistence]
  WebApi --> Integrations[Infrastructure.Integrations]
  Worker --> Application
  Worker --> Persistence
  Worker --> Integrations
  Application --> Common
  Persistence --> Common
  Integrations --> Common
  Common --> Domain
  Common --> Shared
  Domain --> Shared
```

- **Domain** knows nothing about EF Core, HTTP or Keycloak.
- **Common** holds the contracts the Application layer codes against (`ICoreDbContext`, `IIdentityProvider`,
  `IPaymentGateway`, `IFileStorage`, `INotificationPublisher`, `IEmailSender`) plus small shared services
  (`ICoreService`, `DeliveryChargeCalculator`, `GeoDistance`, `PlatformSettingsReader`).
- **Infrastructure** implements those contracts. Nothing in Application references an Infrastructure type.
- **WebApi/Worker** are composition roots only.

## 2. Request flow

```
HTTP → ExceptionHandlerMiddleware → Authentication (Keycloak JWT) → RateLimiter → Authorization (role policy)
     → Controller : BaseController           (thin: bind, call Mediator, return Ok)
     → Mediator.Send(request)                (runs FluentValidation validators, then the nested Handler)
     → Handler                               (business rules, ownership checks via ICoreService.CurrentUserId)
     → ICoreService.Context (EF Core)        (AsNoTracking reads, tracked writes, SaveChangesAsync)
     → IMapper<TEntity,TModel>               (hand-written mapper)
     → model / PagedResult<T> / Guid
```

Domain errors are thrown (`NotFoundException`, `BadRequestException`, `ValidationException`,
`ForbiddenException`, `ConflictException`) and turned into a `ResponseMessage<string>` body by
`ExceptionHandlerMiddleware`.

## 3. Coding patterns (copy these exactly)

### 3.1 Command / query

```csharp
namespace OrganicOption.Application.ApplicationLogic.ProductLogic.Command;

public class UpsertProductCommand : ProductUpsertModel, IRequest<Guid>
{
    public class Handler : IRequestHandler<UpsertProductCommand, Guid>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<Guid> Handle(UpsertProductCommand request, CancellationToken cancellationToken)
        {
            var shop = await _service.Context.Shops
                .FirstOrDefaultAsync(s => s.OwnerUserId == _service.CurrentUserId, cancellationToken)
                ?? throw new NotFoundException(ErrorMessages.ShopNotFound);
            // ... rules, mapping, SaveChangesAsync(cancellationToken)
        }
    }
}

public class UpsertProductCommandValidator : AbstractValidator<UpsertProductCommand> { ... }
```

Folder per feature: `ApplicationLogic/<Feature>Logic/Command`, `/Queries`, `/Model`, `/Model/Mappers`.

### 3.2 Controller

```csharp
[AuthorizeFarmer]
public class FarmerProductController : BaseController   // route: api/FarmerProduct/{action}
{
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status200OK)]
    public async Task<ActionResult<Guid>> Upsert(UpsertProductCommand command, CancellationToken ct)
        => Ok(await Mediator.Send(command, ct));
}
```

- Controllers are grouped by the app that calls them: `Controllers/Customer`, `Farmer`, `Rider`, `Admin`,
  `Public` (anonymous catalog/content), `Common` (auth, profile, notifications, files, lookups).
- Controller names carry the audience prefix (`CustomerOrder`, `FarmerOrder`, `RiderDelivery`,
  `AdminWithdrawal`). NSwag then generates one TypeScript service per controller, so each Angular app only
  imports the services it needs.
- Never `.Result`/`.Wait()`. Never business logic in a controller.
- `[AllowAnonymous]` only per action, never on a class with protected actions.

### 3.3 Data access rules

- Async EF calls with `cancellationToken`; `AsNoTracking()` for reads; project with `Select`.
- Filter, count and page **in SQL** (`PagedResult<T>.CreateAsync(query, request, ct)`); every `Skip/Take` has a
  deterministic `OrderBy(...).ThenBy(x => x.Id)`.
- No N+1 queries: batch with `ids.Contains(x.Id)`.
- All timestamps are `DateTimeOffset` UTC (`timestamptz`); compare ranges, not `.Date ==`.
- Soft delete via global query filter `!IsDeleted`; use `IgnoreQueryFilters()` only deliberately.
- Money operations that touch wallets or stock run inside one `SaveChangesAsync` (or an explicit transaction)
  and rely on PostgreSQL `xmin` optimistic concurrency.

### 3.4 Ownership and roles

- Role checks: attributes `[AuthorizeCustomer]`, `[AuthorizeFarmer]`, `[AuthorizeRider]`, `[AuthorizeAdmin]`,
  `[AuthorizeSuperAdmin]` (policy-based on Keycloak realm roles).
- Ownership checks in handlers: always derive the owner from `_service.CurrentUserId` (Keycloak `sub`),
  never trust an owner id from the request body.

## 4. Cross-cutting

| Concern | Implementation |
|---|---|
| Validation | FluentValidation validators auto-registered; executed by `DefaultMediator` before the handler |
| Errors | `ExceptionHandlerMiddleware` → `ResponseMessage<string>` (`errorCode`, `errorMessage`, `messageType`) |
| Audit | `CoreDbContext.SaveChangesAsync` fills `CreatedBy/CreatedDateTime/LastModifiedBy/LastModifiedDateTime` |
| Logging | Serilog (console + rolling file; Seq optional) with request logging |
| API docs | NSwag OpenAPI at `/swagger/v1/swagger.json`, UI at `/api`; `nswag.json` generates the Angular client into the sibling frontend repository `organic-option-web-apps/projects/api-services/organic-api-service.ts` |
| Real-time | SignalR hub `/hubs/notify` (token from `access_token` query string); user groups by `sub`. The worker publishes through PostgreSQL `NOTIFY organic_realtime`; every API instance listens and forwards to its clients (ADR-17). `Realtime:Relay` = `Postgres` (default) / `None` |
| Rate limiting | Global 300/min per user/IP; `PolicyAuth` 30/min/IP on login/register; `PolicyAuthCode` 10/10 min on email-sending endpoints |
| Health | `/health/live`, `/health/ready` (database check) |
| CORS | Allowed origins from config: the four app origins plus Capacitor (`capacitor://localhost`, `https://localhost`) |
| Files | `IFileStorage` → S3-compatible (local: SeaweedFS in Docker, `infra/object-storage`; later AWS S3 / R2 / Oracle via `AwsSettings:ServiceUrl`) or local disk; keys are unique, objects get an immutable cache header; images ≤ 10 MB, checked by magic bytes; DB stores URLs only. Signatures and photos of a hand-over go to a second bucket without public access (`AwsSettings:PrivateBucketName`, default `{BucketName}-private`); only the API gives them out |
| Compression | Brotli / gzip (fastest level) for JSON |
| Response cache | ASP.NET output cache on public, user-independent GETs (lookup 1 h, categories/tags 10 min, home 60 s, blogs/market prices 5 min), varied by query + locale; authenticated requests without a locale header are not cached. `PublicCacheInvalidationInterceptor` (EF) evicts the `catalog` / `content` tags after admin changes. In memory by default (one API instance). With `ConnectionStrings:Redis` set (`infra/redis`, BE-103) all instances share the cache, the rate limits and a changed setting; when Redis is away every instance works on its own and missed evictions are made up afterwards |
| Paging | Exact totals by default; high-traffic catalog search counts at most 1000 rows past the page (`IsTotalCapped`) |
| Personal data | `[Encrypted]` properties (NID, driving licence) encrypted at rest with AES-256-GCM by an EF value converter |
| Background jobs | Worker process; `BackgroundService` + scope per run + PostgreSQL advisory lock + idempotent work |

## 5. Feature modules (Application layer)

| Module (`<Feature>Logic`) | Used by | Responsibility |
|---|---|---|
| `IdentityLogic` | all apps | login/refresh/logout via Keycloak, registration per app, password reset, role onboarding |
| `ProfileLogic` | all apps | current-user profile, addresses, location update |
| `CatalogLogic` | customer, admin | categories, tags, public product search, product details |
| `ShopLogic` | customer, farmer, admin | public shop browse/nearby, farmer shop management, admin moderation |
| `ProductLogic` | farmer, admin | farmer product CRUD, images, stock adjust, expiry |
| `InventoryLogic` | farmer | stock movements, sold/unsold/time-based reports, performance |
| `CartLogic` | customer | server-side cart |
| `CheckoutLogic` | customer | delivery-charge quote, place order (stock reservation), cancel |
| `OrderLogic` | customer, farmer, admin | order queries, farmer shop-order preparation and release, admin order ops |
| `PaymentLogic` | customer, admin | payment session (Stripe), webhook confirmation, `CustomerPayment/Confirm` (server-to-server session lookup when the customer returns — same idempotent `PaymentCompletion` as the webhook, so BR-21 holds), COD record, refunds (later) |
| `DispatchLogic` | worker, rider | rider matching, offers, accept/decline, expiry |
| `RiderLogic` | rider, admin | rider onboarding, shifts, live location, admin verification |
| `DeliveryLogic` | rider, customer | active delivery, pickup, confirm delivery (OTP), history, tracking |
| `WalletLogic` | farmer, rider, admin | balances, ledger, withdrawals, rider cash deposits, admin approvals |
| `ReviewLogic` | customer, admin | shop reviews (after delivery), moderation |
| `FavoriteLogic` | customer | favorite shops |
| `NotificationLogic` | all apps | list, unread count, mark read, publish (DB + SignalR) |
| `ContentLogic` | all apps | blog / farmer aid, daily market price, feedback |
| `DashboardLogic` | farmer, rider, admin | KPIs and charts |
| `SettingsLogic` | admin | platform settings, delivery-charge rules |
| `UserAdminLogic` | admin | user list, suspend/activate, role assignment (via Keycloak) |

## 6. Configuration (same shape as the reference service)

Database and Keycloak settings use **the same keys and formats as Communitrader Core**
(`ConnectionStrings:CoreDatabase` in Npgsql key/value format, a `Keycloak` section with the same property
names, a `Jwt` section for app-issued tokens). Only the values differ: this project has its own PostgreSQL
database (`OrganicOption_Dev`) and its own Keycloak realm (`organic-option-dev`), which may live on the same
PostgreSQL server and Keycloak server as the reference.

```jsonc
{
  "ConnectionStrings": {
    // Local server
    "CoreDatabase": "Host = localhost; Database = OrganicOption_Dev; Port = 5432; Username = organic_system; Password = <user-secrets>; Pooling = true; Maximum Pool Size = 20; Multiplexing = false; Connection Idle Lifetime = 10;"
  },
  "Keycloak": {
    "Authority": "http://localhost:8080/realms/organic-option-dev",
    "AdminUrl": "http://localhost:8080",
    "Realm": "organic-option-dev",
    "ClientId": "organic-option-api",
    "ClientSecret": "<user-secrets>",
    "AdminSecret": "<user-secrets>",
    "ApiBaseUrl": "https://localhost:5002",
    "AngularBaseUrl": "http://localhost:4201",
    "PostVerificationRedirectUrl": "http://localhost:4201/auth/login",
    "RequireHttpsMetadata": false,
    "ValidateAudience": false,
    "Audience": "organic-option-api"
  },
  "Jwt": { "Secret": "<user-secrets>", "Issuer": "organic-option-backend", "Audience": "organic-option-api" },
  "AppUrls": { "Customer": "http://localhost:4201", "Farmer": "http://localhost:4202", "Rider": "http://localhost:4203", "Admin": "http://localhost:4204" },
  "Cors": { "AllowedOrigins": [ "http://localhost:4201", "http://localhost:4202", "http://localhost:4203", "http://localhost:4204", "capacitor://localhost", "https://localhost" ], "AllowLocalhost": true },
  "FileStorage": { "Provider": "Local", "RootPath": "wwwroot/uploads", "PublicBaseUrl": "https://localhost:5002/uploads" },
  "Stripe": { "SecretKey": "<user-secrets>", "WebhookSecret": "<user-secrets>", "Currency": "bdt" },
  "BackgroundJobs": { "Enabled": false },
  "RateLimiting": { "Global": { "PermitLimit": 300, "WindowSeconds": 60 } }
}
```

JWT validation mirrors the reference `ConfigureAuthService`: `Authority = Keycloak:Authority`,
`ValidIssuers = [Keycloak:Authority, Jwt:Issuer]`, `NameClaimType = preferred_username`,
`RoleClaimType = roles`, `ClockSkew = 0`, `IS_TOKEN_EXPIRED: true` response header on expiry, SignalR token
from the `access_token` query string. Audience validation is off by default like the reference and can be
turned on with `Keycloak:ValidateAudience` (the realm export already adds the audience mapper).

Local development (owner decision): the local credentials live directly in `appsettings.json` (local PostgreSQL
`postgres` user, Keycloak placeholders until the client secret is issued). For shared environments use environment
variables (`ConnectionStrings__CoreDatabase`, `Keycloak__ClientSecret`, `Keycloak__MobileClientSecret`, `Keycloak__StaffClientSecret`, `Keycloak__AdminSecret`, `Stripe__SecretKey`,
`SslCommerz__StorePassword`). `Database:MigrateOnStartup=true` applies EF migrations when the API starts (dev only).

## 7. Microservices and gRPC? (ADR-14)

**Recommendation: not now — keep one Web API + one worker (modular monolith) for v1; revisit for v2.**

| Factor | Why a monolith fits v1 |
|---|---|
| Transactions | Place order = stock reservation + order + shop orders + cart in **one ACID transaction**; delivery confirmation = order + payment + three wallets. Split services would need sagas/outbox for every one of these. |
| Team & ops | One small team, no Kubernetes/Docker on the dev PC yet. Each service adds a database, deployment, monitoring and versioned contracts. |
| Load | City-scale marketplace; one API with PostgreSQL + PostGIS handles thousands of requests/min. The worker already scales separately. |
| Clients | The four Angular/Ionic apps talk HTTP/JSON (NSwag client); gRPC would only help internal service-to-service calls, which do not exist in a monolith. |

What keeps the door open for v2: features are separated by module (`<Feature>Logic`, own tables per schema),
cross-module work goes through services (`IDispatchService`, `IWalletLedger`, `INotificationService`,
`IRealtimePublisher`), and integrations sit behind interfaces. The first candidate to extract would be
**dispatch + realtime** (rider location pings, offers, SignalR) once rider traffic needs its own scaling, talking to the
core over gRPC with an outbox for events (tracker V2-001/V2-002).

## 8. Local development

```
# PostgreSQL 17 + PostGIS and Keycloak 26.4 (separate repo D:\Web Application\keycloak, port 8180) must be running
cd backend
dotnet user-secrets --project src/Api/OrganicOption.WebApi set "ConnectionStrings:CoreDatabase" "Host = localhost; Database = OrganicOption_Dev; Port = 5432; Username = organic_system; Password = <pwd>"
dotnet user-secrets --project src/Api/OrganicOption.WebApi set "Keycloak:ClientSecret" "<secret>"
dotnet user-secrets --project src/Api/OrganicOption.WebApi set "Keycloak:AdminSecret" "<secret>"
dotnet ef database update -p src/Infrastructure/OrganicOption.Infrastructure.Persistence -s src/Api/OrganicOption.WebApi
dotnet run --project src/Api/OrganicOption.WebApi      # https://localhost:5002/api (Swagger UI)
dotnet run --project src/Worker/OrganicOption.Worker
```

## 9. Architecture decisions

| ID | Decision | Why |
|---|---|---|
| ADR-01 | Mirror Communitrader's layers, naming and patterns | Same team, same conventions, reusable knowledge and skills |
| ADR-02 | In-house `DefaultMediator` instead of MediatR | No licence cost; identical API (`IRequest<T>`, nested `Handler`) |
| ADR-03 | `ICoreService.Context` facade, no repository/unit-of-work | Reference pattern; EF Core already is a unit of work |
| ADR-04 | Hand-written `BaseMapper<TSource,TDest>` mappers, auto-registered | Reference pattern; explicit, no reflection mapping surprises |
| ADR-05 | **Code-first EF Core migrations** (reference is database-first) | Greenfield PostgreSQL schema; migrations give reproducible environments. Every migration is also exported as idempotent SQL into `backend/database/` for review |
| ADR-06 | **Real HTTP status codes** for domain errors (reference returns 200 + error body) | New frontend, no legacy client to keep compatible; the error body shape (`ResponseMessage`) is kept so the shared Angular error handler works the same way |
| ADR-07 | System.Text.Json, camelCase; **enums CodePack-style**: snake_case strings in JSON and in the database (varchar + CHECK), option lists from the code catalogue (`[OptionSet]` + `[EnumLabel(en, bn)]`, `GET api/Lookup/Options`) — not Communitrader enum tables | One value everywhere (DB = JSON = TS), no lookup tables to keep in sync, labels in the caller's language |
| ADR-08 | Keycloak with backend-mediated login (password grant through the confidential API client) like the reference, plus standard JWT validation | One login UX for four apps and Capacitor, no browser redirects in mobile apps; Keycloak remains the identity source |
| ADR-09 | Separate worker for dispatch/expiry jobs with PostgreSQL advisory locks | API pods stay stateless; jobs are safe when several instances run |
| ADR-10 | Money `numeric(18,2)` in BDT; quantities `numeric(12,3)` | Kg/liter quantities are fractional; legacy used `int` |
| ADR-11 | **PostGIS** `geography(Point,4326)` (NetTopologySuite) for shops, riders, addresses, orders; GIST indexes; nearby/dispatch use `ST_DWithin` + `ST_Distance` in SQL. Delivery-charge distance keeps the legacy haversine for exact parity | Correct, index-backed geo queries; charges identical to the legacy app |
| ADR-12 | Double-entry-style wallet ledger instead of revenue counters on shop/rider rows | Auditable money flow; fixes legacy defects L6/L7 |
| ADR-13 | GUID primary keys (`gen_random_uuid()`), `UserProfile.Id` = Keycloak `sub` | Same as reference (`SystemUser.Id` = Keycloak user id) |
| ADR-14 | **Modular monolith now; microservices + gRPC only as a v2 option** | See §7 |
| ADR-15 | Worker = separate project with the CodePack `ScheduledJob` pattern (`PeriodicTimer` + `pg_try_advisory_lock` + scope per run); job logic lives in Application commands | Safe with several replicas; API pods stay stateless |
| ADR-16 | Integrations: S3 with the reference `AwsSettings` shape (key prefix per project/environment so a bucket can be shared), Mailpit local SMTP catcher in dev (MailKit; SendGrid later), Stripe **test mode** (cards), **SSLCommerz sandbox** (bKash/Nagad/Rocket), FCM HTTP v1 push (CodePack sender), Keycloak (official image, no theme) with the realm generated in the separate Keycloak repo (`D:Web Applicationkeycloak`); BDT only | Same infrastructure as the sister projects; nothing paid or real in development |
| ADR-18 | **PDF with SkiaSharp + HarfBuzz** (BE-136), not a PDF library: Bangla needs letter shaping; the free libraries without it break words, those with it need a paid licence above a turnover limit. `IPdfTableRenderer` in Common, drawing in Integrations/Reports; mixed Latin / Bangla text is shaped in separate runs |
| ADR-17 | **Realtime relay over PostgreSQL `LISTEN/NOTIFY`** (BE-100) instead of a Redis SignalR backplane: the worker's `PostgresRealtimePublisher` runs `pg_notify('organic_realtime', {userIds, event, payload})`; `PostgresRealtimeRelay` (hosted service in each API instance) listens on one dedicated connection (keep-alive, reconnect with back-off) and sends to the hub groups. `OrderStatusChanged` is published centrally after save by `OrderStatusRealtimeInterceptor` | No new server: PostgreSQL is already required and already holds the advisory locks. Works for several API instances too (each one forwards to its own clients). Limits accepted: payload ≤ 8000 bytes (events carry ids, clients refetch), events during a relay reconnect are lost (clients refetch on reconnect + polling fallback). With `ConnectionStrings:Redis` set, events go through Redis and PostgreSQL is the fallback (BE-103); not Microsoft's SignalR Redis package, because a worker event would then arrive once per API instance. Several instances also need sticky sessions or WebSockets only |
