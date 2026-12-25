"""Live check (API + worker running): BR-78 road route, customer tracking with progress / detour / arrival time, rider
navigation and the one-time "rider is near" notification; BR-80 notification settings (mute groups, shop reminder
time), farmer dashboard "expiring soon" list, expiry reminder job (Dhaka time, en + bn) and the low-stock alert.

Works with the OSRM router running (infra/routing) or without it (straight lines, isApproximate = true).
Runs in Khulna so riders of other tests are not offered the order. The expiry job runs every 5 min: the last check
waits for it.

    python tests/e2e/e2e_tracking_reminders.py "D:/Web Application/keycloak/.env"
"""
import re
from e2e_common import *

A = admin_login()
cat = call("GET", "Lookup/Categories")[0]["value"]
SHOP = (22.8456, 89.5403)    # Khulna
HOME = (22.8230, 89.5520)    # ~2.8 km south-east
RIDER_START = (22.8500, 89.5440)

print("== setup")
# Orders and riders left by an earlier (stopped) run would take the offer: cancel the orders, end the shifts.
for left in sql("select o.\"Id\" from sales.\"Orders\" o join sales.\"ShopOrders\" so on so.\"OrderId\" = o.\"Id\" join shop.\"Shops\" sh on sh.\"Id\" = so.\"ShopId\" "
                "where sh.\"Name\" like 'TrackFarm %' and o.\"Status\" in ('placed', 'rider_assigned', 'on_delivery')").split():
    call("POST", "AdminOrder/Cancel", {"orderId": left, "reason": "Left by an earlier live test run"}, token=A, expect=(200, 400, 409))
for left in sql("select u.\"Email\" from identity.\"UserProfiles\" u join delivery.\"RiderProfiles\" r on r.\"UserId\" = u.\"Id\" "
                "where r.\"IsOnShift\" and u.\"Email\" like 'trackrider.%'").split():
    old_rider = call("POST", "Authentication/Login", {"userName": left, "password": "Test1234pass", "appType": "rider"})["accessToken"]
    call("POST", "RiderShift/End", token=old_rider, expect=(200, 400, 409))
F, shop_id = approved_farmer(A, "TrackFarm", *SHOP)
R = approved_rider(A, "TrackRider", *RIDER_START)
_, C = register("TrackCustomer", "customer")
addr = address(C, *HOME)
mango = product(F, cat, "Track Mango", stock=10)          # minimum order 1 -> low-stock line 2
step("farmer, rider, customer, product", mango)

print("== BR-80 notification settings")
s = call("GET", "Profile/NotificationSettings", token=F)
check("farmer groups", [g["group"] for g in s["groups"]] == ["product_alerts", "money"], [g["group"] for g in s["groups"]])
check("farmer default reminder", s["hasShop"] and s["expiryReminderHours"] is None and s["defaultExpiryReminderHours"] == 24, s)
call("POST", "Profile/SaveNotificationSettings", {"mutedGroups": ["money"], "expiryReminderHours": 6}, token=F)
s = call("GET", "Profile/NotificationSettings", token=F, locale="bn")
check("saved: money muted, 6 h", next(g for g in s["groups"] if g["group"] == "money")["muted"] and s["expiryReminderHours"] == 6, s)
check("labels in Bangla", s["groups"][0]["label"] == "পণ্যের সতর্কতা", s["groups"][0]["label"])
call("POST", "Profile/SaveNotificationSettings", {"mutedGroups": [], "expiryReminderHours": 500}, token=F, expect=422)
call("POST", "Profile/SaveNotificationSettings", {"mutedGroups": ["none"]}, token=F, expect=422)
cs = call("GET", "Profile/NotificationSettings", token=C)
check("customer: news and money, no shop", [g["group"] for g in cs["groups"]] == ["news", "money"] and not cs["hasShop"], cs)

print("== BR-80 expiring soon on the dashboard")
soon_at = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 3 * 3600))
herb = call("POST", "FarmerProduct/Upsert", {"name": f"Track Coriander {stamp}", "categoryId": cat, "unit": "kg", "unitPrice": 40,
                                            "stockQuantity": 5, "minOrderQuantity": 1, "expiresAt": soon_at}, token=F)
dash = call("GET", "FarmerInventory/Dashboard", token=F)
check("dashboard uses the shop's 6 h", dash["expiryReminderHours"] == 6, dash["expiryReminderHours"])
check("expiring product listed", [p["id"] for p in dash["expiringSoon"]] == [herb], [p["name"] for p in dash["expiringSoon"]])

print("== BR-80 low stock")
low = place(C, mango, addr, qty=8)                       # 10 -> 2: crosses the line once
def farmer_notes(kind, locale=None):
    return [n for n in call("POST", "Notification/GetAll", {"pageSize": 50}, token=F, locale=locale)["items"] if n["type"] == kind]
check("low_stock sent", len(farmer_notes("low_stock")) == 1, [n["message"] for n in farmer_notes("low_stock")])
check("low_stock opens the product", farmer_notes("low_stock")[0]["route"] == f"/products?id={mango}", farmer_notes("low_stock")[0]["route"])
check("Bangla digits", "২" in farmer_notes("low_stock", "bn")[0]["message"], farmer_notes("low_stock", "bn")[0]["message"])
call("POST", "CustomerOrder/Cancel", {"orderId": low["orderId"], "reason": "Live test"}, token=C)
check("stock back", call("GET", f"FarmerProduct/Get/{mango}", token=F)["stockQuantity"] == 10)

print("== BR-78 tracking: waiting")
order = place(C, mango, addr, qty=2)
oid = order["orderId"]
check("no second low_stock (10 -> 8)", len(farmer_notes("low_stock")) == 1)
t = call("GET", f"CustomerOrder/Track/{oid}", token=C)
route = t["route"]
check("phase waiting + route shop -> home", t["phase"] == "waiting" and len(route["points"]) >= 2 and t["legStarts"] == [0], (t["phase"], len(route["points"])))
check("route starts at the shop", abs(route["points"][0][0] - SHOP[0]) < 0.003 and abs(route["points"][-1][0] - HOME[0]) < 0.003, (route["points"][0], route["points"][-1]))
step("route", f'{route["distanceMeters"]:.0f} m, approximate={route["isApproximate"]}, {len(route["points"])} points')

print("== BR-78 tracking: rider to the shop")
so = shop_order(F, oid)
call("POST", f'FarmerOrder/Accept/{so["shopOrderId"]}', token=F)
def my_offer():
    o = offer_of(R)
    if o and o["orderId"] != oid:                         # an older order: not ours
        call("POST", f'RiderOffer/Decline/{o["offerId"]}', token=R, expect=(200, 400, 409))
        return None
    return o
offer = wait_for(my_offer, 75, every=2)                   # one offer cycle (60 s) if another rider is asked first
check("rider offered this order", offer is not None)
call("POST", f'RiderOffer/Accept/{offer["offerId"]}', token=R)
call("POST", "RiderShift/Location", {"latitude": RIDER_START[0], "longitude": RIDER_START[1]}, token=R)
t = call("GET", f"CustomerOrder/Track/{oid}", token=C)
check("phase to_shop + approach route + ETA", t["phase"] == "to_shop" and t["approachRoute"] and t["etaMinutes"] and t["etaMinutes"] > 0,
      (t["phase"], bool(t["approachRoute"]), t["etaMinutes"]))
nav = call("GET", f"RiderDelivery/Route?latitude={RIDER_START[0]}&longitude={RIDER_START[1]}", token=R)
check("rider route: shop then customer", [x["kind"] for x in nav["stops"]] == ["shop", "customer"], [x["kind"] for x in nav["stops"]])
check("phones to call", nav["stops"][0]["phone"] == "01700000011" and nav["stops"][1]["phone"] == "01711000000", [x["phone"] for x in nav["stops"]])
check("arrival times grow", 0 < nav["stops"][0]["arrivalMinutes"] < nav["stops"][1]["arrivalMinutes"] == nav["totalMinutes"],
      [x["arrivalMinutes"] for x in nav["stops"]])
check("reroute distance", nav["rerouteMeters"] == 75)
call("GET", "RiderDelivery/Route?latitude=95&longitude=89.5", token=R, expect=422)

print("== BR-78 tracking: rider to the customer")
call("POST", f'FarmerOrder/Release/{so["shopOrderId"]}', token=F)
pts = route["points"]
mid = pts[len(pts) // 2] if len(pts) > 2 else [(pts[0][0] + pts[-1][0]) / 2, (pts[0][1] + pts[-1][1]) / 2]
call("POST", "RiderShift/Location", {"latitude": mid[0], "longitude": mid[1]}, token=R)
t = call("GET", f"CustomerOrder/Track/{oid}", token=C)
share = t["remainingMeters"] / route["distanceMeters"] if route["distanceMeters"] else 0
check("phase to_customer, on the road", t["phase"] == "to_customer" and t["activeLeg"] == 0 and not t["isOffRoute"], (t["phase"], t["activeLeg"], t["isOffRoute"]))
check("passed about half", t["passedIndex"] is not None and 0.25 < share < 0.75, (t["passedIndex"], round(share, 2)))
check("snapped on the route", abs(t["snappedLatitude"] - mid[0]) < 0.0005 and abs(t["snappedLongitude"] - mid[1]) < 0.0005, (t["snappedLatitude"], t["snappedLongitude"]))
eta_mid = t["etaMinutes"]
nav = call("GET", "RiderDelivery/Route", token=R)
check("rider route after pickup: customer only", [x["kind"] for x in nav["stops"]] == ["customer"], [x["kind"] for x in nav["stops"]])
off = [mid[0] + 0.006, mid[1]]                            # ~660 m off the road
call("POST", "RiderShift/Location", {"latitude": off[0], "longitude": off[1]}, token=R)
t = call("GET", f"CustomerOrder/Track/{oid}", token=C)
check("off route -> detour from the rider", t["isOffRoute"] and t["detourRoute"] and abs(t["detourRoute"]["points"][0][0] - off[0]) < 0.003,
      (t["isOffRoute"], bool(t["detourRoute"])))

print("== BR-78 rider is near")
near = [HOME[0] + 0.0020, HOME[1]]                        # ~220 m from the door
call("POST", "RiderShift/Location", {"latitude": near[0], "longitude": near[1]}, token=R)
call("POST", "RiderShift/Location", {"latitude": HOME[0] + 0.0008, "longitude": HOME[1]}, token=R)
nearby = [n for n in call("POST", "Notification/GetAll", {"pageSize": 50}, token=C)["items"] if n["type"] == "rider_nearby"]
check("one rider_nearby notification", len(nearby) == 1, [n["message"] for n in nearby])
check("opens the order", nearby[0]["route"] == f"/orders/{oid}")
check("NearbyNotifiedAt stored", sql(f"select count(*) from delivery.\"Deliveries\" where \"OrderId\" = '{oid}' and \"NearbyNotifiedAt\" is not null") == "1")
t = call("GET", f"CustomerOrder/Track/{oid}", token=C)
check("ETA shrinks near the door", t["etaMinutes"] is not None and t["etaMinutes"] <= eta_mid, (eta_mid, t["etaMinutes"]))

print("== BR-78 delivered")
active = call("GET", "RiderDelivery/Active", token=R)
call("POST", "RiderDelivery/Confirm", {"deliveryId": active["deliveryId"], "otp": code_of(active["deliveryId"])}, token=R)
t = call("GET", f"CustomerOrder/Track/{oid}", token=C)
check("phase delivered, whole route passed", t["phase"] == "delivered" and t["passedIndex"] == len(t["route"]["points"]) - 1, (t["phase"], t["passedIndex"]))
check("no rider route without a delivery", call("GET", "RiderDelivery/Route", token=R, expect=(200, 204)) in (None, "", {}))

print("== BR-80 expiry reminder (worker, every 5 min)")
sent = wait_for(lambda: sql(f"select \"ExpiryReminderSentAt\" is not null from catalog.\"Products\" where \"Id\" = '{herb}'") == "t", 330, every=10)
check("reminder sent once by the job", sent and len(farmer_notes("product_expiring")) == 1, len(farmer_notes("product_expiring")))
en = farmer_notes("product_expiring")[0]
bn = farmer_notes("product_expiring", "bn")[0]
check("English: Dhaka time", re.search(r"\d{1,2} [A-Z][a-z]{2}, \d{1,2}:\d{2} (AM|PM)", en["message"]) is not None, en["message"])
check("Bangla: month + digits", re.search(r"[০-৯]+ \S+, \S+ [০-৯]+:[০-৯]{2}", bn["message"]) is not None, bn["message"])
check("opens the product", en["route"] == f"/products?id={herb}", en["route"])
print(f"\nPASSED {len(results)} checks")
