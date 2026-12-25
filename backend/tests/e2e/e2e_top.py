"""BR-108 against the local stack: what the best shops and riders get, the card "what is missing", the admin's lists, the working time.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_top.py "D:/Web Application/keycloak/.env"
Creates one farmer, one rider and one customer in Netrokona (away from the demo shops). The daily job runs once per day of
Bangladesh in the worker (from 8 in the morning), so this script writes the days of the reward itself; TopTests.cs checks the job.
To see the job live: leave the numbers of the script in place and start the worker again. Settings are put back at the end.
"""
from datetime import datetime, timedelta, timezone
from e2e_common import *

LAT, LON = 24.8703, 90.7279
A = admin_login()
veg = next(c for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")["value"]
KEYS = ("Top.Enabled", "Top.Days", "Top.ShopOrders", "Top.ShopMinRating", "Top.ShopCommissionOff", "Top.RiderDeliveries", "Top.RiderMinAccepted", "Top.RiderExtraOrders",
        "Top.RiderExtraHours", "Rider.MaxHoursPerDay", "Dispatch.BatchMaxOrders")
before = dict(row.split("|", 1) for row in sql(f"""select "Key", "Value" from config."PlatformSettings" where "Key" in ('{"','".join(KEYS)}')""").splitlines())
today = datetime.now(timezone(timedelta(hours=6))).date()
settings = lambda **values: call("POST", "AdminSettings/Update", {"values": {k.replace("_", "."): str(v) for k, v in values.items()}}, token=A)
shop_card = lambda: call("GET", "FarmerShop/Get", token=F)["top"]
rider_card = lambda: call("GET", "RiderProfile/Get", token=R)["top"]
shift = {"vehicleType": "motorcycle", "bagType": "large", "hasColdBox": False, "latitude": LAT, "longitude": LON}


def top_days(table, row_id, since, until):
    day = lambda d: f"'{d}'" if d else "null"
    sql(f"""update {table} set "TopSince"={day(since)}, "TopUntil"={day(until)} where "Id"='{row_id}'""")


def delivered():
    """One order from the cart to the door."""
    o = place(C, onion, home, 2)
    part = shop_order(F, o["orderId"])["shopOrderId"]
    call("POST", f"FarmerOrder/Accept/{part}", token=F)
    offer = wait_for(lambda: offer_of(R), 75)
    check("the rider gets the offer", offer and offer["orderNo"] == o["orderNo"])
    delivery = call("POST", f"RiderOffer/Accept/{offer['offerId']}", token=R)
    call("POST", f"FarmerOrder/Release/{part}", token=F)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": code_of(delivery)}, token=R)
    return sql(f"""select "CommissionPercent"||'|'||"FarmerEarning" from sales."ShopOrders" where "Id"='{part}'""").split("|")


print("== setup: one shop with 10 % commission, one rider, one customer")
check("the settings are there", set(before) == set(KEYS), before)
F, shop = approved_farmer(A, "TopFarm", LAT, LON, percent=10)
R = approved_rider(A, "TopRider", LAT + 0.001, LON, percent=80)
C = register("TopCust", "customer")[1]
home, onion = address(C, LAT + 0.018, LON), product(F, veg, "Top Onion", 100)
rider = call("GET", "RiderProfile/Get", token=R)["id"]
try:
    settings(Top_Enabled="true", Top_ShopCommissionOff=2, Rider_MaxHoursPerDay=0, Top_RiderExtraHours=2, Top_RiderExtraOrders=1, Dispatch_BatchMaxOrders=3)
    print("== 1. a new shop and a new rider see what is missing")
    card = shop_card()
    check("the shop's card", not card["isTop"] and card["orders"] == 0 and card["ordersNeeded"] == int(before["Top.ShopOrders"]) and card["agreedPercent"] == card["commissionPercent"] == 10, card)
    card = rider_card()
    check("the rider's card", not card["isTop"] and card["deliveries"] == 0 and card["acceptedPercent"] is None and card["maxOrders"] == 3 and card["maxHoursPerDay"] is None, card)
    check("customers do not see it", call("GET", f"PublicShop/Get/{shop}", token=C)["top"] is None)

    print("== 2. an order before and one with the reward")
    percent, earning = delivered()
    check("10 % of ৳200", float(percent) == 10 and float(earning) == 180, earning)
    top_days('shop."Shops"', shop, today, today + timedelta(days=7))
    top_days('delivery."RiderProfiles"', rider, today, today + timedelta(days=7))
    percent, earning = delivered()
    check("2 points less", float(percent) == 8 and float(earning) == 184, earning)
    card = shop_card()
    check("the card counts both orders", card["isTop"] and card["orders"] == 2 and card["commissionPercent"] == 8 and card["until"] == str(today + timedelta(days=7)), card)
    agreement = call("GET", "FarmerAgreement/Get", token=F)
    check("the agreement stays at 10 % and signed", agreement["percent"] == 10 and agreement["state"] == "signed")
    card = rider_card()
    check("the rider may carry one more", card["isTop"] and card["maxOrders"] == 4 and card["deliveries"] == 2 and card["acceptedPercent"] == 100 and card["givenUp"] == 0, card)

    print("== 3. the admin's lists")
    row = next(s for s in call("POST", "AdminTop/Shops", {"searchValue": f"TopFarm {stamp}"}, token=A)["items"] if s["shopId"] == shop)
    check("the shop with its numbers", row["isTop"] and row["orders"] == 2 and row["fines"] == 0, row)
    row = next(r for r in call("POST", "AdminTop/Riders", {"pageSize": 100}, token=A)["items"] if r["riderId"] == rider)
    check("the rider with the numbers", row["isTop"] and row["deliveries"] == row["accepted"] == 2 and row["refused"] == 0, row)
    call("POST", "AdminTop/Shops", {}, token=F, expect=403)

    print("== 4. the working time of a day")
    settings(Rider_MaxHoursPerDay=1)
    midnight = datetime(today.year, today.month, today.day, tzinfo=timezone(timedelta(hours=6)))
    worked = min(timedelta(hours=1, minutes=5), datetime.now(timezone.utc) - midnight)  # shortly after midnight there is not enough of the day yet
    count = int(timedelta(hours=1, minutes=5) / worked) + 1
    for _ in range(count):
        sql(f"""insert into delivery."RiderShifts" ("Id","RiderId","StartedAt","EndedAt","VehicleType","BagType","HasColdBox")
                select '{uuid.uuid4()}',"RiderId",'{midnight.isoformat()}','{(midnight + worked).isoformat()}',"VehicleType","BagType","HasColdBox" from delivery."RiderShifts" where "RiderId"='{rider}' limit 1""")
    top_days('delivery."RiderProfiles"', rider, None, None)
    now = call("GET", "RiderShift/Current", token=R)
    check("online, but no new offers", now["maxHoursPerDay"] == 1 and now["workedMinutesToday"] >= 60 and not now["canReceiveOffers"] and now["onlineAgainAt"], now)
    step("why", now["blockedReason"])
    call("POST", "RiderShift/End", token=R)
    step("going online is refused", call("POST", "RiderShift/Start", shift, token=R, expect=400, locale="bn"))
    if count == 2:  # a top rider has three hours, and only a little more than two are used
        top_days('delivery."RiderProfiles"', rider, today, today)
        call("POST", "RiderShift/Start", shift, token=R)
        step("a top rider works two hours more", rider_card()["maxHoursPerDay"])
    print(f"\nPASSED {len(results)} checks   stamp {stamp}")
finally:
    call("POST", "AdminSettings/Update", {"values": before}, token=A)
    top_days('shop."Shops"', shop, None, None)
    top_days('delivery."RiderProfiles"', rider, None, None)
    for row in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId"='{shop}' and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": row, "reason": "Test over"}, token=A, expect=(200, 400))
    call("POST", "RiderShift/End", token=R, expect=(200, 400))
    call("POST", "AdminShop/SetStatus", {"shopId": shop, "status": "suspended", "reason": "Test shop"}, token=A)
