"""Спрайты UI третьего уровня (заглушка Lvl3, тема LevelUiStyle.War).

    python -I tools/sprites/lvl3_ui.py

Вход -- tools/sprites/src/lvl3_*, выход -- Assets/Game/Resources/UI/Levels/Lvl3:
  WeaponFrame -- рамка из черепов (снаружи и окно прозрачные), окно печатается -- его берёт LevelUiTheme.War;
  Paper       -- смерть со свитком: журнал заданий, текст -- на свитке (фон вокруг прозрачный, свиток -- пергамент);
  WheelCenter -- граната в центре колеса предметов;
  PortraitFrame -- рамка портрета рыцаря из пулемётной ленты (пули наружу), окно печатается -- его берёт LevelUiTheme.War;
  AmmoBox / AmmoBoxOpen -- значок патронов (закрытый ящик; при перезарядке -- ящик с лентой).
Ещё -- солдат-артиллерист для Level3Tool (Assets/Game/Assets/Lvl3/Soldier/): soldier_bust.png -- плоский спрайт
  (бюст в каске, белый фон вокруг прозрачный, низ -- ровный срез, стоит на земле), soldier_shell.png -- снаряд
  в руках у подносчика, soldier_hammer.png -- молоток ремонтника (нарисованы здесь же, чёрный контур как у бюста).
Астольфо (Assets/Game/Assets/Lvl3/Npc/astolfo.png) -- НПС-спрайт у входа в лагерь: белый фон вокруг -- прозрачный
(заливка с краёв; белый плащ и сапоги обведены линией -- не протекает), тонкая тёмная обводка.
Плитки ткани из развёрток Medieval Market (Packs/Market/Textures/Tiles): зелёный брезент палаток (из FabricRoof)
и мешковина мешков с песком (из SackOfWheat) -- вырезаны ровные куски, края сведены зеркалом (без шва при повторе).
И LUT для дымки боя: Packs/LUT/LUT_War_Grit.png (16^3) -> LUT_War_Grit_32.png (32^3 -- такой размер ждёт URP).
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "tools/sprites/src"
OUT = ROOT / "Assets/Game/Resources/UI/Levels/Lvl3"
SOLDIER = ROOT / "Assets/Game/Assets/Lvl3/Soldier"
KEY = (255, 0, 255)


def cut(name, seeds, thresh, max_side=512, erase=(), white=0, edge_only=False):
    """Фон, до которого заливкой дотягиваются seeds (доли картинки), -- прозрачный; обрезка по непрозрачному."""
    im = Image.open(SRC / name).convert("RGB")
    w, h = im.size
    for ex0, ey0, ex1, ey1 in erase:                 # лишнее (подпись) -- закрасить фоном
        ImageDraw.Draw(im).rectangle((ex0 * w, ey0 * h, ex1 * w, ey1 * h), fill=im.getpixel((0, 0)))
    work = im.copy()
    for sx, sy in seeds:
        x, y = int(sx * (w - 1)), int(sy * (h - 1))
        if work.getpixel((x, y)) != KEY:
            ImageDraw.floodfill(work, (x, y), KEY, thresh=thresh)
    clear = np.all(np.asarray(work) == KEY, axis=-1)
    if white:                                        # белое везде (например внутри кольца чеки) -- тоже фон
        if not edge_only:
            clear |= np.asarray(im).min(-1) > white
        # кайма: край, который ещё светлый, -- срезать на пиксель
        edge = np.asarray(Image.fromarray(np.where(clear, 255, 0).astype(np.uint8)).filter(ImageFilter.MaxFilter(3))) > 0
        clear |= edge & (np.asarray(im).min(-1) > white - 45)
    alpha = np.where(clear, 0, 255).astype(np.uint8)
    soft = np.asarray(Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(0.8)))
    res = Image.fromarray(np.dstack([np.asarray(im), np.minimum(soft, alpha)]), "RGBA")
    res = res.crop(res.getbbox())
    s = max_side / max(res.size)
    if s < 1:
        res = res.resize((round(res.size[0] * s), round(res.size[1] * s)), Image.LANCZOS)
    return res


def outline(im, px, color):
    """Обводка цветом color толщиной px под картинкой (чтобы чёрное было видно на тёмном)."""
    a = im.getchannel("A")
    pad = px + 2
    big = Image.new("RGBA", (im.size[0] + 2 * pad, im.size[1] + 2 * pad), (0, 0, 0, 0))
    ab = Image.new("L", big.size, 0)
    ab.paste(a, (pad, pad))
    ring = ab.filter(ImageFilter.MaxFilter(2 * px + 1)).filter(ImageFilter.GaussianBlur(1))
    base = Image.new("RGBA", big.size, color)
    base.putalpha(ring)
    base.alpha_composite(im, (pad, pad))
    return base


def save(im, name):
    OUT.mkdir(parents=True, exist_ok=True)
    im.save(OUT / (name + ".png"))
    print("saved", name, im.size)


def window(im):
    """Окно рамки: прозрачный прямоугольник вокруг центра (от левого верхнего угла, x0, y0, x1, y1)."""
    a = np.asarray(im)[..., 3]
    h, w = a.shape
    cy, cx = h // 2, w // 2
    row, col = a[cy], a[:, cx]
    x0 = cx
    while x0 > 0 and row[x0 - 1] < 128:
        x0 -= 1
    x1 = cx
    while x1 < w - 1 and row[x1 + 1] < 128:
        x1 += 1
    y0 = cy
    while y0 > 0 and col[y0 - 1] < 128:
        y0 -= 1
    y1 = cy
    while y1 < h - 1 and col[y1 + 1] < 128:
        y1 += 1
    return x0, y0, x1, y1


def belt_frame(belt, win_w=400, win_h=410, band=92):
    """Рамка из ленты: сверху и снизу -- во всю ширину, по бокам -- между ними; пули смотрят наружу.
    Окно -- (x, y, w, h) от левого нижнего угла, чуть заходит под ленту (звенья лежат на краю окна)."""
    k = band / belt.size[1]
    tile = belt.resize((round(belt.size[0] * k), band), Image.LANCZOS)
    trim = round(tile.size[0] * 0.04)                       # рваные концы ленты -- срезать, куски стыкуются
    tile = tile.crop((trim, 0, tile.size[0] - trim, band))

    def strip(length):
        im = Image.new("RGBA", (length, band), (0, 0, 0, 0))
        x = 0
        while x < length:
            im.alpha_composite(tile, (x, 0)) if x + tile.size[0] <= length else im.alpha_composite(tile.crop((0, 0, length - x, band)), (x, 0))
            x += tile.size[0] - 2
        return im

    W, H = win_w + 2 * band, win_h + 2 * band
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    side = strip(win_h + 20).rotate(90, expand=True)        # пули влево
    out.alpha_composite(side, (0, band - 10))
    out.alpha_composite(side.transpose(Image.FLIP_LEFT_RIGHT), (W - band, band - 10))   # пули вправо
    top = strip(W)
    out.alpha_composite(top, (0, 0))                        # пули вверх
    out.alpha_composite(top.transpose(Image.FLIP_TOP_BOTTOM), (0, H - band))           # пули вниз
    inset = 14
    return out, (band - inset, band - inset, win_w + 2 * inset, win_h + 2 * inset)


def shorten_frame(frame, cut_h=63, band=72):
    """Рамка ниже на один череп (cut_h): по бокам вынуть кусок столбика черепов по самому тёмному ряду (стык между
    черепами), нижний ряд -- поднять. Квадрат 512x512 -> 512x449, как вытянутая рамка с лягушками на Lvl2."""
    a = np.asarray(frame).copy()
    h, w = a.shape[:2]
    out = np.zeros((h - cut_h, w, 4), np.uint8)
    out[:h // 2] = a[:h // 2]
    out[h // 2:] = a[h // 2 + cut_h:]                       # окно и нижний ряд -- выше на cut_h
    lum = a[..., :3].mean(-1) * (a[..., 3] / 255.0)
    for x0, x1 in ((0, band), (w - band, w)):               # столбики черепов: шов -- по стыку между черепами
        col = lum[:, x0:x1].mean(1)
        rows = range(band + 40, h - band - 40 - cut_h)
        y = min(rows, key=lambda r: col[r] + col[r + cut_h])
        out[:y, x0:x1] = a[:y, x0:x1]
        out[y:, x0:x1] = a[y + cut_h:, x0:x1]
    return Image.fromarray(out, "RGBA")


def main():
    # рамка из черепов: белое снаружи (углы) и окно (центр); ниже на череп -- по форме как рамка Lvl2
    frame = shorten_frame(cut("lvl3_skulls.jpg", [(0, 0), (1, 0), (0, 1), (1, 1), (0.5, 0.5)], 60))
    save(frame, "WeaponFrame")
    x0, y0, x1, y1 = window(frame)
    print(f"frame {frame.size[0]}x{frame.size[1]}; window px (from top-left) x {x0}..{x1}, y {y0}..{y1}")

    # смерть со свитком: серый фон снаружи; свиток внутри -- пергамент
    paper = cut("lvl3_reaper.jpg", [(0, 0), (1, 0), (0, 1), (1, 1), (0.02, 0.5), (0.98, 0.5), (0.5, 0.02), (0.5, 0.98)], 80, 1024,
        erase=[(0.86, 0.93, 1, 1)])
    a = np.asarray(paper).astype(np.float32)
    light = (a[..., 0] > 170) & (a[..., 3] > 200)
    tint = np.array([238, 226, 196], np.float32)
    k = np.clip((a[..., :3].mean(-1) - 120) / 120, 0, 1)[..., None]   # светлое -> пергамент, чёрные линии -- как есть
    rgb = np.where(light[..., None], a[..., :3] * (1 - k) + tint * k, a[..., :3])
    paper = Image.fromarray(np.dstack([rgb, a[..., 3]]).astype(np.uint8), "RGBA")
    save(paper, "Paper")

    save(cut("lvl3_grenade.jpg", [(0, 0), (1, 0), (0, 1), (1, 1)], 30, 256, white=228), "WheelCenter")

    belt = cut("lvl3_belt.webp", [(0, 0), (1, 0), (0, 1), (1, 1)], 60, 1200, white=200, edge_only=True).rotate(90, expand=True)
    frame, win = belt_frame(belt)
    save(frame, "PortraitFrame")
    print(f"portrait frame {frame.size[0]}x{frame.size[1]}; window px (from bottom-left) {win}")

    save(cut("lvl3_ammo_box.webp", [(0, 0), (1, 0), (0, 1), (1, 1)], 18, 256), "AmmoBox")
    save(cut("lvl3_ammo_belt.jpg", [(0, 0), (1, 0), (0, 1), (1, 1)], 18, 256), "AmmoBoxOpen")
    soldier()
    astolfo()
    fabric_tiles()
    lut32()


def soldier():
    """Бюст солдата: фон снаружи контура -- прозрачный (заливка с верхних углов и боков), низ -- ровный срез."""
    im = cut("lvl3_soldier.jpg", [(0, 0), (1, 0), (0, 0.25), (1, 0.25), (0.02, 0.55), (0.99, 0.5)], 40, 512)
    SOLDIER.mkdir(parents=True, exist_ok=True)
    outline(im, 3, (20, 16, 12, 255)).save(SOLDIER / "soldier_bust.png")
    print("saved soldier_bust", im.size)
    shell_and_hammer()


def shell_and_hammer():
    """Снаряд (латунная гильза, стальной носик) и молоток -- простые плоские картинки с чёрным контуром."""
    k = 4                                                     # рисуем крупно, потом уменьшаем -- ровные края
    sh = Image.new("RGBA", (64 * k, 160 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(sh)
    ink, w = (20, 16, 12, 255), 4 * k
    d.rounded_rectangle((10 * k, 70 * k, 54 * k, 154 * k), 4 * k, fill=(196, 150, 62, 255), outline=ink, width=w)    # гильза
    d.rectangle((14 * k, 140 * k, 50 * k, 146 * k), fill=(150, 108, 40, 255))                                          # ободок
    d.polygon([(12 * k, 72 * k), (52 * k, 72 * k), (46 * k, 30 * k), (32 * k, 8 * k), (18 * k, 30 * k)],
              fill=(120, 124, 120, 255), outline=ink, width=w)                                                         # носик
    d.line((12 * k, 72 * k, 52 * k, 72 * k), fill=ink, width=w)
    d.rectangle((12 * k, 62 * k, 52 * k, 70 * k), fill=(170, 90, 50, 255))                                             # поясок
    d.line((20 * k, 80 * k, 20 * k, 136 * k), fill=(240, 210, 130, 255), width=3 * k)                                  # блик
    sh.resize((64, 160), Image.LANCZOS).save(SOLDIER / "soldier_shell.png")
    hm = Image.new("RGBA", (128 * k, 160 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(hm)
    d.rounded_rectangle((54 * k, 40 * k, 74 * k, 156 * k), 5 * k, fill=(150, 98, 56, 255), outline=ink, width=w)      # рукоять
    d.rounded_rectangle((14 * k, 8 * k, 114 * k, 48 * k), 4 * k, fill=(110, 112, 118, 255), outline=ink, width=w)    # боёк
    d.line((22 * k, 18 * k, 104 * k, 18 * k), fill=(190, 192, 198, 255), width=3 * k)
    hm.resize((128, 160), Image.LANCZOS).save(SOLDIER / "soldier_hammer.png")
    print("saved shell, hammer")


def astolfo():
    """Астольфо целиком: фон -- заливкой со всех краёв, белое внутри контура остаётся."""
    seeds = [(x / 10, 0) for x in range(11)] + [(x / 10, 1) for x in range(11)] + [(0, y / 10) for y in range(11)] + [(1, y / 10) for y in range(11)]
    im = cut("lvl3_astolfo.jpg", seeds, 28, 1024, white=236, edge_only=True)
    out = ROOT / "Assets/Game/Assets/Lvl3/Npc"
    out.mkdir(parents=True, exist_ok=True)
    outline(im, 2, (40, 24, 20, 255)).save(out / "astolfo.png")
    print("saved astolfo", im.size)


def fabric_tiles():
    """Ровные куски ткани из развёрток рынка -> плитки 128x128 без шва (кусок + его зеркала)."""
    src = ROOT / "Assets/Game/Assets/Lvl3/Packs/Market/Textures"
    out = src / "Tiles"
    out.mkdir(exist_ok=True)
    for name, box, file in (("FabricRoof.png", (0.10, 0.55, 0.35, 0.85), "TentCanvas.png"),
                            ("SackOfWheat.png", (0.14, 0.30, 0.36, 0.70), "Burlap.png")):
        im = Image.open(src / name).convert("RGB")
        w, h = im.size
        piece = im.crop((int(box[0] * w), int(box[1] * h), int(box[2] * w), int(box[3] * h))).resize((64, 64), Image.LANCZOS)
        tile = Image.new("RGB", (128, 128))
        tile.paste(piece, (0, 0))
        tile.paste(piece.transpose(Image.FLIP_LEFT_RIGHT), (64, 0))
        tile.paste(piece.transpose(Image.FLIP_TOP_BOTTOM), (0, 64))
        tile.paste(piece.transpose(Image.ROTATE_180), (64, 64))
        tile.save(out / file)
    print("saved fabric tiles")


def lut32():
    """LUT 16^3 (полоса 256x16) -> 32^3 (1024x32), трилинейно: URP берёт LUT только размера colorGradingLutSize (32).
    Плюс переворот по вертикали (см. ниже), иначе зелёный канал наоборот -- всё зелёно-розовое."""
    src = ROOT / "Assets/Game/Assets/Lvl3/Packs/LUT/LUT_War_Grit.png"
    a = np.asarray(Image.open(src).convert("RGB"), dtype=np.float32)
    n = a.shape[0]
    lut = np.stack([a[:, b * n:(b + 1) * n] for b in range(n)])          # [b, g, r, c]
    m = 32
    t = np.arange(m) / (m - 1) * (n - 1)
    i0 = np.floor(t).astype(int)
    i1 = np.minimum(i0 + 1, n - 1)
    f = t - i0
    B, G, R = np.meshgrid(np.arange(m), np.arange(m), np.arange(m), indexing="ij")
    out = np.zeros((m, m, m, 3), np.float32)
    for db in (0, 1):
        for dg in (0, 1):
            for dr in (0, 1):
                wb = f[B] if db else 1 - f[B]
                wg = f[G] if dg else 1 - f[G]
                wr = f[R] if dr else 1 - f[R]
                ib = i1[B] if db else i0[B]
                ig = i1[G] if dg else i0[G]
                ir = i1[R] if dr else i0[R]
                out += (wb * wg * wr)[..., None] * lut[ib, ig, ir]
    strip = np.concatenate([out[b] for b in range(m)], axis=1)          # [g, b*m + r]
    strip = strip[::-1]       # в паке зелёный растёт вниз по картинке, а Unity читает LUT снизу вверх -- переворот
    Image.fromarray(np.clip(strip + 0.5, 0, 255).astype(np.uint8), "RGB").save(src.with_name("LUT_War_Grit_32.png"))
    print("saved LUT 32", strip.shape)


if __name__ == "__main__":
    main()
