"""Модели финального боя (Lvl3_Tower) -> FBX для Unity (glTF Unity сам не читает).

  Wendigo.fbx  -- «горбатый» Вендиго (W3 из Criaturas.fbx) на своём скелете (W3.001, веса -- из файла): ноги -- в начале
                  координат, лицом к -Y (в Unity -- вперёд), рост 1 м (масштаб -- в сцене); текстура W3.png.
                  Анимации (собраны здесь по ключам): Idle, Fly (петли), Cast (плевок огнём), Slam (удар с прыжка), Roar.
  Apache.fbx   -- вертолёт AH-64D (glb со Sketchfab): меши по материалам, длина 1 м, центр -- в начале координат,
                  носом к -Y; лопасти -- отдельно: MainRotor (центр -- во втулке, крутится вокруг Z) и TailRotor
                  (вокруг X).
  Javelin.fbx  -- FGM-148: «Launcher» (труба с прицелом) и «Missile» (ракета), кости запечены; длина трубы 1 м.
  TetoPear.fbx -- «Тето-груша» (glTF со Sketchfab, BluCat, CC-BY-4.0): 26 тыс. треугольников (прореживание рвёт её по
                  швам UV), высота 1, центр -- в начале координат, лицо -- примерно к -Y.
Картинки -- в Textures/ рядом, имя = имя материала (Unity-сборщик Level3TowerBoss.cs берёт их по имени).

Запуск (Blender 4+/5):
  blender -b --factory-startup --python tools/blender/lvl3_boss_models.py -- <Criaturas.fbx> <папка с W3.png> <apache.glb> <javelin.glb> <выход> <teto_pear/scene.gltf>
"""
import math
import os
import re
import shutil
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

args = sys.argv[sys.argv.index("--") + 1:]
CRIATURAS, CRIATURAS_DIR, APACHE, JAVELIN, OUT, PEAR = args[:6]
ONLY = set(args[6].split(",")) if len(args) > 6 else {"wendigo", "apache", "javelin", "pear"}
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def clean(name):
    return re.sub(r"[^A-Za-z0-9_]+", "_", name).strip("_")


def save_textures(prefix, max_size=1024):
    """Картинка базового цвета каждого материала -> Textures/<prefix>_<материал>.png; материал переименовать так же."""
    for m in list(bpy.data.materials):              # список заранее: переименование меняет порядок в bpy.data
        if not m.use_nodes or m.name.startswith(prefix + "_"):
            continue
        img = None
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                link = n.inputs["Base Color"].links
                if link and link[0].from_node.type == "TEX_IMAGE":
                    img = link[0].from_node.image
        if img is None:
            for n in m.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    img = n.image
                    break
        name = prefix + "_" + clean(m.name)
        m.name = name
        if img is None or img.size[0] == 0:
            continue
        copy = img.copy()
        if max(copy.size) > max_size:
            k = max_size / max(copy.size)
            copy.scale(max(1, int(copy.size[0] * k)), max(1, int(copy.size[1] * k)))
        copy.filepath_raw = os.path.join(TEX, name + ".png")
        copy.file_format = "PNG"
        copy.save()
        print("TEX", name, tuple(copy.size))


def meshes():
    return [o for o in bpy.data.objects if o.type == "MESH"]


def bounds(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in objs:
        ev = o.evaluated_get(dg)
        pts += [ev.matrix_world @ Vector(c) for c in ev.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def bake(objs, m):
    """Применить к мешам матрицу m (в мировых координатах) и обнулить их трансформ."""
    for o in objs:
        o.data.transform(m @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)


def export(path, objs, anim=False):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    kinds = {"MESH", "ARMATURE"} if anim else {"MESH"}
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types=kinds, apply_unit_scale=True,
                             bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP", add_leaf_bones=False,
                             bake_anim=anim, bake_anim_use_all_actions=anim, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    print("FBX", path, [o.name for o in objs])


def detach(objs):
    for o in objs:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw


# ---------------------------------------------------------------- Вендиго
def only(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def key_pose(arm, frame, spec):
    """Поза: {кость: [(ось в координатах модели, градусы), ...]} -- повороты относительно позы покоя; ключ всем костям."""
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        q = Quaternion()
        inv = pb.bone.matrix_local.to_3x3().inverted()
        for axis, deg in spec.get(pb.name, []):
            q = q @ Quaternion((inv @ Vector(axis)).normalized(), math.radians(deg))
        pb.rotation_quaternion = q
        pb.location = (0.0, 0.0, 0.0)
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        pb.keyframe_insert("location", frame=frame)


X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
# кости (лицом к -Y, слева -- +X): позвоночник Bone..Bone.003, шея Bone.004, голова Bone.005, челюсть Bone.006,
# язык Bone.039-041; левая рука Bone.007 (плечо), .008 (предплечье), .009/.010 (кисть); правая -- Bone.021-024;
# ноги -- Bone.035/.036/.042 и Bone.037/.038/.043. +X -- наклон вперёд (вниз), руку вперёд -- минус X.
SPINE, NECK, HEAD, JAW = "Bone.002", "Bone.004", "Bone.005", "Bone.006"
LARM, LFORE, RARM, RFORE = "Bone.007", "Bone.008", "Bone.021", "Bone.022"
LTHIGH, LSHIN, RTHIGH, RSHIN = "Bone.035", "Bone.036", "Bone.037", "Bone.038"


def arms(fwd=0.0, out=0.0, elbow=0.0):
    """Обе руки: вперёд (+) / назад, в стороны (+), локти согнуть (+)."""
    return {LARM: [(X, -fwd), (Y, -out)], RARM: [(X, -fwd), (Y, out)],
            LFORE: [(X, -elbow)], RFORE: [(X, -elbow)]}


def pose(*parts):
    d = {}
    for p in parts:
        for k, v in p.items():
            d.setdefault(k, []).extend(v)
    return d


def body(spine=0.0, neck=0.0, head=0.0, jaw=0.0, turn=0.0):
    return {SPINE: [(X, spine)], "Bone.003": [(X, spine * 0.6)], NECK: [(X, neck)], HEAD: [(X, head), (Z, turn)], JAW: [(X, jaw)]}


def legs(fold=0.0, knee=0.0):
    return {LTHIGH: [(X, fold)], RTHIGH: [(X, fold)], LSHIN: [(X, knee)], RSHIN: [(X, knee)]}


ACTIONS = {
    "Idle": [(0, pose(body(), arms())),
             (24, pose(body(spine=4, neck=-5, head=3, jaw=8, turn=6), arms(fwd=8, out=4, elbow=6))),
             (48, pose(body(), arms()))],
    "Fly": [(0, pose(body(spine=6, neck=-14, head=-6, jaw=6), arms(fwd=10, out=75, elbow=10), legs(55, 45))),
            (12, pose(body(spine=10, neck=-10, head=-4, jaw=12), arms(fwd=20, out=15, elbow=30), legs(45, 55))),
            (24, pose(body(spine=6, neck=-14, head=-6, jaw=6), arms(fwd=10, out=75, elbow=10), legs(55, 45)))],
    "Cast": [(0, pose(body(), arms())),
             (8, pose(body(spine=-14, neck=-25, head=-15, jaw=20), arms(fwd=-25, out=45, elbow=40))),
             (12, pose(body(spine=16, neck=10, head=6, jaw=45), arms(fwd=55, out=20, elbow=5))),
             (20, pose(body(spine=12, neck=6, head=4, jaw=40), arms(fwd=50, out=20, elbow=5)))],
    "Slam": [(0, pose(body(), arms())),
             (10, pose(body(spine=-18, neck=-22, head=-12, jaw=35), arms(fwd=150, out=10, elbow=20), legs(25, 35))),
             (16, pose(body(spine=28, neck=12, head=8, jaw=25), arms(fwd=45, out=15, elbow=0), legs(-10, 10))),
             (28, pose(body(spine=24, neck=10, head=6, jaw=15), arms(fwd=40, out=15, elbow=5)))],
    "Roar": [(0, pose(body(), arms())),
             (10, pose(body(spine=-10, neck=-28, head=-18, jaw=50), arms(fwd=15, out=60, elbow=35))),
             (20, pose(body(spine=-8, neck=-30, head=-16, jaw=55, turn=-5), arms(fwd=18, out=65, elbow=40))),
             (28, pose(body(spine=-10, neck=-28, head=-18, jaw=50, turn=5), arms(fwd=15, out=60, elbow=35))),
             (36, pose(body(), arms()))],
}


def wendigo():
    reset()
    bpy.ops.import_scene.fbx(filepath=CRIATURAS)
    for name in ("W", "W.001", "W2", "W2.001"):
        o = bpy.data.objects.get(name)
        if o:
            bpy.data.objects.remove(o, do_unlink=True)
    w = bpy.data.objects["W3"]
    arm = bpy.data.objects["W3.001"]
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    for o in (w, arm):
        o.animation_data_clear()
        only(o)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    w.name = "Wendigo"
    arm.name = "WendigoRig"
    lo, hi = bounds([w])
    height = hi.z - lo.z
    # лицом к -Y: в Criaturas он смотрит в +X -- повернуть на -90 вокруг Z; ступни -- в 0, рост -- 1
    m = Matrix.Scale(1.0 / height, 4) @ Matrix.Rotation(-math.pi / 2, 4, "Z") @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z)))
    w.data.transform(m)
    only(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    for eb in list(arm.data.edit_bones):
        if eb.name.endswith("_end"):
            arm.data.edit_bones.remove(eb)
    for eb in arm.data.edit_bones:
        eb.transform(m, scale=True, roll=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    w.parent = arm
    mod = w.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    for mat in bpy.data.materials:
        mat.name = "Wendigo"
    for slot in w.material_slots:
        slot.material = bpy.data.materials["Wendigo"]
    # анимации
    scene = bpy.context.scene
    scene.render.fps = 24
    arm.animation_data_create()
    for name, keys in ACTIONS.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        arm.animation_data.action = act
        for frame, spec in keys:
            key_pose(arm, frame, spec)
        print("ACTION", name, act.frame_range[:])
    arm.animation_data.action = bpy.data.actions["Idle"]
    export(os.path.join(OUT, "Wendigo.fbx"), [arm, w], anim=True)
    shutil.copyfile(os.path.join(CRIATURAS_DIR, "W3.png"), os.path.join(TEX, "Wendigo.png"))


if "wendigo" in ONLY:
    wendigo()

# ---------------------------------------------------------------- вертолёт
def part_box(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    return o


def pivot(o, at):
    """Центр объекта -> точка at (вершины сдвинуть, объект поставить туда)."""
    o.data.transform(Matrix.Translation(-at))
    o.matrix_world = Matrix.Translation(at)


def apache():
    reset()
    bpy.ops.import_scene.gltf(filepath=APACHE)
    objs = meshes()
    detach(objs)
    save_textures("Apache")
    lo, hi = bounds(objs)
    size = hi - lo
    length = max(size.x, size.y)
    # нос у него -- в +X: повернуть носом в -Y (в Unity -- вперёд)
    m = Matrix.Scale(1.0 / length, 4) @ Matrix.Rotation(-math.pi / 2, 4, "Z") @ Matrix.Translation(-(lo + hi) / 2)
    bake(objs, m)
    print("APACHE size", tuple(round(v / length, 3) for v in size))
    # лопасти: разрезать на куски и узнать по месту -- несущие (тонкие, длинные, на высоте втулки), хвостовые (в хвосте, в плоскости YZ)
    for o in objs:
        only(o)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.separate(type="LOOSE")
        bpy.ops.object.mode_set(mode="OBJECT")
    main, tail, rest = [], [], {}
    for o in meshes():
        lo, hi = part_box(o)
        sz, c = hi - lo, (lo + hi) / 2
        if lo.z > 0.04 and hi.z < 0.085 and max(sz.x, sz.y) > 0.25 and sz.z < 0.03:
            main.append(o)
        elif 0.025 < c.x < 0.06 and 0.33 < c.y < 0.51 and -0.02 < c.z < 0.08 and max(sz.y, sz.z) < 0.08:
            tail.append(o)   # лопасти и втулка сбоку от киля (сам киль -- по оси, x ~ 0 -- не крутится)
        else:
            rest.setdefault(o.active_material.name if o.active_material else "Body", []).append(o)
    print("ROTOR parts main", len(main), "tail", len(tail))
    for name, parts in rest.items():
        join(parts, name)
    out = [o for o in meshes()]
    if main:
        lo, hi = bounds(main)
        hub = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2))
        r = join(main, "MainRotor")
        pivot(r, hub)
        print("MAIN hub", tuple(round(v, 4) for v in hub), "span", round(hi.x - lo.x, 3), round(hi.y - lo.y, 3))
    if tail:
        lo, hi = bounds(tail)
        hub = (lo + hi) / 2
        r = join(tail, "TailRotor")
        pivot(r, hub)
        print("TAIL hub", tuple(round(v, 4) for v in hub))
    export(os.path.join(OUT, "Apache.fbx"), meshes())


if "apache" in ONLY:
    apache()

# ---------------------------------------------------------------- Джавелин
def javelin():
    reset()
    bpy.ops.import_scene.gltf(filepath=JAVELIN)
    for o in list(bpy.data.objects):
        if o.name == "Icosphere" or (o.type == "MESH" and o.active_material and "reflection" in o.active_material.name):
            bpy.data.objects.remove(o, do_unlink=True)
    dg = bpy.context.evaluated_depsgraph_get()
    parts = []
    for o in meshes():                                  # запечь кости: меш как он есть в позе
        ev = o.evaluated_get(dg)
        me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
        n = bpy.data.objects.new(o.name + "_baked", me)
        bpy.context.scene.collection.objects.link(n)
        n.matrix_world = o.matrix_world.copy()
        parts.append((n, o.active_material.name if o.active_material else ""))
    for o in list(bpy.data.objects):
        if not o.name.endswith("_baked"):
            bpy.data.objects.remove(o, do_unlink=True)
    save_textures("Javelin")
    missile = [o for o, mat in parts if "missile" in mat]
    tube = [o for o, mat in parts if "missile" not in mat]
    lo, hi = bounds(tube)
    size = hi - lo
    axis = max(range(3), key=lambda i: size[i])
    length = size[axis]
    # длинная ось трубы -> -Y (в Unity -- вперёд), длина 1
    rot = Matrix.Identity(4)
    if axis == 0:
        rot = Matrix.Rotation(-math.pi / 2, 4, "Z")
    elif axis == 2:
        rot = Matrix.Rotation(math.pi / 2, 4, "X")
    m = Matrix.Scale(1.0 / length, 4) @ rot @ Matrix.Translation(-(lo + hi) / 2)
    bake(tube + missile, m)
    bpy.ops.object.select_all(action="DESELECT")
    for o in tube:
        o.select_set(True)
    bpy.context.view_layer.objects.active = tube[0]
    bpy.ops.object.join()
    launcher = bpy.context.view_layer.objects.active
    launcher.name = "Launcher"
    if missile:
        bpy.ops.object.select_all(action="DESELECT")
        for o in missile:
            o.select_set(True)
        bpy.context.view_layer.objects.active = missile[0]
        bpy.ops.object.join()
        bpy.context.view_layer.objects.active.name = "Missile"
    print("JAVELIN axis", axis, "length", round(length, 3), "polys", sum(len(o.data.polygons) for o in meshes()))
    export(os.path.join(OUT, "Javelin.fbx"), meshes())


if "javelin" in ONLY:
    javelin()


# ---------------------------------------------------------------- Тето-груша
def pear():
    reset()
    bpy.ops.import_scene.gltf(filepath=PEAR)
    objs = meshes()
    detach(objs)
    save_textures("TetoPear")
    for m in bpy.data.materials:                       # материал без картинки -- картинка его цвета (4x4)
        if not os.path.exists(os.path.join(TEX, m.name + ".png")) and m.use_nodes:
            col = (0.4, 0.6, 0.2, 1.0)
            for n in m.node_tree.nodes:
                if n.type == "BSDF_PRINCIPLED":
                    col = tuple(n.inputs["Base Color"].default_value)
            img = bpy.data.images.new(m.name, 4, 4)
            img.pixels = list(col) * 16
            img.filepath_raw = os.path.join(TEX, m.name + ".png")
            img.file_format = "PNG"
            img.save()
            print("TEX color", m.name, tuple(round(c, 2) for c in col))
    lo, hi = bounds(objs)
    height = hi.z - lo.z
    m = Matrix.Scale(1.0 / height, 4) @ Matrix.Translation(-(lo + hi) / 2)
    bake(objs, m)
    for o in objs:
        o.name = o.active_material.name if o.active_material else o.name
    print("PEAR polys", sum(len(o.data.polygons) for o in objs), "size", tuple(round(v / height, 3) for v in (hi - lo)))
    export(os.path.join(OUT, "TetoPear.fbx"), objs)


if "pear" in ONLY:
    pear()
