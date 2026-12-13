"""Текстуры коридоров замка Lvl3 (по референсам «3 лвл/референсы»): в Assets/Game/Assets/Lvl3/Castle/

  python tools/sprites/lvl3_castle_tex.py

  - wall_royal.png   -- синие обои с золотыми лилиями (плитка 128x128, лилии в шахматном порядке);
  - carpet_red.png   -- красная дорожка с золотой каймой по краям и ромбами (128x256, повтор вдоль);
  - banner_blue.png  -- синее знамя с лилией и бахромой (128x256);
  - frog_wizard.png  -- картина «лягушка-волшебник» (из tools/sprites/src/lvl3_frog_wizard.webp, 256 по высоте);
  - castle_stone.png / castle_stone_moss.png -- кладка из крупных тёсаных блоков (серо-бурый камень, тёмный шов,
    сколы и трещины; во втором -- мох снизу и потёки), плитка 128x128;
  - wall_royal_torn.png -- те же обои с лилиями, но ободранные: клочья, под ними кладка, следы когтей;
  - books.png     -- корешки книг на полках (для книжных шкафов), 128x128;
  - rug_red.png / rug_blue.png -- ковры с узором и бахромой, края потрёпаны (прозрачные дыры), 128x192;
  - cobweb.png    -- паутина в углу (прозрачная), 128x128;
  - crack.png     -- трещина с осыпью на стене (прозрачная), 128x128.
Пиксели крупные, без сглаживания -- как остальные PS1-текстуры. Случайность -- с фиксированным seed.
"""
from pathlib import Path

import random

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Assets/Lvl3/Castle"
SRC = ROOT / "tools/sprites/src"
GOLD = (214, 172, 64)
GOLD_DARK = (150, 110, 36)


def lily(d, cx, cy, s, col=GOLD, dark=GOLD_DARK):
    """Лилия (fleur-de-lis) высотой ~2s с центром (cx, cy)."""
    # средний лепесток -- копьё
    d.polygon([(cx, cy - s), (cx + s * 0.28, cy - s * 0.35), (cx + s * 0.18, cy + s * 0.15),
               (cx - s * 0.18, cy + s * 0.15), (cx - s * 0.28, cy - s * 0.35)], fill=col, outline=dark)
    # боковые лепестки -- загнутые
    for k in (-1, 1):
        d.polygon([(cx + k * s * 0.12, cy + s * 0.1), (cx + k * s * 0.55, cy - s * 0.55), (cx + k * s * 0.85, cy - s * 0.35),
                   (cx + k * s * 0.7, cy - s * 0.05), (cx + k * s * 0.45, cy + s * 0.2)], fill=col, outline=dark)
        d.ellipse((cx + k * s * 0.85 - s * 0.12, cy - s * 0.5, cx + k * s * 0.85 + s * 0.12, cy - s * 0.26), fill=col)
    # перевязь и ножка
    d.rectangle((cx - s * 0.5, cy + s * 0.18, cx + s * 0.5, cy + s * 0.34), fill=col, outline=dark)
    d.polygon([(cx - s * 0.16, cy + s * 0.34), (cx + s * 0.16, cy + s * 0.34), (cx + s * 0.3, cy + s * 0.8),
               (cx, cy + s * 0.6), (cx - s * 0.3, cy + s * 0.8)], fill=col, outline=dark)


def wall_royal():
    im = Image.new("RGB", (128, 128), (34, 92, 160))
    d = ImageDraw.Draw(im)
    for y in range(0, 128, 4):                     # лёгкие вертикальные полосы ткани
        d.line((0, y, 127, y), fill=(31, 86, 150))
    for cx, cy in ((32, 30), (96, 94), (96, -34), (32, 158), (-32, 94), (160, 30)):
        lily(d, cx, cy, 16)
    im.save(OUT / "wall_royal.png")


def carpet_red():
    w, h = 128, 256
    im = Image.new("RGB", (w, h), (142, 18, 22))
    d = ImageDraw.Draw(im)
    for x in (6, w - 14):                           # золотая кайма
        d.rectangle((x, 0, x + 7, h), fill=GOLD)
        d.line((x + 3, 0, x + 3, h), fill=GOLD_DARK)
    d.rectangle((16, 0, 19, h), fill=(100, 10, 14))
    d.rectangle((w - 20, 0, w - 17, h), fill=(100, 10, 14))
    for y in range(0, h, 64):                       # ромбы по центру
        cx, cy = w // 2, y + 32
        d.polygon([(cx, cy - 22), (cx + 22, cy), (cx, cy + 22), (cx - 22, cy)], outline=GOLD, fill=(120, 14, 18))
        d.polygon([(cx, cy - 8), (cx + 8, cy), (cx, cy + 8), (cx - 8, cy)], fill=GOLD)
    for y in range(0, h, 2):                        # ворс
        if y % 6 == 0:
            d.line((20, y, w - 21, y), fill=(132, 16, 20))
    im.save(OUT / "carpet_red.png")


def banner_blue():
    w, h = 128, 256
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.polygon([(0, 0), (w - 1, 0), (w - 1, h - 40), (w // 2, h - 1), (0, h - 40)], fill=(28, 70, 150, 255), outline=GOLD)
    d.rectangle((0, 0, w - 1, 10), fill=GOLD)
    lily(d, w // 2, 100, 34)
    im.save(OUT / "banner_blue.png")


def frog_painting():
    im = Image.open(SRC / "lvl3_frog_wizard.webp").convert("RGB")
    k = 256 / im.height
    im.resize((round(im.width * k), 256), Image.LANCZOS).save(OUT / "frog_wizard.png")


def stone_blocks(moss):
    """Кладка: 4 ряда блоков разной длины, ряды со сдвигом; у каждого блока свой оттенок, сколы, шов темнее."""
    rnd = random.Random(31 if moss else 17)
    n = 128
    im = Image.new("RGB", (n, n), (52, 48, 44))
    d = ImageDraw.Draw(im)
    rows = [0, 30, 64, 96, 128]
    for r in range(4):
        y0, y1 = rows[r] + 2, rows[r + 1] - 2
        x = -rnd.randint(0, 30) if r % 2 else 0
        while x < n:
            w = rnd.randint(30, 52)
            g = rnd.randint(98, 132)
            base = (g, int(g * 0.95), int(g * 0.88))
            for xx in (x, x - n, x + n):                 # плитка: блок через край -- с другой стороны тоже
                d.rectangle((xx + 2, y0, xx + w - 2, y1), fill=base)
                d.line((xx + 2, y0, xx + w - 2, y0), fill=tuple(min(255, c + 22) for c in base))   # свет сверху
                d.line((xx + 2, y1, xx + w - 2, y1), fill=tuple(int(c * 0.7) for c in base))
            x += w
    px = im.load()
    for _ in range(2600):                                # зерно камня
        x, y = rnd.randrange(n), rnd.randrange(n)
        c = px[x, y]
        if c[0] > 70:
            k = rnd.uniform(0.82, 1.12)
            px[x, y] = tuple(max(0, min(255, int(v * k))) for v in c)
    for _ in range(7):                                   # трещины
        x, y = rnd.randrange(n), rnd.randrange(n)
        for _ in range(rnd.randint(6, 14)):
            nx, ny = x + rnd.randint(-3, 3), y + rnd.randint(1, 4)
            d.line((x, y, nx, ny), fill=(40, 37, 34))
            x, y = nx % n, ny % n
    for _ in range(14):                                  # сколы на углах
        x, y = rnd.randrange(n), rnd.randrange(n)
        d.ellipse((x, y, x + rnd.randint(2, 5), y + rnd.randint(2, 4)), fill=(66, 61, 56))
    if moss:
        for _ in range(900):
            x = rnd.randrange(n)
            y = int(n - abs(rnd.gauss(0, 34))) % n
            g = rnd.randint(70, 110)
            d.point((x, y), fill=(int(g * 0.55), g, int(g * 0.4)))
        for _ in range(10):                              # потёки
            x, y = rnd.randrange(n), rnd.randrange(n // 2)
            d.line((x, y, x, y + rnd.randint(10, 40)), fill=(70, 74, 58))
    im.save(OUT / ("castle_stone_moss.png" if moss else "castle_stone.png"))


def wall_royal_torn():
    rnd = random.Random(5)
    im = Image.open(OUT / "wall_royal.png").convert("RGB")
    stone = Image.open(OUT / "castle_stone.png").convert("RGB")
    mask = Image.new("L", im.size, 0)
    d = ImageDraw.Draw(mask)
    for _ in range(6):                                   # клочья содранных обоев
        cx, cy = rnd.randrange(12, 116), rnd.randrange(12, 116)
        pts = []
        for i in range(16):
            a = i / 16 * 6.283
            r = rnd.randint(4, 15)
            pts.append((cx + r * __import__("math").cos(a), cy + r * __import__("math").sin(a) * 1.4))
        d.polygon(pts, fill=255)
    im.paste(stone, (0, 0), mask)
    edge = mask.filter(ImageFilter.FIND_EDGES)
    im.paste((210, 200, 170), (0, 0), edge)              # светлый край бумаги
    dd = ImageDraw.Draw(im)
    for _ in range(3):                                   # следы когтей -- по четыре полосы
        x, y = rnd.randrange(100), rnd.randrange(80)
        for k in range(4):
            dd.line((x + k * 4, y, x + k * 4 + 10, y + 34), fill=(18, 40, 70), width=1)
    im.save(OUT / "wall_royal_torn.png")


def books():
    rnd = random.Random(9)
    im = Image.new("RGB", (128, 128), (40, 26, 16))
    d = ImageDraw.Draw(im)
    cols = [(120, 24, 22), (30, 60, 110), (36, 80, 40), (110, 80, 30), (70, 40, 70), (140, 120, 80), (30, 30, 30)]
    for shelf in range(4):
        y1 = shelf * 32 + 30
        d.rectangle((0, y1, 127, y1 + 2), fill=(70, 46, 26))
        x = 1
        while x < 126:
            w = rnd.randint(3, 7)
            h = rnd.randint(18, 27)
            if rnd.random() < 0.12:                      # пусто -- книги растащили
                x += rnd.randint(6, 14)
                continue
            c = rnd.choice(cols)
            d.rectangle((x, y1 - h, x + w - 1, y1 - 1), fill=c)
            d.line((x, y1 - h + 3, x + w - 1, y1 - h + 3), fill=GOLD_DARK)
            d.line((x, y1 - 5, x + w - 1, y1 - 5), fill=GOLD_DARK)
            x += w
        if rnd.random() < 0.6:                           # завалившаяся книга
            d.polygon([(x - 20, y1 - 1), (x - 4, y1 - 16), (x, y1 - 12), (x - 16, y1 - 1)], fill=rnd.choice(cols))
    im.save(OUT / "books.png")


def rug(name, field, border, seed):
    rnd = random.Random(seed)
    w, h = 128, 192
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rectangle((6, 8, w - 7, h - 9), fill=field + (255,))
    d.rectangle((6, 8, w - 7, h - 9), outline=border + (255,), width=8)
    d.rectangle((18, 20, w - 19, h - 21), outline=GOLD + (255,), width=2)
    cx, cy = w // 2, h // 2
    for r, c in ((44, border), (30, GOLD), (16, field), (8, border)):
        d.polygon([(cx, cy - r * 1.4), (cx + r, cy), (cx, cy + r * 1.4), (cx - r, cy)], fill=c + (255,))
    for y in range(30, h - 30, 22):                      # мелкий узор
        for x in (28, w - 28):
            d.polygon([(x, y - 5), (x + 5, y), (x, y + 5), (x - 5, y)], fill=GOLD + (255,))
    for x in range(8, w - 8, 3):                         # бахрома
        d.line((x, 0, x, 8), fill=(220, 210, 180, 255))
        d.line((x, h - 9, x, h - 1), fill=(220, 210, 180, 255))
    for _ in range(5):                                   # потрёпано: дыры и подпалины
        x, y = rnd.randrange(10, w - 10), rnd.randrange(10, h - 10)
        r = rnd.randint(3, 9)
        d.ellipse((x - r - 2, y - r - 2, x + r + 2, y + r + 2), fill=(50, 30, 20, 255))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(0, 0, 0, 0))
    im.save(OUT / name)


def cobweb():
    import math
    rnd = random.Random(3)
    n = 128
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    col = (235, 235, 230, 210)
    spokes = [i / 9 * math.pi / 2 for i in range(10)]
    for a in spokes:                                     # лучи из угла (0, 0)
        d.line((0, 0, math.cos(a) * 127, math.sin(a) * 127), fill=col)
    for r in range(12, 124, 12):                         # провисшие нити между лучами
        for i in range(len(spokes) - 1):
            a0, a1 = spokes[i], spokes[i + 1]
            rr = r + rnd.randint(-2, 2)
            p0 = (math.cos(a0) * rr, math.sin(a0) * rr)
            p1 = (math.cos(a1) * rr, math.sin(a1) * rr)
            mid = ((p0[0] + p1[0]) / 2 * 0.9, (p0[1] + p1[1]) / 2 * 0.9)
            d.line([p0, mid, p1], fill=col)
    im.save(OUT / "cobweb.png")


def crack():
    rnd = random.Random(11)
    n = 128
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    def branch(x, y, ang, length, width):
        import math
        for _ in range(length):
            nx = x + math.cos(ang) * 4
            ny = y + math.sin(ang) * 4
            d.line((x, y, nx, ny), fill=(20, 18, 16, 255), width=width)
            x, y = nx, ny
            ang += rnd.uniform(-0.5, 0.5)
            if rnd.random() < 0.12 and width > 1:
                branch(x, y, ang + rnd.choice((-0.9, 0.9)), length // 2, width - 1)
    branch(64, 4, 1.57, 28, 3)
    d.ellipse((40, 100, 90, 127), fill=(70, 64, 58, 200))  # осыпь внизу
    im.save(OUT / "crack.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    wall_royal()
    carpet_red()
    banner_blue()
    frog_painting()
    stone_blocks(False)
    stone_blocks(True)
    wall_royal_torn()
    books()
    rug("rug_red.png", (120, 22, 26), (30, 44, 90), 1)
    rug("rug_blue.png", (28, 50, 100), (130, 30, 30), 2)
    cobweb()
    crack()
    print("saved to", OUT)
