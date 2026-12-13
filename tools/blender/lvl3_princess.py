"""Принцесса Тето (Lvl3_Tower) -> TetoPrincess.fbx для Unity.

Исходник -- «Kasane Teto PSP (With Bones)» (glb со Sketchfab, zHairezt, CC-BY-4.0): 11 мешей на скелете из 184 костей
(MMD, японские имена костей в файле испорчены -- кости ищем по номеру в конце имени: «..._029» и т.п.), материалы --
без света (KHR_materials_unlit), три маленькие картинки. Анимаций нет, поза -- T.

Здесь: ступни -- в начале координат, лицом к -Y (в Unity -- вперёд), рост 1 м (масштаб -- в сцене); картинки ->
Textures/TetoPrincess_<материал>.png. Анимации (по ключам): Idle (стоит, дышит; петля), Scared (в клетке: руки к лицу,
дрожит; петля), Cheer (свободна: руки вверх, машет; петля).

Запуск (Blender 4+/5):
  blender -b --factory-startup --python tools/blender/lvl3_princess.py -- <kasane_teto_psp_with_bones.glb> <выход>
"""
import math
import os
import re
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

args = sys.argv[sys.argv.index("--") + 1:]
GLB, OUT = args[:2]
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)
PREFIX = "TetoPrincess"


def clean(name):
    return re.sub(r"[^A-Za-z0-9_]+", "_", name).strip("_")


def only(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GLB)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = [o for o in bpy.data.objects if o.type == "MESH" and o.parent == arm]
# В файле меши и покой скелета лежат «на боку» далеко от нуля, а стоит она за счёт позы костей (узлы glTF).
# Запечь: меш -- как видно сейчас (модификатор применить), текущая поза -- новый покой, модификатор -- заново.
for o in body:
    only(o)
    for mod in [m for m in o.modifiers if m.type == "ARMATURE"]:
        bpy.ops.object.modifier_apply(modifier=mod.name)
only(arm)
bpy.ops.object.mode_set(mode="POSE")
bpy.ops.pose.select_all(action="SELECT")
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode="OBJECT")
for o in [arm] + body:
    mw = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = mw
for o in list(bpy.data.objects):                         # лишнее: сфера, свет, камера, пустышки
    if o is not arm and o not in body:
        bpy.data.objects.remove(o, do_unlink=True)
for o in [arm] + body:
    o.animation_data_clear()
    only(o)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# картинки: материал -> Textures/TetoPrincess_<материал>.png
for m in list(bpy.data.materials):
    img = None
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image:
                img = n.image
                break
    m.name = PREFIX + "_" + clean(m.name)
    if img is not None and img.size[0] > 0:
        copy = img.copy()
        copy.filepath_raw = os.path.join(TEX, m.name + ".png")
        copy.file_format = "PNG"
        copy.save()
        print("TEX", m.name, tuple(copy.size))

# ступни в 0, рост 1, лицом к -Y (в файле она уже смотрит в -Y)
dg = bpy.context.evaluated_depsgraph_get()
pts = [o.matrix_world @ v.co for o in body for v in o.data.vertices]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
height = hi.z - lo.z
M = Matrix.Scale(1.0 / height, 4) @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z)))
for o in body:
    o.data.transform(M)
only(arm)
bpy.ops.object.mode_set(mode="EDIT")
for eb in arm.data.edit_bones:
    eb.transform(M, scale=True, roll=True)
bpy.ops.object.mode_set(mode="OBJECT")
for o in body:
    o.parent = arm
    mod = next((m for m in o.modifiers if m.type == "ARMATURE"), None) or o.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    o.name = o.active_material.name if o.active_material else o.name
arm.name = "TetoRig"
print("SIZE", tuple(round(v / height, 3) for v in (hi - lo)), "height src", round(height, 3))


# ---------------------------------------------------------------- кости по номеру в конце имени
def bone(suffix):
    for b in arm.data.bones:
        if b.name.endswith(suffix):
            return b.name
    raise KeyError(suffix)


def mirror(name):
    """Кость с другой стороны: зеркальная голова (x -> -x)."""
    b = arm.data.bones[name]
    want = Vector((-b.head_local.x, b.head_local.y, b.head_local.z))
    side = ".R" if ".L" in name else ".L"
    best = min((c for c in arm.data.bones if side in c.name), key=lambda c: (c.head_local - want).length)
    return best.name


UPPER = [bone("_017"), bone("2_018"), bone("3_019")]
NECK, HEAD = bone("_020"), bone("_021")
LOWER = bone("_05")
SHOULDER_L, ARM_L, ELBOW_L, WRIST_L = bone(".L_028"), bone(".L_029"), bone(".L_031"), bone(".L_033")
SHOULDER_R, ARM_R, ELBOW_R, WRIST_R = (mirror(n) for n in (SHOULDER_L, ARM_L, ELBOW_L, WRIST_L))
LEG_L, KNEE_L = bone(".L_06"), bone(".L_07")
LEG_R, KNEE_R = mirror(LEG_L), mirror(KNEE_L)
for n in (ARM_L, ARM_R, ELBOW_L, ELBOW_R, WRIST_L, WRIST_R, LEG_R):
    print("BONE", n.encode("unicode_escape").decode()[-12:], tuple(round(v, 3) for v in arm.data.bones[n].head_local))

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)


def key_pose(frame, spec):
    """Поза: {кость: [(ось модели, градусы), ...]} -- поворот кости в осях модели ПОВЕРХ того, что ей досталось от
    родителя (рука вниз -- и предплечье, кисть идут за ней; потом локоть сгибается в осях модели). Ключ всем костям."""
    world = {}
    for b in arm.data.bones:                              # родители раньше детей
        w = world[b.parent.name] if b.parent else Quaternion()
        q = Quaternion()
        for axis, deg in spec.get(b.name, []):
            q = Quaternion(Vector(axis), math.radians(deg)) @ q
        world[b.name] = q @ w
    for pb in arm.pose.bones:
        b = pb.bone
        wp = world[b.parent.name] if b.parent else Quaternion()
        rq = b.matrix_local.to_quaternion()
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = rq.inverted() @ (wp.inverted() @ world[b.name]) @ rq
        pb.location = (0.0, 0.0, 0.0)
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        pb.keyframe_insert("location", frame=frame)


def merge(*parts):
    out = {}
    for p in parts:
        for k, v in p.items():
            out.setdefault(k, []).extend(v)
    return out


# Лицом к -Y, левая сторона -- +X, верх -- +Z. В покое руки -- в стороны и чуть вниз (~30 градусов).
#   рука вниз: левая -- +Y, правая -- -Y;  вперёд (к -Y): вокруг X минус;  корпус / голова вперёд: вокруг X плюс.
def arms(down=55.0, fwd=0.0, elbow=0.0, inward=0.0, l=None, r=None):
    """down -- опустить из покоя (минус -- поднять), fwd -- вперёд, elbow -- согнуть локоть вперёд-вверх,
    inward -- предплечья к середине."""
    def side(sign, d, f, e, i):
        return {
            ARM_L if sign > 0 else ARM_R: [(Y, sign * d), (X, -f)],
            ELBOW_L if sign > 0 else ELBOW_R: [(X, -e), (Z, -sign * i)],
        }
    return merge(side(1, *(l or (down, fwd, elbow, inward))), side(-1, *(r or (down, fwd, elbow, inward))))


def torso(bend=0.0, head=0.0, tilt=0.0, turn=0.0):
    s = {UPPER[1]: [(X, bend)], NECK: [(X, head * 0.4)], HEAD: [(X, head * 0.6), (Y, tilt)]}
    if turn:
        s[UPPER[0]] = [(Z, turn)]
    return s


def legs(bend=0.0):
    """Присесть: бёдра вперёд, голени назад."""
    return {LEG_L: [(X, -bend)], LEG_R: [(X, -bend)], KNEE_L: [(X, bend * 2.0)], KNEE_R: [(X, bend * 2.0)]}


ACTIONS = {
    # стоит, дышит, чуть покачивается; руки сложены перед собой
    "Idle": [
        (0, merge(arms(56, 12, 55, 35), torso(0, 3, 0))),
        (24, merge(arms(54, 14, 60, 38), torso(2, 6, 3))),
        (48, merge(arms(56, 12, 55, 35), torso(0, 3, 0))),
    ],
    # в клетке: кулачки к лицу, съёжилась, дрожит
    "Scared": [
        (0, merge(arms(50, 22, 135, 40), torso(12, 14, -4), legs(10))),
        (4, merge(arms(52, 24, 140, 42), torso(14, 16, 4), legs(11))),
        (8, merge(arms(50, 22, 135, 40), torso(12, 14, -4), legs(10))),
        (12, merge(arms(52, 24, 140, 42), torso(14, 16, 4), legs(11))),
        (16, merge(arms(50, 22, 135, 40), torso(12, 14, -4), legs(10))),
    ],
    # свободна: руки вверх, машет, голова запрокинута
    "Cheer": [
        (0, merge(arms(l=(-95, 10, 15, 0), r=(-95, 10, 15, 0)), torso(-6, -10, 6))),
        (6, merge(arms(l=(-80, 20, 50, 10), r=(-110, 0, 0, 0)), torso(-8, -12, -6), legs(5))),
        (12, merge(arms(l=(-95, 10, 15, 0), r=(-95, 10, 15, 0)), torso(-6, -10, 6))),
        (18, merge(arms(l=(-110, 0, 0, 0), r=(-80, 20, 50, 10)), torso(-8, -12, -6), legs(5))),
        (24, merge(arms(l=(-95, 10, 15, 0), r=(-95, 10, 15, 0)), torso(-6, -10, 6))),
    ],
}

bpy.context.scene.render.fps = 24
arm.animation_data_create()
for name, keys in ACTIONS.items():
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    for frame, spec in keys:
        key_pose(frame, spec)
    print("ACTION", name, tuple(act.frame_range))
arm.animation_data.action = bpy.data.actions["Idle"]

only(arm)
for o in body:
    o.select_set(True)
path = os.path.join(OUT, "TetoPrincess.fbx")
bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "ARMATURE"}, apply_unit_scale=True,
                         bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP", add_leaf_bones=False,
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
print("FBX", path, [o.name for o in body], "bones", len(arm.data.bones))
if len(args) > 2:                                         # проверка: снимки поз
    bpy.ops.wm.save_as_mainfile(filepath=args[2])
