"""VIP customers of a shop (BR-94) against the local stack: by hand, by the shop's rule, and coupons only for them.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_vip.py "D:/Web Application/keycloak/.env"
Creates two farmers, a rider and three customers in Barishal (away from the demo shops) and delivers one cash order.
About a minute.
"""
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 22.7010, 90.3535
iso = lambda days: (datetime.now(timezone.utc) + timedelta(days=days)).strftime("%Y-%m-%dT%H:%M:%SZ")
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in json.dumps(value, ensure_ascii=False))
CODE = f"VIP{stamp[-6:]}"
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]

people = lambda token, **q: call("POST", "FarmerCustomer/GetAll", {"pageSize": 50, **q}, token=token)
row = lambda token, name: next((c for c in people(token)["items"] if c["name"].startswith(name)), None)
rule = lambda orders=None, spend=None, token=None, expect=200, locale=None: call("POST", "FarmerCustomer/SaveRule", {"minOrders": orders, "minSpend": spend}, token=token or F, expect=expect, locale=locale)
vip = lambda customer, on, token=None, expect=200, locale=None, note=None: call("POST", "FarmerCustomer/SetVip", {"customerId": customer, "isVip": on, "note": note}, token=token or F, expect=expect, locale=locale)
for_me = lambda token=None: call("GET", f"PublicShop/Get/{shop}", token=token)["isVipForMe"]
codes = lambda token=None: [c["code"] for c in call("GET", f"PublicCoupon/GetAll?shopId={shop}", token=token)]


def cart(token):
    call("POST", "CustomerCart/Clear", token=token)
    call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 2, "increment": False}, token=token)


def quote(token, code=None, locale=None):
    return call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home[token]}, "couponCode": code}, token=token, locale=locale)


def order(token, code=None, total=None, expect=200):
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home[token]}, "paymentMethod": "cash_on_delivery", "couponCode": code,
                                                       "expectedTotal": total, "clientRequestId": str(uuid.uuid4())}, token=token, expect=expect)


def coupon(who="Farmer", token=None, expect=200, locale=None, **values):
    return call("POST", f"{who}Coupon/Save", {"title": "For VIPs", "titleBn": "ভিআইপিদের জন্য", "kind": "percent", "value": 10, "minOrderAmount": 0, "isPublic": True, "startsAt": iso(-1),
                                               "endsAt": iso(5), "isActive": True, "perCustomerLimit": None, "code": CODE, **values}, token=token, expect=expect, locale=locale)


R = shop = None
try:
    print("== setup: two shops, a rider, three customers")
    F, shop = approved_farmer(A, "VipFarmA", LAT, LON)
    G, other = approved_farmer(A, "VipFarmB", LAT + 0.004, LON)
    R = approved_rider(A, "VipRider", LAT, LON)
    tomato = product(F, veg, "Vip Tomato", 100)
    C, D, E = (register(f"VipCust{n}", "customer")[1] for n in "abc")
    home = {t: address(t, LAT + 0.01, LON) for t in (C, D, E)}
    ids = {n: sql(f"""select "Id" from identity."UserProfiles" where "Email"='vipcust{n}.{stamp}@test.organicoption.local'""") for n in "abc"}

    print("== 1. the list of the shop's customers")
    check("nobody yet, no rule yet", people(F)["totalCount"] == 0 and call("GET", "FarmerCustomer/GetRule", token=F) == {"minOrders": None, "minSpend": None, "days": 90})
    for t in (C, D): cart(t)
    first, second = order(C), order(D)
    c = row(F, "VipCusta")
    check("who ordered is in it, with orders and goods amount", people(F)["totalCount"] == 2 and c["orderCount"] == 1 and c["goodsAmount"] == 200 and c["recentOrderCount"] == 0, c)
    text = json.dumps(people(F)).lower()
    check("no phone, e-mail or address", not any(x in text for x in ("01711000000", "@", "phone", "mail", "road", "house", "address")), sorted(c))
    check("search by name", [x["customerId"] for x in people(F, searchValue="custB")["items"]] == [ids["b"]])
    check("newest order first", people(F, sortBy="last_order")["items"][0]["customerId"] == ids["b"])
    check("another shop sees nobody", people(G)["totalCount"] == 0)
    call("POST", "FarmerCustomer/GetAll", {}, token=C, expect=403); call("POST", "FarmerCustomer/GetAll", {}, expect=401)
    step("customer 403, guest 401")

    print("== 2. by hand")
    r = vip(ids["c"], True, expect=404, locale="bn"); check("somebody who never ordered here: refused in Bangla", bangla(r), r["errorMessage"])
    vip(ids["a"], True, token=G, expect=404); step("another shop cannot use this customer either")
    check("not VIP at first", not for_me(C) and not for_me())
    vip(ids["a"], True, note="Buys every week")
    c = row(F, "VipCusta")
    check("added: VIP with the note", c["isVip"] and c["setByHand"] is True and c["note"] == "Buys every week")
    check("the shop page says so to this customer only", for_me(C) and not for_me(D) and not for_me())
    check("VIP of this shop only", not call("GET", f"PublicShop/Get/{other}", token=C)["isVipForMe"])
    check("filter VIP", [x["customerId"] for x in people(F, vipOnly=True)["items"]] == [ids["a"]])
    marks = {i["orderId"]: i["isVipCustomer"] for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F)["items"]}
    check("the board marks the order of the VIP only", marks == {first["orderId"]: True, second["orderId"]: False}, list(marks.values()))
    board = json.dumps(call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F))
    check("the board does not give the customer's id", ids["a"] not in board and "customerId" not in board)

    print("== 3. a coupon for VIPs")
    r = coupon(token=F, vipOnly=True, firstOrderOnly=True, expect=422, locale="bn"); check("not together with first order only", bangla(r), r["errorMessage"])
    made = coupon(token=F, vipOnly=True)
    check("saved and marked in the farmer's list", next(x for x in call("POST", "FarmerCoupon/GetAll", {"pageSize": 20}, token=F)["items"] if x["id"] == made)["vipOnly"])
    check("in the shop only the VIP sees it", codes(C) == [CODE] and codes(D) == [] and codes() == [])
    for t in (C, D): cart(t)
    mine = lambda t: [x["code"] for x in call("GET", "CustomerCoupon/ForMyCart", token=t) if x["code"] == CODE]
    check("also at checkout", mine(C) == [CODE] and mine(D) == [])
    q, no = quote(C, CODE), quote(D, CODE)
    check("10 % for the VIP", q["coupon"]["amount"] == 20 and q["coupon"]["problem"] is None, q["total"])
    check("typed by somebody else: a reason, the full price", "VIP" in no["coupon"]["problem"] and no["couponDiscount"] == 0, no["coupon"]["problem"])
    check("... in Bangla", bangla(quote(D, CODE, locale="bn")["coupon"]["problem"]))
    order(D, CODE, no["total"], expect=409); step("the order is refused too (409)")
    vip(ids["a"], False); order(C, CODE, q["total"], expect=409)
    step("taken out between the price and the order: refused (409)")
    vip(ids["a"], True); used = order(C, CODE, q["total"])
    check("the order of the VIP keeps the discount", call("GET", f"CustomerOrder/Get/{used['orderId']}", token=C)["couponDiscount"] == 20)
    big = coupon("Admin", A, code=CODE + "P", vipOnly=True, isPublic=False, isActive=False)
    check("a coupon of the platform is never for VIPs only", not next(x for x in call("POST", "AdminCoupon/GetAll", {"pageSize": 20, "searchValue": CODE + "P"}, token=A)["items"] if x["id"] == big)["vipOnly"])
    call("POST", "AdminCoupon/Change", {"id": big, "delete": True}, token=A)

    print("== 4. the shop's rule")
    for bad in ((0, None), (None, 0), (1001, None)): r = rule(*bad, expect=422, locale="bn")
    check("wrong numbers refused in Bangla", bangla(r), r["errorMessage"])
    rule(1, None)
    check("one order: an order on the way does not count", not row(F, "VipCustb")["isVip"])
    part = shop_order(F, second["orderId"])
    call("POST", f"FarmerOrder/Accept/{part['shopOrderId']}", token=F)
    offer = wait_for(lambda: offer_of(R), 60)
    check("rider got the offer", offer is not None and offer["orderNo"] == second["orderNo"])
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part['shopOrderId']}", token=F)
    otp = sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{second['orderId']}'""")
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": otp}, token=R)
    d = row(F, "VipCustb")
    check("delivered: VIP by the rule", d["isVip"] and d["setByHand"] is None and d["recentOrderCount"] == 1 and d["recentGoodsAmount"] == 200 and for_me(D), d)
    rule(None, 201); check("৳200 is less than ৳201", not row(F, "VipCustb")["isVip"])
    rule(None, 200); check("exactly ৳200 is enough", row(F, "VipCustb")["isVip"])
    rule(5, 200); check("one of the two is enough", row(F, "VipCustb")["isVip"] and codes(D) == [CODE])
    saved = call("GET", "FarmerCustomer/GetRule", token=F)
    check("the rule is kept", saved["minOrders"] == 5 and saved["minSpend"] == 200)
    vip(ids["b"], False)
    check("removed by hand: stays out, also with the rule met", not row(F, "VipCustb")["isVip"] and row(F, "VipCustb")["setByHand"] is False and not for_me(D) and codes(D) == [])
    vip(ids["b"], True)
    check("added again", for_me(D))
    sql(f"""delete from shop."ShopVipCustomers" where "ShopId"='{shop}' and "CustomerId"='{ids['b']}'""")
    age = lambda days: sql(f"""update sales."Orders" set "DeliveredAt"=now()-interval '{days} days' where "Id"='{second['orderId']}'""")
    age(89); check("89 days ago still counts", row(F, "VipCustb")["isVip"])
    age(91); check("91 days ago does not", not row(F, "VipCustb")["isVip"] and row(F, "VipCustb")["goodsAmount"] == 200)
    age(0); rule()
    check("no rule: only those added by hand", [x["customerId"] for x in people(F, vipOnly=True)["items"]] == [ids["a"]])
    for o in (first, used): call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "Test over"}, token=A)
    c = row(F, "VipCusta")
    check("all orders cancelled: still in the list, so the farmer can take the VIP away", c and c["isVip"] and c["orderCount"] == 0 and c["lastOrderAt"] is None)
    print(f"\nPASSED {len(results)} checks")
finally:
    if shop:
        for left in sql(f"""select so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId"='{shop}' and x."Status" not in ('delivered','cancelled')""").splitlines():
            call("POST", "AdminOrder/Cancel", {"orderId": left, "reason": "Test over"}, token=A, expect=(200, 400))
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
