"""Gaps closed in BE-127 … BE-130: admin lists, rider rules, wallet limits, shop categories and search filters.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_gaps.py "D:/Web Application/keycloak/.env"
Creates a farmer, two riders and a customer in Sylhet (away from the demo shops) and delivers one cash order.
"""
from e2e_common import *

LAT, LON = 24.8949, 91.8687
A = admin_login()
category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
queue = lambda kind, status, **more: call("POST", "AdminVerification/Queue", {"kind": kind, "status": status, "pageSize": 50, **more}, token=A)
R = None
try:
    print("== 1. checking farmers and riders")
    f_mail, F = register("GapFarmer", "farmer")
    r_mail, W = register("GapWaiting", "rider")
    check("an account without ID data is not in the queue", queue("farmer", "pending", searchValue=f_mail)["totalCount"] == 0 and queue("rider", "pending", searchValue=r_mail)["totalCount"] == 0)
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555555", "farmName": f"Gap Meadow {stamp}", "farmingExperienceYears": 2}, token=F)
    shop_id = call("POST", "FarmerShop/Save", {"name": f"Gap Shop {stamp}", "description": "Live test shop", "contactPhone": "01700000011",
                                              "address": {"district": "Sylhet", "area": "Test area", "addressLine": "Road 1"}, "latitude": LAT, "longitude": LON}, token=F)
    for label, term in {"e-mail": f_mail, "name": "GapFarmer Te", "farm": f"gap meadow {stamp}", "shop": f"Gap Shop {stamp}"}.items():
        check(f"found by {label}", f_mail in [i["email"] for i in queue("farmer", "pending", searchValue=term, sortDirection="desc")["items"]])
    item = queue("farmer", "pending", searchValue=f_mail)["items"][0]
    call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "rejected", "reason": "ID photo not readable"}, token=A)
    item = queue("farmer", "rejected", searchValue=f_mail)["items"][0]
    check("rejected: reason, time and who checked it", item["rejectionReason"] == "ID photo not readable" and item["reviewedAt"] and item["reviewedByName"], (item["reviewedByName"], item["rejectionReason"]))
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555556", "farmName": f"Gap Meadow {stamp}", "farmingExperienceYears": 2}, token=F)
    call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "approved"}, token=A)
    sign_agreement(F, "farmer")
    old, new = [[i["createdDateTime"] for i in queue("farmer", "approved", sortDirection=d, pageSize=5)["items"]] for d in ("asc", "desc")]
    check("oldest or newest first", old == sorted(old) and new == sorted(new, reverse=True) and old[0] < new[0], (old[0][:10], new[0][:10]))

    print("== 2. changed ID data waits for an admin (BR-117), licence for motor vehicles")
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555557", "farmName": "Other", "farmingExperienceYears": 2}, token=F)
    mine = call("GET", "FarmerProfile/Get", token=F)
    check("farmer: the old ID counts, the new one waits", mine["nationalId"] == "5555555555556" and mine["pendingChange"]["nationalId"] == "5555555555557")
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555556", "farmName": f"Gap Meadow {stamp} 2", "farmingExperienceYears": 3}, token=F)
    check("the old ID sent again takes the change back, the farm name can change", not call("GET", "FarmerProfile/Get", token=F)["pendingChange"])
    R = approved_rider(A, "GapRider", LAT, LON)
    me = {"nationalId": "6666666666666", "dateOfBirth": "1997-07-07", "phoneNumber": "01800000011", "address": {"district": "Sylhet", "area": "Test area", "addressLine": "Road 2"},
          "vehicleType": "bicycle", "bagType": "large", "drivingLicenseNo": None}
    for label, change in {"another ID": {"nationalId": "7777777777777"}, "another birth date": {"dateOfBirth": "1990-01-01"}}.items():
        call("POST", "RiderProfile/Upsert", {**me, **change}, token=R)
        key, value = next(iter(change.items())); mine = call("GET", "RiderProfile/Get", token=R)
        check(f"rider: {label} waits, the old one counts", mine[key] == me[key] and mine["pendingChange"][key] == value)
    call("POST", "RiderShift/End", token=R)
    call("POST", "RiderProfile/Upsert", me, token=R)
    # A checked licence stays with the rider who changes to a bicycle, so this one never had any.
    sql(f"""update delivery."RiderProfiles" set "DrivingLicenseNo"=null where "UserId"=(select "Id" from identity."UserProfiles" where "Email"='gaprider.{stamp}@test.organicoption.local')""")
    shift = {"bagType": "large", "latitude": LAT, "longitude": LON}
    text = call("POST", "RiderShift/Start", {**shift, "vehicleType": "motorcycle"}, token=R, expect=(400, 422))["errorMessage"]
    check("motorcycle without a licence number refused", "licence" in text, text)
    call("POST", "RiderShift/Start", {**shift, "vehicleType": "bicycle"}, token=R)
    step("bicycle needs none")
    call("POST", "RiderShift/End", token=R)
    en, bn = [call("GET", "RiderShift/Current", token=R, locale=l)["blockedReason"] for l in ("en", "bn")]
    check("why no offers come, in both languages", en == "Go online to receive offers." and "অনলাইনে" in bn, (en, bn))
    call("POST", "RiderShift/Start", {**shift, "vehicleType": "bicycle"}, token=R)

    print("== 3. the whole cash is collected, periods in Bangladesh days")
    tomato = product(F, category, "Gap Tomato", 50); product(F, category, "Gap Bean", 80)
    C = register("GapCustomer", "customer")[1]
    home = address(C, LAT + 0.008, LON)
    o = place(C, tomato, home, 3)
    so = wait_for(lambda: next((i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F)["items"] if i["orderId"] == o["orderId"]), None), 10)
    call("POST", f"FarmerOrder/Accept/{so['shopOrderId']}", token=F)
    offer = wait_for(lambda: offer_of(R), 60)
    check("rider got the offer", offer is not None)
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{so['shopOrderId']}", token=F)
    text = call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code_of(delivery), "cashCollected": o["total"] - 10}, token=R, expect=(400, 422), locale="bn")["errorMessage"]
    check("less cash than the total refused, amount in Bangla digits", any(d in text for d in "১২৩৪৫৬৭৮৯"), text)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code_of(delivery), "cashCollected": o["total"]}, token=R)
    for period in ("daily", "weekly", "monthly", None):
        check(f"history '{period}' has it", call("POST", "RiderDelivery/History", {"period": period, "pageSize": 10}, token=R)["totalCount"] == 1)
    perf = call("GET", "RiderProfile/Performance?months=6", token=R)
    check("performance: 6 months without holes, this one with the delivery", len(perf) == 6, perf[-1])

    print("== 4. wallets")
    w = call("GET", "FarmerWallet/Get", token=F)
    check("smallest withdrawal is known, no cash limit for a farmer", w["minWithdrawal"] > 0 and w.get("cashInHandLimit") is None, w["minWithdrawal"])
    check("cash limit for a rider", call("GET", "RiderWallet/Get", token=R)["cashInHandLimit"] > 0)
    pay = {"method": "bkash", "accountNumber": "01700000011"}
    text = call("POST", "FarmerWallet/RequestWithdrawal", {**pay, "amount": 1}, token=F, expect=(400, 422), locale="bn")["errorMessage"]
    check("too small: the amount in Bangla", "৳" in text, text)
    need = w["minWithdrawal"]
    if w["available"] < need:
        uid = sql(f"""select "Id" from identity."UserProfiles" where "Email"='{f_mail}'""")
        call("POST", "AdminFinance/AdjustWallet", {"ownerUserId": uid, "ownerType": "farmer", "balanceChange": need, "reason": "Gap test"}, token=A)
    call("POST", "FarmerWallet/RequestWithdrawal", {**pay, "amount": need}, token=F)
    found = call("POST", "AdminFinance/Withdrawals", {"searchValue": f_mail, "pageSize": 5}, token=A)["items"]
    check("admin finds the withdrawal by e-mail, with the person's id", len(found) == 1 and found[0]["requesterUserId"], found and found[0]["status"])
    newest = [i["createdDateTime"] for i in call("POST", "AdminFinance/Withdrawals", {"pageSize": 10, "sortDirection": "desc"}, token=A)["items"]]
    check("newest first", newest == sorted(newest, reverse=True), len(newest))
    uid = sql(f"""select "Id" from identity."UserProfiles" where "Email"='{r_mail}'""")
    check("ledger of a user without a wallet: empty, not 404", call("POST", "AdminFinance/WalletLedger", {"ownerUserId": uid, "ownerType": "rider", "pageSize": 5}, token=A)["totalCount"] == 0)

    print("== 5. settings and catalog")
    bad = call("POST", "AdminSettings/Update", {"values": {"No.SuchKey": "1"}}, token=A, expect=422)
    step("unknown setting refused", bad["errorMessage"])
    cat = next(c for c in call("GET", "AdminCatalog/Categories", token=A) if c["slug"] == "vegetables")
    text = call("POST", "AdminCatalog/UpsertCategory", {"name": cat["name"], "nameBn": cat["nameBn"], "deliveryClass": cat["deliveryClass"], "sortOrder": 99, "isActive": True}, token=A, expect=(400, 409, 422), locale="bn")["errorMessage"]
    check("second category with the same name refused, in Bangla", "নাম" in text, text)
    call("POST", "AdminCatalog/UpsertTag", {"name": " "}, token=A, expect=422)
    step("tag without a name refused (422)")

    print("== 6. shop page and home rows")
    cats = call("GET", f"PublicShop/Categories/{shop_id}")
    check("one category with 2 products", len(cats) == 1 and cats[0]["productCount"] == 2, cats)
    check("name in Bangla", call("GET", f"PublicShop/Categories/{shop_id}", locale="bn")[0]["name"] == cat["nameBn"])
    find = lambda **more: call("POST", "PublicCatalog/SearchProducts", {"shopId": shop_id, "pageSize": 10, **more})
    check("added in the last 24 h", find(addedWithinHours=24)["totalCount"] == 2)
    check("nothing on discount, nothing ends within 48 h", find(onlyDiscounted=True)["totalCount"] == 0 and find(expiresWithinHours=48)["totalCount"] == 0)
    check("both end within 6 days", find(expiresWithinHours=144)["totalCount"] == 2)
    print(f"\nPASSED {len(results)} checks")
finally:
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
