using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using G = GeneratedAssets;

// Батарея ларперов для Lvl3_Bridge (поле в стороне, Field) -- по схеме пользователя и в духе Первой мировой:
//   окоп-квадрат: слева, снизу и справа деревянные стены (доски на столбах, за ними земля и бруствер из мешков;
//   слева и справа стены ниже -- видно соседние пушки), сверху -- невидимая стена с низкой кладкой мешков и колючкой за ней;
//   своя пушка справа сверху (FieldGun), ящик со снарядами слева снизу, тропа между ними -- грязь с лужами и
//   гильзы с неба (CasingRain); по обе стороны окопа в ряд -- ещё по четыре пушки (полевые и гаубицы) с расчётами,
//   мешками и кучами стреляных гильз; вокруг -- выжженный лес: голые обгорелые стволы, пни, поваленные деревья,
//   воронки, очаги огня, столбы дыма, пепел с неба, своя дымка (локальный Volume).
// Модели и текстуры -- tools/blender/ww1_battery.py (Assets/Game/Assets/Lvl3/Battery).
public static partial class Level3Tool
{
    const string BatteryDir = Dir + "Battery/";
    const string BatteryProfilePath = "Assets/Game/Settings/Lvl3BatteryProfile.asset";
    static readonly Vector2 PitMin = new Vector2(-11.2f, -10.2f), PitMax = new Vector2(11.2f, 10.2f);
    static readonly Vector3 CannonAt = new Vector3(6f, 0f, 5.5f);
    static readonly Vector3 CrateAt = new Vector3(-8f, 0f, -7f);
    const float BoundHeight = 30f;

    static LarpArtillery BuildLarpField(Transform root, SkeletonArmy army)
    {
        Material mud = Mat("BatteryMud", "dirt_dark", new Color(0.5f, 0.43f, 0.36f));
        Material scorch = Mat("BatteryScorch", "dirt_dark", new Color(0.2f, 0.17f, 0.15f));
        Material planks = Mat("TrenchPlanks", "wood_planks", new Color(0.55f, 0.47f, 0.38f));
        Material posts = Mat("TrenchPosts", "wood_dark", new Color(0.42f, 0.36f, 0.3f));
        Material puddle = G.Material("M_Lvl3_Puddle", G.Lit, new Color(0.12f, 0.085f, 0.06f), null, 0f, 0.38f);
        Material brass = Mat("Brass", null, new Color(0.78f, 0.6f, 0.26f), 0.55f, 0.6f);
        Material wood = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        var f = Group(root, "LarpField");
        f.localPosition = Field;
        Block(f, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(170f, 1f, 170f), mud);

        GameObject fieldGun = BatteryPrefab("FieldGun"), howitzer = BatteryPrefab("Howitzer");
        GameObject wall = BatteryPrefab("SandbagWall"), bag = BatteryPrefab("Sandbag"), casing = BatteryPrefab("Casing");
        GameObject coil = BatteryPrefab("WireCoil");

        // ---- окоп
        var pit = Group(f, "Trench");
        Vector3 sw = new Vector3(PitMin.x, 0f, PitMin.y), se = new Vector3(PitMax.x, 0f, PitMin.y);
        Vector3 nw = new Vector3(PitMin.x, 0f, PitMax.y), ne = new Vector3(PitMax.x, 0f, PitMax.y);
        Revetment(pit, sw, nw, Vector3.right, 1.1f, planks, posts, mud, false);      // слева -- пониже: видно соседей
        Revetment(pit, sw, se, Vector3.forward, 1.5f, planks, posts, mud, true);     // снизу
        Revetment(pit, se, ne, Vector3.left, 1.1f, planks, posts, mud, false);       // справа -- пониже
        SandbagLine(pit, bag, sw + new Vector3(-0.1f, 1.1f, 0.3f), nw + new Vector3(-0.1f, 1.1f, 0f), 0.58f);
        SandbagLine(pit, wall, sw + new Vector3(0f, 1.5f, -0.2f), se + new Vector3(0f, 1.5f, -0.2f), 2.2f);
        SandbagLine(pit, bag, se + new Vector3(0.1f, 1.1f, 0.3f), ne + new Vector3(0.1f, 1.1f, 0f), 0.58f);
        // сверху -- низкая кладка мешков (не мешает смотреть), невидимая стена
        SandbagLine(pit, bag, nw + new Vector3(0.3f, 0f, 0.25f), ne + new Vector3(-0.3f, 0f, 0.25f), 0.58f);
        SandbagLine(pit, bag, nw + new Vector3(0.6f, 0.17f, 0.25f), ne + new Vector3(-0.6f, 0.17f, 0.25f), 0.58f);
        // невидимые стены -- высокие (30 м): не перепрыгнуть ни с земли, ни с мешков
        foreach (var (c, s) in new[] { ((sw + nw) * 0.5f + Vector3.left * 0.4f, new Vector3(0.8f, BoundHeight, 22f)), ((se + ne) * 0.5f + Vector3.right * 0.4f, new Vector3(0.8f, BoundHeight, 22f)),
                                       ((sw + se) * 0.5f + Vector3.back * 0.4f, new Vector3(24f, BoundHeight, 0.8f)), ((nw + ne) * 0.5f + Vector3.forward * 0.6f, new Vector3(24f, BoundHeight, 0.8f)) })
            Block(pit, "TrenchBound", c + Vector3.up * (BoundHeight * 0.5f - 0.5f), s, null, true, false);
        Duckboards(pit, sw + new Vector3(1.0f, 0f, 1.6f), nw + new Vector3(1.0f, 0f, -1.4f), posts);
        var rp = new System.Random(77);
        foreach (var p in new[] { new Vector3(-6f, 0f, 6f), new Vector3(1f, 0f, -7f), new Vector3(8.5f, 0f, -5f), new Vector3(-2f, 0f, 7.5f), new Vector3(-8.5f, 0f, 2.5f), new Vector3(4f, 0f, -1.5f) })
        {                                                                          // сырые тёмные пятна по дну
            var w = Cylinder(pit, "WetMud", p + Vector3.up * 0.008f, new Vector3(2.5f + (float)rp.NextDouble() * 2.5f, 0.01f, 1.8f + (float)rp.NextDouble() * 2f), scorch, false);
            w.transform.localRotation = Quaternion.Euler(0f, (float)rp.NextDouble() * 180f, 0f);
        }
        Duckboards(pit, sw + new Vector3(2.6f, 0f, 1.0f), se + new Vector3(-1.4f, 0f, 1.0f), posts);

        // ---- своя пушка -- справа сверху; мешки по бокам, куча стреляных гильз
        Transform cannon = PlaceGun(f, "PlayerCannon", fieldGun, CannonAt, out Vector3 muzzleAt);
        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(cannon, false);
        muzzle.position = muzzleAt;
        Emplacement(f, wall, casing, CannonAt, 14, false);

        // ---- ящик со снарядами -- слева снизу
        var crate = Group(f, "ShellCrate");
        crate.localPosition = CrateAt;
        Prop(Pack("Ammo/large_ammo_box_240"), crate, Vector3.zero, 0.6f, 15f).name = "AmmoCrate";
        Prop(Pack("Ammo/large_ammo_box_240"), crate, new Vector3(0.9f, 0f, 0.8f), 0.6f, 40f).name = "AmmoCrate";
        Prop(Pack("Ammo/large_ammo_box_240"), crate, new Vector3(0.4f, 0.6f, 0.3f), 0.6f, 28f).name = "AmmoCrate";
        ShellStack(crate, new Vector3(-1.2f, 0f, 0.4f), 3, brass);
        ShellStack(crate, new Vector3(-1.2f, 0f, 1.0f), 3, brass);
        Block(crate, "Sign", new Vector3(0.4f, 1.6f, -1f), new Vector3(1.1f, 0.6f, 0.06f), wood, false);
        Block(crate, "SignPost", new Vector3(0.4f, 0.8f, -1.03f), new Vector3(0.08f, 1.6f, 0.08f), posts, false);

        // ---- тропа: грязь с лужами (MudPuddles: высыхают и появляются в другом месте тропы)
        Vector3 from = CrateAt, to = CannonAt + new Vector3(-1.5f, 0f, -3.5f);
        Vector3 along = to - from;
        var puddles = new List<Vector3>();
        var puddleObjs = new List<Transform>();
        foreach (var (k, side) in new[] { (0.3f, 0.4f), (0.55f, -0.5f), (0.8f, 0.3f) })
        {
            Vector3 at = from + along * k + Vector3.Cross(Vector3.up, along.normalized) * side;
            var pd = Cylinder(f, "MudPuddle", at + Vector3.up * 0.03f, new Vector3(2.8f, 0.012f, 2.1f), puddle, false);
            pd.transform.localRotation = Quaternion.Euler(0f, Quaternion.LookRotation(along).eulerAngles.y + 20f * side, 0f);
            puddles.Add(f.position + at);
            puddleObjs.Add(pd.transform);
        }
        var wet = new GameObject("MudPuddles").AddComponent<MudPuddles>();
        wet.transform.SetParent(f, false);
        wet.puddles = puddleObjs.ToArray();
        wet.from = f.position + from;
        wet.to = f.position + to;
        wet.keepClear = new[] { f.position + CannonAt, f.position + CrateAt };

        // ---- соседние пушки -- в ряд по обе стороны окопа (справа и слева)
        var game = f.gameObject.AddComponent<LarpArtillery>();
        var others = new List<LarpGun>();
        var spots = new[] { new Vector3(22f, 0f, 5f), new Vector3(33f, 0f, 2f), new Vector3(44f, 0f, 6f), new Vector3(55f, 0f, 3f),
                            new Vector3(-22f, 0f, 3f), new Vector3(-33f, 0f, 6f), new Vector3(-44f, 0f, 2f), new Vector3(-55f, 0f, 5f) };
        for (int i = 0; i < spots.Length; i++)
        {
            Transform g = PlaceGun(f, "LarpGun_" + (i + 1), i % 2 == 0 ? howitzer : fieldGun, spots[i], out Vector3 mzAt);
            var mz = new GameObject("Muzzle").transform;
            mz.SetParent(g, false);
            mz.position = mzAt;
            Emplacement(f, wall, casing, spots[i], 18 + i * 3, true);
            var lg = g.gameObject.AddComponent<LarpGun>();
            lg.muzzle = mz;
            lg.game = game;
            lg.every = new Vector2(4f + i % 4, 8f + (i % 4) * 1.5f);
            others.Add(lg);
            foreach (var off in new[] { new Vector3(-1.9f, 0f, -1.4f), new Vector3(1.9f, 0f, -2.2f) })    // расчёт
            {
                var s = Soldier(f, "Larper_" + (i + 1), spots[i] + off, ArtillerySoldier.Job.Idle, 0, g);
                s.transform.position = f.position + spots[i] + off;
            }
        }

        // ---- колючка за невидимой стеной, выжженный лес, воронки, огонь, дым, пепел
        for (int i = 0; i < 4; i++)
        {
            Vector3 at = new Vector3(-12f + i * 8f + (i % 2) * 1.5f, 0f, 14.5f + (i % 2) * 3f);
            var w = Prop(coil, f, at, 0.9f, 0f, false);
            w.name = "BarbedWire";
            w.transform.localRotation = Quaternion.Euler(0f, (i % 2) * 8f - 4f, 0f);
        }
        BurntForest(f, mud, scorch);

        game.casings = CasingSetup(f, casing, new[] { f.position + CannonAt, f.position + CrateAt });
        game.puddles = puddles.ToArray();
        game.mud = wet;
        Texture2D leg = BridgeTexture("boot_leg.png", true);
        game.bootLeg = leg != null ? G.CutoutMaterial("M_Lvl3_BootLeg", leg, Color.white) : null;
        game.bootLegAspect = leg != null ? leg.width / (float)leg.height : 0.4f;
        Texture2D arrow = BridgeTexture("drop_arrow.png", true);
        game.arrowMaterial = arrow != null ? G.CutoutMaterial("M_Lvl3_DropArrow", arrow, Color.white) : null;
        game.slipSound = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "mud_slip.wav");
        game.shellIcon = BridgeTexture("shell_icon.png", true);
        game.tapePaper = BridgeTexture("telegraph_tape.png", true);
        game.morse = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "telegraph_morse.wav");
        game.crowd = CrowdSetup(root, army);
        game.crate = crate;
        game.cannon = cannon;
        game.muzzle = muzzle;
        game.start = Field + new Vector3(-5f, 1.1f, -3f);
        game.startYaw = 50f;
        game.army = army;
        game.notebook = BridgeTexture("notebook.png", false);
        game.explosion = BridgeTexture("explosion_atlas.png", true);
        NpcSetupTool.SetupTexture(SoldierTex);
        game.soldierFace = AssetDatabase.LoadAssetAtPath<Texture2D>(SoldierTex);
        game.shellMaterial = brass;
        game.song = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSong);
        game.loadSound = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "shell_load.wav");
        game.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "cannon_fire.wav");
        game.blastSound = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "shell_blast.wav");
        game.pencil = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "pencil.wav");
        foreach (LarpGun lg in others) lg.fireSound = game.fireSound;
        game.others = others.ToArray();
        // командир у ящика -- машет в сторону пушки
        var boss = Soldier(f, "Larper_Commander", new Vector3(-9.5f, 0f, -1.5f), ArtillerySoldier.Job.Idle, 0, cannon);
        boss.transform.position = f.position + new Vector3(-9.5f, 0f, -1.5f);
        BatteryAtmosphere(f);
        SurfaceTextures.BoxUvAll(f, 2f, mud, scorch, planks, posts, wood);
        return game;
    }

    // Толпа скелетов-спрайтов за армией на мосту -- для записи с дрона (картинки -- Level3Tool.BakeCrowdSprites)
    // толпа для записи дрона -- за строем армии (строй смотрит по army.facing; на мосту BridgeRun переставляет её туда,
    // где армия встала)
    static SpriteCrowd CrowdSetup(Transform root, SkeletonArmy army)
    {
        float f = Mathf.Sign(army.facing);
        float a = army.frontX - f * 0.6f, b = army.frontX - f * 56f;
        return Crowd(root, "DroneCrowd", new Vector3(Mathf.Min(a, b), army.deckY, -army.halfWidth + 0.15f),
                     new Vector3(Mathf.Max(a, b), army.deckY, army.halfWidth - 0.15f), 170);
    }

    // толпа спрайтов скелетов (SpriteCrowd) в площадке min..max (мир)
    static SpriteCrowd Crowd(Transform root, string name, Vector3 min, Vector3 max, int count)
    {
        var looks = new List<Material>();
        float aspect = 0.5f;
        for (int i = 0; i < CrowdSprites; i++)
        {
            if (AssetImporter.GetAtPath(BridgeDir + "skeleton_crowd_" + i + ".png") == null) continue;
            Texture2D t = BridgeTexture("skeleton_crowd_" + i + ".png", true);
            looks.Add(G.CutoutMaterial("M_Lvl3_CrowdSkeleton_" + i, t, new Color(0.82f, 0.8f, 0.76f)));
            aspect = t.width / (float)t.height;
        }
        if (looks.Count == 0)
        {
            Debug.LogWarning("[Lvl3] Нет спрайтов толпы (Tools/Level 3/Bake skeleton crowd sprites)");
            return null;
        }
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var crowd = go.AddComponent<SpriteCrowd>();
        crowd.looks = looks.ToArray();
        crowd.aspect = aspect;
        crowd.areaMin = min;
        crowd.areaMax = max;
        crowd.count = count;
        return crowd;
    }

    // Пушка из модели: дуло (объект MuzzleRing) -- на север (+Z), коллайдер по колёсам и лафету
    static Transform PlaceGun(Transform f, string name, GameObject prefab, Vector3 at, out Vector3 muzzleWorld)
    {
        var g = Group(f, name);
        g.localPosition = at;
        muzzleWorld = g.position + new Vector3(0f, 1.2f, 2f);
        if (prefab == null) return g;
        var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
        m.name = prefab.name;
        m.transform.localPosition = Vector3.zero;
        m.transform.localRotation = Quaternion.identity;
        Transform ring = m.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "MuzzleRing");
        if (ring != null)
        {
            Vector3 d = g.InverseTransformPoint(ring.GetComponent<Renderer>().bounds.center);
            m.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
            muzzleWorld = ring.GetComponent<Renderer>().bounds.center;
        }
        // два коллайдера по форме: колёса со щитом (во всю ширину, у оси) и узкий хобот лафета назад до сошника --
        // раньше был один ящик во всю ширину и длину, и сбоку от хобота стояла невидимая стена
        Bounds b = WorldBounds(m);
        float back = b.min.z - g.position.z;                                      // конец лафета (дуло -- на +Z)
        var wheels = g.gameObject.AddComponent<BoxCollider>();
        wheels.center = new Vector3(b.center.x - g.position.x, 0.8f, 0f);
        wheels.size = new Vector3(b.size.x, 1.6f, 1.2f);
        var trail = g.gameObject.AddComponent<BoxCollider>();
        trail.center = new Vector3(0f, 0.45f, (back - 0.6f) * 0.5f);
        trail.size = new Vector3(0.6f, 0.9f, Mathf.Max(0.5f, -0.6f - back));
        return g;
    }

    // Мешки по бокам пушки, кладка спереди (для соседних), куча стреляных гильз сбоку
    static void Emplacement(Transform f, GameObject wall, GameObject casing, Vector3 at, int casings, bool front)
    {
        var e = Group(f, "Emplacement");
        e.localPosition = at;
        foreach (float s in new[] { -1f, 1f })
        {
            PlaceAlong(e, wall, new Vector3(s * 2.7f, 0f, 0.6f), Vector3.forward);
            PlaceAlong(e, wall, new Vector3(s * 2.7f, 0f, -1.6f), Vector3.forward);
        }
        if (front)
        {
            PlaceAlong(e, wall, new Vector3(-1.3f, 0f, 3.4f), Vector3.right);
            PlaceAlong(e, wall, new Vector3(1.3f, 0f, 3.4f), Vector3.right);
        }
        var rnd = new System.Random(at.GetHashCode());
        for (int i = 0; i < casings && casing != null; i++)
        {
            int layer = i < casings * 0.7f ? 0 : 1;
            var c = (GameObject)PrefabUtility.InstantiatePrefab(casing, e);
            c.name = "SpentCasing";
            c.transform.localPosition = new Vector3(1.6f + (float)rnd.NextDouble() * 0.9f, 0.072f + layer * 0.13f, -2.4f + (float)rnd.NextDouble() * 1.6f);
            c.transform.localRotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        }
    }

    // Модель вдоль направления dir (у мешков длинная ось -- X модели)
    static GameObject PlaceAlong(Transform parent, GameObject prefab, Vector3 localPos, Vector3 dir)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg - 90f, 0f);
        return go;
    }

    // Стена окопа от a до b: доски на столбах (столбы -- со стороны окопа, inward), за стеной земля, у высоких -- бруствер
    static void Revetment(Transform parent, Vector3 a, Vector3 b, Vector3 inward, float h, Material planks, Material posts, Material earth, bool berm)
    {
        float len = (b - a).magnitude;
        Vector3 dir = (b - a) / len, mid = (a + b) * 0.5f;
        var rot = Quaternion.LookRotation(dir);
        var w = Group(parent, "Revetment");
        var rnd = new System.Random((int)(a.x * 31 + b.z * 17));
        int n = 0;
        for (float y = 0.11f; y < h; y += 0.215f, n++)
        {
            var bd = Block(w, "Board", mid + Vector3.up * y + inward * (0.03f + (float)rnd.NextDouble() * 0.015f), new Vector3(0.06f, 0.2f, len + 0.3f), planks, false);
            bd.transform.localRotation = rot * Quaternion.Euler(0f, 0f, ((float)rnd.NextDouble() - 0.5f) * 3f);
        }
        for (float t = 0f; t <= len + 0.01f; t += 1.85f)
        {
            var p = Block(w, "Post", a + dir * t + inward * 0.13f + Vector3.up * (h + 0.25f) * 0.5f, new Vector3(0.15f, h + 0.25f, 0.15f), posts, false);
            p.transform.localRotation = rot;
        }
        Block(w, "Earth", mid - inward * 0.55f + Vector3.up * (h * 0.5f - 0.05f), Vector3.Scale(new Vector3(1f, h, len + 1.2f), Vector3.one), earth, false)
            .transform.localRotation = rot;
        if (!berm) return;
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        float tilt = Vector3.Dot(right, inward) > 0f ? 18f : -18f;
        Block(w, "Berm", mid - inward * 2.4f + Vector3.up * (h * 0.5f + 0.1f), new Vector3(3.6f, 0.9f, len + 3f), earth, false)
            .transform.localRotation = rot * Quaternion.Euler(0f, 0f, tilt);
    }

    // Ряд моделей (мешки, куски бруствера) от a до b с шагом step
    static void SandbagLine(Transform parent, GameObject prefab, Vector3 a, Vector3 b, float step)
    {
        if (prefab == null) return;
        float len = (b - a).magnitude;
        Vector3 dir = (b - a) / len;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / step));
        var rnd = new System.Random((int)(a.x * 13 + a.z * 7 + a.y * 3));
        for (int i = 0; i < n; i++)
        {
            var go = PlaceAlong(parent, prefab, a + dir * (len * (i + 0.5f) / n), dir);
            go.transform.localRotation *= Quaternion.Euler(0f, ((float)rnd.NextDouble() - 0.5f) * 6f, 0f);
        }
    }

    // Настил из досок по дну окопа
    static void Duckboards(Transform parent, Vector3 a, Vector3 b, Material wood)
    {
        float len = (b - a).magnitude;
        Vector3 dir = (b - a) / len;
        var rot = Quaternion.LookRotation(dir);
        var d = Group(parent, "Duckboards");
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        foreach (float s in new[] { -0.36f, 0.36f })
            Block(d, "Rail", (a + b) * 0.5f + side * s + Vector3.up * 0.04f, new Vector3(0.08f, 0.08f, len), wood, false).transform.localRotation = rot;
        var rnd = new System.Random((int)(a.x * 5 + a.z * 11));
        for (float t = 0.1f; t < len; t += 0.26f)
        {
            if (rnd.NextDouble() < 0.06) continue;                               // пара досок выбита
            var sl = Block(d, "Slat", a + dir * t + Vector3.up * 0.1f, new Vector3(0.95f, 0.035f, 0.13f), wood, false);
            sl.transform.localRotation = rot * Quaternion.Euler(0f, ((float)rnd.NextDouble() - 0.5f) * 6f, 0f);
        }
    }

    // Гильзы с неба: падают по всему окопу (кроме пушки и ящика), летят справа -- от соседних пушек
    static CasingRain CasingSetup(Transform f, GameObject casing, Vector3[] keepClear)
    {
        var go = new GameObject("CasingRain");
        go.transform.SetParent(f, false);
        var rain = go.AddComponent<CasingRain>();
        rain.casingPrefab = casing;
        rain.shadowMaterial = G.Material("M_Lvl3_CasingShadow", G.Unlit, new Color(0.06f, 0.05f, 0.04f), null);
        rain.areaCenter = f.position + new Vector3((PitMin.x + PitMax.x) * 0.5f, 0f, (PitMin.y + PitMax.y) * 0.5f);
        rain.areaSize = (PitMax - PitMin) - new Vector2(1f, 1f);
        rain.comeFrom = new Vector3(1f, 0f, 0.25f);
        rain.bothSides = true;                                           // соседние пушки -- справа и слева
        rain.keepClear = keepClear;
        rain.clank = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "casing_clank.wav");
        return rain;
    }

    // Выжженный лес вокруг: обгорелые стволы, пни, поваленные деревья; воронки, огонь, дым, пепел
    static void BurntForest(Transform f, Material earth, Material scorch)
    {
        var forest = Group(f, "BurntForest");
        GameObject[] dead = { BatteryPrefab("DeadTree1"), BatteryPrefab("DeadTree2"), BatteryPrefab("DeadTree3") };
        GameObject[] stumps = { BatteryPrefab("Stump1"), BatteryPrefab("Stump2") };
        bool Free(Vector3 p)
        {
            if (p.x > -16f && p.x < 16f && p.z > -15f && p.z < 22f) return false;       // окоп, бруствер, колючка
            if (Mathf.Abs(p.x) > 10f && Mathf.Abs(p.x) < 63f && p.z > -6f && p.z < 13f) return false;   // ряды соседних пушек
            return true;
        }
        var rnd = new System.Random(1917);
        float R() => (float)rnd.NextDouble();
        Vector3 Spot(float r) => new Vector3((R() * 2f - 1f) * r, 0f, (R() * 2f - 1f) * r);
        var placed = new List<Vector3>();
        int trees = 0;
        for (int tries = 0; tries < 4000 && trees < 170; tries++)
        {
            Vector3 p = Spot(78f);
            if (!Free(p) || placed.Exists(o => (o - p).sqrMagnitude < 9f)) continue;
            placed.Add(p);
            var t = (GameObject)PrefabUtility.InstantiatePrefab(dead[rnd.Next(dead.Length)], forest);
            t.name = "DeadTree";
            t.transform.localPosition = p;
            t.transform.localRotation = Quaternion.Euler((R() - 0.5f) * 8f, R() * 360f, (R() - 0.5f) * 8f);
            t.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.35f, R());
            trees++;
        }
        for (int i = 0, n = 0; i < 1500 && n < 45; i++)
        {
            Vector3 p = Spot(70f);
            if (!Free(p)) continue;
            var s = (GameObject)PrefabUtility.InstantiatePrefab(stumps[rnd.Next(stumps.Length)], forest);
            s.name = "Stump";
            s.transform.localPosition = p;
            s.transform.localRotation = Quaternion.Euler(0f, R() * 360f, 0f);
            n++;
        }
        for (int i = 0, n = 0; i < 800 && n < 14; i++)                                          // поваленные
        {
            Vector3 p = Spot(65f);
            if (!Free(p) || !Free(p + Vector3.forward * 5f) || !Free(p - Vector3.forward * 5f)) continue;
            var t = (GameObject)PrefabUtility.InstantiatePrefab(dead[rnd.Next(dead.Length)], forest);
            t.name = "FallenTree";
            t.transform.localPosition = p + Vector3.up * 0.25f;
            t.transform.localRotation = Quaternion.Euler(0f, R() * 360f, 0f) * Quaternion.Euler(84f, 0f, 0f);
            n++;
        }
        // воронки: обожжённое дно и земляной вал из комьев
        for (int i = 0, n = 0; i < 600 && n < 26; i++)
        {
            Vector3 p = Spot(60f);
            if (p.x > -15f && p.x < 15f && p.z > -14f && p.z < 13f) continue;
            float r = Mathf.Lerp(1.4f, 3.4f, R());
            var c = Group(forest, "Crater");
            c.localPosition = p;
            Cylinder(c, "Scorch", new Vector3(0f, 0.02f, 0f), new Vector3(r * 2.2f, 0.01f, r * 2.2f), scorch, false);
            int clods = 9 + (int)(r * 2f);
            for (int k = 0; k < clods; k++)
            {
                float a = k / (float)clods * Mathf.PI * 2f + R() * 0.3f;
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = "Clod";
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.transform.SetParent(c, false);
                s.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                s.transform.localScale = new Vector3(Mathf.Lerp(1f, 1.8f, R()), Mathf.Lerp(0.45f, 0.8f, R()), Mathf.Lerp(0.8f, 1.3f, R())) * (r * 0.45f);
                s.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                s.GetComponent<MeshRenderer>().sharedMaterial = earth;
            }
        }
        // очаги огня (с дрожащим светом) и столбы дыма; дальние дымы -- там, где бой
        var fires = new[] { new Vector3(-24f, 0f, 18f), new Vector3(-31f, 0f, -12f), new Vector3(14f, 0f, 30f), new Vector3(-8f, 0f, 34f),
                            new Vector3(38f, 0f, 24f), new Vector3(27f, 0f, -18f), new Vector3(-40f, 0f, -14f), new Vector3(62f, 0f, 18f) };
        foreach (var p in fires)
        {
            var fire = Group(forest, "Fire");
            fire.localPosition = p;
            var log = BatteryPrefab("Stump1");
            if (log != null) ((GameObject)PrefabUtility.InstantiatePrefab(log, fire)).name = "BurningStump";
            Flames(fire, 0.5f, 1.1f, 40f);
            var l = PointLight(fire, "FireLight", new Vector3(0f, 1.4f, 0f), new Color(1f, 0.5f, 0.18f), 3f, 14f);
            l.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 3f;
            Smoke(fire, Vector3.up * 2f, 3.5f, 0.32f);
        }
        foreach (var p in new[] { new Vector3(-30f, 0f, 70f), new Vector3(10f, 0f, 85f), new Vector3(45f, 0f, 60f), new Vector3(-60f, 0f, 40f) })
        {
            var s = Group(forest, "DistantSmoke");
            s.localPosition = p;
            Smoke(s, Vector3.up * 3f, 9f, 0.45f);
        }
        Ash(f);
    }

    // Столб дыма: серые клубы медленно поднимаются и расплываются
    static void Smoke(Transform parent, Vector3 at, float size, float alpha)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.21f, 0.2f, alpha), new Color(0.42f, 0.4f, 0.38f, alpha));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 70;
        var em = ps.emission;
        em.rateOverTime = 5f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = size * 0.2f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);                          // ветер относит дым
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = SmokeMaterial();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    // Пепел с неба над окопом
    static void Ash(Transform f)
    {
        var go = new GameObject("Ash");
        go.transform.SetParent(f, false);
        go.transform.localPosition = new Vector3(4f, 14f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 9f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.48f, 0.45f, 0.9f), new Color(0.8f, 0.78f, 0.74f, 0.9f));
        main.gravityModifier = 0.02f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;
        var em = ps.emission;
        em.rateOverTime = 50f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(46f, 1f, 40f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.3f;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = SmokeMaterial();
        pr.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    static Material SmokeMaterial()
    {
        string path = MatDir + "Lvl3_Smoke.mat";
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FxTex));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);                                        // обычная прозрачность
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_BLENDMODE_ADD");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Своя дымка над батареей: ближе и серее, чем над мостом (локальный Volume вокруг поля)
    static void BatteryAtmosphere(Transform f)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(BatteryProfilePath);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, BatteryProfilePath);
        }
        if (!p.TryGet(out RetroColorVolume fog))
        {
            fog = p.Add<RetroColorVolume>(false);
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, p);
        }
        fog.fogMax.Override(0.86f);
        fog.fogColor.Override(new Color(0.36f, 0.34f, 0.33f));
        fog.fogStart.Override(14f);
        fog.fogEnd.Override(150f);
        fog.skyFog.Override(0.55f);
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(p);
        var go = new GameObject("BatteryAtmosphere");
        go.transform.SetParent(f, false);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 20f, 0f);
        box.size = new Vector3(190f, 80f, 190f);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = false;
        vol.blendDistance = 10f;
        vol.priority = 5f;
        vol.sharedProfile = p;
    }

    // Префаб из модели батареи: материалы -- по именам (BT_Olive...) с PSX-текстурами, point-фильтр
    static GameObject BatteryPrefab(string name)
    {
        string fbx = BatteryDir + name + ".fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (model == null)
        {
            Debug.LogWarning("[Lvl3] Нет модели " + fbx + " (tools/blender/ww1_battery.py)");
            return null;
        }
        string prefabPath = BatteryDir + name + ".prefab";
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => BatteryMat(m != null ? m.name : "BT_Olive")).ToArray();
        var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        return prefab;
    }

    static readonly Dictionary<string, Material> batteryMats = new Dictionary<string, Material>();

    static Material BatteryMat(string name)
    {
        name = name.Split(' ')[0];
        if (batteryMats.TryGetValue(name, out Material cached) && cached != null) return cached;
        string png = BatteryDir + "Textures/" + name + ".png";
        if (AssetImporter.GetAtPath(png) is TextureImporter ti && ti.filterMode != FilterMode.Point)
        {
            ti.filterMode = FilterMode.Point;
            ti.maxTextureSize = 64;
            ti.SaveAndReimport();
        }
        float smooth = name == "BT_Brass" ? 0.55f : name == "BT_Iron" ? 0.3f : 0.1f;
        float metal = name == "BT_Brass" ? 0.6f : name == "BT_Iron" ? 0.4f : 0f;
        Material m = MatT("Battery_" + name, AssetDatabase.LoadAssetAtPath<Texture2D>(png), Color.white, smooth, metal);
        batteryMats[name] = m;
        return m;
    }
}
