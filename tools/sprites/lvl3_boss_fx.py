"""Огонь боя с Вендиго (Lvl3_Tower) -> Assets/Game/Assets/Lvl3/Boss/Fx:

fireball.png   -- 256x256, бесшовная по горизонтали (на сферу): кипящая лава -- жёлто-белая с оранжевыми и красными
                  прожилками, тёмные корки.
fire_sheet.png -- 512x512, 4x4 кадра по 128: язык пламени снизу вверх (прозрачный фон, белая сердцевина -> жёлтый ->
                  оранжевый -> красный край); 16 кадров по кругу без шва -- горящая лужа на полу, шлейф шара.
fire_wall.png  -- 512x128, бесшовная по горизонтали: стена огня (низ сплошной, сверху -- языки); кольцо-волна
                  Вендиго (текстура едет по кругу).
Запуск: python tools/sprites/lvl3_boss_fx.py
"""
import os

import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Game", "Assets", "Lvl3", "Boss", "Fx")
rng = np.random.default_rng(1666)


def periodic_noise(w, h, cells_x, cells_y, seed):
    """Value noise, бесшовная по обеим осям: решётка cells_x x cells_y, сглаженная интерполяция."""
    g = np.random.default_rng(seed).random((cells_y, cells_x))
    ys = np.arange(h) / h * cells_y
    xs = np.arange(w) / w * cells_x
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy = ys - y0
    fx = xs - x0
    fy = fy * fy * (3 - 2 * fy)
    fx = fx * fx * (3 - 2 * fx)
    y1 = (y0 + 1) % cells_y
    x1 = (x0 + 1) % cells_x
    y0 %= cells_y
    x0 %= cells_x
    a = g[np.ix_(y0, x0)]
    b = g[np.ix_(y0, x1)]
    c = g[np.ix_(y1, x0)]
    d = g[np.ix_(y1, x1)]
    top = a + (b - a) * fx[None, :]
    bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]


def fbm(w, h, base_x, base_y, octaves, seed):
    total = np.zeros((h, w))
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        total += amp * periodic_noise(w, h, base_x * 2 ** o, base_y * 2 ** o, seed + o * 31)
        norm += amp
        amp *= 0.5
    return total / norm


def fire_colors(v):
    """0..1 -> цвет огня (RGB 0..1)."""
    stops = [(0.0, (0.25, 0.02, 0.0)), (0.3, (0.85, 0.12, 0.02)), (0.55, (1.0, 0.45, 0.05)),
             (0.78, (1.0, 0.8, 0.2)), (1.0, (1.0, 1.0, 0.85))]
    out = np.zeros(v.shape + (3,))
    for (a, ca), (b, cb) in zip(stops, stops[1:]):
        m = (v >= a) & (v <= b)
        k = ((v - a) / (b - a))[..., None]
        out[m] = (np.array(ca) + (np.array(cb) - np.array(ca)) * k)[m]
    return out


def save(name, rgba):
    os.makedirs(OUT, exist_ok=True)
    img = Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA")
    img.save(os.path.join(OUT, name))
    print(name, img.size)


def fireball():
    s = 256
    n = fbm(s, s, 6, 6, 5, 11)
    warp = fbm(s, s, 4, 4, 3, 77)
    veins = np.abs(np.sin((n * 9 + warp * 5) * np.pi))          # прожилки
    v = 0.55 + 0.45 * n - 0.35 * (veins < 0.18) + 0.25 * (1 - veins) ** 6
    crust = fbm(s, s, 8, 8, 3, 5) > 0.68                          # тёмные корки
    v = np.where(crust, v * 0.45, v)
    rgb = fire_colors(np.clip(v, 0, 1))
    save("fireball.png", np.dstack([rgb, np.ones((s, s))]))


def fire_sheet():
    f, cols = 128, 4
    frames = cols * cols
    sheet = np.zeros((f * cols, f * cols, 4))
    big = fbm(f, f * 4, 4, 16, 5, 3)                             # высокая бесшовная полоса шума: едет вверх
    big2 = fbm(f, f * 4, 8, 32, 3, 9)
    yy, xx = np.mgrid[0:f, 0:f]
    u = (xx - f / 2) / (f / 2)                                    # -1..1
    h = 1 - yy / f                                                # 0 снизу .. 1 сверху
    for i in range(frames):
        off = int(i / frames * f * 4)
        rows = (np.arange(f) + off) % (f * 4)
        n = big[rows][:, :] * 0.7 + big2[rows] * 0.3
        width = 0.85 * (1 - h) ** 0.7 + 0.05                      # снизу широкий, к верху -- язык
        shape = np.clip(1 - np.abs(u + (n - 0.5) * 0.5 * h) / np.maximum(width, 1e-3), 0, 1)
        v = shape * (0.55 + 0.7 * n) * (1 - h ** 1.6)
        v = np.clip(v * 1.5, 0, 1)
        rgb = fire_colors(v)
        a = np.clip(v * 2.2, 0, 1)
        r, c = divmod(i, cols)
        sheet[r * f:(r + 1) * f, c * f:(c + 1) * f] = np.dstack([rgb, a])
    save("fire_sheet.png", sheet)


def fire_wall():
    w, h = 512, 128
    n = fbm(w, h, 16, 4, 5, 21)
    tongue = fbm(w, 1, 24, 1, 3, 44)[0]                          # высота языков по x
    yy = np.mgrid[0:h, 0:w][0]
    hgt = 1 - yy / h                                              # 0 низ .. 1 верх
    top = 0.45 + 0.5 * tongue                                     # где кончается огонь в этом столбце
    v = np.clip((top[None, :] - hgt) / np.maximum(top[None, :], 1e-3), 0, 1) ** 0.6 * (0.6 + 0.6 * n)
    v = np.clip(v, 0, 1)
    rgb = fire_colors(v)
    a = np.clip(v * 2.0, 0, 1)
    save("fire_wall.png", np.dstack([rgb, a]))


if __name__ == "__main__":
    fireball()
    fire_sheet()
    fire_wall()
