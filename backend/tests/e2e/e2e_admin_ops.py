"""Admin operations, live: dispatch monitor and manual assign, payments and refunds, delivery-charge rules, notification mails.

Tracker rows BE-057, BE-061, BE-088, BE-092. Needs: API on http://localhost:5001 + worker, Keycloak, Mailpit, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_admin_ops.py "D:/Web Application/keycloak/.env" [section ...]
Sections (default: all, about 3 min because of the sign-in limit; one section alone takes 10 - 40 s):
    dispatch   waiting orders, riders online, assign by hand and who may not be assigned, mails "delivered"
    payments   list and filters, refund of a cancelled paid order (the payment itself is written with SQL: no gateway is called)
    charges    delivery-charge rules: refused values, new charge in the quote and in a new order, old orders keep theirs
    mails      order placed / cancelled, payouts, account decisions, in English and Bangla
Checks marked "BUG" in the output do not stop the script; it ends with exit code 1 and the list of them.
Shop, customers and riders are new accounts in Rangpur (away from the demo shops). The charge rules are put back at the end, open orders
are cancelled. Afterwards run hide_test_shops.py.
"""
import concurrent.futures, html, re, sys, time
import e2e_common

# The API takes 30 calls a minute from one address on these; the script waits by itself before it is refused.
LIMITED = tuple("Authentication/" + x for x in ("Login", "Register", "RefreshToken", "VerifyEmail", "ResetPassword", "ChangePassword"))
_call, _recent = e2e_common.call, []


def pace(path):
    if path not in LIMITED: return
    now = time.time()
    _recent[:] = [t for t in _recent if now - t < 61]
    if len(_recent) >= 28:
        print(f"      (sign-in limit: waiting {61 - (now - _recent[0]):.0f} s)", flush=True)
        time.sleep(max(0, 61 - (now - _recent[0])))
    _recent.append(time.time())


def too_many():
    """Another script used up the limit just before: wait for the next minute once."""
    print("      (sign-in limit reached by other calls: waiting 61 s)", flush=True)
    time.sleep(61)
    _recent[:] = [time.time()]


def call(method, path, *args, **more):
    pace(path)
    try:
        return _call(method, path, *args, **more)
    except SystemExit as e:
        if path not in LIMITED or f"{path}: 429" not in str(e): raise
    too_many()
    return _call(method, path, *args, **more)


e2e_common.call = call
from e2e_common import *  # noqa: E402  (register, admin_login ... use the paced call)
from signalr_sse import HubClient  # noqa: E402

MAIL = "http://localhost:8025/api/v1"
SHOP = (25.7439, 89.2752)          # Rangpur
HOME = (25.7529, 89.2752)          # 1.0 km from the shop
NEAR = (25.7445, 89.2752)          # rider beside the shop
FAR = (25.8789, 89.2752)           # rider 15 km away: outside the search radius (10 km)
bugs, open_orders, on_shift = [], [], []
LATIN = re.compile(r"[A-Za-z]{2,}")


# ------------------------------------------------------------------------------------------------ helpers
def ask(method, path, body=None, token=None, locale=None, again=False):
    """Like call, but gives (status, answer) whatever the status is."""
    pace(path)
    req = urllib.request.Request(f"{API}/{path}", data=json.dumps(body).encode() if body is not None else None, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", f"Bearer {token}")
    if locale: req.add_header("X-Locale", locale)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, text = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, text = e.code, e.read().decode()
    if status == 429 and path in LIMITED and not again:
        too_many()
        return ask(method, path, body, token, locale, again=True)
    return status, json.loads(text) if text and text[0] in "[{\"" else text


def message(answer):
    return (answer.get("errorMessage") or "") if isinstance(answer, dict) else str(answer or "")


def should(name, condition, value=None):
    """A check that is written down and does not stop the script."""
    if condition: step(name, value)
    else:
        bugs.append(f"{name}: {value}")
        print(f" BUG  {name}  ->  {value}")
    return bool(condition)


def refused(name, status, method, path, body=None, token=None, locale=None, says=""):
    code, answer = ask(method, path, body, token, locale)
    return should(f"{name} ({status if isinstance(status, int) else ' or '.join(map(str, status))})",
                  code in (status if isinstance(status, tuple) else (status,)) and says in message(answer), f"{code} {message(answer)[:140]}".strip())


def mails(address):
    with urllib.request.urlopen(f"{MAIL}/search?query={urllib.parse.quote('to:' + address)}&limit=50") as r:
        return json.loads(r.read())["messages"]


def find_mail(address, *parts, seconds=10, contains=()):
    """Newest mail to an address whose subject has all the texts (and the body too): (subject, readable text, html) or None. Mails go out in the background."""
    def find():
        for m in mails(address):
            if all(p in m["Subject"] for p in parts):
                with urllib.request.urlopen(f"{MAIL}/message/{m['ID']}") as one:
                    body = json.loads(one.read())["HTML"]
                text = html.unescape(re.sub(r"\s+", " ", re.sub(r"<[^>]+>", " ", body)))
                if all(c in text for c in contains): return m["Subject"], text, html.unescape(body)
    return wait_for(find, seconds)


def has_mail(name, address, *parts, contains=()):
    found = find_mail(address, *parts, contains=contains) or find_mail(address, *parts, seconds=0.5)
    if not should(f"mail {name}", found and all(c in found[1] for c in contains), found[0] if found else f"no mail; there are {[m['Subject'] for m in mails(address)]}"):
        if found: print("       ", found[1][:300])
    return found


def user(email, column='"Id"'):
    return sql(f"""select {column} from identity."UserProfiles" where "Email"='{email}'""")


def order_row(order_id, columns):
    return sql(f"""select {columns} from sales."Orders" where "Id"='{order_id}'""")


def notes(token, order_id=None):
    items = call("POST", "Notification/GetAll", {"pageSize": 50}, token=token)["items"]
    return [n["type"] for n in items if order_id is None or n.get("referenceId") == order_id]


class World:
    """Admin, one approved farmer with a product and two customers; made when a section needs them first."""
    _a = _farm = None
    _customers = {}

    @property
    def A(self):
        if not self._a: self._a = admin_login()
        return self._a

    @property
    def farm(self):
        if not self._farm:
            category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
            F, shop = approved_farmer(self.A, "OpsFarm", *SHOP)
            self._farm = (F, shop, product(F, category, "Ops Tomato", 50, stock=500))
        return self._farm

    def customer(self, locale):
        """(e-mail, token, address id)"""
        if locale not in self._customers:
            email, C = register(f"Ops{locale.capitalize()}", "customer", locale)
            self._customers[locale] = (email, C, address(C, *HOME))
        return self._customers[locale]

    def order(self, locale="en", qty=2, accepted=False):
        _, C, home = self.customer(locale)
        o = place(C, self.farm[2], home, qty)
        open_orders.append(o["orderId"])
        if accepted: self.accept(o)
        return o

    def accept(self, o):
        call("POST", f"FarmerOrder/Accept/{self.part(o)}", token=self.farm[0])

    def part(self, o):
        return shop_order(self.farm[0], o["orderId"])["shopOrderId"]

    def deliver(self, o, rider):
        """The farmer hands the goods over, the rider confirms with the cash."""
        call("POST", f"FarmerOrder/Release/{self.part(o)}", token=self.farm[0])
        delivery = call("GET", "RiderDelivery/Active", token=rider)
        mine = sql(f"""select "Id" from delivery."Deliveries" where "OrderId"='{o['orderId']}'""")
        call("POST", "RiderDelivery/Confirm", {"deliveryId": mine, "otp": code_of(mine), "cashCollected": o["total"]}, token=rider)
        open_orders.remove(o["orderId"])
        return delivery


W = World()


# ------------------------------------------------------------------------------------------------ sections
def dispatch():
    print("== dispatch: monitor (BE-057)")
    A, (F, _, _) = W.A, W.farm
    c_mail, C, _ = W.customer("en")
    waiting = lambda o: next((i for i in call("POST", "AdminDispatch/Waiting", {"pageSize": 100}, token=A)["items"] if i["orderId"] == o["orderId"]), None)
    assign = lambda o, rider: {"orderId": o["orderId"], "riderId": rider}
    rider_id = lambda name: sql(f"""select r."Id" from delivery."RiderProfiles" r where r."UserId"='{user(f'{name.lower()}.{stamp}@test.organicoption.local')}'""")
    R1 = approved_rider(A, "OpsFar", *FAR); on_shift.append(R1)
    r1 = rider_id("OpsFar")
    r1_user = user(f"opsfar.{stamp}@test.organicoption.local")
    o1 = W.order("en")
    row = waiting(o1)
    check("a new order is in the list with shop, area and total", row and row["pickupShop"].startswith("OpsFarm") and "Test area" in row["dropOffArea"] and row["total"] == o1["total"] and not row["hasPendingOffer"])
    refused("no rider before the shop has accepted", 400, "POST", "AdminDispatch/Assign", assign(o1, r1), A, "bn")
    W.accept(o1)
    row = waiting(o1)
    check("accepted: one search, nobody within 10 km", row["dispatchAttempts"] >= 1 and not row["hasPendingOffer"], row["dispatchAttempts"])
    near = call("POST", "AdminDispatch/OnlineRiders", {"nearOrderId": o1["orderId"], "pageSize": 100}, token=A)["items"]
    mine = next(i for i in near if i["riderId"] == r1)
    check("riders online, nearest first; ours is 15 km away and free", 14.5 < mine["distanceKm"] < 15.5 and not mine["isBusy"]
          and [i["distanceKm"] for i in near if i["distanceKm"] is not None] == sorted(i["distanceKm"] for i in near if i["distanceKm"] is not None), round(mine["distanceKm"], 1))
    codes = {(who, path): ask("POST", f"AdminDispatch/{path}", body, token)[0]
             for who, token in (("customer", C), ("farmer", F), ("rider", R1), ("guest", None))
             for path, body in (("Waiting", {}), ("OnlineRiders", {}), ("Assign", assign(o1, r1)))}
    should("customer, farmer, rider (403) and guest (401) are refused everywhere", all(c == (401 if who == "guest" else 403) for (who, _), c in codes.items()), codes)

    print("== dispatch: who cannot be assigned")
    refused("unknown order", 404, "POST", "AdminDispatch/Assign", {"orderId": str(uuid.uuid4()), "riderId": r1}, A)
    refused("unknown rider", 404, "POST", "AdminDispatch/Assign", assign(o1, str(uuid.uuid4())), A)
    call("POST", "CustomerOrder/RequestCancel", {"orderId": o1["orderId"], "reason": "Too late for me"}, token=C)
    refused("while the customer's cancel request is open", 400, "POST", "AdminDispatch/Assign", assign(o1, r1), A)
    call("POST", "FarmerOrder/AnswerCancel", {"shopOrderId": W.part(o1), "approve": False, "note": "Already packed"}, token=F)
    call("POST", "RiderShift/End", token=R1)
    refused("a rider who is offline", 400, "POST", "AdminDispatch/Assign", assign(o1, r1), A, "bn", "অনলাইনে")
    call("POST", "RiderShift/Start", {"vehicleType": "motorcycle", "bagType": "large", "latitude": FAR[0], "longitude": FAR[1]}, token=R1)
    cash = lambda amount: call("POST", "AdminFinance/AdjustWallet", {"ownerUserId": r1_user, "ownerType": "rider", "cashInHandChange": amount, "reason": "Live test"}, token=A)
    cash(6000)
    assigned = not refused("a rider with more cash in hand than the limit", 400, "POST", "AdminDispatch/Assign", assign(o1, r1), A)
    cash(-6000)

    print("== dispatch: assign by hand")
    if not assigned: call("POST", "AdminDispatch/Assign", assign(o1, r1), token=A)
    row = sql(f"""select "RiderId"||'|'||"Status"||'|'||"DeliveryFee"||'|'||"RiderEarning"||'|'||"RiderSharePercent"||'|'||"CashToCollect" from delivery."Deliveries" where "OrderId"='{o1['orderId']}'""").split("|")
    fee, earning, share, collect = map(float, row[2:])
    check("delivery: rider, fee, own share, cash to collect", row[:2] == [r1, "assigned"] and abs(earning - fee * share / 100) < 0.01 and collect == o1["total"], row[1:])
    history = sql(f"""select "FromStatus"||'>'||"ToStatus"||'|'||"Note"||'|'||("ChangedBy"='{call('GET', 'Profile/Me', token=A)['id']}') from sales."OrderStatusHistories" where "OrderId"='{o1['orderId']}' order by "ChangedAt" desc limit 1""")
    check("order status and history with the admin", order_row(o1["orderId"], '"Status"') == "rider_assigned" and history == "placed>rider_assigned|Rider assigned by admin|true", history)
    check("customer, farmer and rider are told", all("order_rider_assigned" in notes(t, o1["orderId"]) for t in (C, F, R1)))
    check("the rider has it in the app, the list has not", call("GET", "RiderDelivery/Active", token=R1)["orderNo"] == o1["orderNo"] and waiting(o1) is None)
    mine = next(i for i in call("POST", "AdminDispatch/OnlineRiders", {"pageSize": 100}, token=A)["items"] if i["riderId"] == r1)
    check("the rider is shown as busy", mine["isBusy"])
    refused("the same order again", 400, "POST", "AdminDispatch/Assign", assign(o1, r1), A)
    refused("a rider with a delivery cannot close the account (BE-029)", 400, "POST", "Profile/Deactivate", {}, R1, "bn", "ডেলিভারি")

    print("== dispatch: the order was offered to somebody else")
    R2 = approved_rider(A, "OpsNear", *NEAR); on_shift.append(R2)
    r2 = rider_id("OpsNear")
    o2 = W.order("bn", accepted=True)
    first = wait_for(lambda: offer_of(R1), 15)
    check("the rider who comes to this shop anyway is asked first (BR-100)", first and first["orderId"] == o2["orderId"] and first["isSameWay"])
    offer = wait_for(lambda: offer_of(R2), 45)
    check("no answer in 20 seconds: the rider beside the shop has the offer, the list shows it", offer and offer["orderId"] == o2["orderId"] and waiting(o2)["hasPendingOffer"])
    refused("a rider who is busy", 400, "POST", "AdminDispatch/Assign", assign(o2, r1), A, "bn", "ডেলিভারি")
    W.deliver(o1, R1)
    check("first order delivered", order_row(o1["orderId"], '"Status"||\' \'||"PaymentStatus"') == "delivered paid")
    has_mail("delivered (English)", c_mail, "Delivered", o1["orderNo"], contains=("Dear OpsEn", f"Order {o1['orderNo']} has been delivered.", "Ops Tomato", "Paid"))
    hub = HubClient(API.removesuffix("/api"), R2).start()
    check("the first rider's app is connected", hub.wait("__handshake__", seconds=5) == {})
    call("POST", "AdminDispatch/Assign", assign(o2, r1), token=A)
    check("assigned to the other rider: the offer is withdrawn", sql(f"""select "Status" from delivery."DeliveryOffers" where "Id"='{offer['offerId']}'""") == "cancelled" and offer_of(R2) is None)
    refused("accepting the old offer", (404, 409), "POST", f"RiderOffer/Accept/{offer['offerId']}", token=R2)
    event = hub.wait("OfferWithdrawn", lambda p: p["offerId"] == offer["offerId"], seconds=5)
    should("the offer leaves the first rider's screen at once (OfferWithdrawn)", event is not None, f"not within 5 s; events: {[t for t, _ in hub.events]}")
    hub.close()
    W.deliver(o2, R1)
    b_mail = W.customer("bn")[0]
    has_mail("delivered (Bangla)", b_mail, "ডেলিভারি সম্পন্ন", o2["orderNo"], contains=("প্রিয় OpsBn", "ডেলিভারি সম্পন্ন হয়েছে", "পরিশোধিত"))

    print("== dispatch: two admins at the same moment, too much for the bag, role taken away")
    o3 = W.order("en", accepted=True)
    with concurrent.futures.ThreadPoolExecutor(2) as pool:
        codes = sorted(r[0] for r in pool.map(lambda r: ask("POST", "AdminDispatch/Assign", assign(o3, r), A), (r1, r2)))
    rider = sql(f"""select "RiderId" from delivery."Deliveries" where "OrderId"='{o3['orderId']}'""")
    check("one rider got it", rider in (r1, r2))
    should("one answer 200, the other 400 or 409", codes[0] == 200 and codes[1] in (400, 409), codes)
    W.deliver(o3, R1 if rider == r1 else R2)
    o4 = W.order("en", qty=25, accepted=True)
    check("25 kg need a container", order_row(o4["orderId"], '"RequiredBag"') == "container")
    refused("a rider whose bag is too small (BR-38)", 400, "POST", "AdminDispatch/Assign", assign(o4, r1), A)
    call("POST", "AdminOrder/Cancel", {"orderId": o4["orderId"], "reason": "Live test"}, token=A)
    open_orders.remove(o4["orderId"])
    r2_user = user(f"opsnear.{stamp}@test.organicoption.local")
    call("POST", "AdminUser/SetRole", {"userId": r2_user, "appType": "rider", "grant": False}, token=A)
    o5 = W.order("en", accepted=True)
    time.sleep(1)
    offered = sql(f"""select count(*) from delivery."DeliveryOffers" where "OrderId"='{o5['orderId']}' and "RiderId"='{r2}'""")
    should("a person who is no rider any more gets no offers (BR-31)", offered == "0", f"offers to this person: {offered}")
    call("POST", "AdminUser/SetStatus", {"userId": r1_user, "status": "suspended", "reason": "Live test"}, token=A)
    check("a suspended rider is taken off the road", sql(f"""select "IsOnShift" from delivery."RiderProfiles" where "Id"='{r1}'""") == "f")
    refused("... and cannot start again with the token that is still valid", 403, "POST", "RiderShift/Start",
            {"vehicleType": "motorcycle", "bagType": "large", "latitude": FAR[0], "longitude": FAR[1]}, R1)

    print("== payments: cash of a delivered order (BE-061)")
    paid = call("POST", "AdminPayment/GetAll", {"searchValue": o1["orderNo"], "pageSize": 5}, token=A)["items"]
    check("one cash payment with the total", len(paid) == 1 and paid[0]["provider"] == "cash" and paid[0]["status"] == "succeeded" and paid[0]["amount"] == o1["total"] and paid[0]["paidAt"])
    refused("cash is not waiting for a refund", 400, "POST", "AdminPayment/MarkRefunded", {"paymentId": paid[0]["id"], "reference": "X1"}, A, "bn", "ফেরত")


def payments():
    print("== payments: a paid card order is cancelled (BE-061)")
    A = W.A
    _, C, _ = W.customer("bn")
    o = W.order("bn")
    pay_id = str(uuid.uuid4())
    # What the gateway callback writes; the payment itself needs the owner's Stripe / SSLCommerz keys (BE-060, BE-063).
    sql(f"""update sales."Orders" set "PaymentMethod"='card', "PaymentStatus"='paid' where "Id"='{o['orderId']}';
        insert into sales."Payments" ("Id","OrderId","CheckoutId","Method","Provider","Amount","Status","ProviderPaymentId","PaidAt","CreatedDateTime")
        select '{pay_id}',"Id","CheckoutId",'card','stripe',{o['total']},'succeeded','pi_live_test_{stamp}',now(),now() from sales."Orders" where "Id"='{o['orderId']}';
        insert into sales."PaymentOrders" ("PaymentId","OrderId","Amount","PaidTwice") values ('{pay_id}','{o['orderId']}',{o['total']},false)""")
    listed = lambda **more: call("POST", "AdminPayment/GetAll", {"pageSize": 100, **more}, token=A)["items"]
    ids = lambda **more: [p["id"] for p in listed(**more)]
    check("found by order number, method and status", ids(searchValue=o["orderNo"]) == [pay_id] and pay_id in ids(method="card", status="succeeded")
          and pay_id not in ids(method="cash_on_delivery") and pay_id not in ids(status="refunded") and pay_id not in ids(refundPendingOnly=True))
    hour = lambda h: time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + h * 3600))
    check("found by time", pay_id in ids(**{"from": hour(-1), "to": hour(1)}) and pay_id not in ids(**{"from": hour(1)}) and pay_id not in ids(to=hour(-1)))
    refund = {"paymentId": pay_id, "reference": f" 9F{stamp} ", "note": "Sent by hand"}
    refused("no refund for an order that goes ahead", 400, "POST", "AdminPayment/MarkRefunded", refund, A)
    call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Changed my mind"}, token=C)
    open_orders.remove(o["orderId"])
    check("cancelled: the refund waits for an admin (BR-02)", order_row(o["orderId"], '"Status"||\' \'||"PaymentStatus"') == "cancelled refund_pending" and pay_id in ids(refundPendingOnly=True))
    refused("customers cannot see payments", 403, "POST", "AdminPayment/GetAll", {}, C)
    refused("customers cannot mark a refund", 403, "POST", "AdminPayment/MarkRefunded", refund, C)
    refused("without a reference", 422, "POST", "AdminPayment/MarkRefunded", {"paymentId": pay_id, "reference": " "}, A, "bn", "রেফারেন্স")
    refused("unknown payment", 404, "POST", "AdminPayment/MarkRefunded", {**refund, "paymentId": str(uuid.uuid4())}, A)
    with concurrent.futures.ThreadPoolExecutor(2) as pool:
        codes = sorted(r[0] for r in pool.map(lambda _: ask("POST", "AdminPayment/MarkRefunded", refund, A), range(2)))
    should("clicked twice: one answer 200, the other 400 or 409", codes[0] == 200 and codes[1] in (400, 409), codes)
    row = listed(searchValue=o["orderNo"])[0]
    check("payment and order are refunded, with reference, note and time", row["status"] == "refunded" and row["orderPaymentStatus"] == "refunded" and row["refundReference"] == f"9F{stamp}"
          and row["refundNote"] == "Sent by hand" and row["refundedAt"], row["refundReference"])
    told = [n for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=C)["items"] if n["type"] == "payment_refunded"]
    check("the customer is told once, with amount and reference, without the note", len(told) == 1 and f"9F{stamp}" in told[0]["message"] and "Sent by hand" not in json.dumps(told[0]), told[0]["message"])
    check("nothing about the note in the customer's order", "Sent by hand" not in json.dumps(call("GET", f"CustomerOrder/Get/{o['orderId']}", token=C)))
    refused("a second time", 400, "POST", "AdminPayment/MarkRefunded", refund, A)
    check("out of the refund list", pay_id not in ids(refundPendingOnly=True))


def charges():
    print("== charges: who may, and what is refused (BE-088)")
    A, (F, _, tomato) = W.A, W.farm
    _, C, home = W.customer("en")
    rules = lambda: call("GET", "AdminSettings/DeliveryChargeRules", token=A)
    before = rules()
    near = next(r for r in before if r["ruleType"] == "distance" and r["isActive"] and r["upToValue"] == 5)
    heavy = next(r for r in before if r["ruleType"] == "quantity" and r["deliveryClass"] == "standard" and r["isActive"] and r["upToValue"] == 40)
    save = lambda rule: call("POST", "AdminSettings/UpsertDeliveryChargeRule", rule, token=A)
    for who, token, status in (("customer", C, 403), ("farmer", F, 403), ("guest", None, 401)):
        refused(f"{who}: read", status, "GET", "AdminSettings/DeliveryChargeRules", token=token)
        refused(f"{who}: write", status, "POST", "AdminSettings/UpsertDeliveryChargeRule", near, token)
    path = "AdminSettings/UpsertDeliveryChargeRule"
    refused("a negative charge", 422, "POST", path, {**near, "charge": -1}, A)
    refused("a limit of 0", 422, "POST", path, {**near, "upToValue": 0}, A)
    refused("a second rule with the same limit", 422, "POST", path, {**near, "id": str(uuid.UUID(int=0)), "charge": 9}, A)
    refused("a quantity rule without a class", 422, "POST", path, {**heavy, "deliveryClass": None}, A)
    check("nothing was changed by these", rules() == before)
    added = []
    unknown = str(uuid.uuid4())
    if not refused("a rule that does not exist", 404, "POST", path, {**near, "id": unknown, "upToValue": 77777, "isActive": False}, A):
        added += [r["id"] for r in rules() if r["upToValue"] == 77777]

    print("== charges: a changed rule and the quote")
    def quote(qty=2):
        call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": qty, "increment": False}, token=C)
        return call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home}}, token=C)
    tier = lambda up_to: next(t for t in call("GET", "Lookup/DeliveryCharges") if t["ruleType"] == "distance" and t["upToValue"] == up_to)
    try:
        old = quote()
        check("1 km: the charge of the first step", old["deliveryCharge"] == near["charge"] and tier(5)["charge"] == near["charge"], old["deliveryCharge"])
        old_order = W.order("en")
        save({**near, "charge": near["charge"] + 7})
        new = quote()
        check("+৳7: in the quote, the total and the public list at once", new["deliveryCharge"] == old["deliveryCharge"] + 7 and new["total"] == old["total"] + 7 and tier(5)["charge"] == near["charge"] + 7, new["deliveryCharge"])
        refused("an order at the old total is not taken", 409, "POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home}, "paymentMethod": "cash_on_delivery", "expectedTotal": old["total"]}, C)
        new_order = W.order("en")
        kept = [float(order_row(x["orderId"], '"DeliveryCharge"')) for x in (old_order, new_order)]
        check("the old order keeps its charge, the new one has the new", kept == [old["deliveryCharge"], new["deliveryCharge"]], kept)
        save(near)
        save({**heavy, "charge": heavy["charge"] + 5})
        q = quote(6)
        check("6 kg: first step + the changed weight step", q["deliveryCharge"] == near["charge"] + heavy["charge"] + 5, q["deliveryCharge"])
        save(heavy)
        added.append(save({"id": str(uuid.UUID(int=0)), "ruleType": "distance", "upToValue": 2, "charge": 20, "isPerUnit": False, "sortOrder": 1, "isActive": True}))
        check("a new step up to 2 km for ৳20", quote()["deliveryCharge"] == 20)
        save({"id": added[-1], "ruleType": "distance", "upToValue": 2, "charge": 20, "isPerUnit": False, "sortOrder": 1, "isActive": False})
        check("switched off: back to the first step", quote()["deliveryCharge"] == near["charge"])
    finally:
        for rule in (near, heavy): save(rule)
        for id_ in added: sql(f"""delete from config."DeliveryChargeRules" where "Id"='{id_}'""")  # the API has no delete; they were switched off
    check("all rules are as before", rules() == before, len(before))


def mails_():
    print("== mails: order placed and cancelled (BE-092)")
    A, (F, _, _) = W.A, W.farm
    en, C, _ = W.customer("en")
    bn, B, _ = W.customer("bn")
    o = W.order("en")
    found = has_mail("placed (English)", en, "Order placed", o["orderNo"], contains=("Dear OpsEn", "has been placed", "Ops Tomato", "2 Kg", f"৳{o['total']:,.0f}", "House 3", "Cash on delivery"))
    if found: check("... with the link to the order in the customer app", f'href="http://localhost:4201/orders/{o["orderId"]}"' in found[2])
    call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Ordered twice"}, token=C); open_orders.remove(o["orderId"])
    has_mail("cancelled by the customer (English)", en, "Order cancelled", o["orderNo"], contains=("was cancelled", "Reason: Ordered twice"))
    o = W.order("bn")
    found = has_mail("placed (Bangla)", bn, "অর্ডার সম্পন্ন", o["orderNo"], contains=("প্রিয় OpsBn", "গ্রহণ করা হয়েছে", "২ কেজি", "সর্বমোট"))
    if found:
        when = re.search(r"অর্ডারের সময় (.{5,40}?) পেমেন্ট", found[1])
        should("... date and time in Bangla", when and not LATIN.search(when.group(1)), when and when.group(1))
    call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "দোকান আজ বন্ধ"}, token=A); open_orders.remove(o["orderId"])
    has_mail("cancelled by an admin (Bangla)", bn, "অর্ডার বাতিল", o["orderNo"], contains=("বাতিল করা হয়েছে", "কারণ : দোকান আজ বন্ধ".replace(" :", ":")))
    o = W.order("en")
    call("POST", "FarmerOrder/Reject", {"shopOrderId": W.part(o), "reason": "Sold out this morning"}, token=F); open_orders.remove(o["orderId"])
    check("rejected by the shop: cancelled, the customer finds it in the app", order_row(o["orderId"], '"Status"') == "cancelled" and "order_not_accepted" in notes(C, o["orderId"]))
    should("... and gets a mail as for every cancelled order", find_mail(en, o["orderNo"], seconds=2) is not None and any(o["orderNo"] in m["Subject"] and "placed" not in m["Subject"].lower() for m in mails(en)),
           [m["Subject"] for m in mails(en) if o["orderNo"] in m["Subject"]])

    print("== mails: payouts")
    f_bn, FB = register("PayBangla", "farmer", "bn")
    r_en, RE = register("PayEnglish", "rider", "en")
    for email, token, app, controller, paid, rejected in ((f_bn, FB, "farmer", "FarmerWallet", ("উত্তোলন পরিশোধিত", "৳১৫০"), ("উত্তোলন প্রত্যাখ্যাত", "৳১৫০")),
                                                          (r_en, RE, "rider", "RiderWallet", ("Withdrawal paid", "৳150"), ("Withdrawal rejected", "৳150"))):
        call("POST", "AdminFinance/AdjustWallet", {"ownerUserId": user(email), "ownerType": app, "balanceChange": 500, "reason": "Live test"}, token=A)
        want = {"method": "bkash", "accountNumber": "01700000011", "amount": 150}
        w = call("POST", f"{controller}/RequestWithdrawal", want, token=token)
        call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": w, "decision": "approve"}, token=A)
        call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": w, "decision": "mark_paid", "transactionReference": f"TX{stamp}"}, token=A)
        has_mail(f"paid ({app})", email, paid[0], contains=(paid[1],))
        if app == "farmer":  # BR-109: once a week
            r = call("POST", f"{controller}/RequestWithdrawal", want, token=token, expect=400, locale="bn")
            check("a farmer's second payout in the same week is refused", "দিনে একবার" in r["errorMessage"] and call("GET", f"{controller}/Get", token=token)["nextWithdrawalOn"], r["errorMessage"])
            sql(f"""update finance."WithdrawalRequests" set "CreatedDateTime"="CreatedDateTime"-interval '7 days' where "Id"='{w}'""")
        w = call("POST", f"{controller}/RequestWithdrawal", want, token=token)
        call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": w, "decision": "reject", "reason": "Wrong number"}, token=A)
        has_mail(f"rejected ({app})", email, rejected[0], contains=(rejected[1], "Wrong number"))

    print("== mails: decisions about an account")
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555555", "farmName": "Pay farm", "farmingExperienceYears": 2}, token=FB)
    call("POST", "RiderProfile/Upsert", {"nationalId": "6666666666666", "dateOfBirth": "1997-07-07", "phoneNumber": "01800000011", "vehicleType": "bicycle", "bagType": "large",
                                         "address": {"district": "Rangpur", "area": "Test area", "addressLine": "Road 2"}}, token=RE)
    profile = {"farmer": sql(f"""select "Id" from shop."FarmerProfiles" where "UserId"='{user(f_bn)}'"""), "rider": sql(f"""select "Id" from delivery."RiderProfiles" where "UserId"='{user(r_en)}'""")}
    review = lambda kind, decision, reason=None: call("POST", "AdminVerification/Review", {"kind": kind, "profileId": profile[kind], "decision": decision, "reason": reason}, token=A)
    review("rider", "rejected", "Photo not readable")
    has_mail("rider not approved (English)", r_en, "Account not approved", contains=("Dear PayEnglish", "Your rider account was not approved: Photo not readable"))
    review("rider", "approved")
    has_mail("rider approved (English)", r_en, "Account approved", contains=("Your rider account has been approved",))
    review("farmer", "rejected", "ছবি পড়া যায় না")
    found = has_mail("farmer not approved (Bangla)", f_bn, "অ্যাকাউন্ট অনুমোদিত হয়নি", contains=("ছবি পড়া যায় না",))
    if found: should("... without English words", "farmer" not in found[1], re.search(r"আপনার .{0,60}", found[1]).group(0))
    review("farmer", "approved")
    has_mail("farmer approved (Bangla)", f_bn, "অ্যাকাউন্ট অনুমোদিত", contains=("অনুমোদিত হয়েছে",))
    status = lambda email, value, reason=None: call("POST", "AdminUser/SetStatus", {"userId": user(email), "status": value, "reason": reason}, token=A)
    status(f_bn, "suspended", "ভুল তথ্য"); status(r_en, "suspended")
    has_mail("suspended with a reason (Bangla)", f_bn, "অ্যাকাউন্ট স্থগিত", contains=("স্থগিত করা হয়েছে: ভুল তথ্য",))
    has_mail("suspended without a reason (English)", r_en, "Account suspended", contains=("Your account has been suspended.",))
    status(f_bn, "active"); status(r_en, "active")
    should("active again: a mail too, the person is signed out and sees nothing in the app", find_mail(r_en, "Account active again", seconds=3) and find_mail(f_bn, "অ্যাকাউন্ট আবার সক্রিয়", seconds=3),
           f"no mail; the last one says '{mails(r_en)[0]['Subject']}'")
    print("      not checked: the mail 'payment received' needs a real gateway answer (BE-060 / BE-063, owner's keys)")


SECTIONS = {"dispatch": dispatch, "payments": payments, "charges": charges, "mails": mails_}
wanted = sys.argv[2:] or list(SECTIONS)
if unknown := [w for w in wanted if w not in SECTIONS]: raise SystemExit(f"unknown section {unknown}; there are {list(SECTIONS)}")
try:
    for one in wanted: SECTIONS[one]()
finally:
    for order_id in list(open_orders): ask("POST", "AdminOrder/Cancel", {"orderId": order_id, "reason": "Live test finished"}, W.A)
    for token in on_shift: ask("POST", "RiderShift/End", token=token)
print(f"\nPASSED {len(results)} checks" + (f", {len(bugs)} BUGS:" if bugs else ""))
for b in bugs: print("  -", b)
sys.exit(1 if bugs else 0)
