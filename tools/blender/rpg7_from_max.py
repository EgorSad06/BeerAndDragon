"""РПГ-7 из 3ds Max (.max) -> FBX для Unity + текстуры цвета 1024 px. 3ds Max не нужен: файл разбирается вручную.

  blender -b -P tools/blender/rpg7_from_max.py -- <папка с RPG-7.max и *.tga> <папка для FBX>

.max -- составной OLE-файл; в потоке «Scene» лежит дерево блоков (uint16 тип, uint32 размер, старший бит -- «есть дети»).
Типы блоков верхнего уровня -- номера классов из потока «ClassDirectory3». У «Editable Poly» в блоке 0x08FE:
  0x0100 вершины (n, потом n x [флаги, x, y, z]),  0x011A многоугольники (n x [k, k индексов, флаги uint16,
  по флагам: 0x01 -- 4 байта, 0x08 -- материал uint16, 0x10 -- группа сглаживания uint32, 0x20 -- 8*(k-3) байт]),
  0x0128 UV-точки (n x [u, v, w]),  0x012B UV-многоугольники (k, k индексов -- по одному на многоугольник).
В файле два объекта: гранатомёт (RPG-7_C.tga) и граната (RPG-7 Rocket_C.tga). Положения узлов не читаем:
гранату вставляем хвостом в дуло сами.

FBX: «Launcher» и «Rocket» -- отдельные объекты (граната улетает), дуло -- к +Z Unity, длина гранатомёта ~0.95 м,
начало координат -- у задней рукояти (там его держит рыцарь). Повторный запуск перезаписывает.
"""
import os
import struct
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
src = os.path.abspath(argv[0])
dst = os.path.abspath(argv[1])
os.makedirs(dst, exist_ok=True)

LENGTH = 0.95                    # м -- длина трубы гранатомёта
ROCKET_IN = 80.0                 # единиц .max -- насколько хвост гранаты сидит в дуле


# ---------------------------------------------------------------- OLE (Compound File Binary)

def ole_streams(path):
    data = open(path, "rb").read()
    assert data[:8] == bytes.fromhex("d0cf11e0a1b11ae1"), "не OLE-файл"
    ss = 1 << struct.unpack_from("<H", data, 30)[0]
    nfat = struct.unpack_from("<I", data, 44)[0]
    dir_start = struct.unpack_from("<I", data, 48)[0]
    cutoff = struct.unpack_from("<I", data, 56)[0]
    minifat_start = struct.unpack_from("<I", data, 60)[0]
    difat = struct.unpack_from("<109I", data, 76)

    def sec(i):
        return data[(i + 1) * ss:(i + 2) * ss]

    fat = []
    for s in difat[:nfat]:
        fat += struct.unpack("<%dI" % (ss // 4), sec(s))

    def chain(s):
        out = []
        while s < 0xFFFFFFFA:
            out.append(s)
            s = fat[s]
        return out

    dirdata = b"".join(sec(s) for s in chain(dir_start))
    entries = []
    for i in range(len(dirdata) // 128):
        e = dirdata[i * 128:(i + 1) * 128]
        nl = struct.unpack_from("<H", e, 64)[0]
        start, size = struct.unpack_from("<IQ", e, 116)
        entries.append((e[:max(0, nl - 2)].decode("utf-16le"), e[66], start, size))
    mini = b"".join(sec(s) for s in chain(entries[0][2]))
    minifat = []
    for s in chain(minifat_start):
        minifat += struct.unpack("<%dI" % (ss // 4), sec(s))

    def read(start, size):
        if size < cutoff:
            out, s = b"", start
            while s < 0xFFFFFFFA:
                out += mini[s * 64:(s + 1) * 64]
                s = minifat[s]
            return out[:size]
        return b"".join(sec(s) for s in chain(start))[:size]

    return {name: read(start, size) for name, kind, start, size in entries if kind == 2}


# ---------------------------------------------------------------- блоки .max

def chunks(b, off, end):
    out = []
    while off + 6 <= end:
        t, sz = struct.unpack_from("<HI", b, off)
        h = 6
        if sz == 0:
            sz = struct.unpack_from("<Q", b, off + 6)[0]
            h = 14
            cont = bool(sz >> 63)
            sz &= (1 << 63) - 1
        else:
            cont = bool(sz >> 31)
            sz &= 0x7FFFFFFF
        if sz < h or off + sz > end:
            break
        out.append((t, cont, off + h, off + sz))
        off += sz
    return out


def class_names(cd):
    names = []
    for t, cont, s, e in chunks(cd, 0, len(cd)):
        name = ""
        for kt, kc, ks, ke in chunks(cd, s, e):
            if kt == 0x2042:
                name = cd[ks:ke].decode("utf-16le", "ignore")
        names.append(name)
    return names


def editable_polys(streams):
    sc = streams["Scene"]
    names = class_names(streams["ClassDirectory3"])
    top = chunks(sc, 0, len(sc))
    scene = chunks(sc, top[0][2], top[0][3])
    for t, cont, s, e in scene:
        if t < len(names) and names[t] == "Editable Poly":
            geo = [c for c in chunks(sc, s, e) if c[0] == 0x08FE][0]
            yield {c[0]: (c[2], c[3]) for c in chunks(sc, geo[2], geo[3])}, sc


def read_poly(blocks, sc):
    s, e = blocks[0x0100]
    n = struct.unpack_from("<I", sc, s)[0]
    verts = [struct.unpack_from("<3f", sc, s + 4 + 16 * i + 4) for i in range(n)]

    s, e = blocks[0x011A]
    n = struct.unpack_from("<I", sc, s)[0]
    o = s + 4
    faces, mats = [], []
    for _ in range(n):
        k = struct.unpack_from("<I", sc, o)[0]
        faces.append(list(struct.unpack_from("<%dI" % k, sc, o + 4)))
        o += 4 + 4 * k
        f = struct.unpack_from("<H", sc, o)[0]
        o += 2
        mat = 0
        if f & 0x01:
            o += 4
        if f & 0x08:
            mat = struct.unpack_from("<H", sc, o)[0]
            o += 2
        if f & 0x10:
            o += 4
        if f & 0x20:
            o += 8 * (k - 3)
        mats.append(mat)
    assert o == e, "не тот формат многоугольников"

    s, e = blocks[0x0128]
    n = struct.unpack_from("<I", sc, s)[0]
    uvs = [struct.unpack_from("<2f", sc, s + 4 + 12 * i) for i in range(n)]
    s, e = blocks[0x012B]
    uvfaces, o = [], s
    while o < e:
        k = struct.unpack_from("<I", sc, o)[0]
        uvfaces.append(list(struct.unpack_from("<%dI" % k, sc, o + 4)))
        o += 4 + 4 * k
    return verts, faces, uvs, uvfaces


# ---------------------------------------------------------------- сборка в Blender

bpy.ops.wm.read_factory_settings(use_empty=True)
streams = ole_streams(os.path.join(src, "RPG-7.max"))
meshes = [read_poly(b, sc) for b, sc in editable_polys(streams)]
meshes.sort(key=lambda m: len(m[0]))                     # сначала граната (меньше), потом гранатомёт
assert len(meshes) == 2, "ждали два объекта: гранатомёт и гранату"

TEX = {"Rocket": ("RPG-7 Rocket_C.tga", "rpg7_rocket.png"), "Launcher": ("RPG-7_C.tga", "rpg7_launcher.png")}
for name, (tga, png) in TEX.items():
    img = bpy.data.images.load(os.path.join(src, tga))
    img.scale(1024, 1024)
    img.filepath_raw = os.path.join(dst, png)
    img.file_format = "PNG"
    img.save()
    print("texture:", png)

objs = {}
for name, (verts, faces, uvs, uvfaces) in zip(["Rocket", "Launcher"], meshes):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="UVMap")
    for poly, uvf in zip(me.polygons, uvfaces):
        for li, ui in zip(poly.loop_indices, uvf):
            uv.data[li].uv = uvs[ui]
    me.validate()
    me.materials.append(bpy.data.materials.new("rpg7_" + name.lower()))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    objs[name] = o

launcher, rocket = objs["Launcher"], objs["Rocket"]
lx = [v.co.x for v in launcher.data.vertices]
rx = [v.co.x for v in rocket.data.vertices]
muzzle, tail = min(lx), max(rx)                          # дуло -- -X гранатомёта, хвост гранаты -- +X
for v in rocket.data.vertices:
    v.co.x += muzzle + ROCKET_IN - tail

# масштаб: труба -> LENGTH м; начало -- на оси трубы над задней рукоятью (из двух рукоятей -- та, что ближе к хвосту)
scale = LENGTH / (max(lx) - min(lx))
low = min(v.co.z for v in launcher.data.vertices)
grip_x = max(v.co.x for v in launcher.data.vertices if v.co.z < low * 0.6)
for o in (launcher, rocket):
    for v in o.data.vertices:
        v.co.x -= grip_x
        v.co *= scale
    # дуло (-X) -> вперёд: в Blender это -Y (после экспорта с axis_forward=-Z станет +Z Unity)
    o.rotation_euler = (0.0, 0.0, -1.5707963)
bpy.context.view_layer.update()
for o in (launcher, rocket):
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

bpy.ops.export_scene.fbx(
    filepath=os.path.join(dst, "rpg7.fbx"),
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
print("rpg7.fbx ->", dst, "scale", scale)

# иконка для инвентаря: вид сбоку на прозрачном фоне (после экспорта -- в FBX картинки не попадают)
for name, (tga, png) in TEX.items():
    m = objs[name].data.materials[0]
    m.use_nodes = True
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(dst, png))
    m.node_tree.links.new(tex.outputs[0], m.node_tree.nodes["Principled BSDF"].inputs[0])
scene = bpy.context.scene
cam = bpy.data.objects.new("IconCam", bpy.data.cameras.new("IconCam"))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type = "ORTHO"
pts = [o.matrix_world @ v.co for o in (launcher, rocket) for v in o.data.vertices]
lo = [min(p[i] for p in pts) for i in range(3)]
hi = [max(p[i] for p in pts) for i in range(3)]
mid = [(lo[i] + hi[i]) * 0.5 for i in range(3)]
cam.data.ortho_scale = max(hi[1] - lo[1], hi[2] - lo[2]) * 1.06
cam.location = (lo[0] - 2.0, mid[1], mid[2])            # сбоку, со стороны -X; труба лежит вдоль Y
cam.rotation_euler = (1.5707963, 0.0, -1.5707963)
sun = bpy.data.objects.new("IconSun", bpy.data.lights.new("IconSun", "SUN"))
scene.collection.objects.link(sun)
sun.rotation_euler = (0.9, 0.3, -1.2)
sun.data.energy = 4.0
scene.world = bpy.data.worlds.new("IconWorld")
scene.world.color = (0.5, 0.5, 0.5)
scene.render.engine = "BLENDER_EEVEE"
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = 256
scene.render.filepath = os.path.join(dst, "rpg7_icon.png")
bpy.ops.render.render(write_still=True)
print("icon ->", scene.render.filepath)
