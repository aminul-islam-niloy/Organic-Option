# Backend review checklist

## Contract
- [ ] Routes/verbs/models unchanged unless intended; new endpoints follow `<Audience><Resource>/<Action>`.
- [ ] Enums on the wire are snake_case; new selectable enums have `[OptionSet]` + `[EnumLabel(en, bn)]`.
- [ ] Errors use the domain exceptions (correct status), messages are user-readable.

## Security
- [ ] Class-level role attribute; `[AllowAnonymous]` only per action and only where intended.
- [ ] Ownership derived from `CurrentUserId`; admin-only actions under `[AuthorizeAdmin]`/`[AuthorizeSuperAdmin]`.
- [ ] Anonymous endpoints that send e-mail or authenticate have a rate-limit policy.
- [ ] No secrets in appsettings; no tokens/passwords logged.

## Business rules
- [ ] Order status via `IOrderWorkflow` (history written); cancellation restores stock.
- [ ] Wallet changes via `IWalletLedger.Post`; withdrawals only from `Balance`, never `CashInHand`.
- [ ] Stock changes add `StockMovement`; concurrency conflicts become 409.
- [ ] Notifications queued before save, dispatched after save; texts exist in en and bn.
- [ ] Rule codes (BR-xx) referenced in comments where the rule lives.

## Data
- [ ] SQL-side filtering/paging with deterministic order; `AsNoTracking` reads; no N+1.
- [ ] PostGIS used for radius/nearest; geography points created with `GeoPoints.Create(lat, lon)`.
- [ ] New unique indexes on soft-deleted tables are partial; same-column indexes are named.
- [ ] Migration + idempotent SQL + `docs/03-database-design.md` updated together.

## Worker
- [ ] Logic in an Application command; job has a unique lock name; idempotent; batch-limited.
