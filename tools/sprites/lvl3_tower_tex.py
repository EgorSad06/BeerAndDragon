"""Крыша башни (Lvl3_Tower): ритуальный круг Вендиго в центре арены.

rune_circle.png -- 1024x1024, прозрачный фон: два кольца, между ними руны, внутри -- рога (знак Вендиго)
и восьмиконечная звезда; линии белые со свечением (цвет даёт материал -- аддитивный, красно-оранжевый).
flagstones.png -- 512x512, бесшовные каменные плиты крыши (4x4 плиты, на крыше -- 6 м на картинку): серые с
разбросом тона, тёмные швы, трещины, сколы, пятна.
Запуск: python tools/sprites/lvl3_tower_tex.py
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Game", "Assets", "Lvl3", "Tower")
S = 1024
C = S / 2


def polar(r, a):
    return (C + r * math.cos(a), C + r * math.sin(a))


def rune(d, cx, cy, h, rng, w):
    """Угловатая руна высотой h: ствол и 1-3 ветки."""
    top, bot = cy - h / 2, cy + h / 2
    d.line([(cx, top), (cx, bot)], fill=255, width=w)
    for _ in range(rng.randint(1, 3)):
        y0 = rng.uniform(top, bot - h * 0.3)
        side = rng.choice([-1, 1])
        dy = rng.choice([-1, 1]) * h * rng.uniform(0.2, 0.35)
        d.line([(cx, y0), (cx + side * h * 0.32, y0 + dy)], fill=255, width=w)


def draw():
    lines = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(lines)
    w = 7
    for r in (500, 470, 330, 312):
        d.ellipse([C - r, C - r, C + r, C + r], outline=255, width=w if r in (500, 330) else 4)
    # руны по кругу, каждая повёрнута к центру
    rng = random.Random(7)
    n = 28
    for i in range(n):
        a = i / n * math.tau
        glyph = Image.new("L", (90, 120), 0)
        rune(ImageDraw.Draw(glyph), 45, 60, 96, rng, 7)
        g = glyph.rotate(-math.degrees(a) - 90, expand=True, resample=Image.BICUBIC)
        x, y = polar(400, a)
        lines.paste(255, (int(x - g.width / 2), int(y - g.height / 2)), g)
    # восьмиконечная звезда
    pts = [polar(312, i / 8 * math.tau - math.pi / 2) for i in range(8)]
    for i in range(8):
        d.line([pts[i], pts[(i + 3) % 8]], fill=255, width=5)
    # рога: два ветвистых рога из центра вверх-в-стороны
    for side in (-1, 1):
        base = (C + side * 28, C + 40)
        tip = (C + side * 170, C - 210)
        d.line([base, (C + side * 70, C - 60), tip], fill=255, width=12, joint="curve")
        for t, ln in ((0.35, 90), (0.6, 80), (0.82, 60)):
            px = base[0] + (tip[0] - base[0]) * t
            py = base[1] + (tip[1] - base[1]) * t - 40 * math.sin(t * math.pi)
            d.line([(px, py), (px + side * ln * 0.75, py - ln)], fill=255, width=9)
    # череп-«морда» под рогами
    d.polygon([(C - 60, C + 20), (C + 60, C + 20), (C + 34, C + 150), (C - 34, C + 150)], outline=255, width=8)
    for side in (-1, 1):
        d.ellipse([C + side * 30 - 16, C + 50, C + side * 30 + 16, C + 82], fill=255)

    glow = lines.filter(ImageFilter.GaussianBlur(14))
    alpha = Image.eval(Image.merge("L", [lines]), lambda v: v)
    a = Image.new("L", (S, S))
    a.paste(Image.eval(glow, lambda v: min(255, int(v * 1.6))))
    a = Image.composite(lines, a, lines)
    img = Image.merge("RGBA", (a, a, a, a))
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, "rune_circle.png"))
    return img


def flagstones():
    n, px = 4, 512
    rng = random.Random(11)
    img = Image.new("RGB", (px, px), (40, 38, 40))
    d = ImageDraw.Draw(img)
    cell = px // n
    for j in range(n):
        off = (cell // 2) if j % 2 else 0                    # ряды со сдвигом на полплиты
        for i in range(-1, n + 1):
            x0, y0 = i * cell + off, j * cell
            base = rng.randint(92, 128)
            tint = (base + rng.randint(-4, 4), base - 2 + rng.randint(-4, 4), base + 3 + rng.randint(-4, 4))
            for dx in (-px, 0, px):
                d.rectangle([x0 + dx + 4, y0 + 4, x0 + dx + cell - 5, y0 + cell - 5], fill=tint)
    # зерно и пятна
    pix = img.load()
    for _ in range(px * px // 3):
        x, y = rng.randrange(px), rng.randrange(px)
        r, g, b = pix[x, y]
        if r > 60:
            k = rng.randint(-14, 14)
            pix[x, y] = (max(0, r + k), max(0, g + k), max(0, b + k))
    for _ in range(26):                                      # тёмные пятна (сырость, копоть)
        x, y, r = rng.randrange(px), rng.randrange(px), rng.randint(10, 40)
        blot = Image.new("L", (px, px), 0)
        ImageDraw.Draw(blot).ellipse([x - r, y - r, x + r, y + r], fill=rng.randint(30, 70))
        blot = blot.filter(ImageFilter.GaussianBlur(r * 0.6))
        img = Image.composite(Image.new("RGB", (px, px), (30, 28, 32)), img, blot)
    d = ImageDraw.Draw(img)
    for _ in range(18):                                      # трещины
        x, y = rng.randrange(px), rng.randrange(px)
        pts = [(x, y)]
        for _ in range(rng.randint(3, 7)):
            x += rng.randint(-18, 18)
            y += rng.randint(-18, 18)
            pts.append((x, y))
        d.line(pts, fill=(48, 45, 50), width=2)
    img = img.filter(ImageFilter.SMOOTH)
    img.save(os.path.join(OUT, "flagstones.png"))
    return img


if __name__ == "__main__":
    im = draw()
    print("rune_circle.png", im.size)
    print("flagstones.png", flagstones().size)
