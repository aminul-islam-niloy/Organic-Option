"""Live check of pictures (BE-102): a photo of a phone gets a cleaned original, a list size and a card size; broken files are refused;
deleting takes all three away; the worker made the small forms of the older pictures. Needs Pillow, API, worker and object storage.
Run: python backend/tests/e2e/e2e_pictures.py "D:/Web Application/keycloak/.env"
"""
import io, random
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
from e2e_common import *


def get(url):
    try:
        with urllib.request.urlopen(url, timeout=20) as r: return r.status, r.read(), r.headers
    except urllib.error.HTTPError as e: return e.code, b"", e.headers


def there(url):
    try:
        with urllib.request.urlopen(urllib.request.Request(url, method="HEAD"), timeout=20) as r: return r.status == 200
    except urllib.error.HTTPError: return False


def small(url, size): return url.rsplit(".", 1)[0] + f"_{size}.webp"


def upload(path, content, token, name="photo.jpg", kind="image/jpeg", expect=200):
    b = uuid.uuid4().hex
    raw = f'--{b}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: {kind}\r\n\r\n'.encode() + content + f"\r\n--{b}--\r\n".encode()
    return call("POST", path, raw=raw, token=token, expect=expect, content_type=f"multipart/form-data; boundary={b}")


def photo(width, height):
    """Like a phone held upright: the pixels lie on the side, EXIF says how to turn them, and it knows where it was taken."""
    noise = Image.effect_noise((width // 8, height // 8), 60).resize((width, height)).convert("RGB")
    noise.paste((200, 30, 30), (0, 0, width // 4, height // 4))   # red corner: top left of the stored pixels
    exif = Image.Exif(); exif[0x0112] = 6; exif[0x010F] = "SecretPhone"; exif.get_ifd(0x8825)[1] = "N"; exif.get_ifd(0x8825)[2] = (23.0, 48.0, 1.5)
    out = io.BytesIO(); noise.save(out, "JPEG", quality=95, exif=exif); return out.getvalue()


print("== 1. a farmer uploads a photo of 4000 x 3000 pixels")
row = sql("""select u."Email", p."Id" from catalog."Products" p join shop."Shops" s on s."Id"=p."ShopId" join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
  where u."Email" like '%@test.organicoption.local' and p."IsDeleted"=false and s."Status"='active' and u."Status"='active'
    and (select count(*) from catalog."ProductImages" i where i."ProductId"=p."Id") < 4 order by p."CreatedDateTime" desc limit 1""")
if not row: raise SystemExit("FAIL no product of a test farmer: run e2e_flow.py first")
farmer, product = row.split("|")
F = call("POST", "Authentication/Login", {"userName": farmer, "password": "Test1234pass", "appType": "farmer"})["accessToken"]
before = sql(f"""select "Id" from catalog."ProductImages" where "ProductId"='{product}'""").splitlines()
big = photo(4000, 3000); began = time.time()
made = upload(f"FarmerProduct/UploadImage/{product}", big, F)
took = time.time() - began; url = made["url"]
check("uploaded", url.startswith("http") and took < 15, f"{len(big) // 1024} KB in {took:.1f} s")
status, original, _ = get(url); image = Image.open(io.BytesIO(original))
check("original: turned upright", status == 200 and image.height > image.width, image.size)
red = image.convert("RGB").getpixel((image.width - 20, 20))
check("original: turned to the right side", red[0] > 150 and red[1] < 90, red)
check("original: no place and no phone name left", b"SecretPhone" not in original and not dict(image.getexif().get_ifd(0x8825)))
for size, longest in (("thumb", 320), ("medium", 960)):
    status, content, headers = get(small(url, size)); form = Image.open(io.BytesIO(content))
    check(f"{size}: WebP, longest side {longest}, same shape", status == 200 and form.format == "WEBP" and max(form.size) == longest
          and abs(form.width / form.height - image.width / image.height) < 0.01 and headers["Content-Type"] == "image/webp", f"{form.size}, {len(content) // 1024} KB")
    check(f"{size}: much smaller than the original", len(content) < len(original) / 4, f"{len(content) / len(original):.1%}")

print("== 2. files that are no pictures")
upload(f"FarmerProduct/UploadImage/{product}", b"<script>alert(1)</script>", F, expect=(400, 422)); step("a script named photo.jpg is refused")
upload(f"FarmerProduct/UploadImage/{product}", big[:20000], F, expect=(200, 400, 422)); step("half a photo does not break the API")
upload(f"FarmerProduct/UploadImage/{product}", b"\xff\xd8\xff\xe0" + random.randbytes(5000), F, expect=(400, 422)); step("rubbish that begins like a JPEG is refused")

print("== 3. deleting takes all forms away")
images = [i for i in sql(f"""select "Id" from catalog."ProductImages" where "ProductId"='{product}'""").splitlines() if i not in before]
for image_id in images: call("POST", f"FarmerProduct/DeleteImage/{image_id}", token=F)
gone = wait_for(lambda: not any(there(u) for u in (url, small(url, "thumb"), small(url, "medium"))), 10)
check("original, list size and card size are gone", gone, len(images))

print("== 4. older pictures (not those of deleted products: the apps show their original)")
urls = sql("""select i."Url" from catalog."ProductImages" i join catalog."Products" p on p."Id"=i."ProductId" and p."IsDeleted"=false where i."Url" like 'http://localhost:8333/%' union select "CoverImageUrl" from shop."Shops" where "CoverImageUrl" like 'http://localhost:8333/%'
  union select "LogoUrl" from shop."Shops" where "LogoUrl" like 'http://localhost:8333/%'""").splitlines()
with ThreadPoolExecutor(8) as pool:
    state = list(pool.map(lambda u: (there(u), there(small(u, "thumb")), there(small(u, "medium"))), urls))
missing = [u for u, (a, b, c) in zip(urls, state) if a and not (b and c)]
check("every stored picture has both small forms", not missing, f"{sum(a for a, _, _ in state)} pictures, {sum(not a for a, _, _ in state)} files lost earlier, without small forms: {missing[:3]}")
print(f"\nPASSED {len(results)} checks")
