"""Accounts, live: e-mail links, passwords, applying for the farmer / rider app, closing an account, admin work on users.

Tracker rows BE-023, BE-024, BE-028, BE-029, BE-085. Needs: API on http://localhost:5001, Keycloak, Mailpit, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_accounts.py "D:/Web Application/keycloak/.env" [section ...]
Sections (default: all, about 4 min because of the sign-in limit; one section alone takes 5 - 20 s):
    links      e-mail confirmation and password reset by link: works once, expired and used ones refused, en + bn
    password   change password, two resets at the same moment, reset before the address was confirmed
    apply      customer account -> farmer app and rider app, approve and reject
    close      force logout, closing an account, admin category and tag lists
    users      admin: status, roles, reset e-mail, login log, what a normal admin may not do
Checks marked "BUG" in the output do not stop the script; it ends with exit code 1 and the list of them.
Resend / forgot password are limited to 10 calls in 10 minutes for one computer; a full run makes 6 or 7, so
wait 10 minutes before a second full run.
Everything happens on fresh accounts ...@test.organicoption.local.
"""
import concurrent.futures, hashlib, html, re, sys, time
import e2e_common

# The API takes 30 calls a minute from one address on these; the script waits by itself before it is refused.
LIMITED = tuple("Authentication/" + x for x in ("Login", "Register", "RefreshToken", "VerifyEmail", "ResetPassword", "ChangePassword"))
_call, _recent = e2e_common.call, []


def pace(path):
    if path not in LIMITED: return
    now = time.time()
    _recent[:] = [t for t in _recent if now - t < 61]
    if len(_recent) >= 28:
        print(f"      (sign-in limit: waiting {61 - (now - _recent[0]):.0f} s)", flush=True)
        time.sleep(max(0, 61 - (now - _recent[0])))
    _recent.append(time.time())


def too_many():
    """Another script used up the limit just before: wait for the next minute once."""
    print("      (sign-in limit reached by other calls: waiting 61 s)", flush=True)
    time.sleep(61)
    _recent[:] = [time.time()]


def call(method, path, *args, **more):
    pace(path)
    try:
        return _call(method, path, *args, **more)
    except SystemExit as e:
        if f"{path}: 429" in str(e) and path.endswith(("ForgotPassword", "ResendVerification")):
            raise SystemExit("STOP the limit of 10 resend / forgot-password calls in 10 minutes is used up; run again later")
        if path not in LIMITED or f"{path}: 429" not in str(e): raise
    too_many()
    return _call(method, path, *args, **more)


e2e_common.call = call
from e2e_common import *  # noqa: E402  (register, admin_login ... use the paced call)

MAIL = "http://localhost:8025/api/v1"
PASSWORD = "Test1234pass"
bugs = []


# ------------------------------------------------------------------------------------------------ helpers
def ask(method, path, body=None, token=None, locale=None, again=False):
    """Like call, but gives (status, answer) whatever the status is."""
    pace(path)
    req = urllib.request.Request(f"{API}/{path}", data=json.dumps(body).encode() if body is not None else None, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", f"Bearer {token}")
    if locale: req.add_header("X-Locale", locale)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            status, text = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        status, text = e.code, e.read().decode()
    if status == 429 and path in LIMITED and not again:
        too_many()
        return ask(method, path, body, token, locale, again=True)
    return status, json.loads(text) if text and text[0] in "[{\"" else text


def message(answer):
    return (answer.get("errorMessage") or "") if isinstance(answer, dict) else str(answer or "")


def should(name, condition, value=None):
    """A check that is written down and does not stop the script."""
    if condition: step(name, value)
    else:
        bugs.append(f"{name}: {value}")
        print(f" BUG  {name}  ->  {value}")
    return bool(condition)


def refused(name, status, method, path, body=None, token=None, locale=None, says=""):
    code, answer = ask(method, path, body, token, locale)
    return should(f"{name} ({status if isinstance(status, int) else ' or '.join(map(str, status))})",
                  code in (status if isinstance(status, tuple) else (status,)) and says in message(answer), f"{code} {message(answer)[:140]}".strip())


def mails(address):
    with urllib.request.urlopen(f"{MAIL}/search?query={urllib.parse.quote('to:' + address)}&limit=50") as r:
        return json.loads(r.read())["messages"]


def mail_to(address, subject_part):
    """Newest mail to an address whose subject has the text: (subject, html)."""
    def find():
        for m in mails(address):
            if subject_part in m["Subject"]:
                with urllib.request.urlopen(f"{MAIL}/message/{m['ID']}") as one:
                    return m["Subject"], html.unescape(json.loads(one.read())["HTML"])
    found = wait_for(find, 45)  # the worker sends mails in the background
    if not found: raise SystemExit(f"FAIL no mail to {address} with '{subject_part}': {[m['Subject'] for m in mails(address)]}")
    return found


def link(body):
    """(base address of the app, page, token) of the button in a mail."""
    m = re.search(r'href="(https?://[^/"]+)/auth/([a-z-]+)\?token=([^"&]+)"', body)
    if not m: raise SystemExit("FAIL no link with a token in the mail")
    return m.group(1), m.group(2), urllib.parse.unquote(m.group(3))


def token_row(token, column):
    return sql(f"""select {column} from identity."UserActionTokens" where "TokenHash"='{hashlib.sha256(token.encode()).hexdigest()}'""")


def expire(token):
    sql(f"""update identity."UserActionTokens" set "ExpiresAt"=now() - interval '1 minute' where "TokenHash"='{hashlib.sha256(token.encode()).hexdigest()}'""")


def unexpire(token):
    sql(f"""update identity."UserActionTokens" set "ExpiresAt"=now() + interval '10 minutes' where "TokenHash"='{hashlib.sha256(token.encode()).hexdigest()}'""")


def kc(path):
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/{path}")
    req.add_header("Authorization", f"Bearer {kc_admin_token()}")
    with urllib.request.urlopen(req) as r: return json.loads(r.read())


def kc_roles(user_id):
    return {r["name"] for r in kc(f"users/{user_id}/role-mappings/realm")} & {"customer", "farmer", "rider", "admin", "super-admin", "support"}


def user(email, column='"Id"'):
    return sql(f"""select {column} from identity."UserProfiles" where "Email"='{email}'""")


def login(email, app="customer", password=PASSWORD):
    return call("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app})


def try_login(email, app="customer", password=PASSWORD, locale=None):
    return ask("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app}, locale=locale)


def try_refresh(session, app="customer"):
    return ask("POST", "Authentication/RefreshToken", {"refreshToken": session["refreshToken"], "appType": app})


def new_unconfirmed(name, locale, app="customer"):
    email = f"{name.lower()}.{stamp}@test.organicoption.local"
    r = call("POST", "Authentication/Register", {"firstName": name, "lastName": "Test", "email": email, "phoneNumber": "01711000000",
                                                 "password": PASSWORD, "appType": app, "locale": locale})
    check(f"{name}: signed up, mail sent", r["verificationEmailSent"])
    return email, r["userId"]


def device(token, app="customer"):
    device_id = str(uuid.uuid4())
    call("POST", "Device/Register", {"deviceId": device_id, "appType": app, "platform": "android", "appVersion": "1.0.0", "pushProvider": "fcm",
                                     "pushToken": f"live-test-{device_id}"}, token=token)
    return device_id


def device_gone(device_id):
    return sql(f"""select "RevokedAt" is not null and "PushToken" is null from identity."UserDevices" where "Id"='{device_id}'""") == "t"


# ------------------------------------------------------------------------------------------------ sections
def links():
    print("== links: confirm the e-mail address (BE-028, resend BE-023)")
    email, uid = new_unconfirmed("LinkBangla", "bn")
    subject, body = mail_to(email, "ইমেইল নিশ্চিত করুন")
    base, page, first = link(body)
    check("Bangla mail with a link to the customer app", "প্রিয় LinkBangla" in body and "স্বাগতম" in body and base.endswith(":4201") and page == "verify-email", subject)
    should("the hours in the Bangla mail are in Bangla digits", "৪৮ ঘণ্টা" in body, re.search(r"লিংকটি[^।]*", body).group(0))
    check("only the hash of the token is stored", token_row(first, "count(*)") == "1" and
          sql(f"""select count(*) from identity."UserActionTokens" where "TokenHash"='{first}'""") == "0")
    check("valid for 48 hours", 47.9 < float(token_row(first, 'extract(epoch from "ExpiresAt"-"CreatedDateTime")/3600')) < 48.1)
    code, answer = try_login(email, locale="bn")
    should("sign in before the address is confirmed is refused (401), in Bangla", code == 401 and "ইমেইল নিশ্চিত" in message(answer), f"{code} {message(answer)}")
    call("POST", "Authentication/ResendVerification", {"email": email.upper(), "appType": "customer"})
    second = link(mail_to(email, "ইমেইল নিশ্চিত করুন")[1])[2]
    check("resend: a second mail with a new link", second != first and len(mails(email)) == 2)
    refused("the older link stopped working", 400, "POST", "Authentication/VerifyEmail", {"token": first}, locale="bn", says="মেয়াদোত্তীর্ণ")
    refused("a confirmation link cannot set a password", 400, "POST", "Authentication/ResetPassword", {"token": second, "newPassword": "Another123"})
    expire(second)
    refused("an expired link", 400, "POST", "Authentication/VerifyEmail", {"token": second}, says="has expired")
    check("... and nothing was confirmed", user(email, '"EmailVerifiedAt" is null') == "t" and not kc(f"users/{uid}")["emailVerified"])
    unexpire(second)
    call("POST", "Authentication/VerifyEmail", {"token": second})
    check("confirmed in the database and in Keycloak, token used", user(email, '"EmailVerifiedAt" is not null') == "t" and kc(f"users/{uid}")["emailVerified"]
          and token_row(second, '"UsedAt" is not null') == "t")
    refused("the same link a second time", 400, "POST", "Authentication/VerifyEmail", {"token": second})
    before = len(mails(email))
    call("POST", "Authentication/ResendVerification", {"email": email, "appType": "customer"})
    nobody = f"nobody.{stamp}@test.organicoption.local"
    call("POST", "Authentication/ForgotPassword", {"email": nobody, "appType": "customer"})
    time.sleep(1.5)
    check("already confirmed or unknown address: same answer, no mail", len(mails(email)) == before and not mails(nobody))
    old_session = login(email)
    step("signs in")

    print("== links: forgot password (BE-028, BE-023)")
    call("POST", "Authentication/ForgotPassword", {"email": email, "appType": "customer"})
    subject, body = mail_to(email, "পাসওয়ার্ড রিসেট")
    base, page, reset = link(body)
    check("Bangla mail with a link to the customer app", "প্রিয় LinkBangla" in body and base.endswith(":4201") and page == "reset-password", subject)
    check("valid for 30 minutes", 29 < float(token_row(reset, 'extract(epoch from "ExpiresAt"-"CreatedDateTime")/60')) < 31)
    refused("a weak password", 422, "POST", "Authentication/ResetPassword", {"token": reset, "newPassword": "onlyletters"}, locale="bn", says="সংখ্যা")
    expire(reset)
    refused("an expired link", 400, "POST", "Authentication/ResetPassword", {"token": reset, "newPassword": "Fresh1234pass"}, locale="bn", says="মেয়াদোত্তীর্ণ")
    unexpire(reset)
    call("POST", "Authentication/ResetPassword", {"token": reset, "newPassword": "Fresh1234pass"})
    refused("the same link a second time", 400, "POST", "Authentication/ResetPassword", {"token": reset, "newPassword": "Third1234pass"})
    should("the old password is refused (401)", try_login(email)[0] == 401)
    time.sleep(1.2)
    login(email, password="Fresh1234pass")
    step("the new password works")
    print(f"      note: a session from before the reset {'still works' if try_refresh(old_session)[0] == 200 else 'has ended'}")


def password():
    print("== password: change it (BE-023)")
    email, C = register("ChangePass", "customer")
    change = lambda current, new: {"currentPassword": current, "newPassword": new}
    refused("without signing in", 401, "POST", "Authentication/ChangePassword", change(PASSWORD, "Other1234pass"))
    refused("a wrong present password", 422, "POST", "Authentication/ChangePassword", change("Wrong1234pass", "Other1234pass"), C, "bn", "বর্তমান পাসওয়ার্ড সঠিক নয়")
    refused("the same password again", 422, "POST", "Authentication/ChangePassword", change(PASSWORD, PASSWORD), C, "bn", "আলাদা")
    refused("too short", 422, "POST", "Authentication/ChangePassword", change(PASSWORD, "Ab1"), C)
    time.sleep(1.2)
    call("POST", "Authentication/ChangePassword", change(PASSWORD, "Other1234pass"), token=C)
    should("the old password is refused (401)", try_login(email)[0] == 401)
    time.sleep(1.2)
    login(email, password="Other1234pass")
    step("changed: the new password works")

    print("== password: one link, two resets at the same moment (BE-028)")
    A = admin_login()
    call("POST", f"AdminUser/SendPasswordReset/{user(email)}", token=A)
    reset = link(mail_to(email, "Reset your")[1])[2]
    with concurrent.futures.ThreadPoolExecutor(2) as pool:
        codes = sorted(r[0] for r in pool.map(lambda p: ask("POST", "Authentication/ResetPassword", {"token": reset, "newPassword": p}), ("Left1234pass", "Right1234pass")))
    should("the token works once: one answer 200, the other 400 or 409", codes[0] == 200 and codes[1] in (400, 409), codes)

    print("== password: reset before the address was confirmed (BE-023)")
    email, uid = new_unconfirmed("ResetFirst", "en")
    subject, body = mail_to(email, "Verify your Organic Option e-mail")
    check("English confirmation mail", "Dear ResetFirst" in body and "48 hours" in body, subject)
    call("POST", "Authentication/ForgotPassword", {"email": email, "appType": "customer"})
    subject, body = mail_to(email, "Reset your Organic Option password")
    check("English reset mail", "Dear ResetFirst" in body and "30 minutes" in body, subject)
    call("POST", "Authentication/ResetPassword", {"token": link(body)[2], "newPassword": "Fresh1234pass"})
    should("the reset link proves the address: confirmed in Keycloak as in the database",
           (user(email, '"EmailVerifiedAt" is not null') == "t") == kc(f"users/{uid}")["emailVerified"],
           f"database confirmed: {user(email, chr(34) + 'EmailVerifiedAt' + chr(34) + ' is not null')}, Keycloak emailVerified: {kc(f'users/{uid}')['emailVerified']}")
    code, answer = try_login(email, password="Fresh1234pass")
    if not should("the person can sign in with the new password", code == 200, f"{code} {message(answer)}"):
        before = len(mails(email))
        call("POST", "Authentication/ResendVerification", {"email": email, "appType": "customer"})
        time.sleep(1.5)
        should("... or at least gets a new confirmation mail", len(mails(email)) > before, "no mail: the account is locked out for good")


def apply():
    print("== apply: a customer applies for the farmer app (BE-024)")
    A = admin_login()
    email, C = register("ApplyBoth", "customer", "bn")
    uid = user(email)
    code, answer = try_login(email, "farmer", locale="bn")
    should("before: the farmer app refuses the account (403), in Bangla", code == 403 and "কৃষক" in message(answer), f"{code} {message(answer)}")
    refused("without signing in", 401, "POST", "Onboarding/Apply", {"appType": "farmer"})
    refused("for the admin app", 400, "POST", "Onboarding/Apply", {"appType": "admin"}, C)
    check("... and no role was given", kc_roles(uid) == {"customer"} and user(email, '"Roles"') == "1")
    call("POST", "Onboarding/Apply", {"appType": "farmer"}, token=C)
    call("POST", "Onboarding/Apply", {"appType": "farmer"}, token=C)
    check("role in Keycloak and in the database, one waiting profile although asked twice", kc_roles(uid) == {"customer", "farmer"} and user(email, '"Roles"') == "3"
          and sql(f"""select string_agg("VerificationStatus", ',') from shop."FarmerProfiles" where "UserId"='{uid}'""") == "pending")
    session = login(email, "farmer")
    F, info = session["accessToken"], session["loginInfo"]
    check("signs in to the farmer app: waiting, no shop", info["farmerStatus"] == "pending" and not info["hasShop"] and {"customer", "farmer"} <= set(info["roles"]), info["roles"])
    call("GET", "CustomerCart/Get", token=F)
    step("the account is still a customer")
    call("POST", "FarmerProfile/Upsert", {"nationalId": "5555555555555", "farmName": "Apply farm", "farmingExperienceYears": 1}, token=F)
    shop = call("POST", "FarmerShop/Save", {"name": f"Apply Shop {stamp}", "description": "Live test shop", "contactPhone": "01700000011",
                                           "address": {"district": "Barishal", "area": "Test area", "addressLine": "Road 1"}, "latitude": 22.7010, "longitude": 90.3535}, token=F)
    queue = lambda kind, status: [i for i in call("POST", "AdminVerification/Queue", {"kind": kind, "status": status, "searchValue": email, "pageSize": 5}, token=A)["items"]]
    row = queue("farmer", "pending")[0]
    refused("customers see no shop that is not approved", 404, "GET", f"PublicShop/Get/{shop}")
    approve = {"kind": "farmer", "profileId": row["profileId"], "decision": "approved"}
    refused("a farmer cannot approve the own profile", 403, "POST", "AdminVerification/Review", approve, F)
    call("POST", "AdminVerification/Review", approve, token=A)
    check("approved: profile and shop", sql(f"""select f."VerificationStatus"||' '||s."Status" from shop."FarmerProfiles" f join shop."Shops" s on s."OwnerUserId"=f."UserId"
          where f."UserId"='{uid}'""") == "approved active")
    sign_agreement(F, "farmer")
    call("GET", f"PublicShop/Get/{shop}")
    step("the shop is open to customers after the signature")

    print("== apply: the same account applies for the rider app, rejected first")
    call("POST", "Onboarding/Apply", {"appType": "rider"}, token=C)
    check("third role, waiting rider with the phone of the account", kc_roles(uid) == {"customer", "farmer", "rider"} and sql(
        f"""select "VerificationStatus"||' '||"PhoneNumber" from delivery."RiderProfiles" where "UserId"='{uid}'""") == "pending 01711000000")
    session = login(email, "rider")
    R = session["accessToken"]
    check("signs in to the rider app: waiting; still an approved farmer", session["loginInfo"]["riderStatus"] == "pending" and session["loginInfo"]["farmerStatus"] == "approved")
    shift = {"vehicleType": "bicycle", "bagType": "large", "latitude": 22.7010, "longitude": 90.3535}
    refused("no shift before the approval", 403, "POST", "RiderShift/Start", shift, R, "bn", "অনুমোদন")
    me = {"nationalId": "6666666666666", "dateOfBirth": "1997-07-07", "phoneNumber": "01800000011", "address": {"district": "Barishal", "area": "Test area", "addressLine": "Road 2"},
          "vehicleType": "bicycle", "bagType": "large"}
    call("POST", "RiderProfile/Upsert", me, token=R)
    row = queue("rider", "pending")[0]
    refused("a rejection needs a reason", 422, "POST", "AdminVerification/Review", {"kind": "rider", "profileId": row["profileId"], "decision": "rejected"}, A)
    call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": row["profileId"], "decision": "rejected", "reason": "NID photo is not readable"}, token=A)
    mine = call("GET", "RiderProfile/Get", token=R)
    check("the rider sees rejected and why; the farmer part is untouched", mine["verificationStatus"] == "rejected" and mine["rejectionReason"] == "NID photo is not readable"
          and sql(f"""select "VerificationStatus" from shop."FarmerProfiles" where "UserId"='{uid}'""") == "approved")
    call("POST", "Onboarding/Apply", {"appType": "rider"}, token=C)
    check("applying again does not wipe the rejection", call("GET", "RiderProfile/Get", token=R)["verificationStatus"] == "rejected")
    call("POST", "RiderProfile/Upsert", me, token=R)
    check("sent again: back in the queue", queue("rider", "pending")[0]["profileId"] == row["profileId"])
    call("POST", "AdminVerification/Review", {"kind": "rider", "profileId": row["profileId"], "decision": "approved"}, token=A)
    sign_agreement(R, "rider")
    call("POST", "RiderShift/Start", shift, token=R)
    call("POST", "RiderShift/End", token=R)
    step("approved and signed: the shift starts")

    print("== apply: the other way round, and a suspended account")
    email, F2 = register("FarmerBuys", "farmer")
    call("POST", "Onboarding/Apply", {"appType": "customer"}, token=F2)
    login(email, "customer")
    step("a farmer becomes a customer too")
    call("POST", "AdminUser/SetStatus", {"userId": user(email), "status": "suspended"}, token=A)
    refused("a suspended account cannot apply", 403, "POST", "Onboarding/Apply", {"appType": "rider"}, F2, "bn", "স্থগিত")
    check("... and got no role", kc_roles(user(email)) == {"farmer", "customer"})


def close():
    print("== close: an admin signs a user out everywhere (BE-029)")
    A = admin_login()
    email, C = register("SignedOut", "customer")
    session, uid = login(email), user(email)
    phone = device(C)
    refused("a customer cannot do that", 403, "POST", f"AdminUser/ForceLogout/{uid}", token=C)
    check("before: sessions in Keycloak", len(kc(f"users/{uid}/sessions")) >= 1)
    call("POST", f"AdminUser/ForceLogout/{uid}", token=A)
    check("no session left in Keycloak, push of the phone stopped", kc(f"users/{uid}/sessions") == [] and device_gone(phone))
    should("the session cannot be renewed (401)", try_refresh(session)[0] == 401)
    login(email)
    step("signing in again is possible")
    refused("an unknown user is an error, not 'done'", 404, "POST", f"AdminUser/ForceLogout/{uuid.uuid4()}", token=A)

    print("== close: a customer closes the account")
    category = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
    F, shop_id = approved_farmer(A, "CloseFarm", 22.7010, 90.3535)
    f_mail = f"closefarm.{stamp}@test.organicoption.local"
    tomato = product(F, category, "Close Tomato", 40)
    email, C = register("CloseMe", "customer", "bn")
    uid, session, phone = user(email), None, device(C)
    refused("without signing in", 401, "POST", "Profile/Deactivate", {})
    order = place(C, tomato, address(C, 22.7050, 90.3535))
    refused("not while an order is on the way", 400, "POST", "Profile/Deactivate", {}, C, "bn", "চলমান অর্ডার")
    farmer_closed = not refused("the farmer cannot close either while a customer waits for the order", 400, "POST", "Profile/Deactivate", {}, F)
    call("POST", "CustomerOrder/Cancel", {"orderId": order["orderId"], "reason": "Changed my mind"}, token=C)
    call("POST", "AdminFinance/AdjustWallet", {"ownerUserId": uid, "ownerType": "customer", "balanceChange": 10, "reason": "Live test"}, token=A)
    refused("not with money in the wallet", 400, "POST", "Profile/Deactivate", {}, C, "bn", "ব্যালেন্স")
    check("... so nothing changed", user(email, '"Status"') == "active" and kc(f"users/{uid}")["enabled"])
    call("POST", "AdminFinance/AdjustWallet", {"ownerUserId": uid, "ownerType": "customer", "balanceChange": -10, "reason": "Live test"}, token=A)
    session = login(email)
    call("POST", "Profile/Deactivate", {"reason": "Moving away"}, token=C)
    check("closed: database, Keycloak, phone", user(email, '"Status"') == "deactivated" and not kc(f"users/{uid}")["enabled"] and device_gone(phone))
    should("the session cannot be renewed (401)", try_refresh(session)[0] == 401)
    should("signing in is refused", try_login(email)[0] in (401, 403))
    refused("the token that is still valid changes nothing", 403, "POST", "Profile/Update", {"firstName": "X", "lastName": "Y", "locale": "en"}, C)
    refused("the address cannot be used for a new account", 400, "POST", "Authentication/Register",
            {"firstName": "Again", "lastName": "Test", "email": email, "password": PASSWORD, "appType": "customer", "locale": "en"})
    before = len(mails(email))
    call("POST", "Authentication/ForgotPassword", {"email": email, "appType": "customer"})
    time.sleep(1.5)
    check("no reset mail for a closed account", len(mails(email)) == before)

    print("== close: a farmer closes the account")
    if not farmer_closed: call("POST", "Profile/Deactivate", {}, token=F)
    check("closed, and the shop with it", user(f_mail, '"Status"') == "deactivated" and sql(f"""select "Status" from shop."Shops" where "Id"='{shop_id}'""") == "closed")
    refused("customers do not find the shop any more", 404, "GET", f"PublicShop/Get/{shop_id}")

    print("== close: admin lists of categories and tags")
    for path in ("Categories", "Tags"): refused(f"{path.lower()}: not for farmers", 403, "GET", f"AdminCatalog/{path}", token=F)
    name, cat, tag = f"Live check {stamp}", None, None
    in_list = lambda path, id_: next((x for x in call("GET", f"AdminCatalog/{path}", token=A) if x["id"] == id_), None)
    offered = lambda path, id_: any(x["value"] == id_ for x in call("GET", f"Lookup/{path}"))
    try:
        cat = call("POST", "AdminCatalog/UpsertCategory", {"name": name, "nameBn": "লাইভ পরীক্ষা", "deliveryClass": "standard", "sortOrder": 900, "isActive": True, "isReturnable": True}, token=A)
        row = in_list("Categories", cat)
        check("new category: in the admin list and offered to the apps", row["nameBn"] == "লাইভ পরীক্ষা" and row["isReturnable"] and row["productCount"] == 0 and row["sortOrder"] == 900 and offered("Categories", cat))
        call("POST", "AdminCatalog/UpsertCategory", {"id": cat, "name": name, "nameBn": "লাইভ পরীক্ষা", "deliveryClass": "standard", "sortOrder": 900, "isActive": False}, token=A)
        check("switched off: the admin still sees it, the apps do not", in_list("Categories", cat)["isActive"] is False and not offered("Categories", cat))
        vegetables = in_list("Categories", category)
        check("number of products per category", vegetables["productCount"] == int(sql(f"""select count(*) from catalog."Products" where "CategoryId"='{category}' and not "IsDeleted" """)), vegetables["productCount"])
        tag = call("POST", "AdminCatalog/UpsertTag", {"name": name}, token=A)
        check("new tag: in the admin list and offered to the apps", in_list("Tags", tag)["isActive"] and offered("Tags", tag))
        refused("a second tag with the same name is refused in words, not with a server error", (400, 409, 422), "POST", "AdminCatalog/UpsertTag", {"name": name}, A)
        call("POST", "AdminCatalog/UpsertTag", {"id": tag, "name": name, "isActive": False}, token=A)
        check("switched off: the admin still sees it, the apps do not", in_list("Tags", tag)["isActive"] is False and not offered("Tags", tag))
        refused("a tag that does not exist", 404, "POST", "AdminCatalog/UpsertTag", {"id": str(uuid.uuid4()), "name": "x"}, A)
    finally:  # the API has no delete for these two; both were switched off through it before
        if cat: sql(f"""delete from catalog."ProductCategories" where "Id"='{cat}'""")
        sql(f"""delete from catalog."ProductTags" where "Name"='{name}'""")


def users():
    print("== users: what a normal admin may not do (BE-085, BE-029)")
    A = admin_login()
    p_mail = f"liveadmin.{stamp}@test.organicoption.local"
    p_id = call("POST", "AdminUser/CreateAdmin", {"firstName": "LiveAdmin", "lastName": "Test", "email": p_mail, "locale": "en"}, token=A)
    t_mail, T = register("LiveUser", "customer", "bn")
    t_id = user(t_mail)
    try:
        call("POST", "Authentication/ResetPassword", {"token": link(mail_to(p_mail, "Welcome")[1])[2], "newPassword": PASSWORD})
        P = login(p_mail, "admin")["accessToken"]
        role = lambda app, grant=True, who=t_id: {"userId": who, "appType": app, "grant": grant}
        refused("give the admin role", 403, "POST", "AdminUser/SetRole", role("admin"), P, says="super admin")
        refused("give the customer-service role", 403, "POST", "AdminUser/SetSupportRole", {"userId": t_id, "grant": True}, P)
        refused("make another admin", 403, "POST", "AdminUser/CreateAdmin", {"firstName": "X", "lastName": "Y", "email": f"x.{stamp}@test.organicoption.local"}, P)
        refused("read the login log", 403, "POST", "AdminUser/LoginLogs", {"pageSize": 5}, P)
        refused("suspend the own account", 400, "POST", "AdminUser/SetStatus", {"userId": p_id, "status": "suspended"}, P)
        refused("change the own roles", 400, "POST", "AdminUser/SetRole", role("customer", who=p_id), P)
        sql(f"""update identity."UserProfiles" set "Roles"="Roles" | 16 where "Id"='{t_id}'""")  # marks only this test account as super admin, only in the database
        refused("suspend a super admin", 403, "POST", "AdminUser/SetStatus", {"userId": t_id, "status": "suspended"}, P, "bn", "সুপার অ্যাডমিন")
        check("... who is still active", user(t_mail, '"Status"') == "active" and kc(f"users/{t_id}")["enabled"])
        sql(f"""update identity."UserProfiles" set "Roles"="Roles" & ~16 where "Id"='{t_id}'""")
        for path, body in (("AdminUser/GetAll", {"pageSize": 5}), ("AdminUser/SetStatus", {"userId": p_id, "status": "suspended"}), ("AdminUser/SetRole", role("farmer")), (f"AdminUser/SendPasswordReset/{t_id}", None)):
            refused(f"a customer: {path.split('/')[1]}", 403, "POST", path, body, T)

        print("== users: suspend and activate")
        session = login(t_mail)
        phone = device(T)
        call("POST", "AdminUser/SetStatus", {"userId": t_id, "status": "suspended", "reason": "Fake orders"}, token=P)
        check("suspended: database and Keycloak, sessions ended", user(t_mail, '"Status"') == "suspended" and not kc(f"users/{t_id}")["enabled"] and kc(f"users/{t_id}/sessions") == [])
        check("in the list with the filter", [u["id"] for u in call("POST", "AdminUser/GetAll", {"status": "suspended", "searchValue": t_mail, "pageSize": 5}, token=P)["items"]] == [t_id])
        subject, body = mail_to(t_mail, "অ্যাকাউন্ট স্থগিত")
        check("mail in Bangla with the reason", "Fake orders" in body, subject)
        should("the session cannot be renewed (401)", try_refresh(session)[0] == 401)
        refused("the token that is still valid changes nothing", 403, "POST", "Profile/Update", {"firstName": "X", "lastName": "Y", "locale": "bn"}, T, "bn", "স্থগিত")
        code, answer = try_login(t_mail, locale="bn")
        should("signing in says that the account is suspended (403), not 'wrong password'", code == 403 and "স্থগিত" in message(answer), f"{code} {message(answer)}")
        call("POST", "AdminUser/SetStatus", {"userId": t_id, "status": "active"}, token=P)
        account = kc(f"users/{t_id}")
        check("active again; name, e-mail and language in Keycloak are untouched", user(t_mail, '"Status"') == "active" and account["enabled"] and account["email"] == t_mail
              and account["attributes"]["locale"] == ["bn"] and account["firstName"] == "LiveUser")
        time.sleep(1.2)
        T = login(t_mail)["accessToken"]
        check("signs in and finds the message", call("POST", "Notification/GetAll", {"pageSize": 3}, token=T)["items"][0]["type"] == "account_reactivated")
        refused("an unknown user", 404, "POST", "AdminUser/SetStatus", {"userId": str(uuid.uuid4()), "status": "suspended"}, P)

        print("== users: roles")
        call("POST", "AdminUser/SetRole", role("farmer"), token=P)
        check("farmer given: Keycloak, database, waiting profile", kc_roles(t_id) == {"customer", "farmer"} and user(t_mail, '"Roles"') == "3"
              and sql(f"""select "VerificationStatus" from shop."FarmerProfiles" where "UserId"='{t_id}'""") == "pending")
        login(t_mail, "farmer")
        step("signs in to the farmer app")
        call("POST", f"AdminUser/SendPasswordReset/{t_id}", token=P)
        subject, body = mail_to(t_mail, "পাসওয়ার্ড রিসেট")
        base, page, reset = link(body)
        check("reset mail from the admin: Bangla, link to the farmer app", base.endswith(":4202") and page == "reset-password", subject)
        call("POST", "AdminUser/SetRole", role("farmer", False), token=P)
        code, _ = try_login(t_mail, "farmer")
        check("farmer taken away: the farmer app refuses, still a customer", code == 403 and kc_roles(t_id) == {"customer"} and user(t_mail, '"Roles"') == "1")
        call("POST", "Authentication/ResetPassword", {"token": reset, "newPassword": "Fresh1234pass"})
        login(t_mail, password="Fresh1234pass")
        step("the password of the reset mail works")
        call("POST", "AdminUser/SetRole", role("admin"), token=A)
        login(t_mail, "admin", "Fresh1234pass")
        step("a super admin makes an admin, who signs in to the admin app")
        call("POST", "AdminUser/SetRole", role("admin", False), token=A)
        check("... and takes it back", try_login(t_mail, "admin", "Fresh1234pass")[0] == 403 and kc_roles(t_id) == {"customer"})
        refused("role of an unknown user", 404, "POST", "AdminUser/SetRole", role("farmer", who=str(uuid.uuid4())), P)
        refused("reset mail for an unknown user", 404, "POST", f"AdminUser/SendPasswordReset/{uuid.uuid4()}", token=P)

        print("== users: login log")
        logs = lambda **more: call("POST", "AdminUser/LoginLogs", {"userId": t_id, "pageSize": 50, **more}, token=A)
        all_ = logs()
        apps = [i["appType"] for i in all_["items"]]
        check("every sign-in of the person with app, address and device; refused ones are not in it", sorted(apps) == ["admin", "customer", "customer", "customer", "customer", "farmer"]
              and all(i["email"] == t_mail and i["ipAddress"] and "urllib" in i["userAgent"] for i in all_["items"]), apps)
        times = [i["loggedInAt"] for i in all_["items"]]
        check("newest first", times == sorted(times, reverse=True))
        hour = lambda h: time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + h * 3600))
        check("filters: app and time", logs(appType="farmer")["totalCount"] == 1 and logs(**{"from": hour(-1), "to": hour(1)})["totalCount"] == len(apps)
              and logs(**{"from": hour(1)})["totalCount"] == 0 and logs(to=hour(-1))["totalCount"] == 0)
    finally:
        sql(f"""update identity."UserProfiles" set "Roles"="Roles" & ~16 where "Id"='{t_id}'""")
        # no spare admin stays behind, also when a check stopped the script half way
        call("POST", "AdminUser/SetRole", {"userId": t_id, "appType": "admin", "grant": False}, token=A)
        call("POST", "AdminUser/SetStatus", {"userId": p_id, "status": "deactivated"}, token=A)


SECTIONS = {f.__name__: f for f in (links, password, apply, close, users)}
wanted = sys.argv[2:] or list(SECTIONS)
if unknown := [w for w in wanted if w not in SECTIONS]: raise SystemExit(f"unknown section {unknown}; there are {list(SECTIONS)}")
for one in wanted: SECTIONS[one]()
print(f"\nPASSED {len(results)} checks" + (f", {len(bugs)} BUGS:" if bugs else ""))
for b in bugs: print("  -", b)
sys.exit(1 if bugs else 0)
