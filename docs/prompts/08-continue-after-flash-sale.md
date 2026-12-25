# Prompt — continue with the new features (state of 2026-12-24, after the flash sale session)

> Old prompt, kept as history. `backend/tests/e2e/drafts/` is gone: see `backend/tests/e2e/seed_demo_shops.py` and `demo_photos.json`.

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It replaces `07-continue-new-features.md`.

```text
Continue turning Organic Option into a real product. Rules and defaults: `docs/prompts/02-real-product-all-apps.md` and
the "Owner rules" and "Local stack" parts of `docs/prompts/05-continue-owner-list.md` (still valid). No subagents: the
computer has 8 GB, run one heavy thing at a time (one build, type-check or browser script). Read `CLAUDE.md`, both skills,
then run `python scripts/tracker_status.py`. Business rules up to BR-88. Migrations up to 023; new ones may be applied
directly (new development, no real users or data).

One item at a time: backend + frontend + live check + tracker. Never commit. List the changed files at the end.

STATE: run `python scripts/tracker_status.py`. All changes of the last sessions are uncommitted in three repositories
(Organic-Option, organic-option-web-apps, keycloak).

FINISHED (do not repeat): coupons (BR-87), commission + signed agreement (BR-86), reports / print / import (BR-84, BR-85),
flash sale and campaigns (BR-88, BE-140, FE-074), idle log-out (FE-003b), live checks of BE-023, 024, 028, 029, 057, 061, 088
and FE-029, FE-032, FE-038a.

CONTINUE HERE FIRST:
- BE-141: six small backend points found by the live checks (list in the tracker). After the fix run
  `e2e_accounts.py … users` and `e2e_admin_ops.py … mails` (one section at a time, ~45 s between them).
- `npm run build:all` in the frontend: the dev builds of all four apps pass, production builds were not run again.
- Flash sale, still to look at: a sale that ends while the page is open; joining a campaign through the farmer form.
- OI-10 demo shops with real photos: nothing uploaded yet. Read `backend/tests/e2e/drafts/README.md`: 33 more photos were
  chosen (`demo_photo_picks.json`). Next: put shops 02, 04, 05, 06 into the right order in `demo_shops_data.py`, look at the
  photos at about 1000 px, write `demo_photos.json`, limit the images to 1 MB, then build and run the script. No honest free
  photo of mustard oil; the texts of wheat flour, duck eggs and mutton do not fit their photos.

NEXT, in this order:
1. RQ-04 live delivery charge in cart and product page + RQ-03 cheaper delivery for further items of the same shop.
2. RQ-09b…j request order.
3. RQ-07 claim reports (complaints and returns exist: BR-44; check what is really missing), RQ-02 pre-order + time slots,
   RQ-01 hubs (design note first), RQ-06 featured shops, RQ-08 / 08a / 11 referral, wallet payment, VIP.
4. Built but not checked live: `python scripts/tracker_status.py --status untested`.
5. FE-031h (background location, list of past offers), BE-102 image sizes. Later: BE-096, BE-103, BE-095.

WAITING FOR THE OWNER (do not guess, ask or leave):
- Keycloak ends a session after 30 minutes without use and after 10 hours at most (`realm/build_realm.py:73`): a rider on
  shift or a customer with the phone app has to sign in again. Longer times yes / no (the apps now do the 30 minutes themselves).
- Farmer app on a phone: stay signed in (so a new-order message opens at once) yes / no.
- A mail when a suspended account is active again yes / no.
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
