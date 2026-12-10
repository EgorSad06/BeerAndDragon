"""Знак «курить можно» для низкого здоровья (LowHealthSign): круг из картинки, белый фон вокруг -- прозрачный.

    python -I tools/sprites/low_health_sign.py

Вход: tools/sprites/src/smoking_sign.png. Выход: Assets/Game/Resources/UI/LowHealth/smoking_sign.png (256 px, RGBA).
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "tools/sprites/src/smoking_sign.png"
OUT = ROOT / "Assets/Game/Resources/UI/LowHealth/smoking_sign.png"
SIZE = 256


def main():
    im = Image.open(SRC).convert("RGB")
    a = np.asarray(im).astype(np.float32)
    # круг -- по зелёному кольцу: пиксели, где зелёный заметно больше красного
    green = (a[..., 1] - a[..., 0]) > 60
    ys, xs = np.nonzero(green)
    cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
    r = max(xs.max() - xs.min(), ys.max() - ys.min()) / 2
    side = int(np.ceil(r * 2)) + 2
    box = (int(cx - side / 2), int(cy - side / 2), int(cx - side / 2) + side, int(cy - side / 2) + side)
    im = im.crop(box)
    big = side * 4                                       # маска с запасом -- ровный край
    yy, xx = np.mgrid[0:big, 0:big]
    d = np.hypot(xx - big / 2 + 0.5, yy - big / 2 + 0.5)
    mask = np.clip((r * 4 - d) / 3.0, 0, 1) * 255
    m = Image.fromarray(mask.astype(np.uint8)).resize((side, side), Image.LANCZOS)
    im = im.convert("RGBA")
    im.putalpha(m)
    im = im.resize((SIZE, SIZE), Image.LANCZOS)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    im.save(OUT)
    print("saved", OUT, im.size)


if __name__ == "__main__":
    main()
