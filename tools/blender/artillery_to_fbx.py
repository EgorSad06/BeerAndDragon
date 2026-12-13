"""Пушки Первой мировой (ww1_artillery.glb, Sketchfab) -> два FBX для Unity, по пушке в файле.

  blender -b -P tools/blender/artillery_to_fbx.py -- <ww1_artillery.glb> <папка Unity> [<превью.png>]

В .glb две пушки (V1, V2): каждая -- в свой FBX (Artillery_V1.fbx, Artillery_V2.fbx), центр -- середина по полу,
низ колёс -- на нуле. Текстуры 4K ужимаются до 1024 (PS1-вид, и репозиторий не пухнет) и ложатся в Textures/:
<материал>_BaseColor, _MetalRough (glTF: G -- шероховатость, B -- металл), _Normal. Материалы в Unity собирает
Level3Tool. С третьим аргументом -- картинка сверху (куда смотрит ствол).
"""
import os
import sys

import bpy
import mathutils

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = os.path.abspath(argv[0]), os.path.abspath(argv[1])
preview = argv[2] if len(argv) > 2 else None
tex_dir = os.path.join(dst, "Textures")
os.makedirs(tex_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)

ROLES = {"Base Color": "BaseColor", "Separate Color": "MetalRough", "Normal Map": "Normal"}
for m in bpy.data.materials:
    if not m.use_nodes:
        continue
    for n in m.node_tree.nodes:
        if n.type != "TEX_IMAGE" or n.image is None:
            continue
        role = next((ROLES[l.to_node.name if l.to_node.name in ROLES else l.to_socket.name]
                     for l in n.outputs[0].links if l.to_socket.name in ROLES or l.to_node.name in ROLES), None)
        if role is None:
            role = next((ROLES.get(l.to_node.type == "SEPARATE_COLOR" and "Separate Color" or l.to_node.type == "NORMAL_MAP" and "Normal Map" or l.to_socket.name)
                         for l in n.outputs[0].links), "Tex")
        img = n.image
        if img.size[0] > 1024:
            img.scale(1024, 1024)
        path = os.path.join(tex_dir, f"{m.name}_{role}.png")
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        print("texture:", os.path.basename(path))

meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in meshes:
    # в мировые координаты, без родителей
    mw = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = mw
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # в модели пушки стоят наискосок: главная ось (по вершинам) -> вдоль +Y Blender, дуло (выше хобота) -- вперёд
    import math
    pts = [v.co for v in o.data.vertices]
    cx = sum(v.x for v in pts) / len(pts)
    cy = sum(v.y for v in pts) / len(pts)
    sxx = sum((v.x - cx) ** 2 for v in pts)
    syy = sum((v.y - cy) ** 2 for v in pts)
    sxy = sum((v.x - cx) * (v.y - cy) for v in pts)
    ang = 0.5 * math.atan2(2 * sxy, sxx - syy)          # угол главной оси от +X
    rot = mathutils.Matrix.Rotation(math.pi / 2 - ang, 4, "Z")
    o.data.transform(rot)
    ys = sorted(o.data.vertices, key=lambda v: v.co.y)
    k = max(1, len(ys) // 20)
    if sum(v.co.z for v in ys[:k]) > sum(v.co.z for v in ys[-k:]):   # высокий конец -- дуло -- должен быть на +Y
        o.data.transform(mathutils.Matrix.Rotation(math.pi, 4, "Z"))
    vs = [v.co for v in o.data.vertices]
    mn = mathutils.Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = mathutils.Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    off = mathutils.Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    o.data.transform(mathutils.Matrix.Translation(-off))
    print("mesh:", o.name, "size", tuple(round(v, 2) for v in (mx - mn)))

for o in meshes:
    mat = o.data.materials[0].name if o.data.materials else ""
    name = "Artillery_V2" if "V2" in mat else "Artillery_V1"
    o.name = name
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(dst, name + ".fbx"),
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
    print("exported:", name)

if preview:
    for i, o in enumerate(meshes):
        o.location.x = i * 4.0
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    bpy.context.scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 10
    cam.location = (2, 0, 20)
    bpy.context.scene.camera = cam
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.resolution_x = sc.render.resolution_y = 600
    sc.display.shading.color_type = "TEXTURE"
    sc.render.filepath = preview
    bpy.ops.render.render(write_still=True)
