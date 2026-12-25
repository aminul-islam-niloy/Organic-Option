"""BR-98 and BR-99 against the local stack: near shops in one delivery with a small amount for the further shop, far shops as
several orders of one checkout, one bKash payment for all of them, a refund of one part, two riders with their own cash.

Needs: an API without the SSLCommerz store (it pays bKash by hand; see the top of e2e_bkash.py, OO_API=http://localhost:5011/api) +
worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_shared_delivery.py "D:/Web Application/keycloak/.env" [keep]
Works in Rangpur (away from the demo shops): three farmers, two riders, a customer. bKash is never called, the numbers are made
up. Puts the settings back and suspends the shops at the end; with `keep` they stay for a look in the browser (then run
hide_test_shops.py). About one minute.
"""
from concurrent.futures import ThreadPoolExecutor
from e2e_common import *

LAT, LON = 25.7439, 89.2752
KM = 1 / 111.195
KEEP = "keep" in sys.argv[2:]
KEYS = ("Payment.BkashNumber", "Delivery.SharedDeliveryEnabled")
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
before = {k: sql(f"""select "Value" from config."PlatformSettings" where "Key"='{k}'""") for k in KEYS}
settings = lambda values: call("POST", "AdminSettings/Update", {"values": values}, token=A)
stock = lambda pid: float(sql(f"""select "StockQuantity" from catalog."Products" where "Id"='{pid}'"""))
steps = [r for r in call("GET", "AdminSettings/DeliveryChargeRules", token=A) if r["ruleType"] == "extra_stop"]

print("== setup: a shop 2 km from the customer, one 500 m further, one 9 km away, two riders")
NEAR, near = approved_farmer(A, "SharedNear", LAT + 2 * KM, LON, percent=10)
NEXT, nextdoor = approved_farmer(A, "SharedNext", LAT + 2.5 * KM, LON, percent=10)
FAR, far = approved_farmer(A, "SharedFar", LAT + 9 * KM, LON, percent=10)
tomato, onion, potato = product(NEAR, veg, "Sh Tomato", 100), product(NEXT, veg, "Sh Onion", 80), product(FAR, veg, "Sh Potato", 90)
R1 = approved_rider(A, "SharedRiderOne", LAT + 2 * KM, LON, percent=80)
R2 = approved_rider(A, "SharedRiderTwo", LAT + 9 * KM, LON, percent=80, nid="6666666666667")
C = register("SharedCust", "customer")[1]
home = address(C, LAT, LON)
order = lambda oid: call("GET", f"CustomerOrder/Get/{oid}", token=C)
wallet = lambda: call("GET", "CustomerWallet/Get", token=C)["balance"]


def fill(**goods):
    call("POST", "CustomerCart/Clear", token=C)
    for pid, quantity in ((tomato, goods.get("tomato")), (onion, goods.get("onion")), (potato, goods.get("potato"))):
        if quantity: call("POST", "CustomerCart/SetItem", {"productId": pid, "quantity": quantity, "increment": False}, token=C)


def quote(**more):
    return call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home}, **more}, token=C)


def hand_in(method="cash_on_delivery", request=None, expect=200, **more):
    q = quote(**more)
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home}, "paymentMethod": method, "expectedTotal": q["total"], "expectedDue": q["amountDue"],
                                                       "clientRequestId": request or str(uuid.uuid4()), **more}, token=C, expect=expect)


def deliver(oid, rider, farmers):
    """Shops accept, this rider takes it, fetches at every shop and hands it over for the code of this order."""
    for F in farmers: call("POST", f"FarmerOrder/Accept/{shop_order(F, oid)['shopOrderId']}", token=F)
    offer = wait_for(lambda: (lambda o: o if o and o["orderId"] == oid else None)(offer_of(rider)), 40)
    check("the rider is asked", offer, offer and (offer["estimatedEarning"], offer["shopCount"], offer["furtherShopsEarning"]))
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=rider)
    for F in farmers: call("POST", f"FarmerOrder/Release/{shop_order(F, oid)['shopOrderId']}", token=F)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": order(oid)["deliveryOtp"]}, token=rider)
    return offer


try:
    print("== 1. what a product adds to the delivery, for a guest")
    e = call("POST", "PublicCatalog/DeliveryEstimate", {"latitude": LAT, "longitude": LON, "lines": [{"productId": tomato, "quantity": 2}], "adding": {"productId": onion, "quantity": 1}})
    a = e["adding"]
    check("the shop next door adds only the small amount", a["more"] == steps[0]["charge"] and a["togetherWithShops"] == 1 and not a["newDelivery"], a["more"])
    e = call("POST", "PublicCatalog/DeliveryEstimate", {"latitude": LAT, "longitude": LON, "lines": [{"productId": tomato, "quantity": 2}], "adding": {"productId": potato, "quantity": 1}})
    check("the far shop is a delivery of its own", e["adding"]["newDelivery"] and e["adding"]["togetherWithShops"] == 0 and e["adding"]["more"] > steps[0]["charge"], e["adding"]["more"])

    print("== 2. two near shops: one order")
    fill(tomato=2, onion=1); q = quote()
    d = q["deliveries"][0]
    check("one delivery with its parts", len(q["deliveries"]) == 1 and d["charge"] == d["distanceCharge"] + d["furtherShopsCharge"] + d["sizeCharge"] and d["togetherSaving"] > 0,
          (d["distanceCharge"], d["furtherShopsCharge"], d["sizeCharge"], d["togetherSaving"]))
    r = hand_in(); oid = r["orderId"]; x = order(oid)
    check("one order, part 1 of 1", len(r["orders"]) == 1 and (x["partNumber"], x["partCount"], x["otherParts"]) == (1, 1, []), x["orderNo"])
    check("the parts of the shops are the charge", sum(s["deliveryCharge"] for s in x["shopOrders"]) == x["deliveryCharge"] == q["deliveryCharge"], x["deliveryCharge"])
    card = shop_order(NEXT, oid)
    check("the farmer sees one more shop and no prices of it", card["togetherWithShops"] == 1)
    offer = deliver(oid, R1, (NEAR, NEXT))
    check("the offer is divided: base and further shop", offer["shopCount"] == 2 and 0 < offer["furtherShopsEarning"] < offer["estimatedEarning"])
    check("delivered and paid", (order(oid)["status"], order(oid)["paymentStatus"]) == ("delivered", "paid"))

    print("== 3. three shops, one of them far: two orders from one checkout")
    fill(tomato=2, onion=1, potato=2); q = quote()
    check("two deliveries, with the reason", [len(b["shops"]) for b in q["deliveries"]] in ([2, 1], [1, 2]) and q["deliveries"][1]["splitReason"] == "too_far", q["deliveries"][1]["apartKm"])
    request, had = str(uuid.uuid4()), (stock(tomato), stock(potato))
    with ThreadPoolExecutor(4) as pool:
        same = list(pool.map(lambda _: call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home}, "paymentMethod": "cash_on_delivery", "expectedTotal": q["total"],
                                                                                   "clientRequestId": request}, token=C), range(4)))
    ids = [o["orderId"] for o in same[0]["orders"]]
    check("handed in four times at once: the same two orders", len(ids) == 2 and all([o["orderId"] for o in s["orders"]] == ids for s in same))
    check("the goods left the stock once", (had[0] - stock(tomato), had[1] - stock(potato)) == (2, 2))
    parts = [order(i) for i in ids]
    check("sums are exact", sum(p["total"] for p in parts) == q["total"] and [p["total"] for p in parts] == [b["total"] for b in q["deliveries"]], q["total"])
    check("each one knows the other, with its own code", parts[0]["otherParts"][0]["orderId"] == ids[1] and parts[1]["otherParts"][0]["orderId"] == ids[0] and parts[0]["orderNo"] != parts[1]["orderNo"])
    farpart = next(p for p in parts if len(p["shopOrders"]) == 1); nearpart = next(p for p in parts if len(p["shopOrders"]) == 2)
    deliver(farpart["id"], R2, (FAR,))
    check("one is delivered, the other still waits", (order(farpart["id"])["status"], order(nearpart["id"])["status"]) == ("delivered", "placed"))
    deliver(nearpart["id"], R1, (NEAR, NEXT))
    cash = [call("GET", "RiderWallet/Get", token=t)["cashInHand"] for t in (R1, R2)]
    check("two riders, each with the cash of the own orders", cash == [x["total"] + nearpart["total"], farpart["total"]], cash)

    print("== 4. one bKash payment for both orders")
    settings({"Payment.BkashNumber": "01700000098"})
    fill(tomato=3, potato=2); r = hand_in("mobile_banking"); ids = [o["orderId"] for o in r["orders"]]
    s = call("GET", f"CustomerPayment/Status/{ids[1]}", token=C)
    check("the page asks for both together", s["amountDue"] == r["checkoutAmountDue"] and len(s["orders"]) == 2, s["amountDue"])
    call("POST", "CustomerPayment/SubmitManual", {"orderId": ids[1], "transactionId": f"S{stamp[-9:]}", "senderNumber": "01811000098"}, token=C)
    row = next(p for p in call("POST", "AdminPayment/GetAll", {"toCheckOnly": True, "pageSize": 100}, token=A)["items"] if any(o["orderId"] == ids[1] for o in p["orders"]))
    check("the admin sees one payment with two orders", row["amount"] == r["checkoutAmountDue"] and len(row["orders"]) == 2, [o["orderNo"] for o in row["orders"]])
    call("POST", "AdminPayment/Review", {"paymentId": row["id"], "confirm": True}, token=A)
    check("both are placed and paid", all((order(i)["status"], order(i)["paymentStatus"]) == ("placed", "paid") for i in ids))

    print("== 5. one shop says no: only its order goes back")
    gone = next(o for o in r["orders"] if o["orderId"] == next(i for i in ids if len(order(i)["shopOrders"]) == 1 and order(i)["shopOrders"][0]["shopId"] == far))
    call("POST", "FarmerOrder/Reject", {"shopOrderId": shop_order(FAR, gone["orderId"])["shopOrderId"], "reason": "Sold out"}, token=FAR)
    row = next(p for p in call("POST", "AdminPayment/GetAll", {"refundPendingOnly": True, "searchValue": gone["orderNo"]}, token=A)["items"])
    check("the refund is this order's amount", row["refundDue"] == gone["amountDue"] < row["amount"], row["refundDue"])
    call("POST", "AdminPayment/MarkRefunded", {"paymentId": row["id"], "orderId": gone["orderId"], "reference": f"RF{stamp}"}, token=A)
    check("refunded, the other order goes on", sorted(order(i)["paymentStatus"] for i in ids) == ["paid", "refunded"] and sorted(order(i)["status"] for i in ids) == ["cancelled", "placed"])

    print("== 6. switched off: one order as before")
    settings({"Delivery.SharedDeliveryEnabled": "false"})
    fill(tomato=2, onion=1, potato=2); q = quote()
    check("one delivery with the sum of the shops", len(q["deliveries"]) == 1 and q["deliveryCharge"] == sum(s["deliveryCharge"] for s in q["shops"]), q["deliveryCharge"])
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    settings(before)
    for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId"
                       where so."ShopId" in ('{near}','{nextdoor}','{far}') and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    for t in (R1, R2): call("POST", "RiderShift/End", token=t, expect=(200, 400))
    if not KEEP:
        for s in (near, nextdoor, far): call("POST", "AdminShop/SetStatus", {"shopId": s, "status": "suspended", "reason": "Test shop"}, token=A)
