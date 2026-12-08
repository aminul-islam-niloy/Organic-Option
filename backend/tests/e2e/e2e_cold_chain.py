"""Cold chain + freshness timer (BR-47, BR-48) against the local stack.

Run: python backend/tests/e2e/e2e_cold_chain.py "D:/Web Application/keycloak/.env"
Shop far from the other test areas (Gazipur). Rider BOX (cold box) waits 0.3 km from the shop, rider PLAIN (no box)
0.8 km away. Cold fish to a customer 8 km away needs the box → BOX. Cold fish to a customer 0.5 km away does not →
PLAIN (BOX counts 1.5 km further for orders that do not need the box). Freshness: accept sets HandOverBy; once it is
past, the worker reminds the farmer once.
"""
from e2e_common import *

SHOP = (23.9900, 90.4200)
BOX_AT = (23.9927, 90.4200)      # ~0.3 km
PLAIN_AT = (23.9972, 90.4200)    # ~0.8 km
FAR = (24.0620, 90.4200)         # ~8 km
NEAR = (23.9945, 90.4200)        # ~0.5 km

A = admin_login()
sql("""update delivery."RiderProfiles" set "IsOnShift" = false where "IsOnShift" and "UserId" in
       (select "Id" from identity."UserProfiles" where "Email" like 'cold%@test.organicoption.local')""")
cats = {c["slug"]: c["id"] for c in call("GET", "AdminCatalog/Categories", token=A)}
print("== setup")
F, shop_id = approved_farmer(A, "ColdFarmer", *SHOP)
fish = product(F, cats["fish"], "Cold Hilsa", price=900, cold=True)
veg = product(F, cats["vegetables"], "Cold-test Beans", price=60)
BOX = approved_rider(A, "ColdRiderBox", *BOX_AT, cold_box=True, nid="7777777777777")
PLAIN = approved_rider(A, "ColdRiderPlain", *PLAIN_AT, cold_box=False, nid="8888888888888")
check("rider with box: shift says so", call("GET", "RiderShift/Current", token=BOX)["hasColdBox"] is True)
_, C = register("ColdCustomer", "customer")
far_addr = address(C, *FAR, label="work")
orders = []


def run(name, product_id, address_id, expected_token, expect_box):
    o = place(C, product_id, address_id); orders.append(o["orderId"])
    so = shop_order(F, o["orderId"])
    call("POST", f'FarmerOrder/Accept/{so["shopOrderId"]}', token=F)
    got = wait_for(lambda: offer_of(BOX) or offer_of(PLAIN), 15)
    who = "BOX" if offer_of(BOX) else "PLAIN"
    check(name, got is not None and got["orderId"] == o["orderId"] and (BOX if who == "BOX" else PLAIN) is expected_token
          and got["needsColdBox"] is expect_box, f'{who}, needsColdBox {got and got["needsColdBox"]}, bag {got and got["requiredBag"]}')
    call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "cold-chain test"}, token=A)
    return so


try:
    print("== dispatch")
    so_fish = run("cold fish, 8 km -> needs cold box -> BOX rider (even though PLAIN is free)", fish, far_addr, BOX, True)
    near_addr = address(C, *NEAR, label="home")
    run("cold fish, 0.5 km -> no box needed -> PLAIN (box rider kept free)", fish, near_addr, PLAIN, False)
    run("vegetables, 0.5 km -> PLAIN", veg, near_addr, PLAIN, False)
    call("POST", "RiderShift/End", token=BOX)
    o = place(C, fish, far_addr); orders.append(o["orderId"])
    call("POST", f'FarmerOrder/Accept/{shop_order(F, o["orderId"])["shopOrderId"]}', token=F)
    time.sleep(3)
    check("cold fish 8 km with no cold-box rider online -> PLAIN is not offered it", offer_of(PLAIN) is None)
    row = sql(f"""select "NeedsColdBox", "RequiredBag", "LoadKg" from sales."Orders" where "Id" = '{o["orderId"]}'""")
    check("dispatch profile stored once on the order", row.startswith("t|"), row)

    print("== freshness timer")
    so = shop_order(F, o["orderId"])
    check("accept set HandOverBy (fresh/cold goods)", so.get("handOverBy") is not None, so.get("handOverBy"))
    sql(f"""update sales."ShopOrders" set "HandOverBy" = now() - interval '1 minute' where "Id" = '{so["shopOrderId"]}'""")
    note = wait_for(lambda: next((n for n in call("POST", "Notification/GetAll", {"pageSize": 10}, token=F)["items"]
                                  if n["type"] == "hand_over_due"), None), 75, every=3)
    check("worker reminded the farmer (hand_over_due)", note is not None, note and note["title"])
    time.sleep(65)
    count = sum(1 for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)["items"] if n["type"] == "hand_over_due")
    check("reminder sent only once", count == 1, count)
    print(f"\nPASSED {len(results)} steps")
finally:
    for oid in orders:
        call("POST", "AdminOrder/Cancel", {"orderId": oid, "reason": "cleanup"}, token=A, expect=(200, 400))
    for t in (BOX, PLAIN):
        call("POST", "RiderShift/End", token=t, expect=(200, 400))
