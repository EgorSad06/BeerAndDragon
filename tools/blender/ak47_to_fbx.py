"""АК-47 из архива (ak_glb.glb + AK.png) -> FBX для Unity и иконка для инвентаря.

  blender -b -P tools/blender/ak47_to_fbx.py -- <ak_glb.glb> <AK.png> <папка вывода>

  - в .glb лишние куски пистолета (Glock_*) и пустышки -- выкинуть;
  - детали остаются отдельными (Unity ищет AK_Barrel -- ствол и AK_Mag -- магазин: при перезарядке он отъезжает);
  - автомат кладётся стволом в -Y Блендера (в Unity -- вперёд, +Z), длиной 1 м, центр -- у пистолетной рукоятки;
  - рядом: AK.png (текстура), ak47_icon.png (вид сбоку 256x128 на прозрачном фоне).
"""
import os
import shutil
import sys

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
glb, png, dst = (os.path.abspath(a) for a in argv[:3])
os.makedirs(dst, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
for o in list(bpy.data.objects):
    if o.type != "MESH" or o.name.lower().startswith("glock"):
        bpy.data.objects.remove(o, do_unlink=True)
parts = [o for o in bpy.data.objects if o.type == "MESH"]

# запечь мировые преобразования в меши, родителей убрать
for o in parts:
    mw = o.matrix_world.copy()
    o.parent = None
    o.data.transform(mw)
    o.matrix_world = Matrix.Identity(4)

pts = [v.co for o in parts for v in o.data.vertices]
lo = Vector([min(p[i] for p in pts) for i in range(3)])
hi = Vector([max(p[i] for p in pts) for i in range(3)])
length = hi.x - lo.x
grip = next(o for o in parts if o.name.lower() == "ak_grip")
gp = [v.co for v in grip.data.vertices]
pivot = Vector((sum(p.x for p in gp) / len(gp), 0.0, max(p.z for p in gp)))
k = 1.0 / length
# ствол был в -X: поворот -90 вокруг Z -> ствол в -Y
fix = Matrix.Rotation(-1.5707963, 4, "Z") @ Matrix.Scale(k, 4) @ Matrix.Translation(-pivot)
for o in parts:
    o.data.transform(fix)
    o.data.update()

# материал -- один, с картинкой (имя AK: Unity берёт свой материал)
shutil.copyfile(png, os.path.join(dst, "AK.png"))
for o in parts:
    for m in o.data.materials:
        if m is not None:
            m.name = "AK"

bpy.ops.export_scene.fbx(
    filepath=os.path.join(dst, "ak47.fbx"),
    use_selection=False,
    object_types={"MESH"},
    axis_forward="-Z",
    axis_up="Y",
    apply_unit_scale=True,
    bake_space_transform=True,
    path_mode="STRIP",
    embed_textures=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
)
print("ak47.fbx ->", dst, "parts", len(parts), "length was", round(length, 3))

# иконка: вид сбоку, ствол вправо
mat = bpy.data.materials.get("AK")
mat.use_nodes = True
nodes = mat.node_tree.nodes
bsdf = next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)
if bsdf is not None:
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(dst, "AK.png"))
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs[0], bsdf.inputs[0])
scene = bpy.context.scene
cam = bpy.data.objects.new("IconCam", bpy.data.cameras.new("IconCam"))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type = "ORTHO"
pts = [v.co for o in parts for v in o.data.vertices]
lo = Vector([min(p[i] for p in pts) for i in range(3)])
hi = Vector([max(p[i] for p in pts) for i in range(3)])
mid = (lo + hi) * 0.5
cam.data.ortho_scale = (hi.y - lo.y) * 1.06
cam.location = (lo.x - 2.0, mid.y, mid.z)               # с -X: ствол (-Y) смотрит вправо
cam.rotation_euler = (1.5707963, 0.0, -1.5707963)
sun = bpy.data.objects.new("IconSun", bpy.data.lights.new("IconSun", "SUN"))
scene.collection.objects.link(sun)
sun.rotation_euler = (0.9, 0.3, -1.2)
sun.data.energy = 4.0
scene.world = bpy.data.worlds.new("IconWorld")
scene.world.color = (0.55, 0.55, 0.55)
scene.render.engine = "BLENDER_EEVEE"
scene.render.film_transparent = True
scene.render.resolution_x = 256
scene.render.resolution_y = 128
scene.render.filepath = os.path.join(dst, "ak47_icon.png")
bpy.ops.render.render(write_still=True)
print("icon ->", scene.render.filepath)
