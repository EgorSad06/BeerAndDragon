"""Экран загрузки (LoadingScreen): кадры двух гифок автора -- листами в Resources/UI/Loading:

  - loading_ring.png -- кольцо загрузки (src/loading_ring.gif, 18 кадров по 100 мс): чёрный фон -> прозрачность
    (альфа = яркость, цвет белый), лист 6 x 3 по 160 px;
  - loading_man.png -- пляшущий жёлтый человечек (src/loading_man.gif, 95 кадров по 20 мс): берётся каждый второй
    кадр (48 кадров по 40 мс), обрезка -- общая рамка всех кадров (квадрат), лист 8 x 6 по 128 px.

Запуск из корня проекта:  python tools/sprites/loading_sprites.py   (нужны Pillow и numpy)
"""
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "tools", "sprites", "src")
OUT = os.path.join(ROOT, "Assets", "Game", "Resources", "UI", "Loading")


def frames(path):
    im = Image.open(path)
    out = []
    for i in range(im.n_frames):
        im.seek(i)
        out.append(im.convert("RGBA"))
    return out


def sheet(cells, cell, cols, rows, name):
    s = Image.new("RGBA", (cell * cols, cell * rows), (0, 0, 0, 0))
    for i, c in enumerate(cells):
        s.paste(c.resize((cell, cell), Image.LANCZOS), ((i % cols) * cell, (i // cols) * cell))
    path = os.path.join(OUT, name)
    s.save(path)
    print(name, len(cells), "frames", s.size)


def ring():
    cells = []
    for f in frames(os.path.join(SRC, "loading_ring.gif")):
        a = np.array(f).astype(np.float32)
        lum = a[..., :3].max(axis=2)
        rgba = np.zeros_like(a)
        rgba[..., :3] = 255
        rgba[..., 3] = lum
        cells.append(Image.fromarray(rgba.astype(np.uint8)))
    sheet(cells, 160, 6, 3, "loading_ring.png")


def man():
    fs = frames(os.path.join(SRC, "loading_man.gif"))[::2][:48]
    box = None
    for f in fs:
        b = f.getbbox()
        if b:
            box = b if box is None else (min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3]))
    x0, y0, x1, y1 = box
    side = max(x1 - x0, y1 - y0)
    cx, cy = (x0 + x1) // 2, (y0 + y1) // 2
    sq = (cx - side // 2, cy - side // 2, cx - side // 2 + side, cy - side // 2 + side)
    cells = [f.crop(sq) for f in fs]
    sheet(cells, 128, 8, 6, "loading_man.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    ring()
    man()
