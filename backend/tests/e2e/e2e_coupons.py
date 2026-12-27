"""Coupons (BR-87) against the local stack: who may make them, what they give, limits under a rush, and the money.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_coupons.py "D:/Web Application/keycloak/.env"
Creates two farmers, a rider and three customers in Rajshahi (away from the demo shops) and delivers three cash orders:
one with a shop coupon, one with a platform coupon over two shops, one with free delivery. Its platform coupons are
stopped at the end.
"""
import threading
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 24.3745, 88.6042
iso = lambda days: (datetime.now(timezone.utc) + timedelta(days=days)).strftime("%Y-%m-%dT%H:%M:%SZ")
code = lambda text: f"{text}{stamp[-6:]}"
num = lambda text: float(text or 0)
platform_coupons = []


def coupon(who="Farmer", token=None, expect=200, locale=None, **values):
    body = {"title": "Test coupon", "titleBn": "পরীক্ষার কুপন", "kind": "percent", "value": 10, "minOrderAmount": 0, "isPublic": True,
            "startsAt": iso(-1), "endsAt": iso(5), "isActive": True, "perCustomerLimit": None, **values}
    made = call("POST", f"{who}Coupon/Save", body, token=token, expect=expect, locale=locale)
    if who == "Admin" and expect == 200: platform_coupons.append(made)
    return made


def cart(token, *lines):
    call("POST", "CustomerCart/Clear", token=token)
    for product_id, qty in lines:
        call("POST", "CustomerCart/SetItem", {"productId": product_id, "quantity": qty, "increment": False}, token=token)


def quote(token, address_id, coupon_code=None, locale=None):
    return call("POST", "CustomerCheckout/Quote", {"target": {"addressId": address_id}, "couponCode": coupon_code}, token=token, locale=locale)


def order(token, address_id, coupon_code=None, total=None, expect=200, method="cash_on_delivery"):
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": address_id}, "paymentMethod": method, "couponCode": coupon_code,
                                                       "expectedTotal": total, "clientRequestId": str(uuid.uuid4())}, token=token, expect=expect)


def deliver(order_id, *farmers):
    parts = [(f, wait_for(lambda: next((i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=f)["items"] if i["orderId"] == order_id), None), 10)["shopOrderId"])
             for f in farmers]
    for f, part in parts: call("POST", f"FarmerOrder/Accept/{part}", token=f)
    offer = wait_for(lambda: offer_of(R), 60)
    check("rider got the offer", offer is not None)
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    for f, part in parts: call("POST", f"FarmerOrder/Release/{part}", token=f)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code_of(delivery)}, token=R)


def money(order_id):
    """Wallet rows of one order by type: {type: (amount, cash)}."""
    rows = sql(f"""select t."Type", sum(t."Amount"), sum(t."CashInHandChange") from finance."WalletTransactions" t
        where t."ReferenceId" in (select "Id" from sales."ShopOrders" where "OrderId"='{order_id}' union select "Id" from logistics_."Deliveries" where "OrderId"='{order_id}' union select '{order_id}'::uuid)
        group by 1""".replace("logistics_", DELIVERY_SCHEMA))
    return {r.split("|")[0]: (num(r.split("|")[1]), num(r.split("|")[2])) for r in rows.splitlines() if r}


DELIVERY_SCHEMA = sql("select table_schema from information_schema.tables where table_name='Deliveries'").strip()
A = admin_login()
category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
R = None
try:
    print("== setup: two shops, a rider, three customers")
    F, shop1 = approved_farmer(A, "CpnFarmA", LAT, LON, percent=10)
    G, shop2 = approved_farmer(A, "CpnFarmB", LAT + 0.004, LON)
    R = approved_rider(A, "CpnRider", LAT, LON, percent=80)
    tomato, onion = product(F, category, "Cpn Tomato", 100), product(F, category, "Cpn Onion", 33.33)
    potato = product(G, category, "Cpn Potato", 80)
    people = [register(f"CpnCust{n}", "customer")[1] for n in "abc"]
    C, D, E = people
    home = {t: address(t, LAT + 0.02, LON + 0.01) for t in people}

    print("== 1. making coupons: rights and rules")
    ten = coupon(token=F, code=code("ten").lower(), title="10 % off", titleBn="১০ % ছাড়", maxDiscount=50, minOrderAmount=300, perCustomerLimit=2)
    listed = call("POST", "FarmerCoupon/GetAll", {"pageSize": 20}, token=F)["items"]
    check("saved with capital letters, running, paid by the shop", listed[0]["code"] == code("TEN") and listed[0]["state"] == "running" and listed[0]["paidBy"] == "shop",
          (listed[0]["code"], listed[0]["state"]))
    auto = coupon(token=F, title="No code given", isPublic=False)
    check("without a code one is made (8 letters)", len(next(c for c in call("POST", "FarmerCoupon/GetAll", {"pageSize": 20}, token=F)["items"] if c["id"] == auto)["code"]) == 8)
    for label, values in {"95 percent": {"value": 95}, "free delivery by a shop": {"kind": "free_delivery"}, "৳100 off from ৳50": {"kind": "amount", "value": 100, "minOrderAmount": 50},
                          "last day before the first": {"endsAt": iso(-2)}, "two years long": {"endsAt": iso(730)}, "code with a space": {"code": "BAD CODE"}, "code taken": {"code": code("TEN")},
                          "product of another shop": {"productIds": [potato]}, "no title": {"title": " "}}.items():
        text = coupon(token=F, expect=422, **values)["errorMessage"]
        step(f"refused: {label}", text)
    check("the reason in Bangla", "কোড" in coupon(token=F, expect=422, locale="bn", code=code("TEN"))["errorMessage"])
    coupon(token=G, id=ten, expect=404); call("POST", "FarmerCoupon/Change", {"id": ten, "isActive": False}, token=G, expect=404)
    step("another farmer cannot change or stop it (404)")
    coupon(token=C, expect=403); coupon(who="Admin", token=F, expect=403); coupon(expect=401)
    step("customer 403, farmer as admin 403, guest 401")

    print("== 2. where customers see them")
    shown = call("GET", f"PublicCoupon/GetAll?shopId={shop1}")
    check("shop page shows the public one, not the hidden one", [c["code"] for c in shown] == [code("TEN")], [c["code"] for c in shown])
    check("title in Bangla", call("GET", f"PublicCoupon/GetAll?shopId={shop1}", locale="bn")[0]["title"] == "১০ % ছাড়")
    check("the other shop shows none", call("GET", f"PublicCoupon/GetAll?shopId={shop2}") == [])
    cart(C, (tomato, 2))
    mine = next(c for c in call("GET", "CustomerCoupon/ForMyCart", token=C) if c["code"] == code("TEN"))
    check("cart of ৳200: says what is missing", not mine["canUse"] and "৳100" in mine["problem"], mine["problem"])
    check("... in Bangla with Bangla digits", "৳১০০" in next(c for c in call("GET", "CustomerCoupon/ForMyCart", token=C, locale="bn") if c["code"] == code("TEN"))["problem"])
    cart(C, (tomato, 4), (onion, 1), (potato, 1))
    mine = next(c for c in call("GET", "CustomerCoupon/ForMyCart", token=C) if c["code"] == code("TEN"))
    check("4 tomatoes + 1 onion of this shop = 433.33 -> 10 % = 43.33", mine["canUse"] and mine["amount"] == 43.33, mine["amount"])

    print("== 3. quote and order with the shop's coupon")
    plain, q = quote(C, home[C]), quote(C, home[C], code("ten").lower())
    check("small letters work, total 43.33 lower", q["coupon"]["amount"] == 43.33 and round(plain["total"] - q["total"], 2) == 43.33, (plain["total"], q["total"]))
    bad = quote(C, home[C], "NOPE-1")
    check("unknown code: a reason, the price stays", bad["coupon"]["problem"] and bad["total"] == plain["total"], bad["coupon"]["problem"])
    order(C, home[C], "NOPE-1", bad["total"], expect=409)
    order(C, home[C], code("TEN"), plain["total"], expect=409)
    step("order with an unknown code or an old total refused (409)")
    o1 = order(C, home[C], code("TEN"), q["total"])
    row = [num(x) for x in sql(f"""select o."Total", o."CouponDiscount", (select sum("CouponDiscount") from sales."ShopOrders" where "OrderId"=o."Id"),
        (select sum(i."CouponDiscount") from sales."OrderItems" i join sales."ShopOrders" s on s."Id"=i."ShopOrderId" where s."OrderId"=o."Id"),
        o."Subtotal"-o."DiscountTotal"-o."CouponDiscount"+o."DeliveryCharge" from sales."Orders" o where o."Id"='{o1['orderId']}'""").split("|")]
    check("order, shop part and lines add up to 43.33", row[1:4] == [43.33] * 3 and row[0] == row[4] == q["total"], row)
    deliver(o1["orderId"], F, G)
    m = money(o1["orderId"])
    parts = dict(r.split("|") for r in sql(f"""select "ShopId", "FarmerEarning"+"CommissionAmount" from sales."ShopOrders" where "OrderId"='{o1['orderId']}'""").splitlines())
    check("the shop pays: base for its commission 433.33 − 43.33 = 390, the other shop full 80", num(parts[shop1]) == 390 and num(parts[shop2]) == 80, parts)
    check("commission: 10 % of 390 and 5 % (start value) of 80 = 43", m["commission"][0] == 43, m)
    check("the platform pays nothing for it", "coupon_cost" not in m, m)
    check("cash of the rider = the lower total", m["cash_collected"][1] == q["total"], m["cash_collected"][1])
    split = lambda m: round(sum(m[t][0] for t in m if t in ("order_revenue", "commission", "delivery_earning", "coupon_cost")), 2)
    check("everything paid out = what the customer paid", split(m) == q["total"], split(m))
    detail = call("GET", f"CustomerOrder/Get/{o1['orderId']}", token=C)
    check("order page: code and amount", detail["couponCode"] == code("TEN") and detail["couponDiscount"] == 43.33)
    slip = json.dumps(call("POST", "CustomerReport/Get", {"report": "order_slip", "orderId": o1["orderId"]}, token=C), ensure_ascii=False)
    check("order slip shows the coupon", code("TEN") in slip)

    print("== 4. complaint: money back is what was paid")
    line = next(i for s in detail["shopOrders"] for i in s["items"] if i["productName"].startswith("Cpn Tomato"))
    shop_part = next(s for s in detail["shopOrders"] if any(i["id"] == line["id"] for i in s["items"]))
    claim = call("GET", "CustomerComplaint/Get/" + call("POST", "CustomerComplaint/Create", {"orderId": o1["orderId"], "shopOrderId": shop_part["id"], "reason": "damaged",
                 "items": [{"orderItemId": line["id"], "quantity": 4}]}, token=C), token=C)["claimAmount"]
    check("4 tomatoes: ৳400 less their part of the coupon", claim == round(400 - line["couponDiscount"], 2) and line["couponDiscount"] == 40, claim)

    print("== 5. platform coupon over two shops")
    big = coupon("Admin", A, code=code("BIG"), kind="amount", value=100, minOrderAmount=300, totalLimit=1)
    cart(D, (tomato, 2), (potato, 2))
    plain, q = quote(D, home[D]), quote(D, home[D], code("BIG"))
    check("৳100 off", round(plain["total"] - q["total"], 2) == 100, (plain["total"], q["total"]))
    o2 = order(D, home[D], code("BIG"), q["total"])
    deliver(o2["orderId"], F, G)
    m = money(o2["orderId"])
    check("farmers earn on the full price, the platform pays ৳100", round(m["order_revenue"][0] + m["commission"][0], 2) == 360 and m["coupon_cost"][0] == -100, m)
    check("everything paid out = what the customer paid", split(m) == q["total"], split(m))
    text = call("POST", "AdminCoupon/Save", {"id": big, "title": "Big", "code": code("BIG"), "kind": "amount", "value": 100, "minOrderAmount": 300, "startsAt": iso(-1), "endsAt": iso(5), "totalLimit": 1}, token=A)
    check("list for the admin: used up, ৳100 given", next(c for c in call("POST", "AdminCoupon/GetAll", {"pageSize": 50, "searchValue": code("BIG")}, token=A)["items"])["state"] == "used_up"
          and call("POST", "AdminCoupon/GetAll", {"pageSize": 50, "state": "used_up", "searchValue": code("BIG")}, token=A)["items"][0]["givenAmount"] == 100, text)
    call("POST", "AdminCoupon/Change", {"id": big, "isActive": False, "delete": True}, token=A, expect=400)
    step("a used coupon cannot be deleted (400)")

    print("== 6. free delivery")
    coupon("Admin", A, code=code("FREE"), kind="free_delivery", value=0)
    cart(D, (tomato, 1))
    q = quote(D, home[D], code("FREE"))
    check("the delivery charge is off, the goods stay", q["coupon"]["amount"] == q["deliveryCharge"] > 0 and q["total"] == 100, (q["deliveryCharge"], q["total"]))
    o3 = order(D, home[D], code("FREE"), q["total"])
    deliver(o3["orderId"], F)
    m = money(o3["orderId"])
    check("the rider still earns, the platform pays the charge", m["coupon_cost"][0] == -q["deliveryCharge"] and split(m) == 100, m)

    print("== 7. limits")
    last = coupon("Admin", A, code=code("LAST"), totalLimit=1, value=20)
    totals = {}
    for t in people:
        cart(t, (tomato, 1)); totals[t] = quote(t, home[t], code("LAST"))["total"]
    gate, answers = threading.Barrier(3), []

    def rush(t):
        gate.wait()
        try: answers.append((t, order(t, home[t], code("LAST"), totals[t])))
        except SystemExit as e: answers.append((t, str(e)))

    threads = [threading.Thread(target=rush, args=(t,)) for t in people]
    [t.start() for t in threads]; [t.join() for t in threads]
    won = [a for a in answers if isinstance(a[1], dict)]
    check("three customers want the last use at the same moment: one gets it, the others 409", len(won) == 1 and all(": 409" in a[1] for a in answers if a not in won),
          [a[1] if isinstance(a[1], str) else "ordered" for a in answers])
    loser = next(t for t in people if t != won[0][0])
    check("used up in the quote", "used up" in quote(loser, home[loser], code("LAST"))["coupon"]["problem"])
    call("POST", "CustomerOrder/Cancel", {"orderId": won[0][1]["orderId"], "reason": "Test"}, token=won[0][0])
    check("order cancelled: the use is free again", quote(loser, home[loser], code("LAST"))["coupon"]["amount"] == 20)
    coupon("Admin", A, code=code("ONCE"), perCustomerLimit=1, value=10)
    o4 = order(loser, home[loser], code("ONCE"))
    cart(loser, (tomato, 1))
    check("one use for each customer", "already" in quote(loser, home[loser], code("ONCE"))["coupon"]["problem"])
    coupon("Admin", A, code=code("FIRST"), firstOrderOnly=True)
    fresh = register("CpnCustd", "customer")[1]; at = address(fresh, LAT + 0.02, LON + 0.01)
    cart(fresh, (tomato, 1))
    check("first order only: new customer yes, others no", quote(fresh, at, code("FIRST"))["coupon"]["amount"] == 10
          and "first" in quote(loser, home[loser], code("FIRST"))["coupon"]["problem"])
    coupon(token=F, code=code("ONION"), productIds=[onion], value=50)
    check("only for chosen products", "Not for" in quote(fresh, at, code("ONION"))["coupon"]["problem"])
    coupon(token=F, code=code("SOON"), startsAt=iso(2))
    check("not started yet: says when", "starts on" in quote(fresh, at, code("SOON"))["coupon"]["problem"], quote(fresh, at, code("SOON"))["coupon"]["problem"])
    call("POST", "FarmerCoupon/Change", {"id": ten, "isActive": False}, token=F)
    check("stopped: not usable, not shown", "over" in quote(fresh, at, code("TEN"))["coupon"]["problem"] and code("TEN") not in [c["code"] for c in call("GET", f"PublicCoupon/GetAll?shopId={shop1}")])
    call("POST", "AdminCoupon/Change", {"id": ten, "isActive": True}, token=A)
    check("the admin can start a shop's coupon again", next(c for c in call("POST", "FarmerCoupon/GetAll", {"pageSize": 20}, token=F)["items"] if c["id"] == ten)["isActive"])
    call("POST", "FarmerCoupon/Change", {"id": auto, "isActive": False, "delete": True}, token=F)
    check("an unused one can be deleted", auto not in [c["id"] for c in call("POST", "FarmerCoupon/GetAll", {"pageSize": 20}, token=F)["items"]])

    print("== 8. nothing left to pay")
    coupon("Admin", A, code=code("ALL"), kind="amount", value=100, minOrderAmount=100)
    q = quote(fresh, at, code("ALL"))
    check("goods can be free, never below zero", q["total"] == q["deliveryCharge"], q["total"])
    print(f"\nPASSED {len(results)} checks")
finally:
    for c in platform_coupons: call("POST", "AdminCoupon/Change", {"id": c, "isActive": False}, token=A, expect=(200, 404))
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
