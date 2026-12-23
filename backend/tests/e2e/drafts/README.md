# Draft for OI-10: demo shops with real photos (not finished, not run)

`../seed_demo_shops.py` is still the old script (no photos) and still the one to use. Nothing was uploaded yet.

- `seed_demo_shops_draft.py`: new seed script; the line `@@SHOPS@@` is to be replaced by the content of `demo_shops_data.py`.
  Written for: photo cache, resizing, upload through the API, second run without doubles, new best-before dates. Never run.
  Its option to hide test shops is now `../hide_test_shops.py` and can be removed here.
- `demo_shops_data.py`: 14 shops and 50 products, English and Bangla.
- `demo_photo_candidates.json`: first choice (Wikimedia Commons). Licence of all 60 read again from Commons on 2026-12-24:
  all CC0 or public domain. All 60 seen at about 500 px, none at full size.
- `demo_photo_picks.json`: 33 newer choices, by file name, with author, licence, source page and address. Where a file name is
  in here, take this one. Seen only as small previews (`checked`, `note`); `author` of a WordPress photo is a user name or number.

## Before the script can run

1. **Order of the shops.** The place in the list is the account number. In the draft shops 02, 04, 05 and 06 are other shops than
   today, so their old products would stay in the wrong shop. Move them: 02 Gulshan Fresh Fish, 04 Dhanmondi Dairy House,
   05 Mohammadpur Spice Market, 06 Gulshan Honey & Oil. Then all old product names match their shop.
2. **Do not use from the candidates:** prawn 1 (white prawn, not bagda), prawn 2 (sea bream, no prawns), eggplant 2 (a market stall
   with euro signs), papaya 1 (green fruit), beef 0 (people behind), chilli_powder 0, cauliflower 0, rasgulla 0 (brown),
   goat 0 (Nubian), mango 0 and 1 (Carabao), dates 0 (not Medjool), guava 0 (name on it).
3. **Crop:** red_amaranth 0 (lower part), turmeric 0 (black bars), rasgulla pick (only the bowl).
4. **Still no photo:** mustard oil, cover for dairy (candidate cover_dairy 0, a cow, is usable), poultry and cattle covers
   (ideas, previews not seen: wordpress.org/photos/photo/38768dbb3d and .../7646b0cfc6). Weak: sweets cover.
5. **Text does not fit the photo:** flour (photo is white flour, text says whole wheat), duck eggs (photo is salted eggs),
   mutton (photo is lamb), Himsagar and Black Bengal (variety / breed not stated at the source).
6. Look at every picture at about 1000 px, open the source pages of the Openverse picks (beef, chilli powder, dates), write
   `demo_photos.json` (fields the draft script reads: `file`, `download_url`, `crop`; plus author, licence, source page).
7. Images must be 1 MB or smaller: the draft limits the size to 1600 px but does not check the bytes.

Good source: `https://wordpress.org/photos/wp-json/wp/v2/photos?search=...` (all CC0, many from South Asia). Commons answers 429
quickly: at most one picture every 2-3 seconds. Pillow is in the user packages, so `python -I` does not find it.

Delete this folder when OI-10 is done.
