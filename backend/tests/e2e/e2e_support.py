"""Live test of the help desk (BR-83) and two-language posts: python tests/e2e/e2e_support.py "D:/Web Application/keycloak/.env"

Needs API + Keycloak + Mailpit. Creates a customer, a rider and a customer-service account (…@test.organicoption.local),
requests, one post (deleted again) and one feedback. About 15 s; at most one run a minute (sign-up limit).
"""
import re, html
from e2e_common import *

MAIL = "http://localhost:8025/api/v1"


def mail_to(address, subject_part):
    """Newest mail to an address whose subject has the text: (subject, html)."""
    def find():
        with urllib.request.urlopen(f"{MAIL}/search?query={urllib.parse.quote('to:' + address)}&limit=20") as r:
            for m in json.loads(r.read())["messages"]:
                if subject_part in m["Subject"]:
                    with urllib.request.urlopen(f"{MAIL}/message/{m['ID']}") as one:
                        return m["Subject"], html.unescape(json.loads(one.read())["HTML"]).replace("\r\n", "\n")
    return wait_for(find, 15) or raise_(f"no mail to {address} with '{subject_part}'")


def raise_(text): raise SystemExit("FAIL " + text)


def photo(path, token, expect=200):
    png = bytes.fromhex("89504e470d0a1a0a0000000d49484452000000010000000108060000001f15c4890000000d49444154789c6360606060000000050001a5f645400000000049454e44ae426082")
    b = uuid.uuid4().hex
    raw = (f'--{b}\r\nContent-Disposition: form-data; name="file"; filename="p.png"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f"\r\n--{b}--\r\n".encode()
    return call("POST", path, raw=raw, token=token, content_type=f"multipart/form-data; boundary={b}", expect=expect)


A = admin_login()
c_mail, C = register("HelpCustomer", "customer", "bn")
r_mail, R = register("HelpRider", "rider")

print("== 1. a customer-service account sees customer service and nothing else")
s_mail = f"helpagent.{stamp}@test.organicoption.local"
call("POST", "AdminUser/CreateAdmin", {"firstName": "Nadia", "lastName": "Agent", "email": s_mail, "supportOnly": True, "locale": "en"}, token=A)
subject, body = mail_to(s_mail, "Welcome")
check("invitation mail with a 48 h link", "customer service account" in body and "48 hours" in body, subject)
token = urllib.parse.unquote(re.search(r'reset-password\?token=([^"&]+)', body).group(1))
call("POST", "Authentication/ResetPassword", {"token": token, "newPassword": "Test1234pass"})
login = call("POST", "Authentication/Login", {"userName": s_mail, "password": "Test1234pass", "appType": "admin"})
S = login["accessToken"]
check("signs in to the admin app with the role support", login["loginInfo"]["roles"] and "support" in login["loginInfo"]["roles"], login["loginInfo"]["roles"])
paged = {"pageSize": 10}
for method, path in (("POST", "AdminUser/GetAll"), ("POST", "AdminOrder/GetAll"), ("GET", "AdminSettings/GetAll"), ("POST", "AdminContent/Blogs"), ("GET", "AdminDashboard/Summary")):
    call(method, path, paged if method == "POST" else None, token=S, expect=403)
step("users, orders, settings, content and dashboard are refused (403)")
call("POST", "AdminSupport/GetAll", paged, token=C, expect=403); call("GET", "AdminSupport/Counts", expect=401)
step("customers and guests cannot open the team's side (403 / 401)")

print("== 2. a customer writes, the team answers")
info = call("GET", "Support/Info?app=customer", token=C)
check("hours and unread answers", info["openHour"] == 9 and info["closeHour"] == 21 and info["unread"] == 0, info)
call("POST", "Support/Create", {"app": "customer", "topic": "orders", "subject": "", "message": "x"}, token=C, expect=422)
other_order = sql('select "Id" from sales."Orders" limit 1')
wrong = call("POST", "Support/Create", {"app": "customer", "topic": "orders", "subject": "Order", "message": "Hi", "orderId": other_order}, token=C, expect=400, locale="en")
check("somebody else's order cannot be attached", "does not belong" in wrong["errorMessage"], wrong["errorMessage"])
t = call("POST", "Support/Create", {"app": "customer", "topic": "delivery", "subject": "আমার অর্ডার কোথায়?", "message": "এক ঘণ্টা ধরে অপেক্ষা করছি।"}, token=C)
check("request number, no guest key", re.fullmatch(r"HC-\d{6}", t["ticketNo"]) and not t.get("accessKey"), t["ticketNo"])
note = call("POST", "Notification/GetAll", {"pageSize": 5}, token=S)["items"]
check("the agent is told", note[0]["type"] == "support_waiting" and note[0]["route"] == f"/support?ticket={t['id']}", note[0]["message"])
row = next(i for i in call("POST", "AdminSupport/GetAll", {"status": "open", "queue": "unassigned", "searchValue": t["ticketNo"]}, token=S)["items"])
check("in the queue: open, unread 1, nobody has it", row["unread"] == 1 and row["status"] == "open" and not row.get("assignedToId") and not row["isGuest"])
full = call("GET", f"AdminSupport/Get/{t['id']}", token=S)
check("opened: person, language, read", full["email"] == c_mail and full["locale"] == "bn" and full["messages"][0]["kind"] == "user")
call("POST", "AdminSupport/Answer", {"ticketId": t["id"], "message": "Rider has a flat tyre, call the shop", "isNote": True}, token=S)
call("POST", "AdminSupport/Answer", {"ticketId": t["id"], "message": "রাইডার ১০ মিনিটের মধ্যে পৌঁছাবেন।"}, token=S)
check("one unread answer", call("GET", "Support/Info?app=customer", token=C)["unread"] == 1)
mine = call("POST", "Support/Mine", {"app": "customer", "pageSize": 5}, token=C)["items"][0]
check("list: answered, last line is the answer and not the note", mine["status"] == "answered" and mine["lastMessage"].startswith("রাইডার") and mine["unread"] == 1)
seen = call("POST", "Support/Get", {"id": t["id"]}, token=C)
check("the customer never sees the team's note", [m["kind"] for m in seen["messages"]] == ["user", "support"] and seen["messages"][1]["authorName"] == "Nadia")
check("opening it is reading it", call("GET", "Support/Info?app=customer", token=C)["unread"] == 0)
n = call("POST", "Notification/GetAll", {"pageSize": 5}, token=C)["items"][0]
check("notification in Bangla with the way to the request", n["type"] == "support_answered" and n["route"] == f"/help/tickets/{t['id']}" and "উত্তর" in n["title"], n["title"])
mail_to(c_mail, "উত্তর"); step("… and by e-mail")
photo(f"Support/UploadPhoto/{t['id']}", C); photo(f"AdminSupport/UploadPhoto/{t['id']}", S)
seen = call("POST", "Support/Get", {"id": t["id"]}, token=C)
check("photos from both sides", [bool(m.get("photoUrl")) for m in seen["messages"]] == [False, False, True, True])
call("POST", "Support/Get", {"id": t["id"]}, token=R, expect=404); call("POST", "Support/Reply", {"ticketId": t["id"], "message": "x"}, token=R, expect=404); call("POST", "Support/Get", {"id": t["id"]}, expect=404)
step("other people and guests get 404")
call("POST", "Support/Resolve", {"ticketId": t["id"], "rating": 9}, token=C, expect=422)
call("POST", "Support/Resolve", {"ticketId": t["id"], "rating": 5, "ratingNote": "Fast"}, token=C)
check("solved and rated", (lambda x: x["status"] == "resolved" and x["rating"] == 5)(call("GET", f"AdminSupport/Get/{t['id']}", token=S)))
call("POST", "Support/Reply", {"ticketId": t["id"], "message": "Still not here"}, token=C)
check("writing again opens it again", call("POST", "Support/Get", {"id": t["id"]}, token=C)["status"] == "open")
call("POST", "AdminSupport/Update", {"ticketId": t["id"], "status": "closed"}, token=S)
closed = call("POST", "Support/Reply", {"ticketId": t["id"], "message": "x"}, token=C, expect=409, locale="en")
check("closed: a new request is needed", "open a new one" in closed["errorMessage"], closed["errorMessage"])

print("== 3. a guest writes and answers through the private link")
g_mail = f"guest.{stamp}@test.organicoption.local"
call("POST", "Support/Create", {"app": "customer", "topic": "other", "subject": "Hello", "message": "Hi"}, expect=422)
g = call("POST", "Support/Create", {"app": "customer", "topic": "payments", "subject": "Which cards?", "message": "Do you take\nVisa?", "name": "Guest Person", "email": g_mail}, locale="en")
subject, body = mail_to(g_mail, g["ticketNo"])
link = re.search(r'href="([^"]+)"', body).group(1)
check("mail with the private link", link.endswith(f"/help/tickets/{g['id']}?key={g['accessKey']}"), subject)
call("POST", "Support/Get", {"id": g["id"]}, expect=404); call("POST", "Support/Get", {"id": g["id"], "accessKey": "0" * 48}, expect=404); call("POST", "Support/Get", {"id": g["id"]}, token=C, expect=404)
step("without the right key: 404")
check("key is stored encrypted", g["accessKey"] not in sql(f"""select "AccessKey" from content."SupportTickets" where "Id"='{g['id']}'"""))
call("POST", "AdminSupport/Answer", {"ticketId": g["id"], "message": "Yes, Visa and Mastercard.\nAnything else?", "resolve": True}, token=S)
subject, body = mail_to(g_mail, "Which cards?")
check("answer by mail, line break kept", "Visa and Mastercard.\nAnything else?" in body, subject)
opened = call("POST", "Support/Get", {"id": g["id"], "accessKey": g["accessKey"]})
check("solved with the answer", opened["status"] == "resolved" and len(opened["messages"]) == 2)
call("POST", "Support/Reply", {"ticketId": g["id"], "message": "Thanks, also Amex?", "accessKey": g["accessKey"]})
check("the guest can write back", call("GET", f"AdminSupport/Get/{g['id']}", token=S)["status"] == "open")

print("== 4. urgent first, hand over, counts")
# Requests of earlier runs would fill the first page.
sql(f"""update content."SupportTickets" t set "Status"='closed' where "Status"='open' and "CreatedDateTime" < now() - interval '1 hour' and (t."Email" like '%@test.organicoption.local' or exists (select 1 from identity."UserProfiles" u where u."Id"=t."UserId" and u."Email" like '%@test.organicoption.local'))""")
h = call("POST", "Support/Create", {"app": "rider", "topic": "safety", "subject": "Accident", "message": "I fell with the bike"}, token=R)
queue = call("POST", "AdminSupport/GetAll", {"status": "open", "pageSize": 50}, token=S)["items"]
order = [i["id"] for i in queue]
check("safety request is high priority and before the older ones", queue[order.index(h["id"])]["priority"] == "high" and order.index(h["id"]) < order.index(g["id"]))
me = call("GET", "Profile/Me", token=A)["id"]
check("agents to choose from", {me} <= {a["id"] for a in call("GET", "AdminSupport/Agents", token=S)})
call("POST", "AdminSupport/Update", {"ticketId": h["id"], "assignToId": me, "priority": "urgent"}, token=S)
row = next(i for i in call("POST", "AdminSupport/GetAll", {"queue": "mine", "pageSize": 50}, token=A)["items"] if i["id"] == h["id"])
check("handed over, urgent", row["priority"] == "urgent" and row["assignedToName"], row["assignedToName"])
check("the new person is told", any(x["type"] == "support_assigned" for x in call("POST", "Notification/GetAll", {"pageSize": 5}, token=A)["items"]))
call("POST", "AdminSupport/Update", {"ticketId": h["id"], "assignToId": sql(f"""select "Id" from identity."UserProfiles" where "Email"='{c_mail}'""")}, token=S, expect=400)
step("a customer cannot be made the agent (400)")
counts = call("GET", "AdminSupport/Counts", token=S)
check("counts", counts["open"] >= 2 and counts["ratingCount"] >= 1 and counts["averageFirstAnswerMinutes"] is not None, counts)
answers = call("GET", "AdminSupport/Answers?app=rider&bangla=true", token=S)
check("ready answers in the person's language", len(answers) >= 6 and any("অফার" in a["question"] for a in answers), len(answers))
for i in range(9): call("POST", "Support/Create", {"app": "rider", "topic": "other", "subject": f"Q{i}", "message": "x"}, token=R)
call("POST", "Support/Create", {"app": "rider", "topic": "other", "subject": "Q10", "message": "x"}, token=R, expect=409)
step("at most 10 open requests a person (409)")

print("== 5. posts in two languages, sample content, feedback, shop search")
for app, least in (("customer", 5), ("farmer", 7), ("rider", 4)):
    en = call("POST", "PublicContent/Blogs", {"audience": app, "pageSize": 50}, locale="en")["items"]
    bn = {b["id"]: b for b in call("POST", "PublicContent/Blogs", {"audience": app, "pageSize": 50}, locale="bn")["items"]}
    check(f"{app}: sample posts in both languages", len(en) >= least and all(bn[b["id"]]["title"] != b["title"] for b in en), len(en))
post = call("GET", "PublicContent/Blog/rice-blast-early-signs", locale="bn")
check("post by its address, in Bangla, by the platform", "ব্লাস্ট" in post["content"] and post["branch"] == "crops" and post["authorName"] == "Organic Option")
call("POST", "AdminContent/UpsertBlog", {"titleEn": "Only a title", "category": "news", "status": "draft"}, token=A, expect=422)
only_bn = call("POST", "AdminContent/UpsertBlog", {"titleBn": f"শুধু বাংলা {stamp}", "summaryBn": "সারাংশ", "contentBn": "লেখা", "category": "news", "audience": "all", "status": "published",
                                                   "coverImageUrl": photo("AdminContent/UploadBlogCover", A)}, token=A)
check("a post in one language is shown to everybody", next(b for b in call("POST", "PublicContent/Blogs", {"pageSize": 50}, locale="en")["items"] if b["id"] == only_bn)["title"].startswith("শুধু"))
call("POST", f"AdminContent/DeleteBlog/{only_bn}", token=A)
f = call("POST", "Feedback/Create", {"name": "Guest", "email": g_mail, "subject": "মতামত", "message": f"Unique{stamp}", "type": "suggestion"}, locale="bn")
found = call("POST", "AdminSupport/Feedbacks", {"searchValue": f"unique{stamp}", "pageSize": 5}, token=S)
check("feedback search, open to customer service", found["totalCount"] == 1 and found["items"][0]["id"] == f)
call("POST", "AdminSupport/RespondFeedback", {"id": f, "status": "resolved", "response": "ধন্যবাদ!"}, token=S)
subject, body = mail_to(g_mail, "মতামত"); check("answer mail in Bangla", "প্রিয় Guest" in body and "ধন্যবাদ!" in body, subject)
owner = call("POST", "AdminShop/GetAll", {"searchValue": "farmer@organicoption.local", "pageSize": 5}, token=A)["items"]
check("shops are found by the owner's e-mail", any(s["name"] == "Green Valley Farm" for s in owner), [s["name"] for s in owner])
print(f"\nPASSED {len(results)} steps")
