# Prompt — continue the owner's list (after 2026-12-22)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It continues `04-continue-farmer-rider-admin.md`. The 2026-12-22 session ended on the owner's request (usage limit).
In it, five agents (allowed by the owner for that session only) built most of the rider app, the admin money /
orders / catalog / products screens, the farmer wallet + reports, the customer home and the password eye. All agents
were stopped and their reports merged into the tracker.

```text
Continue turning Organic Option into a real product. The full brief is `docs/prompts/02-real-product-all-apps.md`
(parts A–J, rules, defaults) — read it first and follow its rules. The owner's newest instructions are the table
"Owner instructions 2026-12-22 — priority list" (OI-01…OI-18) at the top of `docs/TASK_TRACKER.md`: work through the
list below by priority, one item at a time (backend + frontend + live check + tracker), and keep the OI Status / Notes
current (started → 🔄, written → 🧪, run live → ✅). If the session runs low, stop at an item boundary, update the
tracker (also re-score the status snapshot, same method) and write the next prompt into `docs/prompts/` (same style).

Where we are (measured 2026-12-22, method in the tracker's status snapshot — screens sized 1/2/3 and scored for
built / checked live; backend = BE rows of the launch scope):

| Area | Built | Checked live | Main open items |
|---|---|---|---|
| Foundation + local stack + road router | ~95 % | ~95 % | OPS-004 secret rotation (owner), SEC-002 |
| Backend API + worker | 92 % | 78 % | BE-127…BE-131 gaps; SSLCommerz / FCM / auth e-mails not run live |
| Customer app | 82 % | 75 % | road-tracking map, help centre, news hub, become seller / rider, banner, notice on product / cart |
| Farmer app | 81 % | 76 % | insights (OI-06), reminder UI, farmer aid hub, reviews, help |
| Rider app | 83 % | 76 % | road route on the map, background location, tips hub, profile / help |
| Admin app | 60 % | 56 % | users, admins, shops, riders live, dispatch page, payments, content, feedback, settings, audit |
| Planned new features (RQ) | 7 % | 4 % | request order, coupons, flash sale, delivery-charge changes, … |
| **Whole product to launch** | **~76 %** | **~69 %** | |

Read first:
1. `CLAUDE.md` (both repositories), skills `.claude/skills/organic-option-backend` and
   `.claude/skills/organic-option-frontend` (Skill tool).
2. `docs/TASK_TRACKER.md` — status snapshot, OI table, newest rows BE-125…BE-131, FE-021a…c, FE-031a…i,
   FE-041a…q, FE-047…FE-060.
3. `docs/04-business-logic/00-shared-rules.md` — BR-75 (pages / FAQ), BR-76 (shop notice), BR-77 (moderation),
   BR-78 (live tracking), BR-79 (farmer aid / tips / news), BR-80 (reminders, mute groups); the screen lists in
   `01-customer-app.md` … `04-admin-app.md`.

Owner rules (unchanged):
- No subagents (the 2026-12-22 exception is over). Never git commit or push; never a Co-Authored-By / Claude line.
  List changed files at the end.
- No deployment files. Never edit `projects/api-services` (a Debug build of the WebApi regenerates it).
- Tracker in the same change: ✅ only when built AND run against the live stack, 🧪 when written but not run.
- en + bn for every text, BDT only. Check phone (390) and desktop (1366); look at the screenshots.
- No new unit tests (owner) — verify live: Python scripts against the API, Playwright `channel: 'chrome'`.
- Stop only the API + worker before a backend build (by process id — never `scripts/stop-all.ps1`, it also stops the
  Angular dev servers); restart with `scripts/start-all.ps1 -SkipFrontend -Hidden`.
- Owner UI style: `oo-icon-tabs` with counts, `oo-empty-state art=…`, `oo-sheet` (desktop modal / phone bottom
  sheet), one page + sheets.
- No AI / ML model for insights (owner): statistics on our own data only.
- New development: there is no old site and no data to migrate (owner) — `legacy/` is a feature reference only.
- Reading `value()` of a failed Angular resource throws: use `valueOf(resource)` (application-core, FE-027) or
  `hasValue()`; shared reference data retries (FE-059).

Local stack: `scripts/start-all.ps1` (API https://localhost:5002, apps 4201–4204, Keycloak :8180, Mailpit :8025,
SeaweedFS :8333). Road router (BR-78): `cd infra/routing; docker compose up -d` (OSRM on :5005; the Bangladesh graph
is already built in `infra/routing/data`, ~1.3 GB, gitignored; rebuild with `prepare.ps1`). Without it the API draws
straight lines (`isApproximate: true`). Live scripts: `backend/tests/e2e/*.py "D:/Web Application/keycloak/.env"`
(`e2e_tracking_reminders.py` passed 37/37 with OSRM on 2026-12-22).

Next, in this order:
1. OI-11 live tracking on the road (P1).
   - Customer order page (`customer-app/src/app/features/orders/components/order-track-map.component.ts`,
     `services/order-detail.facade.ts`): draw `track.route` — passed part up to `passedIndex` + the snapped point in a
     strong colour, the rest lighter; `approachRoute` (rider → first shop); `detourRoute` when `isOffRoute`; numbered
     shop pins in `orderedShopIds` order; the rider marker glides between `RiderLocation` events (project each new
     position onto the active leg — same maths as `RouteMath.Project`); ETA from `etaMinutes` / `etaAt`; "almost
     there" inside `nearbyMeters`; refetch `CustomerOrder/Track` every 30 s and on `OrderStatusChanged`.
   - Rider delivery page (FE-031i; `rider-app/src/app/features/delivery/components/delivery-map.component.ts` already
     takes a `route` input): `RiderDelivery/Route?latitude&longitude`, stops list with arrival minutes and call
     buttons, re-route when two GPS fixes in a row are more than `rerouteMeters` from the drawn line.
   - Live check: the tracking script first, then Playwright on both apps with OSRM running (phone + desktop, en + bn).
2. OI-05 farmer reminders UI (P1): settings sheet on the More page (mute toggles from `Profile/NotificationSettings`,
   reminder hours with presets 6 / 12 / 24 / 48 / 72 and "default"; save `Profile/SaveNotificationSettings`), the same
   sheet (money group only) in the rider and customer apps; dashboard card "Selling time ends soon" (`expiringSoon`);
   products page opens the sheet from `/products?id=` (notification links), `blockReason` + "View" on blocked cards,
   colour dot (FE-058).
3. Live passes for written-but-unchecked frontend (🧪): FE-049 shop page with real shops (phone, bn, notice card),
   FE-055 load more by scrolling (notifications 35 items, farmer orders / products), FE-056 photo upload after save
   (create a product with 3 photos, remove one, retry path), FE-058 colour saved, FE-031g rider profile, FE-024 / FE-026
   product page and payment return, FE-041e dispatch (after its page exists).
4. Customer P1 (OI-02, OI-03, OI-08): FE-051 heads-up notification banner (skip when `muted`), FE-052 shop notice on
   the product page + cart / checkout groups + colour chip, FE-053 shared Ionic help centre (FAQ by topic, search,
   contact form for guests + users) + page viewer (terms / privacy / refund / about) in all three Ionic apps — this
   also closes the help part of C17, F19 and R16.
5. Admin (OI-17): FE-041e dispatch page + routes + `admin.dispatch` i18n with riders live (A7, A11), FE-041f payments
   (A13), FE-041k settings (A21; switches for `Catalog.ProductColorEnabled`, reminder hours, banned terms, delivery
   charge rules), FE-041l shops (A5, `?shop=` from the products page), FE-041m users + admins (A2, A3), FE-041n content
   (A17: blog with branch, pages, FAQ, input prices), FE-041o feedback (A20), audit (A22).
6. OI-16 hubs in the apps (backend ready, BE-125): customer news & offers (C15), farmer aid with input prices (F17),
   rider tips (R14); C18 "become a seller / rider" links; farmer reviews F16.
7. OI-06 farmer insights (backend + farmer `/reports` tabs): daily / weekly / monthly series, ABC (Pareto) best
   sellers, products at risk (expiry × stock × sell rate), Holt-Winters (weekly season) forecast with suggestions, shop
   score, sales by area (customer district / area) — charts in the existing reports page; refresh via SignalR events.
8. OI-10 demo data: 10 shops in 5 areas with openly licensed photos (source + licence recorded) uploaded through the
   API; extend `tests/e2e/seed_demo_shops.py`. OI-07: FCM keys + device registration in the Ionic apps, phone-view
   polish pass (rider background location FE-031h when the native build starts).
9. Backend gaps BE-127…BE-131 and FE-060, then the RQ features by priority: RQ-09 request order (RQ-09b…j), RQ-10
   coupons, RQ-12 flash sale, RQ-04 / RQ-03 delivery charge, RQ-07 returns, RQ-05 commission, RQ-02 pre-order,
   RQ-01 hubs, RQ-06 featured shops, RQ-08 / RQ-08a / RQ-11.

Test data left by 2026-12-22 runs: rider deposit "UITEST50" (৳50, pending — reject in admin), admin-ops orders
OO-261222-000114 / -000117 (placed, Sylhet), QA shop "QA Rajshahi Farm 1797952669" (products moderated), Khulna
"TrackFarm …" shops / riders / orders from the tracking script (the script cancels its own leftovers).
```
