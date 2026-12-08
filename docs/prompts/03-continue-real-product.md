# Prompt — continue the real product (after 2026-12-06)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It continues `02-real-product-all-apps.md` (parts A–J + owner requests RQ-01…08) from where the last session stopped.

```text
Continue turning Organic Option into a real product. The full brief is `docs/prompts/02-real-product-all-apps.md`
(parts A–J, rules, defaults) — read it first and follow its rules. This prompt says where we are and what is next.
Keep working without stopping: finish one item (backend + frontend + check + tracker), then start the next. If the
session runs low on room, stop at an item boundary, update the tracker and write the next prompt into
`docs/prompts/` (same style as this file).

Read first:
1. `CLAUDE.md` (both repositories), skills `.claude/skills/organic-option-backend` and
   `.claude/skills/organic-option-frontend` (Skill tool).
2. `docs/TASK_TRACKER.md` — status snapshot at the top; newest rows: BE-114…BE-120, FE-032…FE-039 (+ FE-038a),
   RQ-01…RQ-09.
3. `docs/04-business-logic/00-shared-rules.md` — BR-02 / BR-02a (cancel requests), BR-37 (shop acceptance),
   BR-38 (bag fit), BR-44 (draft: returns and complaints), BR-45 (rider cancel), BR-46 (draft: request order).

Owner rules (unchanged):
- No subagents. Never git commit or push; never a Co-Authored-By / Claude line. List the changed files at the end.
- No deployment files. Never edit `projects/api-services` (a Debug build of the WebApi regenerates it).
- Tracker in the same change: ✅ only when built AND run against the live stack, 🧪 when written but not run.
- en + bn for every text, BDT only. Phone first (390), then 1366 and 1920; look at the screenshots.
- No new unit / integration tests for now (owner, 2026-12-06) — verify by running the live stack (scratch Python
  scripts against the API, Playwright `channel: 'chrome'` for screens). Existing tests must still pass.
- Stop the API + worker before a backend build (they lock the DLLs); restart with
  `scripts/start-all.ps1 -SkipFrontend -Hidden` (the API migrates on start). New migrations: export only the new
  one as idempotent SQL (`dotnet ef migrations script <PreviousMigration> --idempotent … -o database/migrations/NNN_x.sql`).

Where we are (done in the last session, see the tracker for details):
- Standard order flow: shop accepts / rejects in time (BR-37, worker expiry), then rider dispatch by bag fit and
  distance (BR-38). Farmer orders board F11/F12 built.
- Notifications rendered in the reader's language; toasts small, bottom-right, translated, closable, compact.
- Favourite products and shops (customer). Animated login / register farm scene (full-page background).
- Cancel requests BR-02a (BE-118 ✅ live; FE-038 🧪 — screens built, not clicked through).
- Owner rule: after a rider accepts, only the rider can cancel (accident / wrong product / items lost — BR-45);
  BE-119 + FE-038a written and compiled, NOT run yet. Rider cancel screen belongs to the rider slices (part I).

Next, in this order:
0. Paused work to resume FIRST (owner paused 2026-12-06; everything compiles, migrations 010–012 are applied):
   - BE-119 (customer cannot cancel after a rider accepts; rider cancel BR-45) — written, never run.
   - BE-120 complaints & returns BR-44 — backend done (entities, `ComplaintFeatures.cs`, `CustomerComplaint` /
     `FarmerComplaint` / `AdminComplaint` endpoints, wallet settlement, suspension), never run, **no UI**.
     Build the UI: customer order detail "Report a problem" (shop part, items + quantities, reason, note, return
     only when every item `isReturnable`, then upload 1–5 photos), "My complaints" list + detail; farmer
     "Complaints & returns" tab on the orders board (accept / dispute with note, confirm returned goods). Admin
     decision UI comes with part J (use the API in the live check). Then run the whole flow live (decide → wallet
     rows: customer refund, farmer fine / refund / return charge, suspension after 3 fines) and mark ✅.
   - Part F (account) backend was about to start: nothing written yet.
1. Close the loose ends of the last session:
   - FE-038: click the customer "Request cancellation" and the farmer Approve / Decline through in the browser
     (390 + 1366, en + bn); fix what you find.
   - BE-119 / FE-038a (written, never run — the owner asked for code only): run the stack and check BR-02a +
     BR-45 live — cancel request withdraws the rider offer and pauses dispatch; decline → a rider is found; after a
     rider accepted the customer's cancel / request is refused and the order page says so; rider `RiderDelivery/Cancel`
     with `accident` before pickup (rider offline, order back to placed, re-dispatch), `wrong_product` (only before
     pickup), `items_lost` (only after pickup) → delivery failed; expiry job (backdate `OrderCancelRequests.RequestedAt`
     in psql). Fix what fails, then mark ✅.
   - `backend/tests/e2e/e2e_flow.py` and `e2e_scenarios.py` dispatch without the BR-37 accept step — add
     `FarmerOrder/Accept/{shopOrderId}` where an order is placed, then run both green.
2. Part E — returns and complaints (RQ-07, rule draft BR-44) — BACKEND DONE (BE-120), see step 0; the notes below
   are the rules it follows. Owner decision: perishables ("kacha mal": vegetables,
   fruit, fish, meat, milk, eggs) are NOT returnable — returning them only makes waste. Defaults unless the owner
   says otherwise (write them into BR-44 and list them in the report):
   - Returnability per category: admin setting (`Category.IsReturnable`), all fresh categories false.
   - Window: complaint / return request up to 24 h after delivery (platform setting).
   - Perishable → **complaint**: reason (snake_case enum with en/bn labels: damaged, rotten / not fresh, wrong item,
     missing item, short weight, other), note, 1–5 photos (`IFileStorage`, `FileRules.EnsureImage`), per item and
     quantity. Shop answers (accept / dispute with a note) within a time limit; admin decides: refund full /
     partial (wallet credit through `IWalletLedger`; card → refund_pending for the gateway, BE-094) and an action on
     the shop: none, warning, fine (amount, deducted from the farmer wallet through the ledger), suspension after N
     fines (setting).
   - Returnable goods → **return**: same request; when approved a rider pickup task (reuse delivery / dispatch with a
     `return` kind) brings the goods back to the shop; the return delivery charge is deducted from the farmer when
     the shop is at fault (wrong / damaged / bad item), otherwise from the customer's refund.
   - Notifications (en/bn) for every step; customer order page "Report a problem" on delivered orders, my
     complaints list; farmer "Complaints & returns" tab on the orders board; admin decisions via API now (admin UI in
     part J). Migration + SQL export, `03-database-design.md`, tracker rows.
3. Part E — reviews C12 check (delivered items + shop; product reviews if missing).
4. Part F — account: OTP login (e-mail), password reset by link or OTP, profile C16 (name, phone, photo, language,
   addresses with map pin, change password), notification settings, delete-account request.
4a. RQ-09 — request order (owner 2026-12-08; rule draft BR-46, screen C20, tracker rows RQ-09a…j, open decisions
   OD-7…OD-10 — use the defaults listed there unless the owner answered). Customer writes name / quantity / unit /
   expected price without picking products or using the cart; API estimates the delivery charge with the existing
   `DeliveryChargeCalculator` (range when no shop is chosen); nearby shops quote; accepting a quote creates a normal
   order (shop already accepted, then payment + dispatch). Order: estimate endpoint + C20 form first (usable alone),
   then entities/migration 013, create/quote/accept, worker expiry, farmer "Requests" tab, live check script.
5. Part G — AI help center C17 (defaults in the 02 prompt; disabled mode must work without keys).
6. Parts H (farmer F0–F19), I (rider R0–R16), J (admin A1–A22, money and control screens first — include the
   admin answer for cancel requests and the complaint / return decisions).
7. Part A — real demo data (photos with a licence, reviews, delivered orders), then RQ-01…RQ-06 and RQ-08.

Report at the end of each item: what was built, what was verified (how), what was not, changed files in both
repositories.
```
