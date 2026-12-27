"""Gives every article of the hub that has no picture its own drawing (BR-119: every article needs a picture).

The pictures are drawn by this script: `pieces` (a farmer, a stall, a fish, …) are put together to one scene per article, a
new article without a scene of its own gets the one of its category. PyMuPDF turns the SVG into a picture, Pillow saves
it as JPEG, `AdminContent/UploadBlogCover` stores it and `AdminContent/UpsertBlog` writes its address into the article.
Texts, state and date of an article stay as they are. Safe to run again: articles with a picture are left alone.

Needs: API on http://localhost:5001 (or OO_API), Keycloak, object storage on :8333; pip install pillow pymupdf
Run:   python backend/tests/e2e/seed_article_covers.py "D:/Web Application/keycloak/.env"
       ... --redraw            also draws the 16 seeded articles again (after a change of a scene)
       ... --save <folder>     only writes the pictures into a folder, without the API (no .env needed)
"""
import io, os, sys, urllib.request, uuid

WIDTH = 1800  # pixels; the storage makes the small forms itself


# ------------------------------------------------------------------ pieces: flat shapes as SVG text, the origin is the middle of the foot
SKIN, SKIN_DARK, HAIR = "#c98f62", "#b57a4e", "#2d1e17"


def n(v): return f"{v:.1f}".rstrip("0").rstrip(".") if isinstance(v, float) else str(v)
def path(d, fill="none", line=None, w=0, more=""):
    s = f' stroke="{line}" stroke-width="{n(w)}" stroke-linecap="round" stroke-linejoin="round"' if line else ""
    return f'<path d="{d}" fill="{fill}"{s}{more}/>'
def line(d, colour, w): return path(d, "none", colour, w)
def rect(x, y, w, h, fill, rx=0): return f'<rect x="{n(x)}" y="{n(y)}" width="{n(w)}" height="{n(h)}"' + (f' rx="{n(rx)}"' if rx else "") + f' fill="{fill}"/>'
def circ(x, y, r, fill): return f'<circle cx="{n(x)}" cy="{n(y)}" r="{n(r)}" fill="{fill}"/>'
def ell(x, y, rx, ry, fill): return f'<ellipse cx="{n(x)}" cy="{n(y)}" rx="{n(rx)}" ry="{n(ry)}" fill="{fill}"/>'
def g(x, y, *parts, s=1, r=0, flip=False, cls="", o=None):
    t = f"translate({n(x)},{n(y)})" + (f" rotate({n(r)})" if r else "") + (f" scale({'-' if flip else ''}{n(s)},{n(s)})" if flip else f" scale({n(s)})" if s != 1 else "")
    body = f'<g transform="{t}"' + (f' opacity="{o}"' if o else "") + ">" + "".join(parts) + "</g>"
    return f'<g class="{cls}">{body}</g>' if cls else body


# --- landscape
def sun(x, y, r=46): return circ(x, y, r * 1.45, "#fff3c4") + circ(x, y, r, "#ffd54f")
def cloud(x, y, s=1, colour="#ffffff", cls="oo-cloud"):
    return g(x, y, path("M-70,0 a26,26 0 0 1 8,-51 a40,40 0 0 1 74,-14 a32,32 0 0 1 50,24 a21,21 0 0 1 6,41 Z", colour), s=s, cls=cls)
def tree(x, y, s=1, colour="#43a047", dark="#388e3c"):
    return g(x, y, path("M-8,0 L-5,-70 L5,-70 L8,0 Z", "#7a5440"), circ(-26, -84, 32, dark), circ(24, -90, 34, colour), circ(-4, -118, 38, colour), circ(-14, -126, 12, "#66bb6a"), s=s)
def palm(x, y, s=1):
    leaves = "".join(path(f"M0,-190 Q{a},{b} {c},{d} Q{a - 6 if a > 0 else a + 6},{b + 20} 0,-184 Z", col) for a, b, c, d, col in
                     ((50, -236, 96, -178, "#2e7d32"), (-50, -236, -96, -178, "#2e7d32"), (44, -206, 70, -138, "#43a047"), (-44, -206, -70, -138, "#43a047"), (24, -250, 66, -252, "#43a047"), (-24, -250, -66, -252, "#388e3c")))
    return g(x, y, path("M-8,0 Q6,-90 -4,-190 L5,-190 Q18,-90 10,0 Z", "#8d6748"), leaves, circ(-6, -180, 8, "#a1683e"), circ(8, -178, 8, "#8d5a35"), s=s)
def hut(x, y, s=1, wall="#ffe0b2", roof="#b85c38"):
    return g(x, y, rect(-70, -78, 140, 78, wall), path("M-92,-74 L-48,-128 L48,-128 L92,-74 Z", roof), path("M-60,-82 L-32,-122 M-20,-82 L-10,-122 M20,-82 L10,-122 M60,-82 L32,-122", "none", "#9c4a2b", 4),
             rect(-16, -52, 32, 52, "#7a5440"), circ(9, -26, 3, "#ffd54f"), rect(32, -56, 26, 24, "#8fd3f4"), rect(-58, -56, 26, 24, "#8fd3f4"), s=s)
def plant(x, y, s=1, colour="#43a047", dark="#2e7d32"):
    return g(x, y, line("M0,0 L0,-46", dark, 5), path("M0,-14 Q-34,-16 -38,-46 Q-6,-44 0,-14 Z", colour), path("M0,-24 Q34,-26 38,-56 Q6,-54 0,-24 Z", dark), path("M0,-38 Q-20,-52 -8,-76 Q14,-62 0,-38 Z", "#66bb6a"), s=s)
def paddy(x, y, s=1, colour="#7cb342", ear="#ffca28"):
    return g(x, y, line("M0,0 Q-6,-50 -30,-82 M0,0 Q4,-60 -4,-104 M0,0 Q10,-50 34,-84", colour, 6), line("M-30,-82 Q-44,-84 -48,-68 M-4,-104 Q-14,-116 -24,-104 M34,-84 Q48,-86 52,-70", ear, 9), s=s)
def fence(x, y, count, s=1):
    return g(x, y, *(rect(i * 34, -54, 11, 54, "#d7a86e") for i in range(count)), rect(-8, -44, count * 34, 8, "#c08f55"), rect(-8, -22, count * 34, 8, "#c08f55"), s=s)


# --- goods
def tomato(x, y, s=1, colour="#e53935"):
    return g(x, y, path("M0,-52 C34,-58 42,-34 38,-22 C34,-2 16,0 0,0 C-16,0 -34,-2 -38,-22 C-42,-34 -34,-58 0,-52 Z", colour), path("M-28,-34 Q-24,-46 -12,-46", "none", "#ff8a80", 5),
             path("M0,-50 L-20,-58 L-8,-62 L-2,-72 L6,-62 L20,-60 Z", "#2e7d32"), s=s)
def potato(x, y, s=1, colour="#c99a5b"):
    return g(x, y, path("M-36,-16 C-40,-42 -8,-46 10,-42 C38,-38 42,-14 28,-4 C10,4 -30,4 -36,-16 Z", colour), circ(-14, -26, 3, "#9c7140"), circ(8, -16, 3, "#9c7140"), circ(20, -30, 2.5, "#9c7140"), s=s)
def carrot(x, y, s=1, r=0):
    return g(x, y, path("M0,0 C-16,-30 -18,-60 -14,-76 Q0,-86 14,-76 C18,-60 16,-30 0,0 Z", "#fb8c00"), line("M-11,-58 L2,-58 M11,-44 L0,-44 M-7,-30 L2,-30", "#e65100", 3),
             path("M0,-78 Q-24,-92 -20,-116 Q-4,-104 0,-84 Q2,-112 16,-124 Q24,-100 4,-78 Z", "#43a047"), s=s, r=r)
def cauliflower(x, y, s=1):
    return g(x, y, path("M-50,-34 Q-58,-4 0,0 Q58,-4 50,-34 Q26,-10 0,-12 Q-26,-10 -50,-34 Z", "#66bb6a"), circ(-22, -36, 20, "#fffde7"), circ(22, -36, 20, "#fff8e1"), circ(0, -50, 23, "#fffde7"), circ(0, -28, 20, "#fff8e1"),
             path("M-54,-46 Q-46,-12 -8,-4 Q-34,-4 -48,-16 Q-60,-28 -54,-46 Z M54,-46 Q46,-12 8,-4 Q34,-4 48,-16 Q60,-28 54,-46 Z", "#43a047"), s=s)
def cabbage(x, y, s=1):
    return g(x, y, circ(0, -36, 38, "#9ccc65"), path("M-38,-34 Q-30,-74 4,-74 Q-18,-50 -10,0 Q-38,-8 -38,-34 Z", "#7cb342"), path("M38,-34 Q34,-70 8,-74 Q24,-44 14,0 Q38,-8 38,-34 Z", "#8bc34a"), line("M2,-70 Q-6,-36 0,-4 M2,-44 L16,-56 M0,-26 L-14,-38", "#dcedc8", 3), s=s)
def greens(x, y, s=1):
    leaf = lambda a, c: g(0, 0, path("M0,0 C-30,-34 -26,-84 0,-104 C26,-84 30,-34 0,0 Z", c), line("M0,-4 L0,-90 M0,-34 L-12,-48 M0,-50 L12,-64", "#c5e1a5", 3), r=a)
    return g(x, y, leaf(-34, "#388e3c"), leaf(34, "#388e3c"), leaf(-14, "#43a047"), leaf(16, "#4caf50"), rect(-16, -14, 32, 12, "#8d6e63", 4), s=s)
def banana(x, y, s=1):
    return g(x, y, path("M-50,-44 C-40,-6 10,8 48,-20 C52,-24 48,-32 42,-28 C10,-14 -20,-26 -36,-56 Z", "#fdd835"), path("M-44,-62 C-30,-24 14,-16 46,-44 C50,-48 46,-54 40,-50 C12,-34 -14,-44 -28,-70 Z", "#ffeb3b"), path("M-54,-44 L-44,-74 L-26,-72 L-34,-54 Z", "#8d6e33"), s=s)
def egg(x, y, s=1, colour="#fff3e0"): return g(x, y, path("M0,0 C-20,0 -24,-18 -20,-30 C-16,-44 -8,-52 0,-52 C8,-52 16,-44 20,-30 C24,-18 20,0 0,0 Z", colour), path("M-10,-30 Q-8,-40 -2,-42", "none", "#ffffff", 4), s=s)
def fish(x, y, s=1, colour="#5aa9c9", belly="#d9eef5", flip=False):
    return g(x, y, path("M92,-34 L134,-62 Q124,-34 134,-6 Z", "#3f87a6"), path("M-90,-30 C-60,-72 40,-76 98,-34 C40,6 -60,6 -90,-30 Z", colour), path("M-86,-24 C-50,6 40,4 94,-32 C40,-14 -40,-14 -86,-24 Z", belly),
             path("M-14,-66 Q10,-92 44,-60 Z", "#3f87a6"), path("M-44,-58 Q-30,-32 -44,-8", "none", "#3f87a6", 4), circ(-64, -38, 7, "#ffffff"), circ(-65, -38, 4, "#17321b"),
             path("M-16,-46 q10,10 0,20 M8,-48 q10,10 0,20 M32,-46 q10,10 0,18", "none", "#8cc7de", 4), s=s, flip=flip)
def hen(x, y, s=1, body="#a5562a", dark="#7f3f1d", flip=False):
    return g(x, y, line("M-6,-24 L-6,0 M16,-24 L16,0 M-6,0 L-18,4 M-6,0 L4,4 M16,0 L6,4 M16,0 L28,4", "#f9a825", 5), path("M56,-84 Q92,-110 88,-62 Q80,-24 44,-28 Z", dark), path("M66,-92 Q104,-96 84,-54 Q70,-40 56,-44 Z", "#4e2a14"),
             path("M-44,-104 C-30,-70 10,-78 58,-78 C70,-30 34,-16 6,-18 C-34,-18 -50,-48 -44,-104 Z", body), path("M0,-62 Q34,-72 48,-50 Q34,-28 8,-36 Z", dark), circ(-46, -112, 19, body),
             path("M-56,-128 q-4,-16 6,-14 q4,-10 10,0 q10,-2 6,14 Z", "#e53935"), path("M-64,-112 L-80,-106 L-62,-102 Z", "#f9a825"), path("M-60,-98 q-4,14 4,14 q6,-4 4,-14 Z", "#e53935"), circ(-52, -115, 3.5, "#17120f"), s=s, flip=flip)
def basket(x, y, *goods, s=1, colour="#c8915f", dark="#a1683e", handle=False):
    return g(x, y, line("M-84,-74 Q0,-220 84,-74", dark, 11) if handle else "", *goods, path("M-104,-84 L104,-84 L82,0 L-82,0 Z", colour), line("M-96,-58 L96,-58 M-90,-34 L90,-34", dark, 6),
             line("M-62,-80 L-52,-4 M-30,-80 L-26,-4 M0,-80 L0,-4 M30,-80 L26,-4 M62,-80 L52,-4", "#b57f4f", 5), rect(-112, -96, 224, 18, dark, 9), s=s)
def crate(x, y, *goods, s=1): return g(x, y, *goods, rect(-96, -72, 192, 72, "#b9834f"), *(rect(-100, -72 + i * 26, 200, 20, "#d9a56c") for i in range(3)), rect(-100, -76, 14, 78, "#a06f3e"), rect(86, -76, 14, 78, "#a06f3e"), s=s)
def bag(x, y, s=1, colour="#e8c9a0", dark="#d3ab78", mark="#2e7d32"):
    return g(x, y, line("M-20,-92 Q-20,-120 0,-120 Q20,-120 20,-92", dark, 6), path("M-42,-96 L42,-96 L48,0 L-48,0 Z", colour), path("M42,-96 L48,0 L28,0 L26,-96 Z", dark), path("M-12,-30 C-20,-56 4,-68 16,-68 C18,-48 8,-30 -12,-30 Z", mark), s=s)
def sack(x, y, s=1, colour="#d8b98a", mark="#7cb342"):
    return g(x, y, path("M-46,-100 Q-62,-50 -54,0 L54,0 Q62,-50 46,-100 Q0,-88 -46,-100 Z", colour), path("M-46,-100 Q-54,-122 -34,-120 Q0,-128 34,-120 Q54,-122 46,-100 Q0,-90 -46,-100 Z", "#c5a26d"), circ(0, -48, 24, "#fff8e1"), path("M-10,-36 C-16,-56 2,-64 12,-64 C14,-48 6,-36 -10,-36 Z", mark), s=s)


# --- things
def pin(x, y, s=1, colour="#e53935", cls="oo-float"):
    return g(x, y, path("M0,0 C-34,-44 -42,-60 -42,-80 A42,42 0 0 1 42,-80 C42,-60 34,-44 0,0 Z", colour), circ(0, -80, 18, "#ffffff"), s=s, cls=cls)
def shield(x, y, s=1, colour="#2e7d32", light="#43a047"):
    return g(x, y, path("M0,0 C-70,-34 -88,-84 -88,-168 Q-36,-172 0,-200 Q36,-172 88,-168 C88,-84 70,-34 0,0 Z", colour), path("M0,-16 C-56,-46 -72,-88 -73,-156 Q-32,-160 0,-182 Z", light), s=s)
def lock(x, y, s=1): return g(x, y, line("M-24,-52 L-24,-74 A24,24 0 0 1 24,-74 L24,-52", "#cfd8dc", 11), rect(-38, -58, 76, 58, "#ffc107", 8), circ(0, -34, 8, "#7a5200"), rect(-3.5, -32, 7, 18, "#7a5200", 3), s=s)
def coin(x, y, s=1):
    return g(x, y, circ(0, 0, 34, "#f9a825"), circ(0, 0, 27, "#ffd54f"), line("M-13,-12 Q-6,-18 -4,-9 L-4,8 Q-3,16 6,15 Q15,13 14,2 M-12,-2 L8,-2", "#8a5a00", 5), s=s)
def note(x, y, s=1, r=0): return g(x, y, rect(-52, -28, 104, 56, "#66bb6a", 4), rect(-45, -21, 90, 42, "#a5d6a7", 3), circ(0, 0, 15, "#66bb6a"), line("M-6,-6 Q-2,-9 -2,-4 L-2,4 Q-1,8 3,7 Q7,6 7,1 M-6,0 L4,0", "#1b5e20", 2.5), s=s, r=r)
def phone(x, y, *screen, s=1, r=0): return g(x, y, rect(-58, -214, 116, 214, "#263238", 14), rect(-50, -200, 100, 182, "#ffffff", 4), rect(-14, -210, 28, 5, "#546e7a", 2.5), circ(0, -9, 5, "#546e7a"), *screen, s=s, r=r)
def clock(x, y, s=1): return g(x, y, circ(0, 0, 44, "#455a64"), circ(0, 0, 36, "#ffffff"), line("M0,-4 L0,-24 M0,0 L16,8", "#37474f", 6), circ(0, 0, 5, "#e53935"), s=s)
def tag(x, y, s=1, r=-18, colour="#e53935"): return g(x, y, path("M-70,-34 L40,-34 L74,0 L40,34 L-70,34 Z", colour), circ(46, 0, 8, "#ffffff"), circ(-44, -12, 9, "#ffffff"), circ(-12, 12, 9, "#ffffff"), line("M-46,18 L-10,-18", "#ffffff", 7), s=s, r=r)
def scale(x, y, s=1):
    return g(x, y, rect(-48, -12, 96, 12, "#5d4037", 4), rect(-6, -170, 12, 164, "#795548"), circ(0, -174, 11, "#ffb300"), line("M-90,-150 L90,-162", "#795548", 9), line("M-90,-150 L-116,-86 M-90,-150 L-64,-86 M90,-162 L64,-98 M90,-162 L116,-98", "#a1887f", 3),
             path("M-124,-86 L-56,-86 Q-90,-52 -124,-86 Z", "#ffb300"), path("M56,-98 L124,-98 Q90,-64 56,-98 Z", "#ffb300"), s=s)
def stall(x, y, s=1, colour="#e53935", goods=True):
    stripes = "".join(path(f"M{-130 + i * 52},-190 l26,0 l3,46 l-32,0 Z", colour) for i in range(5)) + "".join(path(f"M{-138 + i * 30.6:.1f},-144 a15.3,13 0 0 0 30.6,0 Z", colour if i % 2 == 0 else "#ffffff") for i in range(9))
    veg = "".join((tomato(-84, -62, .5), tomato(-54, -62, .5), tomato(-69, -84, .5), cabbage(-4, -62, .55), carrot(46, -58, .42, 0), carrot(62, -58, .42, 0), carrot(78, -58, .42, 0), banana(98, -62, .36))) if goods else ""
    return g(x, y, rect(-124, -186, 9, 186, "#8d6748"), rect(115, -186, 9, 186, "#8d6748"), rect(-124, -186, 248, 62, "#fff3e0"), path("M-134,-190 L134,-190 L138,-144 L-138,-144 Z", "#ffffff"), stripes, veg, rect(-132, -64, 264, 14, "#a06f3e"), rect(-124, -50, 248, 50, "#d9a56c"), line("M-122,-25 L122,-25", "#c08f55", 4), s=s)


# --- people
def person(x, y, s=1, top="#1e88e5", low="#6d4c41", dress="trousers", hat="", arms=((-52, -78), (52, -78)), hair=HAIR, skin=SKIN, extra="", flip=False, behind="", front=True):
    """About 205 high. `arms`: where the hands are."""
    c = [behind]
    if dress == "sari": c += [path("M-28,-96 L28,-96 L46,-6 Q0,6 -46,-6 Z", low), path("M-44,-20 Q0,-8 44,-20 L46,-6 Q0,6 -46,-6 Z", "#ffca28")]
    elif dress == "lungi": c += [ell(-14, -3, 13, 5, skin), ell(14, -3, 13, 5, skin), path("M-27,-92 L27,-92 L33,-12 Q0,-4 -33,-12 Z", low), path("M-10,-90 L-13,-12 M12,-90 L16,-12 M-29,-60 L29,-60 M-31,-34 L31,-34", "none", "#ffffff", 3, ' opacity=".35"')]
    else: c += [rect(-24, -92, 21, 88, low), rect(3, -92, 21, 88, low), ell(-16, -3, 16, 6, "#3e2723"), ell(16, -3, 16, 6, "#3e2723")]
    limbs = []
    for (hx, hy), sx in zip(arms, (-26, 26)):
        ex, ey = (sx + hx) / 2 + (-9 if sx < 0 else 9), (-136 + hy) / 2 + 9
        limbs.append(line(f"M{sx},-136 Q{n(ex)},{n(ey)} {hx},{hy}", skin, 12) + line(f"M{sx},-136 Q{n((sx + ex) / 2)},{n((-136 + ey) / 2 + 4)} {n((sx + 2 * ex + hx) / 4)},{n((-136 + 2 * ey + hy) / 4)}", top, 17) + circ(hx, hy, 8, skin))
    if not front: c += limbs
    c += [rect(-8, -160, 16, 20, SKIN_DARK), path("M-31,-140 Q-22,-150 0,-150 Q22,-150 31,-140 L27,-84 L-27,-84 Z", top)]
    if dress == "sari": c += [path("M-31,-140 Q-22,-150 -8,-150 L28,-92 L27,-84 L-2,-84 Z", low), line("M-10,-149 L27,-90", "#ffca28", 5), circ(0, -196, 13, hair), path("M-22,-172 Q-28,-204 0,-204 Q28,-204 22,-172 Q24,-154 14,-152 L-14,-152 Q-24,-154 -22,-172 Z", hair)]
    c += [ell(0, -174, 19, 22, skin)]
    c += [path("M-19,-176 Q-20,-198 0,-198 Q20,-198 19,-176 Q12,-190 0,-190 Q-12,-190 -19,-176 Z", hair)]
    c += [circ(-7, -173, 2.3, "#2d1e17"), circ(7, -173, 2.3, "#2d1e17"), line("M-6,-163 Q0,-158 6,-163", "#8a4b2a", 2.5)]
    if hat == "mathal": c += [path("M-46,-184 Q0,-236 46,-184 Q0,-172 -46,-184 Z", "#e0b362"), line("M-30,-186 Q0,-222 30,-186 M-13,-183 L0,-210 L13,-183", "#b98936", 2.5)]
    if hat == "helmet": c += [path("M-24,-176 Q-26,-206 0,-206 Q26,-206 24,-176 Q24,-186 14,-188 L-14,-188 Q-24,-186 -24,-176 Z", "#2e7d32"), rect(-20, -190, 40, 6, "#1b5e20", 3)]
    if hat == "cap": c += [path("M-20,-182 Q-20,-204 0,-204 Q20,-204 20,-182 Z", "#2e7d32"), rect(-22, -186, 44, 7, "#1b5e20", 3.5)]
    if "gamcha" in extra: c += [path("M-22,-150 Q0,-136 22,-150 L26,-142 Q0,-126 -26,-142 Z", "#e53935"), path("M12,-140 L22,-143 L25,-104 L13,-104 Z", "#e53935"), line("M14,-130 L23,-130 M14,-118 L24,-118", "#ffffff", 2.5)]
    if front: c += limbs
    return g(x, y, *c, s=s, flip=flip)
def rider(x, y, s=1, box="#2e7d32", cls="oo-ride", flip=False):
    """Scooter with a big box and the rider, seen from the side, going right. About 330 wide."""
    wheel = lambda cx: circ(cx, -30, 30, "#2f3b42") + circ(cx, -30, 17, "#b0bec5") + circ(cx, -30, 6, "#546e7a")
    parts = [wheel(-96), wheel(104),
             path("M-142,-62 Q-138,-108 -96,-108 L10,-108 L22,-62 Q24,-44 6,-44 L-56,-44 Q-60,-74 -96,-74 Q-126,-74 -142,-62 Z", "#ef6c00"), path("M0,-62 L62,-62 L78,-168 L96,-164 L92,-96 Q128,-86 138,-44 L122,-46 Q112,-70 86,-68 L74,-44 L0,-44 Z", "#fb8c00"),
             rect(-86, -124, 92, 18, "#4e342e", 8), circ(98, -146, 11, "#fff59d"), line("M78,-172 L58,-184", "#37474f", 8),
             rect(-160, -232, 104, 104, box, 6), rect(-160, -232, 104, 20, "#1b5e20", 6), path("M-124,-150 C-138,-190 -110,-204 -88,-206 C-86,-176 -98,-154 -124,-150 Z", "#ffffff"), line("M-122,-152 Q-112,-178 -96,-196", box, 4),
             path("M-34,-128 L18,-128 Q42,-126 44,-104 L48,-60 L26,-60 L20,-98 L-30,-98 Z", "#37474f"), ell(42, -54, 20, 9, "#212121"),
             path("M-38,-126 Q-44,-196 -14,-210 Q14,-214 22,-190 L20,-124 Z", "#43a047"), rect(-14, -224, 18, 22, SKIN_DARK),
             ell(0, -240, 20, 22, SKIN), path("M-25,-236 Q-28,-272 0,-272 Q26,-272 25,-244 L10,-252 L-8,-250 L-10,-232 Z", "#c62828"), path("M8,-254 L27,-250 L26,-236 L12,-238 Z", "#b3e5fc"), circ(12, -234, 2.4, "#2d1e17"), line("M8,-225 Q13,-223 16,-227", "#8a4b2a", 2.5),
             line("M0,-192 Q18,-150 58,-178", SKIN, 13), line("M0,-192 Q8,-168 24,-164", "#43a047", 18), circ(58, -179, 8, SKIN)]
    return g(x, y, *parts, s=s, flip=flip, cls=cls)




# --- more things
def magnifier(x, y, *seen, s=1, r=40): return g(x, y, g(0, 0, rect(-9, 74, 18, 92, "#6d4c41", 9), r=-r), circ(0, 0, 84, "#455a64"), circ(0, 0, 72, "#e3f4fb"), *seen, path("M-50,-20 Q-42,-48 -14,-54", "none", "#ffffff", 8), s=s)
def big_leaf(x, y, s=1, r=0, colour="#66bb6a", dark="#2e7d32", spots=()):
    marks = "".join(circ(a, b, c * 1.5, "#d4c27a") + circ(a, b, c, "#5d4326") for a, b, c in spots)
    return g(x, y, path("M0,0 C-90,-60 -110,-190 0,-300 C110,-190 90,-60 0,0 Z", colour), path("M0,0 C90,-60 110,-190 0,-300 Z", "#57ad5c"), line("M0,30 L0,-280 M0,-50 L-50,-96 M0,-50 L50,-96 M0,-110 L-62,-160 M0,-110 L62,-160 M0,-170 L-46,-214 M0,-170 L46,-214", dark, 6), marks, s=s, r=r)
def coins(x, y, count=5, s=1): return g(x, y, *(ell(0, -8 - i * 14, 38, 13, "#f57f17") + rect(-38, -14 - i * 14, 76, 6, "#f57f17") + ell(0, -14 - i * 14, 38, 13, "#ffd54f") + ell(0, -14 - i * 14, 26, 8, "#ffca28") for i in range(count)), s=s)
def arrow_up(x, y, s=1, colour="#43a047"): return g(x, y, path("M-22,0 L-22,-70 L-52,-70 L0,-134 L52,-70 L22,-70 L22,0 Z", colour), s=s)
def fridge(x, y, s=1):
    return g(x, y, rect(-90, -330, 180, 324, "#90a4ae", 8), rect(-80, -320, 160, 304, "#eaf6fb", 4), rect(90, -330, 26, 324, "#b0bec5", 6), rect(-84, -6, 24, 10, "#546e7a"), rect(60, -6, 24, 10, "#546e7a"), *(rect(-80, yy, 160, 7, "#9fc6d6") for yy in (-232, -148, -74)),
             greens(-36, -232, .68), cauliflower(40, -232, .62), fish(0, -152, .56), rect(-72, -194, 0, 0, "#fff"), carrot(-46, -80, .5), carrot(-22, -80, .5), cabbage(34, -76, .74), tomato(-50, -20, .62), tomato(-6, -20, .62), tomato(40, -20, .62), s=s)
def jar(x, y, s=1): return g(x, y, greens(0, -34, .8), path("M-28,-66 L28,-66 L24,0 L-24,0 Z", "#cfeaf5", None, 0, ' opacity=".85"'), path("M-26,-36 L26,-36 L24,0 L-24,0 Z", "#8fd3f4"), s=s)
def onion(x, y, s=1): return g(x, y, path("M0,-62 Q8,-46 22,-40 C42,-28 34,0 0,0 C-34,0 -42,-28 -22,-40 Q-8,-46 0,-62 Z", "#b0457b"), line("M0,-44 L0,-6 M-14,-36 Q-22,-20 -12,-6 M14,-36 Q22,-20 12,-6", "#d98ab0", 3), s=s)
def garlic(x, y, s=1): return g(x, y, path("M0,-56 Q6,-42 18,-36 C34,-26 28,0 0,0 C-28,0 -34,-26 -18,-36 Q-6,-42 0,-56 Z", "#f5efe6"), line("M0,-40 L0,-4 M-12,-32 Q-16,-16 -8,-4 M12,-32 Q16,-16 8,-4", "#d7ccc8", 3), s=s)
def syringe(x, y, s=1, r=0): return g(x, y, line("M0,0 L0,40", "#90a4ae", 4), rect(-14, -110, 28, 110, "#e1f5fe", 4), rect(-14, -64, 28, 64, "#4fc3f7", 4), line("M-14,-88 L-4,-88 M-14,-66 L-4,-66 M-14,-44 L-4,-44 M-14,-22 L-4,-22", "#546e7a", 3), rect(-22, -118, 44, 10, "#546e7a", 4), rect(-5, -156, 10, 40, "#78909c"), rect(-18, -164, 36, 10, "#546e7a", 4), s=s, r=r)
def vial(x, y, s=1): return g(x, y, rect(-22, -70, 44, 70, "#e1f5fe", 6), rect(-22, -40, 44, 40, "#81d4fa", 6), rect(-16, -86, 32, 18, "#ef5350", 3), rect(-22, -52, 44, 22, "#ffffff"), rect(-3, -50, 6, 18, "#2e7d32"), rect(-9, -44, 18, 6, "#2e7d32"), s=s)
def coop(x, y, s=1): return g(x, y, rect(-110, -130, 220, 130, "#d9a56c"), path("M-132,-126 L0,-206 L132,-126 Z", "#b85c38"), line("M-110,-88 L110,-88 M-110,-44 L110,-44", "#c08f55", 4), path("M-34,0 L-34,-60 A34,34 0 0 1 34,-60 L34,0 Z", "#5d4037"), circ(0, -150, 13, "#5d4037"), s=s)
def newspaper(x, y, s=1, r=0): return g(x, y, rect(-104, -250, 216, 250, "#cfd8dc"), rect(-112, -258, 216, 250, "#ffffff"), rect(-94, -240, 180, 24, "#2e7d32"), rect(-94, -204, 84, 76, "#8fd3f4"), path("M-94,-128 L-94,-150 Q-60,-176 -10,-146 L-10,-128 Z", "#7cb342"), circ(-32, -186, 9, "#ffd54f"), *(rect(4, -204 + i * 17, 82 if i % 2 == 0 else 62, 7, "#b0bec5") for i in range(5)), *(rect(-94, -110 + i * 17, 180 if i % 3 else 140, 7, "#cfd8dc") for i in range(5)), s=s, r=r)
def megaphone(x, y, s=1, r=-14): return g(x, y, path("M-40,-22 L70,-70 L70,70 L-40,22 Z", "#ef6c00"), rect(-74, -24, 40, 48, "#ffb74d", 6), ell(70, 0, 15, 70, "#ffcc80"), path("M-60,24 L-36,24 L-26,66 L-50,66 Z", "#e65100"), line("M100,-34 L126,-50 M106,0 L138,0 M100,34 L126,50", "#ef6c00", 8), s=s, r=r)
def coldbox(x, y, s=1): return g(x, y, rect(-70, -100, 140, 100, "#1e88e5", 6), rect(-76, -116, 152, 26, "#e3f2fd", 6), line("M0,-78 L0,-18 M-26,-63 L26,-33 M26,-63 L-26,-33", "#ffffff", 6), rect(-20, -128, 40, 12, "#90a4ae", 5), s=s)
def egg_tray(x, y, s=1, count=5): return g(x, y, *(egg(-60 + i * 30, -10, .74, "#fff3e0" if i % 2 else "#f5cfa5") for i in range(count)), path("M-82,-24 L82,-24 L74,0 L-74,0 Z", "#8d9ea7"), *(path(f"M{-74 + i * 30},-24 q14,16 28,0 Z", "#78909c") for i in range(count)), s=s)
def pot(x, y, s=1): return g(x, y, path("M-30,-66 Q-52,-30 -30,0 L30,0 Q52,-30 30,-66 Z", "#b5653a"), ell(0, -66, 32, 9, "#8f4a26"), rect(-24, -80, 48, 14, "#c67648", 5), s=s)
def bowl(x, y, *goods, s=1, colour="#1e88e5"): return g(x, y, *goods, path("M-110,-70 L110,-70 Q100,0 40,0 L-40,0 Q-100,0 -110,-70 Z", colour), rect(-118, -80, 236, 16, "#64b5f6" if colour == "#1e88e5" else "#ffb74d", 8), s=s)
def rain(x, y, w, h, colour="#7fb2cf", step=70): return g(x, y, line(" ".join(f"M{i * step + (j % 2) * step // 2},{j * step} l-10,34" for j in range(h // step) for i in range(w // step)), colour, 5))
def building(x, y, s=1, wall="#90a4ae", rows=5, glass="#e1f5fe"): return g(x, y, rect(-60, -40 - rows * 44, 120, 40 + rows * 44, wall), *(rect(-42 + c * 32, -30 - (r + 1) * 44 + 14, 20, 24, glass) for r in range(rows) for c in range(3)), rect(-14, -34, 28, 34, "#5d4037"), s=s)
def compost(x, y, s=1): return g(x, y, rect(-130, -170, 260, 170, "#8d6748"), path("M-118,-164 L118,-164 L118,-118 Q60,-106 0,-120 Q-60,-132 -118,-118 Z", "#e6c35c"), path("M-118,-124 Q-60,-136 0,-124 Q60,-110 118,-122 L118,-80 Q40,-66 -20,-82 Q-70,-92 -118,-80 Z", "#7cb342"), path("M-118,-84 Q-60,-96 -10,-84 Q50,-70 118,-84 L118,-8 L-118,-8 Z", "#4e342e"), *(circ(a, b, 4, "#795548") for a, b in ((-90, -50), (-40, -30), (20, -56), (70, -34), (96, -60), (-66, -20))),
             path("M-124,-160 Q-90,-206 -40,-180 Q0,-214 50,-184 Q96,-200 124,-160 Z", "#8bc34a"), path("M-60,-172 q-6,-30 20,-34 q4,26 -20,34 M40,-176 q22,-24 40,-6 q-18,20 -40,6", "#558b2f"), rect(-138, -176, 16, 180, "#6d4c33"), rect(122, -176, 16, 180, "#6d4c33"), s=s)
def warning(x, y, s=1): return g(x, y, path("M0,-104 L62,0 L-62,0 Z", "#ffc107", "#ffc107", 14), rect(-6, -72, 12, 40, "#4e342e", 5), circ(0, -14, 7, "#4e342e"), s=s)
def thermometer(x, y, s=1): return g(x, y, rect(-14, -150, 28, 130, "#ffffff", 14), circ(0, -20, 24, "#ffffff"), circ(0, -20, 16, "#1e88e5"), rect(-6, -80, 12, 64, "#1e88e5", 6), line("M22,-130 L34,-130 M22,-104 L34,-104 M22,-78 L34,-78", "#78909c", 4), s=s)
def check(x, y, s=1, colour="#2e7d32"): return g(x, y, circ(0, 0, 30, colour), line("M-13,1 L-4,11 L14,-10", "#ffffff", 8), s=s)


# --- pictures of the articles: 1200 × 800; the subject stands between y 150 and 700, because the article page cuts a wide strip out of it
def land(sky="#cdeaf7", far="#a9d79a", mid="#8cc765", near="#6fae45", ground=610, *more):
    return rect(0, 0, 1200, 800, sky) + path(f"M0,{ground - 90} Q200,{ground - 190} 430,{ground - 90} T860,{ground - 100} T1200,{ground - 130} L1200,800 L0,800 Z", far) + \
        path(f"M0,{ground - 30} Q300,{ground - 110} 620,{ground - 30} T1200,{ground - 50} L1200,800 L0,800 Z", mid) + "".join(more) + path(f"M0,{ground} Q600,{ground - 26} 1200,{ground} L1200,800 L0,800 Z", near)
def room(wall="#fdeccd", floor="#d8a76a", ground=640, dots="#f8dfb4"):
    return rect(0, 0, 1200, 800, wall) + "".join(circ(60 + i * 120 + (j % 2) * 60, 60 + j * 100, 9, dots) for i in range(10) for j in range(6)) + rect(0, ground, 1200, 800 - ground, floor) + rect(0, ground, 1200, 12, "#4e342e").replace("/>", ' opacity=".18"/>')
def road(y, h=120): return rect(0, y, 1200, h, "#6b7a83") + rect(0, y, 1200, 8, "#8b9aa3") + "".join(rect(30 + i * 170, y + h / 2 - 5, 90, 10, "#e8eef1") for i in range(8))

FARMER = dict(top="#ffb74d", low="#5e35b1", dress="lungi", hat="mathal", extra="gamcha")
WOMAN = dict(top="#ad1457", low="#d81b60", dress="sari")

def welcome():
    return land() + sun(1080, 130, 52) + cloud(420, 170, 1.1) + cloud(820, 120, .8) + tree(70, 600, 1.7) + stall(300, 660, 1.75, goods=False) + person(258, 655, 1.13, **FARMER, arms=((-58, -96), (58, -146))) + \
        stall_front(300, 660, 1.75) + rider(690, 700, 1.05) + hut(1010, 640, 1.75, "#fff3e0", "#c0563a") + person(1010, 690, 1.45, **WOMAN, arms=((-62, -150), (46, -90))) + pin(1010, 390, .9)
def stall_front(x, y, s): return g(x, y, tomato(-98, -62, .48), tomato(-70, -62, .48), tomato(-84, -84, .46), cabbage(28, -62, .52), carrot(62, -58, .42), carrot(77, -58, .42), banana(102, -62, .34), rect(-132, -64, 264, 14, "#a06f3e"), rect(-124, -50, 248, 50, "#d9a56c"), line("M-122,-25 L122,-25", "#c08f55", 4), s=s)

def cart_keeps():
    rows = "".join(rect(-40, -186 + i * 42, 80, 34, "#f1f8e9", 4) + piece + rect(-4, -178 + i * 42, 36, 6, "#90a4ae", 3) + rect(-4, -166 + i * 42, 22, 6, "#43a047", 3) for i, piece in enumerate((tomato(-22, -156, .42), carrot(-22, -112, .28), greens(-22, -72, .26))))
    return room("#e3f0fb", "#9cc4b8", 650, "#d0e4f5") + phone(330, 700, rows, rect(-40, -56, 80, 26, "#2e7d32", 4), s=2.5) + \
        basket(800, 690, tomato(-62, -78, 1), cauliflower(10, -80, 1.05), carrot(70, -62, .9), greens(-20, -92, .9), s=1.75) + circ(980, 270, 118, "#ffffff") + clock(980, 270, 2.3) + lock(610, 690, 1.25)
def offers():
    return room("#fff0d6", "#e0a76a", 640, "#ffe2b3") + stall(470, 690, 2.45, "#ef6c00") + tag(930, 250, 1.6) + tag(150, 210, 1.05, 16, "#2e7d32") + tag(1040, 450, 1, 8, "#fb8c00") + coins(880, 690, 7, 1.35) + coins(990, 700, 4, 1.35) + coins(1090, 694, 2, 1.35)
def keep_fresh():
    return room("#e6f3ee", "#c99a66", 660, "#d3eae1") + fridge(330, 716, 1.75) + rect(540, 420, 560, 16, "#a06f3e") + rect(580, 436, 16, 40, "#8d5f33") + rect(1044, 436, 16, 40, "#8d5f33") + jar(640, 420, 1.35) + onion(780, 420, 1.35) + onion(864, 420, 1.2) + garlic(944, 420, 1.25) + garlic(1016, 420, 1.1) + \
        crate(760, 720, potato(-56, -64), potato(6, -64), potato(60, -64), potato(-24, -88), potato(34, -90), s=1.6) + tomato(990, 720, 1.4) + tomato(1080, 720, 1.4)
def winter():
    fog = lambda y, x, w: rect(x, y, w, 26, "#ffffff", 13).replace("/>", ' opacity=".55"/>')
    return land("#dfeaf0", "#c0d9c4", "#a5cc92", "#86b663", 600) + sun(960, 190, 50) + palm(170, 610, 2) + pot(196, 332, .7) + palm(1090, 600, 1.7) + pot(1112, 366, .6) + hut(860, 560, 1.1) + fog(330, 240, 420) + fog(380, 620, 500) + fog(430, 60, 380) + fog(470, 560, 420) + \
        "".join(cabbage(90 + i * 96, 650, .9) for i in range(4)) + basket(620, 740, cauliflower(-56, -82, 1.15), tomato(56, -80, 1.05), carrot(8, -66, 1), carrot(26, -62, .95, 14), greens(-6, -96, .8), s=1.8) + cauliflower(940, 740, 1.5) + carrot(1070, 744, 1.3, 70) + tomato(240, 748, 1.2) + pot(400, 748, 1.35)
def blight():
    soil = path("M0,610 Q600,590 1200,610 L1200,800 L0,800 Z", "#8d6748")
    return land("#d5e5ea", "#b5cfb4", "#94bd7c", "#7ba95a", 590) + soil + cloud(240, 190, 1.3, "#f3f8fa") + cloud(960, 160, 1.1, "#f3f8fa") + "".join(potato(x, y, s, "#d6a867") for x, y, s in ((180, 720, 1.2), (290, 760, 1), (380, 700, 1.1))) + \
        big_leaf(170, 620, 1.05, -26, "#7cb342", "#33691e", ((-34, -120, 15), (30, -170, 18), (22, -86, 11))) + big_leaf(330, 620, 1.2, 14, "#8bc34a", "#33691e", ((-30, -180, 20), (34, -120, 16), (-10, -90, 11), (24, -230, 12))) + \
        line("M1010,620 L1010,250", "#33691e", 12) + big_leaf(1010, 420, .55, 70, "#66bb6a", "#2e7d32", ((20, -120, 20),)) + big_leaf(1010, 360, .5, -66) + tomato(960, 520, 1.5) + tomato(1064, 580, 1.5) + circ(1080, 540, 15, "#5d4326") + circ(1050, 562, 8, "#5d4326") + \
        magnifier(690, 360, g(0, 0, circ(-22, 10, 38, "#d4c27a"), circ(-22, 10, 26, "#5d4326"), circ(34, -26, 24, "#d4c27a"), circ(34, -26, 15, "#5d4326"), circ(26, 38, 13, "#5d4326")), s=1.9).replace("#e3f4fb", "#7cb342")
def blast():
    eye = lambda x, y, s, r: g(x, y, path("M-46,0 Q0,-30 46,0 Q0,30 -46,0 Z", "#6d4c2b"), path("M-28,0 Q0,-16 28,0 Q0,16 -28,0 Z", "#cfd8dc"), s=s, r=r)
    return land("#d7ecf5", "#bfdca0", "#a5cf6d", "#8dbf4a", 600) + sun(170, 160) + cloud(560, 160, 1) + "".join(paddy(20 + i * 88, 640 + (i % 2) * 34, 1.7 + (i % 3) * .12, "#7cb342" if i % 2 else "#8bc34a") for i in range(14)) + person(250, 720, 1.9, **FARMER, arms=((-58, -90), (70, -150))) + \
        g(560, 740, path("M0,0 Q-20,-260 150,-520 Q90,-230 40,0 Z", "#66bb6a"), line("M14,0 Q10,-250 148,-512", "#2e7d32", 6), eye(24, -150, .55, -74), eye(48, -250, .62, -70)) + magnifier(860, 370, path("M-70,40 L40,-72 L70,-40 L-40,72 Z", "#81c784"), eye(0, 0, 1.1, -45), s=1.95)
def pond():
    return land("#cbe6f3", "#b0d6a2", "#93c572", "#7cb25a", 440) + sun(1050, 120, 44) + cloud(330, 130, 1.1) + tree(90, 430, 1.4) + tree(1130, 440, 1.2) + hut(900, 430, 1) + \
        path("M60,560 Q40,440 330,440 L960,430 Q1180,440 1150,580 Q1120,760 600,760 Q90,760 60,560 Z", "#4fa9cf") + path("M90,580 Q70,470 340,466 L950,456 Q1140,470 1116,580 Q1080,730 600,730 Q120,730 90,580 Z", "#64bbdd") + line("M200,520 q30,-14 60,0 M900,500 q30,-14 60,0 M520,490 q30,-14 60,0", "#c5e8f5", 6) + \
        fish(600, 640, 1.5) + fish(330, 690, .95, "#e58b4a", "#fbe3cf") + fish(900, 660, 1.05, "#7e9aa8", "#e3ecef", flip=True) + person(290, 470, 1.5, **FARMER, arms=((-54, -84), (76, -110))) + "".join(circ(x, y, 5, "#8d5f33") for x, y in ((424, 320), (446, 350), (462, 392), (440, 420), (480, 452), (430, 470))) + thermometer(1040, 560, 1.4)
def poultry():
    return land("#fdeecb", "#c9dd9f", "#a7cc74", "#8fbc55", 600) + sun(1080, 140) + coop(250, 640, 1.75) + fence(840, 620, 11, 1.1) + hen(300, 720, 1.5) + hen(560, 700, 1.75, "#c4713a", "#96491f", flip=True) + shield(860, 690, 1.75) + syringe(830, 540, 1.35, 30) + vial(910, 610, 1.35) + \
        egg(130, 730, 1) + egg(172, 738, 1, "#f5cfa5") + "".join(g(x, y, circ(0, -22, 22, "#ffd54f"), circ(-16, -46, 14, "#ffd54f"), path("M-28,-48 l-14,6 l14,4 Z", "#f57c00"), circ(-20, -49, 2.6, "#2d1e17"), line("M-6,0 L-6,8 M8,0 L8,8", "#f57c00", 4)) for x, y in ((430, 742), (690, 744)))
def harvest():
    return land("#ffe9c9", "#cfdf9f", "#aecb72", "#8fb653", 600) + sun(160, 210, 62) + tree(1130, 590, 1.5) + "".join(plant(40 + i * 92, 630, 1) for i in range(13)) + person(300, 730, 2.05, **WOMAN, arms=((-60, -92), (66, -118))) + crate(560, 740, *(tomato(-62 + i * 42, -62, .86) for i in range(4)), *(tomato(-40 + i * 42, -92, .8) for i in range(3)), s=1.55) + \
        bag(800, 740, 1.75) + bag(930, 744, 1.45, "#f0d8b6", "#dcb98a") + rect(752, 588, 74, 34, "#ffffff", 3) + line("M762,600 L816,600 M762,611 L796,611", "#90a4ae", 5) + scale(1066, 740, .88)
def photos():
    return room("#f3ecfa", "#caa06c", 640, "#e6daf4") + bowl(790, 700, *(tomato(-62 + i * 42, -66, .95) for i in range(4)), *(tomato(-42 + i * 42, -100, .9) for i in range(3)), s=2) + g(330, 700, phone(0, 0, rect(-50, -200, 100, 150, "#fff3e0"), bowl(0, -70, *(tomato(-62 + i * 42, -66, .95) for i in range(4)), *(tomato(-42 + i * 42, -100, .9) for i in range(3)), s=.4), line("M-42,-176 l0,-14 l14,0 M42,-176 l0,-14 l-14,0 M-42,-78 l0,14 l14,0 M42,-78 l0,14 l-14,0", "#ef6c00", 4), circ(0, -34, 11, "#ef6c00"), circ(0, -34, 7, "#ffffff")), s=2.55) + \
        tag(1040, 270, 1.35, -14, "#2e7d32") + sun(610, 170, 44) + coin(1080, 420, 1.2)
def compost_heap():
    return land("#d8eedb", "#b6d69a", "#98c46e", "#7fb04f", 610) + tree(1080, 600, 2) + cloud(300, 170, 1.1) + compost(620, 710, 1.95) + person(210, 730, 2, **FARMER, arms=((-56, -90), (62, -140))) + line("M336,740 L336,360", "#8d6748", 12) + line("M306,360 L366,360 M306,360 L306,310 M336,360 L336,304 M366,360 L366,310", "#78909c", 9) + sack(990, 730, 1.45) + plant(1110, 740, 1.4)
def carry():
    return land("#d3e9f8", "#b7d5a8", "#9cc77c", "#83b35f", 600) + building(110, 600, 1.4, "#a9b8c0", 5) + building(260, 600, 1.2, "#c3b3a2", 4) + building(1110, 600, 1.5, "#a9b8c0", 4) + road(640, 160) + \
        g(560, 700, path("M-230,-400 L-250,-470 L250,-470 L230,-400 Z", "#256b2a"), rect(-230, -400, 460, 400, "#2e7d32", 10), rect(-196, -372, 392, 344, "#f4fbf4", 4), rect(-196, -206, 392, 10, "#a5d6a7"), sack(-120, -28, 1.05), crate(76, -28, potato(-50, -64), potato(10, -64), potato(56, -62), s=1.05), egg_tray(-84, -206, 1.2), tomato(66, -206, 1.1), tomato(136, -206, 1.1), banana(100, -272, .8)) + coldbox(950, 720, 1.75) + check(860, 260, 1.7)
def fog_rain():
    fog = lambda y, x, w: rect(x, y, w, 34, "#ffffff", 17).replace("/>", ' opacity=".4"/>')
    return rect(0, 0, 1200, 800, "#a9bcc6") + path("M0,520 Q300,420 640,520 T1200,490 L1200,800 L0,800 Z", "#8fa7a2") + tree(130, 580, 1.8, "#6f9b80", "#5f8a70") + tree(1080, 580, 1.6, "#6f9b80", "#5f8a70") + cloud(300, 170, 1.7, "#dce6eb") + cloud(830, 150, 2, "#cfdbe1") + road(600, 200) + \
        path("M700,462 L1200,360 L1200,690 L700,486 Z", "#fff6c2", None, 0, ' opacity=".6"') + rider(520, 720, 1.7) + fog(430, 60, 460) + fog(500, 700, 420) + rain(40, 200, 1180, 420, "#e3eef3", 90) + warning(1010, 420, 1.35)
def earn():
    return land("#fff0d2", "#d5e3a8", "#b4d07c", "#93bd58", 610) + sun(140, 170) + building(1090, 600, 1.3, "#d1c1a8", 4, "#fff8e1") + tree(930, 600, 1.2) + road(650, 150) + rider(330, 740, 1.65) + coins(640, 740, 3, 1.6) + coins(770, 740, 6, 1.6) + coins(900, 740, 10, 1.6) + arrow_up(1050, 740, 1.6) + clock(640, 330, 1.7) + coin(790, 440, 1.2)
def cash():
    return land("#dff0f7", "#bfdcae", "#a2cc80", "#88b862", 610) + hut(980, 620, 2.2, "#fff3e0", "#c0563a") + tree(80, 600, 1.8) + person(400, 720, 2.35, top="#43a047", low="#37474f", hat="helmet", arms=((-46, -104), (92, -118))) + person(790, 720, 2.35, top="#1e88e5", low="#5d4037", arms=((-86, -120), (50, -88))) + \
        note(594, 440, 1.5, -8) + bag(500, 724, 1.35) + check(596, 230, 1.7) + coins(1090, 740, 5, 1.4)
def news(): return room("#e2f1e6", "#9cc4a3", 650, "#d0e8d6") + newspaper(430, 710, 1.95, -4) + megaphone(860, 390, 2) + plant(1090, 700, 2)
def health():
    return room("#eaf6e4", "#d8a76a", 640, "#d9eece") + bowl(560, 700, greens(-30, -84, .95), greens(74, -64, .8), carrot(4, -58, 1.05, -8), carrot(26, -58, 1, 8), cauliflower(58, -56, .9), tomato(-70, -62, 1.05), tomato(-26, -60, .9), s=2.5) + banana(990, 700, 2) + egg(170, 716, 1.7) + egg(236, 724, 1.6, "#f5cfa5") + tomato(950, 730, 1.3)

ARTICLES = {"welcome-to-organic-option": welcome, "your-cart-now-keeps-your-products": cart_keeps, "how-to-find-the-best-offers": offers, "keep-vegetables-fresh-longer": keep_fresh, "what-is-in-season-in-winter": winter,
            "late-blight-of-potato-and-tomato": blight, "rice-blast-early-signs": blast, "fish-pond-care-in-winter": pond, "protect-poultry-from-newcastle": poultry, "harvest-and-pack-for-delivery": harvest, "photos-and-prices-that-sell": photos,
            "compost-from-farm-waste": compost_heap, "carry-fresh-food-safely": carry, "ride-safely-in-fog-and-rain": fog_rain, "earn-more-with-every-shift": earn, "cash-on-delivery-step-by-step": cash}
CATEGORIES = {"news": news, "offers": offers, "health": health, "plant_disease": blight, "farming_tips": harvest, "agri_inputs": compost_heap, "farmer_aid": pond, "delivery_tips": carry, "rider_earnings": earn, "rider_guide": fog_rain}
def svg(body, w=1200, h=800): return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">{body}</svg>'


# ------------------------------------------------------------------ picture and upload

def picture(scene):
    """The scene as JPEG."""
    import pymupdf
    from PIL import Image
    page = pymupdf.open(stream=svg(scene()).encode(), filetype="svg")[0]
    pixels = page.get_pixmap(matrix=pymupdf.Matrix(WIDTH / 1200, WIDTH / 1200))
    out = io.BytesIO()
    Image.open(io.BytesIO(pixels.tobytes("png"))).convert("RGB").save(out, "JPEG", quality=90, optimize=True)
    return out.getvalue()


def save(folder):
    os.makedirs(folder, exist_ok=True)
    for name, scene in {**ARTICLES, **{f"category-{c}": s for c, s in CATEGORIES.items()}}.items():
        with open(os.path.join(folder, f"{name}.jpg"), "wb") as f: f.write(picture(scene))
    print(f"{len(ARTICLES) + len(CATEGORIES)} pictures in {folder}")


def upload(call, token, name, content):
    line = "----cover" + uuid.uuid4().hex
    raw = f'--{line}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: image/jpeg\r\n\r\n'.encode() + content + f"\r\n--{line}--\r\n".encode()
    return call("POST", "AdminContent/UploadBlogCover", raw=raw, content_type=f"multipart/form-data; boundary={line}", token=token)


def seed(redraw):
    from e2e_common import admin_login, call, check
    A = admin_login()
    items, page = [], 1
    while True:
        result = call("POST", "AdminContent/Blogs", {"pageIndex": page, "pageSize": 100}, token=A)
        items += result["items"]
        if not result.get("hasNextPage"): break
        page += 1
    drawn = 0
    for item in items:
        if item.get("coverImageUrl") and not (redraw and item["slug"] in ARTICLES): continue
        blog = call("GET", f"AdminContent/Blog/{item['id']}", token=A)
        scene = ARTICLES.get(blog["slug"]) or CATEGORIES[blog["category"]]
        blog["coverImageUrl"] = upload(call, A, f"{blog['slug']}.jpg", picture(scene))
        fields = ("id", "titleEn", "titleBn", "summaryEn", "summaryBn", "contentEn", "contentBn", "coverImageUrl", "category", "branch", "audience", "status")
        call("POST", "AdminContent/UpsertBlog", {k: blog.get(k) for k in fields}, token=A)
        drawn += 1
        print(f"  {blog['slug']}: {scene.__name__}", flush=True)
    print(f"{len(items)} articles, {drawn} new pictures")

    # What a reader gets: every published article has a picture, and it can be loaded.
    seen = {}
    for audience in ("customer", "farmer", "rider"):
        for b in call("POST", "PublicContent/Blogs", {"audience": audience, "pageSize": 100})["items"]: seen[b["slug"]] = b.get("coverImageUrl")
    check("every published article has a picture", all(seen.values()), f"{len(seen)} articles")
    for url in seen.values():
        with urllib.request.urlopen(url, timeout=30) as r: assert r.status == 200 and r.headers["Content-Type"].startswith("image/"), url
    check("every picture can be loaded", True)


if __name__ == "__main__":
    if "--save" in sys.argv: save(sys.argv[sys.argv.index("--save") + 1])
    elif len(sys.argv) < 2: raise SystemExit(__doc__)
    else: seed("--redraw" in sys.argv)
