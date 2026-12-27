"""Turns old, suspended test shops into demo shops in all 64 districts of Bangladesh (4 per district), so that the shop list, the
distance filter, the map and the admin lists look like the real country. Local database only.

    python tests/e2e/seed_district_shops.py "D:/Web Application/keycloak/.env"

* Takes only shops that are suspended, whose owner has an address @test.organicoption.local and whose agreement is signed (BR-86:
  the worker closes a shop without one). The shop gets a new name, text, place and cover, its owner a name, the old test products are hidden,
  and it gets 4 to 6 products with the pictures of the demo shops (seed_demo_shops.py has to run once before).
* Run it again when the best-before dates are over: the same shops get fresh dates and stock; nothing is made twice.
* The places are the district towns; the other three shops of a district lie 6 to 14 km around it, so they are only roughly right.
"""
import hashlib, tempfile, uuid
from e2e_common import *

MARK = "seed_district_shops"
PER_DISTRICT = 4
SPACE = uuid.UUID("5c7c6b52-6b0c-4c1e-9a55-0d6a8f3f2a64")

# district: (Bangla, division, latitude, longitude, what it is known for, [town, three more places])
DISTRICTS = {
    "Dhaka": ("ঢাকা", "Dhaka", 23.8583, 90.2667, "vegetables", ["Savar", "Dhamrai", "Keraniganj", "Nawabganj"]),
    "Gazipur": ("গাজীপুর", "Dhaka", 24.0023, 90.4264, "fruits", ["Gazipur", "Sreepur", "Kapasia", "Kaliakair"]),
    "Narayanganj": ("নারায়ণগঞ্জ", "Dhaka", 23.6238, 90.5000, "fish", ["Narayanganj", "Sonargaon", "Rupganj", "Araihazar"]),
    "Narsingdi": ("নরসিংদী", "Dhaka", 23.9229, 90.7177, "fruits", ["Narsingdi", "Shibpur", "Raipura", "Belabo"]),
    "Munshiganj": ("মুন্সীগঞ্জ", "Dhaka", 23.5422, 90.5305, "potatoes", ["Munshiganj", "Tongibari", "Louhajang", "Gazaria"]),
    "Manikganj": ("মানিকগঞ্জ", "Dhaka", 23.8617, 90.0003, "dairy", ["Manikganj", "Singair", "Saturia", "Ghior"]),
    "Tangail": ("টাঙ্গাইল", "Dhaka", 24.2513, 89.9167, "sweets", ["Tangail", "Madhupur", "Ghatail", "Mirzapur"]),
    "Kishoreganj": ("কিশোরগঞ্জ", "Dhaka", 24.4449, 90.7766, "fish", ["Kishoreganj", "Bhairab", "Karimganj", "Itna"]),
    "Faridpur": ("ফরিদপুর", "Dhaka", 23.6070, 89.8429, "spices", ["Faridpur", "Bhanga", "Boalmari", "Nagarkanda"]),
    "Gopalganj": ("গোপালগঞ্জ", "Dhaka", 23.0051, 89.8266, "fish", ["Gopalganj", "Tungipara", "Kashiani", "Kotalipara"]),
    "Madaripur": ("মাদারীপুর", "Dhaka", 23.1641, 90.1897, "honey", ["Madaripur", "Shibchar", "Kalkini", "Rajoir"]),
    "Rajbari": ("রাজবাড়ী", "Dhaka", 23.7574, 89.6445, "spices", ["Rajbari", "Pangsha", "Baliakandi", "Goalanda"]),
    "Shariatpur": ("শরীয়তপুর", "Dhaka", 23.2423, 90.4348, "spices", ["Shariatpur", "Naria", "Zajira", "Bhedarganj"]),
    "Chattogram": ("চট্টগ্রাম", "Chattogram", 22.3569, 91.7832, "fish", ["Chattogram", "Hathazari", "Patiya", "Sitakunda"]),
    "Cox's Bazar": ("কক্সবাজার", "Chattogram", 21.4272, 92.0058, "prawns", ["Cox's Bazar", "Ramu", "Chakaria", "Ukhiya"]),
    "Cumilla": ("কুমিল্লা", "Chattogram", 23.4607, 91.1809, "sweets", ["Cumilla", "Laksam", "Chandina", "Burichang"]),
    "Brahmanbaria": ("ব্রাহ্মণবাড়িয়া", "Chattogram", 23.9571, 91.1119, "sweets", ["Brahmanbaria", "Ashuganj", "Kasba", "Nabinagar"]),
    "Chandpur": ("চাঁদপুর", "Chattogram", 23.2333, 90.6713, "fish", ["Chandpur", "Hajiganj", "Matlab", "Faridganj"]),
    "Lakshmipur": ("লক্ষ্মীপুর", "Chattogram", 22.9447, 90.8282, "honey", ["Lakshmipur", "Ramganj", "Raipur", "Ramgati"]),
    "Noakhali": ("নোয়াখালী", "Chattogram", 22.8696, 91.0995, "dairy", ["Maijdee", "Begumganj", "Chatkhil", "Senbagh"]),
    "Feni": ("ফেনী", "Chattogram", 23.0159, 91.3976, "poultry", ["Feni", "Dagonbhuiyan", "Chhagalnaiya", "Sonagazi"]),
    "Khagrachhari": ("খাগড়াছড়ি", "Chattogram", 23.1193, 91.9847, "spices", ["Khagrachhari", "Dighinala", "Matiranga", "Panchhari"]),
    "Rangamati": ("রাঙ্গামাটি", "Chattogram", 22.6533, 92.1753, "fruits", ["Rangamati", "Kaptai", "Kawkhali", "Naniarchar"]),
    "Bandarban": ("বান্দরবান", "Chattogram", 22.1953, 92.2184, "fruits", ["Bandarban", "Ruma", "Lama", "Rowangchhari"]),
    "Rajshahi": ("রাজশাহী", "Rajshahi", 24.3745, 88.6042, "fruits", ["Rajshahi", "Paba", "Puthia", "Godagari"]),
    "Chapainawabganj": ("চাঁপাইনবাবগঞ্জ", "Rajshahi", 24.5965, 88.2775, "fruits", ["Chapainawabganj", "Gomastapur", "Nachole", "Bholahat"]),
    "Naogaon": ("নওগাঁ", "Rajshahi", 24.7936, 88.9318, "grain", ["Naogaon", "Mahadebpur", "Manda", "Sapahar"]),
    "Natore": ("নাটোর", "Rajshahi", 24.4206, 89.0003, "sweets", ["Natore", "Singra", "Baraigram", "Lalpur"]),
    "Pabna": ("পাবনা", "Rajshahi", 24.0064, 89.2372, "dairy", ["Pabna", "Ishwardi", "Sujanagar", "Bera"]),
    "Sirajganj": ("সিরাজগঞ্জ", "Rajshahi", 24.4534, 89.7007, "dairy", ["Sirajganj", "Shahjadpur", "Ullapara", "Belkuchi"]),
    "Bogura": ("বগুড়া", "Rajshahi", 24.8465, 89.3773, "dairy", ["Bogura", "Sherpur Bazar", "Gabtali", "Kahaloo"]),
    "Joypurhat": ("জয়পুরহাট", "Rajshahi", 25.1015, 89.0227, "potatoes", ["Joypurhat", "Panchbibi", "Akkelpur", "Khetlal"]),
    "Khulna": ("খুলনা", "Khulna", 22.8456, 89.5403, "prawns", ["Khulna", "Dumuria", "Batiaghata", "Paikgachha"]),
    "Satkhira": ("সাতক্ষীরা", "Khulna", 22.7185, 89.0705, "prawns", ["Satkhira", "Shyamnagar", "Tala", "Kalaroa"]),
    "Bagerhat": ("বাগেরহাট", "Khulna", 22.6516, 89.7859, "prawns", ["Bagerhat", "Mongla", "Fakirhat", "Morrelganj"]),
    "Jashore": ("যশোর", "Khulna", 23.1667, 89.2081, "vegetables", ["Jashore", "Jhikargachha", "Keshabpur", "Abhaynagar"]),
    "Jhenaidah": ("ঝিনাইদহ", "Khulna", 23.5448, 89.1726, "cattle", ["Jhenaidah", "Shailkupa", "Kotchandpur", "Harinakunda"]),
    "Magura": ("মাগুরা", "Khulna", 23.4873, 89.4197, "spices", ["Magura", "Sreepur Bazar", "Mohammadpur Hat", "Shalikha"]),
    "Narail": ("নড়াইল", "Khulna", 23.1725, 89.5127, "honey", ["Narail", "Lohagara", "Kalia", "Naragati"]),
    "Kushtia": ("কুষ্টিয়া", "Khulna", 23.9013, 89.1205, "cattle", ["Kushtia", "Kumarkhali", "Bheramara", "Khoksa"]),
    "Chuadanga": ("চুয়াডাঙ্গা", "Khulna", 23.6402, 88.8418, "cattle", ["Chuadanga", "Alamdanga", "Damurhuda", "Jibannagar"]),
    "Meherpur": ("মেহেরপুর", "Khulna", 23.7622, 88.6318, "vegetables", ["Meherpur", "Gangni", "Mujibnagar", "Amjhupi"]),
    "Barishal": ("বরিশাল", "Barishal", 22.7010, 90.3535, "fruits", ["Barishal", "Bakerganj", "Banaripara", "Gournadi"]),
    "Bhola": ("ভোলা", "Barishal", 22.6859, 90.6482, "dairy", ["Bhola", "Borhanuddin", "Lalmohan", "Char Fasson"]),
    "Patuakhali": ("পটুয়াখালী", "Barishal", 22.3596, 90.3299, "fish", ["Patuakhali", "Bauphal", "Galachipa", "Kalapara"]),
    "Barguna": ("বরগুনা", "Barishal", 22.0953, 90.1121, "fish", ["Barguna", "Amtali", "Patharghata", "Betagi"]),
    "Jhalokathi": ("ঝালকাঠি", "Barishal", 22.6406, 90.1987, "fruits", ["Jhalokathi", "Nalchity", "Rajapur", "Kathalia"]),
    "Pirojpur": ("পিরোজপুর", "Barishal", 22.5841, 89.9720, "honey", ["Pirojpur", "Nesarabad", "Bhandaria", "Nazirpur"]),
    "Sylhet": ("সিলেট", "Sylhet", 24.8949, 91.8687, "fruits", ["Sylhet", "Golapganj", "Beanibazar", "Jaintiapur"]),
    "Moulvibazar": ("মৌলভীবাজার", "Sylhet", 24.4829, 91.7774, "honey", ["Moulvibazar", "Sreemangal", "Kulaura", "Kamalganj"]),
    "Habiganj": ("হবিগঞ্জ", "Sylhet", 24.3745, 91.4155, "poultry", ["Habiganj", "Chunarughat", "Madhabpur", "Bahubal"]),
    "Sunamganj": ("সুনামগঞ্জ", "Sylhet", 25.0658, 91.3950, "fish", ["Sunamganj", "Chhatak", "Jagannathpur", "Tahirpur"]),
    "Rangpur": ("রংপুর", "Rangpur", 25.7439, 89.2752, "potatoes", ["Rangpur", "Mithapukur", "Badarganj", "Pirgachha"]),
    "Dinajpur": ("দিনাজপুর", "Rangpur", 25.6217, 88.6355, "grain", ["Dinajpur", "Birganj", "Parbatipur", "Birol"]),
    "Thakurgaon": ("ঠাকুরগাঁও", "Rangpur", 26.0337, 88.4617, "grain", ["Thakurgaon", "Baliadangi", "Ranisankail", "Haripur"]),
    "Panchagarh": ("পঞ্চগড়", "Rangpur", 26.3411, 88.5542, "honey", ["Panchagarh", "Boda", "Debiganj", "Tetulia"]),
    "Nilphamari": ("নীলফামারী", "Rangpur", 25.9318, 88.8560, "potatoes", ["Nilphamari", "Saidpur", "Jaldhaka", "Domar"]),
    "Lalmonirhat": ("লালমনিরহাট", "Rangpur", 25.9923, 89.2847, "grain", ["Lalmonirhat", "Aditmari", "Hatibandha", "Patgram"]),
    "Kurigram": ("কুড়িগ্রাম", "Rangpur", 25.8054, 89.6361, "grain", ["Kurigram", "Ulipur", "Nageshwari", "Chilmari"]),
    "Gaibandha": ("গাইবান্ধা", "Rangpur", 25.3288, 89.5430, "spices", ["Gaibandha", "Gobindaganj", "Palashbari", "Sundarganj"]),
    "Mymensingh": ("ময়মনসিংহ", "Mymensingh", 24.7471, 90.4203, "fish", ["Mymensingh", "Trishal", "Bhaluka", "Muktagachha"]),
    "Jamalpur": ("জামালপুর", "Mymensingh", 24.9375, 89.9378, "vegetables", ["Jamalpur", "Melandaha", "Islampur", "Sarishabari"]),
    "Netrokona": ("নেত্রকোণা", "Mymensingh", 24.8703, 90.7279, "fish", ["Netrokona", "Durgapur", "Kendua", "Mohanganj"]),
    "Sherpur": ("শেরপুর", "Mymensingh", 25.0204, 90.0153, "grain", ["Sherpur", "Nalitabari", "Nakla", "Jhenaigati"]),
}

# kind: (names, demo shop with the cover, English text, Bangla text, products as in the demo shops)
KINDS = {
    "vegetables": (["{} Vegetable Growers", "{} Green Fields"], "Dhanmondi Lake Organics", "Vegetables from our own fields, picked in the morning.",
                   "নিজেদের খেতের সবজি, ভোরে তোলা।", ["Red Amaranth (Lal Shak)", "Eggplant (Begun)", "Cauliflower", "Bitter Gourd (Korola)", "Green Chilli", "Tomato", "Potato"]),
    "potatoes": (["{} Potato Growers"], "Munshiganj Potato Growers", "Potatoes, onions and winter vegetables straight from the growers.",
                 "চাষির কাছ থেকে সরাসরি আলু, পেঁয়াজ ও শীতের সবজি।", ["Potato", "Storage Potato", "Onion", "Tomato", "Green Chilli"]),
    "fruits": (["{} Fruit Garden", "{} Orchard"], "Lalmatia Fruit Corner", "Fruit from our garden, ripe when you get it.",
               "নিজেদের বাগানের ফল, পাকা অবস্থায় পৌঁছায়।", ["Guava", "Papaya", "Green Chilli", "Mustard Flower Honey"]),
    "fish": (["{} Fish Farm", "{} Fresh Fish"], "Gulshan Fresh Fish", "Fish from our own ponds, caught on the day of the order.",
             "নিজেদের পুকুরের মাছ, অর্ডারের দিন ধরা।", ["Rui Fish", "Pangas Fillet", "Duck Eggs", "Bitter Gourd (Korola)"]),
    "prawns": (["{} Prawn Farm"], "Gulshan Fresh Fish", "Prawns and fish of the coast, packed with ice.",
               "উপকূলের চিংড়ি ও মাছ, বরফ দিয়ে প্যাক করা।", ["Prawns (Bagda Chingri)", "Rui Fish", "Pangas Fillet", "Sundarbans Honey"]),
    "dairy": (["{} Dairy Farm"], "Dhanmondi Dairy House", "Milk, ghee and cheese from our own cows.",
              "নিজেদের গরুর দুধ, ঘি ও পনির।", ["Cow Milk", "Ghee", "Fresh Cheese (Ponir)", "Farm Eggs"]),
    "poultry": (["{} Poultry Farm"], "Mirpur Poultry Farm", "Eggs and free-range chicken from our own farm.",
                "নিজেদের খামারের ডিম ও দেশি মুরগি।", ["Farm Eggs", "Duck Eggs", "Quail Eggs", "Free-Range Chicken"]),
    "grain": (["{} Rice Mill", "{} Grain House"], "Mirpur Rice & Grain House", "Rice, lentils and flour, cleaned and packed at our mill.",
              "চাল, ডাল ও ময়দা, নিজেদের মিলে পরিষ্কার করে প্যাক করা।", ["Aromatic Rice (Polao Chal)", "Red Lentils", "Chickpeas (Kabuli Chola)", "White Wheat Flour (Moida)"]),
    "spices": (["{} Spice House"], "Mohammadpur Spice Market", "Whole and ground spices, sun-dried.",
               "রোদে শুকানো আস্ত ও গুঁড়া মসলা।", ["Turmeric Powder", "Dried Red Chilli (Shukna Morich)", "Cumin Seeds (Jeera)", "Cinnamon Sticks (Daruchini)", "Green Cardamom (Elachi)", "Onion"]),
    "honey": (["{} Honey & Oil"], "Gulshan Honey & Oil", "Honey from our own boxes and oil pressed in the village.",
              "নিজেদের বাক্সের মধু ও গ্রামের ঘানিভাঙা তেল।", ["Mustard Flower Honey", "Coconut Oil", "Ghee", "Turmeric Powder"]),
    "sweets": (["{} Sweets"], "Uttara Sweet Kitchen", "Sweets made every morning from fresh milk.",
               "প্রতিদিন সকালে টাটকা দুধে তৈরি মিষ্টি।", ["Rasgulla (Roshogolla)", "Pound Cake", "Chocolate Cake", "Medjool Dates"]),
    "cattle": (["{} Goat Farm"], "Gazipur Cattle Farm", "Black Bengal goats raised on grass, and meat on order.",
               "ঘাস খাইয়ে বড় করা ব্ল্যাক বেঙ্গল ছাগল; অর্ডারে মাংস।", ["Black Goat", "Beef", "Cow Milk", "Duck Eggs"]),
    "meat": (["{} Meat House"], "Narayanganj Meat House", "Beef and lamb, cut on the day of the order.",
             "অর্ডারের দিন কাটা গরু ও ভেড়ার মাংস।", ["Beef", "Lamb Shoulder", "Free-Range Chicken", "Farm Eggs"]),
}
OTHERS = ["poultry", "grain", "spices", "dairy", "fish", "honey", "fruits", "sweets", "meat"]
# What a product is called where it is known under its own name.
LOCAL = {
    ("Dinajpur", "Aromatic Rice (Polao Chal)"): "Kataribhog Rice", ("Sherpur", "Aromatic Rice (Polao Chal)"): "Tulshimala Rice",
    ("Naogaon", "Aromatic Rice (Polao Chal)"): "Chinigura Rice", ("Kushtia", "Black Goat"): "Black Bengal Goat",
    ("Jhenaidah", "Black Goat"): "Black Bengal Goat", ("Chuadanga", "Black Goat"): "Black Bengal Goat", ("Barishal", "Guava"): "Barishal Guava",
    ("Pirojpur", "Guava"): "Swarupkathi Guava", ("Gazipur", "Guava"): "Kazi Guava", ("Bogura", "Dried Red Chilli (Shukna Morich)"): "Bogura Red Chilli",
}
FIRST = "Abdul,Rahim,Karim,Jamal,Kamal,Rafiqul,Shafiqul,Nurul,Anwar,Delwar,Habibur,Mizanur,Mostafa,Rezaul,Saiful,Sirajul,Tofazzal,Monir,Babul,Liton,Selina,Rokeya,Amena,Fatema,Hasina,Jahanara,Kohinoor,Momtaz,Nasima,Parvin,Rahima,Shirin,Sufia,Taslima,Bimal,Gopal,Ratan,Sujata,Mina,Aung".split(",")
LAST = "Islam,Hossain,Rahman,Uddin,Miah,Sarkar,Mondal,Sheikh,Khan,Chowdhury,Talukder,Howlader,Bepari,Molla,Pramanik,Biswas,Akter,Begum,Khatun,Das,Roy,Barua,Marma,Paul,Haque".split(",")
FRESH = {"vegetables", "fruits", "fish", "meat", "dairy", "eggs-poultry", "cakes", "dates-desserts"}


def q(value):
    return "null" if value is None else "'" + str(value).replace("'", "''") + "'"


def number(*parts):
    """The same number for the same words in every run."""
    return int(hashlib.sha256("|".join(map(str, parts)).encode()).hexdigest()[:12], 16)


def run_file(statements):
    with tempfile.NamedTemporaryFile("w", suffix=".sql", delete=False, encoding="utf-8") as f:
        f.write("\\set ON_ERROR_STOP on\nbegin;\n" + "\n".join(statements) + "\ncommit;\n")
    try:
        r = subprocess.run([PSQL, "-h", "localhost", "-U", "postgres", "-d", "OrganicOption_Dev", "-q", "-f", f.name],
                           env={**os.environ, "PGPASSWORD": "999999999", "PGCLIENTENCODING": "UTF8"}, capture_output=True, text=True, encoding="utf-8")
        if r.returncode: raise SystemExit(f"FAIL sql: {r.stderr.strip()[:600]}")
    finally:
        os.unlink(f.name)


# What the demo shops look like: covers, and the products with a picture.
covers = json.loads(sql("""select json_object_agg(s."Name", s."CoverImageUrl") from shop."Shops" s join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
                           where u."Email" like 'shop__@organicoption.local' and s."CoverImageUrl" is not null""") or "{}")
wares = {w["name"]: w for w in json.loads(sql("""select coalesce(json_agg(json_build_object('name', p."Name", 'category', p."CategoryId", 'slug', c."Slug", 'unit', p."Unit",
    'price', p."UnitPrice", 'min', p."MinOrderQuantity", 'text', p."Description", 'color', p."Color", 'picture', p."PrimaryImageUrl",
    'pictures', (select json_agg(i."Url" order by i."SortOrder") from catalog."ProductImages" i where i."ProductId"=p."Id"))), '[]')
    from catalog."Products" p join shop."Shops" s on s."Id"=p."ShopId" join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
    join catalog."ProductCategories" c on c."Id"=p."CategoryId"
    where u."Email" like 'shop__@organicoption.local' and p."PrimaryImageUrl" is not null and not p."IsDeleted" """))}
missing = sorted({n for k in KINDS.values() for n in k[4]} - wares.keys()) + sorted({k[1] for k in KINDS.values()} - covers.keys())
if missing: raise SystemExit(f"FAIL run seed_demo_shops.py first, not found: {', '.join(missing)}")

# The same shop goes to the same place in every run: the oldest shops first, and those that were taken before.
found = [line.split("|") for line in sql(f"""select s."Id", s."OwnerUserId" from shop."Shops" s join identity."UserProfiles" u on u."Id"=s."OwnerUserId"
    where not s."IsDeleted" and s."OwnHubId" is null and u."Email" like '%@test.organicoption.local'
      and (exists (select 1 from catalog."Products" p where p."ShopId"=s."Id" and p."CreatedBy"='{MARK}')
        or (s."Status"='suspended' and s."AgreementPausedAt" is null and exists (select 1 from finance."SignedAgreements" a where a."ShopId"=s."Id")))
    order by exists (select 1 from catalog."Products" p where p."ShopId"=s."Id" and p."CreatedBy"='{MARK}') desc, s."CreatedDateTime", s."Id"
    limit {len(DISTRICTS) * PER_DISTRICT}""").splitlines() if line]
seeded_before = json.loads(sql(f"""select coalesce(json_object_agg(s."Id", s."District" || '|' || s."Area"), '{{}}') from shop."Shops" s
    where exists (select 1 from catalog."Products" p where p."ShopId"=s."Id" and p."CreatedBy"='{MARK}')"""))

places = []
for d, (district, (bangla, division, lat, lon, known, areas)) in enumerate(DISTRICTS.items()):
    kinds = [known] + [k for k in ["vegetables", *OTHERS[d % len(OTHERS):], *OTHERS[:d % len(OTHERS)]] if k != known][:PER_DISTRICT - 1]
    for i, (area, kind) in enumerate(zip(areas, kinds)):
        turn, far = math.radians(120 * i + 37 * (d % 9)), 0 if i == 0 else 6 + number(district, area) % 9
        places.append(dict(district=district, bangla=bangla, division=division, area=area, kind=kind, n=len(places),
                           lat=lat + far / 111 * math.cos(turn), lon=lon + far / (111 * math.cos(math.radians(lat))) * math.sin(turn)))
by_key = {f"{p['district']}|{p['area']}": p for p in places}
taken = {shop_id: by_key.pop(key) for shop_id, key in seeded_before.items() if key in by_key}
left = iter(by_key.values())
pairs = []
for shop_id, owner in found:
    place = taken.get(shop_id) or next(left, None)
    if place: pairs.append((shop_id, owner, place))

# Names of the other shops: the same name twice would confuse the customers.
names = set(sql(f"""select s."Name" from shop."Shops" s where s."Status"='active' and s."LastModifiedBy" is distinct from '{MARK}'""").splitlines())
out, amount = [], 0
for shop_id, owner, p in pairs:
    patterns, cover, en, bn, goods = KINDS[p["kind"]]
    seed = number(p["district"], p["area"])
    name = patterns[seed % len(patterns)].format(p["area"])
    if name in names: name = f"{name}, {p['district']}"
    names.add(name)
    slug = "".join(ch if ch.isalnum() else "-" for ch in name.lower()).strip("-")
    while "--" in slug: slug = slug.replace("--", "-")
    text = f"{en} {p['area']}, {p['district']}. {bn} {p['bangla']} জেলা।"
    line = f"{['Station Road', 'College Road', 'Bazar Road', 'Hospital Road', 'Old Bus Stand', 'Village road, near the school'][seed % 6]}, {p['area']}"
    out.append(f"""update shop."Shops" set "Name"={q(name)}, "Slug"={q(f'{slug}-{shop_id[:4]}')}, "Description"={q(text)}, "CoverImageUrl"={q(covers[cover])}, "LogoUrl"=null,
        "Location"=ST_SetSRID(ST_MakePoint({p['lon']:.6f}, {p['lat']:.6f}), 4326)::geography, "AddressLine"={q(line)}, "Area"={q(p['area'])}, "Upazila"={q(p['area'])},
        "District"={q(p['district'])}, "Division"={q(p['division'])}, "PostCode"=null, "Status"='active', "IsOpen"=true, "ShownToCustomers"=true, "HubId"=null, "Notice"=null,
        "FeaturedFrom"=null, "FeaturedUntil"=null, "FeaturedOrder"=0, "LastModifiedBy"='{MARK}', "LastModifiedDateTime"=now() where "Id"='{shop_id}';""")
    out.append(f"""update identity."UserProfiles" set "FirstName"={q(FIRST[seed % len(FIRST)])}, "LastName"={q(LAST[seed // 7 % len(LAST)])} where "Id"='{owner}';""")
    out.append(f"""update shop."FarmerProfiles" set "FarmName"={q(name)} where "UserId"='{owner}';""")
    out.append(f"""update catalog."Products" set "Status"='hidden' where "ShopId"='{shop_id}' and "Status"='active' and coalesce("CreatedBy", '')<>'{MARK}';""")
    for ware in goods:
        w, luck = wares[ware], number(shop_id, ware)
        product_id = uuid.uuid5(SPACE, f"{shop_id}|{ware}")
        price = float(w["price"]) * (0.92 + luck % 17 / 100)
        price = round(price / 5) * 5 if price >= 50 else round(price)
        discount = [0, 0, 0, 0, 5, 0, 10, 0][luck % 8]
        stock = 1 + luck % 4 if w["slug"] == "cattle" else 20 + luck % 160
        fresh = w["slug"] in FRESH
        harvest = f"now() - interval '{3 + luck % 40} hours'" if w["slug"] in ("vegetables", "fruits", "fish") else "null"
        amount += 1
        out.append(f"""insert into catalog."Products" ("Id","ShopId","CategoryId","Name","Description","Unit","UnitPrice","DiscountPercent","StockQuantity","SoldQuantity","MinOrderQuantity",
            "IsAvailable","RequiresPreservation","HarvestedAt","ExpiresAt","Campaigns","PrimaryImageUrl","Status","Color","CreatedBy","CreatedDateTime","IsDeleted","ReviewedAt","ReviewedBy")
            values ('{product_id}','{shop_id}','{w['category']}',{q(LOCAL.get((p['district'], ware), ware))},{q(w['text'])},'{w['unit']}',{price},{discount},{stock},0,{w['min']},
            true,false,{harvest},now() + interval '{45 if fresh else 240} days',0,{q(w['picture'])},'active',{q(w['color'])},'{MARK}',now() - interval '{luck % 60} days',false,now(),'{MARK}')
            on conflict ("Id") do update set "ExpiresAt"=excluded."ExpiresAt", "HarvestedAt"=excluded."HarvestedAt", "Status"='active', "IsAvailable"=true, "ExpiryReminderSentAt"=null,
            "StockQuantity"=greatest(catalog."Products"."StockQuantity", excluded."StockQuantity");""")
        out.append(f"""insert into catalog."StockMovements" ("Id","ProductId","ShopId","Type","Quantity","UnitPrice","Note","OccurredAt","CreatedBy")
            values ('{uuid.uuid5(SPACE, f'{product_id}|stock')}','{product_id}','{shop_id}','restock',{stock},{price},'Initial stock',now(),'{MARK}') on conflict do nothing;""")
        for n, url in enumerate(w["pictures"] or []):
            out.append(f"""insert into catalog."ProductImages" ("Id","ProductId","Url","SortOrder") values ('{uuid.uuid5(SPACE, f'{product_id}|{n}')}','{product_id}',{q(url)},{n})
                on conflict do nothing;""")
run_file(out)
print(f"{len(pairs)} shops in {len({p['district'] for _, _, p in pairs})} districts, {amount} products")
if len(pairs) < len(places): print(f"  {len(places) - len(pairs)} places are free: not enough suspended test shops with a signed agreement")
