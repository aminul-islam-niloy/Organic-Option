"""Collection hubs (BR-96) and several orders on one way (BR-97) against the local stack.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_hubs.py "D:/Web Application/keycloak/.env"
Creates one hub, three farmers, two riders and four customers in Rangpur (away from the demo shops). At the end the hub is
switched off, open test orders are cancelled and the shifts end.
"""
import threading
from e2e_common import *

LAT, LON = 25.7439, 89.2752
HUB = (LAT + 0.02, LON + 0.02)
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in json.dumps(value, ensure_ascii=False))
near = lambda model, place, key="": abs(model[f"{key}latitude"] - place[0]) < 1e-4 and abs(model[f"{key}longitude"] - place[1]) < 1e-4
A = admin_login()
categories = {c["code"]: c["value"] for c in call("GET", "Lookup/Categories")}
veg, dairy = categories["vegetables"], categories.get("dairy") or categories["vegetables"]
body = lambda **more: {"name": f"Test Hub {stamp}", "nameBn": f"টেস্ট হাব {stamp}", "contactPhone": "01700000022", "address": {"district": "Rangpur", "area": "Hub area", "addressLine": "Bazar 1"},
                       "latitude": HUB[0], "longitude": HUB[1], "opensAt": "07:00:00", "closesAt": "20:00:00", "note": "Next to the mosque", "isActive": True, **more}
status = lambda c, o: call("GET", f"CustomerOrder/Get/{o['orderId']}", token=c)["status"]
code = lambda o: sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{o['orderId']}'""")
active = lambda r: call("GET", "RiderDelivery/ActiveAll", token=r)
nearby = lambda r: [o["orderNo"] for o in call("GET", "RiderDelivery/Nearby", token=r)]


def accept(farmer, o, hub):
    part = shop_order(farmer, o["orderId"])["shopOrderId"]
    call("POST", f"FarmerOrder/Accept/{part}?way={'bring_to_hub' if hub else 'rider_picks_up'}", token=farmer)
    return part


print("== setup: three shops, two riders, four customers")
F, shop1 = approved_farmer(A, "HubFarm", LAT, LON, percent=10)
G, shop2 = approved_farmer(A, "HubFarmTwo", LAT + 0.003, LON, percent=10)
H, shop3 = approved_farmer(A, "HubFarmThree", LAT - 0.004, LON, percent=10)
R = approved_rider(A, "HubRider", LAT + 0.021, LON + 0.021, percent=80, bag="medium")
people = [register(f"HubCust{n}", "customer")[1] for n in "abcd"]
C, D, E, X = people
spot = {C: (LAT + 0.04, LON + 0.03), D: (LAT + 0.045, LON + 0.03), E: (LAT + 0.075, LON + 0.03), X: (LAT + 0.042, LON + 0.031)}  # D 0.6 km, E 3.9 km from C
home = {t: address(t, *spot[t]) for t in people}
onion, potato, bean = product(F, veg, "Hub Onion", 60), product(G, veg, "Hub Potato", 40), product(H, veg, "Hub Bean", 50)
hub, S = None, None
try:
    print("== 1. the admin makes a hub")
    hub = call("POST", "AdminHub/Save", body(), token=A)
    call("POST", "AdminHub/Save", body(), token=A, expect=409)
    call("POST", "AdminHub/Save", body(name="Bad times", opensAt="20:00:00", closesAt="07:00:00"), token=A, expect=422)
    call("POST", "AdminHub/Save", body(name="From a customer"), token=C, expect=403)
    step("the same name, closing before opening and a customer are refused")
    choice = call("GET", f"AdminHub/ForShop/{shop1}", token=A)
    ours = next(c for c in choice if c["hubId"] == hub); far_away = [c["distanceKm"] for c in choice]
    check("nearest hub first, with the distance", far_away == sorted(far_away) and 2 < ours["distanceKm"] < 4 and not ours["isCurrent"], ours["distanceKm"])
    check("a shop without a hub", call("GET", "FarmerShop/Hub", token=F, expect=204) in (None, ""))
    for s in (shop1, shop2): call("POST", "AdminHub/SetForShop", {"shopId": s, "hubId": hub}, token=A)
    listed = next(h for h in call("GET", "AdminHub/GetAll", token=A) if h["id"] == hub)
    check("two shops use it, nothing waits there", listed["shopCount"] == 2 and listed["waitingCount"] == 0)
    mine = call("GET", "FarmerShop/Hub", token=F)
    check("the farmer sees place, phone, hours and note", near(mine, HUB) and mine["opensAt"][:5] == "07:00" and mine["contactPhone"] == "01700000022" and mine["note"])
    named = next(s for s in call("POST", "AdminShop/GetAll", {"searchValue": f"HubFarm {stamp}", "pageSize": 5}, token=A)["items"] if s["id"] == shop1)
    check("the admin's shop list names the hub", named["hubName"] == f"Test Hub {stamp}")

    print("== 2. which goods may go there")
    cold = product(F, dairy, "Hub Milk", 90, "liter", cold=True)
    o = place(C, cold, home[C], 1)
    part = shop_order(F, o["orderId"])
    check("cold goods: no hub offered", part["canBringToHub"] is False)
    r = call("POST", f"FarmerOrder/Accept/{part['shopOrderId']}?way=bring_to_hub", token=F, expect=400, locale="bn"); check("refused in Bangla", bangla(r))
    call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Not needed"}, token=C)
    o = place(C, bean, home[C]); part = shop_order(H, o["orderId"])
    call("POST", f"FarmerOrder/Accept/{part['shopOrderId']}?way=bring_to_hub", token=H, expect=400); check("a shop without a hub cannot choose it", part["canBringToHub"] is False)
    call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Not needed"}, token=C)

    print("== 3. the rider search waits for the hub")
    first = place(C, onion, home[C])
    check("the farmer may choose the hub", shop_order(F, first["orderId"])["canBringToHub"] is True)
    p1 = accept(F, first, True)
    card = shop_order(F, first["orderId"])
    check("accepted for the hub", card["status"] == "preparing" and card["hubName"] == f"Test Hub {stamp}" and bangla(card["hubNameBn"]) and card["atHubAt"] is None)
    check("no rider is asked, though one stands next to the hub", offer_of(R) is None)
    rid = sql(f"""select r."Id" from delivery."RiderProfiles" r join identity."UserProfiles" u on u."Id"=r."UserId" where u."Email"='hubrider.{stamp}@test.organicoption.local'""")
    r = call("POST", "AdminDispatch/Assign", {"orderId": first["orderId"], "riderId": rid}, token=A, expect=400); check("the admin cannot assign one yet", "hub" in json.dumps(r))
    call("POST", "AdminHub/Save", body(id=hub, isActive=False), token=A, expect=400); step("a hub with goods cannot be switched off")
    call("POST", "FarmerOrder/SetDeliveryWay", {"shopOrderId": p1, "way": "rider_picks_up"}, token=F)
    offer = wait_for(lambda: offer_of(R), 5)
    check("changed to 'rider comes to me': the offer is for the shop", offer and near(offer["pickups"][0], (LAT, LON)) and offer["pickups"][0]["hubName"] is None)
    call("POST", "FarmerOrder/SetDeliveryWay", {"shopOrderId": p1, "way": "bring_to_hub"}, token=F)
    check("changed back: the offer is taken away", offer_of(R) is None)
    call("POST", f"FarmerOrder/MarkAtHub/{p1}", token=G, expect=404); step("another farmer cannot say it is there")
    call("POST", f"FarmerOrder/MarkAtHub/{p1}", token=F)
    call("POST", f"FarmerOrder/MarkAtHub/{p1}", token=F)
    offer = wait_for(lambda: offer_of(R), 5)
    check("at the hub: the rider is asked, pickup is the hub", offer and near(offer["pickups"][0], HUB) and offer["pickups"][0]["hubName"] == f"Test Hub {stamp}" and offer["distanceToShopKm"] < 1, offer and offer["distanceToShopKm"])
    pin = call("GET", f"CustomerOrder/Track/{first['orderId']}", token=C)["shops"][0]
    check("the customer sees the goods at the hub", near(pin, HUB) and pin["hubName"] and pin["atHubAt"])
    d1 = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    stop = active(R)[0]["pickups"][0]
    check("the rider sees hub, phone, hours and note", stop["hubName"] and stop["hubPhone"] == "01700000022" and stop["hubNote"] and stop["hubOpensAt"][:5] == "07:00" and near(stop, HUB) and stop["address"]["area"] == "Hub area")
    call("POST", "FarmerOrder/SetDeliveryWay", {"shopOrderId": p1, "way": "rider_picks_up"}, token=F, expect=400); step("too late to change with a rider")

    print("== 4. taking orders along")
    check("nothing else is waiting", nearby(R) == [])
    second, far, elsewhere = place(D, potato, home[D]), place(E, potato, home[E]), place(X, bean, home[X])
    p2, p3, p4 = accept(G, second, True), accept(G, far, True), accept(H, elsewhere, False)
    check("not before it is at the hub", nearby(R) == [])
    for p in (p2, p3): call("POST", f"FarmerOrder/MarkAtHub/{p}", token=G)
    fit = call("GET", "RiderDelivery/Nearby", token=R)
    check("only the order close by from the same hub", [o["orderNo"] for o in fit] == [second["orderNo"]] and 0 < fit[0]["extraKm"] < 1, [(o["orderNo"], o["extraKm"]) for o in fit])
    check("earning, cash and area, but no exact address", fit[0]["earning"] > 0 and fit[0]["cashToCollect"] > 0 and "Test area" in fit[0]["dropOffArea"] and "House 3" not in json.dumps(fit))
    for o in (far, elsewhere): call("POST", f"RiderDelivery/TakeAlong/{o['orderId']}", token=R, expect=409)
    step("an address too far away and another shop are refused")
    heavy = place(X, potato, home[X], 9); p5 = accept(G, heavy, True); call("POST", f"FarmerOrder/MarkAtHub/{p5}", token=G)
    weight = sql(f"""select "LoadKg" from sales."Orders" where "Id"='{heavy['orderId']}'""")
    check("too heavy for the bag: not shown", heavy["orderNo"] not in nearby(R), weight + " kg")
    S = approved_rider(A, "HubRiderTwo", LAT + 0.4, LON, percent=80, bag="medium")
    call("POST", f"RiderDelivery/TakeAlong/{second['orderId']}", token=S, expect=409); step("a rider without an order cannot pick one")
    got = {}
    def take(n):
        try: got[n] = call("POST", f"RiderDelivery/TakeAlong/{second['orderId']}", token=R, expect=(200, 409))
        except SystemExit as x: got[n] = str(x)
    taps = [threading.Thread(target=take, args=(n,)) for n in range(2)]; [t.start() for t in taps]; [t.join() for t in taps]
    check("tapped twice at once: taken once", sum(isinstance(v, str) and "FAIL" not in v for v in got.values()) == 1 and len(active(R)) == 2, list(got.values()))
    d2 = next(v for v in got.values() if isinstance(v, str) and "FAIL" not in v).strip('"')
    check("both customers have the rider", status(C, first) == status(D, second) == "rider_assigned")
    check("the customer hears that the rider has more orders", call("GET", f"CustomerOrder/Track/{first['orderId']}", token=C)["riderHasOtherOrders"] is True)

    print("== 5. taking the goods at the hub")
    call("POST", f"FarmerOrder/Release/{p1}", token=F, expect=400); step("the farmer does not hand over at a hub")
    call("POST", f"RiderDelivery/CollectFromHub/{p1}", token=S, expect=404); step("another rider cannot take it")
    call("POST", f"RiderDelivery/CollectFromHub/{p1}", token=R)
    call("POST", f"RiderDelivery/CollectFromHub/{p1}", token=R)
    check("taken: on the way, the other one not yet", status(C, first) == "on_delivery" and status(D, second) == "rider_assigned")
    check("the one still to fetch comes first", [a["orderNo"] for a in active(R)] == [second["orderNo"], first["orderNo"]])
    told = [n for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)["items"] if n["type"] == "order_taken_from_hub"]
    check("the farmer hears it once", len(told) == 1 and first["orderNo"] in told[0]["message"], told and told[0]["message"])
    route = call("GET", f"RiderDelivery/Route?latitude={HUB[0]}&longitude={HUB[1]}", token=R)
    check("the way: hub, then the second customer", route["deliveryId"] == d2 and [s["kind"] for s in route["stops"]] == ["shop", "customer"] and route["stops"][0]["hubName"] and near(route["stops"][0], HUB))
    route = call("GET", f"RiderDelivery/Route?latitude={HUB[0]}&longitude={HUB[1]}&deliveryId={d1}", token=R)
    check("the way of the other order on request", route["deliveryId"] == d1 and [s["kind"] for s in route["stops"]] == ["customer"])
    call("POST", f"RiderDelivery/CollectFromHub/{p2}", token=R)
    check("nothing more to take along on the way to the customers", nearby(R) == [])
    call("POST", "RiderShift/Location", {"latitude": spot[D][0], "longitude": spot[D][1]}, token=R)
    check("next is the nearest address", [a["orderNo"] for a in active(R)] == [second["orderNo"], first["orderNo"]])
    if active(R)[0]["proofMode"] != "none" and code(first) != code(second):
        call("POST", "RiderDelivery/Confirm", {"deliveryId": d2, "otp": code(first)}, token=R, expect=(400, 422)); step("the code of the other order does not work")
    before = call("GET", "RiderWallet/Get", token=R)
    for d, o in ((d2, second), (d1, first)): call("POST", "RiderDelivery/Confirm", {"deliveryId": d, "otp": code(o)}, token=R)
    after = call("GET", "RiderWallet/Get", token=R)
    earned = float(sql(f"""select sum("RiderEarning") from delivery."Deliveries" where "Id" in ('{d1}','{d2}')"""))
    check("both delivered, earning and cash counted twice", status(C, first) == status(D, second) == "delivered" and abs(after["balance"] - before["balance"] - earned) < 0.01
          and after["cashInHand"] > before["cashInHand"], (earned, after["cashInHand"]))

    print("== 6. an accident with two orders")
    call("POST", "RiderShift/Location", {"latitude": HUB[0], "longitude": HUB[1]}, token=R)
    for o in (heavy, elsewhere): call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "Test"}, token=A)
    offer = wait_for(lambda: offer_of(R), 75)
    check("the waiting order at the hub comes as a normal offer", offer and offer["orderNo"] == far["orderNo"], offer and offer["orderNo"])
    d3 = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", "Profile/UpsertAddress", {"id": home[X], "label": "home", "recipientName": "Live Customer", "phoneNumber": "01711000000", "address": {"district": "Rangpur", "area": "Test area", "addressLine": "House 4"},
                                           "latitude": spot[E][0] + 0.002, "longitude": spot[E][1], "isDefault": True}, token=X)
    fourth = place(X, onion, home[X]); p6 = accept(F, fourth, True); call("POST", f"FarmerOrder/MarkAtHub/{p6}", token=F)
    d4 = call("POST", f"RiderDelivery/TakeAlong/{fourth['orderId']}", token=R)
    call("POST", f"RiderDelivery/CollectFromHub/{p6}", token=R)
    call("POST", "RiderDelivery/Cancel", {"deliveryId": d3, "reason": "accident", "note": "Flat tyre"}, token=R)
    check("the one still at the hub looks for a new rider, the one on board failed", status(E, far) == "placed" and status(X, fourth) == "delivery_failed", (status(E, far), status(X, fourth)))
    check("nothing is left with the rider and the shift is over", active(R) == [] and call("GET", "RiderDelivery/Active", token=R, expect=(200, 204)) in (None, "")
          and sql(f"""select "IsOnShift" from delivery."RiderProfiles" where "Id"='{rid}'""") == "f")
    check("its goods are still at the hub", shop_order(G, far["orderId"])["atHubAt"] is not None)
    print(f"\nPASSED {len(results)} checks")
finally:
    shops = "','".join((shop1, shop2, shop3))
    for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId" in ('{shops}') and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    for r in (R, S):
        if r: call("POST", "RiderShift/End", token=r, expect=(200, 400))
    if hub:
        for s in (shop1, shop2): call("POST", "AdminHub/SetForShop", {"shopId": s, "hubId": None}, token=A)
        call("POST", "AdminHub/Save", body(id=hub, isActive=False), token=A, expect=(200, 400))
