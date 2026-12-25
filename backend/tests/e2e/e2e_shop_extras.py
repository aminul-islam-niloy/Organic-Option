"""Smaller rules against the local stack: further products pay less delivery (BR-89), featured shops (BR-90), a rider's past
offers (FE-031h), a suspended farmer's shop closes and two sign-out / sign-up cases (BE-141).

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_shop_extras.py "D:/Web Application/keycloak/.env" [delivery] [featured] [offers] [suspend]
Works in Cumilla (away from the demo shops). Changes the setting Delivery.FurtherItemDiscountPercent and puts it back.
"""
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 23.4607, 91.1809
wanted = sys.argv[2:] or ["delivery", "featured", "offers", "suspend"]
day = lambda n: (datetime.now(timezone(timedelta(hours=6))) + timedelta(days=n)).strftime("%Y-%m-%d")
uid = lambda name: sql(f"""select "Id" from identity."UserProfiles" where "Email"='{name.lower()}.{stamp}@test.organicoption.local'""")
KEY = "Delivery.FurtherItemDiscountPercent"
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]


def keycloak(method, path, body=None):
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/{path}", data=json.dumps(body).encode() if body is not None else None, method=method)
    req.add_header("Authorization", f"Bearer {kc_admin_token()}"); req.add_header("Content-Type", "application/json")
    with urllib.request.urlopen(req) as r: text = r.read().decode()
    return json.loads(text) if text else None


def delivery():
    print("== further products of one shop (BR-89)")
    before = sql(f"""select "Value" from config."PlatformSettings" where "Key"='{KEY}'""")
    percent = lambda v: call("POST", "AdminSettings/Update", {"values": {KEY: str(v)}}, token=A)
    F, shop = approved_farmer(A, "ExtFarm", LAT, LON)
    big, small = product(F, veg, "Ext Potato", 30, stock=300), product(F, veg, "Ext Onion", 50, stock=300)
    C = register("ExtCust", "customer")[1]; home = address(C, LAT + 0.01, LON)
    estimate = lambda rows, adding=None: call("POST", "PublicCatalog/DeliveryEstimate", {"latitude": LAT + 0.01, "longitude": LON,
        "lines": [{"productId": p, "quantity": q} for p, q in rows], "adding": adding and {"productId": adding[0], "quantity": adding[1]}})
    for p, q in ((big, 50), (small, 30)): call("POST", "CustomerCart/SetItem", {"productId": p, "quantity": q, "increment": False}, token=C)
    quote = lambda: call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home}}, token=C)
    try:
        for value, charge, saving in ((100, 150, 50), (50, 175, 25), (0, 200, 0)):
            percent(value)
            e, q = estimate([(big, 50), (small, 30)]), quote()
            check(f"{value} %: estimate = checkout = ৳{charge}, saved ৳{saving}", e["total"] == q["deliveryCharge"] == charge
                  and e["shops"][0]["furtherSaving"] == q["shops"][0]["deliverySaving"] == saving, (e["total"], q["deliveryCharge"], q["shops"][0]["deliverySaving"]))
            check(f"{value} %: the app config carries it", call("GET", "Lookup/AppConfig")["furtherItemDiscountPercent"] == value)
        percent(50)
        add = estimate([(big, 50)], (small, 30))["adding"]
        check("adding the second product costs ৳25 more", add["more"] == 25 and add["chargeNow"] == 150, add["more"])
        call("POST", "AdminSettings/Update", {"values": {KEY: "101"}}, token=A, expect=(400, 422))
        step("more than 100 % refused")
        q = quote()
        o = call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home}, "paymentMethod": "cash_on_delivery", "expectedTotal": q["total"], "clientRequestId": str(uuid.uuid4())}, token=C)
        check("the order keeps the reduced charge", float(sql(f"""select "DeliveryCharge" from sales."Orders" where "Id"='{o['orderId']}'""")) == 175)
        call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Test over"}, token=C)
    finally:
        percent(before)
    step("setting put back", sql(f"""select "Value" from config."PlatformSettings" where "Key"='{KEY}'"""))


def featured():
    print("== featured shops (BR-90)")
    F, one = approved_farmer(A, "FeatOne", LAT, LON); G, two = approved_farmer(A, "FeatTwo", LAT + 0.02, LON)
    feature = lambda shop, start, end=None, order=0, expect=200, locale=None: call("POST", "AdminShop/SetFeatured", {"shopId": shop, "from": start, "until": end, "order": order}, token=A, expect=expect, locale=locale)
    row = lambda **at: [s["id"] for s in call("POST", "PublicShop/Featured", {"pageSize": 50, **at})["items"] if s["id"] in (one, two)]
    near = {"latitude": LAT, "longitude": LON, "radiusKm": 50}
    nearby = lambda only: {s["id"]: s for s in call("POST", "PublicShop/Nearby", {**near, "featured": only, "pageSize": 100})["items"]}
    try:
        check("nothing before", row() == [] and row(**near) == [])
        check("from today: running", feature(two, day(0), day(0), 1) == "true")
        check("from tomorrow: planned, not shown yet", feature(one, day(1), None, 0) == "false" and row(**near) == [two])
        feature(one, day(-1), None, 2)
        check("sorted by place, then distance", row(**near) == [two, one] and row() == [two, one])
        feature(one, day(-1), None, 1)
        check("same place: the nearer first", row(**near) == [one, two])
        check("outside the radius: not there", row(latitude=LAT + 1, longitude=LON, radiusKm=50) == [])
        check("shops page: filter and mark", {one, two} <= set(nearby(True)) and all(s["isFeatured"] for s in nearby(True).values()) and nearby(False)[one]["isFeatured"])
        in_admin = call("POST", "AdminShop/GetAll", {"featured": True, "pageSize": 100}, token=A)["items"]
        check("admin list: filter with the days", next(s for s in in_admin if s["id"] == two)["featuredUntil"][:10] == day(0))
        r = feature(one, day(2), day(1), expect=(400, 422), locale="bn")
        check("last day before the first: refused in Bangla", any("\u0980" <= c <= "\u09ff" for c in json.dumps(r, ensure_ascii=False)))
        feature(one, day(-3), day(-1), expect=(400, 422)); feature(one, day(0), None, 1000, expect=(400, 422))
        call("POST", "AdminShop/SetFeatured", {"shopId": one, "from": day(0)}, token=F, expect=403)
        step("days over, place too high, not an admin: refused")
        sql(f"""update shop."Shops" set "FeaturedUntil"='{day(-1)}' where "Id"='{two}'""")
        check("ends by itself after the last day", row(**near) == [one])
    finally:
        feature(one, None); feature(two, None)
    check("ended at once", row(**near) == [])


def offers():
    print("== a rider's past offers (FE-031h)")
    F, shop = approved_farmer(A, "OffFarm", LAT, LON + 0.05); goods = product(F, veg, "Off Tomato", 60)
    R = approved_rider(A, "OffRider", LAT, LON + 0.05)
    C = register("OffCust", "customer")[1]; home = address(C, LAT + 0.01, LON + 0.05)
    end = lambda o: call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "Test over"}, token=A)

    def offered():
        o = place(C, goods, home, 1); call("POST", f"FarmerOrder/Accept/{shop_order(F, o['orderId'])['shopOrderId']}", token=F)
        found = wait_for(lambda: (lambda x: x if x and x["orderNo"] == o["orderNo"] else None)(offer_of(R)), 40)
        if not found: raise SystemExit(f"FAIL no offer for {o['orderNo']}")
        return o, found["offerId"]

    history = lambda status=None, period=None: call("POST", "RiderOffer/History", {"status": status, "period": period, "pageSize": 20}, token=R)
    try:
        o1, f1 = offered(); call("POST", f"RiderOffer/Decline/{f1}", token=R); end(o1)
        o2, _ = offered(); end(o2)
        o3, f3 = offered(); sql(f"""update delivery."DeliveryOffers" set "ExpiresAt"=now()-interval '1 second' where "Id"='{f3}'""")
        check("time over counts as missed at once", o3["orderNo"] in [i["orderNo"] for i in history("expired")["items"]])
        check("the worker marks it as missed", wait_for(lambda: sql(f"""select "Status" from delivery."DeliveryOffers" where "Id"='{f3}'""") == "expired", 30))
        end(o3)
        o4, f4 = offered(); d = call("POST", f"RiderOffer/Accept/{f4}", token=R)
        running = history("accepted")["items"][0]
        check("accepted: with its delivery, still running", running["delivery"] and running["orderNo"] == o4["orderNo"] and running["delivery"]["status"] != "delivered", running["delivery"]["status"])
        call("POST", f"FarmerOrder/Release/{shop_order(F, o4['orderId'])['shopOrderId']}", token=F)
        code = sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{o4['orderId']}'""")
        call("POST", "RiderDelivery/Confirm", {"deliveryId": d, "otp": code}, token=R)
        everything = history()
        check("four offers, newest first", [i["orderNo"] for i in everything["items"]] == [o["orderNo"] for o in (o4, o3, o2, o1)], [i["status"] for i in everything["items"]])
        s = call("GET", "RiderOffer/Summary?period=daily", token=R)
        check("numbers; one of three answered with yes = 33 %", (s["accepted"], s["declined"], s["missed"], s["withdrawn"], s["acceptancePercent"]) == (1, 1, 1, 1, 33), s)
        check("no name, phone or street of the customer", not any(w in json.dumps(everything) for w in ("OffCust", "017", "recipient")))
        check("filters", history("declined")["totalCount"] == 1 and history(period="weekly")["totalCount"] == 4)
        call("POST", "RiderOffer/History", {}, token=C, expect=403)
        call("POST", "RiderDelivery/History", {"period": "monthly"}, token=R)
    finally:
        for row in sql(f"""select so."OrderId" from sales."ShopOrders" so join sales."Orders" o on o."Id"=so."OrderId" where so."ShopId"='{shop}' and o."Status" not in ('delivered','cancelled')""").splitlines():
            call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
        call("POST", "RiderShift/End", token=R, expect=(200, 400))


def suspend():
    print("== suspended farmer, sign-out after a long pause, sign-up that broke off (BE-141)")
    half = f"half.{stamp}@test.organicoption.local"
    keycloak("POST", "users", {"username": half, "email": half, "firstName": "Half", "lastName": "Test", "enabled": True, "emailVerified": False})
    made = time.time()
    sign_up = lambda expect: call("POST", "Authentication/Register", {"firstName": "Half", "lastName": "Done", "email": half, "phoneNumber": "01711000000", "password": "Test1234pass",
                                                                      "appType": "customer", "locale": "en"}, expect=expect)
    sign_up((400, 409)); step("a sign-up that may still be running is not touched")

    F, shop = approved_farmer(A, "SusFarm", LAT, LON - 0.05); G, other = approved_farmer(A, "SusRole", LAT, LON - 0.06)
    is_open = lambda s: sql(f"""select "IsOpen" from shop."Shops" where "Id"='{s}'""") == "t"
    check("both shops open", is_open(shop) and is_open(other))
    status = lambda name, value: call("POST", "AdminUser/SetStatus", {"userId": uid(name), "status": value, "reason": "Test"}, token=A)
    status("SusFarm", "suspended"); check("suspended: the shop closes", not is_open(shop))
    status("SusFarm", "active"); check("active again: the farmer opens it", not is_open(shop))
    call("POST", "AdminUser/SetRole", {"userId": uid("SusRole"), "grant": False}, token=A, expect=422)
    step("a role change without the app is refused")
    call("POST", "AdminUser/SetRole", {"userId": uid("SusRole"), "appType": "farmer", "grant": False}, token=A)
    check("farmer role taken away: the shop closes", not is_open(other))

    C, D = register("DevCust", "customer")[1], register("DevOther", "customer")[1]
    phone = str(uuid.uuid4())
    call("POST", "Device/Register", {"deviceId": phone, "appType": "customer", "platform": "android", "appVersion": "1.0.0", "pushProvider": "fcm", "pushToken": f"live-test-{phone}"}, token=C)
    gone = lambda: sql(f"""select "RevokedAt" is not null from identity."UserDevices" where "Id"='{phone}'""") == "t"
    call("POST", "Authentication/Logout", {"refreshToken": "", "deviceId": phone}, token=D)
    check("another person cannot stop the messages of this phone", not gone())
    call("POST", "Authentication/Logout", {"refreshToken": "", "deviceId": phone})
    check("signing out with an old session stops them", gone())

    time.sleep(max(0, 62 - (time.time() - made)))
    sign_up(200)
    check("after a minute the broken sign-up is replaced", len(keycloak("GET", f"users?email={urllib.parse.quote(half)}&exact=true")) == 1 and uid("half") != "")
    sign_up((400, 409)); step("a finished sign-up is never replaced")


for name in wanted: {"delivery": delivery, "featured": featured, "offers": offers, "suspend": suspend}[name]()
print(f"\nPASSED {len(results)} checks")
