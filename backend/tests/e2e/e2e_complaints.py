"""Complaints and returns (BR-44, BE-120) against the local stack.

Needs: API on http://localhost:5001 + worker, Keycloak (realm organic-option), local PostgreSQL.
Run:   python backend/tests/e2e/e2e_complaints.py "D:/Web Application/keycloak/.env"
Creates a farmer, a rider and a customer (…@test.organicoption.local), delivers one order with a perishable and a
returnable item, then: complaint → shop accepts → admin approves with a fine (wallet rows); return → goods back →
refund minus return charge; dispute → admin rejects; warning; refund without a fine; third fine suspends the shop.
Goods an earlier complaint was decided about cannot be claimed again, and the shop hears every decision once. The
honey/oil category is made returnable for the run and restored afterwards.
"""
import json, sys, time, uuid, struct, zlib, urllib.request, urllib.error, urllib.parse
from e2e_common import code_of, sign_agreement
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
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


def kc_admin_token():
    data = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": "backend-admin",
                                   "client_secret": env["ORGANIC_BACKEND_ADMIN_SECRET"]}).encode()
    with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r:
        return json.loads(r.read())["access_token"]


def register(first, app):
    email = f"{first.lower()}.{stamp}@test.organicoption.local"
    r = call("POST", "Authentication/Register", {"firstName": first, "lastName": "Test", "email": email, "phoneNumber": "01711000000",
                                                  "password": "Test1234pass", "appType": app, "locale": "en"})
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{r['userId']}", data=json.dumps({"emailVerified": True}).encode(), method="PUT")
    req.add_header("Content-Type", "application/json"); req.add_header("Authorization", f"Bearer {kc_admin_token()}")
    urllib.request.urlopen(req).read()
    return email, call("POST", "Authentication/Login", {"userName": email, "password": "Test1234pass", "appType": app})["accessToken"]


def png_bytes():
    """A valid 2×2 PNG (the API checks magic bytes)."""
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xffffffff)
    raw = b"".join(b"\x00" + b"\x40\xa0\x40" * 2 for _ in range(2))
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 2, 2, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")


def upload_photo(complaint_id, token):
    boundary = uuid.uuid4().hex
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"proof.png\"\r\nContent-Type: image/png\r\n\r\n").encode() \
        + png_bytes() + f"\r\n--{boundary}--\r\n".encode()
    return call("POST", f"CustomerComplaint/AddPhoto/{complaint_id}", raw=body, token=token, content_type=f"multipart/form-data; boundary={boundary}")


def balance(path, token):
    return call("GET", path, token=token)["balance"]


def decisions(locale="en"):
    """What the shop heard through 'complaint_decided_for_shop', newest first."""
    page = call("POST", "Notification/GetAll", {"pageSize": 50}, token=F, locale=locale)
    return [n["message"] for n in page["items"] if n["type"] == "complaint_decided_for_shop"]


A = call("POST", "Authentication/Login", {"userName": "superadmin@organicoption.local", "password": env["ORGANIC_SUPERADMIN_PASSWORD"], "appType": "admin"})["accessToken"]
cats = {c["slug"]: c for c in call("GET", "AdminCatalog/Categories", token=A)}
honey = cats["honey-oil"]
honey_was_returnable = honey.get("isReturnable", False)


def set_returnable(value):
    call("POST", "AdminCatalog/UpsertCategory", {"id": honey["id"], "name": honey["name"], "nameBn": honey.get("nameBn"), "iconUrl": honey.get("iconUrl"),
                                                 "deliveryClass": honey["deliveryClass"], "sortOrder": honey["sortOrder"],
                                                 "isActive": honey["isActive"], "isReturnable": value}, token=A)


try:
    print("== setup: farmer + rider + customer, one delivered order (vegetable + honey)")
    set_returnable(True)
    f_email, F = register("CmpFarmer", "farmer")
    r_email, R = register("CmpRider", "rider")
    c_email, C = register("CmpCustomer", "customer")
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555555", "farmName": "Complaint Farm", "farmingExperienceYears": 2}, token=F)
    shop_id = call("POST", "FarmerShop/Save", {"name": f"Complaint Farm {stamp}", "description": "BR-44 run", "contactPhone": "01700000011",
                                              "address": {"district": "Dhaka", "area": "Mirpur", "addressLine": "Section 10"},
                                              "latitude": 23.8069, "longitude": 90.3687}, token=F)
    q = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "pageSize": 100}, token=A)
    call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": next(i for i in q["items"] if i["email"] == f_email)["profileId"], "decision": "approved"}, token=A)
    sign_agreement(F, "farmer")
    expires = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 20 * 86400))
    veg = call("POST", "FarmerProduct/Upsert", {"name": f"Cmp Spinach {stamp}", "categoryId": cats["vegetables"]["id"], "unit": "kg", "unitPrice": 50,
                                               "stockQuantity": 30, "minOrderQuantity": 1, "expiresAt": expires}, token=F)
    hon = call("POST", "FarmerProduct/Upsert", {"name": f"Cmp Honey {stamp}", "categoryId": honey["id"], "unit": "item", "unitPrice": 400,
                                               "stockQuantity": 10, "minOrderQuantity": 1, "expiresAt": expires}, token=F)
    call("POST", "RiderProfile/Upsert", {"nationalId": "6666666666666", "dateOfBirth": "1997-07-07", "phoneNumber": "01800000011",
                                         "address": {"district": "Dhaka", "area": "Mirpur", "addressLine": "Section 2"},
                                         "vehicleType": "motorcycle", "bagType": "large", "drivingLicenseNo": "DK666666"}, token=R)
    q = call("POST", "AdminVerification/Queue", {"kind": "rider", "status": "pending", "pageSize": 100}, token=A)
    call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": next(i for i in q["items"] if i["email"] == r_email)["profileId"], "decision": "approved"}, token=A)
    sign_agreement(R, "rider")
    call("POST", "RiderShift/Start", {"vehicleType": "motorcycle", "bagType": "large", "latitude": 23.8075, "longitude": 90.3690}, token=R)
    addr = call("POST", "Profile/UpsertAddress", {"label": "home", "recipientName": "Cmp Customer", "phoneNumber": "01711000000",
                                                 "address": {"district": "Dhaka", "area": "Mirpur", "addressLine": "Section 6"},
                                                 "latitude": 23.8150, "longitude": 90.3650, "isDefault": True}, token=C)
    call("POST", "CustomerCart/SetItem", {"productId": veg, "quantity": 6, "increment": False}, token=C)
    call("POST", "CustomerCart/SetItem", {"productId": hon, "quantity": 2, "increment": False}, token=C)
    quote = call("POST", "CustomerCheckout/Quote", {"target": {"addressId": addr}}, token=C)
    order = call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": addr}, "paymentMethod": "cash_on_delivery", "expectedTotal": quote["total"]}, token=C)
    so = next(i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 50}, token=F)["items"] if i["orderId"] == order["orderId"])
    call("POST", f'FarmerOrder/Accept/{so["shopOrderId"]}', token=F)
    offer = None
    for _ in range(15):
        offer = call("GET", "RiderOffer/Current", token=R, expect=(200, 204))
        if offer: break
        time.sleep(2)
    check("rider got the offer", bool(offer))
    call("POST", f'RiderOffer/Accept/{offer["offerId"]}', token=R)
    call("POST", f'FarmerOrder/Release/{so["shopOrderId"]}', token=F)
    active = call("GET", "RiderDelivery/Active", token=R)["deliveryId"]
    call("POST", "RiderDelivery/Confirm", {"deliveryId": active, "otp": code_of(active)}, token=R)
    detail = call("GET", f'CustomerOrder/Get/{order["orderId"]}', token=C)
    check("delivered, canComplain, deadline set", detail["status"] == "delivered" and detail["canComplain"] and detail.get("complaintUntil"), detail.get("complaintUntil"))
    items = {i["productName"].split(" ")[1]: i for sp in detail["shopOrders"] for i in sp["items"]}
    check("item flags: spinach not returnable, honey returnable", not items["Spinach"]["isReturnable"] and items["Honey"]["isReturnable"])
    farmer0, platform0 = balance("FarmerWallet/Get", F), call("GET", "AdminDashboard/Summary", token=A)["platformBalance"]
    step("farmer wallet after delivery", farmer0)

    print("== 1. complaint on a perishable -> shop accepts -> admin approves with a fine")
    base = {"orderId": order["orderId"], "shopOrderId": so["shopOrderId"]}
    call("POST", "CustomerComplaint/Create", {**base, "reason": "not_fresh", "wantReturn": True,
                                              "items": [{"orderItemId": items["Spinach"]["id"], "quantity": 2}]}, token=C, expect=400)
    step("return of fresh goods refused (400)")
    call("POST", "CustomerComplaint/Create", {**base, "reason": "not_fresh", "items": [{"orderItemId": items["Spinach"]["id"], "quantity": 9}]}, token=C, expect=400)
    step("more than ordered refused (400)")
    c1 = call("POST", "CustomerComplaint/Create", {**base, "reason": "not_fresh", "note": "Leaves were yellow",
                                                   "items": [{"orderItemId": items["Spinach"]["id"], "quantity": 2}]}, token=C)
    call("POST", "CustomerComplaint/Create", {**base, "reason": "damaged", "items": [{"orderItemId": items["Spinach"]["id"], "quantity": 1}]}, token=C, expect=409)
    step("second open complaint for the same shop refused (409)")
    url = upload_photo(c1, C)
    check("photo uploaded", isinstance(url, str) and url.startswith("http"), url)
    mine = call("GET", f"CustomerComplaint/Get/{c1}", token=C)
    check("customer sees it: claim 2 × 50 = 100, 1 photo, open", mine["claimAmount"] == 100 and len(mine["photos"]) == 1 and mine["status"] == "open",
          (mine["claimAmount"], mine["status"]))
    board = call("POST", "FarmerComplaint/GetAll", {"pageSize": 20}, token=F)
    check("farmer list shows it", any(i["id"] == c1 for i in board["items"]))
    call("POST", "FarmerComplaint/Answer", {"complaintId": c1, "answer": "disputed"}, token=F, expect=422)
    step("dispute without a note refused (422)")
    call("POST", "FarmerComplaint/Answer", {"complaintId": c1, "answer": "accepted", "note": "Sorry, heat wave"}, token=F)
    check("shop answered", call("GET", f"CustomerComplaint/Get/{c1}", token=C)["status"] == "shop_answered")
    call("POST", "AdminComplaint/Decide", {"complaintId": c1, "approve": True, "fault": "shop", "refundAmount": 150}, token=A, expect=400)
    step("refund above the claim refused (400)")
    call("POST", "AdminComplaint/Decide", {"complaintId": c1, "approve": True, "fault": "shop", "refundAmount": 100,
                                           "shopAction": "fine", "fineAmount": 20, "note": "Quality problem"}, token=A)
    done = call("GET", f"CustomerComplaint/Get/{c1}", token=C)
    check("resolved, refund 100", done["status"] == "resolved" and done["refundAmount"] == 100, done["status"])
    check("customer wallet +100", balance("CustomerWallet/Get", C) == 100, balance("CustomerWallet/Get", C))
    check("farmer wallet −100 refund −20 fine", balance("FarmerWallet/Get", F) == farmer0 - 120, balance("FarmerWallet/Get", F))
    tx = call("POST", "CustomerWallet/Transactions", {"pageSize": 10}, token=C)["items"]
    check("customer transaction: refund", tx and tx[0]["type"] == "refund", [t["type"] for t in tx])
    check("a fine has its own message, no second one", not decisions(), decisions())
    twice = call("POST", "CustomerComplaint/Create", {**base, "reason": "not_fresh", "items": [{"orderItemId": items["Spinach"]["id"], "quantity": 5}]},
                 token=C, expect=400)
    check("2 of 6 kg are decided: 5 kg refused, 4 left", "report 4 of" in json.dumps(twice), twice)

    print("== 2. return of a returnable item, customer's fault -> goods back -> refund minus return charge")
    c2 = call("POST", "CustomerComplaint/Create", {**base, "reason": "other", "note": "Changed my mind", "wantReturn": True,
                                                   "items": [{"orderItemId": items["Honey"]["id"], "quantity": 1}]}, token=C)
    check("return created", call("GET", f"CustomerComplaint/Get/{c2}", token=C)["kind"] == "return")
    call("POST", "AdminComplaint/Decide", {"complaintId": c2, "approve": True, "fault": "customer", "refundAmount": 400, "returnCharge": 60}, token=A)
    check("approved -> waiting for the goods", call("GET", f"CustomerComplaint/Get/{c2}", token=C)["status"] == "awaiting_return")
    check("no refund before the goods are back", balance("CustomerWallet/Get", C) == 100)
    honey_line = {"orderItemId": items["Honey"]["id"]}
    stock = lambda: call("GET", f"FarmerProduct/Get/{hon}", token=F)["stockQuantity"]
    before = stock()
    call("POST", "FarmerComplaint/ConfirmReturn", {"complaintId": c2, "restock": [{**honey_line, "quantity": 2}]}, token=F, expect=400)
    check("more back into the stock than was returned: refused, nothing changed",
          stock() == before and call("GET", f"CustomerComplaint/Get/{c2}", token=C)["status"] == "awaiting_return")
    call("POST", "FarmerComplaint/ConfirmReturn", {"complaintId": c2, "restock": [{**honey_line, "quantity": 1}]}, token=F)
    check("BR-82: the returned honey is for sale again", stock() == before + 1, stock())
    move = call("POST", "FarmerInventory/Movements", {"productId": hon, "pageSize": 5}, token=F)["items"][0]
    check("stock movement 'returned' +1", move["type"] == "returned" and move["quantity"] == 1, move.get("note"))
    check("goods back -> resolved", call("GET", f"CustomerComplaint/Get/{c2}", token=C)["status"] == "resolved")
    check("customer wallet +340 (400 − 60 return charge)", balance("CustomerWallet/Get", C) == 440, balance("CustomerWallet/Get", C))
    check("farmer not charged (customer's fault)", balance("FarmerWallet/Get", F) == farmer0 - 120, balance("FarmerWallet/Get", F))
    call("POST", "FarmerComplaint/ConfirmReturn", {"complaintId": c2}, token=F, expect=400)
    step("second confirm refused (400)")
    check("… and the stock did not grow twice", stock() == before + 1)
    check("an approved return has its own message, no second one", not decisions(), decisions())

    print("== 3. dispute -> admin rejects")
    c3 = call("POST", "CustomerComplaint/Create", {**base, "reason": "short_weight", "items": [{**honey_line, "quantity": 1}]}, token=C)
    call("POST", "FarmerComplaint/Answer", {"complaintId": c3, "answer": "disputed", "note": "Weighed the jar at packing"}, token=F)
    call("POST", "AdminComplaint/Decide", {"complaintId": c3, "approve": False}, token=A, expect=422)
    step("reject without a note refused (422)")
    call("POST", "AdminComplaint/Decide", {"complaintId": c3, "approve": False, "note": "Shop photo shows full weight"}, token=A)
    check("rejected", call("GET", f"CustomerComplaint/Get/{c3}", token=C)["status"] == "rejected")
    heard = decisions()
    check("the shop hears it, with the reason", len(heard) == 1 and "not accepted: Shop photo shows full weight" in heard[0], heard)
    check("… in Bangla for a Bangla reader", "অভিযোগটি গ্রহণ করা হয়নি" in decisions("bn")[0], decisions("bn")[0])
    again = call("POST", "CustomerComplaint/Create", {**base, "reason": "damaged", "items": [{**honey_line, "quantity": 1}]}, token=C, expect=409)
    check("a rejected line cannot be sent again (409)", "already decided" in json.dumps(again), again)

    print("== 4. warning, refund without a fine")
    spinach_line = {"orderItemId": items["Spinach"]["id"], "quantity": 1}
    before = balance("FarmerWallet/Get", F)
    c4 = call("POST", "CustomerComplaint/Create", {**base, "reason": "damaged", "items": [spinach_line]}, token=C)
    call("POST", "AdminComplaint/Decide", {"complaintId": c4, "approve": True, "fault": "shop", "refundAmount": 50, "shopAction": "warning", "note": "Pack it dry"}, token=A)
    seen = call("GET", f"FarmerComplaint/Get/{c4}", token=F)
    check("the shop sees the warning", seen["shopAction"] == "warning" and seen["fineAmount"] == 0, seen["shopAction"])
    check("the customer does not", call("GET", f"CustomerComplaint/Get/{c4}", token=C).get("shopAction") is None)
    heard = decisions()
    check("one message: warning, refund, reason", len(heard) == 2 and "a warning and pays the refund of ৳50: Pack it dry" in heard[0], heard[0])
    c5 = call("POST", "CustomerComplaint/Create", {**base, "reason": "damaged", "items": [spinach_line]}, token=C)
    call("POST", "AdminComplaint/Decide", {"complaintId": c5, "approve": True, "fault": "shop", "refundAmount": 50}, token=A)
    heard = decisions()
    check("one message: the shop pays the refund", len(heard) == 3 and "your shop pays the refund of ৳50." in heard[0], heard[0])
    check("farmer wallet −50 −50", balance("FarmerWallet/Get", F) == before - 100, balance("FarmerWallet/Get", F))

    print("== 5. fines 2 and 3 -> shop suspended")
    for n in (2, 3):
        cx = call("POST", "CustomerComplaint/Create", {**base, "reason": "damaged", "items": [{"orderItemId": items["Spinach"]["id"], "quantity": 1}]}, token=C)
        call("POST", "AdminComplaint/Decide", {"complaintId": cx, "approve": True, "fault": "shop", "refundAmount": 50,
                                               "shopAction": "fine", "fineAmount": 10, "note": f"Fine {n}"}, token=A)
    status = call("GET", "FarmerShop/Get", token=F)["status"]
    check("third fine within 90 days -> shop suspended", status == "suspended", status)
    check("admin list filters by status", call("POST", "AdminComplaint/GetAll", {"pageSize": 50, "status": "rejected"}, token=A)["totalCount"] >= 1)
    notes = [n["type"] for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)["items"]]
    check("farmer notified (fined, suspended)", "shop_fined" in notes and "shop_suspended" in notes, notes[:6])
    check("the fines brought no second message", len(decisions()) == 3, len(decisions()))
    call("POST", "CustomerComplaint/Create", {**base, "reason": "damaged", "items": [spinach_line]}, token=C, expect=409)
    step("all 6 kg decided: nothing left to claim (409)")
    print(f"\nPASSED {len(results)} steps")
finally:
    set_returnable(honey_was_returnable)
    call("POST", "RiderShift/End", token=R, expect=(200, 400)) if "R" in globals() else None
