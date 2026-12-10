"""GLB -> FBX для Unity (Unity сам .glb не читает): каждая модель из папки -- в FBX рядом, текстуры -- PNG в Textures/.

  blender -b -P tools/blender/glb_to_fbx.py -- <папка с .glb> [<папка для .fbx>]

Без второго аргумента FBX кладутся в <папка>/FBX. Повторный запуск перезаписывает.
"""
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
src = os.path.abspath(argv[0])
dst = os.path.abspath(argv[1]) if len(argv) > 1 else os.path.join(src, "FBX")
tex_dir = os.path.join(dst, "Textures")
os.makedirs(tex_dir, exist_ok=True)

done = 0
for name in sorted(os.listdir(src)):
    if not name.lower().endswith(".glb"):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(src, name))
    # текстуры из .glb -- отдельными PNG (Unity найдёт их по имени и привяжет к материалам)
    for img in bpy.data.images:
        if img.size[0] == 0 or img.type != "IMAGE":
            continue
        base = bpy.path.clean_name(img.name).rsplit(".", 1)[0] or "texture"
        path = os.path.join(tex_dir, base + ".png")
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        if img.packed_file:
            img.unpack(method="REMOVE")
        img.filepath = path
    out = os.path.join(dst, os.path.splitext(name)[0] + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=False,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        path_mode="RELATIVE",
        embed_textures=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
    )
    done += 1
    print("converted:", name)

print(f"GLB->FBX: {done} files -> {dst}")
