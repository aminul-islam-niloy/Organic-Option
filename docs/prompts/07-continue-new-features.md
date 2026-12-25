# Prompt — continue with the new features (state of 2026-12-24)

> Old prompt, kept as history. `backend/tests/e2e/drafts/` is gone: see `backend/tests/e2e/seed_demo_shops.py` and `demo_photos.json`.

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It replaces `06-continue-after-admin.md`.

```text
Continue turning Organic Option into a real product. Rules and defaults: `docs/prompts/02-real-product-all-apps.md` and
the "Owner rules" and "Local stack" parts of `docs/prompts/05-continue-owner-list.md` (still valid). No subagents: the
computer has 8 GB, run one heavy thing at a time (one build, type-check or browser script). Read `CLAUDE.md`, both skills,
then run `python scripts/tracker_status.py`. Business rules up to BR-87. Migrations up to 022; new ones may be applied
directly (new development, no real users or data).

One item at a time: backend + frontend + live check + tracker. Never commit. List the changed files at the end.

STATE on 2026-12-24: 279 tasks, 227 done, 18 built but not checked live, 6 in progress, 27 to do, 1 deferred.
Nothing is half-edited: backend and all four apps build, 29 unit tests and the e2e scripts pass. All changes of the last
sessions are uncommitted in three repositories (Organic-Option, organic-option-web-apps, keycloak).

FINISHED last session (do not repeat): coupons (BR-87), commission + signed agreement (BR-86), reports / print / CSV / PDF /
product import (BR-84, BR-85), gaps BE-127…BE-130, Bangladesh days on dashboards and in order numbers.

PAUSED IN THE MIDDLE (continue here first):
- OI-10 demo shops with real photos. Done: 41 subjects with chosen photos (CC0 / public domain, picked from small previews),
  texts for 14 shops / 50 products, draft seed script. All in `backend/tests/e2e/drafts/` (read its README). NOT done: the
  upload part was never run, no shop has a photo. Left: photos for ghee, yogurt, mustard oil, rice, mutton and most covers;
  look at every picture in full size and at its source page; put the script together, run it, check customer app 390 + 1366;
  then replace `seed_demo_shops.py` and delete the drafts folder.

IN PROGRESS (part done, the rest is open):
- OI-07 phone notifications: in-app part done; push needs the owner's Firebase project; phone-view pass still open.
- OI-18 earlier plan: coupons done; open RQ-09, RQ-12, RQ-11, RQ-08a.
- RQ-09a request order: rule BR-46 and customer screen C20 written; tables, routes and farmer screen are written with the build.
- FE-031 rider app: only FE-031h open (background location, list of past offers).
- FE-003b: language is saved to the profile; idle log-out after 30 minutes is open.

NEXT, in this order:
1. OI-10 (above).
2. RQ-12 flash sale / campaigns: sale price with start, end and stock cap, countdown, home row, platform campaigns that shops
   join, price fixed at checkout, worker ends sales. Decide how it goes together with coupons and `DiscountPercent`.
3. RQ-04 live delivery charge in cart and product page + RQ-03 cheaper delivery for further items of the same shop.
4. RQ-09b…j request order.
5. RQ-07 claim reports (complaints and returns exist: BR-44; check what is really missing), RQ-02 pre-order + time slots,
   RQ-01 hubs (design note first), RQ-06 featured shops, RQ-08 / 08a / 11 referral, wallet payment, VIP.
6. Built but not checked live: `python scripts/tracker_status.py --status untested`. Possible without the owner: BE-023, 024,
   029, 057, 061, 085, 088, 092, FE-029, FE-032, FE-038a.
7. FE-003b idle log-out, FE-031h, BE-102 image sizes. Later: BE-096, BE-103, BE-095.

WAITING FOR THE OWNER (do not guess, ask or leave):
- First commission and rider share in Settings (now 0 % and 100 %); agreement and legal texts checked by a lawyer.
- Firebase project (OI-07, FE-036, BE-025, BE-093); SSLCommerz sandbox (BE-063).
- One card payment and one declined card by hand with Stripe test cards (FE-026, BE-060); automatic refunds yes / no (BE-094).
- Change the old Google, Stripe and mail passwords from the git history (OPS-004).
- Encrypt payout account numbers yes / no (SEC-002); show the rider's position already before pickup yes / no (FE-029).
- A real product file of the old site and saving a PDF on a phone, to try FE-071.
- `farmerAppUrl` and `riderAppUrl` in the customer app's `env.json`; service hours, phone, e-mail, sample posts and help texts.

Good to know:
- Start: `scripts/start-all.ps1 -Hidden` (leaves running servers alone). Before a backend build stop only API + worker by
  process id, never `scripts/stop-all.ps1`; start them again with `scripts/start-all.ps1 -SkipFrontend -Hidden`. Do not
  build while an e2e script runs.
- Wait ~45 s between e2e scripts (30 sign-ins a minute); never log in to one account twice at the same moment (401).
- After the e2e scripts: `python backend/tests/e2e/hide_test_shops.py "D:/Web Application/keycloak/.env"`.
- Every app compiles all of `projects/application-share`: an unfinished file there breaks all four apps.
- `api-services` and the i18n JSON files are changed by scripts: read, change and write them in one step.
- `oo-sheet` is moved to <body>: browser tests look for `.oo-sheet …`. If a dev server misses a change, touch the file.
- A production build downloads Google Fonts; "Inlining of fonts failed" is a network problem, run it again.

Test data left (local database): 97 suspended test shops, 7 waiting for approval; 8 test orders not finished (one on
delivery, one failed delivery, three waiting for a rider, three with a rider); 5 test riders on shift, which can take offers
in a live check; `rider@` / `farmer@` / shop01…14 have signed the agreement, most old test accounts have not.
```
