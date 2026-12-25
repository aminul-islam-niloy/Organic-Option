"""End-to-end integration pass for Organic Option (INT-001) against the local stack.

Needs: API on http://localhost:5001, Keycloak (D:\Web Application\keycloak, docker compose) with realm organic-option, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_flow.py "D:/Web Application/keycloak/.env"
Creates real users/orders with unique e-mails (…@test.organicoption.local) on every run.
"""
import json, sys, time, urllib.request, urllib.error, urllib.parse
from e2e_common import code_of, sign_agreement
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))
stamp = str(int(time.time()))
results = []


def call(method, path, body=None, token=None, locale=None, expect=200, raw_url=None):
    url = raw_url or f"{API}/{path}"
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(url, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", f"Bearer {token}")
    if locale: req.add_header("X-Locale", locale)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, text = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, text = e.code, e.read().decode()
    payload = json.loads(text) if text and text[0] in "[{\"" else text
    if status != expect:
        raise SystemExit(f"FAIL {method} {path}: {status} {text[:400]}")
    return payload


def step(name, value=None):
    results.append(name)
    print(f"  ok  {name}" + (f"  ->  {value}" if value is not None else ""))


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
    r = call("POST", "Authentication/Register", {"firstName": first, "lastName": "Test", "email": email, "phoneNumber": "01711000000",
                                                  "password": "Test1234pass", "appType": app, "locale": locale})
    mark_email_verified(r["userId"])  # simulates clicking the verification link (no SMTP configured)
    tok = login(email, "Test1234pass", app)
    return email, tok["accessToken"], tok


print("== identity")
admin = login("superadmin@organicoption.local", env["ORGANIC_SUPERADMIN_PASSWORD"], "admin")
A = admin["accessToken"]; step("super-admin login (admin app)", admin["loginInfo"]["roles"])
call("POST", "Authentication/Login", {"userName": "superadmin@organicoption.local", "password": env["ORGANIC_SUPERADMIN_PASSWORD"], "appType": "rider"}, expect=403)
step("super-admin blocked from rider app (403)")
f_email, F, f_login = register("Farmer", "farmer"); step("farmer registered + login", f_login["loginInfo"]["farmerStatus"])
r_email, R, r_login = register("Rider", "rider"); step("rider registered + login", r_login["loginInfo"]["riderStatus"])
c_email, C, c_login = register("Customer", "customer", "bn"); step("customer registered (bn) + login", c_login["loginInfo"]["locale"])
refreshed = call("POST", "Authentication/RefreshToken", {"refreshToken": c_login["refreshToken"], "appType": "customer"})
step("refresh token", bool(refreshed["accessToken"]))
call("GET", "Profile/Me", token=C); step("profile/me")

print("== farmer onboarding + admin approval")
call("POST", "FarmerProfile/Upsert", {"nationalId": "1234567890123", "farmName": "E2E Farm", "farmingExperienceYears": 5}, token=F)
shop_id = call("POST", "FarmerShop/Save", {"name": f"E2E Farm {stamp}", "description": "Fresh vegetables", "contactPhone": "01700000001",
                                          "address": {"district": "Dhaka", "area": "Dhanmondi", "addressLine": "Road 27"},
                                          "latitude": 23.7465, "longitude": 90.3760}, token=F)
step("farmer profile + shop", call("GET", "FarmerShop/Get", token=F)["status"])
queue = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "pageSize": 100}, token=A)
fp = next(i for i in queue["items"] if i["email"] == f_email)
call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": fp["profileId"], "decision": "approved"}, token=A)
sign_agreement(F, "farmer")
step("admin approved farmer -> shop", call("GET", "FarmerShop/Get", token=F)["status"])

cats = call("GET", "Lookup/Categories", locale="bn")
veg = next(c for c in cats if c["code"] == "vegetables")["value"]
expires = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 3 * 86400))
p1 = call("POST", "FarmerProduct/Upsert", {"name": f"E2E Tomato {stamp}", "categoryId": veg, "unit": "kg", "unitPrice": 80, "discountPercent": 10,
                                          "stockQuantity": 50, "minOrderQuantity": 1, "expiresAt": expires}, token=F)
p2 = call("POST", "FarmerProduct/Upsert", {"name": f"E2E Potato {stamp}", "categoryId": veg, "unit": "kg", "unitPrice": 40,
                                          "stockQuantity": 100, "minOrderQuantity": 1, "expiresAt": expires}, token=F)
step("farmer added 2 products")

print("== rider onboarding + shift")
call("POST", "RiderProfile/Upsert", {"nationalId": "9876543210123", "dateOfBirth": "1995-05-05", "phoneNumber": "01800000002",
                                     "address": {"district": "Dhaka", "area": "Mohammadpur", "addressLine": "Block C"},
                                     "vehicleType": "bicycle", "bagType": "medium"}, token=R)
rq = call("POST", "AdminVerification/Queue", {"kind": "rider", "status": "pending", "pageSize": 100}, token=A)
rp = next(i for i in rq["items"] if i["email"] == r_email)
call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": rp["profileId"], "decision": "approved"}, token=A)
sign_agreement(R, "rider")
call("POST", "RiderShift/Start", {"vehicleType": "bicycle", "bagType": "medium", "latitude": 23.7480, "longitude": 90.3790}, token=R)
step("rider approved + on shift", call("GET", "RiderShift/Current", token=R)["canReceiveOffers"])

print("== customer checkout (COD)")
nearby = call("POST", "PublicShop/Nearby", {"latitude": 23.7330, "longitude": 90.4172, "radiusKm": 7, "searchValue": "E2E Farm"})
step("nearby shops (PostGIS)", [ (s["name"], s["distanceKm"]) for s in nearby["items"] ][:1])
addr = call("POST", "Profile/UpsertAddress", {"label": "home", "recipientName": "Customer Test", "phoneNumber": "01711000000",
                                             "address": {"district": "Dhaka", "area": "Motijheel", "addressLine": "Shapla Chattar"},
                                             "latitude": 23.7330, "longitude": 90.4172, "isDefault": True}, token=C)
call("POST", "CustomerCart/SetItem", {"productId": p1, "quantity": 3, "increment": True}, token=C)
call("POST", "CustomerCart/SetItem", {"productId": p2, "quantity": 2, "increment": True}, token=C)
cart = call("GET", "CustomerCart/Get", token=C); step("cart", f'{cart["itemCount"]} items, subtotal {cart["subtotal"]}')
quote = call("POST", "CustomerCheckout/Quote", {"target": {"addressId": addr}}, token=C)
step("quote", f'subtotal {quote["subtotal"]} - discount {quote["discountTotal"]} + delivery {quote["deliveryCharge"]} = {quote["total"]}')
order = call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": addr}, "paymentMethod": "cash_on_delivery",
                                                     "expectedTotal": quote["total"]}, token=C, locale="bn")
step("order placed", f'{order["orderNo"]} status {order["status"]} total {order["total"]}')
stock = call("GET", f"FarmerProduct/Get/{p1}", token=F)["stockQuantity"]; step("stock reserved (50-3)", stock)

print("== shop accepts (BR-37) -> dispatch -> rider")
board = call("POST", "FarmerOrder/GetAll", {"status": "pending"}, token=F)
so = next(i for i in board["items"] if i["orderId"] == order["orderId"])
call("POST", f'FarmerOrder/Accept/{so["shopOrderId"]}', token=F)
step("shop accepted", call("GET", f'CustomerOrder/Get/{order["orderId"]}', token=C)["status"])
offer = None
for _ in range(15):  # accept dispatches at once; the worker retries every 10 s
    offer = call("GET", "RiderOffer/Current", token=R)
    if offer: break
    time.sleep(2)
if not offer:
    raise SystemExit("FAIL no offer for rider")
step("rider got offer", f'earning {offer["estimatedEarning"]}, eta {offer["estimatedMinutes"]} min, {offer["secondsLeft"]}s left, COD {offer["cashToCollect"]}')
delivery_id = call("POST", f'RiderOffer/Accept/{offer["offerId"]}', token=R)
step("rider accepted", call("GET", f'CustomerOrder/Get/{order["orderId"]}', token=C)["status"])

print("== farmer release -> rider delivers")
board = call("POST", "FarmerOrder/GetAll", {"status": "preparing"}, token=F)
so = next(i for i in board["items"] if i["orderId"] == order["orderId"])
call("POST", f'FarmerOrder/Release/{so["shopOrderId"]}', token=F)
step("farmer released", call("GET", f'CustomerOrder/Get/{order["orderId"]}', token=C)["status"])
track = call("GET", f'CustomerOrder/Track/{order["orderId"]}', token=C); step("customer tracking (rider shown)", track["rider"]["name"] if track["rider"] else None)
active = call("GET", "RiderDelivery/Active", token=R)
call("POST", "RiderDelivery/Confirm", {"deliveryId": active["deliveryId"], "otp": code_of(active["deliveryId"])}, token=R)
final = call("GET", f'CustomerOrder/Get/{order["orderId"]}', token=C)
step("delivered", f'{final["status"]}, payment {final["paymentStatus"]}, canReview {final["canReview"]}')

print("== money")
fw = call("GET", "FarmerWallet/Get", token=F); step("farmer wallet", f'balance {fw["balance"]}')
rw = call("GET", "RiderWallet/Get", token=R); step("rider wallet", f'balance {rw["balance"]}, cash in hand {rw["cashInHand"]}')
call("POST", "CustomerReview/Create", {"orderId": order["orderId"], "shopId": shop_id, "rating": 5, "comment": "Fresh!"}, token=C)
step("review", call("GET", f"PublicShop/Get/{shop_id}")["averageRating"])
wd = call("POST", "FarmerWallet/RequestWithdrawal", {"amount": 150, "method": "bkash", "accountNumber": "01700000001"}, token=F)
call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": wd, "decision": "approve"}, token=A)
call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": wd, "decision": "mark_paid", "transactionReference": "BK123"}, token=A)
step("withdrawal approved + paid", f'farmer balance now {call("GET", "FarmerWallet/Get", token=F)["balance"]}')
dep = call("POST", "RiderWallet/SubmitCashDeposit", {"amount": rw["cashInHand"], "method": "bkash", "reference": "DEP1"}, token=R)
call("POST", "AdminFinance/ReviewCashDeposit", {"depositId": dep, "confirm": True}, token=A)
step("cash deposit confirmed", f'rider cash in hand now {call("GET", "RiderWallet/Get", token=R)["cashInHand"]}')

print("== notifications / dashboard")
notes = call("POST", "Notification/GetAll", {"pageSize": 5}, token=C)
step("customer notifications (bn)", [n["title"] for n in notes["items"]][:3])
dash = call("GET", "AdminDashboard/Summary", token=A)
step("admin dashboard", f'ordersToday {dash["ordersToday"]}, platform balance {dash["platformBalance"]}')
print(f"\nPASSED {len(results)} steps")
