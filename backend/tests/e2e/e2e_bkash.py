"""Paying with bKash by hand (BR-95) against the local stack: transaction ID, check by an admin, rejection, wallet.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_bkash.py "D:/Web Application/keycloak/.env"
Works in Dinajpur (away from the demo shops): a farmer, a rider, two customers. All bKash numbers and transaction IDs are made
up and bKash is never called. Paying by hand is off while an SSLCommerz store is configured (appsettings.json has the sandbox
store): start a second API with SslCommerz__StoreId="" on another port and run this with OO_API=http://localhost:<port>/api. Switches bKash on and puts the settings back. One to two minutes: the worker looks once a minute.
"""
from concurrent.futures import ThreadPoolExecutor
from e2e_common import *

LAT, LON = 25.6279, 88.6332
NUMBER = "01700000095"
KEYS = ("Payment.BkashNumber", "Payment.BkashAccountKind", "Payment.CheckReminderHours")
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in json.dumps(value, ensure_ascii=False))
A = admin_login()
before = {k: sql(f"""select "Value" from config."PlatformSettings" where "Key"='{k}'""") for k in KEYS}
settings = lambda values, expect=200, locale=None: call("POST", "AdminSettings/Update", {"values": values}, token=A, expect=expect, locale=locale)
gateway = lambda: call("GET", "CustomerPayment/Options", token=C1)["mobileBanking"]
trx = lambda n: f"T{n:02d}{stamp[-7:]}"  # ten letters and digits, new in every run

wallet = lambda t: call("GET", "CustomerWallet/Get", token=t)["balance"]
moves = lambda t: [(x["type"], x["amount"]) for x in call("POST", "CustomerWallet/Transactions", {"pageSize": 20}, token=t)["items"]]
status = lambda t, o, expect=200: call("GET", f"CustomerPayment/Status/{o['orderId']}", token=t, expect=expect)
state = lambda t, o: (lambda x: (x["orderStatus"], x["paymentStatus"]))(status(t, o))
message = lambda t, kind, o, locale="en": next((n["message"] for n in call("POST", "Notification/GetAll", {"pageSize": 50}, token=t, locale=locale)["items"]
                                               if n["type"] == kind and n["referenceId"] == o["orderId"]), None)
stock = lambda: float(sql(f"""select "StockQuantity" from catalog."Products" where "Id"='{tomato}'"""))
payments = lambda **q: call("POST", "AdminPayment/GetAll", {"pageSize": 100, **q}, token=A)["items"]
to_check = lambda o: next((p for p in payments(toCheckOnly=True) if p["orderId"] == o["orderId"]), None)
age = lambda o, hours: sql(f"""update sales."Orders" set "PlacedAt"=now()-interval '{hours} hours' where "Id"='{o['orderId']}'""")


def customer(name, phone):
    _, token = register(name, "customer")
    home = call("POST", "Profile/UpsertAddress", {"label": "home", "recipientName": name, "phoneNumber": phone, "isDefault": True,
                                                  "address": {"district": "Dinajpur", "area": "Test area", "addressLine": "House 3"},
                                                  "latitude": LAT + 0.01, "longitude": LON}, token=token)
    return token, home


def order(who, wallet_on=False, expect=200, locale=None):
    t, home = who
    call("POST", "CustomerCart/Clear", token=t)
    call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 2, "increment": False}, token=t)
    q = call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home}, "useWallet": wallet_on}, token=t)
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home}, "paymentMethod": "mobile_banking", "useWallet": wallet_on,
                                                       "expectedTotal": q["total"], "expectedDue": q["amountDue"], "clientRequestId": str(uuid.uuid4())},
                token=t, expect=expect, locale=locale)


def send(t, o, transaction_id, sender="01811000095", expect=200, locale=None):
    return call("POST", "CustomerPayment/SubmitManual", {"orderId": o["orderId"], "transactionId": transaction_id, "senderNumber": sender},
                token=t, expect=expect, locale=locale)


def review(o, confirm, reason=None, expect=200, locale=None, token=None):
    payment = to_check(o) or next(p for p in payments(searchValue=o["orderNo"]) if p["submittedAt"])
    return call("POST", "AdminPayment/Review", {"paymentId": payment["id"], "confirm": confirm, "reason": reason}, token=token or A, expect=expect, locale=locale)


def codes(*calls):
    """Runs the calls at the same moment and returns the HTTP codes, sorted."""
    def code(job):
        path, body, token = job
        req = urllib.request.Request(f"{API}/{path}", data=json.dumps(body).encode(), method="POST",
                                     headers={"Content-Type": "application/json", "Authorization": f"Bearer {token}"})
        try:
            with urllib.request.urlopen(req, timeout=60) as r: return r.status
        except urllib.error.HTTPError as e: return e.code
    with ThreadPoolExecutor(len(calls)) as pool: return sorted(pool.map(code, calls))


R = None
try:
    print("== setup: a shop, a rider, two customers")
    F, shop = approved_farmer(A, "BkashFarm", LAT, LON)
    R = approved_rider(A, "BkashRider", LAT, LON)
    veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
    tomato = product(F, veg, "Bkash Tomato", 100)
    one, two = customer("BkashOne", "01712000095"), customer("BkashTwo", "01712000096")
    C1, C2 = one[0], two[0]

    print("== 1. switched off and on")
    settings({"Payment.BkashNumber": ""})
    if gateway() == "online": raise SystemExit("SKIPPED: SSLCommerz is configured, so nobody pays by hand (see the text at the top of this file)")
    check("without a number bKash is off", gateway() == "off")
    r = order(one, expect=(400, 409, 422), locale="bn"); check("an order with bKash is refused, in Bangla", bangla(r), r["errorMessage"])
    r = settings({"Payment.BkashNumber": "12345"}, expect=(400, 422), locale="bn"); check("a wrong number cannot be saved", bangla(r), r["errorMessage"])
    settings({"Payment.BkashAccountKind": "bank"}, expect=(400, 422)); settings({"Payment.CheckReminderHours": "0"}, expect=(400, 422)); step("wrong kind and hours refused")
    settings({"Payment.BkashNumber": "+880 1700-000095", "Payment.BkashAccountKind": "personal"})
    check("on, the number is saved in one form", gateway() == "manual" and sql("""select "Value" from config."PlatformSettings" where "Key"='Payment.BkashNumber'""") == NUMBER)

    print("== 2. order, steps, transaction ID")
    s0 = stock()
    first = order(one)
    check("waits for the payment, stock is held", state(C1, first) == ("pending_payment", "unpaid") and stock() == s0 - 2)
    r = call("POST", f"CustomerPayment/CreateSession/{first['orderId']}", token=C1)
    check("no page of a payment service", r["manual"] and not r["checkoutUrl"])
    r = status(C1, first); m = r["manual"]
    check("number, kind, amount, time", (m["number"], m["accountKind"], m["canSubmit"], r["orderNo"]) == (NUMBER, "personal", True, first["orderNo"]) and r["amountDue"] > 0 and m["payUntil"], r["amountDue"])
    settings({"Payment.BkashAccountKind": "merchant"})
    check("a merchant account shows the other steps", status(C1, first)["manual"]["accountKind"] == "merchant")
    settings({"Payment.BkashAccountKind": "personal"})
    for bad in ("", "ABC1234", "ABCDEFGHIJKLM", "ABC-12345", "ব্যাংক১২৩৪"): r = send(C1, first, bad, expect=(400, 422), locale="bn")
    check("wrong transaction IDs refused in Bangla", bangla(r))
    send(C1, first, trx(1), sender="0171", expect=(400, 422)); step("wrong sender number refused")
    send(C2, first, trx(1), expect=404); send(F, first, trx(1), expect=403); status(C2, first, expect=404); step("somebody else's order 404, farmer 403")
    r = send(C1, first, f" {trx(1)[:4].lower()} {trx(1)[4:].lower()} ", sender="+880 1811-000095")
    check("saved in upper case, without spaces", (r["manual"]["last"]["transactionId"], r["manual"]["last"]["senderNumber"], r["paymentStatus"]) == (trx(1), "01811000095", "checking"), trx(1))
    send(C1, first, trx(1)); send(C1, first, trx(2), expect=409)
    check("sent twice counts once, another ID has to wait", len(payments(searchValue=first["orderNo"])) == 1)
    check("the admins got a message", trx(1) in (message(A, "payment_to_check", first) or "") and bangla(message(A, "payment_to_check", first, "bn")), message(A, "payment_to_check", first))
    p = to_check(first)
    check("the list shows what to compare", (p["providerPaymentId"], p["senderNumber"], p["amount"], p["provider"], p["status"]) == (trx(1), "01811000095", r["amountDue"], "bkash", "pending") and p["customerName"].startswith("BkashOne"), p["customerName"])
    call("POST", "AdminPayment/GetAll", {"toCheckOnly": True}, token=C1, expect=403); call("POST", "AdminPayment/Review", {"paymentId": p["id"], "confirm": True}, token=C1, expect=403)
    step("a customer cannot see the list or confirm")

    print("== 3. one transaction ID, one order")
    second, third, fourth = order(two), order(one), order(two)
    r = send(C2, second, trx(1), expect=409, locale="bn"); check("used already, in Bangla", bangla(r), r["errorMessage"])
    body = lambda o: {"orderId": o["orderId"], "transactionId": trx(3), "senderNumber": "01811000095"}
    got = codes(("CustomerPayment/SubmitManual", body(second), C2), ("CustomerPayment/SubmitManual", body(third), C1))
    check("two orders at the same moment: one wins", got == [200, 409], got)
    won, lost = ((two, second), (one, third)) if state(C2, second)[1] == "checking" else ((one, third), (two, second))
    check("the other one still waits for its payment", state(lost[0][0], lost[1]) == ("pending_payment", "unpaid"))
    mine = [p["orderId"] for p in payments(toCheckOnly=True) if p["orderId"] in (first["orderId"], won[1]["orderId"])]
    check("oldest first", mine == [first["orderId"], won[1]["orderId"]])

    print("== 4. reject")
    review(won[1], False, expect=(400, 422)); step("not without a reason")
    r = review(won[1], False, "We did not find this ID in bKash.")
    check("rejected, the order still waits", (r["status"], r["orderStatus"]) == ("failed", "pending_payment") and state(won[0][0], won[1]) == ("pending_payment", "unpaid"))
    last = status(won[0][0], won[1])["manual"]
    check("the customer reads why and can send another ID", last["canSubmit"] and last["last"]["reason"] == "We did not find this ID in bKash.")
    check("message with the reason, in both languages", "We did not find" in message(won[0][0], "payment_rejected", won[1]) and bangla(message(won[0][0], "payment_rejected", won[1], "bn")), message(won[0][0], "payment_rejected", won[1]))
    send(lost[0][0], lost[1], trx(3)); step("a rejected ID can be used again")
    review(lost[1], False, "Another amount arrived.")
    send(lost[0][0], lost[1], trx(4)); step("and another ID after a rejection")

    print("== 5. the clock (worker)")
    #  first: being checked, 3 hours old -> stays, reminder.  won: rejected just now -> stays.  lost: rejected long ago -> over.  fourth: nothing sent -> over.
    review(lost[1], False, "Not found.")
    for o in (first, won[1], lost[1], fourth): age(o, 3)
    sql(f"""update sales."Payments" set "ReviewedAt"=now()-interval '2 hours' where "OrderId"='{lost[1]['orderId']}'""")
    sql(f"""update sales."Payments" set "SubmittedAt"=now()-interval '3 hours' where "OrderId"='{first['orderId']}'""")
    reminder = lambda: sql(f"""select "ReviewReminderAt" from sales."Payments" where "OrderId"='{first['orderId']}'""")
    done = wait_for(lambda: state(C2, fourth)[0] == state(lost[0][0], lost[1])[0] == "cancelled" and reminder(), 100, 3)
    check("not paid in time: cancelled, also some time after a rejection", bool(done), (state(C2, fourth), state(lost[0][0], lost[1]), reminder()))
    check("being checked: not cancelled", state(C1, first) == ("pending_payment", "checking"))
    check("rejected just now: the time started again", state(won[0][0], won[1]) == ("pending_payment", "unpaid"))
    due = sql("""select count(*) from content."Notifications" where "Type"='payment_check_due' and "CreatedDateTime">now()-interval '3 minutes'""")
    check("the admins were reminded", int(due) >= 1)

    print("== 6. confirm")
    pid = to_check(first)["id"]
    yes = ("AdminPayment/Review", {"paymentId": pid, "confirm": True}, A)
    got = codes(yes, yes, ("AdminPayment/Review", {"paymentId": pid, "confirm": True}, A))
    check("three decisions at once: one counts", got == [200, 409, 409], got)
    review(first, False, "Too late", expect=409); step("no other decision afterwards")
    check("placed and paid", state(C1, first) == ("placed", "paid"))
    who = sql(f"""select count(*) from sales."Payments" p join identity."UserProfiles" u on u."Id"=p."ReviewedById" where p."Id"='{pid}' and p."ReviewedAt" is not null and u."Email" like 'superadmin@%'""")
    check("who and when are saved", who == "1")
    told = sql(f"""select count(*) from content."Notifications" where "ReferenceId"='{first['orderId']}' and "Type"='order_new_for_shop'""")
    check("the shop was told once", told == "1" and message(F, "order_new_for_shop", first) and message(C1, "payment_succeeded", first))
    check("nothing in the wallet", wallet(C1) == 0)
    table = json.dumps(call("POST", "AdminReport/Get", {"report": "payments"}, token=A), ensure_ascii=False)
    check("the payment report has the transaction ID", trx(1) in table)

    print("== 7. the rider collects nothing")
    part = shop_order(F, first["orderId"])
    call("POST", f"FarmerOrder/Accept/{part['shopOrderId']}", token=F)
    offer = wait_for(lambda: (lambda x: x if x and x["orderNo"] == first["orderNo"] else None)(offer_of(R)), 60)
    check("offer without cash", offer and offer["cashToCollect"] == 0)
    cash = lambda: call("GET", "RiderWallet/Get", token=R)["cashInHand"]
    c0 = cash()
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part['shopOrderId']}", token=F)
    otp = sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{first['orderId']}'""")
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": otp}, token=R)
    check("delivered, no cash in hand, hours after the order was placed", state(C1, first)[0] == "delivered" and cash() == c0)

    print("== 8. cancelled meanwhile: the money goes to the wallet")
    t, o = won[0][0], won[1]
    send(t, o, trx(5)); s1, w0 = stock(), wallet(t)
    call("POST", "CustomerOrder/Cancel", {"orderId": o["orderId"], "reason": "Changed my mind"}, token=t)
    check("the customer can cancel, the stock is back, the payment stays in the list", state(t, o) == ("cancelled", "checking") and stock() == s1 + 2 and to_check(o))
    paid = to_check(o)["amount"]
    r = review(o, True)
    check("confirmed: into the wallet, the order stays cancelled", r["toWallet"] and r["orderStatus"] == "cancelled" and wallet(t) == w0 + paid and moves(t)[0] == ("refund", paid) and stock() == s1 + 2, moves(t)[0])
    review(o, True, expect=409); check("only once", wallet(t) == w0 + paid)
    check("message about the wallet", message(t, "wallet_credited", o), message(t, "wallet_credited", o))
    late = status(C2, fourth)["manual"]
    check("paid just before the time was over: the ID can still be sent", late["canSubmit"])
    w0 = wallet(C2); send(C2, fourth, trx(6)); review(fourth, True)
    check("... and the money is in the wallet", wallet(C2) == w0 + status(C2, fourth)["amountDue"] and state(C2, fourth) == ("cancelled", "refunded"))
    send(C2, fourth, trx(7), expect=(400, 409)); step("no second ID for it")

    print("== 9. a part from the wallet, the rest with bKash")
    w0 = wallet(C2)
    call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 6, "increment": False}, token=C2)
    q = call("POST", "CustomerCheckout/Quote", {"target": {"addressId": two[1]}, "useWallet": True}, token=C2)
    check("a rest stays", 0 < q["amountDue"] < q["total"], (q["total"], q["walletPart"], q["amountDue"]))
    mixed = call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": two[1]}, "paymentMethod": "mobile_banking", "useWallet": True,
                                                         "expectedTotal": q["total"], "expectedDue": q["amountDue"], "clientRequestId": str(uuid.uuid4())}, token=C2)
    check("the page asks only for the rest", status(C2, mixed)["amountDue"] == q["amountDue"] and wallet(C2) == w0 - q["walletPart"])
    send(C2, mixed, trx(8)); check("so does the admin list", to_check(mixed)["amount"] == q["amountDue"])
    call("POST", "CustomerOrder/Cancel", {"orderId": mixed["orderId"], "reason": "Changed my mind"}, token=C2)
    check("cancelled: the wallet part is back at once", wallet(C2) == w0)
    review(mixed, False, "Not found."); check("rejected: nothing more", wallet(C2) == w0 and state(C2, mixed) == ("cancelled", "unpaid"))

    print("== 10. an accepted offer of a request order, and a refund after the payment")
    rq = call("POST", "CustomerOrderRequest/Create", {"target": {"addressId": two[1]}, "shopId": shop, "clientRequestId": str(uuid.uuid4()),
                                                      "lines": [{"name": "Small potatoes", "categoryId": veg, "unit": "kg", "quantity": 3, "expectedUnitPrice": 30}]}, token=C2)
    line = call("GET", f"CustomerOrderRequest/Get/{rq}", token=C2)["items"][0]["id"]
    call("POST", "FarmerOrderRequest/Quote", {"requestId": rq, "lines": [{"requestItemId": line, "quantity": 3, "unitPrice": 30, "productId": None}]}, token=F)
    offer = call("GET", f"CustomerOrderRequest/Get/{rq}", token=C2)["quotes"][0]
    asked = call("POST", "CustomerOrderRequest/AcceptQuote", {"requestId": rq, "quoteId": offer["id"], "expectedTotal": offer["total"], "paymentMethod": "mobile_banking"}, token=C2)
    check("accepted with bKash: waits for the payment", state(C2, asked) == ("pending_payment", "unpaid") and status(C2, asked)["amountDue"] == offer["total"], offer["total"])
    send(C2, asked, trx(9)); review(asked, True)
    check("confirmed: placed, the shop is told", state(C2, asked) == ("placed", "paid") and message(F, "order_request_accepted", asked), message(F, "order_request_accepted", asked))
    w0 = wallet(C2)
    call("POST", "AdminOrder/Cancel", {"orderId": asked["orderId"], "reason": "Test over"}, token=A)
    check("cancelled after the payment: a refund to make, as with a card", state(C2, asked) == ("cancelled", "refund_pending") and wallet(C2) == w0)
    refund = next(p for p in payments(refundPendingOnly=True) if p["orderId"] == asked["orderId"])
    call("POST", "AdminPayment/MarkRefunded", {"paymentId": refund["id"], "reference": "TEST" + stamp[-6:]}, token=A)
    check("refund written down", state(C2, asked) == ("cancelled", "refunded"))

    off_by = sql("""select count(*) from finance."Wallets" w where w."Balance" <> (select coalesce(sum(t."Amount"),0) from finance."WalletTransactions" t where t."WalletId"=w."Id") and w."OwnerUserId" in
        (select "Id" from identity."UserProfiles" where "Email" like 'bkash%.""" + stamp + """@%')""")
    check("every balance is the sum of its lines", off_by == "0")
    left = sql("""select count(*) from sales."Payments" p join sales."Orders" o on o."Id"=p."OrderId" join identity."UserProfiles" u on u."Id"=o."CustomerId"
        where p."SubmittedAt" is not null and p."Status"='pending' and u."Email" like 'bkash%.""" + stamp + """@%'""")
    check("nothing left to check", left == "0")
    print(f"\nPASSED {len(results)} checks")
finally:
    settings(before)
    # Orders that a failed run leaves here would be offered to the rider of the next run.
    open_orders = sql("""select o."Id" from sales."Orders" o join identity."UserProfiles" u on u."Id"=o."CustomerId"
        where o."Status" in ('pending_payment','placed') and u."Email" like 'bkash%.""" + stamp + """@%'""")
    for left_over in open_orders.split(): call("POST", "AdminOrder/Cancel", {"orderId": left_over, "reason": "Test over"}, token=A, expect=(200, 400, 409))
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
