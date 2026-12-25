# Prompt — what is left before the launch (state of 2026-12-25, 11:20)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It replaces `10-shared-delivery-and-offline.md`.

```text
Go on with Organic Option: everything planned is built and was checked live. Build, test live and look at new things in Chrome,
then update `docs/TASK_TRACKER.md`. Read
`CLAUDE.md`, both skills, `docs/08-shared-delivery-and-offline.md` and `docs/09-owner-answers.md`, then run
`python scripts/tracker_status.py`. Business rules in use: up to BR-109. Migrations go up to 037 (applied locally); the next one is
038. New development: no real users or data, migrations may be applied directly.

RULES THAT STAY
- Never commit, push, stash or reset. All work is uncommitted in three repositories: Organic-Option, organic-option-web-apps,
  keycloak. List the changed files at the end. No Claude attribution anywhere.
- No Android build now (computer has too little memory). Admin is web only, no phone view.
- The bKash number is only in the admin settings (database): never in code, tests, documents or screenshots.
- `secure/` stays git-ignored; never copy or print the Firebase key.
- 8 GB RAM: one heavy thing at a time, one Angular dev server at a time. ✅ in the tracker only for what was run live.
- Subagents: `CLAUDE.md` says none. Use them only if the owner says so in the new session.

STATE: every row of the tracker is built. All pass: 418 unit tests, 104 integration tests, 41 live scripts (about 1,250 checks; after them only
the texts of wallet entries and one error message were changed), one whole order in Chrome with three people, all new screens in Chrome in English and Bangla, production builds of the four apps.

LEFT
1. BE-060 / FE-026: one card payment that succeeds. A person types 4242 4242 4242 4242, 12/34, 123 on the Stripe page (sandbox). A script
   cannot do it: Stripe hides the fields of its page and refuses the test token through its API. Then look at the page the customer
   comes back to and at the order.
2. The Android build (OI-07, FE-036, FE-031h) when a computer with more memory is there: push, background location, camera, storage, and
   one finger over the map of an order. None of this was tried on a real phone.
3. Before production: new keys and passwords (OPS-004, also the SSLCommerz sandbox password), legal texts, contact, bKash merchant number,
   servers and web addresses; the IPN address of SSLCommerz must be public and entered in the merchant panel; the free weather service
   wants a contact address. List: `docs/09-owner-answers.md`.
4. Deployment files (BE-098) when the owner asks for them.

SEEN ONCE
- The rider app stayed white for 25 seconds after "accept"; it did not come back in more than 30 further tries. Cause unknown.

GOOD TO KNOW
- While the SSLCommerz sandbox store is configured nobody pays by hand: `e2e_bkash.py` and `e2e_shared_delivery.py` need a second API with
  `SslCommerz__StoreId=""` (see `CLAUDE.md`).
- SSLCommerz: a refund with the same number is paid twice, so it is never repeated automatically. It cannot reach localhost, so the
  worker asks for open payments.
- Private photos and signatures are in the bucket `organic-option-private`; it must never be public on a server.
- Never sign in to one account twice at the same moment; 429 on Register = wait 60 s. Do not cut an e2e script off.
- Before a backend build stop only API + worker by process id. Tests beside a running API: add `--artifacts-path <temp folder>`.
- Helpers, if the folder still exists: `C:\Users\aminul\AppData\Local\Temp\claude\s\727868018600\scratchpad` — `heavy.sh` (one heavy
  command at a time), `restart.ps1`, `q.sh` (SQL), `tr.py` (tracker rows), `e2e_all.sh <log folder> <a|b|c>`, `e2e_some.sh`,
  `web\serve.mjs <app>…`, `web\shared_setup.py` + `shared.mjs`, `web\top_setup.py` + `top.mjs`, `web\hubshop_setup.py` + `hubshop.mjs`.

LEFT IN THE LOCAL DATABASE
- Many suspended test shops and switched-off test hubs with their finished or cancelled orders; only the 15 demo shops are visible.
  After new live scripts run `hide_test_shops.py` again.
```
