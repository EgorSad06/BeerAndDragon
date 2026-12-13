"""Зелень на мосту (Lvl3_Bridge): рисуется кодом, без исходников.
  - ivy_curtain.png -- плющ, свисающий завесой (сверху густо, книзу -- отдельные плети), прозрачный фон;
  - lichen.png      -- пятна лишайника (бледно-жёлто-зелёные кружева) для камня, прозрачный фон;
  - moss_clump.png  -- кочка мха (сбоку), прозрачный фон -- кладётся на парапеты и выступы.
Запуск: python -I tools/sprites/lvl3_bridge_green.py
"""
import math
import random
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Assets/Lvl3/Bridge"

LEAF = [(34, 66, 26), (46, 86, 32), (58, 104, 38), (74, 122, 44), (40, 74, 30), (88, 132, 52)]


def leaf(d, x, y, r, col, ang):
    """Листик плюща: три лопасти."""
    for k in (-1, 0, 1):
        a = ang + k * 0.75
        cx, cy = x + math.cos(a) * r * 0.55, y + math.sin(a) * r * 0.55
        rr = r * (0.62 if k else 0.72)
        d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=col + (255,))
    d.line((x, y, x + math.cos(ang) * r, y + math.sin(ang) * r), fill=(28, 44, 20, 255), width=1)


def ivy(w=256, h=512, seed=11):
    rnd = random.Random(seed)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # плети: от верхнего края вниз, разной длины, чуть виляют
    vines = []
    for i in range(16):
        x = rnd.uniform(6, w - 6)
        length = h * (rnd.uniform(0.35, 1.0) if i % 3 else rnd.uniform(0.75, 0.98))
        pts, y = [], 0.0
        while y < length:
            pts.append((x, y))
            y += 6
            x += rnd.uniform(-2.2, 2.2)
            x = min(max(x, 4), w - 4)
        vines.append(pts)
        d.line(pts, fill=(60, 52, 34, 255), width=2)
    # листья вдоль плетей, наверху -- гуще и крупнее
    for pts in vines:
        for j, (x, y) in enumerate(pts):
            k = 1.0 - y / h
            if rnd.random() > 0.35 + 0.6 * k:
                continue
            for _ in range(1 + int(k * 2.5)):
                r = rnd.uniform(5, 9) * (0.7 + 0.5 * k)
                leaf(d, x + rnd.uniform(-9, 9), y + rnd.uniform(-5, 5), r, rnd.choice(LEAF), rnd.uniform(0.6, 2.5))
    # густой край сверху
    for _ in range(260):
        x, y = rnd.uniform(0, w), rnd.uniform(0, h * 0.12)
        leaf(d, x, y, rnd.uniform(7, 11), rnd.choice(LEAF), rnd.uniform(0.6, 2.5))
    return im


def lichen(w=256, h=256, seed=5):
    rnd = random.Random(seed)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for _ in range(7):                            # пятна: кружево из мелких кружков вокруг центра
        cx, cy, R = rnd.uniform(40, w - 40), rnd.uniform(40, h - 40), rnd.uniform(18, 46)
        base = rnd.choice([(176, 182, 120), (160, 172, 110), (196, 190, 128), (140, 158, 104)])
        for _ in range(int(R * 9)):
            a, r = rnd.uniform(0, 6.283), R * math.sqrt(rnd.random())
            x, y = cx + math.cos(a) * r, cy + math.sin(a) * r
            s = rnd.uniform(1.5, 4.5) * (1.2 - r / R * 0.6)
            c = tuple(min(255, max(0, v + rnd.randint(-18, 18))) for v in base)
            d.ellipse((x - s, y - s, x + s, y + s), fill=c + (255,))
    return im


def moss(w=256, h=96, seed=3):
    rnd = random.Random(seed)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for _ in range(900):                          # кочка: ниже -- шире, сверху -- рваный край
        x = rnd.uniform(4, w - 4)
        top = h - (h - 10) * math.sin(math.pi * x / w) ** 0.6 * rnd.uniform(0.75, 1.0)
        y = rnd.uniform(top, h - 2)
        s = rnd.uniform(2, 5)
        g = rnd.choice([(52, 88, 30), (66, 104, 36), (80, 120, 40), (44, 72, 28), (96, 132, 48)])
        d.ellipse((x - s, y - s, x + s, y + s), fill=g + (255,))
    return im


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    ivy().save(OUT / "ivy_curtain.png")
    lichen().save(OUT / "lichen.png")
    moss().save(OUT / "moss_clump.png")
    print("ivy, lichen, moss ->", OUT)
