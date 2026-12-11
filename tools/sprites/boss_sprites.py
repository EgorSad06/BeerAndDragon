"""Картинки босса музыкального центра (Свинтус) и его арены-библиотеки.

python tools/sprites/boss_sprites.py  ->  Assets/Game/Assets/Lvl2/Boombox/Boss/*.png

Из присланных картинок (tools/sprites/src):
  svintus_boss.png   -- Свинтус (svintus_boss.jpg): серый фон вырезан заливкой от краёв, края смягчены
  explosion_sheet.png-- взрыв (explosion.gif): белый фон -> прозрачный, 14 кадров от вспышки до дыма листом 5 x 3 (192 x 272)
  crosshair.png      -- красный прицел (crosshair.jpg): белый -> прозрачный
  shyrdak.png        -- ковёр-самолёт (shyrdak.jpg, киргизский войлочный ковёр), 512 x 1024
Нарисованные здесь же (бесшовные):
  books.png          -- полка с книгами: два ряда корешков разной высоты и цвета, золотые полоски, доска полки
  marble_floor.png   -- пол атриума: бежевый мрамор плитами с тёмной вставкой по швам, как в библиотеке
  marble_white.png   -- белый мрамор парапетов и колонн
  gallery_carpet.png -- тёмно-красный ковёр галерей
  skylight.png       -- потолок-фонарь: треугольные кессоны, белые рёбра, светлое небо в ячейках
"""
import math
import os
import random
from collections import deque

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "src")
OUT = os.path.join(HERE, "..", "..", "Assets", "Game", "Assets", "Lvl2", "Boombox", "Boss")


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name))
    print(name, img.size)


# ---------------------------------------------------------------- из присланного

def flood(im, ok):
    """Фон -- всё, что связано с краем картинки шагами ok(сосед, текущий)."""
    h, w = im.shape[:2]
    bg = np.zeros((h, w), bool)
    q = deque()
    for x in range(w):
        q.append((0, x)); q.append((h - 1, x))
    for y in range(h):
        q.append((y, 0)); q.append((y, w - 1))
    for y, x in q:
        bg[y, x] = True
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and ok(im[ny, nx], im[y, x]):
                bg[ny, nx] = True
                q.append((ny, nx))
    return bg


def svintus():
    im = np.asarray(Image.open(os.path.join(SRC, "svintus_boss.jpg")).convert("RGB")).astype(np.int32)
    # серый фон: шаг к соседу маленький, цвет почти без насыщенности
    bg = flood(im, lambda c, p: int(c.max() - c.min()) < 22 and int(np.abs(c - p).max()) < 9)
    alpha = Image.fromarray(np.where(bg, 0, 255).astype(np.uint8))
    alpha = alpha.filter(ImageFilter.MinFilter(7)).filter(ImageFilter.GaussianBlur(1.5))
    rgba = Image.fromarray(im.astype(np.uint8)).convert("RGBA")
    rgba.putalpha(alpha)
    rgba = rgba.crop(rgba.getbbox())
    side = max(rgba.size)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.paste(rgba, ((side - rgba.width) // 2, side - rgba.height))      # ноги -- по нижнему краю
    save(sq.resize((512, 512), Image.LANCZOS), "svintus_boss.png")


def explosion():
    gif = Image.open(os.path.join(SRC, "explosion.gif"))
    cw, ch, cols, rows = 192, 272, 5, 3
    order = list(range(9, 17)) + list(range(0, 6))     # гифка начинается с середины взрыва; 6-8 -- почти пустые
    sheet = Image.new("RGBA", (cw * cols, ch * rows), (0, 0, 0, 0))
    for f, src in enumerate(order):
        gif.seek(src)
        fr = np.asarray(gif.convert("RGB")).astype(np.int32)
        bg = flood(fr, lambda c, p: int(c.min()) > 200)                       # белый фон от краёв, середина взрыва -- нет
        a = np.where(bg, 0, 255).astype(np.uint8)
        rgba = np.dstack([fr.astype(np.uint8), a])
        img = Image.fromarray(rgba, "RGBA").resize((cw, ch), Image.NEAREST)
        sheet.paste(img, ((f % cols) * cw, (f // cols) * ch))
    print("explosion frames:", len(order))
    save(sheet, "explosion_sheet.png")


def crosshair():
    im = np.asarray(Image.open(os.path.join(SRC, "crosshair.jpg")).convert("RGB")).astype(np.int32)
    red = np.clip(im[:, :, 0] - (im[:, :, 1] + im[:, :, 2]) // 2, 0, 255)
    a = np.clip(red * 255 // 180, 0, 255).astype(np.uint8)
    rgba = np.dstack([np.full_like(a, 255), np.full_like(a, 20), np.full_like(a, 40), a])
    img = Image.fromarray(rgba, "RGBA")
    save(img.crop(img.getbbox()).resize((256, 256), Image.LANCZOS), "crosshair.png")


def shyrdak():
    save(Image.open(os.path.join(SRC, "shyrdak.jpg")).convert("RGB").resize((512, 1024), Image.LANCZOS), "shyrdak.png")


# ---------------------------------------------------------------- нарисованное

BOOK_COLORS = [(120, 28, 24), (88, 22, 20), (52, 34, 22), (96, 62, 30), (36, 58, 40), (28, 40, 70), (150, 120, 70),
               (210, 196, 160), (30, 26, 24), (140, 54, 30), (70, 20, 40), (180, 150, 90)]


def books(size=512, seed=3):
    rnd = random.Random(seed)
    img = Image.new("RGB", (size, size), (24, 16, 10))
    d = ImageDraw.Draw(img)
    row = size // 2
    for r in range(2):
        top, bottom = r * row, (r + 1) * row - 18
        d.rectangle([0, bottom, size, (r + 1) * row], fill=(92, 60, 34))             # доска полки
        d.line([0, bottom, size, bottom], fill=(130, 90, 52), width=3)
        x = 0
        while x < size:
            bw = rnd.randint(14, 34)
            bh = rnd.randint(int(row * 0.62), int(row * 0.9))
            c = rnd.choice(BOOK_COLORS)
            tilt = rnd.random() < 0.06
            x1 = min(size, x + bw)
            d.rectangle([x, bottom - bh, x1 - 2, bottom], fill=c)
            shade = tuple(max(0, v - 30) for v in c)
            d.line([x1 - 3, bottom - bh, x1 - 3, bottom], fill=shade, width=2)
            for band in range(rnd.choice([0, 2, 2, 3])):                             # золотые полоски
                y = bottom - bh + 12 + band * 10
                d.line([x + 2, y, x1 - 4, y], fill=(196, 160, 72), width=2)
            if rnd.random() < 0.5:
                y = bottom - bh // 2
                d.rectangle([x + 3, y - 10, x1 - 5, y + 10], fill=tuple(min(255, v + 40) for v in c))
            x = x1 + (rnd.randint(4, 14) if tilt else 0)
    return img.filter(ImageFilter.GaussianBlur(0.4))


def marble_noise(size, seed, scale):
    rnd = np.random.default_rng(seed)
    acc = np.zeros((size, size))
    for o in range(5):
        n = 4 * 2 ** o
        g = rnd.random((n, n))
        g = np.asarray(Image.fromarray((g * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)) / 255.0
        acc += g / (2 ** o)
    yy, xx = np.mgrid[0:size, 0:size] / size
    veins = np.abs(np.sin((xx * 3 + yy * 2) * math.pi * scale + acc * 6))
    return acc / acc.max(), veins


def marble(size, seed, base, vein, dark_amount):
    acc, veins = marble_noise(size, seed, 1.5)
    v = np.clip(1 - veins, 0, 1) ** 8
    col = np.array(base, float)[None, None, :] * (0.9 + 0.12 * acc[:, :, None])
    col = col * (1 - v[:, :, None] * dark_amount) + np.array(vein, float)[None, None, :] * v[:, :, None] * dark_amount
    return Image.fromarray(np.clip(col, 0, 255).astype(np.uint8))


def marble_floor(size=512):
    img = marble(size, 11, (214, 190, 150), (120, 92, 60), 0.6)
    d = ImageDraw.Draw(img)
    s = size // 2
    for i in range(2):                                         # плиты 2 x 2 с тёмной вставкой по швам
        for j in range(2):
            x, y = i * s, j * s
            d.rectangle([x, y, x + s - 1, y + s - 1], outline=(96, 66, 40), width=6)
            d.rectangle([x + 16, y + 16, x + s - 17, y + s - 17], outline=(176, 150, 112), width=3)
    return img


def gallery_carpet(size=256):
    rnd = np.random.default_rng(5)
    base = np.array([110, 22, 20], float)
    n = rnd.normal(0, 7, (size, size))
    img = np.clip(base[None, None, :] + n[:, :, None], 0, 255).astype(np.uint8)
    im = Image.fromarray(img)
    d = ImageDraw.Draw(im)
    for k in range(0, size, 64):                               # едва заметный ромбик
        d.polygon([(k + 32, 20), (k + 52, 40), (k + 32, 60), (k + 12, 40)], outline=(132, 36, 30))
    return im


def skylight(size=512):
    img = Image.new("RGB", (size, size), (238, 240, 236))
    d = ImageDraw.Draw(img)
    n = 4
    s = size / n
    h = s
    for row in range(n):
        for col in range(n * 2 + 1):
            x = col * s / 2 - s / 2
            y0, y1 = row * h, (row + 1) * h
            up = (col + row) % 2 == 0
            tri = [(x, y1), (x + s / 2, y0), (x + s, y1)] if up else [(x, y0), (x + s / 2, y1), (x + s, y0)]
            cx, cy = x + s / 2, (y0 + y1) / 2
            for k in range(10, 0, -1):                          # кессон: от краёв к центру светлее и голубее
                t = k / 10
                pts = [(cx + (px - cx) * t * 0.82, cy + (py - cy) * t * 0.82) for px, py in tri]
                c = (int(200 + 50 * (1 - t)), int(214 + 38 * (1 - t)), int(226 + 29 * (1 - t)))
                d.polygon(pts, fill=c)
            d.line(tri + [tri[0]], fill=(252, 252, 250), width=7)
    return img


if __name__ == "__main__":
    svintus()
    explosion()
    crosshair()
    shyrdak()
    save(books(), "books.png")
    save(marble_floor(), "marble_floor.png")
    save(marble(512, 23, (236, 234, 228), (150, 146, 140), 0.45), "marble_white.png")
    save(gallery_carpet(), "gallery_carpet.png")
    save(skylight(), "skylight.png")
