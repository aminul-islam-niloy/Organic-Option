"""BR-86 live run: commission per shop, share per rider, planned changes with notice, signing, documents, blocks without a
signature, and the money of orders with two different percents.

Needs: API on http://localhost:5001, worker, Keycloak, PostgreSQL. Uses a place near Chattogram, away from the other scripts.
Run:   python backend/tests/e2e/e2e_agreement.py "D:/Web Application/keycloak/.env"      (about two minutes, one wait for the worker)
"""
import datetime, io
import pypdf
from e2e_common import *

SHOP, RIDER_AT, HOME = (22.3600, 91.8000), (22.3627, 91.8000), (22.3780, 91.8100)
BLANK = base64.b64encode(signature_png()[:40]).decode()


def pdf(path, token, expect=200):
    req = urllib.request.Request(f"{API}/{path}", headers={"Authorization": f"Bearer {token}"} if token else {})
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, data = r.status, r.read()
    except urllib.error.HTTPError as e:
        status, data = e.code, b""
    check(f"{path.split('/')[0]}/Pdf -> {expect}", status == expect, status)
    return data


def day(offset):
    return (datetime.datetime.now(datetime.timezone.utc) + datetime.timedelta(hours=6)).date() + datetime.timedelta(days=offset)


def notices(token, kind):
    return [n for n in call("POST", "Notification/GetAll", {"pageSize": 30}, token=token)["items"] if n["type"] == kind]


def deliver(F, R, C, product_id, address_id):
    """One cash order from the cart to the door. Returns (order, estimate of the farmer, offer, shop order id, delivery id)."""
    order = place(C, product_id, address_id, qty=3)
    so = wait_for(lambda: next((i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F)["items"] if i["orderId"] == order["orderId"]), None), 10)
    call("POST", f"FarmerOrder/Accept/{so['shopOrderId']}", token=F)
    offer = wait_for(lambda: offer_of(R), 40)
    check("rider got the offer", offer is not None)
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{so['shopOrderId']}", token=F)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code_of(delivery)}, token=R)
    return order, so, offer, so["shopOrderId"], delivery


# A run that broke off leaves its rider online and its order waiting at the same place; both would mix with this run.
sql("""update sales."Orders" o set "Status"='cancelled' from identity."UserProfiles" u where u."Id"=o."CustomerId" and u."FirstName"='AgrCustomer' and o."Status"='placed' """)
sql("""update delivery."RiderProfiles" r set "IsOnShift"=false from identity."UserProfiles" u where u."Id"=r."UserId" and u."FirstName"='AgrRider' and r."IsOnShift" """)
A = admin_login()
settings = {s["key"]: s["value"] for s in call("GET", "AdminSettings/GetAll", token=A)}
start, start_share, notice = (float(settings[k]) for k in ("Commission.FarmerPercent", "Commission.RiderSharePercent", "Agreement.NoticeDays"))
notice = int(notice)
category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
goods = lambda name, on_sale=True: {"name": f"{name} {stamp}", "categoryId": category, "unit": "kg", "unitPrice": 100, "stockQuantity": 60, "minOrderQuantity": 1,
                                    "isAvailable": on_sale, "expiresAt": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 5 * 86400))}

print("== a new shop: percent of the settings, nothing signed")
f_email, F = register("AgrFarmer", "farmer")
check("no agreement before there is a shop (204)", call("GET", "FarmerAgreement/Get", token=F, expect=204) == "")
call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555555", "farmName": "Agreement Farm", "farmingExperienceYears": 2}, token=F)
shop_id = call("POST", "FarmerShop/Save", {"name": f"Agreement Farm {stamp}", "description": "BR-86 run", "contactPhone": "01700000011",
                                          "address": {"district": "Chattogram", "area": "Khulshi", "addressLine": "Road 1"},
                                          "latitude": SHOP[0], "longitude": SHOP[1]}, token=F)
mine = call("GET", "FarmerAgreement/Get", token=F)
check("unsigned and blocked, percent from the settings", mine["state"] == "unsigned" and mine["isBlocked"] and mine["percent"] == start and mine["ownerId"] == shop_id,
      {k: mine[k] for k in ("state", "isBlocked", "percent", "version")})
check("text names the shop, no placeholder is left", f"Agreement Farm {stamp}" in mine["body"] and "{" not in mine["body"])
check("the shop is closed for customers", call("GET", "FarmerShop/Get", token=F)["isOpen"] is False)

print("== blocked without a signature")
r = call("POST", "FarmerProduct/Upsert", goods("Agr Tomato"), token=F, expect=403)
check("putting on sale is refused (en)", "sign the agreement" in r["errorMessage"], r["errorMessage"])
r = call("POST", "FarmerProduct/Upsert", goods("Agr Tomato"), token=F, expect=403, locale="bn")
check("putting on sale is refused (bn)", "স্বাক্ষর" in r["errorMessage"], r["errorMessage"])
prepared = call("POST", "FarmerProduct/Upsert", goods("Agr Prepared", on_sale=False), token=F)
step("a product that is not on sale can be prepared")
call("POST", "FarmerProduct/SetAvailability", {"productId": prepared, "isAvailable": True}, token=F, expect=403)
call("POST", "FarmerShop/SetOpen", {"isOpen": True}, token=F, expect=403)
step("switching it on and opening the shop are refused")

print("== approval with an own percent")
item = next(i for i in call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "pageSize": 100}, token=A)["items"] if i["email"] == f_email)
check("queue shows the percent and no signature", item["percent"] == start and item["agreementSignedAt"] is None)
call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "approved", "percent": 140}, token=A, expect=422)
call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "approved", "percent": 10}, token=A)
mine = call("GET", "FarmerAgreement/Get", token=F)
check("10 % at once, still to sign", mine["percent"] == 10 and mine["state"] == "unsigned" and "10%" in mine["body"])
check("the approval leads to the agreement", notices(F, "verification_approved")[0]["route"] == "/agreement")

print("== signing")
sig = base64.b64encode(signature_png()).decode()
form = {"version": mine["version"], "percent": 10, "fullName": "Agr Farmer Test", "signature": sig, "accepted": True}
call("POST", "FarmerAgreement/Sign", {**form, "percent": start}, token=F, expect=409)
call("POST", "FarmerAgreement/Sign", {**form, "accepted": False}, token=F, expect=422)
call("POST", "FarmerAgreement/Sign", {**form, "fullName": " "}, token=F, expect=422)
call("POST", "FarmerAgreement/Sign", {**form, "signature": BLANK}, token=F, expect=422)
call("POST", "FarmerAgreement/Sign", {**form, "signature": ""}, token=F, expect=422)
step("old percent 409; not accepted, no name, broken or empty picture 422")
first = call("POST", "FarmerAgreement/Sign", form, token=F, locale="en")
check("pressed twice gives the same agreement", call("POST", "FarmerAgreement/Sign", form, token=F) == first)
mine = call("GET", "FarmerAgreement/Get", token=F)
check("signed", mine["state"] == "signed" and not mine["isBlocked"] and len(mine["signed"]) == 1)
check("the shop is open now", call("GET", "FarmerShop/Get", token=F)["isOpen"] is True)
check("the person is told", len(notices(F, "agreement_signed")) == 1, notices(F, "agreement_signed")[0]["message"])

print("== the document")
doc = call("GET", f"FarmerAgreement/Signed/{first}", token=F)
check("frozen copy with name, percent, time, device and picture", "Agr Farmer Test" in doc["body"] and "10%" in doc["body"] and doc["ownerId"] == shop_id
      and doc["signature"] == sig and doc["ipAddress"] and doc["signedAt"])
check("the address of the picture is never sent", "http" not in json.dumps({k: v for k, v in doc.items() if k != "signature"}))
check("and is encrypted in the database", sql(f"select left(\"SignatureUrl\", 7) from finance.\"SignedAgreements\" where \"Id\"='{first}'") == "enc:v1:")
data = pdf(f"FarmerAgreement/Pdf/{first}", F)
reader = pypdf.PdfReader(io.BytesIO(data))
text = " ".join(p.extract_text() for p in reader.pages)
check("PDF holds the text, the percent, the shop id and the picture", "Seller agreement" in text and "10%" in text and shop_id in text.replace("\n", "")
      and sum(len(p.images) for p in reader.pages) == 1, f"{len(reader.pages)} pages, {len(data) // 1024} KB")
_, F2 = register("AgrOther", "farmer")
r_email, R = register("AgrRider", "rider")
_, C = register("AgrCustomer", "customer")
call("GET", f"FarmerAgreement/Signed/{first}", token=F2, expect=404)
pdf(f"FarmerAgreement/Pdf/{first}", F2, 404)
pdf(f"FarmerAgreement/Pdf/{first}", R, 403)
pdf(f"RiderAgreement/Pdf/{first}", R, 404)
pdf(f"FarmerAgreement/Pdf/{first}", C, 403)
pdf(f"FarmerAgreement/Pdf/{first}", None, 401)
call("GET", f"AdminAgreement/Get/farmer/{shop_id}", token=F, expect=403)
check("an admin can open it", call("GET", f"AdminAgreement/Signed/{first}", token=A)["signerName"] == "Agr Farmer Test")
pdf(f"AdminAgreement/Pdf/{first}", A)

print("== rider: 80 % share, blocked until signed")
call("POST", "RiderProfile/Upsert", {"nationalId": "6666666666666", "dateOfBirth": "1997-07-07", "phoneNumber": "01800000011",
                                     "address": {"district": "Chattogram", "area": "Khulshi", "addressLine": "Road 2"},
                                     "vehicleType": "motorcycle", "bagType": "large", "drivingLicenseNo": "DK666666"}, token=R)
item = next(i for i in call("POST", "AdminVerification/Queue", {"kind": "rider", "status": "pending", "pageSize": 100}, token=A)["items"] if i["email"] == r_email)
rider_id = item["profileId"]
check("rider starts with the share of the settings", item["percent"] == start_share)
call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": rider_id, "decision": "approved", "percent": 80}, token=A)
shift = {"vehicleType": "motorcycle", "bagType": "large", "latitude": RIDER_AT[0], "longitude": RIDER_AT[1]}
r = call("POST", "RiderShift/Start", shift, token=R, expect=403, locale="bn")
check("going online is refused (bn)", "স্বাক্ষর" in r["errorMessage"], r["errorMessage"])
signed_bn = sign_agreement(R, "rider", locale="bn")
doc = call("GET", f"RiderAgreement/Signed/{signed_bn}", token=R)
check("signed in Bangla with ৮০%", doc["locale"] == "bn" and "৮০%" in doc["body"], doc["title"])
open(os.path.join(os.environ.get("TEMP", "."), "agreement-bn.pdf"), "wb").write(pdf(f"RiderAgreement/Pdf/{signed_bn}", R))
call("POST", "RiderShift/Start", shift, token=R)
step("online after signing")

print("== an order with 10 % and 80 %")
tomato = call("POST", "FarmerProduct/Upsert", goods("Agr Tomato"), token=F)
home = address(C, *HOME)
order, so, offer, shop_order, delivery = deliver(F, R, C, tomato, home)
check("the farmer sees the estimate before the delivery", so["commissionPercent"] == 10 and so["farmerEarning"] == 270, so["farmerEarning"])
fee = float(sql(f"select \"DeliveryFee\" from delivery.\"Deliveries\" where \"Id\"='{delivery}'"))
check("the offer shows 80 % of the delivery charge", offer["estimatedEarning"] == round(fee * 0.8 + 1e-9, 2), f"{offer['estimatedEarning']} of {fee}")
money = lambda so_id, d_id: sql(f"""select s."CommissionPercent"||'|'||s."CommissionAmount"||'|'||s."FarmerEarning"||'|'||d."RiderSharePercent"||'|'||d."RiderEarning"
    from sales."ShopOrders" s join delivery."Deliveries" d on d."OrderId"=s."OrderId" where s."Id"='{so_id}' and d."Id"='{d_id}'""")
first_money = money(shop_order, delivery)
check("30 commission, 270 for the shop, percents kept on the order", first_money == f"10.00|30.00|270.00|80.00|{offer['estimatedEarning']:.2f}", first_money)
check("wallets: farmer 270, rider the offered amount", call("GET", "FarmerWallet/Get", token=F)["balance"] == 270 and call("GET", "RiderWallet/Get", token=R)["balance"] == offer["estimatedEarning"])
check("the platform got the commission and the rest of the charge",
      sql(f"""select string_agg("Amount"::text, ',' order by "Amount") from finance."WalletTransactions" t join finance."Wallets" w on w."Id"=t."WalletId"
              where w."OwnerType"='platform' and "ReferenceId" in ('{shop_order}','{delivery}')""") ==
      ",".join(f"{v:.2f}" for v in sorted([30.0, round(fee - offer["estimatedEarning"], 2)])))

print("== a raise needs notice")
raise_to = {"party": "farmer", "ownerId": shop_id, "percent": 15, "note": "New season"}
call("POST", "AdminAgreement/SetPercent", {**raise_to, "from": str(day(0))}, token=A, expect=422)
call("POST", "AdminAgreement/SetPercent", {**raise_to, "from": str(day(notice - 1))}, token=A, expect=422)
call("POST", "AdminAgreement/SetPercent", {**raise_to, "percent": 10}, token=A, expect=400)
call("POST", "AdminAgreement/SetPercent", raise_to, token=F, expect=403)
call("POST", "AdminAgreement/SetPercent", raise_to, token=A)
mine = call("GET", "FarmerAgreement/Get", token=F)
check(f"10 % stays, 15 % is planned in {notice} days, signature asked, not blocked",
      mine["percent"] == 10 and mine["plannedPercent"] == 15 and mine["state"] == "due" and not mine["isBlocked"] and mine["signBy"] == mine["plannedFrom"], mine["signBy"])
begins = datetime.datetime.fromisoformat(mine["plannedFrom"].replace("Z", "+00:00")) + datetime.timedelta(hours=6)
check("it begins at midnight in Bangladesh", begins.date() == day(notice) and begins.hour == 0, begins)
check("the farmer is told", "from 10% to 15%" in notices(F, "commission_changed")[0]["message"], notices(F, "commission_changed")[0]["message"])

print("== the day has come, not signed")
order2 = place(C, tomato, home, qty=3)
so2 = wait_for(lambda: next((i for i in call("POST", "FarmerOrder/GetAll", {"pageSize": 20}, token=F)["items"] if i["orderId"] == order2["orderId"]), None), 10)
sql(f"update finance.\"CommissionTerms\" set \"ValidFrom\"=now()-interval '1 second' where \"ShopId\"='{shop_id}' and \"Percent\"=15")
mine = call("GET", "FarmerAgreement/Get", token=F)
check("blocked with 15 %", mine["percent"] == 15 and mine["state"] == "unsigned" and mine["isBlocked"])
call("POST", f"FarmerOrder/Accept/{so2['shopOrderId']}", token=F, expect=403)
step("accepting an order is refused")
check("the worker closes the shop", wait_for(lambda: call("GET", "FarmerShop/Get", token=F)["isOpen"] is False, 90, 3))
check("and tells the farmer", wait_for(lambda: notices(F, "agreement_paused"), 10), notices(F, "agreement_paused")[0]["message"])
call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 1, "increment": False}, token=C, expect=(400, 409, 422))
step("customers cannot order from the closed shop")
sign_agreement(F, "farmer")
check("signed: open again", call("GET", "FarmerShop/Get", token=F)["isOpen"] is True)
call("POST", f"FarmerOrder/Accept/{so2['shopOrderId']}", token=F)
offer = wait_for(lambda: offer_of(R), 40)
delivery2 = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)

print("== the rider's share changes while the delivery runs")
call("POST", "AdminAgreement/SetPercent", {"party": "rider", "ownerId": rider_id, "percent": 90}, token=A)
mine = call("GET", "RiderAgreement/Get", token=R)
check("a better share begins at once and does not block", mine["percent"] == 90 and mine["state"] == "due" and not mine["isBlocked"] and mine["signBy"] is None)
call("POST", f"FarmerOrder/Release/{so2['shopOrderId']}", token=F)
call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery2, "otp": code_of(delivery2)}, token=R)
check("second order: 15 % for the shop, still 80 % for the rider", money(so2["shopOrderId"], delivery2).startswith("15.00|45.00|255.00|80.00|"), money(so2["shopOrderId"], delivery2))
check("the first order did not change", money(shop_order, delivery) == first_money)
call("POST", "AdminAgreement/SetPercent", {"party": "rider", "ownerId": rider_id, "percent": 70, "from": str(day(1))}, token=A, expect=422)
call("POST", "AdminAgreement/SetPercent", {"party": "rider", "ownerId": rider_id, "percent": 70}, token=A)
check("a smaller share waits", call("GET", "RiderAgreement/Get", token=R)["plannedPercent"] == 70)
sign_agreement(R, "rider")
_, _, offer3, _, delivery3 = deliver(F, R, C, tomato, home)
check("third order: 90 % for the rider", sql(f"select \"RiderSharePercent\" from delivery.\"Deliveries\" where \"Id\"='{delivery3}'") == "90.00", offer3["estimatedEarning"])

print("== less commission at once; a planned change is taken back")
call("POST", "AdminAgreement/SetPercent", {"party": "farmer", "ownerId": shop_id, "percent": 12, "from": str(day(0))}, token=A)
mine = call("GET", "FarmerAgreement/Get", token=F)
check("12 % at once, not blocked", mine["percent"] == 12 and mine["state"] == "due" and not mine["isBlocked"])
call("POST", "AdminAgreement/SetPercent", {"party": "farmer", "ownerId": shop_id, "percent": 25, "from": str(day(30))}, token=A)
call("POST", "AdminAgreement/SetPercent", {"party": "farmer", "ownerId": shop_id, "percent": 12}, token=A)
detail = call("GET", f"AdminAgreement/Get/farmer/{shop_id}", token=A)
check("history keeps every step", [t["percent"] for t in detail["terms"]] == [25, 12, 15, 10, start][:len(detail["terms"])] and detail["terms"][0]["withdrawnAt"] and detail["plannedPercent"] is None,
      [(t["percent"], bool(t["withdrawnAt"]), t["setByName"]) for t in detail["terms"]])
check("signatures are listed", [s["percent"] for s in detail["signed"]] == [15, 10])

print("== texts")
texts = call("GET", "AdminAgreement/Texts", token=A)["texts"]
now_text = next(t for t in texts if t["party"] == "farmer" and t["publishedAt"])
if any(t["party"] == "farmer" and not t["publishedAt"] for t in texts):
    print("  --  a draft for farmers exists: the draft checks are left out")
else:
    new = {"party": "farmer", "titleEn": now_text["titleEn"], "titleBn": now_text["titleBn"], "bodyEn": now_text["bodyEn"], "bodyBn": now_text["bodyBn"]}
    call("POST", "AdminAgreement/SaveDraft", {**new, "bodyBn": "হার নেই"}, token=A, expect=422)
    draft = call("POST", "AdminAgreement/SaveDraft", new, token=A)
    try:
        check("one draft per party", call("POST", "AdminAgreement/SaveDraft", {**new, "bodyEn": now_text["bodyEn"] + "\n\nExtra line."}, token=A) == draft)
        call("POST", "AdminAgreement/Publish", {"id": draft, "from": str(day(0))}, token=A, expect=422)
        call("POST", f"AdminAgreement/DeleteDraft/{now_text['id']}", token=A, expect=400)
        step("publishing without notice 422, deleting a published text 400")
        check("a draft asks nobody for a signature", call("GET", "FarmerAgreement/Get", token=F)["version"] == now_text["version"])
    finally:
        call("POST", f"AdminAgreement/DeleteDraft/{draft}", token=A)
sign_agreement(F, "farmer")
check("signed again with 12 %", call("GET", "FarmerAgreement/Get", token=F)["state"] == "signed")
if not any(t["party"] == "farmer" and not t["publishedAt"] for t in texts):
    fresh = call("POST", "AdminAgreement/SaveDraft", {**new, "bodyEn": now_text["bodyEn"] + "\n\nExtra rule."}, token=A)
    try:
        call("POST", "AdminAgreement/Publish", {"id": fresh}, token=A)
        mine = call("GET", "FarmerAgreement/Get", token=F)
        check("a new text: signature asked with the notice time, nobody is blocked",
              mine["state"] == "due" and not mine["isBlocked"] and mine["version"] == now_text["version"] + 1 and "Extra rule." in mine["body"], mine["signBy"])
        check("the farmer is told", bool(notices(F, "agreement_to_sign")), notices(F, "agreement_to_sign")[0]["message"])
        call("POST", f"AdminAgreement/DeleteDraft/{fresh}", token=A, expect=400)
        old = call("GET", f"FarmerAgreement/Signed/{first}", token=F)
        sign_agreement(F, "farmer")
        check("the new text is signed, the old document stays as it was",
              call("GET", "FarmerAgreement/Get", token=F)["state"] == "signed" and call("GET", f"FarmerAgreement/Signed/{first}", token=F) == old and "Extra rule." not in old["body"])
    finally:  # every farmer of the database would have to sign again: take the test version back
        sql(f"""delete from finance."SignedAgreements" where "TextId"='{fresh}'""")
        sql(f"""delete from content."Notifications" where "ReferenceId"='{fresh}'""")
        sql(f"""delete from content."AgreementTexts" where "Id"='{fresh}'""")
sql(f"update finance.\"SignedAgreements\" set \"Version\"=0 where \"ShopId\"='{shop_id}'")
check("a signature under an older text is not enough", call("GET", "FarmerAgreement/Get", token=F)["state"] == "unsigned")

print("== the setting switches the block off")
call("POST", "AdminSettings/Update", {"values": {"Agreement.Required": "false"}}, token=A)
try:
    mine = call("GET", "FarmerAgreement/Get", token=F)
    check("not blocked", mine["state"] == "unsigned" and not mine["isBlocked"])
    call("POST", "FarmerProduct/SetAvailability", {"productId": prepared, "isAvailable": True}, token=F)
    step("the prepared product goes on sale")
finally:
    call("POST", "AdminSettings/Update", {"values": {"Agreement.Required": "true"}}, token=A)
check("blocked again", call("GET", "FarmerAgreement/Get", token=F)["isBlocked"])
call("POST", "AdminSettings/Update", {"values": {"Agreement.NoticeDays": "91"}}, token=A, expect=422)
call("POST", "RiderShift/End", token=R)
print(f"\nPASSED {len(results)} checks")
