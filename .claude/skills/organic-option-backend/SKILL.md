---
name: organic-option-backend
description: Architecture, auth, data-access and coding standards for the Organic Option backend (.NET 10 Web API + worker, clean architecture with Communitrader patterns, in-house mediator, EF Core on PostgreSQL + PostGIS, Keycloak, CodePack-style enums/worker/push). Use whenever adding, fixing, reviewing or refactoring backend code — controllers, commands/queries, entities, EF configurations and migrations, wallet/dispatch/order rules, worker jobs, integrations (Keycloak, Stripe, S3, SMTP, FCM) — or when updating the task tracker for backend work.
---

# Organic Option backend — standards

Read first: `docs/01-backend-architecture.md` (layers, ADRs), `docs/03-database-design.md`,
`docs/04-business-logic/00-shared-rules.md` (rule codes BR-xx), `docs/TASK_TRACKER.md`.

## Hard rules

- No subagents, no `git commit`/push (owner rule). Leave changes uncommitted and report them.
- Keep the dependency rule: Domain ← Common ← Application; Infrastructure implements Common contracts; WebApi/Worker
  only compose. Application never references Infrastructure types.
- Controllers are thin: `public async Task<ActionResult<T>> X(..., CancellationToken ct) => Ok(await Mediator.Send(..., ct));`
  Never `.Result`/`.Wait()`. Route = `api/[controller]/[action]`; controller name = `<Audience><Resource>`
  (`Public`, `Customer`, `Farmer`, `Rider`, `Admin`, or shared). Role attribute on the class
  (`[AuthorizeCustomer]` …); `[AllowAnonymous]` only per action.
- Business logic in a command/query class implementing `IRequest<T>` with a nested `public class Handler`. Validators
  (`AbstractValidator<TCommand>`) are auto-run by the mediator. Feature folder: `ApplicationLogic/<Feature>Logic/`.
  Small related requests may share one file per feature (current convention).
- Ownership comes from `ICoreService.CurrentUserId` (Keycloak `sub`) — never from the request body. Use the helpers
  `GetActiveProfileAsync`, `GetMyShopAsync`, `GetMyRiderAsync`.
- Domain errors: throw `NotFoundException` (404), `BadRequestException` (400), `ValidationException` (422),
  `ConflictException` (409), `ForbiddenException` (403), `UnAuthorizedException` (401). Real HTTP status codes
  (ADR-06); body is `ResponseMessage<string>`.
- Money only through `IWalletLedger.Post` (never edit `Wallet.Balance`/`CashInHand` directly). Order status only
  through `IOrderWorkflow.ChangeStatus/CancelAsync` (writes history). Notifications through `INotificationService`
  (`QueueAsync` before `SaveChangesAsync`, `DispatchPendingAsync` after).
- Stock changes always add a `StockMovement`; checkout relies on `Product.RowVersion` (xmin) — catch
  `DbUpdateConcurrencyException` → `ConflictException`.

## Data access

- Async EF with `cancellationToken`; `AsNoTracking()` + `Select` projection for reads; page in SQL with
  `ToPagedResultAsync` after a deterministic `OrderBy(...).ThenBy(x => x.Id)`.
- No per-item queries in loops; batch with `Contains`. `AsSplitQuery()` for multi-collection projections.
- Time: `DateTimeOffset.UtcNow`, range comparisons. Money `numeric(18,2)`, quantities `numeric(12,3)`.
- Geo: PostGIS geography points via `GeoPoints.Create(lat, lon)` (X = lon, Y = lat); filter with
  `Location.IsWithinDistance(point, meters)`, sort with `.Distance(point)` (metres). **Never use `.X`/`.Y` inside an EF
  query** (translates to ST_X/ST_Y(geography), which does not exist) — use `GeoSql.Latitude(p)` / `GeoSql.Longitude(p)`. Delivery charge keeps haversine
  (`GeoDistance`) for legacy parity.
- Text search: `EF.Functions.ILike(x.Name, $"%{term}%")` (trigram indexes exist on product/shop names and order
  no/phone/recipient). Never OR an ILIKE across a join (no index can serve it): resolve the joined side to ids first.
- High-traffic public lists: count with the capped `ToPagedResultAsync(ordered, unorderedForCount, request, cap, ct)`.
- Public, user-independent GETs can use `[OutputCache(PolicyName = ResponsePerformance.X)]`; add the entity to
  `PublicCacheInvalidationInterceptor` so admin changes evict it.
- Personal identifiers (NID, licence, …): mark the property `[Encrypted]` (AES-GCM converter). Only for values that are
  never filtered/sorted/unique. Never log them.
- Soft delete: `Remove()` on an `ISoftDelete` entity becomes an update; global filters hide deleted rows; use
  `IgnoreQueryFilters()` only on purpose. Unique indexes must be partial `WHERE "IsDeleted" = false`.
- Bulk changes that bypass audit: `ExecuteUpdateAsync` / `ExecuteDeleteAsync`.

## Enums and option lists (CodePack style)

- C# enum in `Domain/Enums/Enums.cs`; mark selectable ones `[OptionSet]` and every member `[EnumLabel("en", "bn")]`.
- Stored as snake_case `varchar` with an auto-generated CHECK constraint (`EnumConventions`); JSON uses the same
  snake_case (`JsonStringEnumConverter(SnakeCaseLower)`). `[Flags]` enums stay integer bitmasks.
- Never reorder/rename members casually: a rename changes stored data → add a migration that updates rows and the
  CHECK constraint. Clients get labels from `GET api/Lookup/Options?names=order_status,...`.

## Schema changes

1. Change the entity + its `IEntityTypeConfiguration` (table name/schema, lengths, FKs, indexes with names when the
   column already has another index — EF merges same-column indexes otherwise).
2. `dotnet ef migrations add <Name> ...` (commands in `CLAUDE.md`), review the migration, export idempotent SQL to
   `backend/database/migrations/NNN_<name>.sql`.
3. Update `docs/03-database-design.md`.

## Worker jobs (CodePack pattern)

- Add the logic as an Application command (e.g. `JobLogic/…Command`), then a job in
  `Worker/Jobs/Jobs.cs` deriving `ScheduledJob` with a unique `Name` (advisory-lock key, `area.job_name`) and
  `Interval`; register in `WorkerJobs.AddWorkerJobs`. Jobs must be idempotent and batch-limited.
- The worker has no SignalR hub (`NullRealtimePublisher`); push still works through FCM.

## Integrations

- Keycloak: `IIdentityProvider` (password/refresh grants with `organic-option-api`, admin API with `backend-admin`).
  Locale and phone are user attributes; realm changes go into the separate Keycloak repo (`D:\Web Application\keycloak\realm\build_realm.py`), then regenerate and keep role/claim/client names in sync with the API.
- Stripe test mode only in development; the webhook is the only place that marks orders paid.
- Files: `IFileStorage` (S3-compatible via `AwsSettings` — SeaweedFS locally at :8333 — or Local; keys under
  `FolderName` prefix). Validate images with `FileRules.EnsureImage` (≤ 10 MB, magic bytes).
- E-mail: `IEmailSender` (SMTP, Mailtrap sandbox in dev). Push: `IPushSender` (FCM HTTP v1) via `INotificationService`.
- Add notification texts for new `NotificationType`s in `NotificationTexts` (en + bn).

## API client (NSwag)

A Debug build of `OrganicOption.WebApi` runs `nswag.json`: it rewrites `backend/openapi/v1.json` and
`../organic-option-web-apps/projects/api-services/organic-api-service.ts` (separate frontend repository) (one `{Controller}Service` per controller, token
`ORGANIC_API_BASE_URL`). After changing a model, command or endpoint, build in Debug and check the diff of both files;
renamed/removed properties are breaking for the apps. Skip generation with `-p:NSwag=false`.

## Before you finish

Follow `references/verification.md` and check `references/review-checklist.md`. Update `docs/TASK_TRACKER.md`
(🧪 until verified against a live stack). Report what was built, what was verified, and what was not.
