"""Affiches 2, 3 en 4 (klas, refter, toiletten) als staande A1-posters.

Zelfde stijl als affiche 1 en 5 in de gang (generate_hallway_textures.swift): koel grijswit papier met korrel,
stalen accentbalk links, donkere voetbalk. Dit script draait op Windows (Pillow, Segoe UI).
Teksten: docs/verhaal/verhaal_en_berichten.md, sectie affiches (Engelse versie, zoals alle tekst in het spel).

    python blender/tools/generate_posters.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "mixed_reality" / "Assets" / "Art" / "Textures" / "Posters"
FONTS = Path("C:/Windows/Fonts")

W, H = 840, 1188  # A1-verhouding (59,4 x 84,1 cm)

PAPER = (0xDC, 0xE2, 0xE8)
BORDER = (0xB8, 0xC3, 0xCE)
ACCENT = (0x43, 0x5E, 0x73)
DIVIDER = (0x9B, 0xAA, 0xB8)
TITLE = (0x1B, 0x23, 0x2B)
BODY = (0x27, 0x32, 0x3D)
FOOTER_BG = (0x2E, 0x40, 0x50)
FOOTER_FG = (0xEE, 0xF3, 0xF7)


def font(name, size):
    return ImageFont.truetype(str(FONTS / name), size)


def wrap(draw, text, fnt, width):
    lines, line = [], ""
    for word in text.split():
        test = f"{line} {word}".strip()
        if draw.textlength(test, font=fnt) <= width:
            line = test
        else:
            if line:
                lines.append(line)
            line = word
    if line:
        lines.append(line)
    return lines


def block(draw, x, y, text, fnt, fill, width, spacing):
    for line in wrap(draw, text, fnt, width):
        draw.text((x, y), line, font=fnt, fill=fill)
        y += fnt.size + spacing
    return y


def grain(img, seed, strength=0.028):
    # zelfde LCG als de Swift-versie, blokjes van 3 px
    s = seed
    px = img.load()
    for y in range(0, H, 3):
        for x in range(0, W, 3):
            s = (s * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
            n = ((s >> 33) & 0xFFFF) / 65535.0
            a = strength * abs(n - 0.5) * 2.0
            target = 255 if n > 0.5 else 0
            for yy in range(y, min(y + 3, H)):
                for xx in range(x, min(x + 3, W)):
                    r, g, b = px[xx, yy]
                    px[xx, yy] = (round(r + (target - r) * a), round(g + (target - g) * a), round(b + (target - b) * a))


def poster(filename, label, title, intro, bullets, italic, footer, seed):
    img = Image.new("RGB", (W, H), PAPER)
    grain(img, seed)
    d = ImageDraw.Draw(img)
    d.rectangle((24, 24, W - 25, H - 25), outline=BORDER, width=4)
    d.rectangle((56, 56, 56 + 12, H - 56), fill=ACCENT)

    x = 96
    cw = W - x - 72
    y = 70
    y = block(d, x, y, label, font("seguisb.ttf", 22), ACCENT, cw, 6) + 12
    d.rectangle((x, y, x + cw, y + 2), fill=DIVIDER)
    y += 34
    y = block(d, x, y, title, font("segoeuib.ttf", 54), TITLE, cw, 10) + 34
    y = block(d, x, y, intro, font("segoeui.ttf", 32), BODY, cw, 12) + 36
    for b in bullets:
        y = block(d, x + 8, y, "\u2022  " + b, font("seguisb.ttf", 31), TITLE, cw - 8, 10) + 20
    if italic:
        y += 26
        block(d, x, y, italic, font("segoeuii.ttf", 32), ACCENT, cw, 10)

    fh = 110
    fy = H - 56 - fh
    d.rectangle((x, fy, x + cw, fy + fh), fill=FOOTER_BG)
    ffont = font("segoeuib.ttf", 31)
    lines = wrap(d, footer, ffont, cw - 48)
    ty = fy + (fh - len(lines) * (ffont.size + 6)) / 2
    for line in lines:
        d.text((x + 24, ty), line, font=ffont, fill=FOOTER_FG)
        ty += ffont.size + 6

    OUT.mkdir(parents=True, exist_ok=True)
    img.save(OUT / filename)
    print("Generated:", OUT / filename)


poster(
    "T_Poster_Affiche2.png",
    "THE CLASSROOM  \u00b7  CONCENTRATION",
    "IT'S OKAY IF YOU CAN'T CONCENTRATE",
    "With depression it's harder to keep your attention on things, even when you really try.",
    [
        "Your thoughts drift off, even in a quiet room.",
        "The words don't stick, even though you're listening.",
        "It's not laziness, it's a symptom.",
    ],
    None,
    "You're doing your best. And that's enough.",
    202,
)

poster(
    "T_Poster_Affiche3.png",
    "THE CAFETERIA  \u00b7  LONELINESS",
    "YOU CAN SIT AMONG PEOPLE AND STILL BE ALONE",
    "With depression you often don't feel connected, even when you're surrounded by others.",
    [
        "You pull away, even if you do want contact.",
        "You feel different, as if you don't really belong anymore.",
        "It's not a choice, it's a symptom.",
    ],
    "Loneliness feels different from being alone.",
    "You are not the only one.",
    303,
)

poster(
    "T_Poster_Affiche4.png",
    "THE RESTROOMS  \u00b7  NEGATIVE THOUGHTS",
    "NEGATIVE THOUGHTS ARE NOT THE TRUTH",
    "With depression your thoughts can feel dark and overwhelming. It feels like there's no way out, but that's not true.",
    [
        "You doubt yourself, even when there's no reason to.",
        "You overthink a lot and quickly see the negative.",
        "It's not your fault.",
    ],
    "Your thoughts are not facts. You are more than you think.",
    "Talk about it.",
    404,
)
