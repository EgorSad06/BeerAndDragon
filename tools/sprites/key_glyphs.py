"""Картинки кнопок для подсказок во всей игре (KeyGlyphs / KeyText): бумажные клавиши из пака
«Paper Keys Sprite Pack V2» (U-GameZ, свободно для коммерческих проектов, перепродавать нельзя), стиль A.
Клавиш Shift, Tab, Alt и Caps в стиле A нет -- надписи дорисовываются на пустой функциональной клавише того же стиля.
Картинки обрезаются по прозрачности и кладутся в Assets/Game/Resources/UI/Hud/Keys/<имя>.png
(импорт -- спрайты UI, PortraitTextureImporter).
Запуск: python -I tools/sprites/key_glyphs.py "<папка Paper Keys Sprite Pack V2>"
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Resources/UI/Hud/Keys"

# имя в игре -> файл пака. Буквы, цифры (n0..n9), F1..F12, стрелки -- все: клавиши переназначаются (KeyBindings.Glyph),
# подсказка рисует ту, что назначена.
KEYS = {c: f"keyboard_style_a/single/{c}_paper.png" for c in "abcdefghijklmnopqrstuvwxyz"}
KEYS.update({f"n{i}": f"keyboard_style_a/single/{i}_paper.png" for i in range(10)})
KEYS.update({f"f{i}": f"keyboard_style_a/single/f{i}_paper.png" for i in range(1, 13)})
KEYS.update({k: f"keyboard_style_a/single/{k}_paper.png" for k in
             ("arrowup", "arrowdown", "arrowleft", "arrowright", "backspace", "minus", "plus",
              "space", "ctrl", "esc", "enter")})
KEYS.update({
    "mouse_l": "mouse/single/mouse_L_pressed_paper.png",
    "mouse_r": "mouse/single/mouse_R_pressed_paper.png",
    "mouse_m": "mouse/single/mouse_Middle_pressed_paper.png",
    "mouse_wheel": "mouse/single/mouse_ScrollUpDown_paper.png",
})
BLANK = "keyboard_style_a/single/blank_function_paper.png"
DRAWN = {"shift": "Shift", "tab": "Tab", "alt": "Alt", "caps": "Caps"}


def trim(im):
    box = im.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox()
    return im.crop(box) if box else im


def hand_font(size):
    for name in ("comicbd.ttf", "segoeprb.ttf", "Inkfree.ttf"):
        p = Path("C:/Windows/Fonts") / name
        if p.exists():
            return ImageFont.truetype(str(p), size)
    return ImageFont.load_default()


def drawn_key(pack, label):
    """Пустая клавиша стиля A + надпись от руки, с наклоном, как «Ctrl» и «Esc» в паке."""
    base = Image.open(pack / BLANK).convert("RGBA")
    w, h = base.size
    font = hand_font(26 if len(label) > 3 else 30)
    layer = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    tw, th = d.textbbox((0, 0), label, font=font)[2:]
    d.text((w - tw / 2, h - th / 2), label, font=font, fill=(52, 52, 56, 255), stroke_width=2, stroke_fill=(10, 10, 12, 255))
    layer = layer.rotate(14, resample=Image.BICUBIC, center=(w, h))
    layer = layer.crop((w - w // 2, h - h // 2, w - w // 2 + w, h - h // 2 + h))
    out = base.copy()
    out.alpha_composite(layer, (int(-w * 0.04), int(-h * 0.14)))   # на верхнюю грань клавиши
    return out


def main():
    if len(sys.argv) < 2:
        sys.exit("укажи папку пака Paper Keys Sprite Pack V2")
    pack = Path(sys.argv[1])
    OUT.mkdir(parents=True, exist_ok=True)
    for name, rel in KEYS.items():
        trim(Image.open(pack / rel).convert("RGBA")).save(OUT / (name + ".png"))
    for name, label in DRAWN.items():
        trim(drawn_key(pack, label)).save(OUT / (name + ".png"))
    print(len(KEYS) + len(DRAWN), "клавиш ->", OUT)


if __name__ == "__main__":
    main()
