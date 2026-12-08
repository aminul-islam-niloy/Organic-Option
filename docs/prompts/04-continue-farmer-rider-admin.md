# Prompt — continue the real product (after 2026-12-09)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It continues `03-continue-real-product.md` from where the 2026-12-09 session stopped (owner ended it: weekly limit).

```text
Continue turning Organic Option into a real product. The full brief is `docs/prompts/02-real-product-all-apps.md`
(parts A–J, rules, defaults) — read it first and follow its rules. This prompt says where we are and what is next.
Keep working without stopping, one item at a time (backend + frontend + live check + tracker). If the session runs
low, stop at an item boundary, update the tracker and write the next prompt into `docs/prompts/` (same style).

Read first:
1. `CLAUDE.md` (both repositories), skills `.claude/skills/organic-option-backend` and
   `.claude/skills/organic-option-frontend` (Skill tool).
2. `docs/TASK_TRACKER.md` — status snapshot at the top; newest rows BE-119…BE-124, FE-042…FE-046, RQ-09…RQ-14.
3. `docs/04-business-logic/00-shared-rules.md` — BR-02a, BR-37, BR-38, BR-44 (complaints), BR-45 (rider cancel),
   BR-46 (request order, draft), BR-47 (cold chain), BR-48 (freshness timer).

Owner rules (unchanged):
- No subagents. Never git commit or push; never a Co-Authored-By / Claude line. List changed files at the end.
- No deployment files. Never edit `projects/api-services` (a Debug build of the WebApi regenerates it).
- Tracker in the same change: ✅ only when built AND run against the live stack, 🧪 when written but not run.
- en + bn for every text, BDT only. Check phone (390) and desktop (1366); look at the screenshots.
- No new unit tests (owner) — verify live: Python scripts against the API, Playwright `channel: 'chrome'`.
- Stop API + worker before a backend build; restart with `scripts/start-all.ps1 -SkipFrontend -Hidden`.
  New migration → export only it: `dotnet ef migrations script <Previous> <New> --idempotent … -o database/migrations/NNN_x.sql`.
- Owner UI style for every app: square icon tabs (`oo-icon-tabs` with counts), SVG empty states
  (`oo-empty-state art=…`), animated modals (`oo-sheet`: desktop modal / phone bottom sheet, teleported to <body>),
  one page + sheets instead of many pages.

Where we are (2026-12-09):
- Verified live: cancel rules BE-119, complaints BE-120 + customer UI FE-042, wallet debts BE-121, cold chain +
  freshness BE-122, dispatch fixes BE-123 (expired offer re-asked after 3 min, dispatch on shift start), price guide
  BE-124 / RQ-14 + farmer products FE-045, shared account page FE-043, customer cancel request + farmer
  approve/decline FE-038, farmer orders board + complaints tab FE-044.
- Written, NOT clicked through: FE-046 farmer shop + onboarding on the dashboard (all 4 apps build).
- e2e scripts (all green last run): tests/e2e/e2e_flow.py, e2e_scenarios.py, e2e_complaints.py, e2e_cold_chain.py.
- Useful helpers left in the scratchpad of the last session may be gone — rewrite as needed: a "delivered order for
  customer@ via farmer@ + rider@" script and Playwright scripts per screen.

Next, in this order:
1. Start the stack (`scripts/start-all.ps1 -Hidden`), wait for the API. On 2026-12-09 the API failed with
   "Failed to bind to https://localhost:5002 … (10013)": Windows had reserved ports 4930–5029
   (`netsh int ipv4 show excludedportrange protocol=tcp`). Fix (owner, admin shell): `net stop winnat` then
   `net start winnat`, start the stack again. Then click through FE-046: new farmer
   (register via `tests/e2e/e2e_common.register`) → onboarding → profile → shop with pin → pending hero; farmer@ →
   open/close switch, edit shop, reviews. Fix what breaks, mark FE-046 ✅.
2. Farmer wallet: shared `IonicWalletPage` in `application-share/ionic` with a `WALLET_API` injection token
   (FarmerWalletService and RiderWalletService have the same get / transactions / withdrawals / requestWithdrawal /
   cancelWithdrawal); balance hero, transactions + withdrawals icon tabs, withdraw sheet (bKash / Nagad / Rocket /
   bank / cash), cancel pending. Route `/wallet` in farmer (and later rider). Then farmer reports (inventory
   endpoints) → FE-021 done.
3. Rider app part I (FE-031): shift start sheet with vehicle, bag and **cold-box toggle** (BE-122), offer card with
   countdown + needsColdBox / load / bag, accept / decline, active delivery (pickup → confirm with OTP / COD),
   rider cancel reasons BR-45, history, wallet + cash deposit, background location.
4. Admin part J (FE-041): verification queue, complaint decisions + cancel-request answers, market prices (feeds
   the price guide), categories (isReturnable), settings, withdrawals.
5. Customer: RQ-09 request order (BR-46), RQ-10 coupons, RQ-12 flash sales, RQ-11 VIP, RQ-08a wallet spend/bonus.
```
