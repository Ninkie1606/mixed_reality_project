"""Posters van Hind (docs/posters/*.jpg) klaarzetten als Unity-textures.

De posterkaders in de school (SM_Class_Poster_Frame) hebben de A1-verhouding (59,4 x 84,1 cm).
De ontwerpen zijn 2:3 of 3:4: ze worden niet uitgerekt maar krijgen een smalle papieren rand,
zoals een afgedrukte poster. Uitvoer: mixed_reality/Assets/Art/Textures/Posters/T_Poster_01..10.png.
Waar elke poster hangt en waarom: docs/verhaal/verhaal_en_berichten.md, sectie 7.

    python blender/tools/prepare_posters.py      (vereist Pillow)
"""
import re
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "docs" / "posters"
OUT = ROOT / "mixed_reality" / "Assets" / "Art" / "Textures" / "Posters"

A1 = 841 / 594          # hoogte / breedte
PAPER = (236, 233, 226)  # gebroken wit drukpapier


def to_a1(img):
    w, h = img.size
    if h / w > A1:       # te smal: links en rechts een rand
        canvas = Image.new("RGB", (round(h / A1), h), PAPER)
    else:                # te breed: boven en onder een rand
        canvas = Image.new("RGB", (w, round(w * A1)), PAPER)
    canvas.paste(img, ((canvas.width - w) // 2, (canvas.height - h) // 2))
    return canvas


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for src in sorted(SRC.glob("poster_*.jpg")):
        number = int(re.match(r"poster_(\d+)_", src.name).group(1))
        dst = OUT / f"T_Poster_{number:02d}.png"
        to_a1(Image.open(src).convert("RGB")).save(dst, optimize=True)
        print(f"{src.name} -> {dst.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
