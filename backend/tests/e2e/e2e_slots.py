"""Delivery times and pre-order (BR-91) against the local stack.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_slots.py "D:/Web Application/keycloak/.env"
Creates a farmer, a rider and four customers in Bogura (away from the demo shops) and one extra delivery time (05:10 to
05:50), which it deletes at the end. The part with the rider waits up to 75 seconds for the worker.
"""
import threading
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 24.8465, 89.3776
BD = timezone(timedelta(hours=6))
day = lambda n: (datetime.now(BD) + timedelta(days=n)).strftime("%Y-%m-%d")
at = lambda text: datetime.fromisoformat(text.replace("Z", "+00:00")).astimezone(BD)
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in json.dumps(value, ensure_ascii=False))
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
setting = lambda key: sql(f"""select "Value" from config."PlatformSettings" where "Key"='{key}'""")


def goods(name, price=50, stock=100, expires=8, ready=None, expect=200, locale=None, hours=0):
    end = datetime.now(timezone.utc) + timedelta(days=expires, hours=hours)
    return call("POST", "FarmerProduct/Upsert", {"name": f"{name} {stamp}", "categoryId": veg, "unit": "kg", "unitPrice": price, "stockQuantity": stock, "minOrderQuantity": 1,
                                                "expiresAt": end.strftime("%Y-%m-%dT%H:%M:%SZ"), "availableFrom": ready}, token=F, expect=expect, locale=locale)


def cart(token, *products):
    call("POST", "CustomerCart/Clear", token=token)
    for p in products: call("POST", "CustomerCart/SetItem", {"productId": p, "quantity": 2, "increment": False}, token=token)


times = lambda token: call("GET", "CustomerCheckout/Slots", token=token)
quote = lambda token, slot=None, locale=None: call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home[token]}, "slot": slot}, token=token, locale=locale)
order = lambda token, slot=None, total=None, expect=200, locale=None: call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home[token]}, "slot": slot,
    "paymentMethod": "cash_on_delivery", "expectedTotal": total, "clientRequestId": str(uuid.uuid4())}, token=token, expect=expect, locale=locale)

print("== setup: a shop, a rider, four customers")
F, shop = approved_farmer(A, "SlotFarm", LAT, LON, percent=10)
R = approved_rider(A, "SlotRider", LAT, LON, percent=80)
people = [register(f"SlotCust{n}", "customer")[1] for n in "abcd"]
C, D, E, G = people
home = {t: address(t, LAT + 0.01, LON) for t in people}
tomato = goods("Slot Tomato", expires=12)
extra = None
try:
    print("== 1. times on offer")
    cart(C, tomato)
    t = times(C)
    tomorrow = next(d for d in t["days"] if d["day"][:10] == day(1))
    first = tomorrow["slots"][0]
    check("as soon as possible or a time, up to three days ahead", t["asSoonAsPossible"] and t["preOrderDay"] is None and t["days"][-1]["day"][:10] == day(int(setting("Delivery.SlotDaysAhead"))), len(t["days"]))
    morning = next(s for s in tomorrow["slots"] if at(s["startsAt"]).hour == 8)
    check("08:00 to 11:00 is Bangladesh time", at(morning["startsAt"]).strftime("%Y-%m-%d %H:%M") == day(1) + " 08:00" and at(morning["endsAt"]).hour == 11, morning["startsAt"])
    check("nothing that begins too soon", all(at(s["startsAt"]) > datetime.now(BD) + timedelta(minutes=119) for d in t["days"] for s in d["slots"] if s["isAvailable"]))

    print("== 2. a chosen time is cheaper")
    choice = {"slotId": morning["slotId"], "day": day(1)}
    now, later = quote(C), quote(C, choice)
    check("20 % off the delivery, also per shop", t["discountPercent"] == 20 and now["deliveryCharge"] == 50 and later["deliveryCharge"] == 40 == later["shops"][0]["deliveryCharge"]
          and later["slotSaving"] == 10 and later["total"] == now["total"] - 10, (now["total"], later["total"]))
    for bad, name in (({"slotId": morning["slotId"], "day": day(-1)}, "yesterday"), ({"slotId": morning["slotId"], "day": day(9)}, "too far ahead"), ({"slotId": str(uuid.uuid4()), "day": day(1)}, "unknown time")):
        q = quote(C, bad, locale="bn"); check(f"{name}: reason in Bangla, full price", bangla(q["slotProblem"]) and q["deliveryCharge"] == 50)
    order(C, {"slotId": morning["slotId"], "day": day(9)}, expect=409)
    o = order(C, choice, total=later["total"])
    mine = call("GET", f"CustomerOrder/Get/{o['orderId']}", token=C)
    check("the order keeps the time and the saving", at(mine["slotStart"]).hour == 8 and mine["slotSaving"] == 10 and mine["deliveryCharge"] == 40)
    note = next(n for n in call("POST", "Notification/GetAll", {"pageSize": 10}, token=F)["items"] if n["type"] == "order_scheduled_for_shop")
    check("the shop reads when it is for", "8:00 AM" in note["message"], note["message"])
    part = shop_order(F, o["orderId"])
    call("POST", f"FarmerOrder/Accept/{part['shopOrderId']}", token=F)
    part = next(i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F)["items"] if i["orderId"] == o["orderId"])
    check("packing starts one hour before, the freshness clock too", at(part["packFrom"]).strftime("%H:%M") == "07:00" and at(part["handOverBy"]) > at(part["packFrom"]), part["packFrom"])
    waiting = next(i for i in call("POST", "AdminDispatch/Waiting", {"pageSize": 100}, token=A)["items"] if i["orderId"] == o["orderId"])
    check("dispatch page: planned", waiting["searchFrom"] and waiting["dispatchAttempts"] == 0)

    print("== 3. a time with one place")
    extra = call("POST", "AdminDeliverySlot/Save", {"startTime": "05:10:00", "endTime": "05:50:00", "maxOrders": 1}, token=A)
    call("POST", "AdminDeliverySlot/Save", {"startTime": "05:10:00", "endTime": "05:50:00"}, token=A, expect=409)
    call("POST", "AdminDeliverySlot/Save", {"startTime": "09:00:00", "endTime": "08:00:00"}, token=A, expect=422)
    call("GET", "AdminDeliverySlot/GetAll", token=C, expect=403)
    small, answers = {"slotId": extra, "day": day(2)}, {}
    for p in (D, E, G): cart(p, tomato)
    def go(p):
        try: answers[p] = order(p, small, expect=(200, 409), locale="bn")
        except SystemExit as x: answers[p] = str(x)
    rush = [threading.Thread(target=go, args=(p,)) for p in (D, E, G)]
    [x.start() for x in rush]; [x.join() for x in rush]
    won = [p for p in answers if isinstance(answers[p], dict) and answers[p].get("orderId")]
    lost = [answers[p] for p in answers if p not in won]
    check("three at once: one gets it, the others read why", len(won) == 1 and all(bangla(x) for x in lost), lost[0]["errorMessage"] if isinstance(lost[0], dict) else lost[0])
    full = lambda p: next(s for d in times(p)["days"] if d["day"][:10] == day(2) for s in d["slots"] if s["slotId"] == extra)
    loser = next(p for p in (D, E, G) if p not in won)
    check("shown as full, the cart is still there", full(loser)["isFull"] and not full(loser)["isAvailable"])
    listed = next(s for s in call("GET", "AdminDeliverySlot/GetAll", token=A) if s["id"] == extra)
    check("the admin sees one planned order", listed["plannedOrders"] == 1 and listed["maxOrders"] == 1)
    call("POST", "CustomerOrder/Cancel", {"orderId": answers[won[0]]["orderId"], "reason": "Not needed"}, token=won[0])
    check("cancelled: the place is free again", full(loser)["isAvailable"])

    print("== 4. pre-order")
    r = goods("Slot Mango", ready=day(60), expires=70, expect=422, locale="bn"); check("too far ahead: refused in Bangla", bangla(r))
    goods("Slot Mango", ready=day(5), expires=3, expect=422); step("an expiry before the ready day is refused")
    mango = goods("Slot Mango", ready=day(5), expires=12)
    check("shown on the product, the card and in the farmer's list", call("GET", f"PublicCatalog/GetProduct/{mango}")["preOrderFrom"][:10] == day(5)
          and call("GET", f"FarmerProduct/Get/{mango}", token=F)["availableFrom"][:10] == day(5))
    cart(D, tomato, mango)
    t = times(D)
    check("only from the ready day on", not t["asSoonAsPossible"] and t["preOrderDay"][:10] == day(5) and t["days"][0]["day"][:10] == day(5) and t["days"][-1]["day"][:10] == day(8))
    q = quote(D); check("without a time: says which day", q["slotProblem"] and "pre-order" in q["slotProblem"], q["slotProblem"])
    order(D, expect=409); check("a time before the ready day is refused", quote(D, choice)["slotProblem"] is not None)
    pre = order(D, {"slotId": morning["slotId"], "day": day(5)})
    check("ordered for the ready day", at(call("GET", f"CustomerOrder/Get/{pre['orderId']}", token=D)["slotStart"]).strftime("%Y-%m-%d") == day(5))
    soon = goods("Slot Spinach", expires=1); cart(E, soon)
    t = times(E)
    check("no time after the goods expire", all(at(s["endsAt"]) <= datetime.now(BD) + timedelta(days=1) for d in t["days"] for s in d["slots"] if s["isAvailable"]))

    print("== 5. the packing time comes (worker)")
    tries = sql(f"""select "DispatchAttempts" from sales."Orders" where "Id"='{o['orderId']}'""")
    check("no rider was searched until now, with a rider next to the shop", tries == "0" and offer_of(R) is None)
    sql(f"""update sales."Orders" set "DispatchFrom"=now()-interval '1 second' where "Id"='{o['orderId']}'""")
    offer = wait_for(lambda: offer_of(R), 75)
    check("the rider gets the offer with the time", offer and offer["orderNo"] == o["orderNo"] and at(offer["slotStart"]).hour == 8 and offer["estimatedEarning"] == 32, offer and offer["estimatedEarning"])
    told = wait_for(lambda: [n for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)["items"] if n["type"] == "order_pack_now"], 70)
    check("the shop hears once that it is time to pack", told and len(told) == 1, told and told[0]["title"])
    d = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part['shopOrderId']}", token=F)
    code = sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{o['orderId']}'""")
    call("POST", "RiderDelivery/Confirm", {"deliveryId": d, "otp": code}, token=R)
    check("delivered", call("GET", f"CustomerOrder/Get/{o['orderId']}", token=C)["status"] == "delivered")
    print(f"\nPASSED {len(results)} checks")
finally:
    if extra: call("POST", f"AdminDeliverySlot/Delete/{extra}", token=A)
    for row in sql(f"""select so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId"='{shop}' and x."Status" not in ('delivered','cancelled')""").splitlines():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    call("POST", "RiderShift/End", token=R, expect=(200, 400))
