# Prompt — continue after the admin pages (after 2026-12-23)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It continues `05-continue-owner-list.md`.

```text
Continue turning Organic Option into a real product. Rules and defaults: `docs/prompts/02-real-product-all-apps.md` and
the "Owner rules" and "Local stack" parts of `docs/prompts/05-continue-owner-list.md` (all still valid; the one-agent
exception of 2026-12-23 is over: no subagents). Read `CLAUDE.md`, both skills, and in `docs/TASK_TRACKER.md` the status
snapshot, the OI table and rows BE-127…BE-133, FE-041…FE-067. Business rules up to BR-81.

One item at a time: backend + frontend + live check + tracker. Never commit. List the changed files at the end.

Next, in this order:
1. BE-133, what is left: blog (branch in the detail, filters, cover upload, two languages), feedback search and Bangla
   reply, shop search, new-admin e-mail text. Automatic Stripe refunds only after the owner agrees.
2. Live checks still open: the paid page and a declined card (FE-026; the owner can pay once by hand with a Stripe test
   card), Buy now, a real product block seen by the farmer, and the "Not checked" parts of FE-041e…o.
3. (done 2026-12-23, FE-068: first download under budget)
4. OI-10 demo data: 10 shops in 5 areas, openly licensed photos with source + licence recorded
   (`tests/e2e/seed_demo_shops.py`).
5. OI-07: FCM keys + device registration (needs the owner's Firebase project), background location for the rider build.
6. BE-127…BE-130.
7. RQ features by priority: RQ-09, RQ-10, RQ-12, RQ-04 / RQ-03, RQ-07, RQ-05, RQ-02, RQ-01, RQ-06, RQ-08 / 08a / 11.

Owner decisions and actions: legal texts need a review (OI-02); set `farmerAppUrl` and `riderAppUrl` in the customer
app's `env.json` before launch, otherwise the join page shows no app link; OPS-004 secret rotation.

Good to know:
- Do not log in to the same account twice at the same moment: Keycloak locks it for a short time and the API says 401.
- A production build downloads Google Fonts; "Inlining of fonts failed" is a network problem, run it again.
- `api-services` and the i18n JSON files are changed by scripts: read, change and write them in one step.

Test data left (local database): accounts, shops and products with the stamps 1797977439, 1797979532 (Track…) and
1797979538 (QAOps…); `trackcustomer.1797979532` also has a pending rider profile; order OO-261222-000136 may still be
on delivery, -000134 may wait for a rider, -000138 has a made-up payment id; suspended admin
`qa-admin-1797978751418@…`; one review on TrackFarmA 1797977439; two "Guest Test" messages; rider deposit "UITEST50"
pending. `be*.<stamp>` accounts near 21.05, 92.25 with marked
refunds and order -000147 (active); shops "CustFarmA / CustFarmB 1797981282" (visible to customers); orders
OO-261208-000111, OO-261222-000114 and -000117 have a stopped rider search and wait for an admin. Older refunds waiting: OO-261204-000052, -000053, -000055 (seeded customer).
```
