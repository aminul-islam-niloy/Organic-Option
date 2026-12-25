"""Puts demo products on sale, so the sale page (/sales) and the flash sale row on Home have something to show: a campaign
of the platform ("Winter harvest sale", 30 days) with one product of every demo shop, and flash sales of the shops that
end after 1 to 28 days, some with a limited quantity.

Safe to run again: a product that is on sale stays as it is, only the missing sales are made. Run it again when the page gets
empty; a flash sale can last at most 31 days (BR-88).

Needs: the shops of seed_demo_shops.py, API on http://localhost:5001, Python with Pillow.
Run:   python backend/tests/e2e/seed_demo_sales.py "D:/Web Application/keycloak/.env"
"""
from datetime import datetime, timedelta, timezone
from seed_demo_shops import DEV_PASSWORD, SHOPS, admin_token, call, login

TITLE = "Winter harvest sale"
at = lambda hours: (datetime.now(timezone.utc) + timedelta(hours=hours)).strftime("%Y-%m-%dT%H:%M:%SZ")


def running_campaign(admin):
    found = call("POST", "AdminSale/Campaigns", {"pageSize": 100}, token=admin)[1]["items"]
    mine = next((c for c in found if c["title"] == TITLE and c["isActive"] and c["endsAt"] > at(24)), None)
    return mine["id"] if mine else call("POST", "AdminSale/SaveCampaign", {
        "title": TITLE, "titleBn": "শীতের ফসল উৎসব", "minDiscountPercent": 10, "startsAt": at(0), "endsAt": at(30 * 24),
        "note": "Fresh from the farm, at least 10% cheaper", "noteBn": "খামার থেকে তাজা, কমপক্ষে ১০% কম দামে"}, token=admin)[1]


def sell(token, product, percent, **values):
    """Sale price in whole taka, `percent` under the lowest price of the last days; False when the rules say no."""
    guide = call("GET", f"FarmerSale/PriceGuide?productId={product['id']}", token=token)[1]
    price = max(1, int(guide["lowestPrice"] * (100 - percent) / 100))
    status, answer = call("POST", "FarmerSale/Save", {"productId": product["id"], "salePrice": price, **values}, token=token, ok=(200, 409, 422))
    if status != 200: print(f"    {product['name']}: {answer['errorMessage']}")
    return status == 200


campaign, made, kept = running_campaign(admin_token()), 0, 0
for n, shop in enumerate(SHOPS, start=1):
    status, session = login(f"shop{n:02d}@organicoption.local", DEV_PASSWORD, "farmer", ok=(200, 400, 401, 403))
    if status != 200: raise SystemExit("The demo shops are missing: run seed_demo_shops.py first.")
    token = session["accessToken"]
    products = [p for p in call("POST", "FarmerProduct/GetAll", {"pageSize": 100}, token=token)[1]["items"] if p["isAvailable"] and p["stockQuantity"] > 0]
    products.sort(key=lambda p: p["name"])
    for i, product in enumerate(products[:3]):
        if product.get("sale"):
            kept += 1
        elif i == 0:
            made += sell(token, product, 20, campaignId=campaign)
        else:
            limit = {"quantityLimit": 40, "perCustomerLimit": 5} if (n + i) % 3 == 0 else {}
            made += sell(token, product, 10 + (n * 7 + i * 5) % 25, endsAt=at(24 * (1 + (n * 5 + i * 9) % 28)), **limit)
print(f"{made} products put on sale, {kept} were on sale already")
found = call("POST", "PublicCatalog/SearchProducts", {"onSale": True, "pageSize": 100})[1]
print(f"customers see {found['totalCount']} products on the sale page")
