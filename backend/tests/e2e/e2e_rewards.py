"""Paying with the wallet (BR-92) and the bonuses for invitations and frequent orders (BR-93) against the local stack.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_rewards.py "D:/Web Application/keycloak/.env"
Works in Rangpur (away from the demo shops): a farmer, a rider, four customers, three delivered orders. Switches the bonuses
on and puts the settings back. Two to three minutes: the worker pays bonuses once a minute.
"""
from concurrent.futures import ThreadPoolExecutor
from e2e_common import *

LAT, LON = 25.7439, 89.2752
KEYS = {"Reward.InviterBonus": 400, "Reward.FriendBonus": 30, "Reward.InviteMinOrder": 150, "Reward.InviteMaxPerMonth": 20,
        "Reward.StampOrders": 2, "Reward.StampBonus": 40, "Reward.StampMinOrder": 100}
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in json.dumps(value, ensure_ascii=False))
A = admin_login()
before = {k: sql(f"""select "Value" from config."PlatformSettings" where "Key"='{k}'""") for k in KEYS}
settings = lambda values: call("POST", "AdminSettings/Update", {"values": {k: str(v) for k, v in values.items()}}, token=A)
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]

rewards = lambda t: call("GET", "CustomerReward/Get", token=t)
use = lambda t, code, expect=200, locale=None: call("POST", "CustomerReward/UseCode", {"code": code}, token=t, expect=expect, locale=locale)
wallet = lambda t: call("GET", "CustomerWallet/Get", token=t)["balance"]
moves = lambda t: [(x["type"], x["amount"]) for x in call("POST", "CustomerWallet/Transactions", {"pageSize": 20}, token=t)["items"]]
messages = lambda t, locale="en": {n["type"]: n["message"] for n in call("POST", "Notification/GetAll", {"pageSize": 30}, token=t, locale=locale)["items"]}


def customer(name, phone):
    email, token = register(name, "customer")
    sql(f"""update identity."UserProfiles" set "PhoneNumber"='{phone}' where "Email"='{email}'""")
    home = call("POST", "Profile/UpsertAddress", {"label": "home", "recipientName": name, "phoneNumber": phone, "isDefault": True,
                                                  "address": {"district": "Rangpur", "area": "Test area", "addressLine": "House 3"},
                                                  "latitude": LAT + 0.01, "longitude": LON}, token=token)
    return token, home


def quote(t, home, wallet_on=False):
    return call("POST", "CustomerCheckout/Quote", {"target": {"addressId": home}, "useWallet": wallet_on}, token=t)


def order(t, home, wallet_on=False, due=None, total=None, expect=200):
    call("POST", "CustomerCart/Clear", token=t)
    call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 2, "increment": False}, token=t)
    return call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": home}, "paymentMethod": "cash_on_delivery", "useWallet": wallet_on,
                                                       "expectedTotal": total or quote(t, home)["total"], "expectedDue": due, "clientRequestId": str(uuid.uuid4())}, token=t, expect=expect)


def deliver(o):
    """Shop accepts, rider takes it, delivered. Returns what the rider had to collect."""
    part = shop_order(F, o["orderId"])
    call("POST", f"FarmerOrder/Accept/{part['shopOrderId']}", token=F)
    offer = wait_for(lambda: (lambda x: x if x and x["orderNo"] == o["orderNo"] else None)(offer_of(R)), 60)
    if not offer: raise SystemExit(f"FAIL no offer for {o['orderNo']}")
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part['shopOrderId']}", token=F)
    otp = sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{o['orderId']}'""")
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": otp}, token=R)


def over(*orders):
    """The time for complaints is over; waits until the worker has looked at the orders."""
    ids = ",".join(f"'{o['orderId']}'" for o in orders)
    sql(f"""update sales."Orders" set "DeliveredAt"=now()-interval '30 days' where "Id" in ({ids})""")
    done = wait_for(lambda: sql(f"""select count(*) from sales."Orders" where "Id" in ({ids}) and "RewardCheckedAt" is null""") == "0", 90, 2)
    if not done: raise SystemExit("FAIL the worker did not look at the delivered orders within 90 s")


R = None
try:
    print("== setup: a shop, a rider, four customers")
    F, shop = approved_farmer(A, "RewardFarm", LAT, LON)
    R = approved_rider(A, "RewardRider", LAT, LON)
    tomato = product(F, veg, "Reward Tomato", 100)
    (I, hi), (B, hb), (S, hs), (N, hn) = (customer(n, p) for n, p in (("RewInviter", "01712000001"), ("RewFriend", "01712000002"), ("RewSelf", "+8801712000001"), ("RewNone", "01712000004")))
    platform = lambda: call("GET", "AdminDashboard/Summary", token=A)["platformBalance"]

    print("== 1. switched off")
    settings({**KEYS, "Reward.InviterBonus": 0, "Reward.FriendBonus": 0, "Reward.StampBonus": 0})
    r = rewards(I)
    check("nothing on, a code is there", not r["inviteOn"] and not r["stampsOn"] and len(r["referralCode"]) == 8, r["referralCode"])
    r = use(B, r["referralCode"], expect=409, locale="bn"); check("a code cannot be used, told in Bangla", bangla(r), r["errorMessage"])
    call("GET", "CustomerReward/Get", expect=401); call("GET", "CustomerReward/Get", token=F, expect=403)
    step("guest 401, farmer 403")

    print("== 2. codes")
    settings(KEYS)
    code = rewards(I)["referralCode"]
    check("the code stays the same", code == rewards(I)["referralCode"])
    with ThreadPoolExecutor(4) as pool: same = {x["referralCode"] for x in pool.map(lambda _: rewards(N), range(4))}
    check("four first calls at once make one code", len(same) == 1, same)
    for bad in ("ZZZZ9999", code): r = use(I, bad, expect=422, locale="bn")
    check("unknown code and the own code refused in Bangla", bangla(r), r["errorMessage"])
    use(B, f" {code[:4].lower()} {code[4:].lower()} "); step("a friend uses it, small letters and spaces are fine")
    r = use(B, code, expect=409); check("only once", True, r["errorMessage"])
    use(I, rewards(B)["referralCode"], expect=422); step("not back and forth between two people")
    use(S, code); step("somebody with the inviter's phone number uses it too")
    r = rewards(B)
    check("the friend waits for the bonus", r["friendBonusWaiting"] and not r["canUseCode"] and r["friendBonus"] == 30 and r["inviteMinOrder"] == 150)
    check("the inviter sees two friends, no bonus yet", (lambda x: x["friendsInvited"] == 2 and x["friendsRewarded"] == 0 and x["bonusTotal"] == 0)(rewards(I)))

    print("== 3. first orders of the friend and of the 'second account'")
    p0 = platform()
    first, own = order(B, hb), order(S, hs)
    deliver(first); deliver(own)
    check("nothing at the delivery: complaints are still possible", wallet(B) == 0 and wallet(I) == 0 and rewards(B)["stamps"] == 0)
    p1 = platform()
    over(first, own)
    check("friend +30, inviter +400", (wallet(B), wallet(I)) == (30, 400), (moves(B), moves(I)))
    check("the same phone number: no bonus for either", wallet(S) == 0 and rewards(I)["friendsRewarded"] == 1)
    check("the platform pays both", platform() == p1 - 430, (p0, p1, platform()))
    check("one order on the card", (lambda x: x["stamps"] == 1 and x["stampsNeeded"] == 2 and not x["friendBonusWaiting"])(rewards(B)))
    check("messages", "welcome_bonus" in messages(B) and "invite_bonus" in messages(I), messages(I)["invite_bonus"])
    check("... in Bangla", bangla(messages(I, "bn")["invite_bonus"]) and bangla(messages(B, "bn")["welcome_bonus"]), messages(B, "bn")["welcome_bonus"])
    use(B, code, expect=409); r = use(N, "ZZZZ9999", expect=422)
    step("the friend cannot use another code later")

    print("== 4. a part from the wallet, the rest in cash")
    call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 2, "increment": False}, token=B)
    off, on = quote(B, hb), quote(B, hb, True)
    check("quote without: the wallet is only shown", off["walletBalance"] == 30 and off["walletPart"] == 0 and off["amountDue"] == off["total"])
    check("quote with: 30 less to pay, same total", on["walletPart"] == 30 and on["amountDue"] == on["total"] - 30 and on["total"] == off["total"], (on["total"], on["amountDue"]))
    order(B, hb, True, due=on["amountDue"] - 5, expect=409); check("another amount than shown: refused, nothing taken", wallet(B) == 30)
    second = order(B, hb, True, due=on["amountDue"])
    seen = call("GET", f"CustomerOrder/Get/{second['orderId']}", token=B)
    check("order: 30 from the wallet", seen["walletPaid"] == 30 and seen["total"] == on["total"] and wallet(B) == 0 and moves(B)[0] == ("wallet_payment", -30), moves(B)[0])
    cash0, farmer0 = (call("GET", "RiderWallet/Get", token=R)["cashInHand"], call("GET", "FarmerWallet/Get", token=F)["balance"])
    deliver(second)
    cash1, farmer1 = (call("GET", "RiderWallet/Get", token=R)["cashInHand"], call("GET", "FarmerWallet/Get", token=F)["balance"])
    check("the rider collects only the rest", cash1 - cash0 == on["amountDue"], cash1 - cash0)
    check("the farmer earns the full goods less 5 % commission, also for the part paid from the wallet", farmer1 - farmer0 == 190, farmer1 - farmer0)

    print("== 5. all from the wallet, and back")
    call("POST", "CustomerCart/SetItem", {"productId": tomato, "quantity": 2, "increment": False}, token=I)
    q = quote(I, hi, True)
    check("nothing left to pay", q["amountDue"] == 0 and q["walletPart"] == q["total"] <= 400, q["total"])
    paid = order(I, hi, True, due=0)
    seen = call("GET", f"CustomerOrder/Get/{paid['orderId']}", token=I)
    check("paid by wallet and placed at once", (seen["paymentMethod"], seen["paymentStatus"], seen["status"]) == ("wallet", "paid", "placed") and wallet(I) == 400 - q["total"], wallet(I))
    call("POST", "CustomerOrder/Cancel", {"orderId": paid["orderId"], "reason": "Changed my mind"}, token=I)
    check("cancelled: all of it back", wallet(I) == 400 and moves(I)[0] == ("refund", q["total"]), moves(I)[0])
    call("POST", "AdminOrder/Cancel", {"orderId": paid["orderId"], "reason": "Test"}, token=A, expect=(400, 409)); check("not twice", wallet(I) == 400)
    r = call("POST", "CustomerCheckout/PlaceOrder", {"target": {"addressId": hi}, "paymentMethod": "wallet", "expectedTotal": 1}, token=I, expect=422)
    step("'wallet' cannot be sent as the way to pay")

    print("== 6. the card is full after the second order")
    over(second)
    r = rewards(B)
    check("+40 and a new card", wallet(B) == 40 and r["stamps"] == 0 and r["bonusTotal"] == 70, moves(B)[0])
    check("message in both languages", "40" in messages(B)["loyalty_bonus"] and bangla(messages(B, "bn")["loyalty_bonus"]), messages(B)["loyalty_bonus"])
    check("the invitation pays once", wallet(I) == 400)
    off_by = sql("""select count(*) from finance."Wallets" w where w."Balance" <> (select coalesce(sum(t."Amount"),0) from finance."WalletTransactions" t where t."WalletId"=w."Id") and w."OwnerUserId" in
        (select "Id" from identity."UserProfiles" where "Email" like 'rew%.""" + stamp + """@%')""")
    check("every balance is the sum of its lines", off_by == "0")
    print(f"\nPASSED {len(results)} checks")
finally:
    settings(before)
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
