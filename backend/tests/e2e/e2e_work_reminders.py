"""Reminders about work that waits (BR-112, BR-113) against the running worker. Nobody has to wait 20 minutes or a day: the script sets the times
of its own order and of one old test complaint back and looks at what the worker does.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_work_reminders.py "D:/Web Application/keycloak/.env"
The first part takes about two minutes (job every minute). The job of the second part runs every 10 minutes and once at the start of the
worker: start the worker again when the script says so, or wait.
"""
from e2e_common import *

LAT, LON = 22.3400, 91.1500
A = admin_login()
told = lambda kind, entity: int(sql(f"""select count(*) from content."Notifications" where "Type"='{kind}' and "ReferenceId"='{entity}'"""))
shop = None
try:
    print("== 1. a rider who accepted and does not move (BR-112)")
    veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
    F, shop = approved_farmer(A, "Remind", LAT, LON)
    R = approved_rider(A, "RemindR", LAT + 0.004, LON)
    _, C = register("RemindC", "customer")
    o = place(C, product(F, veg, "Remind Tomato", price=100, stock=20), address(C, LAT + 0.01, LON + 0.01), 2)
    oid = o["orderId"]
    call("POST", f"FarmerOrder/Accept/{shop_order(F, oid)['shopOrderId']}", token=F)
    wait_for(lambda: (offer_of(R) or {}).get("orderId") == oid, 60)
    call("POST", f"RiderOffer/Accept/{offer_of(R)['offerId']}", token=R)
    back = lambda minutes: sql(f"""update delivery."Deliveries" set "AssignedAt"=now()-interval '{minutes} minutes' where "OrderId"='{oid}'""")
    check("just accepted: nobody is reminded", told("pickup_reminder", oid) == 0)
    back(21)
    check("after 20 minutes the rider is reminded", wait_for(lambda: told("pickup_reminder", oid) == 1, 75))
    check("the admins do not hear it yet", told("rider_too_slow", oid) == 0)
    back(41)
    check("after 40 minutes the admins hear it", wait_for(lambda: told("rider_too_slow", oid) > 0, 75), f"{told('rider_too_slow', oid)} admins")
    check("the rider sees the reminder in the app", any(n["type"] == "pickup_reminder" for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=R)["items"]))

    print("== 2. work that waits longer than a day (BR-113)")
    row = sql("""select c."Id"||'|'||s."OwnerUserId" from sales."OrderComplaints" c join shop."Shops" s on s."Id"=c."ShopId"
                 where c."Status"='open' and c."ShopRemindedAt" is null and s."Name" ~ '[0-9]{5,}$' order by c."CreatedDateTime" desc limit 1""")
    if row:
        complaint, owner = row.split("|")
        sql(f"""update sales."OrderComplaints" set "CreatedDateTime"=now()-interval '25 hours' where "Id"='{complaint}'""")
    else: step("no open test complaint: run e2e_complaints.py first")
    before = int(sql("""select count(*) from content."Notifications" where "Type"='work_waiting'"""))
    sql("""update content."Notifications" set "CreatedDateTime"="CreatedDateTime"-interval '25 hours' where "Type"='work_waiting' and "CreatedDateTime">now()-interval '24 hours'""")
    print("  .. start the worker again now, or wait up to 10 minutes", flush=True)
    new = lambda: int(sql("""select count(*) from content."Notifications" where "Type"='work_waiting'""")) - before
    check("the admins get one message about everything that waits", wait_for(lambda: new() > 0, 640, 3), f"{new()} admins")
    print("     ", sql("""select "Title"||': '||"Message" from content."Notifications" where "Type"='work_waiting' order by "CreatedDateTime" desc limit 1"""))
    if row: check("the shop is reminded of the complaint it has not answered", wait_for(lambda: told("complaint_to_answer", complaint) == 1, 20))
finally:
    if shop: call("POST", "AdminShop/SetStatus", {"shopId": shop, "status": "suspended", "reason": "Test shop"}, token=A)
print("PASSED")
