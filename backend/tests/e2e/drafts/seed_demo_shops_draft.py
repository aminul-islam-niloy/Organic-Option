"""Creates 14 demo shops with real photos, so the customer app looks like a running market: ten shops in five areas of
Dhaka (two each in Dhanmondi, Mohammadpur, Gulshan, Mirpur and Uttara) and four farther away (15-41 km) for the
distance filter and the map. Together they have products in every category.

Safe to run again: shops and products are found by account and name, a photo that is already stored is not sent a second
time, and every run renews the best-before dates and the stock. Run it again when products have gone off: the few
"expiring soon" offers last only two days, the rest at least two weeks.

Needs: API on http://localhost:5001, Keycloak (D:\\Web Application\\keycloak) with realm organic-option, object storage
       on :8333, Python with Pillow.
Run:   python backend/tests/e2e/seed_demo_shops.py "D:/Web Application/keycloak/.env"
       ... --fetch-photos      only download the photos (the first time a few minutes, later nothing to do)
       ... --hide-test-shops   only suspend the shops that automatic tests left behind (nothing is deleted; an admin can
                               set them active again)

Photos: demo_photos.json lists every file with its author, licence (only CC0 / public domain) and source page. The
pictures themselves are not in the repository; they are kept in .photo-cache/ (git-ignored).
Accounts: shop01@organicoption.local ... shop14@organicoption.local, password DEV_PASSWORD.
Distances are from Dhanmondi 27 (23.7465, 90.3860), the position the UI checks use.
"""
import hashlib, http.client, io, json, os, re, sys, time, urllib.request, urllib.error, urllib.parse, uuid
from PIL import Image, ImageDraw, ImageFont, ImageOps
from e2e_common import sign_agreement
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
DEV_PASSWORD = "Organic1234"
HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, ".photo-cache")
USER_AGENT = "demo-photo-fetcher/1.0"
MAX_PIXELS, JPEG_QUALITY = 1600, 82
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))


def product(name, category, unit, price, discount, stock, days, photos, en, bn, harvested=None, new_customer=False):
    """`days` until the best-before date, `harvested` = hours since the harvest (fresh goods only)."""
    return dict(name=name, category=category, unit=unit, price=price, discount=discount, stock=stock, days=days, photos=photos,
                text=f"{en}\n\n{bn}", harvested=harvested, campaigns="new_customer" if new_customer else "none")


def shop(name, text, district, area, line, lat, lon, is_open, cover, logo, products):
    return dict(name=name, text=text, district=district, area=area, line=line, lat=lat, lon=lon, open=is_open, cover=cover, logo=logo,
                products=products)


# The position in this list is the account number: the first shop belongs to shop01@organicoption.local.
SHOPS = [
@@SHOPS@@
]

# Shops of automatic tests: "<name> <unix time>", for example "Edge Farm 1796335243"; their owners have an address below.
TEST_SHOP = re.compile(r"^\D.* (1[6-9]\d{8})$")
TEST_OWNER = "@test.organicoption.local"
TEST_RUNNING_MINUTES = 60


# ------------------------------------------------------------------ API

def call(method, path, body=None, token=None, ok=(200,), raw=None, content_type="application/json"):
    """One API call; waits while the rate limit answers 429 (logins are limited) and while the API restarts."""
    for attempt in range(40):
        try:
            status, text, retry_after = send(method, path, body, token, raw, content_type)
        except urllib.error.URLError as e:
            # Only a refused connection is tried again: the call never arrived, so nothing can be done twice.
            if not isinstance(e.reason, ConnectionRefusedError): raise SystemExit(f"FAIL {method} {path}: {e.reason}. Run the script again.")
            if attempt == 0: print("  the API does not answer, waiting ...")
            time.sleep(5)
            continue
        if status != 429:
            break
        time.sleep(int(retry_after or 10))
    else:
        raise SystemExit(f"FAIL {method} {path}: no answer from the API")
    if status not in ok:
        raise SystemExit(f"FAIL {method} {path}: {status} {text[:300]}")
    return status, (json.loads(text) if text and text[0] in "[{\"" else text)


def send(method, path, body, token, raw, content_type):
    data = raw if raw is not None else json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(f"{API}/{path}", data=data, method=method)
    req.add_header("Content-Type", content_type)
    if token: req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            return r.status, r.read().decode(), None
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode(), e.headers.get("Retry-After")


def upload(path, file_name, content, token):
    boundary = uuid.uuid4().hex
    kind = "image/png" if file_name.endswith(".png") else "image/jpeg"
    raw = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{file_name}"\r\nContent-Type: {kind}\r\n\r\n').encode() \
        + content + f"\r\n--{boundary}--\r\n".encode()
    return call("POST", path, token=token, raw=raw, content_type=f"multipart/form-data; boundary={boundary}")[1]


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


def admin_token():
    return login("superadmin@organicoption.local", env["ORGANIC_SUPERADMIN_PASSWORD"], "admin")[1]["accessToken"]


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
    _, queue = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "searchValue": email, "pageSize": 100}, token=admin)
    item = next((i for i in queue["items"] if i["email"] == email), None)
    if item:
        call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "approved"}, token=admin)


# ------------------------------------------------------------------ photos

class Downloader:
    """One request after another with a pause, over one kept connection per host."""

    def __init__(self):
        self.connections = {}

    def get(self, url):
        for attempt in range(6):
            parts = urllib.parse.urlsplit(url)
            try:
                connection = self.connections.get(parts.netloc)
                if connection is None:
                    connection = self.connections[parts.netloc] = http.client.HTTPSConnection(parts.netloc, timeout=60)
                connection.request("GET", parts.path + (f"?{parts.query}" if parts.query else ""), headers={"User-Agent": USER_AGENT})
                response = connection.getresponse()
                content = response.read()
            except (OSError, http.client.HTTPException):
                self.connections.pop(parts.netloc, None)
                time.sleep(3)
                continue
            if response.status in (301, 302, 303, 307, 308):
                url = urllib.parse.urljoin(url, response.getheader("Location"))
            elif response.status in (429, 500, 502, 503):
                wait = response.getheader("Retry-After") or ""
                time.sleep(min(int(wait) if wait.isdigit() else 15, 120) + 1)
            elif response.status == 200:
                time.sleep(1)
                return content
            else:
                raise SystemExit(f"FAIL {url}: {response.status}")
        raise SystemExit(f"FAIL {url}: no answer. Run the script again, the finished photos are kept.")


PHOTOS = {p["file"]: p for p in json.load(open(os.path.join(HERE, "demo_photos.json"), encoding="utf-8"))}
downloader = Downloader()


def photo(file_name):
    """The photo ready for the upload: turned upright, cut when the list says so, at most 1600 px, JPEG."""
    entry = PHOTOS[file_name]
    recipe = json.dumps([entry["download_url"], entry.get("crop"), MAX_PIXELS, JPEG_QUALITY])
    ready = os.path.join(CACHE, f"{file_name[:-4]}.{hashlib.sha256(recipe.encode()).hexdigest()[:8]}.jpg")
    if not os.path.exists(ready):
        original = os.path.join(CACHE, "original", f"{file_name[:-4]}.{hashlib.sha256(entry['download_url'].encode()).hexdigest()[:8]}")
        if not os.path.exists(original):
            os.makedirs(os.path.dirname(original), exist_ok=True)
            print(f"  download  {file_name}", flush=True)
            write(original, downloader.get(entry["download_url"]))
        with Image.open(original) as source:
            image = ImageOps.exif_transpose(source).convert("RGB")
        if entry.get("crop"):  # left, top, right, bottom as parts of the width and height
            left, top, right, bottom = entry["crop"]
            image = image.crop((round(left * image.width), round(top * image.height), round(right * image.width), round(bottom * image.height)))
        image.thumbnail((MAX_PIXELS, MAX_PIXELS), Image.Resampling.LANCZOS)
        out = io.BytesIO()
        image.save(out, "JPEG", quality=JPEG_QUALITY, optimize=True, progressive=True)
        write(ready, out.getvalue())
    with open(ready, "rb") as f:
        return f.read()


def write(path, content):
    with open(path + ".part", "wb") as f:
        f.write(content)
    os.replace(path + ".part", path)


def logo(letters, colour):
    """A plain sign for the shop: two letters and a leaf, drawn here."""
    size = 512
    image = Image.new("RGB", (size, size), colour)
    draw = ImageDraw.Draw(image)
    draw.text((size / 2, size * 0.57), letters, fill="white", font=ImageFont.load_default(230), anchor="mm", stroke_width=5, stroke_fill="white")
    for box, start in (((216, 40, 336, 160), 180), ((176, 60, 266, 150), 270)):  # two leaves on a short stem
        left, top, right, bottom = box
        side = right - left
        leaf = Image.new("L", (side, side), 0)
        pen = ImageDraw.Draw(leaf)
        pen.pieslice((0, 0, 2 * side, 2 * side), 180, 270, fill=255)
        other = Image.new("L", (side, side), 0)
        ImageDraw.Draw(other).pieslice((-side, -side, side, side), 0, 90, fill=255)
        leaf = Image.composite(leaf, Image.new("L", (side, side), 0), other)
        if start == 270: leaf = ImageOps.mirror(leaf)
        image.paste("white", (left, top), leaf)
    draw.line((256, 128, 256, 184), fill="white", width=9)
    out = io.BytesIO()
    image.save(out, "PNG", optimize=True)
    return out.getvalue()


def stored(url):
    """Fingerprint of a file in the object storage, None when it is missing."""
    if not url: return None
    try:
        with urllib.request.urlopen(url, timeout=30) as r:
            return fingerprint(r.read())
    except urllib.error.HTTPError:
        return None


fingerprint = lambda content: hashlib.sha256(content).hexdigest()


# ------------------------------------------------------------------ steps

def save_product(token, wanted, existing, category):
    """Creates or renews one product. Returns its id and whether it is new."""
    now = time.time()
    moment = lambda seconds: time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(seconds))
    body = {"name": wanted["name"], "description": wanted["text"], "categoryId": category[wanted["category"]], "unit": wanted["unit"],
            "unitPrice": wanted["price"], "discountPercent": wanted["discount"], "stockQuantity": wanted["stock"], "minOrderQuantity": 1,
            "campaigns": wanted["campaigns"], "expiresAt": moment(now + wanted["days"] * 86400),
            "harvestedAt": moment(now - wanted["harvested"] * 3600) if wanted["harvested"] else None}
    if existing is None:
        return call("POST", "FarmerProduct/Upsert", body, token=token)[1], True
    if existing["status"] == "blocked":
        print(f"      {wanted['name']}: blocked by an admin, left as it is")
        return existing["id"], False
    call("POST", "FarmerProduct/Upsert", {**body, "id": existing["id"], "color": existing.get("color"), "tagId": existing.get("tagId"),
                                          "requiresPreservation": existing["requiresPreservation"]}, token=token)
    change = wanted["stock"] - existing["stockQuantity"]
    if change:
        call("POST", "FarmerProduct/AdjustStock", {"productId": existing["id"], "quantityChange": change, "note": "Demo stock renewed"}, token=token)
    if existing["status"] == "hidden":
        call("POST", "FarmerProduct/SetAvailability", {"productId": existing["id"], "isAvailable": True, "hidden": False}, token=token)
    return existing["id"], False


def save_photos(token, product_id, files, images):
    """Brings the product's photos in step with the list. Returns the number of uploads."""
    wanted = [photo(f) for f in files]
    have = [stored(i["url"]) for i in images]
    if have != [fingerprint(w) for w in wanted[:len(have)]]:  # other pictures or another order: start again
        for image in images:
            call("POST", f"FarmerProduct/DeleteImage/{image['id']}", token=token)
        have = []
    for file_name, content in list(zip(files, wanted))[len(have):]:
        upload(f"FarmerProduct/UploadImage/{product_id}", file_name, content, token)
    return len(wanted) - len(have)


def save_shop_image(token, kind, file_name, content, current):
    if stored(current) == fingerprint(content): return 0
    upload(f"FarmerShop/UploadImage?kind={kind}", file_name, content, token)
    return 1


def seed():
    A = admin_token()
    _, cats = call("GET", "Lookup/Categories")
    category = {c["code"]: c["value"] for c in cats}
    uploads = 0
    for n, s in enumerate(SHOPS, start=1):
        email, F = farmer_token(n, s["name"])
        status, mine = call("GET", "FarmerShop/Get", token=F, ok=(200, 204, 404))
        created = status != 200
        if created: mine = {}
        call("POST", "FarmerProfile/Upsert", {"nationalId": f"19900000{n:05d}", "farmName": s["name"], "farmingExperienceYears": 3 + n % 9}, token=F)
        # Save every run: keeps name, place and position in step with this list.
        call("POST", "FarmerShop/Save", {"name": s["name"], "description": s["text"], "notice": mine.get("notice"), "contactPhone": f"0171300{n:04d}",
                                         "address": {"district": s["district"], "area": s["area"], "addressLine": s["line"]},
                                         "latitude": s["lat"], "longitude": s["lon"]}, token=F)
        approve(A, email)
        if call("GET", "FarmerAgreement/Get", token=F)[1]["state"] != "signed":
            sign_agreement(F, "farmer")  # BR-86: without it the shop stays closed
        sent = save_shop_image(F, "cover", s["cover"], photo(s["cover"]), mine.get("coverImageUrl"))
        sent += save_shop_image(F, "logo", "logo.png", logo(*s["logo"]), mine.get("logoUrl"))

        _, page = call("POST", "FarmerProduct/GetAll", {"pageSize": 100}, token=F)
        existing, new = {p["name"]: p for p in page["items"]}, 0
        for wanted in s["products"]:
            before = existing.get(wanted["name"])
            product_id, is_new = save_product(F, wanted, before, category)
            new += is_new
            sent += save_photos(F, product_id, wanted["photos"], before["images"] if before else [])
        call("POST", "FarmerShop/SetOpen", {"isOpen": s["open"]}, token=F)
        uploads += sent
        print(f"  {'created' if created else 'updated'}  {s['name']:28} {s['area']:16} {'open' if s['open'] else 'closed':7}"
              f"{len(s['products'])} products ({new} new), {sent} photos sent", flush=True)
    return uploads


def check():
    """What a visitor gets: every open demo shop and product with photos, and every photo address answers."""
    print("== check (public API, from Dhanmondi 27)")
    names, urls, problems, products, seen = {s["name"]: s for s in SHOPS}, set(), [], 0, set()
    _, page = call("POST", "PublicShop/Nearby", {"latitude": 23.7465, "longitude": 90.3860, "radiusKm": 60, "pageSize": 100})
    for card in page["items"]:
        s = names.get(card["name"])
        if s is None: continue
        seen.add(card["name"])
        for field in ("coverImageUrl", "logoUrl"):
            urls.add(card[field]) if card.get(field) else problems.append(f"{card['name']}: no {field}")
        _, goods = call("POST", "PublicCatalog/SearchProducts", {"shopId": card["id"], "pageSize": 100})
        found = {g["name"]: g for g in goods["items"]}
        for wanted in s["products"] if s["open"] else []:
            if wanted["name"] not in found:
                problems.append(f"{card['name']}: {wanted['name']} is not listed")
                continue
            _, detail = call("GET", f"PublicCatalog/GetProduct/{found[wanted['name']]['id']}")
            products += 1
            if len(detail["images"]) != len(wanted["photos"]) or not detail.get("primaryImageUrl"):
                problems.append(f"{card['name']}: {wanted['name']} has {len(detail['images'])} photos")
            urls.update(detail["images"])
    problems += [f"{name}: not in the public list" for name in names.keys() - seen]
    for url in sorted(urls):
        if stored(url) is None: problems.append(f"no file behind {url}")
    print(f"  {len(seen)} demo shops, {products} products on sale, {len(urls)} photo addresses")
    for km in (0.5, 2, 7, 15, 30, 50):
        _, page = call("POST", "PublicShop/Nearby", {"latitude": 23.7465, "longitude": 90.3860, "radiusKm": km, "pageSize": 100})
        print(f"  {km:>4} km: {page['totalCount']:3} shops, {sum(i['name'] in names for i in page['items'])} demo")
    for problem in problems: print("  PROBLEM", problem)
    if problems: raise SystemExit(f"{len(problems)} problems")
    print("  ok, every photo address answers")


def hide_test_shops():
    A = admin_token()
    active, index = [], 1
    while True:
        _, page = call("POST", "AdminShop/GetAll", {"status": "active", "pageIndex": index, "pageSize": 100}, token=A)
        active += page["items"]
        if len(active) >= page["totalCount"] or not page["items"]: break
        index += 1
    hidden = 0
    for item in sorted(active, key=lambda i: i["name"]):
        match = TEST_SHOP.match(item["name"])
        if not match: continue
        owner = call("GET", f"AdminShop/Get/{item['id']}", token=A)[1]["ownerEmail"]
        if not owner.endswith(TEST_OWNER):
            print(f"  left alone  {item['name']}: owner {owner}")
        elif time.time() - int(match[1]) < TEST_RUNNING_MINUTES * 60:
            print(f"  left alone  {item['name']}: younger than {TEST_RUNNING_MINUTES} minutes, its test may still run")
        else:
            call("POST", "AdminShop/SetStatus", {"shopId": item["id"], "status": "suspended", "reason": "Shop of an automatic test that has finished"}, token=A)
            hidden += 1
            print(f"  suspended   {item['name']}")
    print(f"{hidden} test shops suspended. Shops customers still see:")
    _, page = call("POST", "AdminShop/GetAll", {"status": "active", "pageSize": 100}, token=A)
    for item in sorted(page["items"], key=lambda i: i["name"]): print(f"  {item['name']}")


if __name__ == "__main__":
    options = sys.argv[2:]
    if unknown := set(options) - {"--fetch-photos", "--hide-test-shops"}: raise SystemExit(f"Unknown option {', '.join(sorted(unknown))}")
    if "--hide-test-shops" in options:
        hide_test_shops()
    elif "--fetch-photos" in options:
        for name in PHOTOS: photo(name)
        print(f"{len(PHOTOS)} photos ready in {CACHE}")
    else:
        started = time.time()
        sent = seed()
        print(f"  {sent} photos sent in {time.time() - started:.0f} s")
        check()
        print(f"\nPassword for every shopNN@organicoption.local account: {DEV_PASSWORD}")
