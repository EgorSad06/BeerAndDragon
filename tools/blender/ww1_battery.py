"""Батарея ларперов (Lvl3_Bridge) в духе Первой мировой: модели и PSX-текстуры -- всё генерирует этот скрипт.

  blender -b --factory-startup -P tools/blender/ww1_battery.py -- [--preview DIR]

Результат (Assets/Game/Assets/Lvl3/Battery):
  FieldGun.fbx    -- полевая пушка: деревянные колёса со спицами и железной шиной, щит с прорезью под ствол
                     и откидным фартуком, ствол с накатником сверху, затвор, коробчатый лафет с сошником,
                     сиденья наводчиков, маховики наводки, прицел
  Howitzer.fbx    -- гаубица: колёса побольше с башмаками-грипсами, толстый короткий ствол задран вверх,
                     тормоза отката под стволом, длинный лафет
  DeadTree1..3.fbx, Stump1..2.fbx -- обгорелые деревья: голые стволы, обломанные верхушки, сучья-обрубки
  Sandbag.fbx, SandbagWall.fbx   -- мешок с песком и кусок бруствера (4 ряда вперевязку, 2 мешка в глубину, 2.2 м)
  WireCoil.fbx    -- спираль колючей проволоки (4 м)
  Casing.fbx      -- стреляная гильза (латунь, открытое дульце)
  Textures/BT_*.png -- текстуры 64x64: краска олива со сколами, железо, дерево, обугленная кора, мешковина,
                     ржавая проволока, латунь (15-битный цвет с дизерингом, как у скелетов)
У ствола пушек отдельный объект MuzzleRing -- по нему Unity находит дуло и разворачивает пушку.
Координаты -- метры, Z вверх, дуло -- к +Y. --preview DIR: картинки моделей (workbench).
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Game", "Assets", "Lvl3", "Battery")
TEX = os.path.join(OUT, "Textures")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = os.path.abspath(argv[argv.index("--preview") + 1]) if "--preview" in argv else None

bpy.ops.wm.read_factory_settings(use_empty=True)
rng = np.random.default_rng(1916)

# ---------------------------------------------------------------- текстуры
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
N = 64


def noise(scale_octaves=((4, 0.5), (8, 0.3), (16, 0.2))):
    out = np.zeros((N, N))
    for octave, amp in scale_octaves:
        g = rng.random((octave + 1, octave + 1))
        g[-1, :], g[:, -1] = g[0, :], g[:, 0]                       # бесшовно
        xs = np.linspace(0, octave, N, endpoint=False)
        i, f = xs.astype(int), xs - xs.astype(int)
        y0 = g[i][:, i] * (1 - f)[None, :] + g[i][:, i + 1] * f[None, :]
        y1 = g[i + 1][:, i] * (1 - f)[None, :] + g[i + 1][:, i + 1] * f[None, :]
        out += amp * (y0 * (1 - f)[:, None] + y1 * f[:, None])
    return (out - out.min()) / (np.ptp(out) + 1e-6)


def ps1(rgb):
    rgb = rgb * (0.92 + 0.16 * rng.random((N, N, 1)))
    dither = np.tile(BAYER, (N // 4, N // 4))[..., None] / 31
    return np.floor(np.clip(rgb + dither, 0, 1) * 31 + 0.5) / 31


def spots(count, rmax):
    m = np.zeros((N, N))
    yy, xx = np.mgrid[0:N, 0:N]
    for _ in range(count):
        cx, cy, r = rng.integers(0, N), rng.integers(0, N), rng.uniform(0.6, rmax)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                m = np.maximum(m, ((xx - cx - ox) ** 2 + (yy - cy - oy) ** 2 < r * r) * 1.0)
    return m


def make_textures():
    t = {}
    n = noise()
    olive = np.array([0.27, 0.31, 0.19]) * (0.8 + 0.35 * n)[..., None]
    chips = spots(26, 2.2)
    olive = olive * (1 - chips[..., None]) + np.array([0.33, 0.24, 0.16]) * chips[..., None]       # сколы до ржавчины
    olive *= (0.85 + 0.15 * np.linspace(1, 0, N))[:, None, None]                                   # грязь книзу
    t["BT_Olive"] = olive
    iron = np.array([0.2, 0.2, 0.21]) * (0.75 + 0.4 * noise())[..., None]
    rust = spots(18, 3) * noise()
    t["BT_Iron"] = iron * (1 - rust[..., None]) + np.array([0.36, 0.2, 0.1]) * rust[..., None]
    grain = noise(((2, 0.4), (32, 0.6)))
    wood = np.array([0.38, 0.27, 0.16]) * (0.7 + 0.45 * grain)[..., None]
    wood[:, ::7] *= 0.7                                                                            # волокна
    t["BT_Wood"] = wood
    char = np.array([0.12, 0.1, 0.085]) * (0.7 + 0.7 * noise())[..., None]
    cracks = (rng.random((1, N)) < 0.18) * (rng.random((N, N)) < 0.8)
    char[cracks] *= 0.45
    ash = spots(14, 1.6) * (rng.random((N, N)) < 0.7)
    char = char * (1 - ash[..., None]) + np.array([0.3, 0.29, 0.27]) * ash[..., None]
    embers = (rng.random((N, N)) < 0.004)
    char[embers] = [0.6, 0.22, 0.06]
    t["BT_Char"] = char
    yy, xx = np.mgrid[0:N, 0:N]
    weave = 0.94 + 0.06 * (((xx // 2) + (yy // 2)) % 2)
    burlap = np.array([0.56, 0.47, 0.32]) * (weave * (0.75 + 0.35 * noise()))[..., None]
    mud = noise() > 0.66
    burlap[mud] *= np.array([0.78, 0.74, 0.7])
    t["BT_Burlap"] = burlap
    t["BT_Wire"] = np.array([0.24, 0.16, 0.1]) * (0.7 + 0.5 * noise())[..., None]
    brass = np.array([0.78, 0.6, 0.28]) * (0.8 + 0.3 * noise(((2, 0.5), (16, 0.5))))[..., None]
    brass[:, ::9] *= 0.82
    t["BT_Brass"] = brass
    os.makedirs(TEX, exist_ok=True)
    mats = {}
    for name, rgb in t.items():
        rgb = ps1(rgb)
        im = bpy.data.images.new(name, N, N)
        px = np.ones((N, N, 4))
        px[:, :, :3] = np.clip(rgb, 0, 1)
        im.pixels = px[::-1].ravel()
        im.filepath_raw = os.path.join(TEX, name + ".png")
        im.file_format = "PNG"
        im.save()
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes["Principled BSDF"]
        bsdf.inputs["Roughness"].default_value = 0.85
        node = m.node_tree.nodes.new("ShaderNodeTexImage")
        node.image, node.interpolation = im, "Closest"
        m.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        mats[name] = m
    return mats


MATS = make_textures()


# ---------------------------------------------------------------- геометрия
class Model:
    """Набор частей: (имя объекта, материал) -> вершины и грани. В конце -- по объекту на материал."""

    def __init__(self, name):
        self.name = name
        self.parts = {}

    def _part(self, mat, obj=None):
        return self.parts.setdefault((obj or mat, mat), {"v": [], "f": [], "smooth": []})

    def add(self, mat, verts, faces, smooth=False, obj=None, xf=None):
        p = self._part(mat, obj)
        base = len(p["v"])
        for v in verts:
            v = Vector(v)
            p["v"].append(xf @ v if xf is not None else v)
        for f in faces:
            p["f"].append([base + i for i in f])
            p["smooth"].append(smooth)

    def build(self, uv_scale=1.0):
        objs = []
        for (obj, mat), p in self.parts.items():
            me = bpy.data.meshes.new(self.name + "_" + obj)
            me.from_pydata([tuple(v) for v in p["v"]], [], p["f"])
            me.update()
            for poly, s in zip(me.polygons, p["smooth"]):
                poly.use_smooth = s
            uv = me.uv_layers.new(name="UVMap")
            for poly in me.polygons:                                   # кубическая проекция, 1 текстура = 1 м
                n = poly.normal
                ax = max(range(3), key=lambda k: abs(n[k]))
                a, b = [(1, 2), (0, 2), (0, 1)][ax]
                for li in poly.loop_indices:
                    co = me.vertices[me.loops[li].vertex_index].co
                    uv.data[li].uv = (co[a] / uv_scale, co[b] / uv_scale)
            me.materials.append(MATS[mat])
            o = bpy.data.objects.new(obj if obj != mat else self.name + "_" + mat[3:], me)
            bpy.context.scene.collection.objects.link(o)
            objs.append(o)
        return objs


def basis(axis):
    a = Vector(axis).normalized()
    t = Vector((0, 0, 1)) if abs(a.z) < 0.9 else Vector((1, 0, 0))
    e1 = a.cross(t).normalized()
    return a, e1, a.cross(e1).normalized()


def box(m, mat, center, size, rot=(0, 0, 0), obj=None, xf=None):
    sx, sy, sz = [s / 2 for s in size]
    v = [(x, y, z) for x in (-sx, sx) for y in (-sy, sy) for z in (-sz, sz)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    r = Matrix.Translation(center) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y") @ Matrix.Rotation(rot[0], 4, "X")
    m.add(mat, [r @ Vector(p) for p in v], f, obj=obj, xf=xf)


def hexa(m, mat, c, obj=None, xf=None):
    """Шестигранник по 8 углам: c[0..3] -- передний торец (низ-лево, низ-право, верх-право, верх-лево), c[4..7] -- задний."""
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    m.add(mat, c, f, obj=obj, xf=xf)


def cone(m, mat, p0, p1, r0, r1, seg=12, smooth=True, caps=True, obj=None, xf=None):
    p0, p1 = Vector(p0), Vector(p1)
    a, e1, e2 = basis(p1 - p0)
    v = []
    for p, r in ((p0, r0), (p1, r1)):
        for i in range(seg):
            t = 2 * math.pi * i / seg
            v.append(p + (e1 * math.cos(t) + e2 * math.sin(t)) * r)
    f = [(i, (i + 1) % seg, seg + (i + 1) % seg, seg + i) for i in range(seg)]
    m.add(mat, v, f, smooth=smooth, obj=obj, xf=xf)
    if caps:
        m.add(mat, v[:seg], [list(range(seg))[::-1]], obj=obj, xf=xf)
        m.add(mat, v[seg:], [list(range(seg))], obj=obj, xf=xf)


def torus(m, mat, center, axis, R, r, seg=24, rseg=6, widen=1.0, obj=None, xf=None):
    a, e1, e2 = basis(axis)
    c = Vector(center)
    v = []
    for i in range(seg):
        u = 2 * math.pi * i / seg
        d = e1 * math.cos(u) + e2 * math.sin(u)
        for j in range(rseg):
            w = 2 * math.pi * j / rseg
            v.append(c + d * (R + r * math.cos(w)) + a * (r * widen * math.sin(w)))
    f = [(i * rseg + j, i * rseg + (j + 1) % rseg, ((i + 1) % seg) * rseg + (j + 1) % rseg, ((i + 1) % seg) * rseg + j)
         for i in range(seg) for j in range(rseg)]
    m.add(mat, v, f, smooth=True, obj=obj, xf=xf)


def tube(m, mat, pts, radii, seg=6, cap=True, jag=0.0, obj=None):
    """Труба по ломаной (ствол дерева, сук, проволока). jag -- рваный верхний срез."""
    v, f = [], []
    pts = [Vector(p) for p in pts]
    for k, p in enumerate(pts):
        d = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)])
        a, e1, e2 = basis(d)
        for i in range(seg):
            t = 2 * math.pi * i / seg
            q = p + (e1 * math.cos(t) + e2 * math.sin(t)) * radii[k]
            if jag and k == len(pts) - 1:
                q += a * rng.uniform(-jag, jag)
            v.append(q)
    for k in range(len(pts) - 1):
        for i in range(seg):
            f.append((k * seg + i, k * seg + (i + 1) % seg, (k + 1) * seg + (i + 1) % seg, (k + 1) * seg + i))
    if cap:
        f.append(list(range(seg))[::-1])
        if jag:                                                    # рваная верхушка -- веер к центру пониже
            c = len(v)
            v.append(pts[-1] - (pts[-1] - pts[-2]).normalized() * jag * 0.8)
            last = (len(pts) - 1) * seg
            for i in range(seg):
                f.append((last + i, last + (i + 1) % seg, c))
        else:
            f.append([(len(pts) - 1) * seg + i for i in range(seg)])
    m.add(mat, v, f, smooth=True, obj=obj)


def lathe(m, mat, profile, seg=12, obj=None):
    """Тело вращения вокруг Z по профилю [(r, z), ...]."""
    v, f = [], []
    for r, z in profile:
        for i in range(seg):
            t = 2 * math.pi * i / seg
            v.append((r * math.cos(t), r * math.sin(t), z))
    for k in range(len(profile) - 1):
        for i in range(seg):
            f.append((k * seg + i, k * seg + (i + 1) % seg, (k + 1) * seg + (i + 1) % seg, (k + 1) * seg + i))
    m.add(mat, v, f, smooth=True, obj=obj)


def wheel(m, x, R, z, spokes, out_sign, grips=False):
    c = Vector((x, 0, z))
    X = Vector((1, 0, 0))
    torus(m, "BT_Wood", c, X, R - 0.07, 0.05, seg=28, rseg=6, widen=1.4)            # обод
    torus(m, "BT_Iron", c, X, R - 0.015, 0.025, seg=28, rseg=4, widen=2.4)          # железная шина
    cone(m, "BT_Wood", c - X * 0.13, c + X * 0.13, 0.12, 0.12, seg=10)              # ступица
    cone(m, "BT_Iron", c + X * 0.13 * out_sign, c + X * 0.24 * out_sign, 0.075, 0.06, seg=8)
    for i in range(spokes):
        t = 2 * math.pi * (i + 0.5) / spokes
        d = Vector((0, math.cos(t), math.sin(t)))
        cone(m, "BT_Wood", c + d * 0.1 + X * 0.03 * ((i % 2) * 2 - 1), c + d * (R - 0.1), 0.032, 0.022, seg=5)
    if grips:                                                                      # башмаки на колёсах гаубицы
        for i in range(12):
            t = 2 * math.pi * i / 12
            box(m, "BT_Iron", c + Vector((0, math.cos(t), math.sin(t))) * (R + 0.015), (0.26, 0.13, 0.04), rot=(t + math.pi / 2, 0, 0))


def pitch(pivot, deg):
    p = Vector(pivot)
    return Matrix.Translation(p) @ Matrix.Rotation(math.radians(deg), 4, "X") @ Matrix.Translation(-p)


def handwheel(m, center, R=0.12):
    c = Vector(center)
    X = Vector((1, 0, 0))
    torus(m, "BT_Iron", c, X, R, 0.013, seg=16, rseg=4)
    for i in range(4):
        t = math.pi / 2 * i
        cone(m, "BT_Iron", c, c + Vector((0, math.cos(t), math.sin(t))) * R, 0.008, 0.008, seg=4, caps=False)
    cone(m, "BT_Iron", c, c + X * (0.1 if c.x < 0 else -0.1), 0.015, 0.015, seg=6)            # вал к щеке лафета


def field_gun():
    m = Model("FieldGun")
    for s in (-1, 1):
        wheel(m, s * 0.84, 0.7, 0.7, 12, s)
    cone(m, "BT_Iron", (-0.98, 0, 0.7), (0.98, 0, 0.7), 0.05, 0.05, seg=8)                   # ось
    box(m, "BT_Olive", (0, 0.04, 0.62), (1.36, 0.17, 0.15))                                 # подосевой брус
    for s in (-1, 1):
        box(m, "BT_Olive", (s * 0.21, -0.02, 0.86), (0.06, 0.95, 0.42))                     # станины-щёки
    # качающаяся часть: ствол с кожухом, накатник сверху, люлька снизу, затвор (возвышение 20° -- бьёт навесом, как гаубицы)
    e = pitch((0, -0.3, 1.08), 20)
    cone(m, "BT_Olive", (0, -0.78, 1.1), (0, 1.86, 1.1), 0.088, 0.064, xf=e)
    cone(m, "BT_Olive", (0, -0.78, 1.1), (0, 0.36, 1.1), 0.108, 0.104, xf=e)
    cone(m, "BT_Olive", (0, 1.82, 1.1), (0, 1.93, 1.1), 0.074, 0.074, obj="MuzzleRing", xf=e)
    cone(m, "BT_Olive", (0, -0.48, 1.27), (0, 1.08, 1.27), 0.072, 0.072, xf=e)
    cone(m, "BT_Iron", (0, 1.08, 1.27), (0, 1.13, 1.27), 0.06, 0.05, xf=e)
    box(m, "BT_Olive", (0, 0.2, 0.97), (0.2, 1.55, 0.13), xf=e)
    box(m, "BT_Iron", (0, -0.9, 1.1), (0.27, 0.24, 0.27), xf=e)
    cone(m, "BT_Iron", (0.14, -0.96, 1.12), (0.3, -1.1, 1.0), 0.016, 0.016, seg=6, xf=e)     # рукоять затвора
    # щит: две створки, перемычки под и над прорезью для ствола, наклон назад; фартук внизу
    sh = Matrix.Translation((0, 0.32, 0.5)) @ Matrix.Rotation(math.radians(-9), 4, "X") @ Matrix.Translation((0, -0.32, -0.5))
    for s in (-1, 1):
        box(m, "BT_Olive", (s * 0.5, 0.32, 1.08), (0.72, 0.016, 1.12), xf=sh)
        box(m, "BT_Olive", (s * 0.5, 0.32, 1.69), (0.72, 0.016, 0.1), xf=sh)                # верх створок до окантовки
        box(m, "BT_Olive", (s * 0.73, 0.32, 1.8), (0.26, 0.016, 0.14), xf=sh)               # уступы сверху
    box(m, "BT_Olive", (0, 0.32, 0.72), (0.29, 0.016, 0.4), xf=sh)
    box(m, "BT_Olive", (0, 0.32, 1.68), (0.29, 0.016, 0.1), xf=sh)                           # прорезь высокая -- ствол задран
    box(m, "BT_Iron", (0, 0.31, 1.74), (1.72, 0.03, 0.03), xf=sh)                            # окантовка
    box(m, "BT_Olive", (0, 0.44, 0.33), (1.42, 0.014, 0.32), rot=(math.radians(14), 0, 0))
    box(m, "BT_Iron", (-0.34, 0.24, 1.36), (0.05, 0.08, 0.2))                               # прицел
    cone(m, "BT_Iron", (-0.34, 0.1, 1.42), (-0.34, -0.12, 1.42), 0.025, 0.03, seg=8)
    # коробчатый лафет к сошнику
    hexa(m, "BT_Olive", [Vector(p) for p in ((-0.2, -0.12, 0.6), (0.2, -0.12, 0.6), (0.2, -0.12, 0.95), (-0.2, -0.12, 0.95),
                                               (-0.09, -2.92, 0.04), (0.09, -2.92, 0.04), (0.09, -2.92, 0.2), (-0.09, -2.92, 0.2))])
    box(m, "BT_Iron", (0, -2.98, 0.08), (0.56, 0.03, 0.34), rot=(math.radians(22), 0, 0))       # сошник
    torus(m, "BT_Iron", (0, -3.02, 0.14), (0, 0, 1), 0.06, 0.016, seg=10, rseg=4)
    for s in (-1, 1):
        torus(m, "BT_Iron", (s * 0.13, -2.55, 0.24), (1, 0, 0), 0.06, 0.012, seg=10, rseg=4)
        # сиденья наводчиков на кронштейнах
        box(m, "BT_Iron", (s * 0.36, -0.32, 0.7), (0.32, 0.04, 0.04))
        cone(m, "BT_Iron", (s * 0.52, -0.32, 0.72), (s * 0.52, -0.32, 0.76), 0.13, 0.14, seg=10)
    handwheel(m, (-0.3, -0.5, 0.98))
    handwheel(m, (0.3, -0.62, 0.9), 0.1)
    box(m, "BT_Wood", (0, -1.7, 0.5), (0.5, 0.36, 0.3), rot=(math.radians(13), 0, 0))         # ящик с принадлежностями
    return m


def howitzer():
    m = Model("Howitzer")
    for s in (-1, 1):
        wheel(m, s * 0.98, 0.86, 0.86, 14, s, grips=True)
    cone(m, "BT_Iron", (-1.14, 0, 0.86), (1.14, 0, 0.86), 0.065, 0.065, seg=8)
    box(m, "BT_Olive", (0, 0.03, 0.78), (1.6, 0.22, 0.2))
    for s in (-1, 1):
        box(m, "BT_Olive", (s * 0.26, 0.05, 1.12), (0.07, 1.1, 0.62))
    e = pitch((0, 0.1, 1.32), 32)
    cone(m, "BT_Olive", (0, -0.95, 1.32), (0, 1.35, 1.32), 0.165, 0.13, xf=e)
    cone(m, "BT_Olive", (0, -0.95, 1.32), (0, 0.15, 1.32), 0.2, 0.19, xf=e)
    cone(m, "BT_Olive", (0, 1.3, 1.32), (0, 1.44, 1.32), 0.148, 0.148, obj="MuzzleRing", xf=e)
    for s in (-1, 1):
        cone(m, "BT_Iron", (s * 0.1, -0.7, 1.08), (s * 0.1, 0.95, 1.08), 0.062, 0.062, xf=e)
    box(m, "BT_Olive", (0, 0.1, 1.12), (0.34, 1.9, 0.12), xf=e)
    box(m, "BT_Iron", (0, -1.07, 1.32), (0.38, 0.26, 0.38), xf=e)
    cone(m, "BT_Iron", (0.19, -1.1, 1.36), (0.38, -1.25, 1.25), 0.02, 0.02, seg=6, xf=e)
    hexa(m, "BT_Olive", [Vector(p) for p in ((-0.25, -0.25, 0.7), (0.25, -0.25, 0.7), (0.25, -0.25, 1.12), (-0.25, -0.25, 1.12),
                                               (-0.11, -3.6, 0.05), (0.11, -3.6, 0.05), (0.11, -3.6, 0.25), (-0.11, -3.6, 0.25))])
    box(m, "BT_Iron", (0, -3.66, 0.1), (0.7, 0.04, 0.42), rot=(math.radians(22), 0, 0))
    for s in (-1, 1):
        torus(m, "BT_Iron", (s * 0.15, -3.2, 0.3), (1, 0, 0), 0.07, 0.014, seg=10, rseg=4)
    handwheel(m, (-0.36, -0.55, 1.15), 0.15)
    handwheel(m, (0.36, -0.7, 1.05), 0.12)
    return m


def dead_tree(name, height, r0, branches, stump=False):
    m = Model(name)
    k = 7 if not stump else 3
    pts, radii = [], []
    lean = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)) * (0.04 if stump else 0.08)
    p = Vector((0, 0, -0.2))
    for i in range(k + 1):
        t = i / k
        pts.append(p.copy())
        radii.append(r0 * (1.45 if i == 0 else 1.0) * (1 - 0.75 * t) if not stump else r0 * (1.3 if i == 0 else 1.0))
        p += Vector((0, 0, height / k)) + lean * height / k + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)) * 0.06 * height / k
    tube(m, "BT_Char", pts, radii, seg=7, jag=r0 * (2.2 if stump else 1.2))
    for _ in range(branches):
        t = rng.uniform(0.4, 0.88)
        i = int(t * k)
        base = pts[i].lerp(pts[i + 1], t * k - i)
        ang = rng.uniform(0, 2 * math.pi)
        up = rng.uniform(0.35, 1.0)
        L = rng.uniform(0.7, 2.2) * height / 9
        d = Vector((math.cos(ang), math.sin(ang), up)).normalized()
        mid = base + d * L * 0.55 + Vector((0, 0, L * 0.1))
        tip = base + d * L + Vector((0, 0, L * 0.25))
        rb = radii[i] * 0.35
        tube(m, "BT_Char", [base, mid, tip], [rb, rb * 0.6, rb * 0.25], seg=5, jag=rb * 0.8)
    return m


def sandbag_shape(m, center, yaw, size, xf_extra=None):
    """Мешок -- закруглённая подушка (суперэллипсоид), 8x4 сегментов."""
    a, b, c = [s / 2 for s in size]
    v, f = [], []
    nu, nv = 8, 5
    def sp(x, e):
        return math.copysign(abs(x) ** e, x)
    for j in range(nv + 1):
        phi = -math.pi / 2 + math.pi * j / nv
        for i in range(nu):
            th = 2 * math.pi * i / nu
            x = a * sp(math.cos(phi), 0.45) * sp(math.cos(th), 0.35)
            y = b * sp(math.cos(phi), 0.45) * sp(math.sin(th), 0.35)
            z = c * sp(math.sin(phi), 0.7)
            v.append(Vector((x, y, z)))
    for j in range(nv):
        for i in range(nu):
            f.append((j * nu + i, j * nu + (i + 1) % nu, (j + 1) * nu + (i + 1) % nu, (j + 1) * nu + i))
    xf = Matrix.Translation(center) @ Matrix.Rotation(yaw, 4, "Z")
    if xf_extra is not None:
        xf = xf_extra @ xf
    m.add("BT_Burlap", v, f, smooth=True, xf=xf)


def sandbag():
    m = Model("Sandbag")
    sandbag_shape(m, (0, 0, 0.085), 0, (0.58, 0.34, 0.17))
    return m


def sandbag_wall():
    m = Model("SandbagWall")
    L, bag = 2.2, 0.56
    for row in range(4):
        z = 0.08 + row * 0.155
        off = (row % 2) * bag / 2
        for depth in (-0.17, 0.17):
            x = -L / 2 + bag / 2 - off
            while x < L / 2 + 0.01:
                if x > -L / 2 - 0.05:
                    s = rng.uniform(0.95, 1.05)
                    sandbag_shape(m, (x + rng.uniform(-0.02, 0.02), depth + rng.uniform(-0.02, 0.02), z),
                                  rng.uniform(-0.08, 0.08), (bag * s, 0.33 * s, 0.17))
                x += bag
    return m


def wire_coil():
    m = Model("WireCoil")
    pts, turns, L, R = [], 18, 4.0, 0.42
    n = turns * 14
    for i in range(n + 1):
        t = i / n
        a = 2 * math.pi * turns * t
        pts.append((t * L - L / 2 + 0.06 * math.sin(a * 0.5), R * math.cos(a), R + R * math.sin(a) * 0.95))
    tube(m, "BT_Wire", pts, [0.012] * len(pts), seg=4, cap=False)
    for x in (-L / 2, 0, L / 2):                                                    # колья
        for s in (-1, 1):
            cone(m, "BT_Wood", (x, s * 0.35, -0.2), (x - s * 0.0, -s * 0.35, 1.0), 0.03, 0.025, seg=5)
    return m


def casing():
    m = Model("Casing")
    lathe(m, "BT_Brass", [(0.0, 0.0), (0.072, 0.0), (0.072, 0.014), (0.064, 0.018), (0.063, 0.4), (0.057, 0.44),
                          (0.057, 0.47), (0.05, 0.47), (0.05, 0.03), (0.0, 0.03)], seg=12)
    return m


# ---------------------------------------------------------------- сборка, экспорт, превью
def export(model, uv_scale=1.0):
    for o in list(bpy.context.scene.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    objs = model.build(uv_scale)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, model.name + ".fbx"), use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE", add_leaf_bones=False)
    tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)
    print(f"exported {model.name}: {tris} tris")
    if PREVIEW:
        render(model.name, objs)


def render(name, objs):
    os.makedirs(PREVIEW, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.resolution_x, sc.render.resolution_y = 640, 420
    sc.world = sc.world or bpy.data.worlds.new("W")
    lo = Vector((min(v[0] for o in objs for v in o.bound_box), min(v[1] for o in objs for v in o.bound_box), min(v[2] for o in objs for v in o.bound_box)))
    hi = Vector((max(v[0] for o in objs for v in o.bound_box), max(v[1] for o in objs for v in o.bound_box), max(v[2] for o in objs for v in o.bound_box)))
    c, size = (lo + hi) / 2, (hi - lo).length
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    for k, d in enumerate((Vector((1.0, 0.9, 0.45)), Vector((-0.9, -1.0, 0.35)))):
        cam.location = c + d.normalized() * size * 1.15
        cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(PREVIEW, f"{name}_{k}.png")
        bpy.ops.render.render(write_still=True)


export(field_gun())
export(howitzer())
for i, (h, r, b) in enumerate(((9.5, 0.34, 3), (7.5, 0.28, 2), (11.0, 0.4, 4)), 1):
    export(dead_tree(f"DeadTree{i}", h, r, b), 0.5)
export(dead_tree("Stump1", 2.2, 0.38, 1, stump=True), 0.5)
export(dead_tree("Stump2", 1.4, 0.32, 0, stump=True), 0.5)
export(sandbag(), 0.5)
export(sandbag_wall(), 0.5)
export(wire_coil(), 0.5)
export(casing(), 0.25)
print("done:", OUT)
