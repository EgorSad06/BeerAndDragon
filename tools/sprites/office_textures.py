"""Текстуры ретро-офиса в музыкальном центре (Lvl2_Boombox): 70-е, оранжевое, коричневое, жёлтое.

python tools/sprites/office_textures.py  ->  Assets/Game/Assets/Lvl2/Boombox/Maze/Textures/*.png

  wallpaper.png  -- обои: концентрические круги (жёлтый -> оранжевый -> красный -> коричневое «ядро»), бесшовные
  carpet.png     -- ковёр: рыже-коричневый с ворсом, бесшовный
  lobby_floor.png-- пол круглого холла: четверти кругов и полукруги, оранжево-красно-жёлтые плитки
  glass_crack.png-- трещины на стекле (белые линии на прозрачном, паутинка от точки удара)
  supergraphic.png -- большая цифра «05» с полосами для стены у входа
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Game", "Assets", "Lvl2", "Boombox", "Maze", "Textures")

CREAM = (236, 226, 205)
YELLOW = (236, 168, 38)
ORANGE = (232, 110, 30)
RED = (196, 52, 28)
DARKRED = (140, 34, 26)
BROWN = (78, 40, 24)


def wallpaper(size=256):
    """Плитка 2 x 2 круга, ядро смещено вбок (как на обоях 70-х), соседние -- зеркально."""
    img = Image.new("RGB", (size, size), CREAM)
    d = ImageDraw.Draw(img)
    cell = size // 2
    rings = [YELLOW, ORANGE, (220, 80, 30), RED, DARKRED]
    for cy in range(2):
        for cx in range(2):
            ox, oy = cx * cell + cell // 2, cy * cell + cell // 2
            r0 = cell * 0.47
            side = 1 if (cx + cy) % 2 == 0 else -1
            for k, col in enumerate(rings):
                r = r0 * (1 - k * 0.15)
                shift = side * (r0 - r) * 0.9
                d.ellipse([ox - r + shift, oy - r, ox + r + shift, oy + r], fill=col)
            rc = r0 * 0.32
            sx = ox + side * r0 * 0.5
            d.ellipse([sx - rc, oy - rc, sx + rc, oy + rc], fill=BROWN)
    return img


def carpet(size=128, seed=3):
    rng = random.Random(seed)
    img = Image.new("RGB", (size, size))
    px = img.load()
    for y in range(size):
        for x in range(size):
            n = rng.random()
            base = (150, 70, 30) if n > 0.12 else (120, 52, 24)
            j = rng.randint(-14, 14)
            px[x, y] = tuple(max(0, min(255, c + j)) for c in base)
    return img.filter(ImageFilter.SMOOTH)


def lobby_floor(size=256):
    img = Image.new("RGB", (size, size), ORANGE)
    d = ImageDraw.Draw(img)
    t = size // 4
    cols = [ORANGE, RED, YELLOW, (210, 90, 30), DARKRED]
    rng = random.Random(7)
    for j in range(4):
        for i in range(4):
            x, y = i * t, j * t
            bg = cols[(i + j * 2) % len(cols)]
            fg = cols[(i * 3 + j + 2) % len(cols)]
            d.rectangle([x, y, x + t, y + t], fill=bg)
            kind = (i + j) % 3
            if kind == 0:   # четверть круга из угла
                cx, cy = (x, y) if rng.random() < 0.5 else (x + t, y + t)
                d.pieslice([cx - t, cy - t, cx + t, cy + t], 0, 360, fill=fg)
            elif kind == 1:  # полукруг
                d.pieslice([x, y + t // 2, x + t, y + t + t // 2], 180, 360, fill=fg)
            else:            # круг с «часами»
                d.ellipse([x + 4, y + 4, x + t - 4, y + t - 4], fill=fg)
                d.line([x + t // 2, y + t // 2, x + t // 2, y + 10], fill=BROWN, width=2)
                d.line([x + t // 2, y + t // 2, x + t - 12, y + t // 2], fill=BROWN, width=2)
    return img


def glass_crack(size=256, seed=11):
    rng = random.Random(seed)
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)
    cx, cy = size * 0.42, size * 0.55
    rays = []
    for k in range(11):
        a = k / 11 * math.tau + rng.uniform(-0.2, 0.2)
        pts = [(cx, cy)]
        r = 0
        while r < size:
            r += rng.uniform(14, 30)
            a += rng.uniform(-0.25, 0.25)
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
        rays.append(pts)
        d.line(pts, fill=(255, 255, 255, 230), width=2)
    for ring in (24, 52, 90):          # поперечные трещины паутинки
        for k in range(len(rays)):
            p, q = rays[k], rays[(k + 1) % len(rays)]
            i = min(len(p) - 1, ring // 20)
            j = min(len(q) - 1, ring // 20)
            d.line([p[i], q[j]], fill=(255, 255, 255, 190), width=1)
    d.ellipse([cx - 6, cy - 6, cx + 6, cy + 6], fill=(255, 255, 255, 240))
    return img


def supergraphic(w=512, h=256):
    img = Image.new("RGB", (w, h), (205, 196, 180))
    d = ImageDraw.Draw(img)
    for k, col in enumerate([BROWN, RED, ORANGE, YELLOW]):    # диагональные полосы
        off = 250 + k * 46
        d.polygon([(off, h), (off + 40, h), (off + 40 + h, 0), (off + h, 0)], fill=col)
    try:
        font = ImageFont.truetype("arialbd.ttf", 230)
    except OSError:
        font = ImageFont.load_default()
    d.text((30, 0), "05", fill=(160, 140, 120), font=font)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    wallpaper().save(os.path.join(OUT, "wallpaper.png"))
    carpet().save(os.path.join(OUT, "carpet.png"))
    lobby_floor().save(os.path.join(OUT, "lobby_floor.png"))
    glass_crack().save(os.path.join(OUT, "glass_crack.png"))
    supergraphic().save(os.path.join(OUT, "supergraphic.png"))
    print("ok:", OUT)


if __name__ == "__main__":
    main()
