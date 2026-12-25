"""BR-101 and BR-102 against the local stack: changes a phone made without internet, and a delivery confirmed later.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_offline_sync.py "D:/Web Application/keycloak/.env"
Creates a farmer, a second farmer, a rider and two customers in Dinajpur (away from the demo shops); takes about 30 seconds.
At the end open test orders are cancelled, the shift ends and the shops are suspended.
"""
import threading
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 25.6217, 88.6354
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in value or "")
ago = lambda minutes: (datetime.now(timezone.utc) - timedelta(minutes=minutes)).isoformat()
at = lambda text: datetime.fromisoformat(text.replace("Z", "+00:00"))
close = lambda text, minutes: abs((at(text) - datetime.now(timezone.utc)).total_seconds() + minutes * 60) < 60
op = lambda kind, payload, key=None, when=0: {"operationId": key or str(uuid.uuid4()), "kind": kind, "occurredAt": ago(when), "payload": payload}


def push(token, *operations, locale=None, expect=200):
    return call("POST", "Sync/Push", {"deviceId": f"live-{stamp}", "operations": list(operations)}, token=token, locale=locale, expect=expect)


one = lambda token, *a, **k: push(token, op(*a, **k))[0]
goods = lambda pid: call("GET", f"FarmerProduct/Get/{pid}", token=F)
order = lambda token, oid: call("GET", f"CustomerOrder/Get/{oid}", token=token)
money = lambda d, oid, part: float(sql(f"""select coalesce(sum("Amount"),0) from finance."WalletTransactions" where "ReferenceId" in ('{d}','{oid}','{part}')"""))


def on_the_way(customer, home):
    """An order with the rider; it is moved back three hours, so there is time for a phone without internet."""
    o = place(customer, onion, home); part = shop_order(F, o["orderId"])["shopOrderId"]
    call("POST", f"FarmerOrder/Accept/{part}", token=F)
    offer = wait_for(lambda: offer_of(R), 75)
    check("the rider got the offer", offer and offer["orderNo"] == o["orderNo"], o["orderNo"])
    d = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    sql(f"""update sales."Orders" set "PlacedAt"=now()-interval '3 hours' where "Id"='{o['orderId']}'""")
    sql(f"""update delivery."Deliveries" set "AssignedAt"=now()-interval '3 hours' where "Id"='{d}'""")
    return o, part, d


print("== setup: two farmers, a rider, two customers")
F, shop = approved_farmer(A, "OffFarm", LAT, LON, percent=10)
G, other = approved_farmer(A, "OffFarmTwo", LAT + 0.3, LON)
R = approved_rider(A, "OffRider", LAT + 0.002, LON, percent=80)
C, X = register("OffCust", "customer")[1], register("OffCustTwo", "customer")[1]
home, homeX = address(C, LAT + 0.02, LON), address(X, LAT + 0.021, LON)
onion, foreign = product(F, veg, "Off Onion", 60), product(G, veg, "Off Potato", 40)
try:
    print("== 1. a change counts once")
    key, answers = str(uuid.uuid4()), []
    taps = [threading.Thread(target=lambda: answers.append(push(F, op("product_stock", {"productId": onion, "difference": 5, "note": "Harvest"}, key))[0])) for _ in range(2)]
    [t.start() for t in taps]; [t.join() for t in taps]
    check("the same number twice at once: applied once", sorted(a["status"] for a in answers) == ["already_applied", "applied"] and goods(onion)["stockQuantity"] == 55, goods(onion)["stockQuantity"])
    check("another person with this number gets nothing", one(G, "product_stock", {"productId": foreign, "difference": 5}, key)["status"] == "rejected")

    print("== 2. two phones and a customer")
    price = lambda was, now, *more: {"productId": onion, "changes": [{"field": "unitPrice", "was": was, "is": now}, *more]}
    check("first phone: 60 becomes 70", one(F, "product_update", price(60, 70))["status"] == "applied")
    bought = place(X, onion, homeX, 3)
    second = push(F, op("product_update", price(60, 80, {"field": "description", "was": "", "is": "Fresh from the field"})), op("product_stock", {"productId": onion, "difference": -2}))
    fields = second[0]["current"]["fields"]
    check("second phone: the price is a question, the text is saved", second[0]["status"] == "conflict" and len(fields) == 1 and (fields[0]["server"], fields[0]["was"], fields[0]["is"]) == (70, 60, 80)
          and goods(onion)["description"] == second[0]["current"]["values"]["description"] == "Fresh from the field", second[0]["message"])
    check("the stock counts all three", second[1]["current"]["stockQuantity"] == goods(onion)["stockQuantity"] == 55 - 3 - 2, second[1]["current"]["stockQuantity"])
    check("the farmer chose: now it is 80", one(F, "product_update", price(70, 80))["status"] == "applied" and goods(onion)["unitPrice"] == 80)
    call("POST", "CustomerOrder/Cancel", {"orderId": bought["orderId"], "reason": "Not needed"}, token=X)

    print("== 3. new, foreign and broken")
    key, body = str(uuid.uuid4()), {"product": {"name": f"Off Spinach {stamp}", "categoryId": veg, "unit": "kg", "unitPrice": 30, "stockQuantity": 4, "minOrderQuantity": 1, "expiresAt": ago(-2880)}}
    mixed = push(F, op("product_update", {"productId": foreign, "changes": [{"field": "unitPrice", "was": 40, "is": 1}]}), op("product_stock", {"productId": "x"}),
                 op("order_received", {"orderId": key}), op("product_create", body, key), op("product_create", body, key), locale="bn")
    check("one bad change does not stop the others", [m["status"] for m in mixed] == ["rejected", "rejected", "rejected", "applied", "already_applied"], [m["message"] for m in mixed[:3]])
    check("the answers are Bangla sentences", all(bangla(m["message"]) and "{" not in m["message"] for m in mixed[:3]))
    new = mixed[3]["current"]["productId"]
    for width in (320, 320, 300, 320): upload(f"Sync/Photo/{key}", F, signature_png(width))
    check("made once, two photos although they came four times", new == mixed[4]["current"]["productId"] and sql(f"""select count(*) from catalog."ProductImages" where "ProductId"='{new}'""") == "2")
    little = one(F, "product_stock", {"productId": new, "difference": -10})
    check("the stock stops at 0 and says so", little["status"] == "applied" and little["current"]["stockQuantity"] == 0 and "4" in little["message"], little["message"])
    check("deleted on both phones", [one(F, "product_delete", {"productId": new})["status"] for _ in range(2)] == ["applied", "applied"])
    push(F, expect=422); push(F, *[op("product_delete", {"productId": new}) for _ in range(51)], expect=422); step("no change and 51 changes are refused")

    print("== 4. delivered without internet, with the code")
    o, part, d = on_the_way(C, home); oid = o["orderId"]
    key, done = str(uuid.uuid4()), {"deliveryId": d, "otp": code_of(d), "cashCollected": o["total"], "latitude": LAT + 0.02, "longitude": LON, "hasPhoto": False}
    r = push(R, op("pickup_confirm", {"deliveryId": d, "shopOrderIds": None}, when=90), op("delivery_confirm", done, key, 40))
    check("taken and delivered, told in one go", [a["status"] for a in r] == ["applied", "applied"] and r[1]["current"]["orderStatus"] == "delivered")
    x = order(C, oid)
    check("the hand-over time counts, the time to complain starts now", close(x["deliveredAt"], 40) and close(x["deliveryReportedAt"], 0) and at(x["complaintUntil"]) > at(x["deliveryReportedAt"]), x["deliveredAt"])
    paid = money(d, oid, part)
    again = push(R, op("delivery_confirm", done, key, 40), op("delivery_confirm", done, when=40))
    check("told again: the money moved once", [a["status"] for a in again] == ["already_applied", "applied"] and money(d, oid, part) == paid == o["total"], paid)
    check("the farmer heard that the goods were taken", int(sql(f"""select count(*) from content."Notifications" where "Type"='order_taken_from_shop' and "ReferenceId"='{part}'""")) == 1)

    print("== 5. a photo instead of the code")
    o, part, d = on_the_way(C, home); oid = o["orderId"]
    call("POST", f"FarmerOrder/Release/{part}", token=F)
    wrong = "1111" if code_of(d) != "1111" else "2222"
    r = one(R, "delivery_confirm", {"deliveryId": d, "otp": wrong, "cashCollected": o["total"], "hasPhoto": False})
    check("wrong code: not delivered, take a photo", r["status"] == "rejected" and r["current"]["photoNeeded"] and order(C, oid)["status"] == "on_delivery", r["message"])
    call("POST", "RiderDelivery/Confirm", {"deliveryId": d}, token=R, expect=(400, 422)); step("with internet the same: nothing given, nothing delivered")
    key = str(uuid.uuid4())
    check("photo only: delivered", one(R, "delivery_confirm", {"deliveryId": d, "otp": None, "cashCollected": o["total"], "latitude": LAT + 0.02, "longitude": LON, "hasPhoto": True}, key)["status"] == "applied")
    upload(f"Sync/Photo/{key}", R, signature_png())
    listed = lambda: any(i["id"] == oid for i in call("POST", "AdminOrder/GetAll", {"proofToCheck": True, "pageSize": 100}, token=A)["items"])
    proof = next(p for p in call("GET", f"AdminOrder/Get/{oid}", token=A)["proofs"] if p["stage"] == "hand_over")
    check("the admin finds it", listed() and proof["checkReason"] == "photo_only" and proof["photoAvailable"], proof["checkReason"])
    picture = lambda token, expect: urllib_status(f"{API}/DeliveryProof/Photo/{proof['id']}", token) == expect

    def urllib_status(url, token):
        req = urllib.request.Request(url, headers={"Authorization": f"Bearer {token}"} if token else {})
        try:
            with urllib.request.urlopen(req, timeout=60) as r: return r.status
        except urllib.error.HTTPError as e: return e.code
    check("customer, rider and admin see the photo, others do not", all(picture(t, 200) for t in (C, R, A)) and all(picture(t, 404) for t in (X, F)))
    kept = sql(f"""select "PhotoUrl" from delivery."DeliveryProofs" where "Id"='{proof['id']}'""")
    check("the file cannot be opened without the API", kept.startswith("s3://") and urllib_status(kept.replace("s3://", "http://localhost:8333/"), "") in (401, 403) if "://" in kept else kept.startswith("/uploads"), kept.split("/")[2])
    check("the customer is asked to confirm the goods", order(C, oid)["pleaseConfirmReceived"] and int(sql(f"""select count(*) from content."Notifications" where "Type"='confirm_goods_received' and "ReferenceId"='{oid}'""")) == 1)
    paid = money(d, oid, part)
    got = one(C, "order_received", {"orderId": oid})
    check("the customer says 'received': gone from the list, no money moves", got["status"] == "applied" and not listed() and not order(C, oid)["pleaseConfirmReceived"] and money(d, oid, part) == paid)

    print("== 6. the other way round: the customer types the rider's code")
    o, part, d = on_the_way(C, home); oid = o["orderId"]
    call("POST", f"FarmerOrder/Release/{part}", token=F)
    shown = call("GET", "RiderDelivery/Active", token=R)
    check("the rider has an own code, the customer does not see it", len(shown["riderCode"]) == 4 and shown["riderCode"] != code_of(d) and "riderCode" not in json.dumps(order(C, oid)))
    bad = next(c for c in ("1111", "2222", "3333") if c not in (shown["riderCode"], code_of(d)))
    r = call("POST", f"CustomerOrder/Received/{oid}", {"riderCode": bad}, token=C, expect=422, locale="bn"); check("a wrong one is refused in Bangla", bangla(json.dumps(r, ensure_ascii=False)))
    r = one(C, "order_received", {"orderId": oid, "riderCode": shown["riderCode"]}, when=2)
    check("the right one delivers, the cash is with the rider", r["status"] == "applied" and r["current"]["orderStatus"] == "delivered" and money(d, oid, part) == o["total"])
    call("POST", "RiderDelivery/Confirm", {"deliveryId": d, "otp": code_of(d)}, token=R)
    check("the rider's confirmation afterwards moves nothing", money(d, oid, part) == o["total"])

    print("== 7. the order was cancelled meanwhile")
    o, part, d = on_the_way(C, home); oid = o["orderId"]
    call("POST", f"FarmerOrder/Release/{part}", token=F)
    call("POST", "AdminOrder/Cancel", {"orderId": oid, "reason": "The customer called"}, token=A)
    r = one(R, "delivery_confirm", {"deliveryId": d, "otp": sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{oid}'"""), "cashCollected": o["total"], "hasPhoto": False}, when=10)
    kept = call("GET", f"AdminOrder/Get/{oid}", token=A)["proofs"][0]
    check("conflict: kept for the admin, no money", r["status"] == "conflict" and kept["checkReason"] == "order_cancelled" and kept["codeWasRight"] and not kept["confirmed"] and money(d, oid, part) == 0, r["message"])
    check("it is in the list of the admin", listed())
    call("POST", "AdminOrder/CheckProof", {"proofId": kept["id"], "note": "Called the rider"}, token=A)
    check("looked at: gone from the list", not listed())
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId" in ('{shop}','{other}') and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    call("POST", "RiderShift/End", token=R, expect=(200, 400))
    for s in (shop, other): call("POST", "AdminShop/SetStatus", {"shopId": s, "status": "suspended", "reason": "Test shop"}, token=A)
