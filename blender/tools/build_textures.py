"""
Maakt de herhaalbare oppervlaktetextures (versleten look) voor de shader VRSchool/Surface.
Volledig procedureel met vaste seeds; draait in gewone Python of in Blender (alleen numpy nodig).

Gebruik:  python blender/tools/build_textures.py [map-voor-overzichtsbeeld]

Resultaat per familie in mixed_reality/Assets/Art/Textures/Surfaces/:
  T_<Familie>_Albedo.png  sRGB, bijna neutraal (lineair gemiddelde = 0.75); de kleur komt van _BaseColor
  T_<Familie>_Normal.png  tangent space, OpenGL (+Y)
  T_<Familie>_Mask.png    lineair: R = slijtage/krassen, G = AO, B = ongebruikt, A = glans-factor

Alle ruis is periodiek, dus elke texture sluit naadloos op zichzelf aan.
"""

import os
import struct
import sys
import zlib

import numpy as np

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(REPO, "mixed_reality", "Assets", "Art", "Textures", "Surfaces")
ALBEDO_MEAN = 0.75


# ----------------------------------------------------------------------------
# Bouwstenen
# ----------------------------------------------------------------------------

def norm(a):
    lo, hi = a.min(), a.max()
    return (a - lo) / (hi - lo) if hi > lo else np.zeros_like(a)


def noise(rng, n, fx, fy=None):
    """Periodieke ruis 0..1. fx / fy = aantal 'vlekken' over de breedte / hoogte."""
    fy = fx if fy is None else fy
    spec = np.fft.fft2(rng.standard_normal((n, n)))
    kx = np.fft.fftfreq(n) * n
    filt = np.exp(-((kx[None, :] / fx) ** 2 + (kx[:, None] / fy) ** 2))
    filt[0, 0] = 0
    out = np.real(np.fft.ifft2(spec * filt))
    return np.clip(0.5 + out / (out.std() * 5.0), 0, 1)


def fbm(rng, n, base, octaves=4):
    total = np.zeros((n, n))
    amp, weight = 1.0, 0.0
    for o in range(octaves):
        total += amp * noise(rng, n, base * 2 ** o)
        weight += amp
        amp *= 0.55
    return total / weight


def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def scratches(rng, n, count, length, angle=None, spread=3.15, width=1):
    """Dunne rechte krassen, met wrap-around."""
    img = np.zeros((n, n))
    for _ in range(count):
        x, y = rng.random() * n, rng.random() * n
        a = rng.random() * 3.1416 if angle is None else angle + (rng.random() - 0.5) * spread
        steps = max(2, int(length * n * (0.3 + rng.random())))
        t = np.arange(steps)
        fade = np.sin(np.linspace(0, 3.1416, steps)) * (0.35 + 0.65 * rng.random())
        xs = (x + np.cos(a) * t).astype(int)
        ys = (y + np.sin(a) * t).astype(int)
        for w in range(width):
            np.maximum.at(img, ((ys + w) % n, xs % n), fade)
    return img


def normal_map(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    dy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * 0.5 * strength  # +v is omhoog = rij omlaag
    nz = np.ones_like(height)
    v = np.stack((-dx, -dy, nz), -1)
    v /= np.linalg.norm(v, axis=-1, keepdims=True)
    return v * 0.5 + 0.5


# ----------------------------------------------------------------------------
# Families: elk geeft (albedo-lineair HxW of HxWx3, hoogte, normaalsterkte, wear, ao, gloss)
# ----------------------------------------------------------------------------

def wall_paint(rng, n):
    roller = noise(rng, n, 130)
    patches = fbm(rng, n, 3)
    albedo = 1.0 + (patches - 0.5) * 0.10 + (roller - 0.5) * 0.05
    height = roller * 0.35 + patches * 0.3
    gloss = np.full((n, n), 0.9)
    return albedo, height, 2.2, np.zeros((n, n)), np.ones((n, n)), gloss


def linoleum(rng, n):
    speckle = noise(rng, n, 260)
    flecks = smooth(noise(rng, n, 170), 0.74, 0.82)
    cloud = fbm(rng, n, 4)
    scuff = scratches(rng, n, 260, 0.05)
    albedo = 1.0 + (speckle - 0.5) * 0.16 + (cloud - 0.5) * 0.10 + flecks * 0.18
    albedo += scuff * 0.16
    # naden om de meter (de tegel is 2 m)
    seam = np.zeros((n, n))
    for k in (0, n // 2):
        seam[:, k:k + 3] = 1
        seam[k:k + 3, :] = 1
    albedo *= 1 - 0.38 * seam
    height = speckle * 0.12 + cloud * 0.2 - scuff * 0.25 - seam * 1.2
    ao = 1 - 0.35 * seam
    gloss = np.clip(0.95 - 0.5 * scuff, 0, 1)
    return albedo, height, 2.0, scuff, ao, gloss


def wood(rng, n):
    # nerf loopt langs U (horizontaal)
    warp = noise(rng, n, 2, 4)
    v = np.linspace(0, 1, n, endpoint=False)[:, None]
    rings = np.sin((v * 26 + warp * 1.1) * 2 * np.pi) * 0.5 + 0.5
    fibre = noise(rng, n, 6, 220)
    pores = smooth(noise(rng, n, 60, 320), 0.68, 0.85)
    scratch = scratches(rng, n, 150, 0.09)
    albedo = 1.0 - rings ** 3 * 0.20 + (fibre - 0.5) * 0.28 - pores * 0.16
    albedo += scratch * 0.20
    height = fibre * 0.25 + pores * -0.2 - scratch * 0.5
    ao = 1 - 0.1 * pores
    gloss = np.clip(0.9 - 0.4 * scratch, 0, 1)
    return albedo, height, 2.4, scratch * 0.7, ao, gloss


def painted_metal(rng, n):
    peel = noise(rng, n, 150)
    scratch = scratches(rng, n, 130, 0.08)
    albedo = 1.0 + (peel - 0.5) * 0.05 + (fbm(rng, n, 4) - 0.5) * 0.06
    albedo += scratch * 0.22
    height = peel * 0.2 - scratch * 0.3
    gloss = np.clip(0.95 + 0.05 * scratch, 0, 1)
    return albedo, height, 2.6, scratch * 0.55, np.ones((n, n)), gloss


def plastic(rng, n):
    grain = noise(rng, n, 120)
    scratch = scratches(rng, n, 120, 0.10)
    albedo = 1.0 + (grain - 0.5) * 0.06
    albedo += scratch * 0.18
    height = grain * 0.25 - scratch * 0.5
    gloss = np.clip(0.95 - 0.55 * scratch, 0, 1)
    return albedo, height, 1.8, scratch, np.ones((n, n)), gloss


def bare_metal(rng, n):
    brush = noise(rng, n, 5, 200)
    scratch = scratches(rng, n, 110, 0.07)
    albedo = 1.0 + (brush - 0.5) * 0.12
    albedo += scratch * 0.15
    height = brush * 0.2 - scratch * 0.4
    gloss = np.clip(0.95 - 0.3 * scratch, 0, 1)
    return albedo, height, 1.5, scratch, np.ones((n, n)), gloss


def brick(rng, n):
    # tegel van 2 m: 32 lagen van 6,25 cm, 8 stenen van 25 cm per laag, halfsteensverband
    rows, cols, joint = 32, 8, 5
    y, x = np.mgrid[0:n, 0:n]
    row = y * rows // n
    xs = (x + (row % 2) * (n // cols // 2)) % n
    mortar = ((y % (n // rows)) < joint) | ((xs % (n // cols)) < joint)
    tone = rng.random((rows, cols))[row, xs * cols // n]
    grain = fbm(rng, n, 40, 3)
    albedo = np.where(mortar, 1.45 + (grain - 0.5) * 0.35, 0.95 + (tone - 0.5) * 0.45 + (grain - 0.5) * 0.30)
    height = np.where(mortar, 0.0, 1.0) + grain * 0.5
    ao = np.where(mortar, 0.75, 1.0)
    gloss = np.where(mortar, 0.5, 0.85)
    return albedo, height, 2.0, np.zeros((n, n)), ao, gloss


def concrete(rng, n):
    cloud = fbm(rng, n, 3)
    grain = noise(rng, n, 190)
    pores = smooth(noise(rng, n, 110), 0.76, 0.86)
    albedo = 1.0 + (cloud - 0.5) * 0.22 + (grain - 0.5) * 0.14 - pores * 0.22
    height = grain * 0.35 + cloud * 0.4 - pores * 0.8
    return albedo, height, 2.6, np.zeros((n, n)), 1 - 0.25 * pores, np.full((n, n), 0.8)


def paving(rng, n):
    # klinkers van 25 x 25 cm (tegel van 2 m)
    cells = 8
    y, x = np.mgrid[0:n, 0:n]
    size = n // cells
    joint = ((y % size) < 5) | ((x % size) < 5)
    tone = rng.random((cells, cells))[y * cells // n, x * cells // n]
    grain = fbm(rng, n, 50, 3)
    albedo = np.where(joint, 0.55, 1.0 + (tone - 0.5) * 0.22 + (grain - 0.5) * 0.28)
    height = np.where(joint, 0.0, 1.0) + grain * 0.5
    return albedo, height, 2.2, np.zeros((n, n)), np.where(joint, 0.7, 1.0), np.full((n, n), 0.8)


def ceramic(rng, n):
    ripple = fbm(rng, n, 5, 3)
    scratch = scratches(rng, n, 40, 0.05)
    albedo = 1.0 + (ripple - 0.5) * 0.03 + scratch * 0.05
    return albedo, ripple * 0.5 - scratch * 0.15, 1.2, scratch * 0.3, np.ones((n, n)), 1 - 0.35 * scratch


def fabric(rng, n):
    u = np.arange(n) * 2 * np.pi * 96 / n
    weave = np.sin(u)[None, :] * np.sin(u)[:, None]
    fibre = noise(rng, n, 180)
    pill = fbm(rng, n, 6)
    albedo = 1.0 + weave * 0.10 + (fibre - 0.5) * 0.22 + (pill - 0.5) * 0.10
    height = weave * 0.5 + fibre * 0.3
    return albedo, height, 2.4, np.zeros((n, n)), 1 - 0.15 * np.clip(-weave, 0, 1), np.full((n, n), 0.6)


def rubber(rng, n):
    grain = noise(rng, n, 140)
    scratch = scratches(rng, n, 70, 0.06)
    albedo = 1.0 + (grain - 0.5) * 0.12 + scratch * 0.20
    return albedo, grain * 0.5 - scratch * 0.3, 2.2, scratch * 0.6, np.ones((n, n)), np.full((n, n), 0.75)


def paper(rng, n):
    fibre = noise(rng, n, 200, 110)
    cloud = fbm(rng, n, 5)
    albedo = 1.0 + (fibre - 0.5) * 0.07 + (cloud - 0.5) * 0.04
    return albedo, fibre * 0.35, 1.6, np.zeros((n, n)), np.ones((n, n)), np.full((n, n), 0.7)


def cork(rng, n):
    chips = noise(rng, n, 60)
    fine = noise(rng, n, 170)
    albedo = 1.0 + (smooth(chips, 0.35, 0.65) - 0.5) * 0.55 + (fine - 0.5) * 0.25
    return albedo, chips * 0.7 + fine * 0.3, 3.0, np.zeros((n, n)), 1 - 0.2 * smooth(chips, 0.6, 0.4), \
        np.full((n, n), 0.5)


def board(rng, n):
    # schrijfbord: egaal met fijne, horizontale veegsporen
    wipe = noise(rng, n, 3, 40)
    grain = noise(rng, n, 200)
    albedo = 1.0 + (wipe - 0.5) * 0.12 + (grain - 0.5) * 0.04
    return albedo, grain * 0.2, 1.0, np.zeros((n, n)), np.ones((n, n)), 0.85 + 0.15 * wipe


def foliage(rng, n):
    leaves = noise(rng, n, 45)
    fine = noise(rng, n, 160)
    albedo = 1.0 + (leaves - 0.5) * 0.65 + (fine - 0.5) * 0.35
    height = leaves + fine * 0.4
    return albedo, height, 3.0, np.zeros((n, n)), 0.7 + 0.3 * smooth(leaves, 0.25, 0.6), np.full((n, n), 0.7)


def food(rng, n):
    lumps = fbm(rng, n, 10, 3)
    pores = smooth(noise(rng, n, 90), 0.7, 0.85)
    albedo = 1.0 + (lumps - 0.5) * 0.35 - pores * 0.15
    return albedo, lumps - pores * 0.4, 2.5, np.zeros((n, n)), 1 - 0.15 * pores, np.full((n, n), 0.9)


# familie: (functie, resolutie, seed)
FAMILIES = {
    "WallPaint": (wall_paint, 1024, 101),
    "Linoleum": (linoleum, 1024, 102),
    "Wood": (wood, 1024, 103),
    "PaintedMetal": (painted_metal, 1024, 104),
    "Plastic": (plastic, 512, 105),
    "BareMetal": (bare_metal, 512, 106),
    "Brick": (brick, 1024, 107),
    "Concrete": (concrete, 1024, 108),
    "Paving": (paving, 512, 109),
    "Ceramic": (ceramic, 512, 110),
    "Fabric": (fabric, 512, 111),
    "Rubber": (rubber, 256, 112),
    "Paper": (paper, 256, 113),
    "Cork": (cork, 512, 114),
    "Board": (board, 512, 115),
    "Foliage": (foliage, 512, 116),
    "Food": (food, 256, 117),
}


# ----------------------------------------------------------------------------
# Uitvoer
# ----------------------------------------------------------------------------

def write_png(path, arr):
    """arr: HxWx3 of HxWx4, waarden 0..1."""
    data = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, c = data.shape
    raw = b"".join(b"\x00" + data[y].tobytes() for y in range(h))

    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body))

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n"
                + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2 if c == 3 else 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9))
                + chunk(b"IEND", b""))


def to_srgb(a):
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.clip(a, 0, None) ** (1 / 2.4) - 0.055)


def seam_ratio(img):
    """Verschil over de rand t.o.v. het gemiddelde verschil tussen buurpixels (rond 1 = naadloos)."""
    inner = np.abs(np.diff(img, axis=1)).mean() + np.abs(np.diff(img, axis=0)).mean()
    edge = np.abs(img[:, 0] - img[:, -1]).mean() + np.abs(img[0] - img[-1]).mean()
    return edge / max(inner, 1e-6)


def main(preview_dir=None):
    os.makedirs(OUT, exist_ok=True)
    previews = []
    for name, (build, n, seed) in FAMILIES.items():
        albedo, height, strength, wear, ao, gloss = build(np.random.default_rng(seed), n)
        albedo = np.clip(albedo * (ALBEDO_MEAN / albedo.mean()), 0, 1)
        rgb = to_srgb(np.repeat(albedo[:, :, None], 3, 2))
        write_png(os.path.join(OUT, f"T_{name}_Albedo.png"), rgb)
        write_png(os.path.join(OUT, f"T_{name}_Normal.png"), normal_map(height, strength))
        write_png(os.path.join(OUT, f"T_{name}_Mask.png"),
                  np.stack((np.clip(wear, 0, 1), np.clip(ao, 0, 1), np.zeros((n, n)), np.clip(gloss, 0, 1)), -1))
        print(f"{name:14s} {n}px  naad-verhouding {seam_ratio(albedo):.2f}")
        previews.append(rgb[::n // 256, ::n // 256])
    if preview_dir:
        tiled = [np.tile(p, (2, 2, 1)) for p in previews]
        tiled += [np.zeros_like(tiled[0])] * (-len(tiled) % 3)
        rows = [np.concatenate(tiled[i:i + 3], 1) for i in range(0, len(tiled), 3)]
        write_png(os.path.join(preview_dir, "textures_overzicht.png"), np.concatenate(rows, 0))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else None)
