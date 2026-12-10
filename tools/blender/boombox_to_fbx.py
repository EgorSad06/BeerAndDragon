"""Старая колонка-бумбокс (Poly Haven «Boombox», CC0) -> FBX для Unity + текстуры цвета 1024 px (PS1: только диффуз).

  blender -b <boombox_4k.blend> -P tools/blender/boombox_to_fbx.py -- <папка textures из textures.zip> <папка для FBX>

Модель кладётся в начало координат низом на пол (0.72 x 0.19 x 0.47 м), динамиками к +Y Blender (в Unity -- к +Z).
В уровне её масштабирует Level2Tool (огромное здание). Повторный запуск перезаписывает.
"""
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
tex_src = os.path.abspath(argv[0])
dst = os.path.abspath(argv[1])
os.makedirs(dst, exist_ok=True)

SIZE = 1024
DIFFUSE = {"boombox_diff_4k.jpg": "boombox_diff.png", "boombox_speakers_diff_4k.png": "boombox_speakers_diff.png"}

for src_name, out_name in DIFFUSE.items():
    img = bpy.data.images.load(os.path.join(tex_src, src_name))
    img.scale(SIZE, SIZE)
    img.filepath_raw = os.path.join(dst, out_name)
    img.file_format = "PNG"
    img.save()
    print("texture:", out_name)

obj = bpy.data.objects["boombox"]
bpy.context.view_layer.update()
zmin = min((obj.matrix_world @ v.co).z for v in obj.data.vertices)
obj.location.z -= zmin                                   # низом на пол

# в FBX -- только сетка; материалы Unity делает сам (Level2Tool), картинки ему не нужны
for m in obj.data.materials:
    if m and m.use_nodes:
        for n in list(m.node_tree.nodes):
            if n.type == "TEX_IMAGE":
                m.node_tree.nodes.remove(n)

bpy.ops.object.select_all(action="DESELECT")
obj.select_set(True)
bpy.context.view_layer.objects.active = obj
bpy.ops.export_scene.fbx(
    filepath=os.path.join(dst, "boombox.fbx"),
    use_selection=True,
    apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z",
    axis_up="Y",
    bake_space_transform=True,
    path_mode="STRIP",
    embed_textures=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
)
print("boombox.fbx ->", dst)
