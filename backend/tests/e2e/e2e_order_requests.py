"""Request orders (BR-46) against the local stack: a customer's own list, offers of shops, the order made from one offer.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_order_requests.py "D:/Web Application/keycloak/.env"
Creates three farmers (two near, one 15 km away), a rider and two customers in Sylhet (away from the demo shops) and
delivers one cash order. Shops of an earlier run may still be there (hide_test_shops.py removes them). The expiry part waits up to 70 seconds for the worker.
"""
import threading
from e2e_common import *

LAT, LON = 24.8949, 91.8687
num = lambda text: float(text or 0)
lines = lambda *rows: [{"name": n, "categoryId": c, "unit": u, "quantity": q, "expectedUnitPrice": p} for n, c, u, q, p in rows]


def create(token, address_id, rows, expect=200, locale=None, **more):
    return call("POST", "CustomerOrderRequest/Create", {"target": {"addressId": address_id}, "lines": rows, "clientRequestId": str(uuid.uuid4()), **more},
                token=token, expect=expect, locale=locale)


def open_ids(token):
    return [i["id"] for i in call("POST", "FarmerOrderRequest/Open", {"pageSize": 50}, token=token)["items"]]


def offer(token, request_id, rows, expect=200, note=None, locale=None):
    return call("POST", "FarmerOrderRequest/Quote", {"requestId": request_id, "note": note, "lines":
                [{"requestItemId": i, "quantity": q, "unitPrice": p, "productId": pid} for i, q, p, pid in rows]}, token=token, expect=expect, locale=locale)


def accept(token, request_id, quote_id, total=None, expect=200, method="cash_on_delivery", locale=None):
    return call("POST", "CustomerOrderRequest/AcceptQuote", {"requestId": request_id, "quoteId": quote_id, "expectedTotal": total, "paymentMethod": method},
                token=token, expect=expect, locale=locale)


detail = lambda token, request_id: call("GET", f"CustomerOrderRequest/Get/{request_id}", token=token)
cancel = lambda token, request_id, **k: call("POST", "CustomerOrderRequest/Cancel", {"id": request_id}, token=token, **k)
told = lambda request_no, kind: int(sql(f"""select count(*) from content."Notifications" where "Type"='{kind}' and "Message" like '%{request_no}%'"""))
stock = lambda product_id: num(sql(f"""select "StockQuantity" from catalog."Products" where "Id"='{product_id}'"""))

A = admin_login()
categories = call("GET", "Lookup/Categories")
veg = next(c for c in categories if c["code"] == "vegetables")["value"]
R = None
near = lambda: call("POST", "CustomerOrderRequest/Estimate", {"latitude": LAT + 0.004, "longitude": LON, "lines": lines(("x", veg, "kg", 1, 1))})["shopCount"]
earlier = near()  # shops an earlier run left here
print("== setup: three shops, a rider, two customers")
F, shop1 = approved_farmer(A, "RqFarmA", LAT, LON, percent=10)
G, shop2 = approved_farmer(A, "RqFarmB", LAT + 0.012, LON)
H, shop3 = approved_farmer(A, "RqFarmFar", LAT + 0.135, LON)
R = approved_rider(A, "RqRider", LAT, LON, percent=80)
tomato, eggs = product(F, veg, "Rq Tomato", 60), product(F, veg, "Rq Egg", 12, unit="item")
product(G, veg, "Rq Potato", 30); product(H, veg, "Rq Okra", 40)
C, D = register("RqCustA", "customer")[1], register("RqCustB", "customer")[1]
home, home2 = address(C, LAT + 0.004, LON), address(D, LAT + 0.004, LON)
try:
    print("== 1. estimate, also for a guest")
    want = lines(("Small potatoes", veg, "kg", 5, 30), ("Tomatoes", veg, "kg", 2, 60))
    e = call("POST", "CustomerOrderRequest/Estimate", {"latitude": LAT + 0.004, "longitude": LON, "lines": want})
    check("goods, two shops, delivery from-to", e["subtotal"] == 270 and e["shopCount"] == earlier + 2 and 0 < e["deliveryMin"] <= e["deliveryMax"], e)
    far = call("POST", "CustomerOrderRequest/Estimate", {"latitude": 21.0, "longitude": 90.5, "lines": want})
    check("nobody near: no shops, no charge", far["shopCount"] == 0 and far["deliveryMax"] == 0)
    one = call("POST", "CustomerOrderRequest/Estimate", {"latitude": LAT + 0.004, "longitude": LON, "lines": want, "shopId": shop1})
    check("one shop: one charge", one["shopCount"] == 1 and one["deliveryMin"] == one["deliveryMax"], one["deliveryMin"])
    call("POST", "CustomerOrderRequest/Estimate", {"latitude": LAT, "longitude": LON, "lines": lines(("x", veg, "kg", 0, 1))}, expect=422)

    print("== 2. sending the list")
    same = str(uuid.uuid4()); both = []
    threads = [threading.Thread(target=lambda: both.append(create(C, home, want, note="Fresh please", clientRequestId=same))) for _ in range(4)]
    [t.start() for t in threads]; [t.join() for t in threads]
    rq = both[0]
    check("sent four times at once: one request", len(both) == 4 and len(set(both)) == 1)
    d = detail(C, rq)
    check("open, both lines, address kept", d["status"] == "open" and [i["name"] for i in d["items"]] == ["Small potatoes", "Tomatoes"] and d["address"]["district"], d["requestNo"])
    check("both near shops are told, the far one not", told("Small potatoes, Tomatoes", "order_request_new") >= 2 and rq not in open_ids(H))
    nowhere = {"latitude": 21.0, "longitude": 90.5, "recipientName": "A", "recipientPhone": "01700000001", "address": {"district": "Barguna", "area": "Sea", "addressLine": "1"}}
    r = create(C, None, want, expect=400, locale="bn", target=nowhere)
    check("no shop near: refused in Bangla", "দোকান" in json.dumps(r, ensure_ascii=False))
    check("too many lines", "20" in json.dumps(create(C, home, want * 11, expect=400)))
    call("GET", f"CustomerOrderRequest/Get/{rq}", token=D, expect=404)

    print("== 3. what the shops see")
    seen = next(i for i in call("POST", "FarmerOrderRequest/Open", {"pageSize": 50}, token=F)["items"] if i["id"] == rq)
    text = json.dumps(seen)
    check("list, area and distance, but no name, phone or street", seen["distanceKm"] < 1 and seen["expectedSubtotal"] == 270 and "recipient" not in text and "addressLine" not in text and "017" not in text, seen["distanceKm"])
    pot, tom = [i["id"] for i in seen["items"]]
    offer(F, rq, [(pot, 6, 30, None)], expect=400)
    offer(F, rq, [(tom, 2, 60, eggs)], expect=400)
    offer(F, rq, [(str(uuid.uuid4()), 1, 60, None)], expect=400)
    offer(F, rq, [(tom, 1, 60, None), (tom, 1, 60, None)], expect=422)
    call("GET", f"FarmerOrderRequest/Get/{rq}", token=H, expect=404)
    offer(H, rq, [(pot, 5, 20, None)], expect=404)
    step("too much, wrong unit, unknown line, same line twice, far shop: refused")

    print("== 4. offers")
    first = offer(F, rq, [(pot, 5, 28, None), (tom, 2, 55, tomato)], note="Picked this morning")
    check("offer: goods + delivery worked out by the system", first["subtotal"] == 250 and first["total"] == 250 + first["deliveryCharge"] and first["deliveryCharge"] == one["deliveryMin"], first["total"])
    second = offer(G, rq, [(pot, 5, 25, None)])
    d = detail(C, rq)
    check("customer sees both, cheapest first", d["status"] == "quoted" and [q["id"] for q in d["quotes"]] == [second["id"], first["id"]] and len(d["quotes"][0]["items"]) == 1)
    listed = call("POST", "CustomerOrderRequest/GetAll", {"pageSize": 10}, token=C)["items"][0]
    check("list: two offers and the best total", listed["quoteCount"] == 2 and listed["bestTotal"] == second["total"])
    check("answered requests leave the open list", rq not in open_ids(F) and rq not in open_ids(G))
    check("customer told about each offer", told(d["requestNo"], "order_request_quoted") >= 2)
    changed = offer(F, rq, [(pot, 5, 27, None), (tom, 2, 55, tomato)])
    check("a new price replaces the old one", changed["id"] == first["id"] and changed["subtotal"] == 245 and len(changed["items"]) == 2)
    r = accept(C, rq, first["id"], total=first["total"], expect=409, locale="bn")
    check("price changed meanwhile: customer has to look again", "অফার" in json.dumps(r, ensure_ascii=False))
    accept(D, rq, first["id"], expect=404)

    print("== 5. accepting makes a normal order")
    before, orders = stock(tomato), []
    threads = [threading.Thread(target=lambda: orders.append(accept(C, rq, first["id"], total=changed["total"]))) for _ in range(4)]
    [t.start() for t in threads]; [t.join() for t in threads]
    o = orders[0]
    check("pressed four times: one order", len(orders) == 4 and len({x["orderId"] for x in orders}) == 1 and o["status"] == "placed", o["orderNo"])
    check("stock taken once, only for the chosen product", stock(tomato) == before - 2, stock(tomato))
    d = detail(C, rq)
    check("request ordered, the other offer not chosen", d["status"] == "accepted" and d["orderNo"] == o["orderNo"] and {q["status"] for q in d["quotes"]} == {"accepted", "lost"})
    accept(C, rq, second["id"], expect=409)
    offer(G, rq, [(pot, 5, 20, None)], expect=409)
    cancel(C, rq, expect=409)
    part = shop_order(F, o["orderId"])
    check("shop: already accepted, clock for fresh goods runs", part["status"] == "preparing" and part["acceptedAt"] and part["handOverBy"] and part["subtotal"] == 245)
    mine = call("POST", "FarmerOrderRequest/MyQuotes", {"pageSize": 10}, token=F)["items"][0]
    theirs = call("POST", "FarmerOrderRequest/MyQuotes", {"pageSize": 10}, token=G)["items"][0]
    check("only the chosen shop gets the order link", mine["orderId"] == o["orderId"] and theirs["orderId"] is None and theirs["myQuote"]["status"] == "lost")
    check("messages: accepted once, not chosen once", told(d["requestNo"], "order_request_accepted") >= 1 and told(d["requestNo"], "order_request_quote_lost") >= 1)
    run = wait_for(lambda: offer_of(R), 60)
    check("rider search starts by itself", run is not None and run["orderNo"] == o["orderNo"])
    delivery = call("POST", f"RiderOffer/Accept/{run['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part['shopOrderId']}", token=F)
    code = sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{o['orderId']}'""")
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code}, token=R)
    done = call("GET", f"CustomerOrder/Get/{o['orderId']}", token=C)
    check("delivered; the line without a product is shown too", done["status"] == "delivered" and "Small potatoes" in json.dumps(done))
    earning = num(sql(f"""select "FarmerEarning" from sales."ShopOrders" where "OrderId"='{o['orderId']}'"""))
    check("farmer earns 90 % of the goods", earning == 220.5, earning)
    call("POST", "AdminReport/Data", {"report": "products"}, token=A, expect=(200, 400, 404, 422))

    print("== 6. only one shop asked, declining, cancelling")
    only = create(D, home2, lines(("Green chilli", None, "kg", 1, 100)), shopId=shop1)
    check("only the chosen shop sees it", only in open_ids(F) and only not in open_ids(G) and next(i for i in call("POST", "FarmerOrderRequest/Open", {}, token=F)["items"] if i["id"] == only)["onlyMyShop"])
    chilli = detail(D, only)["items"][0]["id"]
    offer(G, only, [(chilli, 1, 90, None)], expect=404)
    call("POST", "FarmerOrderRequest/Decline", {"requestId": only}, token=F)
    check("declined: gone from the list, the customer sees no offer", only not in open_ids(F) and detail(D, only)["quotes"] == [] and detail(D, only)["status"] == "open")
    offer(F, only, [(chilli, 1, 90, None)])
    check("a shop that declined may still send an offer", len(detail(D, only)["quotes"]) == 1)
    cancel(D, only)
    mixed = create(D, home2, want)
    potato2, tomato2 = [i["id"] for i in detail(D, mixed)["items"]]
    q = offer(F, mixed, [(potato2, 1, 30, None), (tomato2, 2, 60, tomato)])
    order = accept(D, mixed, q["id"], total=q["total"])
    taken = stock(tomato)
    call("POST", "AdminOrder/Cancel", {"orderId": order["orderId"], "reason": "Test"}, token=A)
    check("order cancelled: the product goes back to stock, the free line is no problem", taken == before - 4 and stock(tomato) == before - 2)
    free = create(D, home2, lines(("Any fruit", None, "kg", 1, 100)))
    check("no category: every near shop sees it", free in open_ids(F) and free in open_ids(G))
    create(D, home2, want); create(D, home2, want)
    check("three open requests are the most", "highest" in json.dumps(create(D, home2, want, expect=409)))
    cancel(D, free)
    check("cancelled: gone for the shops", free not in open_ids(F) and detail(D, free)["status"] == "cancelled")
    tomatoes = create(D, home2, lines(("Tomatoes", veg, "kg", 60, 50)))
    line = detail(D, tomatoes)["items"][0]["id"]
    big = offer(F, tomatoes, [(line, 60, 50, tomato)])
    r = accept(D, tomatoes, big["id"], expect=409)
    check("not enough stock: clear message, request stays open", "sold" in json.dumps(r) and detail(D, tomatoes)["status"] == "quoted" and stock(tomato) == before - 2)

    print("== 7. admin")
    found = call("POST", "AdminOrderRequest/GetAll", {"searchValue": d["requestNo"]}, token=A)
    check("search by number", found["totalCount"] == 1 and found["items"][0]["customerName"])
    call("POST", "AdminOrderRequest/Cancel", {"id": tomatoes}, token=A, expect=422)
    call("POST", "AdminOrderRequest/Cancel", {"id": tomatoes, "reason": "Test over"}, token=A)
    ended = call("GET", f"AdminOrderRequest/Get/{tomatoes}", token=A)
    check("ended by the admin with the reason; customer and shop told", ended["status"] == "cancelled" and ended["cancelReason"] == "Test over" and told(ended["requestNo"], "order_request_cancelled") >= 2)
    call("POST", "AdminOrderRequest/GetAll", {}, token=C, expect=403)

    print("== 8. time over (worker)")
    late = create(C, home, want); again = create(C, home, want)
    a1 = [i["id"] for i in detail(C, late)["items"]]; a2 = [i["id"] for i in detail(C, again)["items"]]
    q1 = offer(F, late, [(a1[0], 5, 20, None)]); offer(F, again, [(a2[0], 5, 20, None)])
    sql(f"""update sales."OrderRequestQuotes" set "ValidUntil"=now()-interval '1 minute' where "OrderRequestId" in ('{late}','{again}')""")
    sql(f"""update sales."OrderRequests" set "ExpiresAt"=now()-interval '1 minute' where "Id"='{late}'""")
    accept(C, late, q1["id"], expect=409)
    check("the worker ends it", wait_for(lambda: detail(C, late)["status"] == "expired", 75))
    check("the other one waits for shops again", wait_for(lambda: detail(C, again)["status"] == "open", 10) and detail(C, again)["quotes"][0]["status"] == "expired" and again in open_ids(F))
    check("the customer is told", told(detail(C, late)["requestNo"], "order_request_expired") == 1)
    print(f"\nPASSED {len(results)} checks")
finally:
    for t in (C, D):
        for i in call("POST", "CustomerOrderRequest/GetAll", {"pageSize": 50}, token=t)["items"]:
            if i["status"] in ("open", "quoted"): cancel(t, i["id"], expect=(200, 409))
    for row in sql(f"""select so."OrderId" from sales."ShopOrders" so join sales."Orders" o on o."Id"=so."OrderId" where so."ShopId" in ('{shop1}','{shop2}')
                       and o."Status" not in ('delivered','cancelled')""").splitlines():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))  # the next rider here must not get it
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
