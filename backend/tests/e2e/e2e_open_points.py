"""The rules of 2026-12-27 (BR-02a, BR-110 … BR-119, open points G1 to G12) against the local stack.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL, Mailpit for the invitation.
Run:   python backend/tests/e2e/e2e_open_points.py "D:/Web Application/keycloak/.env"
Creates one shop, two riders and a customer in Hatiya, far from the demo shops. The failed delivery with "the same rider tries again" is in
e2e_scenarios.py, the return of a customer in e2e_complaints.py. A refund through Stripe is not in here (needs a paid test card).
"""
from e2e_common import *

LAT, LON = 22.3000, 91.1200
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
order_of = lambda oid: call("GET", f"CustomerOrder/Get/{oid}", token=C)
stock = lambda: call("GET", f"FarmerProduct/Get/{tomato}", token=F)["stockQuantity"]
trip_rows = lambda no: int(sql(f"""select count(*) from finance."WalletTransactions" where "Type"='trip_pay' and "Description" like '%{no}%'"""))
user_id = lambda email: sql(f"""select "Id" from identity."UserProfiles" where "Email"='{email}'""")
shop = None


def accepted_order(qty=2):
    """An order the shop accepted and one of the two riders took. Returns order, part, rider's token, delivery."""
    o = place(C, tomato, home, qty)
    part = shop_order(F, o["orderId"])["shopOrderId"]
    call("POST", f"FarmerOrder/Accept/{part}", token=F)
    token = wait_for(lambda: next((t for t in (R1, R2) if (offer_of(t) or {}).get("orderId") == o["orderId"]), None), 60)
    check("a rider got the offer", token is not None)
    return o, part, token, call("POST", f"RiderOffer/Accept/{offer_of(token)['offerId']}", token=token)


try:
    print("== 1. new people")
    mail = f"invited.{stamp}@test.organicoption.local"
    invite = {"appType": "rider", "firstName": "Invited", "lastName": "Test", "email": mail, "phoneNumber": "01711000000", "locale": "bn"}
    call("POST", "AdminUser/InvitePartner", invite, token=A)
    check("invited: the account is there with the role", int(sql(f"""select "Roles" from identity."UserProfiles" where "Email"='{mail}'""")) > 0)
    call("POST", "AdminUser/InvitePartner", invite, token=A, expect=400); step("the same e-mail again is refused")
    found = wait_for(lambda: json.loads(urllib.request.urlopen(f"http://localhost:8025/api/v1/search?query=to:{mail}").read())["messages"], 15)
    check("the mail with the link has arrived", bool(found), found and found[0]["Subject"])
    F, shop = approved_farmer(A, "Points", LAT, LON)
    R1, R2 = approved_rider(A, "PointsNear", LAT + 0.004, LON), approved_rider(A, "PointsFar", LAT + 0.02, LON)
    c_mail, C = register("PointsC", "customer")
    home = address(C, LAT + 0.01, LON + 0.01)
    check("start values: 5 % commission, 80 % for the rider", (call("GET", "FarmerAgreement/Get", token=F)["percent"], call("GET", "RiderAgreement/Get", token=R1)["percent"]) == (5, 80))
    tomato = product(F, veg, "Points Tomato", price=100, stock=50)

    print("== 2. certificates (BR-116)")
    cert = {"productId": tomato, "title": "Organic certificate", "issuer": "Test office", "number": f"C-{stamp}", "linkUrl": "https://example.org/certificate"}
    c1 = call("POST", "FarmerCertificate/Save", cert, token=F)
    public = lambda: call("GET", f"PublicCatalog/GetProduct/{tomato}")
    check("not checked: customers see nothing", not public()["isCertified"])
    waiting = call("POST", "AdminVerification/Certificates", {"status": "pending", "pageSize": 100}, token=A)["items"]
    check("the admin has it in the list", any(w["id"] == c1 for w in waiting))
    call("POST", "AdminVerification/ReviewCertificate", {"id": c1, "approve": False, "version": next(w["version"] for w in waiting if w["id"] == c1)}, token=A, expect=422); step("a no without a reason is refused")
    call("POST", "AdminVerification/ReviewCertificate", {"id": c1, "approve": True, "version": next(w["version"] for w in waiting if w["id"] == c1)}, token=A)
    check("checked: badge and link for customers", public()["isCertified"] and public()["certificates"][0]["linkUrl"] == cert["linkUrl"])
    call("POST", "FarmerCertificate/Save", {**cert, "id": c1, "number": "changed"}, token=F)
    check("changed afterwards: checked again, the badge is gone", not public()["isCertified"])
    call("POST", "FarmerProduct/Upsert", {"id": tomato, "name": f"Points Tomato {stamp}", "categoryId": veg, "unit": "kg", "unitPrice": 100, "minOrderQuantity": 1,
                                          "expiresAt": public()["expiresAt"], "description": "x" * 4001}, token=F, expect=422)
    step("a description of 4,001 characters is refused")

    print("== 3. a new NID and a new licence wait for the check (BR-117)")
    call("POST", "FarmerProfile/Upsert", {"nationalId": "1234567890123", "farmName": "Points", "farmingExperienceYears": 2}, token=F)
    check("the old NID counts, the shop goes on", call("GET", "FarmerProfile/Get", token=F)["nationalId"] == "5555555555555" and call("GET", f"PublicShop/Get/{shop}")["isOpen"])
    change = next(i for i in call("POST", "AdminVerification/Changes", {"pageSize": 100}, token=A)["items"] if i["userId"] == user_id(f"points.{stamp}@test.organicoption.local"))
    call("POST", "AdminVerification/ReviewChange", {"id": change["id"], "approve": True, "version": change["version"]}, token=A)
    check("after the yes the new one counts", call("GET", "FarmerProfile/Get", token=F)["nationalId"] == "1234567890123")

    print("== 4. the customer changes his mind while the rider is on the way (BR-02a)")
    full = stock()
    o, part, rider, d = accepted_order()
    call("POST", "CustomerOrder/RequestCancel", {"orderId": o["orderId"], "reason": "Ordered twice"}, token=C)
    call("POST", "FarmerOrder/AnswerCancel", {"shopOrderId": part, "approve": True}, token=F)
    check("yes: cancelled, stock back, the rider is paid for the trip", order_of(o["orderId"])["status"] == "cancelled" and stock() == full and trip_rows(o["orderNo"]) == 2)
    o, part, rider, d = accepted_order()
    call("POST", "CustomerOrder/RequestCancel", {"orderId": o["orderId"], "reason": "Ordered twice"}, token=C)
    call("POST", f"FarmerOrder/Release/{part}", token=F)
    check("the goods leave the shop: the wish is answered with no", order_of(o["orderId"])["status"] == "on_delivery")
    call("POST", "CustomerOrder/RequestCancel", {"orderId": o["orderId"], "reason": "Please"}, token=C, expect=400); step("on the way it cannot be asked any more")

    print("== 5. an admin cancels while the goods are on the road (BR-110, BR-111)")
    call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "The customer called"}, token=A)
    check("cancelled, but the goods are not in the stock yet", order_of(o["orderId"])["status"] == "cancelled" and stock() == full - 2 and trip_rows(o["orderNo"]) == 0)
    back = next(g for g in call("POST", "FarmerGoodsReturn/GetAll", {"pageSize": 20}, token=F)["items"] if g["orderNo"] == o["orderNo"])
    check("the rider and the shop see the way back", any(t["id"] == back["id"] for t in call("GET", "RiderReturnTrip/Mine", token=rider)) and back["riderPhone"])
    call("POST", "FarmerGoodsReturn/Confirm", {"id": back["id"], "canBeSold": True}, token=F)
    check("the shop has them: stock up, rider paid once", stock() == full and trip_rows(o["orderNo"]) == 2)

    print("== 6. a rider who does not move (BR-112)")
    o, part, rider, d = accepted_order()
    call("POST", "AdminOrder/TakeFromRider", {"orderId": o["orderId"], "note": "No answer on the phone"}, token=A)
    other = R2 if rider is R1 else R1
    check("the other rider is asked", wait_for(lambda: (offer_of(other) or {}).get("orderId") == o["orderId"], 60))
    check("not the first one again", offer_of(rider) is None)
    call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "Test over"}, token=A)

    print("== 6b. a rider loses the goods, the platform pays the shop (BR-120)")
    left, purse = stock(), lambda: call("GET", "FarmerWallet/Get", token=F)["balance"]
    o, part, rider, d = accepted_order()
    call("POST", f"FarmerOrder/Release/{part}", token=F)
    call("POST", "RiderDelivery/Cancel", {"deliveryId": d, "reason": "items_lost", "note": "The bag fell into the river"}, token=rider)
    case = next(x for x in call("POST", "AdminGoodsReturn/Losses", {"pageSize": 100}, token=A)["items"] if x["orderNo"] == o["orderNo"])
    call("POST", "AdminOrder/Redispatch", {"orderId": o["orderId"], "sameRider": True}, token=A, expect=400); step("the same rider cannot try again without goods")
    one, before = call("GET", f"AdminGoodsReturn/Loss/{case['id']}", token=A), purse()
    check("proposed: the goods without the commission", 0 < one["proposed"] < one["goodsValue"], [one["goodsValue"], one["proposed"]])
    call("POST", "AdminGoodsReturn/DecideLoss", {"id": case["id"], "amount": one["proposed"] + 1}, token=A, expect=400); step("more than that is refused")
    call("POST", "AdminGoodsReturn/DecideLoss", {"id": case["id"], "amount": one["proposed"]}, token=A)
    check("the shop has the money", round(purse() - before, 2) == one["proposed"])
    call("POST", "AdminGoodsReturn/DecideLoss", {"id": case["id"], "amount": one["proposed"]}, token=A, expect=400); step("only once")
    call("POST", "AdminOrder/Cancel", {"orderId": o["orderId"], "reason": "Test over"}, token=A)
    check("lost goods do not come back into the stock, no trip pay", stock() == left - 2 and trip_rows(o["orderNo"]) == 0)

    print("== 7. a customer takes money out (BR-114, BR-115, BR-118)")
    call("POST", "AdminFinance/AdjustWallet", {"ownerUserId": user_id(c_mail), "ownerType": "customer", "balanceChange": 6000, "reason": "Live test"}, token=A)
    want = {"amount": 5500, "method": "bkash", "accountNumber": "01700000011"}
    wallet = lambda: call("GET", "CustomerWallet/Get", token=C)
    w = call("POST", "CustomerWallet/RequestWithdrawal", want, token=C)
    check("the money leaves the balance with the request", wallet()["balance"] == 500, wallet()["balance"])
    call("POST", f"CustomerWallet/CancelWithdrawal/{w}", token=C)
    check("cancelled: it is back", wallet()["balance"] == 6000)
    w = call("POST", "CustomerWallet/RequestWithdrawal", want, token=C)
    call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": w, "decision": "approve"}, token=A)
    others = int(sql(f"""select count(*) from identity."UserProfiles" where "Status"='active' and "Email"<>'superadmin@organicoption.local' and ("Roles" & 24) <> 0"""))
    r = call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": w, "decision": "mark_paid", "transactionReference": f"TX{stamp}"}, token=A, expect=(200, 400))
    check("a large payout needs a second admin (when there is one)", isinstance(r, dict) or not others, others)
    if isinstance(r, dict):
        call("POST", "AdminFinance/ReviewWithdrawal", {"withdrawalId": w, "decision": "reject", "reason": "Test over"}, token=A)
        check("rejected: it is back", wallet()["balance"] == 6000)

    print("== 8. comments on an article (BR-119)")
    blog = call("POST", "PublicContent/Blogs", {"pageSize": 1})["items"][0]["id"]
    guest = call("POST", "PublicContent/AddComment", {"blogId": blog, "name": "A guest", "body": f"Question of a guest {stamp}"})
    mine = call("POST", "PublicContent/AddComment", {"blogId": blog, "body": f"Question of a customer {stamp}"}, token=C)
    texts = lambda: json.dumps(call("POST", "PublicContent/Comments", {"blogId": blog, "pageSize": 50}))
    check("the customer's comment is shown, the guest's waits", guest["isWaiting"] and not mine["isWaiting"] and f"of a customer {stamp}" in texts() and f"of a guest {stamp}" not in texts())
    call("POST", "AdminContent/ModerateComment", {"id": guest["id"], "show": True}, token=A)
    call("POST", "AdminContent/AnswerComment", {"id": mine["id"], "body": f"Answer of the team {stamp}"}, token=A)
    check("checked and answered", f"of a guest {stamp}" in texts() and f"of the team {stamp}" in texts())
    for i in (guest["id"], mine["id"]): call("POST", "AdminContent/ModerateComment", {"id": i, "delete": True}, token=A)
    check("deleted", stamp not in texts())

    print("== 9. an own list goes as far as the customer says (BR-46)")
    far = {"latitude": LAT + 0.135, "longitude": LON}  # 15 km
    there = address(C, far["latitude"], far["longitude"], "other")
    lines = [{"name": "Tomatoes", "unit": "kg", "quantity": 2, "expectedUnitPrice": 100}]
    ask = lambda expect=200, **more: call("POST", "CustomerOrderRequest/Create", {"target": {"addressId": there}, "lines": lines, "clientRequestId": str(uuid.uuid4()), **more}, token=C, expect=expect)
    seen = lambda rid: any(i["id"] == rid for i in call("POST", "FarmerOrderRequest/Open", {"pageSize": 50}, token=F)["items"])
    ask(expect=400); step("the normal 7 km reach no shop: said at once")
    wide = ask(radiusKm=20)
    check("20 km reach it", seen(wide))
    call("POST", "CustomerOrderRequest/Cancel", {"id": wide}, token=C)

    print("== 10. what waits, on the dashboard")
    board = call("GET", "AdminDashboard/Summary", token=A)
    check("lists and charts of the dashboard", all(k in board for k in ("waitingWork", "salesByCategory", "topShops", "salesByDistrict", "paymentMethods")), [w["kind"] for w in board["waitingWork"]])
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    if shop:
        for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId"='{shop}' and x."Status" not in ('delivered','cancelled')""").split():
            call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
        for t in (R1, R2): call("POST", "RiderShift/End", token=t, expect=(200, 400))
        call("POST", "AdminShop/SetStatus", {"shopId": shop, "status": "suspended", "reason": "Test shop"}, token=A)
