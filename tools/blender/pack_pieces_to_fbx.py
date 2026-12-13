"""Куски из пака моделей -> отдельные FBX для Unity (Lvl3: замок, рынок, мебель, ящики с патронами, мелочи Kenney).

Запуск:
  blender -b -P tools/blender/pack_pieces_to_fbx.py -- <модель.fbx|.glb|.obj> <папка вывода> [--pieces A,B,C] [--whole Имя]

  --pieces A,B  -- каждый из этих объектов (по имени) -> свой <Имя>.fbx;
  --whole Имя   -- все объекты вместе одним <Имя>.fbx (например, целый рыночный прилавок);
  --rotx 90     -- повернуть вокруг X (пак сделан «Y вверх» и в Blender лежит на боку -- мебель Gothic);
  без ключей    -- каждый меш -> свой FBX.

У каждого FBX: трансформации применены, низ -- на нуле, середина по XY -- в нуле (в Unity -- ставь прямо на землю).
Материалы переименовываются в имя своей картинки (Walls.png -> материал Walls), сами картинки копируются в
<папка вывода>/Textures -- Level3Tool собирает по этим именам URP-материалы.
"""
import os
import shutil
import sys

import bpy
import mathutils

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
pieces, whole = None, None
if "--pieces" in argv:
    pieces = argv[argv.index("--pieces") + 1].split(",")
if "--whole" in argv:
    whole = argv[argv.index("--whole") + 1]
rotx = float(argv[argv.index("--rotx") + 1]) if "--rotx" in argv else 0.0
os.makedirs(os.path.join(out, "Textures"), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
ext = src.lower().rsplit(".", 1)[-1]
if ext in ("glb", "gltf"):
    bpy.ops.import_scene.gltf(filepath=src)
elif ext == "obj":
    bpy.ops.wm.obj_import(filepath=src)
else:
    bpy.ops.import_scene.fbx(filepath=src)

# материалы -> имя картинки; картинки -> Textures/
for m in bpy.data.materials:
    if not m.node_tree:
        continue
    for n in m.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image:
            path = bpy.path.abspath(n.image.filepath)
            base = os.path.splitext(os.path.basename(path or n.image.name))[0]
            if os.path.isfile(path):
                shutil.copy(path, os.path.join(out, "Textures", os.path.basename(path)))
            elif n.image.packed_file:
                n.image.filepath_raw = os.path.join(out, "Textures", base + ".png")
                n.image.file_format = "PNG"
                n.image.save()
            m.name = base
            break

meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]


def bake(objs):
    """Применить трансформации (с учётом родителей) и поставить группу низом на ноль, серединой -- в ноль."""
    for o in objs:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if rotx:
        import math
        for o in objs:
            o.data.transform(mathutils.Matrix.Rotation(math.radians(rotx), 4, "X"))
    pts = [v.co for o in objs for v in o.data.vertices]
    mn = mathutils.Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = mathutils.Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    shift = mathutils.Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    for o in objs:
        o.data.transform(mathutils.Matrix.Translation(-shift))
    print("size", tuple(round(v, 2) for v in (mx - mn)))


def export(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(out, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_UNITS", path_mode="STRIP", add_leaf_bones=False)
    print("exported", name)


# пустышки-родители (кости сундука и т.п.) -- не нужны
for o in list(bpy.context.scene.objects):
    if o.type != "MESH":
        for c in o.children:
            mw = c.matrix_world.copy()
            c.parent = None
            c.matrix_world = mw

if whole:
    bake(meshes)
    export(meshes, whole)
else:
    want = pieces or [o.name for o in meshes]
    by_name = {o.name: o for o in meshes}
    for name in want:
        o = by_name.get(name)
        if o is None:
            print("missing", name)
            continue
        print("piece", name)
        bake([o])
        export([o], name.replace(" ", "_"))
