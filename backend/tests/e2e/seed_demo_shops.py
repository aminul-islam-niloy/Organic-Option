"""Creates 14 demo shops with real photos, so the customer app looks like a running market: ten shops in five areas of
Dhaka (two each in Dhanmondi, Mohammadpur, Gulshan, Mirpur and Uttara) and four farther away (15-41 km) for the
distance filter and the map. Together they have products in every category.

Safe to run again: shops and products are found by account and name, a photo that is already stored is not sent a second
time, and every run renews the best-before dates and the stock. Run it again when products have gone off: the few
"expiring soon" offers last only two days, the rest at least two weeks.

Needs: API on http://localhost:5001, Keycloak (D:\\Web Application\\keycloak) with realm organic-option, object storage
       on :8333, Python with Pillow.
Run:   python backend/tests/e2e/seed_demo_shops.py "D:/Web Application/keycloak/.env"
       ... --fetch-photos      only download the photos (the first time a few minutes, later nothing to do)

Photos: demo_photos.json lists every file with its author, licence (only CC0 / public domain) and source page. The
pictures themselves are not in the repository; they are kept in .photo-cache/ (git-ignored). A product text must fit its
photo: no variety or breed that the source does not name. Mustard oil has no photo, because no free one was found.
Accounts: shop01@organicoption.local ... shop14@organicoption.local, password DEV_PASSWORD.
Distances are from Dhanmondi 27 (23.7465, 90.3860), the position the UI checks use.
"""
import collections, hashlib, http.client, io, json, os, sys, time, urllib.request, urllib.error, urllib.parse, uuid
from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageOps, ImageStat
from e2e_common import sign_agreement
sys.stdout.reconfigure(encoding="utf-8")

API = "http://localhost:5001/api"
KC = "http://localhost:8180"
REALM = "organic-option"
DEV_PASSWORD = "Organic1234"
HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, ".photo-cache")
USER_AGENT = "demo-photo-fetch/1.0"
MAX_PIXELS, MAX_BYTES = 1600, 700_000  # the API writes the picture again in a higher quality; so it stays below 1 MB there too
env = dict(l.split("=", 1) for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if "=" in l and not l.startswith("#"))


def product(name, category, unit, price, discount, stock, days, photos, en, bn, harvested=None, new_customer=False, was=None):
    """`days` until the best-before date, `harvested` = hours since the harvest (fresh goods only), `was` = the name in
    earlier versions of this list: the product is renamed instead of created a second time."""
    return dict(name=name, category=category, unit=unit, price=price, discount=discount, stock=stock, days=days, photos=photos,
                text=f"{en}\n\n{bn}", harvested=harvested, campaigns="new_customer" if new_customer else "none", was=was)


def shop(name, text, district, area, line, lat, lon, is_open, cover, logo, products):
    return dict(name=name, text=text, district=district, area=area, line=line, lat=lat, lon=lon, open=is_open, cover=cover, logo=logo,
                products=products)


# The position in this list is the account number: the first shop belongs to shop01@organicoption.local. Add new shops at the end.
SHOPS = [
    shop("Dhanmondi Lake Organics", "Leafy greens and kitchen vegetables, picked early in the morning. ভোরে তোলা শাক ও রান্নার সবজি।",
         "Dhaka", "Dhanmondi", "Road 8A, near the lake", 23.7482, 90.3832, True, "cover-vegetables.jpg", ("DL", "#2e7d32"), [
        product("Red Amaranth (Lal Shak)", "vegetables", "kg", 50, 0, 60, 14, ["red-amaranth-1.jpg"],
                "Red and green leaves tied in small bundles, with the roots on. Wash well and fry lightly with garlic.",
                "শিকড়সহ ছোট আঁটি বাঁধা লাল-সবুজ শাক। ভালো করে ধুয়ে রসুন দিয়ে হালকা ভেজে নিন।", harvested=8),
        product("Spinach", "vegetables", "kg", 45, 5, 40, 1.9, ["spinach-1.jpg", "spinach-2.jpg"],
                "Young palong shak with soft stems, good for soup, dal and bhaji. Keep it cool and use it soon.",
                "নরম ডাঁটার কচি পালং শাক। স্যুপ, ডাল বা ভাজির জন্য ভালো। ঠান্ডা জায়গায় রাখুন, তাড়াতাড়ি রান্না করুন।", harvested=8),
        product("Green Chilli", "vegetables", "kg", 120, 0, 50, 14, ["green-chilli-1.jpg"],
                "Fresh and hot green chillies from Manikganj. Remove the stems and they keep longer in the fridge.",
                "মানিকগঞ্জের টাটকা ঝাল কাঁচা মরিচ। বোঁটা ছাড়িয়ে ফ্রিজে রাখলে বেশি দিন ভালো থাকে।", harvested=14),
        product("Bitter Gourd (Korola)", "vegetables", "kg", 80, 0, 45, 14, ["bitter-gourd-1.jpg", "bitter-gourd-2.jpg"],
                "Firm green korola with a mild bitter taste. Good for bhaji and shukto.",
                "শক্ত, সবুজ করলা, তেতো কম। ভাজি ও শুক্তোর জন্য ভালো।", harvested=14, new_customer=True),
        product("Eggplant (Begun)", "vegetables", "kg", 65, 10, 55, 14, ["eggplant-1.jpg", "eggplant-2.jpg"],
                "Shiny purple begun, some with light stripes, for begun bhaja, bhorta or curry.",
                "চকচকে বেগুনি বেগুন, কোনোটিতে হালকা ডোরা। ভাজা, ভর্তা বা তরকারির জন্য।", harvested=14),
    ]),
    shop("Gulshan Fresh Fish", "River fish and prawns straight from the morning auction. ভোরের আড়ত থেকে আনা নদীর মাছ ও চিংড়ি।",
         "Dhaka", "Gulshan", "Gulshan 1, DCC Market", 23.7806, 90.4165, True, "cover-fish.jpg", ("GF", "#00838f"), [
        product("Rui Fish", "fish", "kg", 380, 0, 50, 14, ["rui-1.jpg", "rui-2.jpg"],
                "Whole rui of 1.5 to 2.5 kg, kept on ice. We clean and cut it free of charge.",
                "দেড় থেকে আড়াই কেজির আস্ত রুই, বরফে রাখা। বিনা খরচে কেটে পরিষ্কার করে দিই।", harvested=10),
        product("Pangas", "fish", "kg", 190, 5, 60, 1.9, ["pangas-1.jpg"],
                "Fresh pangas with soft, fatty meat, good for a thick curry.",
                "নরম, তেলযুক্ত টাটকা পাঙাশ, ঘন ঝোলের জন্য ভালো।", harvested=10),
        product("Pangas Fillet", "fish", "kg", 420, 0, 30, 14, ["pangas-fillet-1.jpg"],
                "Frozen pangas (basa) fillets without bones and skin. Let them thaw in the fridge, then fry them or make fish fingers.",
                "কাঁটা ও চামড়া ছাড়া হিমায়িত পাঙাশের (বাসা) ফিলে। ফ্রিজে রেখে বরফ গলিয়ে ভাজুন বা ফিশ ফিঙ্গার বানান।", harvested=10),
        product("Prawns (Bagda Chingri)", "fish", "kg", 950, 8, 30, 14, ["prawns-1.jpg"],
                "Large bagda prawns from Khulna with head and shell, about 25 to 30 pieces in one kilo.",
                "খুলনার বড় বাগদা চিংড়ি, মাথা ও খোসাসহ, এক কেজিতে ২৫ থেকে ৩০টি।", harvested=10, new_customer=True),
    ]),
    shop("Lalmatia Fruit Corner", "Seasonal fruit from Rajshahi, Dinajpur and Barishal. রাজশাহী, দিনাজপুর ও বরিশালের মৌসুমি ফল।",
         "Dhaka", "Mohammadpur", "Block D, Lalmatia", 23.7568, 90.3705, True, "cover-fruit.jpg", ("LF", "#ef6c00"), [
        product("Ripe Mango", "fruits", "kg", 140, 10, 70, 14, ["mango-1.jpg", "mango-2.jpg"],
                "Sweet yellow mangoes, ripened without chemicals. Keep the green ones at room temperature for a few days.",
                "মিষ্টি পাকা হলুদ আম, কোনো রাসায়নিক ছাড়া পাকানো। সবুজ আমগুলো কয়েক দিন ঘরে রেখে দিন।", harvested=20, new_customer=True,
                was="Mango (Himsagar)"),
        product("Lychee", "fruits", "dozen", 90, 0, 60, 14, ["lychee-1.jpg", "lychee-2.jpg"],
                "Juicy lychee from Dinajpur, sold on the stem.",
                "দিনাজপুরের রসালো লিচু, ডাঁটাসহ বিক্রি হয়।", harvested=20),
        product("Guava", "fruits", "kg", 80, 0, 65, 14, ["guava-1.jpg"],
                "Crisp green guava from Barishal. Eat it fresh with a little salt and chilli.",
                "বরিশালের কচকচে সবুজ পেয়ারা। একটু লবণ-মরিচ দিয়ে টাটকা খান।", harvested=20),
        product("Ripe Banana", "fruits", "dozen", 110, 10, 50, 1.9, ["banana-1.jpg", "banana-2.jpg"],
                "Sweet yellow bananas, ready to eat today and tomorrow.",
                "মিষ্টি পাকা কলা, আজ-কালই খাওয়ার উপযোগী।", harvested=20),
        product("Papaya", "fruits", "kg", 95, 0, 40, 14, ["papaya-1.jpg", "papaya-2.jpg"],
                "Ripe orange papaya, soft and sweet. One fruit weighs about 1 to 1.5 kg.",
                "পাকা, নরম ও মিষ্টি পেঁপে। একটির ওজন ১ থেকে ১.৫ কেজি।", harvested=20),
    ]),
    shop("Dhanmondi Dairy House", "Fresh cow milk, home-made ghee and yogurt every day. প্রতিদিনের টাটকা গরুর দুধ, ঘরে তৈরি ঘি ও দই।",
         "Dhaka", "Dhanmondi", "Road 15, Satmasjid Road", 23.7441, 90.3728, True, "cover-dairy.jpg", ("DH", "#1565c0"), [
        product("Cow Milk", "dairy", "liter", 95, 0, 80, 14, ["milk-1.jpg"],
                "Full-cream milk from our own cows, not mixed with water or powder. Boil it before you drink it.",
                "নিজেদের গরুর খাঁটি দুধ, পানি বা গুঁড়া দুধ মেশানো হয় না। খাওয়ার আগে ফুটিয়ে নিন।", harvested=6, new_customer=True),
        product("Ghee", "dairy", "kg", 1350, 5, 25, 180, ["ghee-1.jpg"],
                "Slow-cooked from fresh cream, golden when it is melted, with a warm smell. Keep it in a dry place.",
                "টাটকা ননী থেকে অল্প আঁচে জ্বাল দেওয়া সুগন্ধি ঘি, গলালে সোনালি রং। শুকনো জায়গায় রাখুন।"),
        product("Yogurt (Tok Doi)", "dairy", "kg", 180, 8, 35, 1.9, ["yogurt-1.jpg"],
                "Smooth sour yogurt without sugar or colour, for borhani, raita or breakfast.",
                "চিনি ও রং ছাড়া মসৃণ টক দই। বোরহানি, রায়তা বা সকালের নাশতার জন্য।"),
        product("Fresh Cheese (Ponir)", "dairy", "kg", 750, 0, 20, 21, ["cheese-1.jpg"],
                "Soft white cheese made from whole milk and drained in a cloth. Use it in a curry or for sweets.",
                "খাঁটি দুধের নরম সাদা পনির, কাপড়ে ছেঁকে পানি ঝরানো। তরকারিতে বা মিষ্টি বানাতে ব্যবহার করুন।"),
    ]),
    shop("Mohammadpur Spice Market", "Whole and ground spices, nothing mixed in. আস্ত ও গুঁড়া মসলা, কোনো ভেজাল নেই।",
         "Dhaka", "Mohammadpur", "Town Hall Market", 23.7655, 90.3585, True, "cover-spices.jpg", ("MS", "#b71c1c"), [
        product("Turmeric Powder", "spices", "kg", 320, 0, 60, 240, ["turmeric-1.jpg", "turmeric-2.jpg"],
                "Ground from dried turmeric fingers, with a deep yellow colour and no added dye.",
                "শুকনো আস্ত হলুদ ভাঙানো গুঁড়া, গাঢ় রং, কৃত্রিম রং নেই।"),
        product("Dried Red Chilli (Shukna Morich)", "spices", "kg", 420, 5, 50, 240, ["dried-chilli-1.jpg"],
                "Whole red chillies dried in the sun, with the stems on. Quite hot: fry one or two in oil for dal, or grind them at home.",
                "রোদে শুকানো আস্ত লাল মরিচ, বোঁটাসহ। বেশ ঝাল: ডালে ফোড়নের জন্য এক-দুটি তেলে ভাজুন, বা ঘরে গুঁড়া করে নিন।",
                was="Red Chilli Powder"),
        product("Cumin Seeds (Jeera)", "spices", "kg", 780, 0, 35, 300, ["cumin-1.jpg"],
                "Whole, clean cumin seeds. Toast them in a dry pan to bring out the smell.",
                "পরিষ্কার আস্ত জিরা। শুকনো কড়াইয়ে টেলে নিলে সুগন্ধ বাড়ে।"),
        product("Green Cardamom (Elachi)", "spices", "kg", 3200, 0, 12, 300, ["cardamom-1.jpg"],
                "Whole green pods for tea, polao and sweets, sorted by hand.",
                "চা, পোলাও ও মিষ্টির জন্য হাতে বাছাই করা আস্ত সবুজ এলাচ।"),
        product("Cinnamon Sticks (Daruchini)", "spices", "kg", 620, 10, 25, 300, ["cinnamon-1.jpg"],
                "Thick rolls of cassia cinnamon bark with a strong smell, for curry and tea. Break off a small piece.",
                "তরকারি ও চায়ের জন্য মোটা ছালের সুগন্ধি দারুচিনি। ছোট এক টুকরা ভেঙে নিলেই হয়।", new_customer=True),
    ]),
    shop("Gulshan Honey & Oil", "Sundarbans honey and cold-pressed oils. সুন্দরবনের মধু ও ঘানিভাঙা তেল।",
         "Dhaka", "Gulshan", "Gulshan 2 Circle", 23.7935, 90.4145, True, "cover-honey.jpg", ("GH", "#f9a825"), [
        product("Sundarbans Honey", "honey-oil", "kg", 900, 10, 45, 365, ["honey-1.jpg"],
                "Raw honey from the Sundarbans, only strained. It can turn thick in winter, that is normal.",
                "সুন্দরবনের কাঁচা মধু, শুধু ছেঁকে নেওয়া। শীতে জমে যেতে পারে, এটি স্বাভাবিক।", new_customer=True),
        product("Mustard Oil", "honey-oil", "liter", 280, 0, 80, 300, [],
                "Cold-pressed in a wooden ghani, with a strong taste for bhorta and pickles.",
                "কাঠের ঘানিতে ভাঙা সরিষার তেল, ঝাঁঝালো স্বাদ, ভর্তা ও আচারের জন্য সেরা।"),
        product("Coconut Oil", "honey-oil", "liter", 520, 0, 40, 300, ["coconut-oil-1.jpg", "coconut-oil-2.jpg"],
                "Pure oil from dried coconut, for cooking and for hair. It becomes solid and white below 24 °C.",
                "শুকনো নারকেলের খাঁটি তেল, রান্না ও চুলের যত্নে। ২৪ ডিগ্রির নিচে জমে সাদা হয়ে যায়।"),
    ]),
    shop("Mirpur Poultry Farm", "Farm eggs and free-range chicken. খামারের ডিম ও ছেড়ে পালা মুরগি।",
         "Dhaka", "Mirpur", "Section 10, Block A", 23.8070, 90.3685, True, "cover-poultry.jpg", ("MP", "#6d4c41"), [
        product("Farm Eggs", "eggs-poultry", "dozen", 150, 0, 120, 21, ["eggs-1.jpg", "eggs-2.jpg"],
                "Brown hen eggs, collected every morning and checked for cracks.",
                "প্রতিদিন সকালে সংগ্রহ করা বাদামি মুরগির ডিম, ফাটা ডিম বাদ দেওয়া।", harvested=9),
        product("Free-Range Chicken", "eggs-poultry", "kg", 520, 0, 45, 14, ["chicken-1.jpg", "chicken-2.jpg"],
                "Hens that run free and eat grain. The weight is for the live bird, dressing is free.",
                "দানা খাওয়া, ছেড়ে পালা মুরগি। ওজন জীবন্ত অবস্থায়, জবাই ও পরিষ্কার বিনা খরচে।", was="Deshi Chicken"),
        product("Duck Eggs", "eggs-poultry", "dozen", 230, 5, 60, 21, ["duck-eggs-1.jpg"],
                "Large duck eggs with a rich yolk, from the haor area of Kishoreganj.",
                "কিশোরগঞ্জের হাওরের বড় হাঁসের ডিম, কুসুম ঘন।", harvested=30),
        product("Quail Eggs", "eggs-poultry", "dozen", 60, 0, 80, 21, ["quail-eggs-1.jpg"],
                "Small speckled quail eggs, a favourite with children. Boil them for four minutes.",
                "ছোট ছিটছিটে কোয়েল পাখির ডিম, শিশুদের পছন্দ। চার মিনিট সিদ্ধ করুন।", harvested=30),
    ]),
    shop("Mirpur Rice & Grain House", "Aromatic rice, lentils and flour straight from the mill. মিল থেকে সরাসরি সুগন্ধি চাল, ডাল ও ময়দা।",
         "Dhaka", "Mirpur", "Section 1, near the co-operative market", 23.7956, 90.3537, True, "cover-rice.jpg", ("MR", "#827717"), [
        product("Aromatic Rice (Polao Chal)", "crops-grains", "kg", 140, 0, 200, 240, ["rice-1.jpg"],
                "Small-grain aromatic rice for polao, khichuri and payesh. Soak it for half an hour before cooking.",
                "পোলাও, খিচুড়ি ও পায়েসের জন্য ছোট দানার সুগন্ধি চাল। রান্নার আগে আধা ঘণ্টা ভিজিয়ে রাখুন।", was="Chinigura Rice"),
        product("Red Lentils", "crops-grains", "kg", 115, 5, 180, 240, ["lentils-1.jpg"],
                "Split masoor dal, quick to cook, cleaned of stones.",
                "ভাঙা মসুর ডাল, তাড়াতাড়ি সিদ্ধ হয়, পাথরমুক্ত।", new_customer=True),
        product("Chickpeas (Kabuli Chola)", "crops-grains", "kg", 105, 0, 150, 240, ["chickpeas-1.jpg"],
                "Large, light chickpeas for chotpoti, chola bhuna and salad. Soak them overnight.",
                "চটপটি, ছোলা ভুনা ও সালাদের জন্য বড় দানার সাদা ছোলা। আগের রাতে ভিজিয়ে রাখুন।"),
        product("White Wheat Flour (Moida)", "crops-grains", "kg", 68, 0, 200, 90, ["flour-1.jpg"],
                "Fine white flour for luchi, porota and cakes. Keep the bag closed and dry.",
                "লুচি, পরোটা ও কেকের জন্য মিহি সাদা ময়দা। মুখ বন্ধ করে শুকনো জায়গায় রাখুন।"),
    ]),
    shop("Uttara Sweet Kitchen", "Dates, Bengali sweets and home-baked cakes. খেজুর, বাঙালি মিষ্টি ও ঘরে বানানো কেক।",
         "Dhaka", "Uttara", "Sector 7", 23.8740, 90.3980, True, "cover-sweets.jpg", ("US", "#ad1457"), [
        product("Medjool Dates", "dates-desserts", "kg", 1400, 5, 40, 180, ["dates-1.jpg"],
                "Large, soft Medjool dates with a caramel taste.",
                "বড়, নরম মেডজুল খেজুর, ক্যারামেলের মতো স্বাদ।"),
        product("Rasgulla (Roshogolla)", "dates-desserts", "kg", 380, 0, 30, 14, ["rasgulla-1.jpg"],
                "Soft chhana balls in light syrup, made fresh every day. One kilo has about 20 pieces.",
                "হালকা সিরায় নরম ছানার রসগোল্লা, প্রতিদিন তৈরি। এক কেজিতে প্রায় ২০টি।", new_customer=True),
        product("Chocolate Cake", "cakes", "item", 850, 0, 15, 14, ["chocolate-cake-1.jpg", "chocolate-cake-2.jpg"],
                "One-pound chocolate cake with cocoa cream and a few berries on top. Tell us the text for the cake in the order note.",
                "কোকো ক্রিমের এক পাউন্ডের চকলেট কেক, ওপরে কয়েকটি বেরি ফল। কেকে কী লেখা হবে, অর্ডারের নোটে জানান।"),
        product("Pound Cake", "cakes", "item", 320, 10, 25, 14, ["pound-cake-1.jpg"],
                "Butter loaf cake dusted with sugar for tea time, 400 g, without preservatives.",
                "বিকেলের চায়ের সঙ্গে ৪০০ গ্রামের মাখন কেক, ওপরে মিহি চিনি ছিটানো, প্রিজারভেটিভ ছাড়া।"),
    ]),
    shop("Uttara Green Fields", "Vegetables, beef and goats from our own farm in Savar. সাভারে নিজেদের খামারের সবজি, গরুর মাংস ও ছাগল।",
         "Dhaka", "Uttara", "Sector 11, Garib-e-Newaz Avenue", 23.8765, 90.3860, True, "cover-field.jpg", ("UG", "#558b2f"), [
        product("Potato", "vegetables", "kg", 35, 0, 200, 45, ["potato-1.jpg", "potato-2.jpg"],
                "Clean, firm potatoes of medium size from our own field.",
                "নিজেদের ক্ষেতের মাঝারি আকারের শক্ত, পরিষ্কার আলু।"),
        product("Cauliflower", "vegetables", "item", 45, 0, 80, 14, ["cauliflower-1.jpg", "cauliflower-2.jpg"],
                "Winter cauliflower with fresh leaves, about 700 g each.",
                "তাজা পাতাসহ শীতের ফুলকপি, প্রতিটি প্রায় ৭০০ গ্রাম।", harvested=16),
        product("Tomato", "vegetables", "kg", 70, 10, 90, 14, ["tomato-1.jpg", "tomato-2.jpg"],
                "Red, ripe tomatoes from the field, for salad and curry.",
                "ক্ষেতের পাকা লাল টমেটো, সালাদ ও তরকারির জন্য।", harvested=16, new_customer=True),
        product("Beef", "meat", "kg", 780, 0, 40, 14, ["beef-1.jpg"],
                "Halal beef from our own cattle in big pieces without bone. Tell us in the order note if you want it cut small or with bone.",
                "নিজেদের গরুর হালাল মাংস, হাড় ছাড়া বড় টুকরা। ছোট করে কাটা বা হাড়সহ চাইলে অর্ডারের নোটে লিখুন।", harvested=10),
        product("Black Goat", "cattle", "item", 14500, 0, 6, 60, ["goat-1.jpg"],
                "Healthy, vaccinated black goat, about one year old and 14 to 16 kg live weight.",
                "সুস্থ, টিকা দেওয়া কালো ছাগল, বয়স প্রায় এক বছর, জীবন্ত ওজন ১৪ থেকে ১৬ কেজি।"),
    ]),
    # ---- farther away, for the distance filter (18, 23, 28 and 41 km)
    shop("Narayanganj Meat House", "Halal beef and lamb, cut to order. হালাল গরু ও ভেড়ার মাংস, চাহিদামতো কাটা।",
         "Narayanganj", "Chashara", "Bangabandhu Road", 23.6240, 90.5000, True, "cover-cattle.jpg", ("NM", "#8e2424"), [
        product("Beef", "meat", "kg", 760, 0, 60, 14, ["beef-2.jpg"],
                "Fresh halal beef without bone; with bone if you ask.", "হাড় ছাড়া টাটকা হালাল গরুর মাংস; চাইলে হাড়সহ দিই।", harvested=10),
        product("Lamb Shoulder", "meat", "kg", 1150, 0, 40, 14, ["lamb-1.jpg"],
                "Whole lamb shoulder with the bone, for roast, rezala or curry. We cut it into pieces if you ask.",
                "হাড়সহ ভেড়ার আস্ত কাঁধের মাংস, রোস্ট, রেজালা বা ঝোলের জন্য। বললে টুকরা করে দিই।", harvested=10, was="Mutton"),
    ]),
    shop("Munshiganj Potato Growers", "Potatoes and onions from the char lands. চরের জমির আলু ও পেঁয়াজ।",
         "Munshiganj", "Sreenagar", "Bhagyakul", 23.5430, 90.3300, False, "cover-potato.jpg", ("PG", "#795548"), [
        product("Storage Potato", "vegetables", "kg", 32, 0, 300, 60, ["potato-3.jpg"],
                "Large potatoes that keep for weeks in a dark, dry place, sold from the grower's own shed.",
                "অন্ধকার ও শুকনো জায়গায় কয়েক সপ্তাহ ভালো থাকে এমন বড় আলু, চাষির নিজের গুদাম থেকে।", was="Diamond Potato"),
        product("Onion", "vegetables", "kg", 75, 0, 250, 60, ["onion-1.jpg"],
                "Dry red onions with a strong taste.", "শুকনো, ঝাঁঝালো লাল পেঁয়াজ।"),
    ]),
    shop("Gazipur Cattle Farm", "Healthy cattle and goats, delivered to your door. সুস্থ গরু ও ছাগল, আপনার বাড়িতে পৌঁছে দিই।",
         "Gazipur", "Joydebpur", "Chandana Chowrasta", 24.0000, 90.4205, True, "cover-goats.jpg", ("GC", "#4e342e"), [
        product("Black Goat", "cattle", "item", 18000, 0, 12, 60, ["goat-2.jpg"],
                "Grown black goat of 18 to 20 kg, vaccinated and checked by a vet.",
                "১৮ থেকে ২০ কেজির বড় কালো ছাগল, টিকা দেওয়া ও পশুচিকিৎসকের পরীক্ষা করা।", was="Black Bengal Goat"),
    ]),
    shop("Manikganj Mustard Farm", "Mustard oil and honey from our own fields. নিজেদের ক্ষেতের সরিষার তেল ও মধু।",
         "Manikganj", "Manikganj Sadar", "Bus stand road", 23.8620, 90.0050, True, "cover-mustard.jpg", ("MM", "#c49000"), [
        product("Mustard Flower Honey", "honey-oil", "kg", 650, 0, 70, 365, ["honey-2.jpg"],
                "Honey that our bees collect in the mustard fields, with a piece of the comb in the jar.",
                "সরিষা ক্ষেত থেকে আমাদের মৌমাছির সংগ্রহ করা মধু, বয়ামে চাকের একটি টুকরাসহ।"),
        product("Mustard Oil", "honey-oil", "liter", 260, 5, 100, 300, [],
                "Pressed on the farm from this season's seeds.", "এ মৌসুমের সরিষা থেকে খামারেই ভাঙানো তেল।"),
    ]),
]


# ------------------------------------------------------------------ API

def call(method, path, body=None, token=None, ok=(200,), raw=None, content_type="application/json"):
    """One API call; waits while the rate limit answers 429 (logins are limited) and up to 5 minutes while the API restarts."""
    for attempt in range(60):
        try:
            status, text, retry_after = send(method, path, body, token, raw, content_type)
        except OSError as e:
            # Only a refused connection is tried again: the call never arrived, so nothing can be done twice.
            if not isinstance(getattr(e, "reason", e), ConnectionRefusedError): raise SystemExit(f"FAIL {method} {path}: {e}. Run the script again.")
            if attempt == 0: print("  the API does not answer, waiting ...", flush=True)
            time.sleep(5)
            continue
        if status != 429:
            break
        time.sleep(int(retry_after or 10))
    else:
        raise SystemExit(f"FAIL {method} {path}: no answer from the API")
    if status not in ok:
        raise SystemExit(f"FAIL {method} {path}: {status} {text[:300]}")
    return status, (json.loads(text) if text and text[0] in "[{\"" else text)


def send(method, path, body, token, raw, content_type):
    data = raw if raw is not None else json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(f"{API}/{path}", data=data, method=method)
    req.add_header("Content-Type", content_type)
    if token: req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            return r.status, r.read().decode(), None
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode(), e.headers.get("Retry-After")


def upload(path, file_name, content, token):
    boundary = uuid.uuid4().hex
    kind = "image/png" if file_name.endswith(".png") else "image/jpeg"
    raw = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{file_name}"\r\nContent-Type: {kind}\r\n\r\n').encode() \
        + content + f"\r\n--{boundary}--\r\n".encode()
    return call("POST", path, token=token, raw=raw, content_type=f"multipart/form-data; boundary={boundary}")[1]


def kc_mark_verified(email):
    data = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": "backend-admin",
                                   "client_secret": env["ORGANIC_BACKEND_ADMIN_SECRET"]}).encode()
    with urllib.request.urlopen(f"{KC}/realms/{REALM}/protocol/openid-connect/token", data) as r:
        token = json.loads(r.read())["access_token"]
    headers = {"Authorization": f"Bearer {token}", "Content-Type": "application/json"}
    q = urllib.parse.urlencode({"email": email, "exact": "true"})
    with urllib.request.urlopen(urllib.request.Request(f"{KC}/admin/realms/{REALM}/users?{q}", headers=headers)) as r:
        user = json.loads(r.read())[0]
    req = urllib.request.Request(f"{KC}/admin/realms/{REALM}/users/{user['id']}", data=json.dumps({"emailVerified": True}).encode(),
                                 method="PUT", headers=headers)
    urllib.request.urlopen(req).read()


def login(email, password, app, ok=(200,)):
    return call("POST", "Authentication/Login", {"userName": email, "password": password, "appType": app}, ok=ok)


def admin_token():
    return login("superadmin@organicoption.local", env["ORGANIC_SUPERADMIN_PASSWORD"], "admin")[1]["accessToken"]


def farmer_token(n, shop_name):
    email = f"shop{n:02d}@organicoption.local"
    status, payload = login(email, DEV_PASSWORD, "farmer", ok=(200, 400, 401, 403))
    if status != 200:
        call("POST", "Authentication/Register", {"firstName": shop_name.split()[0], "lastName": "Farmer", "email": email,
                                                  "phoneNumber": f"0171200{n:04d}", "password": DEV_PASSWORD, "appType": "farmer",
                                                  "locale": "bn"}, ok=(200, 409, 400))
        kc_mark_verified(email)
        status, payload = login(email, DEV_PASSWORD, "farmer")
    return email, payload["accessToken"]


def approve(admin, email):
    _, queue = call("POST", "AdminVerification/Queue", {"kind": "farmer", "status": "pending", "searchValue": email, "pageSize": 100}, token=admin)
    item = next((i for i in queue["items"] if i["email"] == email), None)
    if item:
        call("POST", "AdminVerification/Review", {"kind": "farmer", "profileId": item["profileId"], "decision": "approved"}, token=admin)


# ------------------------------------------------------------------ photos

def download(url):
    """One request after another with a pause: Wikimedia Commons answers 429 to more than one picture in 2-3 seconds."""
    for attempt in range(6):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": USER_AGENT}), timeout=120) as r:
                content = r.read()
            time.sleep(3 if "wikimedia" in url else 1)
            return content
        except urllib.error.HTTPError as e:
            if e.code not in (429, 500, 502, 503): raise SystemExit(f"FAIL {url}: {e.code}")
            wait = e.headers.get("Retry-After") or ""
            time.sleep(min(int(wait) if wait.isdigit() else 15, 120) + 1)
        except (OSError, http.client.HTTPException):
            time.sleep(5)
    raise SystemExit(f"FAIL {url}: no answer. Run the script again, the finished photos are kept.")


PHOTOS = {p["file"]: p for p in json.load(open(os.path.join(HERE, "demo_photos.json"), encoding="utf-8"))}


def photo(file_name):
    """The photo ready for the upload: turned upright, cut when the list says so, at most MAX_PIXELS and MAX_BYTES, JPEG."""
    entry = PHOTOS[file_name]
    recipe = json.dumps([entry["download_url"], entry.get("crop"), MAX_PIXELS, MAX_BYTES])
    ready = os.path.join(CACHE, f"{file_name[:-4]}.{hashlib.sha256(recipe.encode()).hexdigest()[:8]}.jpg")
    if not os.path.exists(ready):
        print(f"  download  {file_name}", flush=True)
        with Image.open(io.BytesIO(download(entry["download_url"]))) as source:
            image = ImageOps.exif_transpose(source).convert("RGB")
        if entry.get("crop"):  # left, top, right, bottom as parts of the width and height
            left, top, right, bottom = entry["crop"]
            image = image.crop((round(left * image.width), round(top * image.height), round(right * image.width), round(bottom * image.height)))
        os.makedirs(CACHE, exist_ok=True)
        with open(ready + ".part", "wb") as f:
            f.write(small_jpeg(image))
        os.replace(ready + ".part", ready)
    with open(ready, "rb") as f:
        return f.read()


def small_jpeg(image):
    for pixels in (MAX_PIXELS, 1400, 1200, 1000):
        image.thumbnail((pixels, pixels), Image.Resampling.LANCZOS)
        for quality in (84, 78, 72):
            out = io.BytesIO()
            image.save(out, "JPEG", quality=quality, optimize=True, progressive=True)
            if out.tell() <= MAX_BYTES: return out.getvalue()
    raise SystemExit("FAIL a photo does not get small enough")


def logo(letters, colour):
    """A plain sign for the shop: two letters and two leaves, drawn here."""
    size = 512
    image = Image.new("RGB", (size, size), colour)
    draw = ImageDraw.Draw(image)
    draw.text((size / 2, size * 0.6), letters, fill="white", font=ImageFont.load_default(230), anchor="mm", stroke_width=5, stroke_fill="white")
    for left, top, side, mirrored in ((256, 52, 104, False), (176, 76, 80, True)):  # each leaf is where two quarter circles meet
        leaf, other = Image.new("L", (side, side), 0), Image.new("L", (side, side), 0)
        ImageDraw.Draw(leaf).pieslice((0, 0, 2 * side, 2 * side), 180, 270, fill=255)
        ImageDraw.Draw(other).pieslice((-side, -side, side, side), 0, 90, fill=255)
        leaf = ImageChops.multiply(leaf, other)
        image.paste("white", (left, top), ImageOps.mirror(leaf) if mirrored else leaf)
    draw.line((256, 150, 256, 196), fill="white", width=9)
    out = io.BytesIO()
    image.save(out, "PNG", optimize=True)
    return out.getvalue()


def stored(url):
    """The file in the object storage, None when it is missing or not a picture."""
    if not url: return None
    try:
        with urllib.request.urlopen(url, timeout=30) as r:
            return r.read() if r.headers.get_content_type().startswith("image/") else None
    except urllib.error.HTTPError:
        return None


def same_picture(stored_content, content):
    """The API writes every picture again, so the bytes differ: compare the size and a very small copy."""
    if stored_content is None: return False
    with Image.open(io.BytesIO(stored_content)) as a, Image.open(io.BytesIO(content)) as b:
        if a.size != b.size: return False
        small = [i.convert("RGB").resize((24, 24), Image.Resampling.BOX) for i in (a, b)]
    return max(ImageStat.Stat(ImageChops.difference(*small)).mean) < 4


# ------------------------------------------------------------------ steps

def save_product(token, wanted, existing, category):
    """Creates or renews one product. Returns its id."""
    now = time.time()
    moment = lambda seconds: time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(seconds))
    body = {"name": wanted["name"], "description": wanted["text"], "categoryId": category[wanted["category"]], "unit": wanted["unit"],
            "unitPrice": wanted["price"], "discountPercent": wanted["discount"], "stockQuantity": wanted["stock"], "minOrderQuantity": 1,
            "campaigns": wanted["campaigns"], "expiresAt": moment(now + wanted["days"] * 86400),
            "harvestedAt": moment(now - wanted["harvested"] * 3600) if wanted["harvested"] else None}
    if existing is None:
        return call("POST", "FarmerProduct/Upsert", body, token=token)[1]
    if existing["status"] == "blocked":
        print(f"      {wanted['name']}: blocked by an admin, left as it is")
        return existing["id"]
    call("POST", "FarmerProduct/Upsert", {**body, "id": existing["id"], "color": existing.get("color"), "tagId": existing.get("tagId"),
                                          "requiresPreservation": existing["requiresPreservation"]}, token=token)
    change = wanted["stock"] - existing["stockQuantity"]
    if change:
        call("POST", "FarmerProduct/AdjustStock", {"productId": existing["id"], "quantityChange": change, "note": "Demo stock renewed"}, token=token)
    if existing["status"] == "hidden":
        call("POST", "FarmerProduct/SetAvailability", {"productId": existing["id"], "isAvailable": True, "hidden": False}, token=token)
    return existing["id"]


def save_photos(token, product_id, files, images):
    """Brings the product's photos in step with the list. Returns the number of uploads."""
    if not files: return 0
    wanted = [photo(f) for f in files]
    kept = len(images)
    if kept > len(wanted) or not all(same_picture(stored(i["url"]), w) for i, w in zip(images, wanted)):
        for image in images:  # other pictures or another order: start again
            call("POST", f"FarmerProduct/DeleteImage/{image['id']}", token=token)
        kept = 0
    for file_name, content in list(zip(files, wanted))[kept:]:
        upload(f"FarmerProduct/UploadImage/{product_id}", file_name, content, token)
    return len(wanted) - kept


def save_shop_image(token, kind, file_name, content, current):
    if same_picture(stored(current), content): return 0
    upload(f"FarmerShop/UploadImage?kind={kind}", file_name, content, token)
    return 1


def my_products(token):
    return call("POST", "FarmerProduct/GetAll", {"pageSize": 100}, token=token)[1]["items"]


def seed():
    """Returns what the farmers have afterwards: shop name -> products."""
    A = admin_token()
    category = {c["code"]: c["value"] for c in call("GET", "Lookup/Categories")[1]}
    result, new_shops, all_new, all_sent = {}, 0, 0, 0
    for n, s in enumerate(SHOPS, start=1):
        email, F = farmer_token(n, s["name"])
        status, mine = call("GET", "FarmerShop/Get", token=F, ok=(200, 204, 404))
        created = status != 200
        if created: mine = {}
        call("POST", "FarmerProfile/Upsert", {"nationalId": f"19900000{n:05d}", "farmName": s["name"], "farmingExperienceYears": 3 + n % 9}, token=F)
        # Save every run: keeps name, place and position in step with this list.
        call("POST", "FarmerShop/Save", {"name": s["name"], "description": s["text"], "notice": mine.get("notice"), "contactPhone": f"0171300{n:04d}",
                                         "address": {"district": s["district"], "area": s["area"], "addressLine": s["line"]},
                                         "latitude": s["lat"], "longitude": s["lon"]}, token=F)
        approve(A, email)
        if call("GET", "FarmerAgreement/Get", token=F)[1]["state"] != "signed":
            sign_agreement(F, "farmer")  # BR-86: without it the shop stays closed
        sent = save_shop_image(F, "cover", s["cover"], photo(s["cover"]), mine.get("coverImageUrl"))
        sent += save_shop_image(F, "logo", "logo.png", logo(*s["logo"]), mine.get("logoUrl"))

        existing, new = {p["name"]: p for p in my_products(F)}, 0
        for wanted in s["products"]:
            before = existing.get(wanted["name"]) or existing.get(wanted["was"])
            new += before is None
            product_id = save_product(F, wanted, before, category)
            sent += save_photos(F, product_id, wanted["photos"], before["images"] if before else [])
        call("POST", "FarmerShop/SetOpen", {"isOpen": s["open"]}, token=F)
        result[s["name"]] = my_products(F)
        new_shops, all_new, all_sent = new_shops + created, all_new + new, all_sent + sent
        print(f"  {'created' if created else 'updated'}  {s['name']:28} {s['area']:16} {'open' if s['open'] else 'closed':7}"
              f"{len(s['products'])} products ({new} new), {sent} photos sent", flush=True)
    print(f"  {new_shops} shops and {all_new} products created, {all_sent} photos sent")
    return result


def check(result):
    """Every demo shop and product is there once, with photos, and every photo address answers; also for a visitor."""
    print("== check (public API, from Dhanmondi 27)")
    urls, problems, without = set(), [], []
    for s in SHOPS:
        goods, planned = result[s["name"]], {p["name"]: p for p in s["products"]}
        problems += [f"{s['name']}: {name} is there {n} times" for name, n in collections.Counter(p["name"] for p in goods).items() if n > 1]
        for extra in [p["name"] for p in goods if p["name"] not in planned]: print(f"  not in this list, left alone: {s['name']}, {extra}")
        for p in goods:
            if (plan := planned.get(p["name"])) is None: continue
            if p["status"] != "active": problems.append(f"{s['name']}: {p['name']} is {p['status']}")
            if plan["photos"] and len(p["images"]) != len(plan["photos"]): problems.append(f"{s['name']}: {p['name']} has {len(p['images'])} photos")
            if not p["images"]: without.append(f"{p['name']} ({s['name']})")
            urls.update(i["url"] for i in p["images"])

    _, page = call("POST", "PublicShop/Nearby", {"latitude": 23.7465, "longitude": 90.3860, "radiusKm": 60, "pageSize": 100})
    cards, on_sale = {c["name"]: c for c in page["items"]}, 0
    if (n := sum(c["name"] in result for c in page["items"])) != len(SHOPS): problems.append(f"{n} demo shops in the public list, not {len(SHOPS)}")
    for s in SHOPS:
        if (card := cards.get(s["name"])) is None:
            problems.append(f"{s['name']}: not in the public list")
            continue
        for field in ("coverImageUrl", "logoUrl"):
            urls.add(card[field]) if card.get(field) else problems.append(f"{s['name']}: no {field}")
        found = {g["name"] for g in call("POST", "PublicCatalog/SearchProducts", {"shopId": card["id"], "pageSize": 100})[1]["items"]}
        on_sale += len(found)
        if s["open"]: problems += [f"{s['name']}: {p['name']} is not listed" for p in s["products"] if p["name"] not in found]

    biggest = 0
    for url in sorted(urls):
        base = url.rsplit(".", 1)[0]
        for address in (url, f"{base}_medium.webp", f"{base}_thumb.webp"):
            if (content := stored(address)) is None: problems.append(f"no picture behind {address}")
            else: biggest = max(biggest, len(content))
    print(f"  {len(result)} demo shops with {sum(map(len, result.values()))} products, {on_sale} listed for customers; "
          f"{len(urls)} pictures, each with two small forms, the biggest {biggest // 1024} KB")
    for km in (0.5, 2, 7, 15, 30, 50):
        _, page = call("POST", "PublicShop/Nearby", {"latitude": 23.7465, "longitude": 90.3860, "radiusKm": km, "pageSize": 100})
        print(f"  {km:>4} km: {page['totalCount']:3} shops, {sum(i['name'] in result for i in page['items'])} demo")
    print(f"  without a photo: {', '.join(without) or 'none'}")
    for problem in problems: print("  PROBLEM", problem)
    if problems: raise SystemExit(f"{len(problems)} problems")
    print("  ok, no doubles and every picture address answers")


if __name__ == "__main__":
    options = sys.argv[2:]
    if unknown := set(options) - {"--fetch-photos"}: raise SystemExit(f"Unknown option {', '.join(sorted(unknown))}")
    if "--fetch-photos" in options:
        for name in PHOTOS: photo(name)
        print(f"{len(PHOTOS)} photos ready in {CACHE}")
    else:
        started = time.time()
        result = seed()
        print(f"  {time.time() - started:.0f} s")
        check(result)
        print(f"\nPassword for every shopNN@organicoption.local account: {DEV_PASSWORD}")
