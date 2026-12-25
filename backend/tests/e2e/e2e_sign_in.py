"""How long a sign-in lasts and what it allows (docs/02-auth-keycloak.md): web 7 days, phone apps 30 days, admin 12 hours.

Needs: API on http://localhost:5001, Keycloak brought up to date with keycloak/realm/sync_realm.py.
Run:   python backend/tests/e2e/e2e_sign_in.py "D:/Web Application/keycloak/.env"      (about 20 s)
Makes one customer who is also staff and takes the staff role away at the end.
"""
from e2e_common import *

DAY = 86400
login = lambda app, platform=None, password="Test1234pass", expect=200: call("POST", "Authentication/Login", {
    "userName": email, "password": password, "appType": app, "platform": platform, "userAgent": "e2e"}, expect=expect)
refresh = lambda session, app, expect=200: call("POST", "Authentication/RefreshToken", {"refreshToken": session["refreshToken"], "appType": app}, expect=expect)
claims = lambda session: json.loads(base64.urlsafe_b64decode(session["accessToken"].split(".")[1] + "=="))
staff = {"admin", "support", "super-admin"}
roles_saved = lambda: int(sql(f"""select "Roles" from identity."UserProfiles" where "Email"='{email}'"""))
near = lambda value, wanted: wanted - 30 <= value <= wanted

A = admin_login()
email, _ = register("SignIn", "customer")
user = sql(f"""select "Id" from identity."UserProfiles" where "Email"='{email}'""")
login("admin", expect=403); step("a customer cannot sign in to the admin app")
call("POST", "AdminUser/SetRole", {"userId": user, "appType": "admin", "grant": True}, token=A)
try:
    web, phone, admin = login("customer", "web"), login("customer", "android"), login("admin")
    check("web: 7 days", near(web["refreshExpiresIn"], 7 * DAY), web["refreshExpiresIn"])
    check("phone app: 30 days", near(phone["refreshExpiresIn"], 30 * DAY), phone["refreshExpiresIn"])
    check("admin: 12 hours", near(admin["refreshExpiresIn"], DAY // 2), admin["refreshExpiresIn"])
    check("an app version without the platform counts as web", near(login("customer")["refreshExpiresIn"], 7 * DAY))
    login("customer", "tv", expect=422); step("another platform is refused")

    for name, session in (("web", web), ("phone", phone)):
        check(f"{name} token carries no staff role", not staff & set(claims(session)["roles"]) and "customer" in claims(session)["roles"], claims(session)["roles"])
        call("POST", "AdminUser/GetAll", {"pageSize": 1}, token=session["accessToken"], expect=403)
    step("a customer session opens nothing in the admin API")
    check("admin token carries only staff roles", set(claims(admin)["roles"]) & {"customer", "farmer", "rider", *staff} == {"admin"}, claims(admin)["roles"])
    call("POST", "AdminUser/GetAll", {"pageSize": 1}, token=admin["accessToken"]); step("the admin session opens the admin API")
    check("both roles stay in the profile after all these sign-ins", roles_saved() & 9 == 9, roles_saved())

    time.sleep(3)
    for name, session, app, longest in (("web", web, "customer", 7 * DAY), ("phone", phone, "customer", 30 * DAY), ("admin", admin, "admin", DAY // 2)):
        new = refresh(session, app)
        check(f"{name}: a refresh works and does not make the sign-in longer", new["accessToken"] != session["accessToken"] and longest - 60 < new["refreshExpiresIn"] < session["refreshExpiresIn"],
              f"{session['refreshExpiresIn']} -> {new['refreshExpiresIn']}")
    refresh(web, "admin", expect=403); step("a customer session cannot be turned into an admin one")

    call("POST", "Authentication/Logout", {"refreshToken": phone["refreshToken"]})
    refresh(phone, "customer", expect=401); refresh(web, "customer")
    step("signing out on the phone ends only the phone")
    call("POST", "Authentication/Logout", {"refreshToken": admin["refreshToken"]})
    refresh(admin, "admin", expect=401); step("signing out of admin works too")

    other, other_admin = login("customer", "ios"), login("admin")
    call("POST", "Authentication/ChangePassword", {"currentPassword": "Test1234pass", "newPassword": "Fresh5678pass"}, token=web["accessToken"])
    refresh(web, "customer"); step("after a new password this device stays signed in")
    refresh(other, "customer", expect=401); refresh(other_admin, "admin", expect=401); step("... and every other device is signed out")
    kc = lambda path: json.loads(urllib.request.urlopen(urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{user}/{path}", headers={"Authorization": f"Bearer {kc_admin_token()}"})).read())
    check("one session is left in Keycloak", len(kc("sessions")) == 1, len(kc("sessions")))

    time.sleep(1)
    admin = login("admin", password="Fresh5678pass")
    call("POST", "AdminUser/SetRole", {"userId": user, "appType": "admin", "grant": False}, token=A)
    refresh(admin, "admin", expect=403); step("a staff role that was taken away ends the admin session at the next refresh")
finally:
    call("POST", "AdminUser/SetRole", {"userId": user, "appType": "admin", "grant": False}, token=A)
print(f"\nPASSED {len(results)} checks")
