# Картинки финала (EndingScreen, после «Ты меня спас!»): картинки автора -> пиксель-арт. Уменьшает до ~BLOCKS
# «пикселей» по короткой стороне, слегка поднимает контраст и сводит к палитре из COLORS цветов (без дизеринга),
# сохраняет маленькими: в игре они растянуты без сглаживания (Point), поэтому квадраты чёткие.
# Лимон для последнего экрана -- копия yoga_lemon.png (с прозрачностью).
# Запуск: python -I tools/sprites/ending_pictures.py <картинка1> <картинка2>
#   -> Assets/Game/Resources/UI/Ending/ending_1.png, ending_2.png, lemon.png
import os, sys, shutil
from PIL import Image, ImageEnhance

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
OUT = os.path.join(ROOT, 'Assets', 'Game', 'Resources', 'UI', 'Ending')
LEMON = os.path.join(ROOT, 'Assets', 'Game', 'Assets', 'npc', 'YogaLemon', 'yoga_lemon.png')
BLOCKS = 200          # пикселей по короткой стороне
COLORS = 48


def pixelize(src, dst):
    im = Image.open(src).convert('RGB')
    k = BLOCKS / min(im.size)
    small = im.resize((max(1, round(im.size[0] * k)), max(1, round(im.size[1] * k))), Image.BOX)
    small = ImageEnhance.Contrast(small).enhance(1.08)
    small = ImageEnhance.Color(small).enhance(1.1)
    small = small.quantize(COLORS, method=Image.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')
    small.save(dst)
    print(os.path.abspath(dst), small.size)


def main(paths):
    os.makedirs(OUT, exist_ok=True)
    for i, p in enumerate(paths, 1):
        pixelize(p, os.path.join(OUT, 'ending_%d.png' % i))
    shutil.copyfile(LEMON, os.path.join(OUT, 'lemon.png'))


if __name__ == '__main__':
    if len(sys.argv) < 3:
        sys.exit('usage: ending_pictures.py <picture1> <picture2>')
    main(sys.argv[1:])
