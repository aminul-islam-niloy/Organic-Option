"""A hub with its own shop (BR-107) and the shop's own name in an offer (BR-46) against the local stack.

Needs: API on http://localhost:5001 + worker, Keycloak, local PostgreSQL.
Run:   python backend/tests/e2e/e2e_hub_shop.py "D:/Web Application/keycloak/.env"
Creates two hubs, one farmer, two managers, one rider and two customers in Barishal (away from the demo shops). At the end the
hub shop is closed, the hub is switched off, open test orders are cancelled and the shift ends.
"""
from e2e_common import *

LAT, LON = 22.7010, 90.3535
bangla = lambda value: any("\u0980" <= c <= "\u09ff" for c in json.dumps(value, ensure_ascii=False))
A = admin_login()
veg = next(c["value"] for c in call("GET", "Lookup/Categories") if c["code"] == "vegetables")
body = lambda **more: {"name": f"Shop Hub {stamp}", "nameBn": f"দোকান হাব {stamp}", "contactPhone": "01700000033", "address": {"district": "Barishal", "area": "Hub area", "addressLine": "Bazar 1"},
                       "latitude": LAT, "longitude": LON, "opensAt": "07:00:00", "closesAt": "20:00:00", "isActive": True, **more}
row = lambda h: next(x for x in call("GET", "AdminHub/GetAll", token=A) if x["id"] == h)
login = lambda email: call("POST", "Authentication/Login", {"userName": email, "password": "Test1234pass", "appType": "farmer"})["accessToken"]
order_of = lambda c, o: call("GET", f"CustomerOrder/Get/{o}", token=c)
target = lambda home: {"addressId": home}


def person(first):
    """A new account and its id, found the way the admin finds it."""
    email, _ = register(first, "customer")
    return email, next(u["id"] for u in call("POST", "AdminUser/GetAll", {"searchValue": email, "pageSize": 5}, token=A)["items"] if u["email"] == email)


def send(c, name="Potatoes", quantity=3, price=50, **more):
    return call("POST", "CustomerOrderRequest/Create", {"target": target(home[c]), "lines": [{"name": name, "categoryId": veg, "unit": "kg", "quantity": quantity, "expectedUnitPrice": price}], **more}, token=c)


def offer(shop, request, price=50, expect=200, **line):
    asked = call("GET", f"FarmerOrderRequest/Get/{request}", token=shop)["items"][0]
    way = line.pop("way", None)
    return call("POST", "FarmerOrderRequest/Quote", {"requestId": request, "way": way, "lines": [{"requestItemId": asked["id"], "quantity": asked["quantity"], "unitPrice": price, **line}]}, token=shop, expect=expect)


print("== setup: one farmer, two people for the hub shop, two customers")
F, farm = approved_farmer(A, "HubShopFarm", LAT + 0.004, LON, percent=10)
(mail_m, m_id), (mail_n, n_id) = person("HubManager"), person("HubManagerTwo")
C, D = register("HubShopCustA", "customer")[1], register("HubShopCustB", "customer")[1]
home = {c: address(c, LAT + 0.02, LON + 0.01) for c in (C, D)}
hub = shop = R = None
try:
    print("== 1. deleting a hub")
    unused = call("POST", "AdminHub/Save", body(name=f"Unused Hub {stamp}"), token=A)
    check("a new hub can be deleted", row(unused)["canDelete"] is True)
    call("POST", f"AdminHub/Delete/{unused}", token=C, expect=403)
    call("POST", f"AdminHub/Delete/{unused}", token=A)
    check("it is gone", all(h["id"] != unused for h in call("GET", "AdminHub/GetAll", token=A)))
    hub = call("POST", "AdminHub/Save", body(), token=A)

    print("== 2. the hub gets its own shop")
    options = lambda: next((h for h in call("GET", f"CustomerOrderRequest/Options?latitude={LAT}&longitude={LON}")["hubs"] if h["id"] == hub), None)
    check("no list for a hub without shops", options() is None)
    owner = sql(f"""select "OwnerUserId" from shop."Shops" where "Id"='{farm}'""")
    r = call("POST", "AdminHub/OpenShop", {"hubId": hub, "managerUserId": owner}, token=A, expect=400, locale="bn"); check("a farmer with a shop cannot be the manager", bangla(r))
    shop = call("POST", "AdminHub/OpenShop", {"hubId": hub, "managerUserId": m_id}, token=A).strip('"')
    call("POST", "AdminHub/OpenShop", {"hubId": hub, "managerUserId": n_id}, token=A, expect=409); step("one shop per hub")
    own = row(hub)["ownShop"]
    check("active, hidden, with its manager", own["shopId"] == shop and own["managerUserId"] == m_id and own["status"] == "active" and own["shownToCustomers"] is False and row(hub)["shopCount"] == 0)
    M = login(mail_m)
    mine = call("GET", "FarmerShop/Get", token=M)
    check("the manager has the shop at once, with the hub's name and place", mine["name"] == f"Shop Hub {stamp}" and mine["isHubShop"] and abs(mine["latitude"] - LAT) < 1e-4)
    agreement = call("GET", "FarmerAgreement/Get", token=M)
    check("100 % for the platform, nothing to sign", agreement["isFixed"] and agreement["percent"] == 100 and not agreement["isBlocked"])
    call("POST", "AdminAgreement/SetPercent", {"party": "farmer", "ownerId": shop, "percent": 10}, token=A, expect=400); step("the percent cannot be changed")
    call("POST", f"AdminHub/Delete/{hub}", token=A, expect=400); step("a used hub cannot be deleted")

    print("== 3. hidden and shown")
    rice = product(M, veg, "Hub Rice", 50)
    near = {"latitude": LAT, "longitude": LON, "radiusKm": 5, "pageSize": 50}
    listed = lambda: [any(s["id"] == shop for s in call("POST", "PublicShop/Nearby", near)["items"]),
                      any(p["id"] == rice for p in call("POST", "PublicCatalog/SearchProducts", {"searchValue": f"Hub Rice {stamp}"})["items"])]
    check("nobody finds shop or goods", listed() == [False, False])
    call("GET", f"PublicShop/Get/{shop}", expect=404); call("GET", f"PublicCatalog/GetProduct/{rice}", expect=404)
    r = call("POST", "CustomerCart/SetItem", {"productId": rice, "quantity": 1}, token=C, expect=400, locale="bn"); check("not for the cart", bangla(r))
    call("POST", f"CustomerFavorite/Toggle/{shop}", token=C, expect=404); step("not for the favourites")
    call("POST", "AdminHub/ShowShop", {"hubId": hub, "shown": True}, token=A)
    check("shown: found like every shop", listed() == [True, True])
    check("but without reviews", call("GET", f"PublicShop/Get/{shop}")["canReview"] is False)
    call("POST", "AdminHub/ShowShop", {"hubId": hub, "shown": False}, token=A)
    check("hidden again at once", listed() == [False, False])

    print("== 4. a list for the hub")
    check("the hub can be chosen with only its own shop", options()["shopCount"] == 1)
    call("POST", "CustomerOrderRequest/Create", {"target": target(home[C]), "shopId": shop, "lines": [{"name": "Rice", "unit": "kg", "quantity": 1, "expectedUnitPrice": 50}]}, token=C, expect=400)
    request = send(C, hubId=hub).strip('"')
    card = call("GET", f"FarmerOrderRequest/Get/{request}", token=M)
    check("the manager has no way to choose", not card["canBringToHub"] and not card["canDeliverMyself"])
    r = offer(M, request, way="shop_delivers", expect=400); check("it does not deliver itself", "hub" in json.dumps(r))
    offer(M, request, name="Diamond potatoes, 1 kg bags")
    given = call("GET", f"CustomerOrderRequest/Get/{request}", token=C)["quotes"][0]
    check("the customer sees hub, own name and no page of the shop", given["hubName"] == f"Shop Hub {stamp}" and bangla(given["hubNameBn"]) and given["isHubShop"] and not given["shopShownToCustomers"]
          and given["items"][0]["name"] == "Diamond potatoes, 1 kg bags")
    order = call("POST", "CustomerOrderRequest/AcceptQuote", {"requestId": request, "quoteId": given["id"], "paymentMethod": "cash_on_delivery"}, token=C)["orderId"]
    check("the order has the shop's name for the goods", order_of(C, order)["shopOrders"][0]["items"][0]["productName"] == "Diamond potatoes, 1 kg bags")

    print("== 5. from the hub to the customer")
    R = approved_rider(A, "HubShopRider", LAT + 0.001, LON, percent=80)
    part = shop_order(M, order)["shopOrderId"]
    check("no rider is asked before it is ready", offer_of(R) is None)
    call("POST", "FarmerOrder/SetDeliveryWay", {"shopOrderId": part, "way": "rider_picks_up"}, token=M, expect=400); step("there is one way only")
    call("POST", f"FarmerOrder/MarkReady/{part}", token=M)
    check("ready = at the hub", shop_order(M, order)["atHubAt"] is not None)
    found = wait_for(lambda: offer_of(R), 75)
    check("the rider is sent to the hub", found and found["pickups"][0]["hubName"] == f"Shop Hub {stamp}")
    delivery = call("POST", f"RiderOffer/Accept/{found['offerId']}", token=R).strip('"')
    call("POST", f"RiderDelivery/CollectFromHub/{part}", token=R)
    call("POST", "RiderDelivery/Confirm", {"deliveryId": delivery, "otp": sql(f"""select "DeliveryOtp" from sales."Orders" where "Id"='{order}'""")}, token=R)
    done = order_of(C, order)
    check("delivered, and there is nothing to review", done["status"] == "delivered" and done["canReview"] is False and done["shopOrders"][0]["canReview"] is False)
    r = call("POST", "CustomerReview/Create", {"orderId": order, "shopId": shop, "rating": 5}, token=C, expect=400, locale="bn"); check("a review is refused", bangla(r))
    money = sql(f"""select w."OwnerType"||':'||t."Type"||':'||t."Amount" from finance."WalletTransactions" t join finance."Wallets" w on w."Id"=t."WalletId" where t."ReferenceId"='{part}'""").splitlines()
    check("all of it is the platform's", len(money) == 1 and money[0].startswith("platform:commission:150"), money)

    print("== 6. another name waits for the customer")
    request = send(D, name="Miniket rice", shopId=farm, orderDirectly=True).strip('"')
    check("another brand is only an offer", offer(F, request, name="Rashid Miniket")["status"] == "sent")
    check("the asked name makes the order", offer(F, request, name="miniket rice")["status"] == "accepted")

    print("== 7. another manager, closing")
    call("POST", "AdminHub/SetShopManager", {"hubId": hub, "managerUserId": n_id}, token=A)
    N = login(mail_n)
    check("the new manager has shop and goods", call("GET", "FarmerShop/Get", token=N)["id"] == shop and any(p["id"] == rice for p in call("POST", "FarmerProduct/GetAll", {"pageSize": 20}, token=N)["items"]))
    check("both were told", sql(f"""select count(*) from content."Notifications" where "UserId" in ('{m_id}','{n_id}') and "Type" in ('hub_shop_manager','hub_shop_manager_ended')""") == "3")
    call("POST", "AdminHub/Save", body(id=hub, isActive=False), token=A, expect=400); step("the hub stays on while its shop is open")
    call("POST", "AdminHub/SetShopOpen", {"hubId": hub, "isOpen": False}, token=A, expect=422); step("closing needs a reason")
    call("POST", "AdminHub/SetShopOpen", {"hubId": hub, "isOpen": False, "reason": "Test over"}, token=A)
    check("closed: no list for this hub any more", options() is None)
    call("POST", "AdminHub/SetShopOpen", {"hubId": hub, "isOpen": True}, token=A)
    check("open again", options()["shopCount"] == 1)
    print(f"\nPASSED {len(results)} checks")
finally:
    shops = "','".join(s for s in (farm, shop) if s)
    for o in sql(f"""select distinct so."OrderId" from sales."ShopOrders" so join sales."Orders" x on x."Id"=so."OrderId" where so."ShopId" in ('{shops}') and x."Status" not in ('delivered','cancelled')""").split():
        call("POST", "AdminOrder/Cancel", {"orderId": o, "reason": "Test over"}, token=A, expect=(200, 400))
    if R: call("POST", "RiderShift/End", token=R, expect=(200, 400))
    if shop: call("POST", "AdminHub/SetShopOpen", {"hubId": hub, "isOpen": False, "reason": "Test over"}, token=A, expect=(200, 400))
    if hub: call("POST", "AdminHub/Save", body(id=hub, isActive=False), token=A, expect=(200, 400))
