"""Flash sales and campaigns (BR-88) against the local stack: allowed prices, one price everywhere, limits under a rush, times.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_sales.py "D:/Web Application/keycloak/.env"
Creates two farmers, a rider and five customers in Rajshahi (away from the demo shops) and delivers one cash order. The
campaign is stopped at the end and the messages about it are removed again.
"""
import threading
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 24.3745, 88.6042
iso = lambda hours: (datetime.now(timezone.utc) + timedelta(hours=hours)).strftime("%Y-%m-%dT%H:%M:%SZ")
num = lambda text: float(text or 0)


def sale(token, expect=200, locale=None, **values):
    return call("POST", "FarmerSale/Save", {"salePrice": 60, "endsAt": iso(5), **values}, token=token, expect=expect, locale=locale)


def sales(token, **query): return call("POST", "FarmerSale/GetAll", {"pageSize": 50, **query}, token=token)["items"]
def one(token, sale_id): return next(s for s in sales(token) if s["id"] == sale_id)
def shown(product_id, token=None, locale=None): return call("GET", f"PublicCatalog/GetProduct/{product_id}", token=token, locale=locale)
def found(**query): return call("POST", "PublicCatalog/SearchProducts", {"pageSize": 50, "shopIds": [shop1, shop2], **query})["items"]


def cart(token, *lines):
    call("POST", "CustomerCart/Clear", token=token)
    for product_id, qty in lines:
        answer = call("POST", "CustomerCart/SetItem", {"productId": product_id, "quantity": qty, "increment": False}, token=token)
    return {i["productId"]: i for s in answer["shops"] for i in s["items"]}


def quote(token, coupon=None):
    return call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home[token]}, "couponCode": coupon}, token=token)


def order(token, total=None, expect=200, coupon=None):
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home[token]}, "paymentMethod": "cash_on_delivery", "couponCode": coupon,
                                                       "expectedTotal": total, "clientRequestId": str(uuid.uuid4())}, token=token, expect=expect)


def message(user, kind):
    return sql(f"""select n."Message" from content."Notifications" n join identity."UserProfiles" u on u."Id"=n."UserId"
        where u."Email" like '{user.lower()}.{stamp}@%' and n."Type"='{kind}' order by n."CreatedDateTime" desc limit 1""")


A = admin_login()
category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
R, campaign = None, None
try:
    print("== setup: two shops, a rider, five customers")
    F, shop1 = approved_farmer(A, "SaleFarmA", LAT, LON, percent=10)
    G, shop2 = approved_farmer(A, "SaleFarmB", LAT + 0.004, LON)
    R = approved_rider(A, "SaleRider", LAT, LON, percent=80)
    tomato, onion = product(F, category, "Sale Tomato", 100), product(F, category, "Sale Onion", 50)
    potato = product(G, category, "Sale Potato", 80)
    details = call("GET", f"FarmerProduct/Get/{tomato}", token=F)
    edit = lambda **v: call("POST", "FarmerProduct/Upsert", {**{k: details[k] for k in ("id", "name", "categoryId", "unit", "unitPrice", "minOrderQuantity", "expiresAt", "isAvailable")}, **v}, token=F)
    edit(discountPercent=10)
    people = [register(f"SaleCust{n}", "customer")[1] for n in "abcde"]
    C, D = people[:2]
    home = {t: address(t, LAT + 0.02, LON + 0.01) for t in people}
    call("POST", f"CustomerFavorite/ToggleProduct/{tomato}", token=C, expect=(200, 204))

    print("== 1. which prices and times are allowed")
    guide = call("GET", f"FarmerSale/PriceGuide?productId={tomato}", token=F)
    check("normal price 90 (100 less 10 %), at most 85.50, at least 10", [guide[k] for k in ("normalPrice", "lowestPrice", "highestSalePrice", "lowestSalePrice")] == [90, 90, 85.5, 10], guide)
    edit(discountPercent=10, unitPrice=300)
    check("raising the price first does not help: still 85.50", call("GET", f"FarmerSale/PriceGuide?productId={tomato}", token=F)["highestSalePrice"] == 85.5)
    edit(discountPercent=10)
    for label, values in {"price too high": {"salePrice": 86}, "price a typing mistake": {"salePrice": 6}, "ends before it starts": {"startsAt": iso(4), "endsAt": iso(3)},
                          "no end": {"endsAt": None}, "40 days long": {"endsAt": iso(40 * 24)}, "limit under the smallest order": {"quantityLimit": 0.5},
                          "per customer more than all": {"quantityLimit": 5, "perCustomerLimit": 6}, "price 0": {"salePrice": 0}}.items():
        step(f"refused: {label}", sale(F, 422, productId=tomato, **values)["errorMessage"])
    text = sale(F, 422, "bn", productId=tomato, salePrice=86)["errorMessage"]
    check("the reason in Bangla with Bangla digits", "৳৮৫.৫" in text, text)
    sale(G, 404, productId=tomato); sale(C, 403, productId=tomato); sale(None, 401, productId=tomato)
    step("another farmer 404, customer 403, guest 401")

    print("== 2. one price everywhere")
    first = sale(F, productId=tomato, quantityLimit=10, perCustomerLimit=4)
    p = shown(tomato, C)
    check("product page: 60 instead of 100, 40 % off, normal 90", (p["effectiveUnitPrice"], p["discountPercent"], p["normalUnitPrice"]) == (60, 40, 90), p["sale"])
    check("limits shown: 10 left, 4 for each customer", p["sale"]["left"] == 10 and p["sale"]["leftForMe"] == 4)
    card = next(i for i in found(onSale=True) if i["id"] == tomato)
    check("in the list 'on sale', and only this one", len(found(onSale=True)) == 1 and card["effectiveUnitPrice"] == 60 and card["sale"]["endsAt"])
    check("also in 'discounted'", tomato in [i["id"] for i in found(onlyDiscounted=True)])
    check("saved products show it", call("POST", "CustomerFavorite/Products", {"pageSize": 10}, token=C)["items"][0]["effectiveUnitPrice"] == 60)
    check("farmer's product shows it", call("GET", f"FarmerProduct/Get/{tomato}", token=F)["sale"]["price"] == 60)
    line = cart(C, (tomato, 3))[tomato]
    check("cart: 3 x 60 = 180, saved 120", (line["lineTotal"], line["saving"], line["saleQuantity"], line["previousUnitPrice"]) == (180, 120, 3, None), line["lineTotal"])
    line = cart(C, (tomato, 6))[tomato]
    check("6 kg: 4 at 60 and 2 at 90 = 420", (line["lineTotal"], line["saleQuantity"], line["effectiveUnitPrice"]) == (420, 4, 70), line["lineTotal"])
    q = quote(C)
    check("checkout says the same", q["subtotal"] - q["discountTotal"] == 420 and q["subtotal"] == 600, (q["subtotal"], q["discountTotal"]))
    call("POST", "FarmerCoupon/Save", {"code": f"SALE{stamp[-6:]}", "title": "On top", "kind": "percent", "value": 10, "startsAt": iso(-1), "endsAt": iso(9), "isActive": True}, token=F)
    check("a coupon counts on top: 10 % of 420 = 42", quote(C, f"SALE{stamp[-6:]}")["coupon"]["amount"] == 42)
    check("... and the cart's coupon list says the same", next(c for c in call("GET", "CustomerCoupon/ForMyCart", token=C) if c["code"] == f"SALE{stamp[-6:]}")["amount"] == 42)

    print("== 3. the order keeps the price")
    o = order(C, q["total"])
    row = [num(x) for x in sql(f"""select i."UnitPrice", i."DiscountPercent", i."LineTotal", i."SalePrice", i."SaleQuantity" from sales."OrderItems" i where i."OrderId"='{o['orderId']}'""").split("|")]
    check("order line: list price 100, 30 % off, 420, 4 kg at 60", row == [100, 30, 420, 60, 4], row)
    check("6 of 10 left; this customer has none left", (lambda s: (s["left"], s["leftForMe"]))(shown(tomato, C)["sale"]) == (6, 0))
    check("next one of this customer costs the normal price", cart(C, (tomato, 1))[tomato]["lineTotal"] == 90)
    check("another customer still gets 60", cart(D, (tomato, 1))[tomato]["lineTotal"] == 60)
    edit(discountPercent=50)
    check("the own discount gives 50: the lower price counts, no adding up", cart(D, (tomato, 1))[tomato]["lineTotal"] == 50 and shown(tomato)["sale"] is None)
    edit(discountPercent=10)
    sql(f"""delete from catalog."ProductPriceHistories" where "ProductId"='{tomato}' and "EffectivePrice"=50""")  # else every later sale must be under 50
    part = wait_for(lambda: next((i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F)["items"] if i["orderId"] == o["orderId"]), None), 10)["shopOrderId"]
    call("POST", f"FarmerOrder/Accept/{part}", token=F)
    offer = wait_for(lambda: offer_of(R), 60)
    check("rider got the offer", offer is not None)
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part}", token=F); call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code_of(delivery)}, token=R)
    earned = [num(x) for x in sql(f"""select "FarmerEarning", "CommissionAmount" from sales."ShopOrders" where "Id"='{part}'""").split("|")]
    check("commission of what was paid: 10 % of 420", earned == [378, 42], earned)

    print("== 4. while it runs")
    step("price cannot go up", sale(F, 422, id=first, productId=tomato, salePrice=70, quantityLimit=10, perCustomerLimit=4)["errorMessage"])
    step("limit cannot go down", sale(F, 422, id=first, productId=tomato, quantityLimit=8, perCustomerLimit=4)["errorMessage"])
    step("no second sale at the same time", sale(F, 409, productId=tomato, startsAt=iso(1), endsAt=iso(2))["errorMessage"])
    sale(F, id=first, productId=tomato, salePrice=55, quantityLimit=12, perCustomerLimit=None)
    check("lower price and higher limits work: 55, 8 left, no limit per customer", (lambda s: (s["price"], s["left"], s["perCustomerLimit"]))(shown(tomato, C)["sale"]) == (55, 8, None))
    call("POST", "FarmerSale/Change", {"id": first, "delete": True}, token=F, expect=400)
    call("POST", "FarmerSale/Change", {"id": first}, token=G, expect=404)
    step("a used sale cannot be deleted (400), another farmer cannot stop it (404)")

    print("== 5. five customers want 3 kg each at the same moment, 8 kg are left")
    totals = {}
    for t in people:
        cart(t, (tomato, 3)); totals[t] = quote(t)["total"]
    gate, answers = threading.Barrier(5), {}

    def rush(t):
        gate.wait()
        try: answers[t] = order(t, totals[t])
        except SystemExit as e: answers[t] = str(e)

    threads = [threading.Thread(target=rush, args=(t,)) for t in people]
    [t.start() for t in threads]; [t.join() for t in threads]
    won = [t for t in people if isinstance(answers[t], dict)]
    check("two get it, three are asked to look at the new price (409)", len(won) == 2 and all(": 409" in answers[t] for t in people if t not in won),
          ["ordered" if t in won else answers[t][:60] for t in people])
    s = one(F, first)
    check("10 of 12 sold at the sale price", s["soldQuantity"] == 10 and s["state"] == "running", (s["soldQuantity"], s["soldAmount"]))
    loser = next(t for t in people if t not in won)
    q = quote(loser)
    check("new total: 2 at 55 and 1 at 90 = 200", q["subtotal"] - q["discountTotal"] == 200, q["discountTotal"])
    o = order(loser, q["total"])
    check("sold out: normal price again, not in the list", shown(tomato)["sale"] is None and shown(tomato)["effectiveUnitPrice"] == 90 and tomato not in [i["id"] for i in found(onSale=True)])
    check("state sold out, found by the filter", one(F, first)["state"] == "sold_out" and [x["id"] for x in sales(F, state="sold_out")] == [first] and sales(F, state="running") == [])
    call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Test"}, token=loser)
    check("order cancelled: its 2 kg are on sale again", shown(tomato)["sale"]["left"] == 2)

    print("== 6. times and messages (worker, up to a minute)")
    check("customer who saved the product was told", wait_for(lambda: message("SaleCusta", "sale_started"), 75, 3) is not None, message("SaleCusta", "sale_started"))
    check("others were not", message("SaleCustb", "sale_started") == "")
    sql(f"""update catalog."ProductSales" set "EndsAt"=now()-interval '1 second' where "Id"='{first}'""")
    check("time over: normal price at once, without the worker", shown(tomato)["effectiveUnitPrice"] == 90 and cart(D, (tomato, 1))[tomato]["lineTotal"] == 90)
    check("the farmer was told", wait_for(lambda: message("SaleFarmA", "sale_ended"), 75, 3) is not None, message("SaleFarmA", "sale_ended"))
    later = sale(F, productId=tomato, startsAt=iso(2), endsAt=iso(4))
    check("starts later: no sale yet, state scheduled", shown(tomato)["sale"] is None and one(F, later)["state"] == "scheduled")
    call("POST", "FarmerSale/Change", {"id": later, "delete": True}, token=F)
    check("an unused one can be deleted", later not in [x["id"] for x in sales(F)])

    print("== 7. a campaign of the platform")
    body = {"title": f"Winter fair {stamp}", "titleBn": f"শীতের মেলা {stamp}", "minDiscountPercent": 20, "startsAt": iso(1), "endsAt": iso(30)}
    call("POST", "AdminSale/SaveCampaign", body, token=F, expect=403)
    call("POST", "AdminSale/SaveCampaign", {**body, "minDiscountPercent": 2}, token=A, expect=422)
    campaign = call("POST", "AdminSale/SaveCampaign", body, token=A)
    check("farmers see it", next(c for c in call("GET", "FarmerSale/Campaigns", token=F) if c["id"] == campaign)["canJoin"])
    check("customers see that it comes", next(c for c in call("GET", "PublicSale/Campaigns", locale="bn") if c["id"] == campaign)["title"] == body["titleBn"])
    check("allowed price: 20 % under 50 = 40", call("GET", f"FarmerSale/PriceGuide?productId={onion}&campaignId={campaign}", token=F)["highestSalePrice"] == 40)
    sale(F, 422, productId=onion, campaignId=campaign, salePrice=45)
    joined = sale(F, productId=onion, campaignId=campaign, salePrice=35)
    sale(G, productId=potato, campaignId=campaign, salePrice=60, quantityLimit=20)
    check("not before the start", shown(onion)["sale"] is None and found(saleCampaignId=campaign) == [])
    call("POST", "AdminSale/SaveCampaign", {**body, "id": campaign, "startsAt": iso(-0.1)}, token=A)
    check("start moved: both products follow at once", sorted(i["effectiveUnitPrice"] for i in found(saleCampaignId=campaign)) == [35, 60])
    check("product shows the campaign in Bangla", shown(onion, locale="bn")["sale"]["campaignTitle"] == body["titleBn"])
    c = next(c for c in call("GET", "PublicSale/Campaigns") if c["id"] == campaign)
    check("campaign card: running, 2 products", c["isRunning"] and c["productCount"] == 2, c["productCount"])
    listed = next(c for c in call("POST", "AdminSale/Campaigns", {"pageSize": 20, "searchValue": stamp}, token=A)["items"])
    check("admin list: 2 shops, 2 products", (listed["shopCount"], listed["productCount"], listed["state"]) == (2, 2, "running"))
    check("shops were told once", wait_for(lambda: message("SaleFarmB", "sale_campaign_open"), 75, 3) is not None, message("SaleFarmB", "sale_campaign_open"))
    call("POST", "AdminSale/Change", {"id": joined}, token=A)
    check("the admin takes one product out", [i["id"] for i in found(saleCampaignId=campaign)] == [potato] and one(F, joined)["state"] == "stopped")
    call("POST", "AdminSale/ChangeCampaign", {"id": campaign, "delete": True}, token=A, expect=400)
    call("POST", "AdminSale/ChangeCampaign", {"id": campaign, "isActive": False}, token=A)
    check("campaign stopped: normal prices again", shown(potato)["effectiveUnitPrice"] == 80 and campaign not in [c["id"] for c in call("GET", "PublicSale/Campaigns")])
    print(f"\nPASSED {len(results)} checks")
finally:
    if campaign:
        call("POST", "AdminSale/ChangeCampaign", {"id": campaign, "isActive": False}, token=A, expect=(200, 404))
        sql(f"""delete from content."Notifications" where "Type"='sale_campaign_open' and "ReferenceId"='{campaign}'""")
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
