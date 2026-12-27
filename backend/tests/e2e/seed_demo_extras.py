"""Demo data for pages that would stay empty: a banner of the running sale campaign and certificates of three demo shops (two checked,
one waiting in the admin list). Every certificate is drawn here and says SAMPLE: it is no paper of a real office.

Safe to run again: what is there stays as it is.

Needs: seed_demo_shops.py and seed_demo_sales.py before, API on http://localhost:5001, Python with Pillow.
Run:   python backend/tests/e2e/seed_demo_extras.py "D:/Web Application/keycloak/.env"
"""
import io, urllib.request
from PIL import Image, ImageDraw, ImageFont, ImageOps
from seed_demo_shops import DEV_PASSWORD, SHOPS, admin_token, call, login, upload

TITLE = "Winter harvest sale"  # the campaign of seed_demo_sales.py
BANNER_SHOP = "Dhanmondi Lake Organics"  # its cover becomes the banner
CERTIFICATES = [  # shop, part of a product name (None = the whole shop), title, checked by the admin
    ("Gulshan Fresh Fish", None, "Clean fish handling (sample)", True),
    ("Dhanmondi Lake Organics", "Bitter", "Organic farming (sample)", True),
    ("Manikganj Mustard Farm", None, "Organic farming (sample)", False),
    ("Gulshan Honey & Oil", "Honey", "Laboratory test (sample)", False),
]


def jpeg(image):
    out = io.BytesIO(); image.convert("RGB").save(out, "JPEG", quality=86, optimize=True)
    return out.getvalue()


def paper(title, shop):
    image = Image.new("RGB", (1240, 877), "#fffdf5"); draw = ImageDraw.Draw(image)
    write = lambda y, text, size, colour="#1b3a20": draw.text((620, y), text, fill=colour, font=ImageFont.load_default(size), anchor="mm")
    for gap, colour, width in ((28, "#2e7d32", 6), (44, "#c9a227", 2)): draw.rectangle((gap, gap, 1240 - gap, 877 - gap), outline=colour, width=width)
    write(150, "SAMPLE CERTIFICATE", 58, "#2e7d32"); write(260, title, 40); write(360, "for", 26, "#5b6b5e"); write(430, shop, 48)
    write(560, "Made for the demo of Organic Option.", 26, "#5b6b5e"); write(600, "This is not a paper of a real office.", 26, "#5b6b5e")
    draw.ellipse((560, 660, 680, 780), outline="#c9a227", width=6); write(720, "SAMPLE", 22, "#c9a227")
    return jpeg(image)


A = admin_token()
campaign = next((c for c in call("POST", "AdminSale/Campaigns", {"pageSize": 100}, token=A)[1]["items"] if c["title"] == TITLE and c["isActive"]), None)
if campaign and not campaign.get("bannerUrl"):
    shop = next(s for s in call("POST", "AdminShop/GetAll", {"searchValue": BANNER_SHOP, "pageSize": 5}, token=A)[1]["items"] if s["name"] == BANNER_SHOP)
    cover = call("GET", f"PublicShop/Get/{shop['id']}")[1]["coverImageUrl"]
    picture = Image.open(io.BytesIO(urllib.request.urlopen(cover, timeout=30).read()))
    upload(f"AdminSale/SetCampaignBanner/{campaign['id']}", "banner.jpg", jpeg(ImageOps.fit(picture.convert("RGB"), (1600, 500), Image.Resampling.LANCZOS)), A)
    print("banner set for", TITLE)

for name, part, title, checked in CERTIFICATES:
    n = next((i for i, s in enumerate(SHOPS, start=1) if s["name"].startswith(name)), None)
    if n is None: print("  no demo shop", name); continue
    status, session = login(f"shop{n:02d}@organicoption.local", DEV_PASSWORD, "farmer", ok=(200, 400, 401, 403))
    if status != 200: print("  no login for", name); continue
    token = session["accessToken"]
    if any(c["title"] == title for c in call("GET", "FarmerCertificate/GetAll", token=token)[1]): continue
    products = call("POST", "FarmerProduct/GetAll", {"pageSize": 100}, token=token)[1]["items"]
    product = next((p["id"] for p in products if part and part.lower() in p["name"].lower()), None)
    if part and not product: print(f"  {name} has no {part}"); continue
    made = call("POST", "FarmerCertificate/Save", {"productId": product, "title": title, "issuer": "Organic Option demo", "number": f"SAMPLE-{n:02d}",
                                                   "validUntil": "2027-12-31", "linkUrl": "https://example.org/sample-certificate"}, token=token)[1]
    upload(f"FarmerCertificate/UploadFile/{made}", "certificate.jpg", paper(title, SHOPS[n - 1]["name"]), token)
    if checked:
        seen = next(c for c in call("POST", "AdminVerification/Certificates", {"pageSize": 100}, token=A)[1]["items"] if c["id"] == made)
        call("POST", "AdminVerification/ReviewCertificate", {"id": made, "approve": True, "version": seen["version"]}, token=A)
    print(f"{SHOPS[n - 1]['name']}: {title}, {'checked' if checked else 'waits for the admin'}")
