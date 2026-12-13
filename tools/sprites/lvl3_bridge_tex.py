"""Картинки сцены «Мост» (Lvl3_Bridge) из присланных исходников в tools/sprites/src:
  - explosion_atlas.png -- взрыв (lvl3_explosion.gif, 17 кадров) в сетку 6x3, белый фон -> прозрачный;
  - notebook.png        -- блокнот для наводки (lvl3_notebook.png), обрезан по краю блокнота, фон прозрачный;
  - phone_dial.png      -- диск с кнопками красного телефона (lvl3_phone.jpg), круг с прозрачными краями;
  - phone_sprite.png    -- весь красный телефон (lvl3_phone.jpg) спрайтом: белый фон вокруг -> прозрачный
                           (только связанный с краем картинки -- белые кнопки на диске остаются), обрезан по телефону.
Запуск: python -I tools/sprites/lvl3_bridge_tex.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageSequence

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "tools/sprites/src"
OUT = ROOT / "Assets/Game/Assets/Lvl3/Bridge"


def key_white(im, lo=200, hi=245):
    """Почти белое -> прозрачное, мягкий край между lo и hi (по самому тёмному каналу)."""
    im = im.convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            m = min(r, g, b)
            if m >= hi:
                px[x, y] = (r, g, b, 0)
            elif m > lo:
                px[x, y] = (r, g, b, int(a * (hi - m) / (hi - lo)))
    return im


def key_background(im, lo=200, hi=240):
    """Белый фон, связанный с краем кадра, -> прозрачный (белое ядро огня внутри остаётся)."""
    im = im.convert("RGBA")
    w, h = im.size
    px = im.load()
    seen = bytearray(w * h)
    stack = [(x, y) for x in range(w) for y in (0, h - 1)] + [(x, y) for y in range(h) for x in (0, w - 1)]
    while stack:
        x, y = stack.pop()
        i = y * w + x
        if seen[i]:
            continue
        r, g, b, a = px[x, y]
        m = min(r, g, b)
        if m <= lo:
            continue
        seen[i] = 1
        px[x, y] = (r, g, b, 0 if m >= hi else int(a * (hi - m) / (hi - lo)))
        if m < hi:
            continue                          # мягкий край: дальше не идём
        if x > 0: stack.append((x - 1, y))
        if x < w - 1: stack.append((x + 1, y))
        if y > 0: stack.append((x, y - 1))
        if y < h - 1: stack.append((x, y + 1))
    return im


def explosion():
    gif = Image.open(SRC / "lvl3_explosion.gif")
    frames = [f.convert("RGBA") for f in ImageSequence.Iterator(gif)]
    frames = frames[8:] + frames[:8]          # гифка начинается с затухания: сначала вспышка (кадр 8), потом дым
    cw, ch = 176, 248                         # кадр 353x498 -> вдвое меньше (пиксельный вид сохраняется)
    cols, rows = 6, 3
    atlas = Image.new("RGBA", (cw * cols, ch * rows), (0, 0, 0, 0))
    for i, f in enumerate(frames[: cols * rows]):
        f = key_background(f).resize((cw, ch), Image.NEAREST)
        atlas.paste(f, ((i % cols) * cw, (i // cols) * ch))
    atlas.save(OUT / "explosion_atlas.png")
    return len(frames)


def notebook():
    im = Image.open(SRC / "lvl3_notebook.png").convert("RGBA")
    box = (128, 58, 612, 676)                 # пружина слева, картонная обложка справа и снизу
    im = im.crop(box)
    px = im.load()
    # серо-белый фон вокруг блокнота (за пределами листа и обложки) -- прозрачный
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if x < 52 and min(r, g, b) > 226 and max(r, g, b) - min(r, g, b) < 10:
                px[x, y] = (r, g, b, 0)       # между кольцами пружины
    im.save(OUT / "notebook.png")


def dial():
    im = Image.open(SRC / "lvl3_phone.jpg").convert("RGBA")
    cx, cy, r = 292, 262, 58
    im = im.crop((cx - r, cy - r, cx + r, cy + r)).resize((128, 128), Image.LANCZOS)
    mask = Image.new("L", (128, 128), 0)
    ImageDraw.Draw(mask).ellipse((2, 2, 125, 125), fill=255)
    im.putalpha(mask.filter(ImageFilter.GaussianBlur(1)))
    im.save(OUT / "phone_dial.png")


def phone_sprite():
    im = Image.open(SRC / "lvl3_phone.jpg").convert("RGBA")
    w, h = im.size
    px = im.load()
    bright = lambda x, y: min(px[x, y][:3]) > 218
    seen = bytearray(w * h)
    stack = [(x, y) for x in range(w) for y in (0, h - 1)] + [(x, y) for y in range(h) for x in (0, w - 1)]
    while stack:                                # фон -- белое, связанное с краем картинки
        x, y = stack.pop()
        if x < 0 or y < 0 or x >= w or y >= h or seen[y * w + x] or not bright(x, y):
            continue
        seen[y * w + x] = 1
        stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    # белое, запертое внутри петли шнура и под трубкой, -- тоже фон (крупные пятна не на диске)
    for sy in range(h):
        for sx in range(w):
            if seen[sy * w + sx] or not bright(sx, sy):
                continue
            comp, stack = [], [(sx, sy)]
            seen[sy * w + sx] = 2
            while stack:
                x, y = stack.pop()
                comp.append((x, y))
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if 0 <= nx < w and 0 <= ny < h and not seen[ny * w + nx] and bright(nx, ny):
                        seen[ny * w + nx] = 2
                        stack.append((nx, ny))
            cx = sum(c[0] for c in comp) / len(comp)
            cy = sum(c[1] for c in comp) / len(comp)
            on_dial = (cx - 292) ** 2 + (cy - 262) ** 2 < 75 ** 2
            keep = on_dial or len(comp) < 350
            for x, y in comp:
                seen[y * w + x] = 3 if keep else 1
    mask = Image.new("L", (w, h), 255)
    mp = mask.load()
    for y in range(h):
        for x in range(w):
            if seen[y * w + x] == 1:
                mp[x, y] = 0
    mask = mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.8))
    im.putalpha(mask)
    im = im.crop(mask.point(lambda a: 255 if a > 20 else 0).getbbox())
    im.save(OUT / "phone_sprite.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    n = explosion()
    notebook()
    dial()
    phone_sprite()
    print("explosion frames", n, "->", OUT)
