"""Phone sign-in and SMS, live (BR-130, BR-131): tracker rows BE-163 to BE-166.

Needs: API on http://localhost:5001 and the worker, both with Sms:Provider = Test, Keycloak with the code clients
(realm/sync_realm.py), Mailpit, local PostgreSQL. No SMS leaves this computer: the test sender puts them into Mailpit.
Run:   python backend/tests/e2e/e2e_phone.py "D:/Web Application/keycloak/.env" [account] [orders]      (each part about 1 min)
account  a new customer with a number, the same person in a second app, a new password by code, an e-mail added later, a changed number
orders   a farmer and a customer without e-mail get the SMS of an order; what the admin sees; a suspended person
"""
import html, re
from e2e_common import *

MAIL = "http://127.0.0.1:8025/api/v1"
numbers = iter(range(int(stamp[-7:]) * 10, 10**9))


def new_number():
    return f"019{next(numbers) % 10**8:08d}"


def inbox(number):
    """Texts of the SMS to a number, oldest first."""
    to = "88" + number + "@sms.test"
    with urllib.request.urlopen(f"{MAIL}/search?query={urllib.parse.quote('to:' + to)}&limit=50") as r:
        found = sorted(json.loads(r.read())["messages"], key=lambda m: m["Created"])
    return [json.loads(urllib.request.urlopen(f"{MAIL}/message/{m['ID']}").read())["Text"].strip() for m in found]


def sms_with(number, part, seconds=60):
    return wait_for(lambda: next((t for t in inbox(number) if part in t), None), seconds)


def code_for(number, purpose="sign_in", token=None, app="customer", locale="en"):
    """Asks for a code and reads it from the SMS. The minute between two codes is skipped by dating the last one back."""
    sql(f"""update identity."PhoneCodes" set "CreatedDateTime"="CreatedDateTime" - interval '2 minutes' where "PhoneNumber"='+88{number}'""")
    before = len(inbox(number))
    body = {"phoneNumber": number, "appType": app}
    if token: call("POST", "Profile/SendNumberCode", body, token=token, locale=locale)
    else: call("POST", "Authentication/SendCode", {**body, "purpose": purpose}, locale=locale)
    texts = wait_for(lambda: (lambda t: t if len(t) > before else None)(inbox(number)), 15) or []
    if not texts: raise SystemExit(f"FAIL no SMS to {number}")
    return re.search(r"\d{6}", texts[-1])[0]


def enter(number, app, platform="web", locale="en"):
    return call("POST", "Authentication/SignInWithCode", {"phoneNumber": number, "code": code_for(number, app=app, locale=locale), "appType": app, "platform": platform}, locale=locale)


def join(number, first, app, **more):
    answer = enter(number, app)
    if answer["next"] != "new_account": raise SystemExit(f"FAIL {number} is not new: {answer['next']}")
    return call("POST", "Authentication/RegisterWithPhone", {"key": answer["key"], "firstName": first, "lastName": "Phone", "appType": app, "platform": "web", **more})


def kc(path):
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/{path}"); req.add_header("Authorization", f"Bearer {kc_admin_token()}")
    return json.loads(urllib.request.urlopen(req).read())


def account():
    print("A new customer with a phone number")
    check("the pages offer the phone number", call("GET", "Authentication/Options")["phone"])
    rahima = new_number()
    s = join(rahima, "Rahima", "customer")
    C, who = s["accessToken"], s["loginInfo"]["userId"]
    me = call("GET", "Profile/Me", token=C)
    check("signed in without e-mail and password", me["email"] == "" and me["phoneVerified"] and me["phoneNumber"] == "+88" + rahima, me["phoneNumber"])
    user = kc(f"users/{who}")
    check("Keycloak has no e-mail and no password of her", not user.get("email") and kc(f"users/{who}/credentials") == [], user["username"][:8] + "…")
    s = call("POST", "Authentication/RefreshToken", {"refreshToken": s["refreshToken"], "appType": "customer"})
    check("the session is renewed", s["accessToken"] and call("GET", "Profile/Me", token=s["accessToken"])["id"] == who)
    check("7 days in a browser", abs(s["refreshExpiresIn"] - 7 * 86400) < 3600, s["refreshExpiresIn"])
    phone_app = enter(rahima, "customer", "android")
    check("signed in again, 30 days in the installed app", phone_app["next"] == "signed_in" and abs(phone_app["session"]["refreshExpiresIn"] - 30 * 86400) < 3600)

    print("The way without a password is closed for everybody else")
    def token_of(client, secret, username):
        data = urllib.parse.urlencode({"grant_type": "password", "client_id": client, "client_secret": secret, "username": username}).encode()
        try:
            with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r: return r.status
        except urllib.error.HTTPError as e: return e.code
    check("not with the usual client", token_of("organic-option-api", env["ORGANIC_API_CLIENT_SECRET"], user["username"]) in (400, 401))
    check("not with a guessed secret", token_of("organic-option-code", "guessed", user["username"]) in (400, 401))
    call("POST", "Authentication/SignInWithCode", {"phoneNumber": rahima, "code": "000000", "appType": "customer"}, expect=400)
    step("a used code and a wrong code are refused")
    call("POST", "Authentication/SendCode", {"phoneNumber": rahima, "purpose": "sign_in", "appType": "admin"}, expect=422)
    step("the admin app takes no phone number")

    print("The same person sells as well")
    answer = enter(rahima, "farmer")
    check("asked whether to open the farmer app", answer["next"] == "new_app" and answer["firstName"] == "Rahima")
    farmer = call("POST", "Authentication/RegisterWithPhone", {"key": answer["key"], "appType": "farmer"})
    check("one account, two roles", farmer["loginInfo"]["userId"] == who and {"customer", "farmer"} <= set(farmer["loginInfo"]["roles"]), farmer["loginInfo"]["roles"])

    print("A password by code")
    code = code_for(rahima, "reset_password")
    call("POST", "Authentication/ResetPasswordWithCode", {"phoneNumber": rahima, "code": code, "newPassword": "Test1234pass"})
    check("number and password sign in", call("POST", "Authentication/Login", {"userName": rahima, "password": "Test1234pass", "appType": "customer"})["loginInfo"]["userId"] == who)
    call("POST", "Authentication/RefreshToken", {"refreshToken": s["refreshToken"], "appType": "customer"}, expect=(400, 401, 403))
    step("the sessions from before are over")
    stranger = new_number()
    sent = call("POST", "Authentication/SendCode", {"phoneNumber": stranger, "purpose": "reset_password", "appType": "customer"})
    time.sleep(2)
    check("a number without an account: same answer, no SMS", sent["resendAfterSeconds"] == 60 and inbox(stranger) == [])

    print("An e-mail added later")
    C = enter(rahima, "customer")["session"]["accessToken"]
    email = f"rahima.{stamp}@test.organicoption.local"
    call("POST", "Profile/SetEmail", {"email": email, "appType": "customer"}, token=C)
    check("Keycloak does not know it before it is confirmed", not kc(f"users/{who}").get("email"))
    def mail_link():
        with urllib.request.urlopen(f"{MAIL}/search?query={urllib.parse.quote('to:' + email)}") as r: found = json.loads(r.read())["messages"]
        if not found: return None
        m = re.search(r'/auth/verify-email\?token=([^"&]+)"', html.unescape(json.loads(urllib.request.urlopen(f"{MAIL}/message/{found[0]['ID']}").read())["HTML"]))
        return urllib.parse.unquote(m[1]) if m else None
    call("POST", "Authentication/VerifyEmail", {"token": wait_for(mail_link, 45)})
    check("confirmed in both places", kc(f"users/{who}")["email"] == email and call("GET", "Profile/Me", token=C)["emailVerified"])
    check("e-mail and password sign in as well", call("POST", "Authentication/Login", {"userName": email, "password": "Test1234pass", "appType": "customer"})["loginInfo"]["userId"] == who)

    print("A new number")
    second = new_number()
    call("POST", "Profile/ConfirmNumber", {"phoneNumber": second, "code": code_for(second, token=C)}, token=C)
    check("signs in with the new number", enter(second, "customer")["session"]["loginInfo"]["userId"] == who)
    karim = join(rahima, "Karim", "customer")
    check("the old number is free for somebody else", karim["loginInfo"]["userId"] != who)
    code = code_for(second, token=karim["accessToken"])
    call("POST", "Profile/ConfirmNumber", {"phoneNumber": second, "code": code}, token=karim["accessToken"], expect=409)
    step("a number with an account cannot be taken over")



def order_messages():
    print("SMS of an order")
    rahima = new_number()
    karim = join(rahima, "Karim", "customer")
    C2 = karim["accessToken"]
    def farm(first):
        number = new_number()
        F = join(number, first, "farmer")["accessToken"]
        call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555555", "farmName": first, "farmingExperienceYears": 2}, token=F)
        call("POST", "FarmerShop/Save", {"name": f"{first} {stamp}", "description": "Live test shop", "contactPhone": number,
                                         "address": {"district": "Dhaka", "area": "Test area", "addressLine": "Road 1"}, "latitude": 23.7465, "longitude": 90.3760}, token=F)
        owner = call("GET", "Profile/Me", token=F)["id"]
        profile = sql(f"""select "Id" from shop."FarmerProfiles" where "UserId"='{owner}'""")
        call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": profile, "decision": "approved"}, token=A)
        sign_agreement(F, "farmer")
        return number, F
    farm_number, F = farm("PhoneFarm")
    category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
    goods = product(F, category, "Phone spinach", price=1200)
    order = place(C2, goods, address(C2, 23.7500, 90.3800))
    text = sms_with(farm_number, "new order")
    check("the farmer hears of the new order", text and order["orderNo"] in text and "Tk 2,400" in text, text)
    call("POST", f"FarmerOrder/Accept/{shop_order(F, order['orderId'])['shopOrderId']}", token=F)
    text = sms_with(rahima, "is confirmed")
    check("the customer hears that it is confirmed", text and order["orderNo"] in text and "on delivery" in text, text)
    call("POST", "Profile/SaveNotificationSettings", {"mutedGroups": [], "smsChoice": "never"}, token=C2)
    order = place(C2, goods, call("GET", "Profile/Addresses", token=C2)[0]["id"])
    call("POST", f"FarmerOrder/Accept/{shop_order(F, order['orderId'])['shopOrderId']}", token=F)
    check("the farmer's second SMS", sms_with(farm_number, order["orderNo"]))
    time.sleep(25)
    check("who wants no SMS gets none", not [t for t in inbox(rahima) if order["orderNo"] in t])

    print("What the admin sees")
    month = call("GET", "AdminSms/Summary", token=A)
    check("this month's SMS and their cost", month["isTest"] and month["parts"] > 0 and month["cost"] > 0, f"{month['parts']} SMS, {month['cost']} taka")
    rows = call("POST", "AdminSms/List", {"searchValue": farm_number, "pageSize": 20}, token=A)["items"]
    check("the list has the SMS of the farmer", {"code", "new_order"} == {r["kind"] for r in rows} and all(r["status"] == "sent" for r in rows), len(rows))
    check("a code is never in the list", not re.search(r"\d{6} is", " ".join(r["text"] for r in rows)) and "••••••" in next(r["text"] for r in rows if r["kind"] == "code"))
    found = call("POST", "AdminUser/GetAll", {"searchValue": farm_number, "pageSize": 5}, token=A)["items"]
    check("the admin finds a person by the number", len(found) == 1 and found[0]["fullName"].startswith("PhoneFarm"))
    call("POST", f"AdminUser/SendPasswordReset/{found[0]['id']}", token=A, expect=400)
    step("no reset mail for somebody without an e-mail")
    call("POST", "AdminUser/SetStatus", {"userId": karim["loginInfo"]["userId"], "status": "suspended", "reason": "Test"}, token=A)
    code = code_for(rahima)
    call("POST", "Authentication/SignInWithCode", {"phoneNumber": rahima, "code": code, "appType": "customer"}, expect=403)
    step("a suspended person does not get in")
    bangla = new_number()
    code_for(bangla, locale="bn")
    check("the SMS is in Bangla for the Bangla app", "কোড" in inbox(bangla)[-1], inbox(bangla)[-1])


A = admin_login()
parts = sys.argv[2:] or ["account", "orders"]
if "account" in parts: account()
if "orders" in parts: order_messages()
print(f"PASSED {len(results)} checks   stamp {stamp}")
