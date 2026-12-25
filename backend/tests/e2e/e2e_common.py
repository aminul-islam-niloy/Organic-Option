"""Shared helpers for the newer live scripts (e2e_cold_chain.py, …). Same conventions as e2e_flow.py."""
import base64, json, math, os, struct, subprocess, sys, time, uuid, zlib, urllib.request, urllib.error, urllib.parse

sys.stdout.reconfigure(encoding="utf-8")
API = os.environ.get("OO_API", "http://localhost:5001/api")  # another API, e.g. one with other settings
KC = "http://localhost:8180"
REALM = "organic-option"
PSQL = r"C:\Program Files\PostgreSQL\18\bin\psql.exe"
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))
stamp = str(int(time.time()))
results = []


def call(method, path, body=None, token=None, expect=200, locale=None, raw=None, content_type="application/json"):
    data = raw if raw is not None else (json.dumps(body).encode() if body is not None else None)
    req = urllib.request.Request(f"{API}/{path}", data=data, method=method)
    req.add_header("Content-Type", content_type)
    if token: req.add_header("Authorization", f"Bearer {token}")
    if locale: req.add_header("X-Locale", locale)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, text = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, text = e.code, e.read().decode()
    payload = json.loads(text) if text and text[0] in "[{\"" else text
    ok = status in expect if isinstance(expect, tuple) else status == expect
    if not ok:
        raise SystemExit(f"FAIL {method} {path}: {status} {text[:400]}")
    return payload


def step(name, value=None):
    results.append(name)
    print(f"  ok  {name}" + (f"  ->  {value}" if value is not None else ""))


def check(name, condition, value=None):
    if not condition:
        raise SystemExit(f"FAIL {name}: {value}")
    step(name, value)


def sql(query):
    r = subprocess.run([PSQL, "-h", "localhost", "-U", "postgres", "-d", "OrganicOption_Dev", "-At", "-c", query],
                       env={**os.environ, "PGPASSWORD": "999999999"}, capture_output=True, text=True, encoding="utf-8")
    if r.returncode:
        raise SystemExit(f"FAIL sql: {r.stderr.strip()[:300]}")
    return r.stdout.strip()


def wait_for(fn, seconds, every=1.0):
    end = time.time() + seconds
    while time.time() < end:
        value = fn()
        if value: return value
        time.sleep(every)
    return None


def kc_admin_token():
    data = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": "backend-admin",
                                   "client_secret": env["ORGANIC_BACKEND_ADMIN_SECRET"]}).encode()
    with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r:
        return json.loads(r.read())["access_token"]


def admin_login():
    return call("POST", "Authentication/Login", {"userName": "superadmin@organicoption.local", "password": env["ORGANIC_SUPERADMIN_PASSWORD"],
                                                  "appType": "admin"})["accessToken"]


def register(first, app, locale="en"):
    email = f"{first.lower()}.{stamp}@test.organicoption.local"
    r = call("POST", "Authentication/Register", {"firstName": first, "lastName": "Test", "email": email, "phoneNumber": "01711000000",
                                                  "password": "Test1234pass", "appType": app, "locale": locale})
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{r['userId']}", data=json.dumps({"emailVerified": True}).encode(), method="PUT")
    req.add_header("Content-Type", "application/json"); req.add_header("Authorization", f"Bearer {kc_admin_token()}")
    urllib.request.urlopen(req).read()
    return email, call("POST", "Authentication/Login", {"userName": email, "password": "Test1234pass", "appType": app})["accessToken"]


def signature_png(width=320, height=110):
    """A small PNG with a drawn line, as the signature box of the apps makes it."""
    dark = set()
    for i in range(3000):
        t = i / 3000
        x, y = 20 + t * (width - 40), height / 2 + math.sin(t * 22) * 30 * (1 - t * 0.6)
        dark.update((int(x) + dx, int(y) + dy) for dx in range(3) for dy in range(3))
    rows = b"".join(b"\0" + b"".join(b"\x14\x28\x1c\xff" if (x, y) in dark else b"\0\0\0\0" for x in range(width)) for y in range(height))
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b"")


def sign_agreement(token, app, name=None, locale=None):
    """BR-86: reads and signs the agreement of the caller's shop (app "farmer") or rider profile (app "rider"). Returns its id."""
    controller = {"farmer": "FarmerAgreement", "rider": "RiderAgreement"}[app]
    mine = call("GET", f"{controller}/Get", token=token, locale=locale)
    return call("POST", f"{controller}/Sign", {"version": mine["version"], "percent": mine["percentToSign"], "fullName": name or mine["signerName"],
                                               "signature": base64.b64encode(signature_png()).decode(), "accepted": True}, token=token, locale=locale)


def sign_account(email, password, app):
    """Signs for an account that exists already; does nothing when its agreement is signed."""
    token = call("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app})["accessToken"]
    if call("GET", f"{app.capitalize()}Agreement/Get", token=token, expect=(200, 204)) in (None, ""):
        return "no shop or profile yet"
    if call("GET", f"{app.capitalize()}Agreement/Get", token=token)["state"] == "signed":
        return "signed already"
    sign_agreement(token, app)
    return "signed now"


def approved_farmer(A, name, lat, lon, nid="5555555555555", percent=None):
    email, F = register(name, "farmer")
    call("POST", "FarmerProfile/Upsert", {"nationalId": nid, "farmName": name, "farmingExperienceYears": 2}, token=F)
    shop_id = call("POST", "FarmerShop/Save", {"name": f"{name} {stamp}", "description": "Live test shop", "contactPhone": "01700000011",
                                              "address": {"district": "Dhaka", "area": "Test area", "addressLine": "Road 1"},
                                              "latitude": lat, "longitude": lon}, token=F)
    q = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "pageSize": 100}, token=A)
    call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": next(i for i in q["items"] if i["email"] == email)["profileId"],
                                              "decision": "approved", "percent": percent}, token=A)
    sign_agreement(F, "farmer")
    return F, shop_id


def approved_rider(A, name, lat, lon, cold_box=False, bag="large", nid="6666666666666", percent=None):
    email, R = register(name, "rider")
    call("POST", "RiderProfile/Upsert", {"nationalId": nid, "dateOfBirth": "1997-07-07", "phoneNumber": "01800000011",
                                         "address": {"district": "Dhaka", "area": "Test area", "addressLine": "Road 2"},
                                         "vehicleType": "motorcycle", "bagType": bag, "hasColdBox": cold_box, "drivingLicenseNo": "DK" + nid[:6]}, token=R)
    q = call("POST", "AdminVerification/Queue", {"kind": "rider", "status": "pending", "pageSize": 100}, token=A)
    call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": next(i for i in q["items"] if i["email"] == email)["profileId"],
                                              "decision": "approved", "percent": percent}, token=A)
    sign_agreement(R, "rider")
    call("POST", "RiderShift/Start", {"vehicleType": "motorcycle", "bagType": bag, "hasColdBox": cold_box, "latitude": lat, "longitude": lon}, token=R)
    return R


def product(F, category_id, name, price=100, unit="kg", stock=50, cold=False):
    expires = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 5 * 86400))
    return call("POST", "FarmerProduct/Upsert", {"name": f"{name} {stamp}", "categoryId": category_id, "unit": unit, "unitPrice": price,
                                                "stockQuantity": stock, "minOrderQuantity": 1, "expiresAt": expires,
                                                "requiresPreservation": cold}, token=F)


def address(C, lat, lon, label="home"):
    return call("POST", "Profile/UpsertAddress", {"label": label, "recipientName": "Live Customer", "phoneNumber": "01711000000",
                                                 "address": {"district": "Dhaka", "area": "Test area", "addressLine": "House 3"},
                                                 "latitude": lat, "longitude": lon, "isDefault": True}, token=C)


def place(C, product_id, address_id, qty=2):
    call("POST", "CustomerCart/Clear", token=C)
    call("POST", "CustomerCart/SetItem", {"productId": product_id, "quantity": qty, "increment": False}, token=C)
    quote = call("POST", "CustomerCheckout/Quote", {"target": {"addressId": address_id}}, token=C)
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": address_id}, "paymentMethod": "cash_on_delivery",
                                                       "expectedTotal": quote["total"]}, token=C)


def shop_order(F, order_id):
    return next(i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 50}, token=F)["items"] if i["orderId"] == order_id)


def code_of(delivery_id):
    """The customer's code for this delivery (BR-102: the rider needs it, or a photo)."""
    return sql(f"""select o."DeliveryOtp" from sales."Orders" o join delivery."Deliveries" d on d."OrderId"=o."Id" where d."Id"='{delivery_id}'""")


def upload(path, token, png, fields=None, expect=200):
    """One picture as a form, with other fields."""
    line = "----live" + uuid.uuid4().hex
    parts = "".join(f'--{line}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n' for k, v in (fields or {}).items())
    raw = (parts + f'--{line}\r\nContent-Disposition: form-data; name="file"; filename="photo.png"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f"\r\n--{line}--\r\n".encode()
    return call("POST", path, raw=raw, content_type=f"multipart/form-data; boundary={line}", token=token, expect=expect)


def offer_of(token):
    o = call("GET", "RiderOffer/Current", token=token, expect=(200, 204))
    return o if o else None
