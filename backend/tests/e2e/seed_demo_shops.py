"""Creates demo shops spread around Dhaka so the customer app's "Shops near you" list, distance filter and map have
realistic data: different names, areas and distances (about 0.3 km to 40 km from Dhanmondi). Safe to run again.

Needs: API on http://localhost:5001, Keycloak (D:\\Web Application\\keycloak) with realm organic-option.
Run:   python backend/tests/e2e/seed_demo_shops.py "D:/Web Application/keycloak/.env"

Each shop belongs to its own approved farmer account shop01@organicoption.local ... (password DEV_PASSWORD), has 2-3
products in its own categories, and a few shops are set closed so the open/closed pins and the "Open now" filter show.
Distances in the comments are from Dhanmondi 27 (23.7465, 90.3860), the position the UI checks use.
"""
import json, sys, time, urllib.request, urllib.error, urllib.parse
from e2e_common import sign_agreement
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
DEV_PASSWORD = "Organic1234"
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))

# (name, description, district, area, address line, lat, lon, open, [(product, category code, unit, price, discount)])
SHOPS = [
    ("Dhanmondi Lake Organics", "Leafy greens picked every morning", "Dhaka", "Dhanmondi", "Road 8A, near the lake", 23.7482, 90.3832, True,
     [("Red Amaranth (Lal Shak)", "vegetables", "kg", 50, 0), ("Spinach", "vegetables", "kg", 45, 5), ("Green Chilli", "vegetables", "kg", 120, 0)]),
    ("Kawran Bazar Fresh Fish", "River fish straight from the morning auction", "Dhaka", "Kawran Bazar", "Kitchen Market", 23.7510, 90.3935, True,
     [("Rui Fish", "fish", "kg", 380, 0), ("Pangas", "fish", "kg", 190, 5)]),
    ("Lalmatia Fruit Corner", "Seasonal fruit from Rajshahi and Dinajpur", "Dhaka", "Lalmatia", "Block D", 23.7568, 90.3705, True,
     [("Mango (Himsagar)", "fruits", "kg", 140, 10), ("Lychee", "fruits", "dozen", 90, 0), ("Guava", "fruits", "kg", 80, 0)]),
    ("Hazaribagh Dairy House", "Fresh cow milk and home-made ghee", "Dhaka", "Hazaribagh", "Sher-e-Bangla Road", 23.7335, 90.3655, False,
     [("Cow Milk", "dairy", "liter", 95, 0), ("Ghee", "dairy", "kg", 1350, 5)]),
    ("Mohammadpur Spice Market", "Ground and whole spices, no mixing", "Dhaka", "Mohammadpur", "Town Hall Market", 23.7655, 90.3585, True,
     [("Turmeric Powder", "spices", "kg", 320, 0), ("Red Chilli Powder", "spices", "kg", 420, 5)]),
    ("Gulshan Honey & Oil", "Sundarbans honey and cold-pressed mustard oil", "Dhaka", "Gulshan", "Gulshan 2 Circle", 23.7935, 90.4145, True,
     [("Sundarbans Honey", "honey-oil", "kg", 900, 10), ("Mustard Oil", "honey-oil", "liter", 280, 0)]),
    ("Mirpur Poultry Farm", "Farm eggs and free-range chicken", "Dhaka", "Mirpur 10", "Section 10, Block A", 23.8070, 90.3685, True,
     [("Farm Eggs", "eggs-poultry", "dozen", 150, 0), ("Deshi Chicken", "eggs-poultry", "kg", 520, 0)]),
    ("Keraniganj Rice Mill", "Aromatic rice and lentils from the mill", "Dhaka", "Keraniganj", "Zinjira", 23.6985, 90.3450, False,
     [("Chinigura Rice", "crops-grains", "kg", 140, 0), ("Red Lentils", "crops-grains", "kg", 115, 5)]),
    ("Uttara Sweet Kitchen", "Dates, sweets and home-baked cakes", "Dhaka", "Uttara", "Sector 7", 23.8740, 90.3980, True,
     [("Medjool Dates", "dates-desserts", "kg", 1400, 5), ("Chocolate Cake", "cakes", "item", 850, 0)]),
    ("Savar Green Fields", "Vegetables from our own fields in Savar", "Dhaka", "Savar", "Hemayetpur", 23.8585, 90.2670, True,
     [("Potato", "vegetables", "kg", 35, 0), ("Cauliflower", "vegetables", "item", 45, 0), ("Tomato", "vegetables", "kg", 70, 10)]),
    ("Narayanganj Meat House", "Halal beef and mutton, cut to order", "Narayanganj", "Chashara", "Bangabandhu Road", 23.6240, 90.5000, True,
     [("Beef", "meat", "kg", 780, 0), ("Mutton", "meat", "kg", 1150, 0)]),
    ("Munshiganj Potato Growers", "Potatoes and onions from the char lands", "Munshiganj", "Sreenagar", "Bhagyakul", 23.5430, 90.3300, False,
     [("Diamond Potato", "vegetables", "kg", 32, 0), ("Onion", "vegetables", "kg", 75, 0)]),
    ("Gazipur Cattle Farm", "Healthy cattle and goats, delivered", "Gazipur", "Joydebpur", "Chandana Chowrasta", 24.0000, 90.4205, True,
     [("Black Bengal Goat", "cattle", "item", 18000, 0)]),
    ("Manikganj Mustard Farm", "Mustard oil and honey from our own fields", "Manikganj", "Manikganj Sadar", "Bus stand road", 23.8620, 90.0050, True,
     [("Mustard Flower Honey", "honey-oil", "kg", 650, 0), ("Mustard Oil", "honey-oil", "liter", 260, 5)]),
]


def call(method, path, body=None, token=None, ok=(200,)):
    """One API call; waits and retries while the API's rate limit answers 429 (logins are limited)."""
    for attempt in range(12):
        status, text, retry_after = send(method, path, body, token)
        if status != 429:
            break
        time.sleep(int(retry_after or 10))
    if status not in ok:
        raise SystemExit(f"FAIL {method} {path}: {status} {text[:300]}")
    return status, (json.loads(text) if text and text[0] in "[{\"" else text)


def send(method, path, body, token):
    req = urllib.request.Request(f"{API}/{path}", data=json.dumps(body).encode() if body is not None else None, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            return r.status, r.read().decode(), None
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode(), e.headers.get("Retry-After")


def kc_mark_verified(email):
    data = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": "backend-admin",
                                   "client_secret": env["ORGANIC_BACKEND_ADMIN_SECRET"]}).encode()
    with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r:
        token = json.loads(r.read())["access_token"]
    headers = {"Authorization": f"Bearer {token}", "Content-Type": "application/json"}
    q = urllib.parse.urlencode({"email": email, "exact": "true"})
    with urllib.request.urlopen(urllib.request.Request(f"{KC}/admin/realms/{REALM}/users?{q}", headers=headers)) as r:
        user = json.loads(r.read())[0]
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{user['id']}", data=json.dumps({"emailVerified": True}).encode(),
                                 method="PUT", headers=headers)
    urllib.request.urlopen(req).read()


def login(email, password, app, ok=(200,)):
    return call("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app}, ok=ok)


def farmer_token(n, shop_name):
    email = f"shop{n:02d}@organicoption.local"
    status, payload = login(email, DEV_PASSWORD, "farmer", ok=(200, 400, 401, 403))
    if status != 200:
        call("POST", "Authentication/Register", {"firstName": shop_name.split()[0], "lastName": "Farmer", "email": email,
                                                  "phoneNumber": f"0171200{n:04d}", "password": DEV_PASSWORD, "appType": "farmer",
                                                  "locale": "bn"}, ok=(200, 409, 400))
        kc_mark_verified(email)
        status, payload = login(email, DEV_PASSWORD, "farmer")
    return email, payload["accessToken"]


def approve(admin, email):
    _, queue = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "pageSize": 200}, token=admin)
    item = next((i for i in queue["items"] if i["email"] == email), None)
    if item:
        call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "approved"}, token=admin)


_, admin_login = login("superadmin@organicoption.local", env["ORGANIC_SUPERADMIN_PASSWORD"], "admin")
A = admin_login["accessToken"]
_, cats = call("GET", "Lookup/Categories")
category = {c["code"]: c["value"] for c in cats}
expires = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 60 * 86400))

for n, (name, about, district, area, line, lat, lon, is_open, products) in enumerate(SHOPS, start=1):
    email, F = farmer_token(n, name)
    status, _ = call("GET", "FarmerShop/Get", token=F, ok=(200, 204, 404))
    created = status != 200
    if created:
        call("POST", "FarmerProfile/Upsert", {"nationalId": f"19900000{n:05d}", "farmName": name, "farmingExperienceYears": 3 + n % 9}, token=F)
    # Save every run: keeps name, place and position in step with this list.
    call("POST", "FarmerShop/Save", {"name": name, "description": about, "contactPhone": f"0171300{n:04d}",
                                     "address": {"district": district, "area": area, "addressLine": line},
                                     "latitude": lat, "longitude": lon}, token=F)
    approve(A, email)
    sign_agreement(F, "farmer")  # BR-86: without it the shop stays closed
    if created:
        for product, code, unit, price, discount in products:
            call("POST", "FarmerProduct/Upsert", {"name": product, "categoryId": category[code], "unit": unit, "unitPrice": price,
                                                  "discountPercent": discount, "stockQuantity": 200, "minOrderQuantity": 1,
                                                  "expiresAt": expires}, token=F)
    call("POST", "FarmerShop/SetOpen", {"isOpen": is_open}, token=F)
    print(f"  {'created' if created else 'updated'}  {name:28} {area:16} {'open' if is_open else 'closed'}")

print("== check (from Dhanmondi 27)")
for km in (0.5, 2, 7, 15, 30, 50):
    _, page = call("POST", "PublicShop/Nearby", {"latitude": 23.7465, "longitude": 90.3860, "radiusKm": km, "pageSize": 100})
    demo = [s for s in page["items"] if s["name"] in {s[0] for s in SHOPS}]
    print(f"  {km:>4} km: {page['totalCount']:3} shops, {len(demo)} demo")
print(f"\nPassword for every shopNN@organicoption.local account: {DEV_PASSWORD}")
