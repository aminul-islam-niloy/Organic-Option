"""Creates fixed, easy-to-type local accounts for every app (safe to run again).

Needs: API on http://localhost:5001, Keycloak (D:\\Web Application\\keycloak) with realm organic-option.
Run:   python backend/tests/e2e/seed_dev_users.py "D:/Web Application/keycloak/.env"

Accounts (password DEV_PASSWORD below):
  customer@organicoption.local  -> customer app
  farmer@organicoption.local    -> farmer app (approved, shop "Green Valley Farm" with products)
  rider@organicoption.local     -> rider app (approved)
The admin app uses superadmin@organicoption.local with ORGANIC_SUPERADMIN_PASSWORD from the Keycloak .env.
"""
import json, sys, time, urllib.request, urllib.error, urllib.parse
from e2e_common import sign_agreement
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
DEV_PASSWORD = "Organic1234"
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))


def call(method, path, body=None, token=None, ok=(200,)):
    req = urllib.request.Request(f"{API}/{path}", data=json.dumps(body).encode() if body is not None else None, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, text = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, text = e.code, e.read().decode()
    if status not in ok:
        raise SystemExit(f"FAIL {method} {path}: {status} {text[:300]}")
    return status, (json.loads(text) if text and text[0] in "[{\"" else text)


def kc_admin_token():
    data = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": "backend-admin",
                                   "client_secret": env["ORGANIC_BACKEND_ADMIN_SECRET"]}).encode()
    with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r:
        return json.loads(r.read())["access_token"]


def kc_mark_verified(email):
    headers = {"Authorization": f"Bearer {kc_admin_token()}", "Content-Type": "application/json"}
    q = urllib.parse.urlencode({"email": email, "exact": "true"})
    with urllib.request.urlopen(urllib.request.Request(f"{KC}/admin/realms/{REALM}/users?{q}", headers=headers)) as r:
        user = json.loads(r.read())[0]
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{user['id']}", data=json.dumps({"emailVerified": True}).encode(),
                                 method="PUT", headers=headers)
    urllib.request.urlopen(req).read()


def login(email, password, app, ok=(200,)):
    return call("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app}, ok=ok)


def ensure_user(first, app, locale):
    """Registers the account when it does not exist yet, marks the e-mail verified, returns the login payload."""
    email = f"{app}@organicoption.local"
    status, payload = login(email, DEV_PASSWORD, app, ok=(200, 400, 401, 403))
    if status != 200:
        call("POST", "Authentication/Register", {"firstName": first, "lastName": "Demo", "email": email, "phoneNumber": "01711000000",
                                                  "password": DEV_PASSWORD, "appType": app, "locale": locale}, ok=(200, 409, 400))
        kc_mark_verified(email)
        status, payload = login(email, DEV_PASSWORD, app)
        print(f"  created  {email}")
    else:
        print(f"  exists   {email}")
    return email, payload["accessToken"], payload


def approve(admin, kind, email):
    _, queue = call("POST", "AdminVerification/Queue", {"kind": kind, "status": "pending", "pageSize": 200}, token=admin)
    item = next((i for i in queue["items"] if i["email"] == email), None)
    if item:
        call("POST", "AdminVerification/Review", {"kind": kind, "profileId": item["profileId"], "decision": "approved"}, token=admin)
        print(f"  approved {kind} {email}")


_, admin_login = login("superadmin@organicoption.local", env["ORGANIC_SUPERADMIN_PASSWORD"], "admin")
A = admin_login["accessToken"]

print("== customer")
c_email, C, _ = ensure_user("Customer", "customer", "bn")
call("POST", "Profile/UpsertAddress", {"label": "home", "recipientName": "Customer Demo", "phoneNumber": "01711000000",
                                       "address": {"district": "Dhaka", "area": "Motijheel", "addressLine": "Shapla Chattar"},
                                       "latitude": 23.7330, "longitude": 90.4172, "isDefault": True}, token=C)

print("== farmer")
f_email, F, _ = ensure_user("Farmer", "farmer", "bn")
shop_status, shop = call("GET", "FarmerShop/Get", token=F, ok=(200, 204, 404))
if shop_status != 200:
    call("POST", "FarmerProfile/Upsert", {"nationalId": "1234567890123", "farmName": "Green Valley Farm", "farmingExperienceYears": 5}, token=F)
    call("POST", "FarmerShop/Save", {"name": "Green Valley Farm", "description": "Fresh vegetables and fruit", "contactPhone": "01700000001",
                                     "address": {"district": "Dhaka", "area": "Dhanmondi", "addressLine": "Road 27"},
                                     "latitude": 23.7465, "longitude": 90.3760}, token=F)
    approve(A, "farmer", f_email)
    sign_agreement(F, "farmer")
    _, cats = call("GET", "Lookup/Categories")
    veg = next(c for c in cats if c["code"] == "vegetables")["value"]
    expires = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 30 * 86400))
    for name, price, discount in [("Tomato", 80, 10), ("Potato", 40, 0), ("Carrot", 60, 5)]:
        call("POST", "FarmerProduct/Upsert", {"name": name, "categoryId": veg, "unit": "kg", "unitPrice": price, "discountPercent": discount,
                                              "stockQuantity": 100, "minOrderQuantity": 1, "expiresAt": expires}, token=F)
    print("  shop + 3 products added")
    print("  shop status", call("GET", "FarmerShop/Get", token=F)[1]["status"])
else:
    approve(A, "farmer", f_email)
    sign_agreement(F, "farmer")

print("== rider")
r_email, R, r_login = ensure_user("Rider", "rider", "bn")
if not call("GET", "RiderProfile/Get", token=R, ok=(200, 404))[1].get("nationalId"):
    call("POST", "RiderProfile/Upsert", {"nationalId": "9876543210123", "dateOfBirth": "1995-05-05", "phoneNumber": "01800000002",
                                         "address": {"district": "Dhaka", "area": "Mohammadpur", "addressLine": "Block C"},
                                         "vehicleType": "bicycle", "bagType": "medium"}, token=R)
approve(A, "rider", r_email)
sign_agreement(R, "rider")

print("== check")
for email, app in [(c_email, "customer"), (f_email, "farmer"), (r_email, "rider")]:
    _, p = login(email, DEV_PASSWORD, app)
    info = p["loginInfo"]
    print(f"  ok  {app:8} {email}  roles {info['roles']}  farmer {info.get('farmerStatus')}  rider {info.get('riderStatus')}")
print(f"\nPassword for all three: {DEV_PASSWORD}")
