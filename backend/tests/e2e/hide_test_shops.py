"""Suspends the shops that the test scripts left behind, so that customers do not see them. Nothing is deleted.

Run after the other scripts:  python backend/tests/e2e/hide_test_shops.py "D:/Web Application/keycloak/.env"
Only shops whose owner has an address @test.organicoption.local (or signed up with a phone number, e2e_phone.py) and whose name ends
with the long number of a test run; demo shops (also those
of seed_district_shops.py, which have such owners) and login accounts are not touched.
Undo: set the shop to active in the admin app.
"""
from e2e_common import *

TEST_OWNER = """(u."Email" like '%@test.organicoption.local' or u."PhoneVerifiedAt" is not null and s."Name" like 'PhoneFarm %')"""
A = admin_login()
shops = sql(f"""select s."Id"||'|'||s."Name" from shop."Shops" s join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
               where s."Status"='active' and not s."IsDeleted" and {TEST_OWNER} and s."Name" ~ '[0-9]{{5,}}$' order by s."CreatedDateTime" """)
for shop_id, name in (line.split("|", 1) for line in shops.splitlines() if line):
    call("POST", "AdminShop/SetStatus", {"shopId": shop_id, "status": "suspended", "reason": "Test shop"}, token=A)
    print("suspended", name)
print(len([l for l in shops.splitlines() if l]), "test shops suspended")

# Goods on their way back that nobody of a finished test will confirm: they would wait on the admin dashboard for ever.
open_returns = sql(f"""select g."Id" from delivery."GoodsReturns" g join shop."Shops" s on s."Id"=g."ShopId" join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
                      where g."ClosedAt" is null and {TEST_OWNER} and s."Name" ~ '[0-9]{{5,}}$'""").split()
closed = [i for i in open_returns if call("POST", "AdminGoodsReturn/Confirm", {"id": i, "canBeSold": True, "note": "Test over"}, token=A, expect=(200, 400, 409)) in (True, "true")]
print(len(closed), "of", len(open_returns), "open returns closed")
