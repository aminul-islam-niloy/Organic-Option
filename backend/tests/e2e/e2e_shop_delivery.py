"""BR-105 against the local stack: a list for one shop and a chosen time, for the shops of a hub or for nobody in particular,
the list that becomes the shop's order at once, and an order the shop brings itself.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_shop_delivery.py "D:/Web Application/keycloak/.env" [keep]
Creates two farmers, a customer and a hub in Bogura (away from the demo shops); takes about 15 seconds. The hub is closed and
the shops are suspended at the end; with `keep` they stay for a look in the browser (then run hide_test_shops.py and close the hub).
"""
from e2e_common import *

LAT, LON = 24.8465, 89.3773
KEEP = "keep" in sys.argv[2:]
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
want = lambda q=3, p=60: [{"name": "Tomatoes", "categoryId": veg, "unit": "kg", "quantity": q, "expectedUnitPrice": p}]
money = lambda part, owner: float(sql(f"""select coalesce(sum(t."Amount"),0) from finance."WalletTransactions" t join finance."Wallets" w on w."Id"=t."WalletId"
                                          where t."ReferenceId"='{part}' and w."OwnerType"='{owner}'""") or 0)
told = lambda no, kind: int(sql(f"""select count(*) from content."Notifications" where "Type"='{kind}' and "Message" like '%{no}%'"""))

print("== setup: two shops (one 14 km away), a hub, a customer")
F, shop = approved_farmer(A, "SdFarm", LAT, LON, percent=10)
G, far = approved_farmer(A, "SdFarmFar", LAT + 0.126, LON)
tomato = product(F, veg, "Sd Tomato", 60); product(G, veg, "Sd Tomato", 60)
C = register("SdCust", "customer")[1]
home = address(C, LAT + 0.009, LON)
hub = call("POST", "AdminHub/Save", {"name": f"Sd Hub {stamp}", "nameBn": f"এসডি হাব {stamp}", "contactPhone": "01700000022",
                                     "address": {"district": "Bogura", "area": "Test area", "addressLine": "Road 9"},
                                     "latitude": LAT + 0.02, "longitude": LON, "opensAt": "07:00:00", "closesAt": "20:00:00", "isActive": True}, token=A)
call("POST", "AdminHub/SetForShop", {"shopId": far, "hubId": hub}, token=A)


def create(expect=200, rows=None, **more):
    return call("POST", "CustomerOrderRequest/Create", {"target": {"addressId": home}, "lines": rows or want(), "clientRequestId": str(uuid.uuid4()), **more}, token=C, expect=expect)


mine = lambda rq: call("GET", f"CustomerOrderRequest/Get/{rq}", token=C)
order = lambda oid: call("GET", f"CustomerOrder/Get/{oid}", token=C)
card = lambda part: call("GET", f"FarmerOrder/Get/{part}", token=F)
asked = lambda token: [i["id"] for i in call("POST", "FarmerOrderRequest/Open", {"pageSize": 50}, token=token)["items"]]


def offer(token, rq, price=60, q=3, way=None, pid=None):
    line = call("GET", f"FarmerOrderRequest/Get/{rq}", token=token)["items"][0]["id"]
    return call("POST", "FarmerOrderRequest/Quote", {"requestId": rq, "way": way, "lines": [{"requestItemId": line, "quantity": q, "unitPrice": price, "productId": pid}]}, token=token)


try:
    print("== 1. what can be chosen")
    o = call("GET", f"CustomerOrderRequest/Options?latitude={LAT + 0.009}&longitude={LON}")
    slot = next((d["day"], s) for d in o["days"] for s in d["slots"] if s["isAvailable"])
    slot, when = {"slotId": slot[1]["slotId"], "day": slot[0]}, slot[1]
    check("times and the hub with its shop, for a guest too", when and next(h for h in o["hubs"] if h["id"] == hub)["shopCount"] == 1, when["startsAt"])
    create(expect=422, shopId=shop, hubId=hub); create(expect=422, orderDirectly=True); step("shop and hub together, and 'directly' without a shop, are refused")

    print("== 2. nobody chosen: shops nearby, as before")
    rq = create()
    check("the near shop is asked, the far one not", rq in asked(F) and rq not in asked(G))
    call("POST", "CustomerOrderRequest/Cancel", {"id": rq}, token=C)

    print("== 3. one shop, a chosen time, an order at once")
    rq = create(shopId=shop, orderDirectly=True, slot=slot)
    seen = call("GET", f"FarmerOrderRequest/Get/{rq}", token=F)
    check("the farmer sees the time and that a yes makes the order", seen["slotStart"] == when["startsAt"] and seen["orderDirectly"] and seen["onlyMyShop"] and seen["canDeliverMyself"])
    check("dearer than asked: only an offer", offer(F, rq, price=61, pid=tomato)["status"] == "sent" and mine(rq)["orderId"] is None)
    q = offer(F, rq, way="shop_delivers", pid=tomato); r = mine(rq)
    check("as asked: accepted and ordered in one step", q["status"] == "accepted" and r["status"] == "accepted" and r["orderId"], q["status"])
    x = order(r["orderId"]); part = x["shopOrders"][0]["id"]
    check("cash order for the chosen time, brought by the shop", x["paymentMethod"] == "cash_on_delivery" and x["slotStart"] == when["startsAt"] and x["deliveredByShop"] and x["slotSaving"] > 0, x["orderNo"])
    check("the customer is told", told(x["orderNo"], "order_request_ordered") >= 1)
    call("POST", f"FarmerOrder/StartDelivery/{part}", token=F, expect=400); step("leaving long before the time is refused")
    call("POST", "AdminOrder/Cancel", {"orderId": x["id"], "reason": "Test over"}, token=A)

    print("== 4. the shop brings it")
    rq = create(shopId=shop, orderDirectly=True); offer(F, rq, pid=tomato, way="shop_delivers"); oid = mine(rq)["orderId"]; x = order(oid); part = x["shopOrders"][0]["id"]
    d = card(part)
    check("address, phone and cash for the farmer, never the code", d["delivery"]["cashToCollect"] == x["total"] and d["delivery"]["recipientPhone"] and x["deliveryOtp"] not in json.dumps(d), d["delivery"]["cashToCollect"])
    call("POST", f"FarmerOrder/StartDelivery/{part}", token=F)
    check("the customer sees it is on the way", order(oid)["status"] == "on_delivery" and order(oid)["deliveryOtp"])
    wrong = "2222" if x["deliveryOtp"] == "1111" else "1111"
    call("POST", "FarmerOrder/ConfirmDelivery", {"shopOrderId": part, "otp": wrong}, token=F, expect=422); step("a wrong code is refused")
    call("POST", "FarmerOrder/ConfirmDelivery", {"shopOrderId": part, "otp": x["deliveryOtp"]}, token=F)
    x = order(oid)
    check("delivered and paid", x["status"] == "delivered" and x["paymentStatus"] == "paid")
    goods, charge = x["subtotal"] * 0.9, x["deliveryCharge"]; share = card(part)["deliveryEarning"]
    check("wallet: goods without commission + delivery share - cash kept", abs(money(part, "farmer") - (goods + share - x["total"])) < 0.02, (money(part, "farmer"), goods, share, x["total"]))
    check("the platform has the rest", abs(money(part, "platform") - (x["subtotal"] * 0.1 + charge - share)) < 0.02, money(part, "platform"))

    print("== 5. it did not work: a rider takes over")
    rq = create(shopId=shop, orderDirectly=True); offer(F, rq, pid=tomato); oid = mine(rq)["orderId"]; part = order(oid)["shopOrders"][0]["id"]
    check("without a choice a rider comes", not order(oid)["deliveredByShop"])
    call("POST", "FarmerOrder/SetDeliveryWay", {"shopOrderId": part, "way": "shop_delivers"}, token=F); call("POST", f"FarmerOrder/StartDelivery/{part}", token=F)
    call("POST", "FarmerOrder/DeliveryFailed", {"shopOrderId": part, "reason": "Nobody at home"}, token=F)
    check("failed, no money moved", order(oid)["status"] == "delivery_failed" and money(part, "farmer") == 0)
    call("POST", "AdminOrder/Redispatch", {"orderId": oid}, token=A)
    check("the admin sends a rider", order(oid)["status"] == "placed" and not order(oid)["deliveredByShop"])

    print("== 6. the shops of a hub")
    rq = create(hubId=hub, slot=slot)
    check("the hub's shop is asked although it is far, the near one not", rq in asked(G) and rq not in asked(F))
    q = offer(G, rq); check("it comes through the hub, cheaper for the chosen time", q["deliveryWay"] == "bring_to_hub" and q["slotSaving"] > 0, q["slotSaving"])
    oid = call("POST", "CustomerOrderRequest/AcceptQuote", {"requestId": rq, "quoteId": q["id"], "paymentMethod": "cash_on_delivery"}, token=C)["orderId"]
    check("the order knows hub and time", order(oid)["shopOrders"][0]["hubName"] and order(oid)["slotStart"] == when["startsAt"])
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    for i in call("POST", "CustomerOrderRequest/GetAll", {"pageSize": 50}, token=C)["items"]:
        if i["status"] in ("open", "quoted"): call("POST", "CustomerOrderRequest/Cancel", {"id": i["id"]}, token=C, expect=(200, 409))
    for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId" in ('{shop}','{far}') and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    if not KEEP:
        call("POST", "AdminHub/SetForShop", {"shopId": far, "hubId": None}, token=A)
        call("POST", "AdminHub/Save", {"id": hub, "name": f"Sd Hub {stamp}", "nameBn": f"এসডি হাব {stamp}", "contactPhone": "01700000022",
                                       "address": {"district": "Bogura", "area": "Test area", "addressLine": "Road 9"},
                                       "latitude": LAT + 0.02, "longitude": LON, "opensAt": "07:00:00", "closesAt": "20:00:00", "isActive": False}, token=A, expect=(200, 400))
        for s in (shop, far): call("POST", "AdminShop/SetStatus", {"shopId": s, "status": "suspended", "reason": "Test shop"}, token=A)
