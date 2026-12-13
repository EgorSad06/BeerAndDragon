# Сержант Гвоздёв для сна-обучения (Tutorial): свой персонаж -- бюст в шляпе инструктора, как плоские НПС игры
# (каракули чёрным контуром, как солдаты-«ларперы» Lvl3). Два кадра: calm (сжатые зубы) и yell (орёт).
# Запуск: python -I tools/sprites/tutorial_sergeant.py  ->  Assets/Game/Assets/Tutorial/sergeant_drawn_{calm,yell}.png
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Game', 'Assets', 'Tutorial')
W, H, S = 512, 640, 2          # рисуем вдвое крупнее, потом уменьшаем -- линии ровнее
INK = (20, 18, 16, 255)
SKIN = (238, 196, 164, 255)
FLUSH = (222, 92, 70, 120)
OLIVE = (104, 112, 58, 255)
OLIVE_D = (78, 84, 42, 255)
KHAKI = (186, 150, 92, 255)
KHAKI_D = (140, 108, 62, 255)
BAND = (84, 56, 32, 255)


def P(pts):
    return [(x * S, y * S) for x, y in pts]


def wobble(pts, amt, rnd):
    return [(x + rnd.uniform(-amt, amt), y + rnd.uniform(-amt, amt)) for x, y in pts]


def line(d, pts, w, rnd, col=INK, amt=1.2):
    pts = wobble(pts, amt, rnd)
    d.line(P(pts), fill=col, width=int(w * S), joint='curve')
    for x, y in pts:
        r = w * S / 2
        d.ellipse((x * S - r, y * S - r, x * S + r, y * S + r), fill=col)


def shape(d, pts, fill, rnd, w=5, amt=1.0):
    d.polygon(P(pts), fill=fill)
    line(d, pts + [pts[0]], w, rnd, amt=amt)


def ellipse_pts(cx, cy, rx, ry, n=40, a0=0, a1=2 * math.pi):
    return [(cx + rx * math.cos(a0 + (a1 - a0) * i / n), cy + ry * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def draw(yell, seed=7):
    rnd = random.Random(seed)
    img = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # ---- плечи и рубаха
    shirt = [(30, 640), (44, 560), (78, 522), (150, 496), (200, 482), (312, 482), (362, 496), (434, 522), (468, 560), (482, 640)]
    shape(d, shirt, OLIVE, rnd, 6)
    line(d, [(200, 482), (256, 560), (312, 482)], 5, rnd)                     # вырез воротника
    shape(d, [(200, 482), (256, 560), (226, 490)], OLIVE_D, rnd, 4)           # воротник
    shape(d, [(312, 482), (256, 560), (286, 490)], OLIVE_D, rnd, 4)
    for i in range(3):                                                        # нашивка-шевроны на рукаве
        y = 560 + i * 18
        line(d, [(62, y), (92, y + 16), (122, y)], 7, rnd, (232, 196, 70, 255), 0.6)
    shape(d, [(320, 572), (410, 572), (410, 598), (320, 598)], (230, 224, 200, 255), rnd, 4)   # нашивка с фамилией
    for i in range(6):
        x = 330 + i * 13
        line(d, [(x, 581), (x + 7, 589)], 3, rnd, INK, 0.4)

    # ---- шея и голова (квадратная челюсть)
    shape(d, [(206, 400), (306, 400), (312, 492), (200, 492)], SKIN, rnd, 5)
    head = [(150, 232), (156, 300), (168, 360), (196, 410), (232, 432), (280, 432), (316, 410), (344, 360), (356, 300), (362, 232)]
    head += [(330, 200), (256, 188), (182, 200)]
    shape(d, head, SKIN, rnd, 6)
    for cx in (148, 364):                                                     # уши
        shape(d, ellipse_pts(cx, 300, 16, 30, 16), SKIN, rnd, 5, 0.5)
    # злой румянец
    fl = Image.new('RGBA', img.size, (0, 0, 0, 0))
    fd = ImageDraw.Draw(fl)
    for cx in (196, 316):
        fd.ellipse(((cx - 34) * S, 300 * S, (cx + 34) * S, 350 * S), fill=FLUSH)
    fd.ellipse((200 * S, 212 * S, 312 * S, 250 * S), fill=(222, 92, 70, 70))
    fl = fl.filter(ImageFilter.GaussianBlur(10 * S))
    img.alpha_composite(fl)
    d = ImageDraw.Draw(img)

    # ---- брови домиком вниз, глазки, вена на виске
    line(d, [(178, 236), (206, 244), (238, 262)], 9, rnd)
    line(d, [(334, 236), (306, 244), (274, 262)], 9, rnd)
    for cx in (212, 300):
        shape(d, ellipse_pts(cx, 274, 18, 9, 18), (250, 248, 240, 255), rnd, 4, 0.4)
        d.ellipse(P([(cx - 4, 270), (cx + 4, 278)]), fill=INK)
    line(d, [(338, 254), (346, 266), (340, 278), (348, 292)], 4, rnd, (120, 60, 140, 255), 0.6)
    line(d, [(346, 266), (356, 262)], 3, rnd, (120, 60, 140, 255), 0.4)
    # нос
    line(d, [(256, 272), (250, 318), (240, 328), (256, 334), (270, 328)], 5, rnd)
    # морщины между бровей
    line(d, [(250, 248), (248, 262)], 3, rnd)
    line(d, [(262, 248), (264, 262)], 3, rnd)

    # ---- рот
    if yell:
        mouth = ellipse_pts(256, 386, 58, 42, 30)
        shape(d, mouth, (96, 14, 18, 255), rnd, 6, 0.6)
        shape(d, [(206, 366), (306, 366), (300, 380), (212, 380)], (250, 248, 236, 255), rnd, 3, 0.4)   # верхние зубы
        for x in range(222, 300, 14):
            line(d, [(x, 367), (x, 379)], 2, rnd, INK, 0.3)
        shape(d, ellipse_pts(256, 414, 30, 12, 16), (214, 76, 84, 255), rnd, 3, 0.4)                   # язык
        for i in range(9):                                                                              # брызги
            a = rnd.uniform(-2.6, -0.5) if i % 2 else rnd.uniform(0.3, 1.0)
            r = rnd.uniform(80, 130)
            x, y = 256 + math.cos(a) * r * 1.4, 386 + math.sin(a) * r * 0.5 + 30
            d.ellipse(P([(x - 4, y - 4), (x + 4, y + 4)]), fill=(170, 220, 255, 230), outline=INK)
    else:
        shape(d, [(212, 368), (300, 368), (296, 390), (216, 390)], (250, 248, 236, 255), rnd, 5, 0.5)
        line(d, [(214, 379), (298, 379)], 3, rnd, INK, 0.3)
        for x in range(226, 298, 12):
            line(d, [(x, 369), (x, 389)], 2, rnd, INK, 0.3)
        line(d, [(200, 372), (212, 368)], 4, rnd)
        line(d, [(312, 372), (300, 368)], 4, rnd)
    # щетина
    for _ in range(70):
        a = rnd.uniform(0.2, math.pi - 0.2)
        x, y = 256 + math.cos(a) * rnd.uniform(70, 96), 360 + math.sin(a) * rnd.uniform(30, 62)
        d.ellipse(P([(x - 1.2, y - 1.2), (x + 1.2, y + 1.2)]), fill=(70, 60, 54, 200))

    # ---- шляпа инструктора: широкие поля, тулья «четыре вмятины»
    brim = ellipse_pts(256, 206, 236, 34, 48)
    shape(d, brim, KHAKI, rnd, 6, 0.8)
    line(d, ellipse_pts(256, 210, 200, 22, 40, 0.15, math.pi - 0.15), 3, rnd, KHAKI_D, 0.5)
    crown = [(170, 204), (178, 150), (198, 104), (232, 74), (256, 66), (280, 74), (314, 104), (334, 150), (342, 204)]
    shape(d, crown, KHAKI, rnd, 6)
    shape(d, [(172, 182), (340, 182), (342, 204), (170, 204)], BAND, rnd, 4, 0.5)     # лента
    line(d, [(256, 70), (256, 128)], 4, rnd, KHAKI_D)                                 # вмятины
    line(d, [(232, 78), (220, 136)], 4, rnd, KHAKI_D)
    line(d, [(280, 78), (292, 136)], 4, rnd, KHAKI_D)
    line(d, [(200, 108), (186, 150)], 3, rnd, KHAKI_D)
    line(d, [(312, 108), (326, 150)], 3, rnd, KHAKI_D)
    # ремешок шляпы
    line(d, [(166, 214), (176, 300), (196, 404)], 3, rnd, BAND, 0.6)

    if yell:                                                                           # «!!» над головой
        for x0 in (402, 430):
            line(d, [(x0, 60), (x0 - 6, 120)], 9, rnd, (200, 30, 20, 255), 0.6)
            d.ellipse(P([(x0 - 13, 132), (x0 - 1, 144)]), fill=(200, 30, 20, 255))

    img = img.resize((W, H), Image.LANCZOS)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, yell in (('sergeant_drawn_calm', False), ('sergeant_drawn_yell', True)):
        p = os.path.abspath(os.path.join(OUT, name + '.png'))
        draw(yell).save(p)
        print(p)


if __name__ == '__main__':
    main()
