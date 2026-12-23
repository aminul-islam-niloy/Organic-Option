"""Live check (API + worker running): help pages + FAQ (BR-75), shop notice (BR-76), product moderation (BR-77),
farmer-aid input prices (BR-79), app config, admin shop / user status with reasons, snake_case enum query binding.

    python tests/e2e/e2e_help_moderation.py "D:/Web Application/keycloak/.env"
"""
from e2e_common import *

A = admin_login()
print("BR-75 information pages and help centre")
pages = call("GET", "PublicContent/Pages?audience=1")
check("customer pages", {p["slug"] for p in pages} >= {"terms", "privacy", "refund-policy", "about"}, [p["slug"] for p in pages])
farmer_pages = call("GET", "PublicContent/Pages?audience=2", locale="bn")
check("farmer pages in Bangla", any(p["slug"] == "terms" and p["title"] == "কৃষকদের জন্য শর্তাবলি" for p in farmer_pages), [p["title"] for p in farmer_pages])
check("refund policy only for customers", all(p["slug"] != "refund-policy" for p in farmer_pages))
rider_terms = call("GET", "PublicContent/Page?slug=terms&audience=4")
check("rider terms page", rider_terms["title"] == "Terms for riders" and "## Cash on delivery" in rider_terms["body"], rider_terms["title"])
privacy_bn = call("GET", "PublicContent/Page?slug=privacy&audience=4", locale="bn")
check("shared privacy page in Bangla", privacy_bn["title"] == "গোপনীয়তা নীতি", privacy_bn["title"])
call("GET", "PublicContent/Page?slug=no-such-page&audience=1", expect=404)
counts = {a: len(call("GET", f"PublicContent/Faq?audience={a}")) for a in (1, 2, 4)}
check("FAQ per app (own + shared)", counts[1] >= 9 and counts[2] >= 8 and counts[4] >= 7, counts)
faq_bn = call("GET", "PublicContent/Faq?audience=4", locale="bn")
check("rider FAQ in Bangla", faq_bn[0]["question"][0] not in "ABCDEFGHIJKLMNOPQRSTUVWXYZ", faq_bn[0]["question"])

slug = f"test-{stamp}"
page = {"slug": slug, "audience": 7, "titleEn": "Test page", "titleBn": "পরীক্ষার পাতা", "bodyEn": "Hello", "bodyBn": "হ্যালো",
        "isPublished": True, "sortOrder": 99}
page_id = call("POST", "AdminContent/UpsertPage", page, token=A)
check("new page visible at once (cache evicted)", any(p["slug"] == slug for p in call("GET", "PublicContent/Pages?audience=1")))
call("POST", "AdminContent/UpsertPage", page, token=A, expect=409)
call("POST", "AdminContent/UpsertPage", {**page, "slug": "Bad Slug"}, token=A, expect=(400, 422))
call("POST", f"AdminContent/DeletePage/{page_id}", token=A)
check("deleted page gone", all(p["slug"] != slug for p in call("GET", "PublicContent/Pages?audience=1")))
faq_id = call("POST", "AdminContent/UpsertFaq", {"audience": 2, "topic": "shop", "questionEn": "Test question?", "questionBn": "পরীক্ষা?",
                                                 "answerEn": "Answer", "answerBn": "উত্তর", "isPublished": True, "sortOrder": 50}, token=A)
check("farmer FAQ grew", len(call("GET", "PublicContent/Faq?audience=2")) == counts[2] + 1)
check("admin lists pages and FAQ", len(call("GET", "AdminContent/Pages", token=A)) >= 6 and len(call("GET", "AdminContent/FaqItems", token=A)) >= 21)
call("POST", f"AdminContent/DeleteFaq/{faq_id}", token=A)

print("BR-79 farmer aid input prices + app config")
price = {"type": "crop_medicine", "branch": "vegetables", "nameEn": f"Test fungicide {stamp}", "nameBn": "পরীক্ষার ছত্রাকনাশক",
         "unitEn": "100 g pack", "unitBn": "১০০ গ্রাম প্যাকেট", "minPrice": 180, "maxPrice": 220, "noteEn": "Test only", "noteBn": "শুধু পরীক্ষা",
         "source": "e2e", "effectiveDate": "2026-12-22", "isPublished": True}
price_id = call("POST", "AdminContent/UpsertInputPrice", price, token=A)
listed = call("GET", "PublicContent/InputPrices?type=crop_medicine&branch=vegetables", locale="bn")
check("input price listed in Bangla (snake_case query enum)", any(x["id"] == price_id and x["unit"] == "১০০ গ্রাম প্যাকেট" for x in listed), len(listed))
call("POST", "AdminContent/UpsertInputPrice", {**price, "minPrice": 300}, token=A, expect=(400, 422))
call("POST", f"AdminContent/DeleteInputPrice/{price_id}", token=A)
check("deleted input price gone", all(x["id"] != price_id for x in call("GET", "PublicContent/InputPrices")))
call("GET", "PublicContent/InputPrices?type=not_a_type", expect=400)
config = call("GET", "Lookup/AppConfig")
check("app config", config["productColorEnabled"] is True and config["expiryReminderHours"] == 24 and config["nearbyNotifyMeters"] == 400, config)
check("market prices accept an ISO date-time", isinstance(call("GET", "PublicContent/MarketPrices?date=2026-12-22T00:00:00.000Z"), list))
cats = call("GET", "AdminCatalog/Categories", token=A)
check("admin categories carry isReturnable", all("isReturnable" in c for c in cats) and any(c["isReturnable"] for c in cats))
options = call("GET", "Lookup/Options?names=agri_branch,agri_input_type,product_color,faq_topic", locale="bn")
check("new option sets in Bangla", {o["name"] for o in options} == {"agri_branch", "agri_input_type", "product_color", "faq_topic"},
      [o["name"] for o in options])

print("BR-76 shop notice")
F, shop_id = approved_farmer(A, "Notice", 23.7465, 90.376)
notice = "Delivery on Friday and Saturday only. Minimum 2 kg per vegetable."
call("POST", "FarmerShop/Save", {"name": f"Notice {stamp}", "description": "Live test shop", "notice": notice, "contactPhone": "01700000011",
                                 "address": {"district": "Dhaka", "area": "Test area", "addressLine": "Road 1"},
                                 "latitude": 23.7465, "longitude": 90.376}, token=F)
check("farmer sees the notice", call("GET", "FarmerShop/Get", token=F)["notice"] == notice)
public_shop = call("GET", f"PublicShop/Get/{shop_id}", expect=(200, 404))
if isinstance(public_shop, dict):
    check("customers see the notice on the shop", public_shop["notice"] == notice)
call("POST", "FarmerShop/Save", {"name": f"Notice {stamp}", "notice": "x" * 1001, "contactPhone": "01700000011",
                                 "address": {"district": "Dhaka", "area": "Test area", "addressLine": "Road 1"},
                                 "latitude": 23.7465, "longitude": 90.376}, token=F, expect=(400, 422))

print("BR-77 moderation")
category = call("GET", "Lookup/Categories")[0]["value"]
clean_id = product(F, category, "Seaweed salad")
flagged_id = product(F, category, "Fresh ganja leaves")
bn_id = call("POST", "FarmerProduct/Upsert", {"name": f"আমদানি করা নয় দেশি মধু {stamp}", "description": "খাঁটি গাঁজার চাষ নয়", "categoryId": category,
                                              "unit": "kg", "unitPrice": 900, "stockQuantity": 5, "minOrderQuantity": 1,
                                              "expiresAt": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 5 * 86400)),
                                              "color": "brown"}, token=F)
detail = call("GET", f"PublicCatalog/GetProduct/{clean_id}", expect=(200, 404))
if isinstance(detail, dict):
    check("product page shows the shop notice", detail["shopNotice"] == notice)
admin_page = call("POST", "AdminProduct/GetAll", {"shopId": shop_id, "pageSize": 50}, token=A)
by_id = {p["id"]: p for p in admin_page["items"]}
check("all new listings wait for review", all(by_id[i]["reviewedAt"] is None for i in (clean_id, flagged_id, bn_id)))
check("seaweed is not 'weed'", by_id[clean_id]["flaggedTerms"] == [], by_id[clean_id]["flaggedTerms"])
check("ganja flagged", by_id[flagged_id]["flaggedTerms"] == ["ganja"], by_id[flagged_id]["flaggedTerms"])
check("Bangla: গাঁজার flagged, আমদানি does not hit মদ", by_id[bn_id]["flaggedTerms"] == ["গাঁজা"], by_id[bn_id]["flaggedTerms"])
check("colour saved", by_id[bn_id]["color"] == "brown")
flagged_only = call("POST", "AdminProduct/GetAll", {"shopId": shop_id, "flaggedOnly": True, "pageSize": 50}, token=A)
check("flagged filter", {p["id"] for p in flagged_only["items"]} == {flagged_id, bn_id})
by_shop_name = call("POST", "AdminProduct/GetAll", {"searchValue": f"Notice {stamp}", "pageSize": 50}, token=A)
check("search by shop name", by_shop_name["totalCount"] == 3, by_shop_name["totalCount"])
counts = call("GET", f"AdminProduct/Counts?shopId={shop_id}", token=A)
check("counts", counts["all"] == 3 and counts["needsReview"] == 3 and counts["flagged"] == 2, counts)

call("POST", "AdminProduct/SetStatus", {"productId": flagged_id, "blocked": True}, token=A, expect=(400, 422))
call("POST", "AdminProduct/SetStatus", {"productId": flagged_id, "blocked": True, "reason": "Selling drugs is illegal."}, token=A)
mine = call("GET", f"FarmerProduct/Get/{flagged_id}", token=F, expect=(200, 404))
if isinstance(mine, dict):
    check("farmer sees block reason", mine["status"] == "blocked" and mine["blockReason"] == "Selling drugs is illegal.", mine["status"])
blocked_edit = call("POST", "FarmerProduct/Upsert", {"id": flagged_id, "name": "Something else", "categoryId": category, "unit": "kg",
                                                     "unitPrice": 100, "minOrderQuantity": 1,
                                                     "expiresAt": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 5 * 86400))},
                    token=F, expect=403, locale="bn")
check("farmer cannot edit a blocked product (Bangla message)", "ব্লক" in json.dumps(blocked_edit, ensure_ascii=False))
notes = call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)
check("farmer notified of the block", any(n["type"] == "product_blocked" for n in notes["items"]), [n["type"] for n in notes["items"]][:5])
call("POST", "AdminProduct/SetStatus", {"productId": flagged_id, "blocked": False}, token=A)
check("unblocked product active again", call("GET", f"AdminProduct/Get/{flagged_id}", token=A)["status"] == "active")

call("POST", "AdminProduct/Update", {"productId": clean_id, "name": f"Seaweed salad (fresh) {stamp}", "description": "Corrected title",
                                     "categoryId": category, "note": "Title corrected: please keep names short."}, token=A)
edited = call("GET", f"AdminProduct/Get/{clean_id}", token=A)
check("admin correction saved and reviewed", edited["name"].startswith("Seaweed salad (fresh)") and edited["reviewedAt"] is not None)
notes = call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)
check("farmer notified of the correction", any(n["type"] == "product_edited_by_admin" for n in notes["items"]))
marked = call("POST", "AdminProduct/MarkReviewed", {"productIds": [bn_id, clean_id]}, token=A)
check("mark reviewed (only unreviewed count)", int(marked) == 1, marked)
call("POST", "FarmerProduct/Upsert", {"id": bn_id, "name": f"দেশি মধু {stamp}", "categoryId": category, "unit": "kg", "unitPrice": 950,
                                      "minOrderQuantity": 1, "expiresAt": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(time.time() + 6 * 86400))}, token=F)
again = call("GET", f"AdminProduct/Get/{bn_id}", token=A)
check("farmer edit sends it back to the queue, flags recomputed", again["reviewedAt"] is None and again["flaggedTerms"] == [], again["flaggedTerms"])

print("Admin shop / user status with reasons")
shop_detail = call("GET", f"AdminShop/Get/{shop_id}", token=A)
check("admin shop detail", shop_detail["ownerEmail"].endswith("@test.organicoption.local") and shop_detail["notice"] == notice
      and shop_detail["latitude"] > 23, shop_detail["name"])
call("POST", "AdminShop/SetStatus", {"shopId": shop_id, "status": "suspended"}, token=A, expect=(400, 422))
call("POST", "AdminShop/SetStatus", {"shopId": shop_id, "status": "suspended", "reason": "Repeated late hand-overs."}, token=A)
call("POST", "AdminShop/SetStatus", {"shopId": shop_id, "status": "active"}, token=A)
types = [n["type"] for n in call("POST", "Notification/GetAll", {"pageSize": 20}, token=F)["items"]]
check("farmer told about suspension and reactivation", "shop_suspended_by_admin" in types and "shop_reactivated" in types, types[:6])

print(f"\nall {len(results)} checks passed")
