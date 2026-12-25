"""Live check of reports, CSV / PDF files (BR-84) and the product import (BR-85).
Needs API + worker and at least one delivered order of a test farmer (run e2e_flow.py once before).
Run: python backend/tests/e2e/e2e_reports.py "D:/Web Application/keycloak/.env" [folder for the PDF files]
"""
import csv, datetime, io, re
from e2e_common import *
from e2e_common import sys as _sys

OUT = _sys.argv[2] if len(_sys.argv) > 2 else None
DHAKA = datetime.timezone(datetime.timedelta(hours=6))
today = datetime.datetime.now(DHAKA).date()
PERIOD = {"from": (today - datetime.timedelta(days=60)).isoformat(), "to": today.isoformat()}


def login(email, app): return call("POST", "Authentication/Login", {"userName": email, "password": "Test1234pass", "appType": app})["accessToken"]
def report(app, kind, token, expect=200, locale=None, **more): return call("POST", f"{app}Report/Get", {"report": kind, **PERIOD, **more}, token=token, expect=expect, locale=locale)
def number(v): return float(v or 0)


def download(app, kind, form, token, locale="en", **more):
    req = urllib.request.Request(f"{API}/{app}Report/{form}", data=json.dumps({"report": kind, **PERIOD, **more}).encode(), method="POST")
    for k, v in (("Content-Type", "application/json"), ("Authorization", f"Bearer {token}"), ("X-Locale", locale)): req.add_header(k, v)
    with urllib.request.urlopen(req, timeout=60) as r: return r.read(), r.headers.get("Content-Disposition") or "", r.headers.get("Content-Type")


def upload(path, content, token, name="products.csv", expect=200, locale="en", **options):
    b = uuid.uuid4().hex
    raw = f'--{b}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: text/csv\r\n\r\n'.encode() + content + f"\r\n--{b}--\r\n".encode()
    query = urllib.parse.urlencode({k: str(v).lower() for k, v in options.items()})
    return call("POST", f"{path}?{query}", raw=raw, token=token, expect=expect, locale=locale, content_type=f"multipart/form-data; boundary={b}")


print("== 1. accounts of the last delivered test order")
row = sql("""select o."Id", s."Id", s."ShopId", f."Email", c."Email", r."Email", sh."OwnerUserId" from sales."Orders" o
  join sales."ShopOrders" s on s."OrderId"=o."Id" join shop."Shops" sh on sh."Id"=s."ShopId" join identity."UserProfiles" f on f."Id"=sh."OwnerUserId"
  join identity."UserProfiles" c on c."Id"=o."CustomerId" join delivery."Deliveries" d on d."OrderId"=o."Id" and d."Status"='delivered'
  join delivery."RiderProfiles" rp on rp."Id"=d."RiderId" join identity."UserProfiles" r on r."Id"=rp."UserId"
  where o."Status"='delivered' and f."Email" like '%@test.organicoption.local' and c."Email" like '%@test.organicoption.local' and r."Email" like '%@test.organicoption.local'
  order by o."DeliveredAt" desc limit 1""")
if not row: raise SystemExit("FAIL no delivered test order: run e2e_flow.py first")
order, shop_order, shop, farmer, customer, rider, owner = row.split("|")
F, C, R, A = login(farmer, "farmer"), login(customer, "customer"), login(rider, "rider"), admin_login()
step("signed in", farmer.split("@")[0])

print("== 2. farmer: the numbers match the database")
r = report("Farmer", "orders", F)
goods, earns, count = sql(f"""select coalesce(sum(case when s."Status"<>'cancelled' then s."Subtotal"-s."DiscountTotal" end),0), coalesce(sum(case when s."Status"='delivered' then s."FarmerEarning" end),0), count(*)
  from sales."ShopOrders" s where s."ShopId"='{shop}'""").split("|")
check("orders: rows, goods and earnings", (len(r["rows"]), number(r["totals"][5]), number(r["totals"][7])) == (int(count), float(goods), float(earns)), r["totals"])
check("title, shop and period on it", r["title"] == "Orders" and r["owner"] and r["from"][:10] == PERIOD["from"] and [c["type"] for c in r["columns"]][1] == "date_time", r["owner"])
s = report("Farmer", "sales", F)
check("sales by day add up to the same earnings", number(s["totals"][4]) == float(earns), s["totals"])
p = report("Farmer", "product_sales", F)
check("sales by product add up to the goods sold", abs(number(p["totals"][-1]) - number(s["totals"][2])) < 0.01, p["rows"][0])
w = report("Farmer", "wallet", F)
balance = sql(f"""select "Balance" from finance."Wallets" where "OwnerUserId"='{owner}' and "OwnerType"='farmer'""")
check("wallet: opening + in - out = closing = balance now", abs(number(w["facts"][0]["value"]) + number(w["totals"][3]) - number(w["totals"][4]) - number(w["facts"][1]["value"])) < 0.01
      and float(w["facts"][1]["value"]) == float(balance), [f["value"] for f in w["facts"]])
bn = report("Farmer", "orders", F, locale="bn")
check("Bangla titles and labels", bn["title"] == "অর্ডার" and bn["columns"][-1]["label"] == "আপনার আয়" and bn["rows"][0][6] == r["rows"][0][6], bn["rows"][-1][4])
for kind in ("withdrawals", "products", "stock_movements", "complaints"): step(kind, len(report("Farmer", kind, F)["rows"]))
slip = report("Farmer", "order_slip", F, orderId=order)
check("slip of one order", slip.get("from") is None and slip["rows"] and any(f["value"].startswith("OO-") for f in slip["facts"]), [f["value"] for f in slip["facts"]][:3])
mine = report("Customer", "order_slip", C, orderId=order)
reach = next(f["value"] for f in mine["facts"] if f["label"] == "Deliver to")
check("the shop's slip has the area, not the customer's phone", any(f["label"] == "Area" and f["value"] for f in slip["facts"]) and not any(reach.split(", ")[-1] in (f["value"] or "") for f in slip["facts"]), reach.split(", ")[-1][:3] + "…")

print("== 3. customer, rider, admin")
for app, token, kinds in (("Customer", C, ("orders", "purchases", "wallet")), ("Rider", R, ("deliveries", "wallet", "withdrawals", "cash_deposits")),
                          ("Admin", A, ("orders", "sales", "shop_sales", "product_sales", "products", "rider_earnings", "payments", "withdrawals", "cash_deposits", "complaints"))):
    sizes = {k: len(report(app, k, token)["rows"]) for k in kinds}
    step(f"{app.lower()} reports", sizes)
ds, ss = report("Admin", "sales", A), report("Admin", "shop_sales", A)
check("admin: by day = by shop", abs(number(ds["totals"][2]) - number(ss["totals"][2])) < 0.01 and abs(number(ds["totals"][4]) - number(ss["totals"][3])) < 0.01, ds["totals"])
earned = sql("""select coalesce(sum("Amount"),0) from finance."WalletTransactions" t join finance."Wallets" w on w."Id"=t."WalletId" where w."OwnerType"='platform' and t."Type"='commission'""")
step("platform earns by the report / posted as commission", (ds["totals"][7], earned))
one = report("Admin", "orders", A, shopId=shop)
check("admin: only one shop", len(one["rows"]) == int(count), one["owner"])
k = report("Admin", "complaints", A)
posted = sql(f"""select coalesce(sum("Amount") filter (where w."OwnerType"='customer' and t."Type"='refund'),0), coalesce(sum("Amount") filter (where w."OwnerType"='platform' and t."Type"='fine'),0)
  from finance."WalletTransactions" t join finance."Wallets" w on w."Id"=t."WalletId" join sales."OrderComplaints" c on c."Id"=t."ReferenceId" and t."ReferenceType"='OrderComplaint'
  where c."CreatedDateTime" >= '{PERIOD["from"]} 00:00+06'""").split("|")
check("complaints: refunds and fines as posted to the wallets", not k["rows"] or [number(x) for x in k["totals"][7:9]] == [float(x) for x in posted], k["totals"])
shops = {x[2] for x in k["rows"]}
mine = report("Farmer", "complaints", F)
check("complaints: the shop column only for the admin, no customer", len(k["columns"]) == 10 and len(mine["columns"]) == 9 and not any(c["label"] in ("Shop", "Customer") for c in mine["columns"]), len(shops))
check("complaints: one shop for the admin = the farmer's report", report("Admin", "complaints", A, shopId=shop)["rows"] == mine["rows"], len(mine["rows"]))

print("== 4. limits and rights")
check("reports of other apps are refused", all(report(a, k, t, expect=422) for a, k, t in (("Farmer", "payments", F), ("Rider", "orders", R), ("Customer", "sales", C))))
report("Farmer", "orders", F, expect=422, **{"from": "2024-01-01"}); step("more than a year refused")
call("POST", "FarmerReport/Get", {"report": "orders", "from": today.isoformat(), "to": (today - datetime.timedelta(days=1)).isoformat()}, token=F, expect=422); step("last day before first day refused")
call("POST", "AdminReport/Get", {"report": "orders"}, token=F, expect=403); call("POST", "FarmerReport/Get", {"report": "orders"}, expect=401); step("other roles 403, not signed in 401")
other = sql(f"""select o."Id" from sales."Orders" o where o."CustomerId"<>(select "CustomerId" from sales."Orders" where "Id"='{order}') and not exists (select 1 from sales."ShopOrders" s where s."OrderId"=o."Id" and s."ShopId"='{shop}') limit 1""")
report("Farmer", "order_slip", F, expect=404, orderId=other); report("Customer", "order_slip", C, expect=404, orderId=other); report("Farmer", "order_slip", F, expect=422); step("slip of somebody else's order 404")

print("== 5. files")
cats = call("GET", "PublicCatalog/Categories")
food = cats[0]
odd = f'=1+1, "best" {stamp}'
odd_id = call("POST", "FarmerProduct/Upsert", {"name": odd, "categoryId": food["id"], "unit": "kg", "unitPrice": 1234.5, "stockQuantity": 3, "minOrderQuantity": 1,
                                               "expiresAt": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 5 * 86400))}, token=F)
data, name, kind = download("Farmer", "products", "Csv", F)
rows = list(csv.reader(io.StringIO(data.decode("utf-8-sig"))))
mine = next(x for x in rows if stamp in x[0])
check("CSV: BOM, file name, plain numbers", data[:3] == b"\xef\xbb\xbf" and ".csv" in name and kind.startswith("text/csv") and mine[3] == "1234.50", (name[:80], mine))
check("CSV: a name cannot become a formula", mine[0] == "'" + odd)
data, name, _ = download("Farmer", "orders", "Csv", F)
check("CSV has every row", len(list(csv.reader(io.StringIO(data.decode("utf-8-sig"))))) == int(count) + 1, name.split("filename=")[-1][:60])
for app, kind, token, locale in (("Farmer", "orders", F, "bn"), ("Farmer", "order_slip", F, "en"), ("Customer", "order_slip", C, "bn"), ("Rider", "deliveries", R, "en"), ("Admin", "orders", A, "en"),
                                 ("Admin", "sales", A, "bn"), ("Farmer", "wallet", F, "en")):
    started = time.time()
    data, name, _ = download(app, kind, "Pdf", token, locale, **({"orderId": order} if kind == "order_slip" else {}))
    pages = len(re.findall(rb"/Type\s*/Page\b", data))
    check(f"PDF {app.lower()} {kind} {locale}", data[:5] == b"%PDF-" and pages >= 1 and ".pdf" in name, f"{pages} pages, {len(data) // 1024} kB, {time.time() - started:.1f} s")
    if OUT: open(f"{OUT}/{app}-{kind}-{locale}.pdf", "wb").write(data)

print("== 6. product import")
sample = urllib.request.urlopen(urllib.request.Request(f"{API}/FarmerProduct/ImportSample", headers={"Authorization": f"Bearer {F}", "X-Locale": "bn"})).read()
r = upload("FarmerProduct/Import", sample, F, locale="bn", save=False)
check("Bangla sample file is accepted as it is", r["errors"] == 0 and r["created"] == 2 and not r["isSaved"], [x["name"] for x in r["rows"]])
cat = food["name"]
text = "\r\n".join(["Name,Category,Unit,Price,Discount %,Stock,Min order,Best before,Description",
                    f'Import tomato {stamp},{cat},kg,"1,250.50",10,20,2,{(today + datetime.timedelta(days=9)).isoformat()},"Red, ripe\nand sweet"',
                    f"Import bangla {stamp},{cat},পিস,৳৪৫,,১২,,,", f"Import wrong {stamp},No such thing,box,abc,95,-1,0,tomorrow,", f"Import tomato {stamp},{cat},kg,5,0,1,1,,"]).encode()
r = upload("FarmerProduct/Import", text, F, save=False)
check("check first: 2 new, 2 with mistakes, nothing saved", (r["created"], r["errors"], r["isSaved"]) == (2, 2, False) and sql(f"""select count(*) from catalog."Products" where "Name" like 'Import%{stamp}'""") == "0")
check("mistakes are named, with the line of the file", len(r["rows"][2]["problems"]) >= 6 and [x["line"] for x in r["rows"]] == [2, 4, 5, 6], r["rows"][2]["problems"])
check("same name twice", "line 2" in r["rows"][3]["problems"][0], r["rows"][3]["problems"])
upload("FarmerProduct/Import", text, F, expect=400, save=True); step("saving with mistakes is refused")
r = upload("FarmerProduct/Import", text, F, save=True, ignoreErrors=True)
saved = sql(f"""select "Name","UnitPrice","DiscountPercent","StockQuantity","IsAvailable","Unit","ReviewedAt" is null from catalog."Products" where "Name" like 'Import%{stamp}' order by "Name" """).split("\n")
check("only the correct lines saved, not yet on sale, waiting for the admin's check", r["isSaved"] and [x.strip() for x in saved] == [f"Import bangla {stamp}|45.00|0.00|12.000|f|item|t", f"Import tomato {stamp}|1250.50|10.00|20.000|f|kg|t"], saved)
check("stock movement written", sql(f"""select count(*) from catalog."StockMovements" m join catalog."Products" p on p."Id"=m."ProductId" where p."Name" like 'Import%{stamp}' and m."Note"='Import'""") == "2")
r = upload("FarmerProduct/Import", text, F, save=True, ignoreErrors=True)
check("again: existing products are left alone", (r["created"], r["updated"], r["skipped"]) == (0, 0, 2))
old = f"Id;Name;Price;Quantity;QuantityType;ProductTypes;ExpirationTime;Image\r\n7;Import tomato {stamp};99;5;Kg;{cat};2024-05-01 10:00:00.1234567;/Images/a.jpg".encode()
r = upload("FarmerProduct/Import", old, F, save=True, updateExisting=True, expiresInDays=3)
now = sql(f"""select "UnitPrice","StockQuantity",round(extract(epoch from "ExpiresAt"-now())/86400) from catalog."Products" where "Name"='Import tomato {stamp}'""")
check("table of the old site: semicolons, old date renewed, other columns named", r["updated"] == 1 and set(r["unusedColumns"]) == {"Id", "Image"} and now == "99.00|5.000|3", (now, r["unusedColumns"]))
data, _, _ = download("Farmer", "products", "Csv", F)
r = upload("FarmerProduct/Import", data, F, save=False, updateExisting=True)
check("our own product list can be read back", r["errors"] == 0 and r["created"] == 0 and any(x["name"] == odd for x in r["rows"]), (r["updated"], r["unusedColumns"]))
upload("FarmerProduct/Import", b"PK\x03\x04\x00\x00\xff\xfe", F, name="a.xlsx", expect=400); upload("FarmerProduct/Import", b"a,b\r\n1,2", F, expect=400); step("Excel file and unknown columns refused")
r = upload(f"AdminProduct/Import/{shop}", f"name,category,unit,price\nImport admin {stamp},{cat},kg,10".encode(), A, save=True, putOnSale=True)
check("admin imports into a shop", sql(f"""select "ShopId","IsAvailable" from catalog."Products" where "Name"='Import admin {stamp}'""") == f"{shop}|t")
upload(f"AdminProduct/Import/{shop}", sample, F, expect=403); step("a farmer cannot use the admin import")
big = ("name,category,unit,price,stock\n" + "\n".join(f"Import big {stamp} {i},{cat},kg,{i + 1},5" for i in range(1000))).encode()
started = time.time(); r = upload("FarmerProduct/Import", big, F, save=True)
check("1000 products in one go", r["created"] == 1000, f"{time.time() - started:.1f} s")
upload("FarmerProduct/Import", big + b"\nx,y,kg,1,1", F, expect=400); step("1001 products refused")
started = time.time(); data, _, _ = download("Farmer", "products", "Pdf", F, "bn")
step("PDF of the long product list", f"{len(re.findall(rb'/Type\s*/Page\b', data))} pages, {time.time() - started:.1f} s")
if OUT: open(f"{OUT}/Farmer-products-bn.pdf", "wb").write(data)
sql(f"""delete from catalog."ProductPriceHistories" where "ProductId" in (select "Id" from catalog."Products" where "Name" like 'Import big {stamp}%');
delete from catalog."StockMovements" where "ProductId" in (select "Id" from catalog."Products" where "Name" like 'Import big {stamp}%'); delete from catalog."Products" where "Name" like 'Import big {stamp}%'""")
print(f"\nPASSED {len(results)} checks")
