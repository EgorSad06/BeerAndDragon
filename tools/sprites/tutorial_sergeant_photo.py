# Сержант для сна-обучения из картинки, которую дал автор (кадр с инструктором в шляпе): вырезает фигуру
# по контуру (без подписи сверху и вотермарки снизу), края мягкие. Кадры: calm -- как есть, yell -- чуть крупнее
# (при смене кадров сержант «дёргается», когда орёт).
# Запуск: python -I tools/sprites/tutorial_sergeant_photo.py <картинка>
#   -> Assets/Game/Assets/Tutorial/sergeant_{calm,yell}.png
# Нарисованный вариант (свой персонаж) -- tools/sprites/tutorial_sergeant.py (sergeant_drawn_*.png).
import os, sys
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Game', 'Assets', 'Tutorial')
TOP = 130                    # выше -- подпись к картинке
# контур фигуры (шляпа, лицо, плечи, рука) в координатах кадра без подписи
OUTLINE = [
    (95, 378), (104, 334), (138, 302), (172, 276), (198, 262), (222, 262), (244, 262), (246, 240), (240, 200),
    (236, 166), (226, 158), (196, 152), (164, 142), (160, 131), (180, 123), (218, 115), (248, 111), (255, 42),
    (289, 5), (300, 1), (344, 5), (369, 40), (372, 104), (421, 119), (466, 134), (472, 143), (440, 152),
    (406, 157), (396, 170), (388, 220), (373, 258), (366, 282), (401, 300), (458, 320), (494, 344), (508, 378),
]


def main(src):
    im = Image.open(src).convert('RGB')
    photo = im.crop((0, TOP, im.size[0], im.size[1])).convert('RGBA')
    mask = Image.new('L', photo.size, 0)
    ImageDraw.Draw(mask).polygon(OUTLINE, fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(1.6))
    photo.putalpha(mask)
    xs, ys = [p[0] for p in OUTLINE], [p[1] for p in OUTLINE]
    box = (min(xs) - 4, max(0, min(ys) - 2), max(xs) + 4, max(ys))
    fig = photo.crop(box)
    scale = 640 / fig.size[1]
    calm = fig.resize((round(fig.size[0] * scale), 640), Image.LANCZOS)
    # yell: на 6% крупнее (от середины низа), обрезано по тому же размеру
    big = calm.resize((round(calm.size[0] * 1.06), round(calm.size[1] * 1.06)), Image.LANCZOS)
    yell = Image.new('RGBA', calm.size, (0, 0, 0, 0))
    yell.alpha_composite(big, (-(big.size[0] - calm.size[0]) // 2, -(big.size[1] - calm.size[1])))
    os.makedirs(OUT, exist_ok=True)
    for name, img in (('sergeant_calm', calm), ('sergeant_yell', yell)):
        p = os.path.abspath(os.path.join(OUT, name + '.png'))
        img.save(p)
        print(p, img.size)


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit('usage: tutorial_sergeant_photo.py <image>')
    main(sys.argv[1])
