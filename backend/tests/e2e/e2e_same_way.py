"""BR-100 against the local stack: a waiting order near the way of a rider is offered to this rider first, then the normal search starts.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_same_way.py "D:/Web Application/keycloak/.env"
Creates three farmers, two riders and three customers in Jamalpur (away from the demo shops); takes one to two minutes, because it
waits for the worker. At the end open test orders are cancelled, the shifts end and the shops are suspended.
"""
from datetime import datetime, timezone
from e2e_common import *

LAT, LON = 24.9375, 89.9378
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
seconds = int(sql("""select "Value" from config."PlatformSettings" where "Key"='Dispatch.SameWaySeconds'""") or 0)
active = lambda r: [d["orderNo"] for d in call("GET", "RiderDelivery/ActiveAll", token=r)]
attempts = lambda o: int(sql(f"""select "DispatchAttempts" from sales."Orders" where "Id"='{o['orderId']}'"""))
left = lambda offer: (datetime.fromisoformat(offer["expiresAt"].replace("Z", "+00:00")) - datetime.now(timezone.utc)).total_seconds()


def ordered(customer, farmer, pid, home, qty=2):
    o = place(customer, pid, home, qty)
    call("POST", f"FarmerOrder/Accept/{shop_order(farmer, o['orderId'])['shopOrderId']}", token=farmer)
    return o


print("== setup: three shops (500 m and 3 km apart), two riders, three customers")
F, shop1 = approved_farmer(A, "WayFarm", LAT, LON)
G, shop2 = approved_farmer(A, "WayFarmTwo", LAT + 0.0045, LON)
H, shop3 = approved_farmer(A, "WayFarmThree", LAT + 0.027, LON)
R = approved_rider(A, "WayRider", LAT + 0.001, LON, percent=80)
C, D, E = (register(n, "customer")[1] for n in ("WayCustA", "WayCustB", "WayCustC"))
home = {C: address(C, LAT + 0.018, LON), D: address(D, LAT + 0.020, LON), E: address(E, LAT + 0.021, LON)}
onion, potato, bean = product(F, veg, "Way Onion", 60), product(G, veg, "Way Potato", 40), product(H, veg, "Way Bean", 50)
S = None
try:
    check("the setting is on", seconds > 0, f"{seconds} s")
    print("== 1. the rider has an order, the goods are not fetched yet")
    first = ordered(C, F, onion, home[C])
    offer = wait_for(lambda: offer_of(R), 75)
    check("a normal offer", offer and offer["orderNo"] == first["orderNo"] and not offer["isSameWay"] and offer["metersFromWay"] is None)
    call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    S = approved_rider(A, "WayRiderTwo", LAT + 0.0046, LON, percent=80)  # stands at the second shop

    print("== 2. an order of the shop 500 m away")
    second = ordered(D, G, potato, home[D])
    offer = offer_of(R)
    check("the rider on the way is asked first", offer and offer["orderNo"] == second["orderNo"] and offer["isSameWay"] and offer_of(S) is None)
    check("extra earning, metres and kilograms", offer["estimatedEarning"] > 0 and 400 < offer["metersFromWay"] < 600 and offer["loadKg"] == 2, (offer["estimatedEarning"], offer["metersFromWay"], offer["loadKg"]))
    check("only for a short time, and the search has not begun", 0 < left(offer) <= seconds and attempts(second) == 0, round(left(offer)))
    told = next(n for n in call("POST", "Notification/GetAll", {"pageSize": 10}, token=R)["items"] if n["type"] == "same_way_offer")
    step("the message", told["message"])
    call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    check("both orders are with this rider", sorted(active(R)) == sorted([first["orderNo"], second["orderNo"]]) and offer_of(S) is None)

    print("== 3. no answer: the normal search")
    third = ordered(E, G, potato, home[E])
    offer = offer_of(R)
    check("a third one is offered too", offer and offer["orderNo"] == third["orderNo"] and offer["isSameWay"])
    offer = wait_for(lambda: offer_of(S), seconds + 40)
    check("after that time the other rider is asked", offer and offer["orderNo"] == third["orderNo"] and not offer["isSameWay"] and offer_of(R) is None)
    summary = call("GET", "RiderOffer/Summary", token=R)
    check("no bad mark for the first rider", summary["missed"] == 0 and summary["declined"] == 0 and summary["acceptancePercent"] == 100, summary)
    call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=S)

    print("== 4. not on the way")
    far = ordered(E, H, bean, home[E])
    check("a shop 3 km away is not offered", offer_of(R) is None and far["orderNo"] not in [o["orderNo"] for o in call("GET", "RiderDelivery/Nearby", token=R)])
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    shops = "','".join((shop1, shop2, shop3))
    for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId" in ('{shops}') and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    for r in (R, S):
        if r: call("POST", "RiderShift/End", token=r, expect=(200, 400))
    for s in (shop1, shop2, shop3): call("POST", "AdminShop/SetStatus", {"shopId": s, "status": "suspended", "reason": "Test shop"}, token=A)
