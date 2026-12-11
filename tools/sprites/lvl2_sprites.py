"""Картинки второго уровня (Lvl2), пересобираются этим скриптом:

  - npc/Tesserik/tesserik_sheet.png -- Тесерик целиком спрайтом: тессеракт, вращающийся в 4D (плоскость XW),
    на ногах из tesserik_legs.png; FRAMES кадров одного оборота на 90 градусов (тессеракт переходит сам в себя,
    поэтому петля бесшовная), лист COLS x ROWS кадров FW x FH. В игре кадры листает SpriteSheet.
  - Lvl2/tex_grass_grey.png -- серая трава для холма (из SBS Grass_09, обесцвечена);
  - Lvl2/tex_tuft_grey.png -- серый пучок травы (из Vegetation Grass_P_01, альфа сохраняется);
  - Resources/UI/Fog/EdgeFog.png -- клубы тумана, наползающие с краёв экрана у границы уровня (EdgeFog):
    слева плотные, вправо редеют до прозрачного.
  - npc/Svintus/svintus_card.png -- фотокарточка мистера Есения Свинтуса (из tools/sprites/src/svintus.jpg): старое фото
    в белой рамке с широким низом, чуть выцветшее, с виньеткой; её показывает диалог Тесерика (Dialogue.Line.picture).
  - npc/Harlequin/harlequin.png -- Арлекино у дома на холме: третья фигура с картинки tools/sprites/src/surreal_figures.jpg
    (гитара с лицом, щупальцами и ножками), белый фон вырезан заливкой от краёв -- белая дека гитары внутри контура остаётся.
  - Lvl2/cat_moon.png -- кот-луна в небе Lvl2 (SkyMoon): луна src/moon.png с фото кота src/moon_cat.png (умножение);
  - Lvl2/cat_sun.png -- кот-солнце в дневном небе Lvl2 (после победы над Свинтусом, Lvl2Daylight): жёлто-оранжевый диск
    с лучами-треугольниками, тот же кот src/moon_cat.png умножением (оранжевые «моря»); вне диска и лучей -- прозрачно;
  - Lvl2/sky_notes.png -- ноты, летящие из колонки-бумбокса по дневному небу (частицы): 2 x 2 ноты белым с тёмной
    обводкой, цвет даёт частица.
  - npc/Harlequin/gramota.png -- грамота «Почётный идиот», которую Арлекино вручает в ссоре («НА БУМАГУ!»),
    из tools/sprites/src/gramota.jpg (уменьшена, меньше оттенков);
  - Lvl2/sky_fish.png -- рыба, что летает стаями в небе Lvl2 (SkyFish), из tools/sprites/src/sky_fish.jpg: фон -- чисто
    белый (255), брюхо -- светло-серое (~225), поэтому заливка от краёв идёт только по почти чистому белому.
  - npc/YogaClass/<имя>.png -- друзья Арлекино, класс йоги на Lvl2 (YogaFriend): персонажи с листа
    tools/sprites/src/miro_friends.jpg и две фигуры с surreal_figures.jpg (Арлекин на тумбе, птица на кубике);
    рамки -- FRIENDS, фон -- почти белое, связанное с краями рамки, плюс крупные чисто белые дыры внутри контура;
    из рамки берутся только крупные куски (чужие кончики, залезшие в рамку, отброшены).
  - npc/YogaLemon/yoga_lemon.png -- Йог-мастер Лимон в розовых очках (из tools/sprites/src/yoga_lemon.jpg).
  - Lvl2/HarlequinRoom/*.png -- комната Арлекино (вечеринка), по картине-образцу: wall.png -- бежевая штукатурка
    мазками, floor.png -- коричневый пол мазками, window.png -- картинка в окне (синее небо, чёрная пирамида, красный
    язык пламени, чёрное лохматое солнце), star.png -- чёрная восьмиконечная звезда на прозрачном.

Запуск из корня проекта:  python tools/sprites/lvl2_sprites.py
Нужны Pillow и numpy.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
A = os.path.join(ROOT, "Assets", "Game", "Assets")

FRAMES, COLS, ROWS = 24, 6, 4
FW, FH = 256, 384           # кадр: 1.6 x 2.4 м в игре (160 px на метр)
PPM = 160
CUBE = 0.78                 # размер тессеракта относительно ног (ноги -- 1 м)
SS = 3                      # сглаживание: рисуем в SS раз крупнее и уменьшаем


def vertex(i):
    return [1.0 if (i >> b) & 1 else -1.0 for b in range(4)]


EDGES = [(a, a | (1 << b)) for a in range(16) for b in range(4) if not a & (1 << b)]


def project(angle):
    """16 вершин -> 3D: поворот в плоскости XW, перспектива из 4D, затем наклон камеры (как на гифке)."""
    c, s = math.cos(angle), math.sin(angle)
    dist4, size = 3.0, 0.5
    scale = size * (dist4 - 1.0) / dist4          # внешний куб (w = +1) -- полуребро size
    pts = []
    for i in range(16):
        x, y, z, w = vertex(i)
        x, w = x * c - w * s, x * s + w * c
        k = dist4 / (dist4 - w) * scale
        p = np.array([x * k, y * k, z * k])
        # вид чуть сверху и сбоку
        ay, ax = math.radians(28), math.radians(-18)
        p = np.array([p[0] * math.cos(ay) + p[2] * math.sin(ay), p[1], -p[0] * math.sin(ay) + p[2] * math.cos(ay)])
        p = np.array([p[0], p[1] * math.cos(ax) - p[2] * math.sin(ax), p[1] * math.sin(ax) + p[2] * math.cos(ax)])
        pts.append(p)
    return pts


def to_screen(p, cx, cy, ppm):
    cam = 4.5                                     # лёгкая перспектива 3D
    k = cam / (cam + p[2])
    return cx + p[0] * k * ppm, cy - p[1] * k * ppm, p[2]


def shade(base, depth):
    t = max(0.0, min(1.0, (depth + 0.8) / 1.6))   # дальше -- темнее
    f = 1.0 - 0.45 * t
    return tuple(int(min(255, ch * f)) for ch in base)


def draw_tesseract(img, angle, cx, cy, ppm):
    d = ImageDraw.Draw(img)
    pts = [to_screen(p, cx, cy, ppm) for p in project(angle)]
    blue = (55, 105, 235)
    items = []
    for a, b in EDGES:
        items.append(((pts[a][2] + pts[b][2]) * 0.5, "e", a, b))
    for i in range(16):
        items.append((pts[i][2] - 0.01, "v", i, i))
    items.sort(key=lambda t: -t[0])               # дальние -- первыми
    r_edge, r_vert = 0.034 * ppm, 0.062 * ppm
    for depth, kind, a, b in items:
        col = shade(blue, depth)
        if kind == "e":
            (x0, y0, _), (x1, y1, _) = pts[a], pts[b]
            d.line([(x0, y0), (x1, y1)], fill=col, width=int(r_edge * 2))
            hi = tuple(min(255, int(ch * 1.45 + 30)) for ch in col)          # блик вдоль трубки
            d.line([(x0 - r_edge * 0.35, y0 - r_edge * 0.35), (x1 - r_edge * 0.35, y1 - r_edge * 0.35)],
                   fill=hi, width=max(1, int(r_edge * 0.6)))
        else:
            x, y, _ = pts[a]
            d.ellipse([x - r_vert, y - r_vert, x + r_vert, y + r_vert], fill=col)
            hi = tuple(min(255, int(ch * 1.6 + 50)) for ch in col)
            d.ellipse([x - r_vert * 0.55, y - r_vert * 0.6, x - r_vert * 0.05, y - r_vert * 0.1], fill=hi)


def tesserik_sheet():
    legs = Image.open(os.path.join(A, "npc", "Tesserik", "tesserik_legs.png")).convert("RGBA")
    legs_h = int(1.0 * PPM * SS)
    legs = legs.resize((int(legs_h * legs.width / legs.height), legs_h), Image.LANCZOS)
    sheet = Image.new("RGBA", (FW * COLS, FH * ROWS), (0, 0, 0, 0))
    for f in range(FRAMES):
        big = Image.new("RGBA", (FW * SS, FH * SS), (0, 0, 0, 0))
        big.alpha_composite(legs, ((FW * SS - legs.width) // 2, FH * SS - legs.height))
        angle = f / FRAMES * math.pi * 0.5
        cube = CUBE * PPM * SS
        cube_cy = FH * SS - legs_h - 0.42 * cube                # низ куба -- на бёдрах
        draw_tesseract(big, angle, FW * SS * 0.5, cube_cy, cube)
        small = big.resize((FW, FH), Image.LANCZOS)
        a = np.array(small)
        a[..., 3] = np.where(a[..., 3] > 110, 255, 0)      # жёсткая альфа (вырезка в шейдере)
        sheet.paste(Image.fromarray(a), ((f % COLS) * FW, (f // COLS) * FH))
    out = os.path.join(A, "npc", "Tesserik", "tesserik_sheet.png")
    sheet.save(out)
    print("sheet", out, sheet.size)


def grey(path_in, path_out, keep_alpha, darken=0.82, tint=(1.0, 1.0, 1.02)):
    im = Image.open(path_in).convert("RGBA")
    a = np.array(im).astype(np.float32)
    lum = a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11
    lum = (lum - lum.mean()) * 1.25 + lum.mean()        # чуть контрастнее, чтобы не было «грязи»
    for c in range(3):
        a[..., c] = np.clip(lum * darken * tint[c], 0, 255)
    if not keep_alpha:
        a[..., 3] = 255
    Image.fromarray(a.astype(np.uint8)).save(path_out)
    print("grey", path_out)


def edge_fog():
    W, H = 512, 512
    rng = np.random.default_rng(7)
    layers = []
    for count, rmin, rmax, blur in ((45, 45, 110, 22), (140, 14, 40, 7)):   # крупные клубы и мелкие завитки
        img = Image.new("L", (W, H), 0)
        d = ImageDraw.Draw(img)
        for _ in range(count):                             # гуще у левого края
            x = abs(rng.normal(0, 0.3)) * W
            y = rng.uniform(-0.1, 1.1) * H
            r = rng.uniform(rmin, rmax)
            d.ellipse([x - r, y - r, x + r, y + r], fill=int(rng.uniform(110, 255)))
        layers.append(np.array(img.filter(ImageFilter.GaussianBlur(blur))).astype(np.float32) / 255.0)
    a = np.clip(layers[0] * 0.95 + layers[1] * 0.55, 0, 1)
    x = np.linspace(0, 1, W)[None, :]
    a = a * np.clip(1.2 - x * 1.2, 0, 1) ** 1.2           # к правому краю -- прозрачно
    a = np.maximum(a, np.clip(1 - x / 0.24, 0, 1) ** 1.4 * 0.97)   # у самого края экрана -- почти сплошной
    rgba = np.zeros((H, W, 4), np.uint8)
    rgba[..., 0], rgba[..., 1], rgba[..., 2] = 150, 142, 178
    rgba[..., 3] = (a * 255).astype(np.uint8)
    out_dir = os.path.join(ROOT, "Assets", "Game", "Resources", "UI", "Fog")
    os.makedirs(out_dir, exist_ok=True)
    Image.fromarray(rgba).save(os.path.join(out_dir, "EdgeFog.png"))
    print("fog", out_dir)


def svintus_card():
    src = Image.open(os.path.join(ROOT, "tools", "sprites", "src", "svintus.jpg")).convert("RGB")
    W, H = 300, 400                                       # само фото, 3:4
    s = max(W / src.width, H / src.height)
    src = src.resize((round(src.width * s), round(src.height * s)), Image.LANCZOS)
    x0, y0 = (src.width - W) // 2, int((src.height - H) * 0.3)
    photo = np.array(src.crop((x0, y0, x0 + W, y0 + H))).astype(np.float32)
    lum = photo @ np.array([0.3, 0.59, 0.11], np.float32)
    photo = photo * 0.75 + lum[..., None] * 0.25          # чуть выцвело
    photo = photo * np.array([1.04, 1.0, 0.9]) + 6        # тёплый старый оттенок
    yy, xx = np.mgrid[0:H, 0:W]
    r = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2)
    photo *= np.clip(1.08 - 0.32 * r ** 2, 0.55, 1.0)[..., None]     # виньетка
    photo = (np.clip(photo, 0, 255) / 8).astype(np.uint8) * 8           # меньше оттенков (PS1)
    side, top, bottom = 16, 16, 60
    card = np.zeros((H + top + bottom, W + side * 2, 4), np.uint8)
    card[..., :3] = (236, 231, 218)
    card[..., 3] = 255
    card[top:top + H, side:side + W, :3] = photo
    rng = np.random.default_rng(5)                         # пятнышки на старой бумаге
    noise = rng.normal(0, 4, card.shape[:2])
    card[..., :3] = np.clip(card[..., :3].astype(np.float32) + noise[..., None], 0, 255).astype(np.uint8)
    out_dir = os.path.join(A, "npc", "Svintus")
    os.makedirs(out_dir, exist_ok=True)
    Image.fromarray(card).save(os.path.join(out_dir, "svintus_card.png"))
    print("svintus", out_dir, card.shape[1], "x", card.shape[0])


def harlequin():
    im = Image.open(os.path.join(ROOT, "tools", "sprites", "src", "surreal_figures.jpg")).convert("RGB")
    a = np.array(im)
    a = a[:, 680:].copy()                                  # третья фигура -- правая часть картинки
    a[380:, :70] = 255                                     # краешек кубика второй фигуры -- в фон
    light = (a.min(axis=2) > 218).astype(np.uint8) * 255   # почти белое
    mask = Image.fromarray(light, "L").copy()           # своя память: иначе заливка не пишет (Pillow 13)
    w, h = mask.size
    for x in range(0, w, 4):                               # фон -- всё почти белое, связанное с краями
        for y in (0, h - 1):
            if mask.getpixel((x, y)) == 255:
                ImageDraw.floodfill(mask, (x, y), 128)
    for y in range(0, h, 4):
        for x in (0, w - 1):
            if mask.getpixel((x, y)) == 255:
                ImageDraw.floodfill(mask, (x, y), 128)
    bg = np.array(mask) == 128
    # дырки внутри контура (в завитках, между грифом и рукой) -- чисто белые (~255), краска деки -- ~222:
    # крупные чисто белые пятна тоже фон, мелкие (блики, белки глаз) остаются
    pure = Image.fromarray(((a.min(axis=2) >= 247) & ~bg).astype(np.uint8) * 255, "L").copy()
    arr = np.array(pure)
    for y, x in zip(*np.where(arr == 255)):
        if pure.getpixel((int(x), int(y))) != 255:
            continue
        ImageDraw.floodfill(pure, (int(x), int(y)), 100)
        blob = np.array(pure) == 100
        bg |= blob if blob.sum() > 120 else False
        pure.paste(Image.fromarray(np.where(blob, 50, np.array(pure)).astype(np.uint8), "L"))
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    # кайма: светлые пиксели у фона тоже убрать (сероватый ореол от сжатия jpg)
    near = np.array(Image.fromarray(alpha).filter(ImageFilter.MinFilter(3))) == 0
    alpha[near & (a.min(axis=2) > 190)] = 0
    ys, xs = np.where(alpha > 0)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    rgba = np.dstack([a, alpha])[y0:y1, x0:x1]
    out = Image.fromarray(rgba, "RGBA")
    H = 768
    out = out.resize((round(out.width * H / out.height), H), Image.LANCZOS)
    o = np.array(out)
    o[..., 3] = np.where(o[..., 3] > 128, 255, 0)          # жёсткая альфа (вырезка)
    out_dir = os.path.join(A, "npc", "Harlequin")
    os.makedirs(out_dir, exist_ok=True)
    Image.fromarray(o).save(os.path.join(out_dir, "harlequin.png"))
    print("harlequin", out_dir, o.shape[1], "x", o.shape[0])


def sky_fish():
    a = np.array(Image.open(os.path.join(ROOT, "tools", "sprites", "src", "sky_fish.jpg")).convert("RGB"))
    mask = Image.fromarray((a.min(axis=2) >= 246).astype(np.uint8) * 255, "L").copy()
    w, h = mask.size
    for x in range(0, w, 3):
        for y in (0, h - 1):
            if mask.getpixel((x, y)) == 255:
                ImageDraw.floodfill(mask, (x, y), 128)
    for y in range(0, h, 3):
        for x in (0, w - 1):
            if mask.getpixel((x, y)) == 255:
                ImageDraw.floodfill(mask, (x, y), 128)
    alpha = np.where(np.array(mask) == 128, 0, 255).astype(np.uint8)
    alpha = np.array(Image.fromarray(alpha).filter(ImageFilter.MinFilter(3)))     # без светлой каймы
    ys, xs = np.where(alpha > 0)
    rgba = np.dstack([a, alpha])[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    out = Image.fromarray(rgba, "RGBA")
    W = 512
    out = out.resize((W, round(out.height * W / out.width)), Image.LANCZOS)
    o = np.array(out)
    o[..., 3] = np.where(o[..., 3] > 128, 255, 0)
    path = os.path.join(A, "Lvl2", "sky_fish.png")
    Image.fromarray(o).save(path)
    print("sky fish", path, o.shape[1], "x", o.shape[0])


def cat_moon():
    """Кот-луна: диск луны (src/moon.png), на него «налеплено» фото кота (src/moon_cat.png) умножением --
    чёрная шерсть ложится тёмными морями, белый фон фото не меняет луну, кратеры видны сквозь кота.
    Края фото растушёваны в белое (без прямоугольной рамки). Вне диска -- прозрачно."""
    moon = np.array(Image.open(os.path.join(ROOT, "tools", "sprites", "src", "moon.png")).convert("RGB")).astype(np.float32) / 255
    N = 512
    cx, cy, r = 276.5, 278.0, 274.0                          # диск на картинке
    x0, y0 = int(cx - r), int(cy - r)
    disc = Image.fromarray((moon[y0:y0 + int(2 * r), x0:x0 + int(2 * r)] * 255).astype(np.uint8)).resize((N, N), Image.LANCZOS)
    m = np.array(disc).astype(np.float32) / 255

    cat_im = Image.open(os.path.join(ROOT, "tools", "sprites", "src", "moon_cat.png")).convert("RGB")
    cat_im = cat_im.crop((10, 4, cat_im.width - 4, cat_im.height - 4))   # светлая полоска по краям фото -- прочь
    cw = int(N * 0.86)                                       # кот -- почти на всю луну
    ch = round(cat_im.height * cw / cat_im.width)
    cat = np.array(cat_im.resize((cw, ch), Image.LANCZOS)).astype(np.float32) / 255
    # растушёвка краёв фото в белое
    yy, xx = np.mgrid[0:ch, 0:cw]
    edge = np.minimum(np.minimum(xx, cw - 1 - xx) / (cw * 0.16), np.minimum(yy, ch - 1 - yy) / (ch * 0.16))
    w = np.clip(edge, 0, 1) ** 1.5
    layer = np.ones((N, N, 3), np.float32)
    weight = np.zeros((N, N), np.float32)
    ox, oy = (N - cw) // 2, (N - ch) // 2 + int(N * 0.03)
    layer[oy:oy + ch, ox:ox + cw] = cat
    weight[oy:oy + ch, ox:ox + cw] = w
    lum = layer @ np.array([0.3, 0.59, 0.11], np.float32)
    ink = np.clip(lum[..., None] * 0.85 + layer * 0.15, 0, 1)            # почти серый кот, глаза чуть зеленят
    ink = 0.14 + 0.86 * ink ** 0.75                                       # шерсть не в черноту (кратеры видны), глаза светлее
    k = (weight * 0.9)[..., None]
    out = m * (1 - k) + m * ink * k * 1.08
    out = np.clip(out * np.array([1.04, 1.02, 0.95]), 0, 1)           # тёплый лунный оттенок
    yy, xx = np.mgrid[0:N, 0:N]
    inside = ((xx - N / 2 + 0.5) ** 2 + (yy - N / 2 + 0.5) ** 2) <= (N / 2 - 1.5) ** 2
    rgba = np.zeros((N, N, 4), np.uint8)
    rgba[..., :3] = (out * 255).astype(np.uint8)
    rgba[..., 3] = np.where(inside, 255, 0)
    path = os.path.join(A, "Lvl2", "cat_moon.png")
    Image.fromarray(rgba).save(path)
    print("cat moon", path)


def cat_sun():
    """Кот-солнце: тёплый диск с мягким ярким центром, кольцо треугольных лучей (без полупрозрачности -- шейдер
    SkyMoon режет по альфе), поверх диска -- кот src/moon_cat.png умножением оранжевым."""
    N = 512
    c = N / 2 - 0.5
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    dx, dy = xx - c, yy - c
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    R = N * 0.34                                             # диск
    rays = 16
    phase = (ang / (2 * np.pi) * rays) % 1.0
    tri = 1 - np.abs(phase - 0.5) * 2                        # 0 у края луча, 1 -- посередине
    long_ray = (np.floor(ang / (2 * np.pi) * rays) % 2 == 0)
    ray_len = np.where(long_ray, N * 0.49, N * 0.43)
    in_ray = (r > R - 2) & (r < R + (ray_len - R) * tri)
    in_disc = r <= R
    t = np.clip(r / R, 0, 1)
    disc = np.dstack([np.full_like(t, 1.0), 0.93 - 0.25 * t ** 2, 0.55 - 0.45 * t ** 1.5])
    ray_col = np.dstack([np.full_like(t, 1.0), 0.78 - 0.2 * np.clip((r - R) / (N * 0.15), 0, 1), np.full_like(t, 0.18)])
    out = np.where(in_disc[..., None], disc, ray_col)

    cat_im = Image.open(os.path.join(ROOT, "tools", "sprites", "src", "moon_cat.png")).convert("RGB")
    cat_im = cat_im.crop((10, 4, cat_im.width - 4, cat_im.height - 4))
    cw = int(2 * R * 0.9)
    ch = round(cat_im.height * cw / cat_im.width)
    cat = np.array(cat_im.resize((cw, ch), Image.LANCZOS)).astype(np.float32) / 255
    ey, ex = np.mgrid[0:ch, 0:cw]
    edge = np.minimum(np.minimum(ex, cw - 1 - ex) / (cw * 0.16), np.minimum(ey, ch - 1 - ey) / (ch * 0.16))
    w = np.clip(edge, 0, 1) ** 1.5
    layer = np.ones((N, N, 3), np.float32)
    weight = np.zeros((N, N), np.float32)
    ox, oy = int(c - cw / 2), int(c - ch / 2 + N * 0.02)
    layer[oy:oy + ch, ox:ox + cw] = cat
    weight[oy:oy + ch, ox:ox + cw] = w
    lum = layer @ np.array([0.3, 0.59, 0.11], np.float32)
    ink = 0.3 + 0.7 * np.clip(lum, 0, 1) ** 0.8              # шерсть -- тёмно-оранжевая, не чёрная
    tint = np.dstack([0.25 + 0.75 * ink, 0.08 + 0.92 * ink ** 1.2, 0.02 + 0.98 * ink ** 1.6])
    k = (weight * 0.92 * in_disc)[..., None]
    out = out * (1 - k) + out * tint * k
    rgba = np.zeros((N, N, 4), np.uint8)
    rgba[..., :3] = (np.clip(out, 0, 1) * 255).astype(np.uint8)
    rgba[..., 3] = np.where(in_disc | in_ray, 255, 0)
    path = os.path.join(A, "Lvl2", "cat_sun.png")
    Image.fromarray(rgba).save(path)
    print("cat sun", path)


def sky_notes():
    """Четыре ноты 2 x 2 (по 128 px): восьмая, две восьмые под ребром, четверть, шестнадцатая. Белые с тёмной обводкой."""
    from PIL import ImageDraw
    S = 128
    sheet = Image.new("RGBA", (S * 2, S * 2), (0, 0, 0, 0))

    def note(d, ox, oy, heads, flags, beam):
        for outline, col, grow in ((True, (20, 16, 40, 255), 5), (False, (255, 255, 255, 255), 0)):
            for hx, hy in heads:
                box = [ox + hx - 17 - grow, oy + hy - 12 - grow, ox + hx + 17 + grow, oy + hy + 12 + grow]
                d.ellipse(box, fill=col)
                d.rectangle([ox + hx + 11 - grow, oy + 22 - grow, ox + hx + 17 + grow, oy + hy], fill=col)
            if beam:
                (x0, y0), (x1, y1) = heads[0], heads[-1]
                d.polygon([(ox + x0 + 11 - grow, oy + 18 - grow), (ox + x1 + 17 + grow, oy + 18 - grow + (y1 - y0) // 3),
                           (ox + x1 + 17 + grow, oy + 34 + grow + (y1 - y0) // 3), (ox + x0 + 11 - grow, oy + 34 + grow)], fill=col)
            for i in range(flags):
                hx = heads[0][0]
                fy = 22 + i * 20
                d.polygon([(ox + hx + 11 - grow, oy + fy - grow), (ox + hx + 44 + grow, oy + fy + 24), (ox + hx + 40 + grow, oy + fy + 40 + grow),
                           (ox + hx + 30, oy + fy + 28), (ox + hx + 11 - grow, oy + fy + 16 + grow)], fill=col)

    d = ImageDraw.Draw(sheet)
    note(d, 0, 0, [(44, 98)], 1, False)
    note(d, S, 0, [(30, 100), (82, 92)], 0, True)
    note(d, 0, S, [(54, 98)], 0, False)
    note(d, S, S, [(44, 98)], 2, False)
    path = os.path.join(A, "Lvl2", "sky_notes.png")
    sheet.save(path)
    print("sky notes", path)


# друзья Арлекино: имя -> (картинка, рамка x0, y0, x1, y1); имена совпадают с Level2Tool.YogaFriends
FRIENDS = {
    "harlequin_guitar": ("miro_friends.jpg", (40, 12, 262, 392)),
    "black_devil": ("miro_friends.jpg", (334, 18, 470, 182)),
    "split_face": ("miro_friends.jpg", (528, 28, 728, 208)),
    "yellow_bird": ("miro_friends.jpg", (768, 2, 1028, 206)),
    "fire_star": ("miro_friends.jpg", (208, 206, 378, 388)),
    "winged_bird": ("miro_friends.jpg", (372, 192, 558, 396)),
    "spiky_beast": ("miro_friends.jpg", (522, 228, 762, 492)),
    "blue_masks": ("miro_friends.jpg", (776, 226, 1000, 472)),
    "whisker_cat": ("miro_friends.jpg", (22, 412, 220, 584)),
    "dog": ("miro_friends.jpg", (296, 398, 474, 560)),
    "green_devil": ("miro_friends.jpg", (754, 442, 898, 610)),
    "fish": ("miro_friends.jpg", (36, 584, 212, 684)),
    "trumpeter": ("miro_friends.jpg", (272, 702, 380, 840)),
    "eye_cone": ("miro_friends.jpg", (624, 622, 744, 768)),
    "bee": ("miro_friends.jpg", (914, 634, 1042, 776)),
    "pedestal_harlequin": ("surreal_figures.jpg", (96, 40, 400, 815)),
    "dice_bird": ("surreal_figures.jpg", (470, 395, 725, 805)),
}


def _flood_bg(mask):
    """mask: L-картинка 255/0; всё 255, связанное с краями, -> 128."""
    w, h = mask.size
    for x in range(0, w, 2):
        for y in (0, h - 1):
            if mask.getpixel((x, y)) == 255:
                ImageDraw.floodfill(mask, (x, y), 128)
    for y in range(0, h, 2):
        for x in (0, w - 1):
            if mask.getpixel((x, y)) == 255:
                ImageDraw.floodfill(mask, (x, y), 128)
    return np.array(mask) == 128


def _components(on):
    """Связные куски булевой маски (заливкой Pillow): список масок, крупные -- первыми."""
    work = Image.fromarray(on.astype(np.uint8) * 255, "L").copy()
    parts = []
    for y, x in zip(*np.where(on)):
        if work.getpixel((int(x), int(y))) != 255:
            continue
        ImageDraw.floodfill(work, (int(x), int(y)), 7)
        arr = np.array(work)
        blob = arr == 7
        parts.append(blob)
        work = Image.fromarray(np.where(blob, 3, arr).astype(np.uint8), "L").copy()
    return sorted(parts, key=lambda b: -b.sum())


def cut_figure(a, white=232, holes=247, hole_min=150, keep=0.12, height=512):
    """Фигура с белого фона: RGB-массив a -> RGBA (жёсткая альфа), высота height (не выше исходной x2)."""
    bg = _flood_bg(Image.fromarray(((a.min(axis=2) > white).astype(np.uint8)) * 255, "L").copy())
    for blob in _components((a.min(axis=2) >= holes) & ~bg):          # крупные чисто белые дыры внутри контура
        if blob.sum() > hole_min:
            bg |= blob
    alpha = ~bg
    near = np.array(Image.fromarray(alpha.astype(np.uint8) * 255).filter(ImageFilter.MinFilter(3))) == 0
    alpha &= ~(near & (a.min(axis=2) > 190))                             # светлая кайма от jpg
    # только крупные куски (с учётом разрывов: склеиваем расширенной маской)
    grown = np.array(Image.fromarray(alpha.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(9))) > 0
    parts = _components(grown)
    big = np.zeros_like(alpha)
    for blob in parts:
        if blob.sum() >= parts[0].sum() * keep:
            big |= blob
    alpha &= big
    ys, xs = np.where(alpha)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    rgba = np.dstack([a, alpha.astype(np.uint8) * 255])[y0:y1, x0:x1]
    out = Image.fromarray(rgba, "RGBA")
    h = min(height, out.height * 2)
    out = out.resize((max(1, round(out.width * h / out.height)), h), Image.LANCZOS)
    o = np.array(out)
    o[..., 3] = np.where(o[..., 3] > 128, 255, 0)
    return o


def yoga_class():
    out_dir = os.path.join(A, "npc", "YogaClass")
    os.makedirs(out_dir, exist_ok=True)
    sheets = {}
    for name, (src, (x0, y0, x1, y1)) in FRIENDS.items():
        if src not in sheets:
            sheets[src] = np.array(Image.open(os.path.join(ROOT, "tools", "sprites", "src", src)).convert("RGB"))
        o = cut_figure(sheets[src][y0:y1, x0:x1].copy())
        Image.fromarray(o).save(os.path.join(out_dir, name + ".png"))
        print("yoga friend", name, o.shape[1], "x", o.shape[0])
    a = np.array(Image.open(os.path.join(ROOT, "tools", "sprites", "src", "yoga_lemon.jpg")).convert("RGB"))
    o = cut_figure(a, white=240, holes=256, height=512)                  # у лимона дыр нет
    lemon_dir = os.path.join(A, "npc", "YogaLemon")
    os.makedirs(lemon_dir, exist_ok=True)
    Image.fromarray(o).save(os.path.join(lemon_dir, "yoga_lemon.png"))
    print("yoga lemon", o.shape[1], "x", o.shape[0])


def gramota():
    """Грамота «Почётный идиот» (tools/sprites/src/gramota.jpg): уменьшить до 384 px в ширину и меньше оттенков (PS1)."""
    src = Image.open(os.path.join(ROOT, "tools", "sprites", "src", "gramota.jpg")).convert("RGB")
    W = 384
    out = src.resize((W, round(src.height * W / src.width)), Image.LANCZOS)
    a = (np.array(out).astype(np.float32) / 8).astype(np.uint8) * 8
    rgba = np.dstack([a, np.full(a.shape[:2], 255, np.uint8)])
    path = os.path.join(A, "npc", "Harlequin", "gramota.png")
    Image.fromarray(rgba).save(path)
    print("gramota", path, rgba.shape[1], "x", rgba.shape[0])


def _brush(w, h, base, spread, seed, streak=9):
    """Поверхность «маслом»: базовый цвет, крупные пятна и горизонтальные мазки кисти"""
    rng = np.random.default_rng(seed)
    img = np.zeros((h, w, 3), np.float32)
    img[:] = base
    for _ in range(40):                                                    # крупные пятна потемнее/посветлее
        cx, cy, r = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(w * 0.05, w * 0.25)
        yy, xx = np.mgrid[0:h, 0:w]
        dx = np.minimum(np.abs(xx - cx), w - np.abs(xx - cx))             # бесшовно по X
        dy = np.minimum(np.abs(yy - cy), h - np.abs(yy - cy))             # и по Y
        img += (np.exp(-(dx ** 2 + dy ** 2) / (2 * r * r)) * rng.uniform(-1, 1) * spread)[..., None]
    noise = rng.normal(0, 1, (h, w)).astype(np.float32)
    k = np.ones(streak, np.float32) / streak                               # мазки: шум, размазанный вдоль X
    noise = np.apply_along_axis(lambda r: np.convolve(np.concatenate([r[-streak:], r, r[:streak]]), k, "same")[streak:-streak], 1, noise)
    img += noise[..., None] * spread * 0.6
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))


def harlequin_room():
    """Комната Арлекино: стены, пол, картинка в окне, звезда (все 256 px, без сжатия краёв)"""
    out = os.path.join(A, "Lvl2", "HarlequinRoom")
    os.makedirs(out, exist_ok=True)
    _brush(256, 256, (226, 210, 180), 9, 1).save(os.path.join(out, "wall.png"))
    _brush(256, 256, (138, 88, 28), 10, 2, 15).save(os.path.join(out, "floor.png"))

    W, H = 192, 256                                                        # окно: синее небо и знаки
    win = _brush(W, H, (118, 168, 222), 6, 3).convert("RGBA")
    d = ImageDraw.Draw(win)
    d.polygon([(20, H - 8), (62, 70), (104, H - 8)], fill=(28, 28, 32))   # чёрная пирамида
    d.polygon([(62, 70), (104, H - 8), (84, H - 8)], fill=(58, 58, 64))  # её грань посветлее
    flame = []                                                             # красный язык пламени
    for i in range(30):
        t = i / 29
        flame.append((140 + math.sin(t * 9) * 9 + t * 6, H - 8 - t * 150))
    for i in range(29, -1, -1):
        t = i / 29
        flame.append((140 + math.sin(t * 9) * 9 + t * 6 + 14 * (1 - t) + 2, H - 8 - t * 150))
    d.polygon(flame, fill=(214, 34, 26))
    sx, sy = 140, 52                                                       # чёрное солнце с лучами-щупальцами
    for k in range(9):
        a = k / 9 * math.tau
        wig = 1 if k % 2 else -1                                           # соседние лучи гнутся в разные стороны
        pts = [(sx + math.cos(a + wig * 0.14 * math.sin(j * 1.3)) * (10 + j * 2.4),
                sy + math.sin(a + wig * 0.14 * math.sin(j * 1.3)) * (10 + j * 2.4)) for j in range(10)]
        d.line(pts, fill=(18, 18, 22), width=3)
    d.ellipse([sx - 11, sy - 11, sx + 11, sy + 11], fill=(18, 18, 22))
    win.save(os.path.join(out, "window.png"))

    S = 256                                                                # звезда: 8 тонких лучей, 4 длинных
    star = Image.new("RGBA", (S * 2, S * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(star)
    c = S
    pts = []
    for k in range(16):
        a = k / 16 * math.tau - math.pi / 2
        r = (S * 0.95 if k % 4 == 0 else S * 0.7) if k % 2 == 0 else S * 0.12
        pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(pts, fill=(14, 14, 18, 255))
    star.resize((S, S), Image.LANCZOS).save(os.path.join(out, "star.png"))
    print("harlequin room", out)


if __name__ == "__main__":
    what = sys.argv[1:] or ["tesserik", "grass", "fog", "svintus", "harlequin", "skyfish", "catmoon", "catsun", "notes", "yoga", "gramota", "room"]
    if "tesserik" in what:
        tesserik_sheet()
    if "grass" in what:
        sbs = os.path.join(A, "Textures", "SBS")
        grey(os.path.join(sbs, "grass_src.png"), os.path.join(A, "Lvl2", "tex_grass_grey.png"), False, 0.78)
        grey(os.path.join(A, "Vegetation", "Vegetation", "Textures", "Grass_P_01.png"),
             os.path.join(A, "Lvl2", "tex_tuft_grey.png"), True, 0.95)
    if "fog" in what:
        edge_fog()
    if "svintus" in what:
        svintus_card()
    if "harlequin" in what:
        harlequin()
    if "skyfish" in what:
        sky_fish()
    if "catmoon" in what:
        cat_moon()
    if "catsun" in what:
        cat_sun()
    if "notes" in what:
        sky_notes()
    if "yoga" in what:
        yoga_class()
    if "gramota" in what:
        gramota()
    if "room" in what:
        harlequin_room()
