"""Спрайты нового HUD: колесо предметов (Tab) и рамка оружия.

    python -I tools/sprites/hud_wheel.py

Вход -- tools/sprites/src (картинки из ТЗ), выход -- Assets/Game/Resources/UI/Hud:
  wheel_redbull / wheel_cigarettes / wheel_whiskey -- предметы колеса, фон вокруг прозрачный;
  wheel_disc -- диск в центре колеса (чёрный фон убран);
  wheel_ring -- уроборос вокруг колеса (белое снаружи и внутри кольца убрано, тело змеи остаётся);
  weapon_frame -- рамка с лягушками (снаружи и окно внутри прозрачные). Окно рамки печатается -- его берёт WeaponFrame.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "tools/sprites/src"
OUT = ROOT / "Assets/Game/Resources/UI/Hud"
KEY = (255, 0, 255)


def cut(name, seeds, thresh, out, max_side=512, crop=True):
    im = Image.open(SRC / name).convert("RGB")
    w, h = im.size
    work = im.copy()
    for sx, sy in seeds:
        x, y = int(sx * (w - 1)), int(sy * (h - 1))
        if work.getpixel((x, y)) != KEY:
            ImageDraw.floodfill(work, (x, y), KEY, thresh=thresh)
    a = np.asarray(work)
    clear = np.all(a == KEY, axis=-1)
    alpha = np.where(clear, 0, 255).astype(np.uint8)
    # мягкий край: альфу чуть размываем и не даём ей вылезти за непрозрачное
    m = Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(0.8))
    alpha = np.minimum(np.asarray(m), alpha)
    rgba = np.dstack([np.asarray(im), alpha])
    res = Image.fromarray(rgba, "RGBA")
    if crop:
        box = res.getbbox()
        res = res.crop(box)
    s = max_side / max(res.size)
    if s < 1:
        res = res.resize((round(res.size[0] * s), round(res.size[1] * s)), Image.LANCZOS)
    OUT.mkdir(parents=True, exist_ok=True)
    res.save(OUT / out)
    print("saved", out, res.size)
    return res


# ---- рамка с лягушками потоньше: полоса рамки сжимается (BAND_K), лягушки -- целиком, чуть меньше (FROG_K) ----
BAND_K, FROG_K = 0.55, 0.8
OUTER = (5, 37, 508, 462)          # внешний край полосы в вырезанной картинке 511x464
WIN = (84, 116, 428, 383)          # окно
FROGS = [((60, 0, 232, 125), (84, 116), (130, 80)), ((318, 292, 470, 464), (428, 383), (400, 420))]   # рамка, угол окна, точка на теле


def _flood(mask, seeds):
    """Связная (4 соседа) часть mask, до которой дотягиваются seeds."""
    h, w = mask.shape
    out = np.zeros_like(mask)
    stack = [(y, x) for y, x in seeds if 0 <= y < h and 0 <= x < w and mask[y, x]]
    for y, x in stack:
        out[y, x] = True
    while stack:
        y, x = stack.pop()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not out[ny, nx]:
                out[ny, nx] = True
                stack.append((ny, nx))
    return out


def _grow(mask, size):
    im = Image.fromarray((mask * 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.MaxFilter(size))) > 0


def _shrink(mask, size):
    im = Image.fromarray((mask * 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.MinFilter(size))) > 0


def frog_mask(rgba, box, seed):
    """Лягушка в рамке box: светло-зелёное тело (R/G 0.8..1.05) от точки seed, щели закрыты, дырки (глаза, пятна)
    залиты, плюс контур вокруг -- но без фиолетовой полосы, звёзд, завитков и тёмно-зелёных линий рамки."""
    x0, y0, x1, y1 = box
    a = np.asarray(rgba).astype(np.float32)[y0:y1, x0:x1]
    r, g, b, al = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    ratio = r / np.maximum(g, 1)
    light = (al > 0) & (g > 110) & (b < 150) & (ratio > 0.78) & (ratio < 1.08)
    band = (al == 0) | (r > g + 8) | ((ratio < 0.75) & (g > 110))
    core = _shrink(_grow(light, 9), 9)
    core = _flood(core, [(seed[1] - y0, seed[0] - x0)])
    h, w = core.shape
    border = [(y, x) for y in range(h) for x in (0, w - 1)] + [(y, x) for x in range(w) for y in (0, h - 1)]
    outside = _flood(~core, border)
    body = ~outside
    extra = _grow(body, 5) & ~band
    extra = _grow(_shrink(extra, 3), 3)          # тонкие хвостики старых линий рамки -- прочь
    m = body | (extra & _grow(body, 5))
    mi = Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
    return mi


def thin_frame(src):
    """Собрать рамку заново: полосы -- из чистых (без лягушек) кусков, тоньше в BAND_K раз; сверху -- лягушки."""
    S = src
    ox0, oy0, ox1, oy1 = OUTER
    wx0, wy0, wx1, wy1 = WIN
    t = round((wx0 - ox0) * BAND_K)
    ww, wh = wx1 - wx0, wy1 - wy0
    pad = 60
    W, H = ww + 2 * t + 2 * pad, wh + 2 * t + 2 * pad
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    X0, Y0 = pad + t, pad + t                    # угол окна в новой картинке

    def crop(box):
        return S.crop(box)

    def flip_v(im):
        return im.transpose(Image.FLIP_TOP_BOTTOM)

    def flip_h(im):
        return im.transpose(Image.FLIP_LEFT_RIGHT)

    def hcat(parts):
        im = Image.new("RGBA", (sum(p.size[0] for p in parts), parts[0].size[1]))
        x = 0
        for p in parts:
            im.paste(p, (x, 0))
            x += p.size[0]
        return im

    def vcat(parts):
        im = Image.new("RGBA", (parts[0].size[0], sum(p.size[1] for p in parts)))
        y = 0
        for p in parts:
            im.paste(p, (0, y))
            y += p.size[1]
        return im

    top_band = (oy0, wy0)
    bot_band = (wy1, oy1)
    # верх: чистый кусок верха + перевёрнутый кусок низа; низ -- наоборот
    top = hcat([flip_v(crop((wx0, bot_band[0], 235, bot_band[1]))).resize((235 - wx0, wy0 - oy0)), crop((235, oy0, wx1, wy0))])
    bottom = hcat([crop((wx0, wy1, 330, oy1)), flip_v(crop((330, oy0, wx1, wy0))).resize((wx1 - 330, oy1 - wy1))])
    left = crop((ox0, wy0, wx0, wy1))
    right = vcat([crop((wx1, wy0, ox1, 300)), flip_h(crop((ox0, 300, wx0, wy1))).resize((ox1 - wx1, wy1 - 300))])
    c_tl = crop((ox0, oy0, wx0, wy0))
    c_tr = crop((wx1, oy0, ox1, wy0))
    c_bl = crop((ox0, wy1, wx0, oy1))
    c_br = flip_h(c_bl).resize((ox1 - wx1, oy1 - wy1))

    out.alpha_composite(top.resize((ww, t), Image.LANCZOS), (X0, Y0 - t))
    out.alpha_composite(bottom.resize((ww, t), Image.LANCZOS), (X0, Y0 + wh))
    out.alpha_composite(left.resize((t, wh), Image.LANCZOS), (X0 - t, Y0))
    out.alpha_composite(right.resize((t, wh), Image.LANCZOS), (X0 + ww, Y0))
    out.alpha_composite(c_tl.resize((t, t), Image.LANCZOS), (X0 - t, Y0 - t))
    out.alpha_composite(c_tr.resize((t, t), Image.LANCZOS), (X0 + ww, Y0 - t))
    out.alpha_composite(c_bl.resize((t, t), Image.LANCZOS), (X0 - t, Y0 + wh))
    out.alpha_composite(c_br.resize((t, t), Image.LANCZOS), (X0 + ww, Y0 + wh))

    for box, (ax, ay), seed in FROGS:
        m = frog_mask(S, box, seed)
        frog = S.crop(box)
        fa = np.asarray(frog).copy()
        fa[..., 3] = np.minimum(fa[..., 3], np.asarray(m))
        frog = Image.fromarray(fa, "RGBA")
        fw, fh = frog.size
        frog = frog.resize((round(fw * FROG_K), round(fh * FROG_K)), Image.LANCZOS)
        # смещение от угла окна -- в масштабе лягушки
        nx = round((X0 if ax == wx0 else X0 + ww) + (box[0] - ax) * FROG_K)
        ny = round((Y0 if ay == wy0 else Y0 + wh) + (box[1] - ay) * FROG_K)
        out.alpha_composite(frog, (nx, ny))
    return out.crop(out.getbbox())


def corners():
    return [(0, 0), (1, 0), (0, 1), (1, 1), (0.5, 0), (0.5, 1), (0, 0.5), (1, 0.5)]


def main():
    cut("redbull.png", corners(), 8, "wheel_redbull.png", 256)
    cut("cigarettes.png", corners(), 6, "wheel_cigarettes.png", 256)
    cut("whiskey.png", corners(), 30, "wheel_whiskey.png", 256)
    cut("disc.jpg", corners(), 60, "wheel_disc.png", 384)
    cut("ouroboros.jpg", corners() + [(0.5, 0.55)], 60, "wheel_ring.png", 768)
    frame = cut("frog_frame.jpg", corners() + [(0.5, 0.5)], 40, "weapon_frame.png", 640)
    frame = thin_frame(frame)
    frame.save(OUT / "weapon_frame.png")
    # окно рамки: самый большой прозрачный прямоугольник вокруг центра
    a = np.asarray(frame)[..., 3]
    h, w = a.shape
    cy = h // 2 + 20
    row = a[cy]
    cx = w // 2
    l = cx
    while l > 0 and row[l - 1] == 0:
        l -= 1
    r = cx
    while r < w - 1 and row[r + 1] == 0:
        r += 1
    col = a[:, cx]
    t = cy
    while t > 0 and col[t - 1] == 0:
        t -= 1
    b = cy
    while b < h - 1 and col[b + 1] == 0:
        b += 1
    print(f"frame size {w}x{h}; window px (from top-left) x {l}..{r}, y {t}..{b}")


if __name__ == "__main__":
    main()
