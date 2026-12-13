"""Спрайты батареи ларперов (Lvl3_Bridge), рисуются с нуля (пиксель-арт, без исходников):
  - boot_leg.png   -- нога солдата от первого лица для подката (Shift): камуфляжная штанина, заправленная в чёрные берцы
                      со шнуровкой; низ картинки -- бедро у края кадра, верх -- носок ботинка (вид сверху вдоль ноги);
  - drop_arrow.png -- красная стрелка вниз с чёрной обводкой: висит над выроненным снарядом;
  - shell_icon.png -- значок унитарного выстрела для счётчика (справа снизу): латунная гильза, медный поясок,
                      стальной снаряд с оживалом, тёмная обводка;
  - telegraph_tape.png -- бумажная телеграфная лента: желтоватая бумага с волокнами, тень по нижней кромке,
                      левый конец оборван.
Запуск: python -I tools/sprites/lvl3_battery_sprites.py
"""
import math
import random
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Assets/Lvl3/Bridge"

W, H = 96, 240


def value_noise(w, h, cell, seed):
    rnd = random.Random(seed)
    gw, gh = w // cell + 2, h // cell + 2
    grid = [[rnd.random() for _ in range(gw)] for _ in range(gh)]

    def at(x, y):
        gx, gy = x / cell, y / cell
        x0, y0 = int(gx), int(gy)
        fx, fy = gx - x0, gy - y0
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        a = grid[y0][x0] * (1 - fx) + grid[y0][x0 + 1] * fx
        b = grid[y0 + 1][x0] * (1 - fx) + grid[y0 + 1][x0 + 1] * fx
        return a * (1 - fy) + b * fy

    return at


def half_width(y):
    """Полуширина верха (кожа берца / штанина) на строке y (0 -- носок сверху, H -- бедро снизу)."""
    if y < 10:
        return 0
    if y < 26:                                   # носок: широкий и плоский, скруглён по краям
        t = (y - 10) / 16
        return 25 * math.sqrt(max(0.0, 1 - (1 - t) ** 2))
    if y < 62:                                   # стопа -- шире голенища
        return 25
    if y < 84:                                   # сужение к щиколотке
        return 25 - (y - 62) * 0.4
    if y < 110:                                  # голенище расширяется к верху
        return 16 + (y - 84) * 0.12
    if y < 132:                                  # напуск штанины на берц
        t = (y - 110) / 22
        return 19 + 13 * math.sin(t * math.pi * 0.5) + (2 if 118 < y < 128 else 0)
    return 31 + (y - 132) * 0.07                 # штанина расширяется к бедру


def sole_width(y):
    """Подошва: шире верха, выступает и над носком."""
    if y < 4:
        return 0
    if y < 22:
        t = (y - 4) / 18
        return 29 * math.sqrt(max(0.0, 1 - (1 - t) ** 2))
    if y < 66:
        return 29
    if y < 72:
        return 29 - (y - 66) * 1.5
    return 0


def boot_leg():
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = im.load()
    cx = W / 2
    camo_a = value_noise(W, H, 9, 7)
    camo_b = value_noise(W + 48, H, 6, 11)
    grain = random.Random(3)
    for y in range(H):
        hw = half_width(y)
        sw = sole_width(y)
        for x in range(W):
            dx = x - cx + 0.5
            inside = abs(dx) < hw
            in_sole = not inside and abs(dx) < sw
            if not inside and not in_sole:
                continue
            u = dx / max(1.0, hw)                         # -1 слева .. 1 справа
            light = 1.0 + 0.28 * (-u) - 0.18 * u * u      # свет слева, края темнее
            if in_sole:                                    # резиновая подошва с протектором
                tread = (int(abs(dx)) // 3 + y // 3) % 2 == 0 and (abs(dx) > sw - 3 or y < 8)
                v = 46 if tread else 26
                c = (v + 6, v + 2, v - 2)
            elif y < 116:                                  # берц: чёрная кожа
                base = 34
                if y < 50:                                 # носок блестит
                    hl = max(0.0, 1 - math.hypot((dx + 8) * 0.7, y - 30) / 10)
                    base += int(hl * 60)
                if 48 <= y < 52 and abs(dx) < 22:
                    base -= 12                              # шов носка
                if 112 <= y < 116:
                    base = 58                               # мягкий кант по верху голенища
                if 54 < y < 112 and abs(dx) < 8:            # язык и шнуровка крест-накрест
                    base = 20
                    k = (y - 54) % 8
                    if abs(abs(dx) - k) < 1.3 or abs(abs(dx) - (8 - k)) < 1.3:
                        base = 88
                if abs(abs(dx) - 9) < 1.4 and 54 < y < 112 and (y - 54) % 8 < 3:
                    hook = y > 92                           # сверху -- крючки, снизу -- люверсы
                    px[x, y] = ((190, 186, 170) if hook else (140, 136, 126)) + (255,)
                    continue
                v = max(0, int(base * light) + grain.randint(-3, 3))
                c = (v, v, int(v * 1.06))
            else:                                          # камуфляжная штанина
                a, b = camo_a(x, y), camo_b(x + 40, y * 0.8)
                if a > 0.62:
                    col = (160, 128, 58)                    # жёлто-охристые листья
                elif b > 0.6:
                    col = (96, 70, 38)                      # коричневые пятна
                elif a < 0.3:
                    col = (52, 50, 32)                      # тёмные
                else:
                    col = (92, 90, 54)                      # олива
                fold = 0
                if y < 140 and (y - 118) % 6 < 2:            # складки напуска
                    fold = -26
                elif y >= 140 and ((x * 2 + y) % 23 < 2 or (y - x) % 31 < 2):
                    fold = -18                              # заломы ткани
                col = tuple(max(0, min(255, int(ch * light) + fold + grain.randint(-4, 4))) for ch in col)
                c = col
            px[x, y] = c + (255,)
    # обводка в один пиксель
    out = im.copy()
    po = out.load()
    for y in range(H):
        for x in range(W):
            if px[x, y][3]:
                continue
            for ox, oy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + ox, y + oy
                if 0 <= nx < W and 0 <= ny < H and px[nx, ny][3]:
                    po[x, y] = (14, 12, 10, 255)
                    break
    out.save(OUT / "boot_leg.png")


def drop_arrow():
    w, h = 64, 80
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    shaft = [(22, 4), (42, 4), (42, 40), (58, 40), (32, 76), (6, 40), (22, 40)]
    d.polygon(shaft, fill=(16, 8, 8, 255))
    inner = [(25, 7), (39, 7), (39, 43), (51, 43), (32, 71), (13, 43), (25, 43)]
    d.polygon(inner, fill=(222, 24, 20, 255))
    d.polygon([(25, 7), (30, 7), (30, 43), (25, 43)], fill=(250, 90, 70, 255))     # блик слева
    d.polygon([(13, 43), (19, 43), (32, 63), (32, 71)], fill=(250, 90, 70, 255))
    im.save(OUT / "drop_arrow.png")


def outline(im, color=(14, 12, 10, 255)):
    w, h = im.size
    px = im.load()
    out = im.copy()
    po = out.load()
    for y in range(h):
        for x in range(w):
            if px[x, y][3]:
                continue
            if any(0 <= x + ox < w and 0 <= y + oy < h and px[x + ox, y + oy][3] for ox, oy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                po[x, y] = color
    return out


def shell_icon():
    """Выстрел стоймя: снизу латунная гильза с закраиной и капсюлем, сверху стальной снаряд с медным пояском."""
    w, h = 40, 112
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    cx = w / 2

    def radius(y):                               # 0 -- верх (носик), h -- низ (донце)
        if y < 4:
            return 0
        if y < 40:                               # оживал
            t = (y - 4) / 36
            return 13 * math.sqrt(max(0.0, 1 - (1 - t) ** 2)) + 0.5
        if y < 46:
            return 13.5
        if y < 52:                               # медный ведущий поясок
            return 14.5
        if y < 104:                              # гильза
            return 14 + (y - 52) * 0.02
        if y < 110:                              # закраина
            return 16
        return 0

    for y in range(h):
        r = radius(y)
        for x in range(w):
            dx = x - cx + 0.5
            if abs(dx) >= r:
                continue
            u = dx / max(1.0, r)
            light = 1.05 - 0.45 * u - 0.25 * u * u + (0.35 if -0.62 < u < -0.38 else 0)   # блик слева
            if y < 46:
                base = (128, 134, 138)               # сталь
                if 30 < y < 34:
                    base = (96, 100, 104)             # шов головки
            elif y < 52:
                base = (176, 92, 48)                  # медь
            elif y < 104:
                base = (206, 160, 62)                 # латунь
                if 98 <= y < 100:
                    base = (150, 112, 40)
            else:
                base = (170, 128, 46)
                if y > 106 and abs(dx) < 4:
                    base = (120, 120, 124)            # капсюль
            px[x, y] = tuple(max(0, min(255, int(c * light))) for c in base) + (255,)
    outline(im).save(OUT / "shell_icon.png")


def telegraph_tape():
    """Лента 800x48 (в игре -- 1000x60): светлая бумага с волокнами, по краям чуть темнее, левый конец рваный (прозрачный)."""
    w, h = 800, 48
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    rnd = random.Random(5)
    fib = value_noise(w, h, 5, 21)
    tear = [rnd.randint(0, 7) for _ in range(h)]
    for y in range(h):
        for x in range(w):
            if x < tear[y] + (3 if (y // 3) % 2 else 0):
                continue                               # рваный край слева
            edge = min(y, h - 1 - y)
            v = 236 + int((fib(x, y) - 0.5) * 16) + rnd.randint(-3, 3)
            if edge < 2:
                v -= 26 - edge * 9                     # кромка
            if y > h - 7:
                v -= (y - (h - 7)) * 4                 # лента чуть загибается -- тень снизу
            if rnd.random() < 0.004:
                v -= 40                                # крапинки
            v = max(0, min(255, v))
            px[x, y] = (v, int(v * 0.985), int(v * 0.93), 255)
    im.save(OUT / "telegraph_tape.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    boot_leg()
    drop_arrow()
    shell_icon()
    telegraph_tape()
    print("boot_leg.png, drop_arrow.png, shell_icon.png, telegraph_tape.png ->", OUT)
