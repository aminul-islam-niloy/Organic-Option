"""Suspends the shops that the test scripts left behind, so that customers do not see them. Nothing is deleted.

Run after the other scripts:  python backend/tests/e2e/hide_test_shops.py "D:/Web Application/keycloak/.env"
Only shops whose owner has an address @test.organicoption.local; demo and login accounts are not touched.
Undo: set the shop to active in the admin app.
"""
from e2e_common import *

A = admin_login()
shops = sql("""select s."Id"||'|'||s."Name" from shop."Shops" s join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
               where s."Status"='active' and not s."IsDeleted" and u."Email" like '%@test.organicoption.local' order by s."CreatedDateTime" """)
for shop_id, name in (line.split("|", 1) for line in shops.splitlines() if line):
    call("POST", "AdminShop/SetStatus", {"shopId": shop_id, "status": "suspended", "reason": "Test shop"}, token=A)
    print("suspended", name)
print(len([l for l in shops.splitlines() if l]), "test shops suspended")
