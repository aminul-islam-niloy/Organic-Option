"""BR-98 against the local stack: products that add little to the delivery of a cart. In place of a far product the same goods from
the shop of the cart or from a shop on the way, and things that go with the cart. Every amount is compared with the estimate.

Needs: API on http://localhost:5001, Keycloak, local PostgreSQL (no worker).
Run:   python backend/tests/e2e/e2e_suggestions.py "D:/Web Application/keycloak/.env" [keep]
Works near Cox's Bazar (away from the demo shops): three farmers and a customer, no orders. Puts the setting back and suspends the
shops at the end; with `keep` they stay for a look in the browser (then run hide_test_shops.py). About half a minute.
"""
from e2e_common import *

LAT, LON = 21.4500, 92.0000
KM = 1 / 111.195
KEEP = "keep" in sys.argv[2:]
KEY = "Delivery.SharedDeliveryEnabled"
A = admin_login()
categories = {c["code"]: c["value"] for c in call("GET", "Lookup/Categories")}
veg, grains = categories["vegetables"], categories["crops-grains"]
before = sql(f"""select "Value" from config."PlatformSettings" where "Key"='{KEY}'""")
steps = [r for r in call("GET", "AdminSettings/DeliveryChargeRules", token=A) if r["ruleType"] == "extra_stop"]

print("== setup: a shop 2 km from the customer, one 500 m further, one 9 km away")
NEAR, near = approved_farmer(A, "SuggestNear", LAT + 2 * KM, LON)
NEXT, nextdoor = approved_farmer(A, "SuggestNext", LAT + 2.5 * KM, LON)
FAR, far = approved_farmer(A, "SuggestFar", LAT + 9 * KM, LON)
rice, onion = product(NEAR, grains, "Sg Rice", 90), product(NEAR, veg, "Sg Onion", 60)
nexttomato, fartomato = product(NEXT, veg, "Sg Tomato", 80), product(FAR, veg, "Sg Tomato", 50)
C = register("SuggestCust", "customer")[1]
lines = [{"productId": rice, "quantity": 2}]


def ask(product_id=None, cart=lines, token=None, expect=200, **more):
    return call("POST", "PublicCatalog/SameWay", {"latitude": LAT, "longitude": LON, "lines": cart, "productId": product_id, **more}, token=token, expect=expect)


def adds(product_id, quantity=1):
    body = {"latitude": LAT, "longitude": LON, "lines": lines, "adding": {"productId": product_id, "quantity": quantity}}
    return call("POST", "PublicCatalog/DeliveryEstimate", body)["adding"]["more"]


try:
    print("== 1. a guest looks at the tomato of the far shop")
    shown = ask(fartomato, limit=12)
    row = {p["id"]: p for p in shown}
    check("the shop of the cart and the shop next door, not the far one", {onion, nexttomato} <= set(row) and fartomato not in row and all(p["shopId"] != far for p in shown), len(shown))
    check("reasons and distances", (row[onion]["reason"], row[onion]["fromFirstKm"], row[nexttomato]["reason"]) == ("same_shop", 0, "same_way") and 0.4 < row[nexttomato]["fromFirstKm"] < 0.6,
          row[nexttomato]["fromFirstKm"])
    check("the shop next door adds the small amount", row[nexttomato]["adds"] == steps[0]["charge"], row[nexttomato]["adds"])
    check("every amount is the one of the estimate", all(p["adds"] == adds(p["id"], p["quantity"]) for p in shown))
    check("each one is cheaper than the far tomato", all(p["adds"] < adds(fartomato) for p in shown), adds(fartomato))
    check("the cheapest comes first", [p["adds"] for p in shown] == sorted(p["adds"] for p in shown))
    check("nothing for a product that adds nothing", ask(onion) == [])

    print("== 2. things to go with the cart")
    shown = ask(limit=12)
    ids = [p["id"] for p in shown]
    check("not what is in the cart, the shop of the cart first", rice not in ids and ids.index(onion) < ids.index(nexttomato), len(ids))
    call("POST", "CustomerCart/SetItem", {"productId": rice, "quantity": 2, "increment": False}, token=C)
    check("the saved cart gives the same", [p["id"] for p in ask(cart=None, token=C, limit=12)] == ids)
    check("six at most without a limit, none for an empty cart", len(ask()) <= 6 and ask(cart=[]) == [] and ask(cart=None) == [])
    ask(limit=13, expect=422)
    step("more than twelve are refused")

    print("== 3. switched off: only the shop of the cart")
    call("POST", "AdminSettings/Update", {"values": {KEY: "false"}}, token=A)
    shown = ask(limit=12)
    check("no other shop", shown and all(p["shopId"] == near and p["reason"] == "same_shop" for p in shown), len(shown))
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    call("POST", "AdminSettings/Update", {"values": {KEY: before}}, token=A)
    call("POST", "CustomerCart/Clear", token=C)
    if not KEEP:
        for s in (near, nextdoor, far): call("POST", "AdminShop/SetStatus", {"shopId": s, "status": "suspended", "reason": "Test shop"}, token=A)
