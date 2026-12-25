# Prompt — finish the last open tasks (state of 2026-12-25, after hubs, push and bKash)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It replaces `08-continue-after-flash-sale.md`.

```text
Finish the pending tasks of Organic Option one by one: build, test live, then update `docs/TASK_TRACKER.md`. Read
`CLAUDE.md` and both skills, then run `python scripts/tracker_status.py`. Business rules go up to BR-97, migrations up to
030 (applied locally). New development: no real users or data, migrations may be applied directly.

Subagents: allowed in this session, at most two at once, only for writing code and type checks (no servers, no browser).

RULES THAT STAY
- Never commit, push, stash or reset. All work is uncommitted in three repositories: Organic-Option,
  organic-option-web-apps, keycloak. List the changed files at the end. No Claude attribution anywhere.
- No Android build now (computer has too little memory). Admin is web only, no phone view.
- The bKash number is only in the admin settings (database): never in code, tests, documents or screenshots.
- `secure/` stays git-ignored; never copy or print the Firebase key.
- 8 GB RAM: one heavy thing at a time, one Angular dev server at a time. ✅ in the tracker only for what was run live.

STATE: 286 rows, 272 done, 98 % built, 96 % checked live. Monitor: http://localhost:4300 (`scripts/status_monitor.py`).
Finished, do not repeat: hubs backend (BR-96), several orders on one way backend (BR-97), web push through Firebase in the
background (BE-093), manual bKash (BE-142, FE-075), sign-in times (BE-143), encrypted payout numbers (SEC-002), admin user
functions (BE-085), mails (BE-092), integration tests (BE-096).
Last test runs: 231 unit, 35 + 5 integration (with Redis), `e2e_hubs.py` 45, `e2e_accounts.py users` 32 (one open point =
BE-141 no. 1), `e2e_admin_ops.py mails` 19 of 20 (the one miss was a mistake in the test; it is corrected, not run again).

CONTINUE HERE FIRST, in this order
1. FE-076 rider app, phone size: go online, two hub orders, take one along, "I took the goods" for BOTH orders (the
   switcher changes its order after the first one), deliver both. Look at the last three fixes: white title "You are
   online", step "To the hub", readable "Give up delivery" button.
2. FE-076 customer app, phone size, en + bn: hub text on `/orders/:id` (on the way to the hub, at the hub since), pin of
   the hub on the map, one pin for two shops with the same hub, hint "the rider carries more orders". Then RQ-01 and
   FE-076 are ✅.
3. After the last frontend changes nothing was run except the type check of the rider app: `npx ngc -p
   projects/<app>-app/tsconfig.app.json --noEmit --rootDir .` for customer, farmer, admin; `npm test` (new case for the pipe
   `timeOfDay`); `npm run build:all`. Changed in the shared code: `IdentityService.validAccessToken()` for the live
   connection, admin forms scroll to the first field with a mistake (`shared/control/forms.ts`).
4. OI-07 phone feel for customer, farmer and rider: go through all pages at 390 px; look for unreadable text (a dark heading
   on green was found), touch targets under 40 px, inputs under 16 px, text cut off, missing sheets or toasts.
5. BE-060 / FE-026: one card payment, the paid page and a declined card with the Stripe test cards (keys are in the user
   secrets of the WebApi; the payment completes through CustomerPayment/Confirm without the Stripe CLI).
6. BE-103: run the worker once with Redis. FE-031 parent row: close it when FE-076 is done.
7. BE-094 gateway refunds: stay manual for now (admin sends the money back and writes the reference); leave it open.
8. Final pass: `dotnet test` (unit + integration), all e2e scripts one after the other with ~60 s between them, then
   `hide_test_shops.py`. Backend changes since the last full pass: hubs, several orders, background push with retries,
   request log outside the error handler, FAQ text.
9. `CLAUDE.md`: add sync_realm.py (keycloak), status_monitor.py, Firebase web push, seed_demo_shops needs Pillow. Update the
   percent table in the tracker. Leave all local servers running at the end.

CLEAN-UP of test data (local database)
- Settings back to 0: Reward.InviterBonus (50), Reward.FriendBonus (30), Reward.StampBonus (40); they were set for tests.
- Hub "Ui Hub 1798139159" is active and belongs to the shop "UiFarm 1798139159": needed for steps 1 and 2, then switch it off.
- 8 old orders are not finished; 4 old test riders are still on shift.

WAITING FOR THE OWNER (nothing blocks the work)
- Before launch: commission and rider share, bonus amounts, legal texts, support phone / e-mail / hours, web addresses of the
  four apps, new passwords and keys after the tests (OPS-004).
- Later: bKash merchant number, SSLCommerz keys (BE-063), names and addresses of the real hubs, iPhone file
  `GoogleService-Info.plist`, Google Analytics yes / no (now off), own Web Push certificate (optional).
- BE-141 no. 1: may a suspended person read "your account is suspended" at sign-in? Now it says "wrong e-mail or password".
- A mail "your account is active again" is sent now; say so if you do not want it.

GOOD TO KNOW
- Running now: API + worker, rider dev server 4203, Keycloak, SeaweedFS, Mailpit, monitor 4300. Off: customer 4201,
  farmer 4202, admin 4204, road router (OSRM). Start all: `scripts/start-all.ps1 -Hidden`.
- Before a backend build stop only API + worker by process id. Integration tests beside a running API: add
  `--artifacts-path <temp folder>`.
- Never sign in to one account twice at the same moment; 429 on Register = wait 60 s. Do not cut an e2e script off with a
  short time limit: its clean-up is then skipped.
- Browser push tests: Chrome with a window (not headless), permission granted in every start, and the app closed while
  waiting. With the app open there is no system message, on purpose. Google can take 5 to 10 s here.
- `oo-sheet` is moved to <body>: browser tests look for `[role="dialog"]`.
- Helpers of the last session, if the folder still exists:
  `C:\Users\aminul\AppData\Local\Temp\claude\s\824863283692\scratchpad` — `q.sh` (SQL), `restart.ps1` (build and restart API +
  worker), `heavy.sh` (one heavy command at a time), `tr.py` (tracker rows), `web\act.py` (orders by API: hub, plain, athub,
  cancel, cancelall, endshift), `web\r3.mjs` (rider check for step 1), `web\lib.mjs`, `web\ui.json` (test accounts),
  `it-artifacts` (build folder of the integration tests).
```
