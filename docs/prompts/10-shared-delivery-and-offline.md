# Prompt — shared delivery and apps without internet (state of 2026-12-25, third part)

Paste the block below into a new Claude Code session opened at `D:\Web Application\Organic-Option`.
It replaces `09-continue-after-hubs.md`.

```text
Build the new wishes of 2026-12-25 for Organic Option step by step: build, test live, then update
`docs/TASK_TRACKER.md`. Read `CLAUDE.md`, both skills and `docs/08-shared-delivery-and-offline.md` (the plan with all
decisions), then run `python scripts/tracker_status.py`. Business rules in use: up to BR-97, BR-103 (order
of products) and BR-104 (weather); BR-98 to BR-102 are planned.
Migrations go up to 030 (applied locally); the next one is 031. New development: no real users or data, migrations may be
applied directly.

Subagents: `CLAUDE.md` says none. (The owner allowed them only for the last session. Owner: change this line if you want them.)

RULES THAT STAY
- Never commit, push, stash or reset. All work is uncommitted in three repositories: Organic-Option,
  organic-option-web-apps, keycloak. List the changed files at the end. No Claude attribution anywhere.
- No Android build now (computer has too little memory). Admin is web only, no phone view.
- The bKash number is only in the admin settings (database): never in code, tests, documents or screenshots.
- `secure/` stays git-ignored; never copy or print the Firebase key.
- 8 GB RAM: one heavy thing at a time, one Angular dev server at a time. ✅ in the tracker only for what was run live.
- Demo values are fine for commission, legal texts, support contact, passwords and keys (owner, 2026-12-25). The owner changes
  passwords and keys before production.

WHAT THE OWNER WANTS (message of 2026-12-25, shortened)
- Low delivery charge, because goods on the same way travel together. Two shops near each other = one delivery, not two full
  charges. The charge depends on the distance between the shops, on quantity / size and on the kind of goods. The admin
  sets all amounts. "+10 tk for this item" is shown at add to cart, at checkout and in the rider's offer.
- Orders on the same way are offered first to the rider who is already going there.
- Shops of one order that are far apart: split, several riders, each collects only the cash of his own part.
- Farmer app without internet: add and change products, prices, stock, freshness times, sales of each day; automatic sync; safe
  when one farmer uses two phones.
- Rider app without internet: from the shop to the customer, take the cash, finish the order, proof by photo or by a code that
  belongs to the order.
- Customer app without internet: running order, order number, rider contact; status is updated when online again.

STATE: 310 rows, 290 done, 96 % built, 94 % checked live. The 11 rows of the new wishes are all still to do: no code exists.
Done since the last prompt (BR-103, BR-104): all product lists by distance, day, price, discount; distance choice (5 km at the
start); demo sale; weather through our API; help centre as a page; chat bubble (`oo-chat-bubble`; a page's own bottom bar needs
the class `oo-bottom-bar`); Bangla digits from Noto Sans Bengali. The new extra charge must also fit the card and the checkout
in this order of products.
Work status page: http://localhost:4300 (`scripts/status_monitor.py reset`, then the plan of the new session).

A. SHORT CHECKS LEFT FROM THE LAST SESSION (do these first, the new work changes the same pages)
1. OI-07: look at the corrected pages at 390 px, en + bn. The corrections were made in the code only, nobody has seen most of
   them. Look at: product page with its bottom bar in Bangla; search suggestions and top bar as a guest; product card with sale
   timer; sheet "report a problem"; new sheet "Empty the cart"; one-finger scroll over a map; rider code field; Accept / Decline
   that stay at the bottom; "My shop" with a long name; small `ion-button`s; sign-in page; headings in all four apps, also
   admin (`h1…h6 { color: inherit }` is new in the shared theme).
2. BE-060 / FE-026: one card payment that succeeds, then the paid page. Seen already: the Stripe page with the right amount, the
   declined card. The Stripe form cannot be filled by a script in a reliable way: use a visible Chrome, or ask the owner to type
   4242 4242 4242 4242, 12/34, 123.
3. Run and good on 2026-12-25: 251 unit tests, 41 integration tests, 73 frontend tests, production builds. Not run since the
   last code changes: all e2e scripts, one after the other with ~60 s between them, then `hide_test_shops.py`. Run them once now, so that later faults are clearly from the new work.

B. NEW WORK, in the order of section 7 of the plan. Each step: backend with tests, build (makes the API client), screens,
   live check in Chrome, tracker, documents.
1. BE-145 + FE-077  BR-98 one delivery for near shops, admin table `extra_stop`, charge shown at add to cart, checkout and offer
2. BE-146 + FE-078  BR-99 several orders from one checkout, one payment, own rider, code and cash for each
3. BE-147           BR-101 `Sync/Push`, each change with a number, stock as a difference, "was → is" for prices, conflicts
4. FE-079           farmer app without internet; the app itself opens without internet (`push-sw.js`)
5. BE-148 + FE-080  BR-102 proof by code or photo; rider app without internet
6. FE-081           customer app without internet
7. BE-149 + FE-082  BR-100 same way first
When a rule is built, move it to `docs/04-business-logic/00-shared-rules.md` and change section 10 of `05-order-cycle.md`.

Where to start for step 1: `OrganicOption.Common/Pricing/DeliveryChargeCalculator.cs`, `CheckoutLogic/CheckoutFeatures.cs`
(`CheckoutCalculator`, `PlaceOrderCommand`), `CheckoutLogic/DeliveryEstimateFeatures.cs`, `Services/OrderWorkflow.cs`,
`DeliveryChargeRule` in `Entities/Config.cs`, frontend `application-core/pricing/delivery-charge.ts`. `Orders.DeliveryCharge` is the
sum of the shops' charges today; two shops next to each other pay the full distance charge twice.

DECISIONS I MADE FOR THE OWNER (tell the owner once at the start; go on without waiting)
- Far shops: one checkout, several orders. Not one order with several riders.
- First amounts for a further shop: ৳10 up to 1 km, ৳20 up to 2 km, ৳30 up to 3 km; further away = own delivery.
- IndexedDB behind an own interface instead of SQLite: it works in the browser too; SQLite can follow with the phone builds.
- Price changed on two phones: the farmer is asked. Stock is added up.
- Without internet a farmer cannot accept or hand over an order, and a rider gets no new offers.
- "I have received the goods" by the customer moves no money; the rider's confirmation or an admin does.
- Proof is on as "code or photo" for everyone (today: off).

DONE IN THE LAST SESSION, do not repeat
- Hubs and several orders on one way in all four apps (FE-076, RQ-01); worker and API with Redis (BE-103); clear message for a
  suspended account at sign-in (BE-141).
- Maps were empty in every built app: `loadLeaflet()` in `application-share/map` (FE-083). Always use it for a new map.
- "Pay" by card opens the page that is still open instead of a new one (BE-144).
- One whole order with customer, farmer and rider signed in at the same time, on the final builds: 19 checks. Written down with
  pictures in `docs/04-business-logic/05-order-cycle.md`.
- Run on the final code: 231 unit tests, 73 frontend tests, development builds of all four apps. `e2e_accounts.py … users` 33 checks
  ran before the payment change.
- Clean-up: reward bonuses back to 0, test hub switched off and taken from both shops.

LEFT IN THE LOCAL DATABASE
- 7 old test orders are not finished (OO-261208-000111, OO-261222-000114, -117, -136, -147, -148, OO-261223-000244). 000111 has no
  rider, so its "Hand over to rider" is disabled: a script must press the button on the card of its own order.
- Orders 000576 and 000577 waited for a payment; the worker cancels them 30 minutes after ordering. Check that it did.
- 18 rows in `delivery.RiderShifts` have no end.
- "Customer Demo" has four identical addresses. Demo support contact: 09600000000, support@organicoption.example.

SMALL THINGS SEEN, not corrected
- Rider and customer texts say "1 deliveries".
- After "Hand over to rider" the farmer's card stayed in the old list for more than a second.

GOOD TO KNOW
- Running at the end: API + worker (without Redis), Keycloak, SeaweedFS, Mailpit, road router (OSRM), PostgreSQL, monitor 4300, rider
  dev server 4203. Customer 4201, farmer 4202 and admin 4204 are only copies of the last build (two `node serve.mjs` processes):
  stop them before `ng serve`. After a restart of the computer start all with `scripts/start-all.ps1 -Hidden`.
- Before a backend build stop only API + worker by process id. Tests beside a running API: add `--artifacts-path <temp folder>`.
- Never sign in to one account twice at the same moment; 429 on Register = wait 60 s. Do not cut an e2e script off with a short
  time limit: its clean-up is then skipped.
- `AdminSettings/Update` needs `{"values": {"Key": "value"}}`; another form answers `true` and saves nothing.
- A rider whose position is older than 10 minutes gets no offers.
- Test a page that uses a new library in a built app too, not only with the dev server.
- Demo accounts are in Bangla: set the language after sign-in in a browser test.
- Helpers of the last session, if the folder still exists:
  `C:\Users\aminul\AppData\Local\Temp\claude\s\727868018600\scratchpad` — `q.sh` (SQL), `restart.ps1` (build and restart API +
  worker), `heavy.sh` (one heavy command at a time), `tr.py` (tracker rows), `reuse.py` (card page), `web\circle.mjs [en|bn]` (whole
  order, three people, ~1 minute), `web\act.py` (orders by API), `web\serve.mjs <app>…` (serves `site\<app>` on the usual port),
  `web\lib.mjs`.
```
