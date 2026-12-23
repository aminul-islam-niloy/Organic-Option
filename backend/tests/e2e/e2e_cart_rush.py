"""BR-82 live check: many customers want the last goods at the same moment.

100 customers (accounts load001…load100@test.organicoption.local, made once and used again) press "Add to cart" or
"Place order" at the same instant. Checked in the database: never oversold, nothing lost, no server error, and
stock = sum of the stock movements after every step.

    python tests/e2e/e2e_cart_rush.py "D:/Web Application/keycloak/.env"
"""
import http.client, tempfile, threading
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from e2e_common import *

N = 100
PIN = {"latitude": 23.7806, "longitude": 90.4070, "recipientName": "Rush Customer", "recipientPhone": "01711000000",
       "address": {"district": "Dhaka", "area": "Test area", "addressLine": "House 3"}}


def kc(method, path, body=None, admin=None):
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}{path}", method=method, data=json.dumps(body).encode() if body is not None else None)
    req.add_header("Content-Type", "application/json"); req.add_header("Authorization", f"Bearer {admin}")
    with urllib.request.urlopen(req, timeout=60) as r:
        text = r.read().decode()
        return json.loads(text) if text else r.headers.get("Location", "")


def customers():
    """Ids and tokens of the 100 test customers, straight from Keycloak (the API allows 30 sign-ins a minute)."""
    admin = kc_admin_token()
    known = {u["username"]: u["id"] for u in kc("GET", "/users?search=load&max=300", admin=admin)}
    role = kc("GET", "/roles/customer", admin=admin)
    names = [f"load{i:03}@test.organicoption.local" for i in range(1, N + 1)]

    def create(name):
        if name in known: return
        place_ = kc("POST", "/users", {"username": name, "email": name, "firstName": "Load", "lastName": name[4:7], "enabled": True,
                                       "emailVerified": True, "attributes": {"locale": ["en"]},
                                       "credentials": [{"type": "password", "value": "Test1234pass", "temporary": False}]}, admin)
        known[name] = place_.rsplit("/", 1)[-1]
        kc("POST", f"/users/{known[name]}/role-mappings/realm", [role], admin)

    def token(name):
        data = urllib.parse.urlencode({"grant_type": "password", "client_id": "organic-option-api", "username": name, "password": "Test1234pass",
                                       "client_secret": env["ORGANIC_API_CLIENT_SECRET"]}).encode()
        with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data, timeout=60) as r:
            return json.loads(r.read())["access_token"]

    with ThreadPoolExecutor(8) as pool:
        list(pool.map(create, names))
        rows = ",".join(f"('{known[n]}','{n}','{n[4:7]}')" for n in names)
        sql(f"""insert into identity."UserProfiles" select (jsonb_populate_record(t, jsonb_build_object('Id', x.id, 'Email', x.mail, 'UserName', x.mail,
                'FirstName', 'Load', 'LastName', x.n))).* from identity."UserProfiles" t, (values {rows}) x(id, mail, n)
                where t."Email" = 'customer@organicoption.local' on conflict do nothing;
                update identity."UserProfiles" set "Locale" = 'en' where "Email" like 'load%@test.organicoption.local'""")
        # Tokens live 15 minutes: a second run within 5 minutes uses them again.
        cache = os.path.join(tempfile.gettempdir(), "organic_rush_tokens.json")
        if os.path.exists(cache) and time.time() - os.path.getmtime(cache) < 300:
            tokens_ = json.load(open(cache))
        else:
            tokens_ = list(pool.map(token, names))
            json.dump(tokens_, open(cache, "w"))
        return [known[n] for n in names], tokens_


def together(jobs):
    """Every job (path, body, token) in its own thread, sent at the same instant. Returns [(status, payload)]."""
    gate, out = threading.Barrier(len(jobs)), [None] * len(jobs)

    def run(i, path, body, token):
        c = http.client.HTTPConnection("127.0.0.1", 5001, timeout=90)
        c.connect()
        gate.wait()
        c.request("POST", f"/api/{path}", json.dumps(body), {"Content-Type": "application/json", "Authorization": f"Bearer {token}"})
        r = c.getresponse(); text = r.read().decode(); c.close()
        out[i] = (r.status, json.loads(text) if text and text[0] in "[{" else text)

    threads = [threading.Thread(target=run, args=(i, *job)) for i, job in enumerate(jobs)]
    started = time.time()
    for t in threads: t.start()
    for t in threads: t.join()
    together.seconds = round(time.time() - started, 1)
    return out


def codes(results_): return dict(Counter(status for status, _ in results_))
def add(product_id, qty=1): return "CustomerCart/SetItem", {"productId": product_id, "quantity": qty, "increment": True}
def order(key=None): return "CustomerCheckout/PlaceOrder", {"target": PIN, "paymentMethod": "cash_on_delivery", "clientRequestId": key or str(uuid.uuid4())}
def num(text): return float(text or 0)
def stock(p): return num(sql(f"""select "StockQuantity" from catalog."Products" where "Id"='{p}'"""))
def held(p): return num(sql(f"""select sum("Quantity") from sales."CartItems" where "ProductId"='{p}' and "HeldUntil">now()"""))


def ledger(label, *products):
    """Stock = sum of the movements, sold = what the sales, cancels and returns add up to, holds never above the stock."""
    for p in products:
        row = sql(f"""select p."StockQuantity", p."SoldQuantity", (select sum(m."Quantity") from catalog."StockMovements" m where m."ProductId"=p."Id"),
            (select coalesce(-sum(m."Quantity"),0) from catalog."StockMovements" m where m."ProductId"=p."Id" and m."Type" in ('sale','sale_cancelled','returned'))
            from catalog."Products" p where p."Id"='{p}'""").split("|")
        s, sold, moves, sales = map(float, row)
        if s != moves or sold != sales or s < 0 or held(p) > s:
            raise SystemExit(f"FAIL {label}: stock {s} movements {moves} sold {sold} sales {sales} held {held(p)}")
    step(f"{label}: stock = movements, sold = sales, holds fit")


ids, tokens = customers()
who = ",".join(f"'{i}'" for i in ids)
sql(f"""delete from sales."CartItems" where "CustomerId" in ({who})""")
A = admin_login()
F, shop_id = approved_farmer(A, "Rushfarm", 23.7806, 90.4070)
cat = sql("""select "Id" from catalog."ProductCategories" where "IsActive" and not "IsDeleted" order by "SortOrder" limit 1""")
try:
    print(f"== 1. {N} customers add the same product at the same moment")
    P = {}
    for left in (10, 5, 1):
        P[left] = product(F, cat, f"Rush {left}", stock=left)
        r = together([(*add(P[left]), t) for t in tokens])
        won = [i for i, (s, _) in enumerate(r) if s == 200]
        check(f"{left} left: exactly {left} get it, the others a clear answer", len(won) == left and set(codes(r)) == {200, 409}, (codes(r), f"{together.seconds}s"))
        text = next(b["errorMessage"] for s, b in r if s == 409)
        check(f"{left} left: all kept in carts, stock not touched", held(P[left]) == left and stock(P[left]) == left, text)
        if left == 10: winners = won
    ledger("after the rush", *P.values())

    print("== 2. the 10 with the goods and the 90 without place an order at the same moment")
    r = together([(*order(), t) for t in tokens])
    placed = [i for i, (s, _) in enumerate(r) if s == 200]
    buyers = set(sql(f"""select "CustomerId" from sales."Orders" where "CustomerId" in ({who}) and "PlacedAt">now()-interval '30 seconds'""").split())
    check("every customer with goods in the cart gets one order, nobody else", {ids[i] for i in placed} == buyers and len(placed) == len(buyers)
          and set(winners) <= set(placed) and set(codes(r)) == {200, 400}, (codes(r), f"{together.seconds}s"))
    check("sold out, not oversold", all(stock(p) == 0 for p in P.values()), {k: stock(p) for k, p in P.items()})
    ledger("after the orders", *P.values())
    s, b = together([(*add(P[10]), tokens[next(i for i in range(N) if i not in placed)])])[0]
    check("a later customer reads sold out", s == 409 and b["errorMessage"] == "Sold out", b["errorMessage"])

    print("== 3. all orders cancelled at the same moment -> everything back")
    mine = {i: r[i][1]["orderId"] for i in placed}
    c = together([("CustomerOrder/Cancel", {"orderId": o, "reason": "Rush test"}, tokens[i]) for i, o in mine.items()])
    check("all cancelled", codes(c) == {200: len(mine)}, codes(c))
    check("stock is 10, 5 and 1 again", all(stock(p) == left for left, p in P.items()), {k: stock(p) for k, p in P.items()})
    ledger("after the cancels", *P.values())

    print(f"== 4. no holds at all: {N} checkouts with two products in different order (deadlock test), 30 + 30 left")
    x, y = product(F, cat, "Rush X", stock=30), product(F, cat, "Rush Y", stock=30)
    pairs = ",".join(f"('{u}','{p}')" for n, u in enumerate(ids) for p in ((x, y) if n % 2 else (y, x)))
    sql(f"""delete from sales."CartItems" where "CustomerId" in ({who}); insert into sales."CartItems" ("Id","CustomerId","ProductId","Quantity","CreatedDateTime")
            select gen_random_uuid(), u::uuid, p::uuid, 1, now() from (values {pairs}) v(u,p)""")
    r = together([(*order(), t) for t in tokens])
    check("exactly 30 orders, 70 clear answers, no server error", codes(r) == {200: 30, 409: 70}, (codes(r), f"{together.seconds}s"))
    check("both products at 0", stock(x) == 0 and stock(y) == 0)
    ledger("after the checkouts", x, y)
    shop_total = num(sql(f"""select "TotalSoldQuantity" from shop."Shops" where "Id"='{shop_id}'"""))
    check("the shop's sold total lost nothing", shop_total == 60, shop_total)
    sql(f"""delete from sales."CartItems" where "CustomerId" in ({who})""")

    print("== 5. one customer, many clicks")
    z = product(F, cat, "Rush Z", stock=50)
    r = together([(*add(z), tokens[0])] * 20)
    check("20 taps on + are 20, in one line", codes(r) == {200: 20} and sql(
        f"""select count(*)||'/'||sum("Quantity")::int from sales."CartItems" where "CustomerId"='{ids[0]}'""") == "1/20", codes(r))
    key = str(uuid.uuid4())
    r = together([(*order(key), tokens[0])] * 10)
    check("10 taps on Place order are one order", codes(r) == {200: 10} and len({b["orderId"] for _, b in r}) == 1 and stock(z) == 30, (codes(r), stock(z)))
    ledger("after the double submits", z)

    print("== 6. the time of a hold runs out")
    w = product(F, cat, "Rush W", stock=5)
    a, b_ = tokens[1], tokens[2]
    cart = call("POST", *add(w, 5), token=a)
    check("kept for about 15 minutes", 880 <= cart["holdSeconds"] <= 900 and not cart["holdEnded"], cart["holdSeconds"])
    no = call("POST", *add(w), token=b_, expect=409)
    check("another customer is told to wait", "other customers' carts" in no["errorMessage"], no["errorMessage"])
    bn = call("POST", *add(w), token=b_, expect=409, locale="bn")["errorMessage"]
    check("… in Bangla as well", "অন্য ক্রেতাদের" in bn, bn)
    page = call("GET", f"PublicCatalog/GetProduct/{w}", token=b_)
    check("product page: 0 free, 5 in other carts", page["stockQuantity"] == 0 and page["heldByOthers"] == 5)
    check("own cart does not count against the customer", call("GET", f"PublicCatalog/GetProduct/{w}", token=a)["stockQuantity"] == 5)
    farmer = call("GET", f"FarmerProduct/Get/{w}", token=F)
    check("the farmer sees 5 in carts", farmer["stockQuantity"] == 5 and farmer["inCartsQuantity"] == 5)
    sql(f"""update sales."CartItems" set "HeldUntil"=now()+interval '2 seconds' where "ProductId"='{w}'""")
    time.sleep(2.3)
    check("time over: free for the next customer without any job", call("POST", *add(w, 2), token=b_)["shops"][0]["items"][0]["isOrderable"])
    line = call("GET", "CustomerCart/Get", token=a)["shops"][0]["items"][0]
    check("the first cart keeps its line and says why", line["quantity"] == 5 and line["problemType"] == "not_enough" and line["availableStock"] == 3, line["problem"])
    less = call("POST", "CustomerCart/SetItem", {"productId": w, "quantity": 4, "increment": False}, token=a)
    check("taking less is always possible", less["shops"][0]["items"][0]["quantity"] == 4)
    ok = call("POST", "CustomerCart/SetItem", {"productId": w, "quantity": 3, "increment": False}, token=a)
    check("3 fit: kept again", ok["shops"][0]["items"][0]["heldSeconds"] and not ok["hasProblems"])
    sql(f"""update sales."CartItems" set "HeldUntil"=now()-interval '1 second' where "CustomerId"='{ids[1]}'""")
    again = call("GET", "CustomerCart/Get", token=a)
    check("the cart says the time is over", again["holdEnded"] and again["holdSeconds"] is None)
    check("keep again", not call("POST", "CustomerCart/Hold", {"checkout": False}, token=a)["holdEnded"])
    sql(f"""update sales."CartItems" set "HeldUntil"=now()+interval '30 seconds' where "CustomerId"='{ids[1]}'""")
    check("opening the checkout gives 10 minutes", 590 <= call("POST", "CustomerCart/Hold", {"checkout": True}, token=a)["holdSeconds"] <= 600)
    sql(f"""update sales."CartItems" set "HeldSince"=now()-interval '24 minutes 30 seconds', "HeldUntil"=now()+interval '5 seconds' where "CustomerId"='{ids[1]}'""")
    check("but never more than 25 minutes in all", call("POST", "CustomerCart/Hold", {"checkout": True}, token=a)["holdSeconds"] <= 31)

    print("== 7. the farmer takes goods out while they are in carts; prices change")
    v = product(F, cat, "Rush V", stock=5)
    for t, q in ((tokens[3], 2), (tokens[4], 2), (tokens[5], 1)): call("POST", *add(v, q), token=t)
    call("POST", "FarmerProduct/AdjustStock", {"productId": v, "quantityChange": -2, "note": "Damaged"}, token=F)
    kept = [call("GET", "CustomerCart/Get", token=t)["shops"][0]["items"][0]["heldSeconds"] is not None for t in tokens[3:6]]
    check("oldest hold stays, the one that no longer fits ends, the small one stays", kept == [True, False, True], kept)
    ledger("after the adjustment", v)
    p = call("GET", f"FarmerProduct/Get/{v}", token=F)
    call("POST", "FarmerProduct/Upsert", {**{k: p[k] for k in ("id", "name", "categoryId", "unit", "minOrderQuantity", "expiresAt", "isAvailable")},
                                          "unitPrice": 100, "discountPercent": 20}, token=F)
    cart = call("GET", "CustomerCart/Get", token=tokens[3]); item = cart["shops"][0]["items"][0]
    check("cart shows the new price, the old one and the saving", (item["effectiveUnitPrice"], item["previousUnitPrice"], item["saving"], cart["saving"]) == (80, 100, 40, 40),
          (item["effectiveUnitPrice"], item["previousUnitPrice"], item["saving"]))
    print(f"\nPASSED {len(results)} steps")
finally:
    sql(f"""delete from sales."CartItems" where "CustomerId" in ({who})""")
    for o in sql(f"""select o."Id" from sales."Orders" o where o."CustomerId" in ({who}) and o."Status"='placed'""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": o, "reason": "Rush test finished"}, token=A, expect=(200, 400, 409))
    for p in call("POST", "FarmerProduct/GetAll", {"pageSize": 50}, token=F)["items"]:
        call("POST", "FarmerProduct/SetAvailability", {"productId": p["id"], "isAvailable": False, "hidden": True}, token=F)
