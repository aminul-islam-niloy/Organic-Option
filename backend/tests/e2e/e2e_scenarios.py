"""Edge-case integration scenarios (INT-002) against the local stack — complements e2e_flow.py (happy path).

Needs: API on http://localhost:5001, the worker running (offer expiry is handled by its dispatch job), Keycloak,
local PostgreSQL (psql is used to age one offer instead of waiting 60 s).
Run:   python backend/tests/e2e/e2e_scenarios.py "D:/Web Application/keycloak/.env"

Scenarios: customer cancel (stock + offer released), rider decline -> next rider, failed delivery -> admin re-dispatch
-> delivered, offer expiry -> next rider, admin cancel, card / mobile banking without gateway keys (503 + order stays
pending_payment), admin screens (lists, details, blog + market price round trip, settings).
Shop is placed in Uttara (away from the happy-path data in Dhanmondi) so riders from older runs do not interfere.
"""
import json, os, subprocess, sys, time, urllib.request, urllib.error, urllib.parse
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
PSQL = r"C:\Program Files\PostgreSQL\18\bin\psql.exe"
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))
stamp = str(int(time.time()))
results = []
SHOP = (23.8759, 90.3795)          # Uttara sector 7
NEAR = (23.8765, 90.3800)          # rider 1: ~80 m from the shop
FAR = (23.8800, 90.3850)           # rider 2: ~700 m
CUSTOMER_AT = (23.8690, 90.3920)   # ~1.5 km


def call(method, path, body=None, token=None, locale=None, expect=200):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(f"{API}/{path}", data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", f"Bearer {token}")
    if locale: req.add_header("X-Locale", locale)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, text = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, text = e.code, e.read().decode()
    payload = json.loads(text) if text and text[0] in "[{\"" else text
    if status not in (expect if isinstance(expect, tuple) else (expect,)):
        raise SystemExit(f"FAIL {method} {path}: expected {expect}, got {status} {text[:400]}")
    return payload


def step(name, value=None):
    results.append(name)
    print(f"  ok  {name}" + (f"  ->  {value}" if value is not None else ""))


def check(name, condition, value=None):
    if not condition:
        raise SystemExit(f"FAIL {name}: {value}")
    step(name, value)


def sql(query):
    return subprocess.run([PSQL, "-h", "localhost", "-U", "postgres", "-d", "OrganicOption_Dev", "-At", "-c", query],
                          env={**os.environ, "PGPASSWORD": "999999999"}, capture_output=True, text=True, check=True).stdout.strip()


def kc_admin_token():
    data = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": "backend-admin",
                                   "client_secret": env["ORGANIC_BACKEND_ADMIN_SECRET"]}).encode()
    with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r:
        return json.loads(r.read())["access_token"]


def mark_email_verified(user_id):
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{user_id}", data=json.dumps({"emailVerified": True}).encode(), method="PUT")
    req.add_header("Content-Type", "application/json")
    req.add_header("Authorization", f"Bearer {kc_admin_token()}")
    urllib.request.urlopen(req).read()


def login(email, password, app):
    return call("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app})


def register(first, app, locale="en"):
    email = f"{first.lower()}.{stamp}@test.organicoption.local"
    r = call("POST", "Authentication/Register", {"firstName": first, "lastName": "Edge", "email": email, "phoneNumber": "01711000000",
                                                  "password": "Test1234pass", "appType": app, "locale": locale})
    mark_email_verified(r["userId"])
    return email, login(email, "Test1234pass", app)["accessToken"]


def wait_for(fn, seconds, every=1.0):
    end = time.time() + seconds
    while time.time() < end:
        value = fn()
        if value: return value
        time.sleep(every)
    return None


def current_offer(token):
    offer = call("GET", "RiderOffer/Current", token=token, expect=(200, 204))  # 204 = no offer
    return offer if offer else None


def order_status(order_id):
    return call("GET", f"CustomerOrder/Get/{order_id}", token=C)["status"]


def place(payment="cash_on_delivery", qty=2, expect=200):
    call("POST", "CustomerCart/SetItem", {"productId": product, "quantity": qty, "increment": False}, token=C)
    quote = call("POST", "CustomerCheckout/Quote", {"target": {"addressId": addr}}, token=C)
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": addr}, "paymentMethod": payment,
                                                       "expectedTotal": quote["total"]}, token=C, expect=expect)


def stock():
    return call("GET", f"FarmerProduct/Get/{product}", token=F)["stockQuantity"]


# ------------------------------------------------------------------------------------------------ setup
print("== setup (farmer, 2 riders, customer)")
# riders left on shift by an earlier (failed) run of this script would compete for offers at the same spots
sql("""update delivery."RiderProfiles" set "IsOnShift" = false where "IsOnShift" and "UserId" in
       (select "Id" from identity."UserProfiles" where "Email" like 'edgerider%@test.organicoption.local')""")
A = login("superadmin@organicoption.local", env["ORGANIC_SUPERADMIN_PASSWORD"], "admin")["accessToken"]
f_email, F = register("EdgeFarmer", "farmer")
r1_email, R1 = register("EdgeRiderNear", "rider")
r2_email, R2 = register("EdgeRiderFar", "rider")
c_email, C = register("EdgeCustomer", "customer")
call("POST", "FarmerProfile/Upsert", {"nationalId": "1234567890124", "farmName": "Edge Farm", "farmingExperienceYears": 3}, token=F)
shop_id = call("POST", "FarmerShop/Save", {"name": f"Edge Farm {stamp}", "description": "Edge cases", "contactPhone": "01700000009",
                                          "address": {"district": "Dhaka", "area": "Uttara", "addressLine": "Sector 7"},
                                          "latitude": SHOP[0], "longitude": SHOP[1]}, token=F)
queue = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "pageSize": 100}, token=A)
call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": next(i for i in queue["items"] if i["email"] == f_email)["profileId"],
                                          "decision": "approved"}, token=A)
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
expires = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 3 * 86400))
product = call("POST", "FarmerProduct/Upsert", {"name": f"Edge Carrot {stamp}", "categoryId": veg, "unit": "kg", "unitPrice": 60,
                                               "stockQuantity": 40, "minOrderQuantity": 1, "expiresAt": expires}, token=F)
for token, email, nid, at in ((R1, r1_email, "1111111111111", NEAR), (R2, r2_email, "2222222222222", FAR)):
    call("POST", "RiderProfile/Upsert", {"nationalId": nid, "dateOfBirth": "1996-06-06", "phoneNumber": "01800000009",
                                         "address": {"district": "Dhaka", "area": "Uttara", "addressLine": "Sector 9"},
                                         "vehicleType": "motorcycle", "bagType": "large", "drivingLicenseNo": "DK" + nid[:8]}, token=token)
    rq = call("POST", "AdminVerification/Queue", {"kind": "rider", "status": "pending", "pageSize": 100}, token=A)
    call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": next(i for i in rq["items"] if i["email"] == email)["profileId"],
                                              "decision": "approved"}, token=A)
    call("POST", "RiderShift/Start", {"vehicleType": "motorcycle", "bagType": "large", "latitude": at[0], "longitude": at[1]}, token=token)
addr = call("POST", "Profile/UpsertAddress", {"label": "home", "recipientName": "Edge Customer", "phoneNumber": "01711000000",
                                             "address": {"district": "Dhaka", "area": "Uttara", "addressLine": "Sector 4"},
                                             "latitude": CUSTOMER_AT[0], "longitude": CUSTOMER_AT[1], "isDefault": True}, token=C)
step("setup done", f"shop {shop_id}, stock {stock()}")

try:
    # ------------------------------------------------------------------------------------------------ 1. customer cancel
    print("== 1. customer cancels a placed order")
    before = stock()
    o1 = place(qty=3)
    check("stock reserved", stock() == before - 3, f"{before} -> {stock()}")
    offer = wait_for(lambda: current_offer(R1), 5)
    check("nearest rider got the offer", offer is not None and offer["orderId"] == o1["orderId"])
    call("POST", "CustomerOrder/Cancel", {"orderId": o1["orderId"], "reason": "Changed my mind"}, token=C)
    check("order cancelled", order_status(o1["orderId"]) == "cancelled")
    check("stock restored", stock() == before, stock())
    check("pending offer withdrawn from rider", current_offer(R1) is None)
    call("POST", "CustomerOrder/Cancel", {"orderId": o1["orderId"], "reason": "again"}, token=C, expect=400)
    step("second cancel rejected (400)")
    check("cancelled orders do not count as usual picks", call("GET", "CustomerOrder/FrequentCategories", token=C) == [])
    call("GET", "CustomerOrder/FrequentCategories", expect=401)

    # ------------------------------------------------------------------------------------------------ 2. decline -> next rider
    print("== 2. rider declines -> next rider; delivery fails -> admin re-dispatch -> delivered")
    o2 = place()
    offer1 = wait_for(lambda: current_offer(R1), 5)
    check("offer to nearest rider", offer1 is not None and offer1["orderId"] == o2["orderId"])
    call("POST", f'RiderOffer/Decline/{offer1["offerId"]}', token=R1)
    offer2 = wait_for(lambda: current_offer(R2), 12)
    check("after decline the next rider got it", offer2 is not None and offer2["orderId"] == o2["orderId"])
    check("declining rider has no offer", current_offer(R1) is None)
    call("POST", f'RiderOffer/Accept/{offer2["offerId"]}', token=R2)
    check("accepted -> rider_assigned", order_status(o2["orderId"]) == "rider_assigned")
    usual = call("GET", "CustomerOrder/FrequentCategories?take=3", token=C)
    check("usual picks: vegetables from the placed order", [(u["id"], u["orderCount"]) for u in usual] == [(veg, 1)], usual)
    active = call("GET", "RiderDelivery/Active", token=R2)
    call("POST", "RiderDelivery/ReportFailure", {"deliveryId": active["deliveryId"], "reason": "Customer unreachable"}, token=R2)
    check("failure reported -> delivery_failed", order_status(o2["orderId"]) == "delivery_failed")
    call("POST", f'AdminOrder/Redispatch/{o2["orderId"]}', token=A)
    redo = wait_for(lambda: current_offer(R1) or current_offer(R2), 12)
    check("admin re-dispatch -> new offer", redo is not None and redo["orderId"] == o2["orderId"], "to " + ("near" if current_offer(R1) else "far") + " rider")
    rider_token = R1 if current_offer(R1) else R2
    call("POST", f'RiderOffer/Accept/{redo["offerId"]}', token=rider_token)
    so = next(i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 50}, token=F)["items"] if i["orderId"] == o2["orderId"])
    call("POST", f'FarmerOrder/Release/{so["shopOrderId"]}', token=F)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": call("GET", "RiderDelivery/Active", token=rider_token)["deliveryId"]}, token=rider_token)
    check("delivered after re-dispatch", order_status(o2["orderId"]) == "delivered")
    history = call("GET", f'AdminOrder/Get/{o2["orderId"]}', token=A)
    statuses = [h["toStatus"] for h in sorted(history["history"], key=lambda h: h["changedAt"])]
    check("status history recorded", "delivery_failed" in statuses and statuses[-1] == "delivered", statuses)

    # ------------------------------------------------------------------------------------------------ 3. offer expiry
    print("== 3. offer expires -> worker offers the next rider")
    o3 = place()
    first = wait_for(lambda: current_offer(R1) or current_offer(R2), 5)
    check("offer created", first is not None and first["orderId"] == o3["orderId"])
    first_rider, other = (R1, R2) if current_offer(R1) else (R2, R1)
    sql(f"update delivery.\"DeliveryOffers\" set \"ExpiresAt\" = now() - interval '1 second' where \"Id\" = '{first['offerId']}'")
    nxt = wait_for(lambda: current_offer(other), 25)
    check("worker expired it and offered the other rider", nxt is not None and nxt["orderId"] == o3["orderId"])
    check("expired offer recorded", sql(f"select \"Status\" from delivery.\"DeliveryOffers\" where \"Id\" = '{first['offerId']}'") == "expired")

    # ------------------------------------------------------------------------------------------------ 4. admin cancel
    print("== 4. admin cancels the order with a pending offer")
    before = stock()
    call("POST", "AdminOrder/Cancel", {"orderId": o3["orderId"], "reason": "Duplicate order"}, token=A)
    check("admin cancel -> cancelled", order_status(o3["orderId"]) == "cancelled")
    check("stock restored", stock() == before + 2, f"{before} -> {stock()}")
    check("offer withdrawn", current_offer(other) is None)

    # ------------------------------------------------------------------------------------------------ 5. online payments without keys
    print("== 5. card / mobile banking without gateway keys")
    # Without gateway keys the method is refused at checkout, so no unpayable order is created.
    # (With Stripe / SSLCommerz sandbox keys: order -> pending_payment -> CreateSession -> webhook/IPN -> placed.)
    for method in ("card", "mobile_banking"):
        before = stock()
        body = place(payment=method, expect=400)
        step(f"{method}: refused while gateway not configured (400)", body.get("errorMessage"))
        check(f"{method}: no stock reserved, no offer", stock() == before and current_offer(R1) is None and current_offer(R2) is None)
    call("POST", "CustomerCart/Clear", token=C)

    # ------------------------------------------------------------------------------------------------ 6. admin screens
    print("== 6. admin screens")
    paged = {"pageIndex": 1, "pageSize": 10}
    check("dashboard", "ordersToday" in call("GET", "AdminDashboard/Summary", token=A))
    check("users (riders)", call("POST", "AdminUser/GetAll", {**paged, "role": "rider"}, token=A)["totalCount"] >= 2)
    check("login logs", call("POST", "AdminUser/LoginLogs", paged, token=A)["totalCount"] > 0)
    check("shops search", call("POST", "AdminShop/GetAll", {**paged, "searchValue": f"Edge Farm {stamp}"}, token=A)["totalCount"] == 1)
    check("products by shop", call("POST", "AdminCatalog/Products", {**paged, "shopId": shop_id}, token=A)["totalCount"] == 1)
    check("orders by shop", call("POST", "AdminOrder/GetAll", {**paged, "shopId": shop_id}, token=A)["totalCount"] == 3)
    check("orders search by order no", call("POST", "AdminOrder/GetAll", {**paged, "searchValue": o2["orderNo"]}, token=A)["totalCount"] == 1)
    call("POST", "AdminDispatch/Waiting", paged, token=A); step("waiting orders")
    check("online riders", call("POST", "AdminDispatch/OnlineRiders", paged, token=A)["totalCount"] >= 2)
    call("POST", "AdminPayment/GetAll", paged, token=A); step("payments")
    call("POST", "AdminFinance/Withdrawals", paged, token=A); step("withdrawals")
    call("POST", "AdminFinance/CashDeposits", paged, token=A); step("cash deposits")
    check("platform wallet ledger", call("POST", "AdminFinance/WalletLedger", {**paged, "ownerType": "platform"}, token=A) is not None)
    call("POST", "AdminCatalog/Reviews", paged, token=A); step("reviews")
    call("POST", "AdminContent/Feedbacks", paged, token=A); step("feedbacks")
    check("settings", len(call("GET", "AdminSettings/GetAll", token=A)) > 0)
    check("delivery charge rules", len(call("GET", "AdminSettings/DeliveryChargeRules", token=A)) > 0)
    opts = {o["name"]: o["items"] for o in call("GET", "Lookup/Options?names=blog_category")}
    blog = call("POST", "AdminContent/UpsertBlog", {"title": f"Edge blog {stamp}", "summary": "Summary", "content": "Body text for the edge blog.",
                                                   "category": opts["blog_category"][0]["value"], "audience": "all",
                                                   "status": "published"}, token=A)
    check("blog published -> public list", any(b["id"] == blog for b in call("POST", "PublicContent/Blogs", {**paged, "pageSize": 50})["items"]))
    call("POST", f"AdminContent/DeleteBlog/{blog}", token=A)
    check("blog deleted -> gone from public list", all(b["id"] != blog for b in call("POST", "PublicContent/Blogs", {**paged, "pageSize": 50})["items"]))
    price = call("POST", "AdminContent/UpsertMarketPrice", {"productName": f"Edge Carrot {stamp}", "unit": "kg", "minPrice": 50, "maxPrice": 70,
                                                           "market": "Kawran Bazar"}, token=A)
    check("market price visible immediately (cache evicted)", any(p["id"] == price for p in call("GET", "PublicContent/MarketPrices")))
    call("POST", f"AdminContent/DeleteMarketPrice/{price}", token=A)
    check("market price removed immediately", all(p["id"] != price for p in call("GET", "PublicContent/MarketPrices")))

    print(f"\nPASSED {len(results)} steps")
finally:
    for token in (R1, R2):
        call("POST", "RiderShift/End", token=token, expect=(200, 400))
