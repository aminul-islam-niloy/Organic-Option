# Prompt — what is left before the launch (state of 2026-12-25, 14:30)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It replaces `11-finish-offline-and-checks.md`.

```text
Go on with Organic Option. Everything planned for the web version is built and was checked live; 328 of 335 tracker rows are done. Read
`CLAUDE.md`, both skills and `docs/09-owner-answers.md`, then run `python scripts/tracker_status.py`. Do what is under "LEFT", then new
wishes of the owner. Build, test live and look at new things in Chrome, and update `docs/TASK_TRACKER.md` in the same change.
Business rules in use: up to BR-109. Migrations go up to 037 (applied locally); the next one is 038. New development: no real users or
data, migrations may be applied directly.

RULES THAT STAY
- Never commit, push, stash or reset. List the changed files at the end. No Claude attribution anywhere.
- Subagents: `CLAUDE.md` says none. Use them only if the owner says so in the new session.
- Schedule nothing. When the usage limit ends the work, do not go on by yourself in a new 5-hour window.
- No Android build now (computer has too little memory). Admin is web only, no phone view. Deployment files only when asked.
- The bKash number is only in the admin settings (database): never in code, tests, documents or screenshots. (The old page in `legacy/`
  has a phone number in its header since long before; leave `legacy/` as it is.)
- `secure/` stays git-ignored; never copy or print the Firebase key. Do not print passwords from `LOCAL_LOGINS.md` or the appsettings.
- ✅ in the tracker only for what was run live.

FIRST: STATE OF THE COMPUTER (8 GB RAM)
- The owner had all local servers stopped on 2026-12-25 (API, worker, four apps, status page) and starts them again. Docker was already off,
  so Keycloak (sign-in), pictures, test mail and road routes are down too. Ask before you start anything if the owner has not done it.
- On that day the memory ran out (about 1 GB of 8 free) with Chrome and all servers open.
- Look at the free memory first. If it is short, ask the owner to close Chrome tabs; do not close programs that you did not start.
- Start without the four development servers:
  powershell -ExecutionPolicy Bypass -File scripts/start-all.ps1 -SkipFrontend -Hidden
- Then only the app that is needed: `npx ng serve customer-app` in `D:\Web Application\organic-option-web-apps`, or, with far less memory,
  the finished build with `node serve.mjs customer` (helper folder, see below).
- One heavy thing at a time (build, tests, Chrome). Start long commands in the background, never cut an e2e script off: its clean-up
  is then skipped.
- Status page: http://localhost:4300 (`python scripts/status_monitor.py --open`). New session: `reset`, then keep the plan up to date.

THE WORK IS NOT SAVED ANYWHERE ELSE
- 334 changed files in `Organic-Option`, 390 in `organic-option-web-apps` and 6 in `keycloak` are uncommitted (list of 11:16:
  `logs/changed-files-2026-12-25.txt`). Remind the owner once to commit and push; do not do it yourself.

LEFT
1. BE-060 / FE-026: one card payment that succeeds. The owner orders something at http://localhost:4201, chooses Card and types
   4242 4242 4242 4242, 12/34, 123 on the Stripe page (sandbox). Ask for the order number, then check:
   - the page the customer comes back to says "paid", also in Bangla;
   - `sales."Orders"`: `Status` placed, `PaymentStatus` paid; `sales."Payments"`: `Status` succeeded, amount equal to the order. With two
     deliveries in one checkout: one payment, both orders paid;
   - the farmer sees the order; after a cancel the money waits for a refund, which an admin makes by hand in Stripe (BE-094).
   Do not try it with a script again: Stripe hides the fields of its page and refuses the test token through its API.
2. The Android build (OI-07, FE-036, FE-031h) on a computer with more memory: push, background location, camera, storage, and one finger
   over the map of an order. None of this was tried on a real phone.
3. Before production, from the owner: new keys and passwords (OPS-004: Google, Stripe, SMTP, SSLCommerz, demo accounts), legal texts,
   servers and web addresses, a live SSLCommerz account, the bKash number only if bKash is wanted without SSLCommerz.
   With the web addresses: enter the public IPN address in the SSLCommerz panel and set the contact address of the weather service.
4. Deployment files (BE-098) when the owner asks for them.

LAST RESULTS (2026-12-25)
- 418 unit tests, 104 integration tests, 159 frontend tests, 41 live scripts (about 1,250 checks), production builds of the four apps, one
  whole order in Chrome with three people (20 steps). New screens looked at in English and Bangla.
- After the live scripts only the texts of wallet entries and one error message were changed.
- Seen once: the rider app stayed white for 25 seconds after "Accept". It did not come back in more than 30 tries; cause unknown.

GOOD TO KNOW
- While the SSLCommerz sandbox store is configured nobody pays by hand: `e2e_bkash.py` and `e2e_shared_delivery.py` need a second API with
  `SslCommerz__StoreId=""` on another port and `OO_API=http://localhost:<port>/api`.
- SSLCommerz: a refund with the same number is paid twice, so it is never repeated automatically. It cannot reach localhost, so the
  worker asks for open payments and refunds.
- Private photos and signatures are in the bucket `organic-option-private`; it must never be public on a server.
- Never sign in to one account twice at the same moment; 429 on Register = wait 60 s.
- Before a backend build stop only API + worker by process id. Tests beside a running API: add `--artifacts-path <temp folder>`.
- A failed load makes `resource.value()` throw: use `valueOf()` or `safeResource()`; take maps away with `removeMap()`.
- Farmer: "Accept" asks who brings the goods. Rider: "Confirm delivery" needs the customer's code or a photo.
- Rewards: a shop with 0 % commission gains nothing from "2 % less commission".

HELPERS, IF THE FOLDER STILL EXISTS (Windows may clear it)
`C:\Users\aminul\AppData\Local\Temp\claude\s\727868018600\scratchpad`
- `heavy.sh` (one heavy command at a time), `restart.ps1` (build and restart API + worker), `q.sh` (SQL), `tr.py` (tracker rows),
  `build4.sh <app>…`, `e2e_all.sh <log folder> <a|b|c>`, `e2e_some.sh <log folder> "script.py arg"…`
- `web\serve.mjs <app>…` (finished builds on their usual ports), `web\circle.mjs` (one whole order), `web\oi7.mjs <app> <en|bn>` (all pages
  at 390 px), `web\shared.mjs`, `web\same_way.mjs`, `web\off_ride.mjs`, `web\off_farm.mjs`, `web\top.mjs`, `web\hubshop2.mjs`, `web\wallet.mjs`

LEFT IN THE LOCAL DATABASE
- Many suspended test shops and switched-off test hubs with their finished or cancelled orders; customers see only the 15 demo shops.
  After new live scripts run `hide_test_shops.py` again.
```
