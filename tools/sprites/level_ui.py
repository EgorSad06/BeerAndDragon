"""Картинки UI уровней из макетов (C:/Users/Huawei/Desktop/заготовки/ЮАЙ) -> Assets/Game/Resources/UI/Levels.

  python -I tools/sprites/level_ui.py [папка_макетов]

Белый фон вокруг рамок и в их окнах становится прозрачным (заливка от краёв и от центра,
чтобы белые детали самой рамки -- кости, котёнок -- не пострадали). Диск -- круглая маска с дыркой.
"""
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

SRC = Path(sys.argv[1] if len(sys.argv) > 1 else r"C:/Users/Huawei/Desktop/заготовки/ЮАЙ")
OUT = Path(__file__).resolve().parents[2] / "Assets/Game/Resources/UI/Levels"


def flood(rgb, seeds, near):
    """Маска пикселей, связанных с seeds, у которых near(пиксель) == True."""
    h, w, _ = rgb.shape
    ok = near(rgb)
    mask = np.zeros((h, w), bool)
    q = deque()
    for x, y in seeds:
        if ok[y, x] and not mask[y, x]:
            mask[y, x] = True
            q.append((x, y))
    while q:
        x, y = q.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and ok[ny, nx] and not mask[ny, nx]:
                mask[ny, nx] = True
                q.append((nx, ny))
    return mask


def whiteish(th):
    return lambda a: a.min(axis=2) >= th


def to_rgba(rgb, clear, feather=1.2):
    alpha = Image.fromarray(np.where(clear, 0, 255).astype(np.uint8))
    if feather:
        alpha = alpha.filter(ImageFilter.GaussianBlur(feather))
        a = np.asarray(alpha).astype(int)
        alpha = Image.fromarray(np.clip((a - 40) * 255 // 215, 0, 255).astype(np.uint8))
    img = Image.fromarray(rgb.astype(np.uint8)).convert("RGBA")
    img.putalpha(alpha)
    return img


def corners(w, h):
    return [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]


def edge_seeds(w, h, step=7):
    return [(x, 0) for x in range(0, w, step)] + [(x, h - 1) for x in range(0, w, step)] + \
           [(0, y) for y in range(0, h, step)] + [(w - 1, y) for y in range(0, h, step)]


def load(rel):
    return np.asarray(Image.open(SRC / rel).convert("RGB")).astype(int)


def save(img, rel, max_side=None):
    if max_side and max(img.size) > max_side:
        k = max_side / max(img.size)
        img = img.resize((round(img.size[0] * k), round(img.size[1] * k)), Image.LANCZOS)
    p = OUT / rel
    p.parent.mkdir(parents=True, exist_ok=True)
    img.save(p, optimize=True)
    print(p.relative_to(OUT.parents[3]), img.size)


def frame_with_window(rgb, th_out=236, th_in=236, extra_seeds=()):
    h, w, _ = rgb.shape
    clear = flood(rgb, edge_seeds(w, h), whiteish(th_out))
    clear |= flood(rgb, [(w // 2, h // 2), *extra_seeds], whiteish(th_in))
    return clear


def lvl1():
    # Бумажка TAB: обрезаем светлые поля вокруг золотой рамки
    paper = Image.open(SRC / "1 лвл/TAB на лвл 1.jpg").convert("RGB")
    save(paper.crop((36, 36, 1024 - 36, 1536 - 36)), "Lvl1/Paper.png", 1024)

    bones = load("1 лвл/рамка для предмета.jpg")
    save(to_rgba(bones, frame_with_window(bones, 225, 225)), "Lvl1/ItemFrame.png", 256)


def lvl2():
    win = load("2 лвл/рамка для TAB.jpg")[16:703, 38:682]           # окно Win7 без белых полей
    h, w, _ = win.shape
    clear = flood(win, edge_seeds(w, h), whiteish(245))              # скруглённые углы
    clear |= flood(win, [(w // 2, h // 2)], lambda a: (np.abs(a - 240).max(axis=2) <= 6))  # серое окно -- под фон
    save(to_rgba(win, clear, feather=0.6), "Lvl2/PaperFrame.png")

    foil = Image.open(SRC / "2 лвл/фон TAB.png").convert("RGB")
    save(foil, "Lvl2/PaperBackground.png", 1024)

    frogs = load("2 лвл/рамка предмета.jpg")
    save(to_rgba(frogs, frame_with_window(frogs, 232, 232)), "Lvl2/ItemFrame.png", 256)

    # Рамка рыцаря с котёнком: окно -- только чисто-белое, чтобы не съесть белую шёрстку
    cat = load("2 лвл/рамка рыцаря.jpg")
    h, w, _ = cat.shape
    seeds = [(w // 2, h // 2), (300, 100), (380, 380)]
    kitten = np.zeros((h, w), bool)
    kitten[290:, :225] = True                                          # котёнок в левом нижнем углу
    loose = whiteish(205)
    clear = flood(cat, seeds, lambda a: np.where(kitten, a.min(axis=2) >= 250, loose(a)))
    save(to_rgba(cat, clear, feather=0.8), "Lvl2/PortraitFrame.png")

    # Диск: круг без светлого фона, с дыркой посередине
    disc = Image.open(SRC / "2 лвл/кнопки в меню на esc.jpg").convert("RGB")
    a = np.asarray(disc).astype(int)
    h, w, _ = a.shape
    cx, cy, r, hole = 332.0, 319.0, 266.5, 34.0
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.hypot(xx - cx, yy - cy)
    alpha = np.clip(r - d + 0.5, 0, 1) * np.clip(d - hole + 0.5, 0, 1)
    img = disc.convert("RGBA")
    img.putalpha(Image.fromarray((alpha * 255).astype(np.uint8)))
    save(img.crop((int(cx - r - 2), int(cy - r - 2), int(cx + r + 3), int(cy + r + 3))), "Lvl2/Disc.png", 384)


if __name__ == "__main__":
    lvl1()
    lvl2()
