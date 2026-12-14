"""
Bouwt de bibliotheek-assets (categorie "Library"): boekenkasten (boeken zijn in het kastmesh gebakken),
leestafel, bureaulamp, balie, boekenkar, boekenstapel en een bordje voor de inleverbus.
Hergebruikt build_classroom_kit.py (en daarmee MB / build_kit / alle materialen van Fase 1 + 2).

Gebruik (Blender 5.x): Scripting-tab -> Run Script, of via Blender MCP exec(open(<pad>).read()).
Headless: blender -b --factory-startup --python blender/tools/build_library_kit.py

Resultaat:
  - blender/models/props/SM_Library_Kit.blend (+ _report.json)
  - mixed_reality/Assets/Art/Library/SM_Lib_*.fbx

Conventies (zelfde als SM_Class_Bookshelf, Blender Z-up, voorkant = -Y):
  - Meubels (kasten, tafel, balie, kar, lamp, stapel): oorsprong onderaan-midden van de voetafdruk (x en y gecentreerd).
    Een kast tegen een muur staat dus op muur + halve diepte (+ 1 cm), net als SM_Class_Bookshelf (0.17 bij D = 0.32).
  - Voorkant (-Y) = kant waar je staat/zit/leest; de rugkant van de kast ligt aan +Y.
  - Plaatje (ReturnSlot_Sign): wandobject, oorsprong achteraan-midden in het centrum, vlak naar -Y.
  - Balie: bezoekerskant = -Y, personeelskant = +Y met lager werkblad (child "..._Worktop").
  - Leestafel: scheidingswand is child "..._Divider" (eigen collider, tafelblad blijft 0.75 hoog).
"""

import math
import os
import random

from mathutils import Matrix, Vector

TOOLS = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() \
    else r"C:\0_school\3deJaar\Mixed_Reality\project\blender\tools"
CLASSROOM_SCRIPT = os.path.join(TOOLS, "build_classroom_kit.py")
cls = {"__name__": "build_classroom_kit", "__file__": CLASSROOM_SCRIPT}
exec(open(CLASSROOM_SCRIPT, encoding="utf-8").read(), cls)
kit = cls["kit"]
MB = kit["MB"]
child = cls["child"]

REPO = kit["REPO"]
BLEND_PATH = os.path.join(REPO, "blender", "models", "props", "SM_Library_Kit.blend")
ART = os.path.join(REPO, "mixed_reality", "Assets", "Art")

# Gedempte, koude bibliotheekmaterialen (moeten ook in VRSchoolLibraryKit.cs staan; lineaire waarden)
BOOK_MATS = ["M_Lib_Book_Slate", "M_Lib_Book_Grey", "M_Lib_Book_Teal", "M_Lib_Book_Maroon",
             "M_Lib_Book_Sand", "M_Lib_Book_Olive", "M_Lib_Book_Navy"]
kit["MATERIALS"].update({
    "M_Lib_Book_Slate": ((0.10, 0.14, 0.20, 1), 0.0, 0.85, None, 0),
    "M_Lib_Book_Grey": ((0.22, 0.23, 0.24, 1), 0.0, 0.85, None, 0),
    "M_Lib_Book_Teal": ((0.09, 0.19, 0.20, 1), 0.0, 0.85, None, 0),
    "M_Lib_Book_Maroon": ((0.21, 0.09, 0.10, 1), 0.0, 0.85, None, 0),
    "M_Lib_Book_Sand": ((0.40, 0.37, 0.30, 1), 0.0, 0.85, None, 0),
    "M_Lib_Book_Olive": ((0.17, 0.19, 0.11, 1), 0.0, 0.85, None, 0),
    "M_Lib_Book_Navy": ((0.05, 0.08, 0.17, 1), 0.0, 0.85, None, 0),
    "M_Lib_Label": ((0.46, 0.47, 0.44, 1), 0.0, 0.9, None, 0),
    "M_Lib_Shelf": ((0.20, 0.24, 0.27, 1), 0.0, 0.6, None, 0),
    "M_Lib_Wood": ((0.36, 0.35, 0.32, 1), 0.0, 0.6, None, 0),
    "M_Lib_LampBase": ((0.30, 0.29, 0.22, 1), 0.8, 0.4, None, 0),
    "M_Lib_LampShade_Emissive": ((0.55, 0.62, 0.50, 1), 0.0, 0.3, (0.75, 0.85, 0.70), 2.0),
})

# Geen automatische afschuining (boeken zijn 4-6 driehoeken per stuk; budget < 3k per prop)
kit["HAND_FINISHED"].update({
    "SM_Lib_Bookcase_Tall", "SM_Lib_Bookcase_Double", "SM_Lib_ReadingDesk", "SM_Lib_DeskLamp",
    "SM_Lib_FrontDesk", "SM_Lib_BookCart", "SM_Lib_BookStack", "SM_Lib_ReturnSlot_Sign",
})

GAP = 0.0006   # tussenruimte tussen boeken: voorkomt dat remove_doubles hoekpunten van twee boeken samenvoegt


# ----------------------------------------------------------------------------
# Boeken (rechtopstaand, gebakken in het kastmesh)
# ----------------------------------------------------------------------------

def make_books(rng, x0, x1, hmax, y_front, y_back, fill=1.0, lean_end=False, lean_p=0.035, gap_p=0.05,
               wmin=0.018, wmax=0.05, label_p=0.4):
    """Rij boeken van x0 tot x1 (alleen eerste 'fill' deel). Geeft lijst dicts terug; z wordt bij het tekenen opgeteld."""
    books = []
    limit = x0 + (x1 - x0) * fill
    x = x0 + 0.004
    last_end = None
    run, mat, h0, recess = 0, None, 0.0, 0.0

    def add_lean(h_ref):
        nonlocal x, last_end
        ang = math.radians(rng.uniform(12, 24))
        w = rng.uniform(0.022, 0.04)
        h = min(h_ref * 0.98, hmax - 0.02)
        shift = h * math.sin(ang) + 0.002
        if x + shift + w * math.cos(ang) > x1 - 0.002:
            return False
        books.append(dict(x=x + shift, w=w, h=h, yf=y_front + recess, depth=rng.uniform(0.16, 0.22), mat=mat or BOOK_MATS[0],
                          lean=ang, label=False))
        x += shift + w * math.cos(ang) + 0.003
        last_end = x
        return True

    while True:
        if run == 0:
            run = rng.randint(2, 6)
            mat = rng.choice(BOOK_MATS)
            h0 = rng.uniform(0.78, 1.0) * hmax
            recess = rng.uniform(0.0, 0.018)
            if books and rng.random() < gap_p:
                x += rng.uniform(0.04, 0.12)
        run -= 1
        w = rng.uniform(wmin, wmax)
        h = min(hmax, h0 + rng.uniform(-0.015, 0.015))
        adjacent = last_end is not None and x - last_end < 0.003
        if books and adjacent and not books[-1]["lean"] and rng.random() < lean_p:
            if add_lean(books[-1]["h"]):
                continue
        if x + w > limit:
            break
        books.append(dict(x=x, w=w, h=h, yf=y_front + recess, depth=rng.uniform(0.16, 0.22), mat=mat, lean=0.0,
                          label=rng.random() < label_p))
        x += w + GAP
        last_end = x - GAP

    if lean_end and books and last_end is not None:
        add_lean(books[-1]["h"])
    for b in books:
        b["depth"] = min(b["depth"], y_back - b["yf"])
    return books


def emit_books(mb, books, z0, x_min, x_max):
    n = len(books)
    for i, b in enumerate(books):
        x, w, h, yf = b["x"], b["w"], b["h"], b["yf"]
        yb = yf + b["depth"]
        if b["lean"]:
            start = mb.mark()
            mb.box((x, yf, z0), (x + w, yb, z0 + h), b["mat"], skip=('+y', '-z'))
            p = Vector((x, 0.0, z0))
            mb.transform_since(start, Matrix.Translation(p) @ Matrix.Rotation(-b["lean"], 4, 'Y') @ Matrix.Translation(-p))
            continue
        skip = ['-z', '+y']
        prev = books[i - 1] if i > 0 else None
        nxt = books[i + 1] if i < n - 1 else None
        left_adj = (prev is not None and x - (prev["x"] + prev["w"]) < 0.003) or (prev is None and x - x_min < 0.01)
        right_adj = (nxt is not None and nxt["x"] - (x + w) < 0.003) or (nxt is None and x_max - (x + w) < 0.01)
        if left_adj and (prev is None or (not prev["lean"] and prev["h"] >= h - 0.004)):
            skip.append('-x')
        if right_adj and (nxt is None or (not nxt["lean"] and nxt["h"] >= h - 0.004)):
            skip.append('+x')
        mb.box((x, yf, z0), (x + w, yb, z0 + h), b["mat"], skip=tuple(skip))
        if b["label"] and w > 0.024:
            lx0, lx1 = x + w * 0.12, x + w * 0.88
            lz0, lz1 = z0 + h * 0.64, z0 + h * 0.76
            yl = yf - 0.0008
            mb._face([mb.bm.verts.new(p) for p in ((lx0, yl, lz0), (lx1, yl, lz0), (lx1, yl, lz1), (lx0, yl, lz1))],
                     "M_Lib_Label")


def fill_cavities(mb, rng, x0, x1, z_floors, cavity, y_front, y_back, plan=None, mirror=False):
    """Vult elke vakruimte met boeken. plan = {index: dict(fill=..., lean_end=...)} voor uitzonderingen."""
    plan = plan or {}
    hmax = cavity - 0.03
    start = mb.mark()
    for k, z in enumerate(z_floors):
        opts = plan.get(k, {})
        books = make_books(rng, x0, x1, hmax, y_front, y_back, **opts)
        emit_books(mb, books, z, x0, x1)
    if mirror:
        mb.transform_since(start, Matrix.Rotation(math.pi, 4, 'Z'))


# ----------------------------------------------------------------------------
# Kasten
# ----------------------------------------------------------------------------

def bookcase_tall(name, coll):
    # Wandkast 1.0 x 0.35 x 2.2, 6 vakken. Oorsprong onderaan-midden, voorkant -Y (open zijde), rug aan +Y.
    W, D, H, t = 1.0, 0.35, 2.2, 0.025
    M = "M_Lib_Shelf"
    rng = random.Random(11)
    mb = MB()
    mb.box((-W / 2, -D / 2, 0), (-W / 2 + t, D / 2, H), M)
    mb.box((W / 2 - t, -D / 2, 0), (W / 2, D / 2, H), M)
    mb.box((-W / 2 + t, -D / 2, H - t), (W / 2 - t, D / 2, H), M, skip=('-x', '+x'))
    mb.box((-W / 2 + t, D / 2 - 0.008, 0), (W / 2 - t, D / 2, H - t), M, skip=('-x', '+x', '-z', '+z'))
    mb.box((-W / 2 + t, -D / 2 + 0.03, 0), (W / 2 - t, D / 2 - 0.008, 0.09), M, skip=('-x', '+x', '-z', '+z'))   # plint
    z0 = 0.115
    step = (H - z0) / 6
    floors = [z0 + k * step for k in range(6)]
    for k in range(6):
        zb = floors[k]
        mb.box((-W / 2 + t, -D / 2 + 0.01, zb - t), (W / 2 - t, D / 2 - 0.008, zb), M, skip=('-x', '+x'))
    fill_cavities(mb, rng, -W / 2 + t, W / 2 - t, floors, step - t, -D / 2 + 0.03, D / 2 - 0.014,
                  plan={2: dict(fill=0.46, lean_end=True), 4: dict(gap_p=0.2, lean_p=0.08)})
    return mb.finish(name, coll)


def bookcase_double(name, coll):
    # Vrijstaande gangkast 2.0 x 0.6 x 1.8, boeken aan beide zijden, eindpanelen. Oorsprong onderaan-midden.
    W, D, H, t = 2.0, 0.6, 1.8, 0.025
    M = "M_Lib_Shelf"
    rng = random.Random(23)
    mb = MB()
    ep = 0.035   # eindpanelen
    mb.box((-W / 2, -D / 2, 0), (-W / 2 + ep, D / 2, H), M)
    mb.box((W / 2 - ep, -D / 2, 0), (W / 2, D / 2, H), M)
    mb.box((-W / 2 + ep, -D / 2, H - t), (W / 2 - ep, D / 2, H), M, skip=('-x', '+x'))
    mb.box((-W / 2 + ep, -0.01, 0), (W / 2 - ep, 0.01, H - t), M, skip=('-x', '+x', '-z', '+z'))           # middenwand
    mb.box((-W / 2 + ep, -D / 2 + 0.03, 0), (W / 2 - ep, D / 2 - 0.03, 0.09), M, skip=('-x', '+x', '-z', '+z'))   # plint
    z0 = 0.115
    n = 5
    step = (H - z0) / n
    floors = [z0 + k * step for k in range(n)]
    for k in range(n):
        zb = floors[k]
        mb.box((-W / 2 + ep, -D / 2 + 0.01, zb - t), (W / 2 - ep, D / 2 - 0.01, zb), M, skip=('-x', '+x'))
    x0, x1 = -W / 2 + ep, W / 2 - ep
    cav = step - t
    kw = dict(wmin=0.022, wmax=0.055, label_p=0.2)
    front = {0: dict(fill=0.7, **kw), 1: dict(**kw), 2: dict(**kw), 3: dict(**kw), 4: dict(fill=0.55, lean_end=True, **kw)}
    back = {0: dict(**kw), 1: dict(**kw), 2: dict(gap_p=0.18, **kw), 3: dict(**kw), 4: dict(**kw)}
    fill_cavities(mb, rng, x0, x1, floors, cav, -D / 2 + 0.03, -0.012, plan=front)
    fill_cavities(mb, rng, x0, x1, floors, cav, -D / 2 + 0.03, -0.012, plan=back, mirror=True)
    return mb.finish(name, coll)


# ----------------------------------------------------------------------------
# Meubels
# ----------------------------------------------------------------------------

def reading_desk(name, coll):
    # Leestafel 1.6 x 0.8, blad op 0.75; schermende middenwand van 0.3 hoog is een child. Voorkant -Y (zitplaats).
    W, D, H, t = 1.6, 0.8, 0.75, 0.04
    mb = MB()
    mb.box((-W / 2, -D / 2, H - t), (W / 2, D / 2, H), "M_Lib_Wood")
    mb.box((-W / 2 + 0.02, -D / 2 + 0.03, H - t - 0.05), (W / 2 - 0.02, D / 2 - 0.03, H - t), "M_Lib_Shelf", skip=('+z',))
    for sx in (-1, 1):                                       # volle zijpanelen
        xa, xb = sorted((sx * (W / 2 - 0.06), sx * (W / 2 - 0.06 - 0.03)))
        mb.box((xa, -D / 2 + 0.06, 0), (xb, D / 2 - 0.06, H - t - 0.05), "M_Lib_Shelf", skip=('+z',))
    mb.box((-W / 2 + 0.09, 0.2, 0.42), (W / 2 - 0.09, 0.22, 0.66), "M_Lib_Shelf", skip=('-x', '+x'))   # achterwand (knieschot)
    root = mb.finish(name, coll)
    mb = MB()
    mb.box((-0.7, -0.01, 0), (0.7, 0.01, 0.3), "M_Lib_Wood")
    child(mb, name + "_Divider", coll, root, location=(0, 0, H))
    return root


def front_desk(name, coll):
    # Balie 2.2 x 0.7 x 1.05: hoge toonbank (voor, -Y) + lager werkblad (achter, +Y, child). Oorsprong onderaan-midden.
    W = 2.2
    mb = MB()
    mb.box((-W / 2, -0.35, 0.08), (W / 2, -0.05, 1.0), "M_Lib_Shelf")
    mb.box((-W / 2 + 0.03, -0.32, 0), (W / 2 - 0.03, -0.06, 0.08), "M_Metal_Painted", skip=('-z',))
    mb.box((-W / 2, -0.35, 1.0), (W / 2, -0.05, 1.05), "M_Lib_Wood")
    for i in range(4):                                         # opgelegde panelen in het front
        xc = -0.825 + i * 0.55
        mb.box((xc - 0.22, -0.356, 0.2), (xc + 0.22, -0.35, 0.9), "M_Lib_Wood", skip=('+y', '-x', '+x', '-z', '+z'))
    root = mb.finish(name, coll)
    mb = MB()
    mb.box((-W / 2, -0.05, 0.71), (W / 2, 0.35, 0.75), "M_Lib_Wood")
    for sx in (-1, 1):
        xa, xb = sorted((sx * W / 2, sx * (W / 2 - 0.03)))
        mb.box((xa, -0.05, 0), (xb, 0.35, 0.71), "M_Lib_Shelf", skip=('+z',))
    mb.box((-W / 2 + 0.03, 0.32, 0.12), (W / 2 - 0.03, 0.35, 0.71), "M_Lib_Shelf", skip=('-x', '+x', '+z'))
    child(mb, name + "_Worktop", coll, root)
    return root


def book_cart(name, coll):
    # Retourkar 0.9 x 0.45 x 0.9: twee legplanken met boeken, duwstang op de +X-kant. Oorsprong onderaan-midden.
    W, D, t = 0.9, 0.45, 0.02
    M = "M_Lib_Shelf"
    rng = random.Random(37)
    mb = MB()
    for sx in (-1, 1):
        xa, xb = sorted((sx * W / 2, sx * (W / 2 - t)))
        mb.box((xa, -D / 2, 0.07), (xb, D / 2, 0.87), M)
    zs = (0.12, 0.50)
    for z in zs:
        mb.box((-W / 2 + t, -D / 2, z), (W / 2 - t, D / 2, z + t), M, skip=('-x', '+x'))
        mb.box((-W / 2 + t, -D / 2, z + t), (W / 2 - t, -D / 2 + 0.012, z + t + 0.04), M, skip=('-x', '+x', '-z'))   # boekenrand
    mb.cyl((W / 2 - 0.03, -D / 2 + 0.04, 0.87), 0.014, D - 0.08, "M_Metal_Chrome", axis='Y', seg=8)               # duwstang
    for sx in (-1, 1):
        for sy in (-1, 1):                                                                                          # zwenkwieltjes
            x, y = sx * (W / 2 - 0.07), sy * (D / 2 - 0.07)
            mb.cyl((x, y, 0.065), 0.01, 0.012, "M_Metal_Chrome", seg=6, caps=(False, False))
            mb.cyl((x - 0.008, y, 0.035), 0.035, 0.016, "M_Rubber_Black", axis='X', seg=10)
    fill_cavities(mb, rng, -W / 2 + t, W / 2 - t, [z + t for z in zs], 0.34, -D / 2 + 0.03, D / 2 - 0.03,
                  plan={0: dict(fill=0.62, lean_end=True, wmin=0.025, wmax=0.055, label_p=0.5),
                        1: dict(fill=0.40, lean_end=True, wmin=0.025, wmax=0.055, label_p=0.5)})
    return mb.finish(name, coll)


# ----------------------------------------------------------------------------
# Kleine props
# ----------------------------------------------------------------------------

def flat_book(mb, cx, cy, z0, w, d, th, ang, mat):
    # Liggend boek: omslag boven/onder, rug aan -X, wit-grijze bladzijden. Midden (cx, cy), rotatie 'ang' om Z.
    c = 0.004
    start = mb.mark()
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2
    mb.box((x0, y0, z0), (x1, y1, z0 + c), mat, skip=('-z',))
    mb.box((x0, y0, z0 + th - c), (x1, y1, z0 + th), mat)
    mb.box((x0, y0, z0 + c), (x0 + c, y1, z0 + th - c), mat, skip=('+x',))
    mb.box((x0 + c, y0 + 0.003, z0 + c), (x1 - 0.002, y1 - 0.003, z0 + th - c), "M_Paper", skip=('-x', '-z', '+z'))
    mb.transform_since(start, Matrix.Translation((cx, cy, 0)) @ Matrix.Rotation(ang, 4, 'Z') @ Matrix.Translation((-cx, -cy, 0)))


def book_stack(name, coll):
    # 5 liggende boeken, bovenop elkaar met kleine scheefstand. Oorsprong onderaan-midden.
    rng = random.Random(5)
    mb = MB()
    z = 0.0
    mats = rng.sample(BOOK_MATS, 5)
    for i in range(5):
        th = rng.uniform(0.034, 0.05)
        w, d = rng.uniform(0.20, 0.225), rng.uniform(0.145, 0.165)
        flat_book(mb, rng.uniform(-0.008, 0.008), rng.uniform(-0.006, 0.006), z, w, d, th,
                  math.radians(rng.uniform(-9, 9)) + (math.pi if i % 2 else 0), mats[i])
        z += th
    return mb.finish(name, coll)


def desk_lamp(name, coll):
    # Bankierslamp ~0.4 hoog: voet, stang en halfcilindrische kap (materiaal M_Lib_LampShade_Emissive); kap kijkt naar -Y.
    mb = MB()
    mb.box((-0.07, -0.05, 0), (0.07, 0.05, 0.02), "M_Lib_LampBase")
    mb.cyl((0, 0, 0.02), 0.014, 0.03, "M_Lib_LampBase", seg=10, r_top=0.009)
    mb.cyl((0, 0, 0.05), 0.009, 0.20, "M_Lib_LampBase", seg=8)
    start = mb.mark()
    R, r, L, cz = 0.085, 0.081, 0.28, 0.0
    n = 10
    angs = [math.radians(10 + 160 * i / n) for i in range(n + 1)]
    outer = [(R * math.cos(a), cz + R * math.sin(a)) for a in angs]
    inner = [(r * math.cos(a), cz + r * math.sin(a)) for a in angs]
    mat = "M_Lib_LampShade_Emissive"
    vo = [[mb.bm.verts.new((x, y, z)) for (y, z) in outer] for x in (-L / 2, L / 2)]
    vi = [[mb.bm.verts.new((x, y, z)) for (y, z) in inner] for x in (-L / 2, L / 2)]
    for i in range(n):
        mb._face((vo[0][i], vo[1][i], vo[1][i + 1], vo[0][i + 1]), mat, smooth=True)
        mb._face((vi[0][i], vi[0][i + 1], vi[1][i + 1], vi[1][i]), mat, smooth=True)
    for j in (0, 1):
        for i in range(n):
            mb._face((vo[j][i], vo[j][i + 1], vi[j][i + 1], vi[j][i]), mat)
    for i in (0, n):
        mb._face((vo[0][i], vi[0][i], vi[1][i], vo[1][i]), mat)
    # kap iets naar voren kantelen (opening kijkt schuin omlaag naar -Y) en op de stang zetten
    mb.transform_since(start, Matrix.Translation((0, -0.01, 0.30)) @ Matrix.Rotation(math.radians(-25), 4, 'X'))
    mb.cyl((0, -0.005, 0.245), 0.006, 0.05, "M_Lib_LampBase", seg=6)
    return mb.finish(name, coll)


def return_slot_sign(name, coll):
    # Plaatje 0.4 x 0.15 (geen tekst; tekst komt in Unity), wandobject: oorsprong achteraan-midden, vlak naar -Y.
    mb = MB()
    mb.box((-0.2, -0.008, -0.075), (0.2, 0, 0.075), "M_Metal_Painted", skip=('+y',))
    mb.box((-0.185, -0.011, -0.06), (0.185, -0.008, 0.06), "M_Plastic_White", skip=('+y', '-x', '+x', '-z', '+z'))
    for sx in (-1, 1):
        mb.cyl((sx * 0.172, -0.011, 0.0), 0.004, 0.0015, "M_Metal_Chrome", axis='Y', seg=6, caps=(False, True))
    return mb.finish(name, coll)


LIBRARY = [
    ("SM_Lib_Bookcase_Tall", bookcase_tall),
    ("SM_Lib_Bookcase_Double", bookcase_double),
    ("SM_Lib_ReadingDesk", reading_desk),
    ("SM_Lib_DeskLamp", desk_lamp),
    ("SM_Lib_FrontDesk", front_desk),
    ("SM_Lib_BookCart", book_cart),
    ("SM_Lib_BookStack", book_stack),
    ("SM_Lib_ReturnSlot_Sign", return_slot_sign),
]


def export_dir_for(name):
    return os.path.join(ART, "Library")


def main(export=True):
    return kit["build_kit"](LIBRARY, "Library_Kit", BLEND_PATH, export_dir_for, (), export)


if __name__ == "__main__":
    import bpy
    for default in ("Cube", "Light", "Camera"):      # standaardobjecten van --factory-startup horen niet in de kit-.blend
        if default in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[default], do_unlink=True)
    report = main()
    for k, v in report.items():
        print("LIB", k, v["tris"], v["size_m"], v["materials"])
