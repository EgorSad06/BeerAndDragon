# Иконка игры (рыцарь и дракон с пивом, картинка автора): дополняет до квадрата тем же красным фоном (цвет --
# из угла картинки), чуть отступает от краёв и увеличивает до 1024x1024. В игру её ставит GameIconTool (иконка
# .exe и окна для Windows и Linux).
# Запуск: python -I tools/sprites/game_icon.py <картинка>  ->  Assets/Game/Assets/Icon/game_icon.png
import os, sys
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Game', 'Assets', 'Icon', 'game_icon.png')
SIZE = 1024
MARGIN = 0.04            # отступ от края квадрата (доля)


def main(src):
    im = Image.open(src).convert('RGB')
    bg = im.getpixel((2, 2))
    side = round(max(im.size) * (1 + MARGIN * 2))
    sq = Image.new('RGB', (side, side), bg)
    sq.paste(im, ((side - im.size[0]) // 2, (side - im.size[1]) // 2))
    out = sq.resize((SIZE, SIZE), Image.LANCZOS)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    out.save(OUT)
    print(os.path.abspath(OUT), out.size, 'bg', bg)


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit('usage: game_icon.py <image>')
    main(sys.argv[1])
