using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Арена мистера Есения Свинтуса за дверью лабиринта -- огромная многоярусная библиотека (как атриум Национальной
// библиотеки, но без парадной лестницы): посередине -- пустой атриум с мраморным полом, вокруг -- три яруса галерей
// с белыми парапетами и деревянными перилами, колонны до стеклянной крыши из треугольников (рёбра-«деревья»),
// по стенам и рядами на галереях -- стеллажи с книгами, красный ковёр галерей. Вдоль маршрутов Свинтуса (PigBoss)
// -- то, что он снесёт (Breakable): торшеры-глобусы, витрины, стопки книг, читальные столы с зелёными лампами,
// большие глобусы, бюсты, картотеки, тележки с книгами, пальмы в кадках.
// Бой (PigBossFight) и свет арены (BossArena) -- объект «Boss Fight». Ноты -- из песни (PigRhythm.Detect), сюда.
// Локальные координаты арены: x -- вправо от входа, z -- вглубь (вход -- z = 0, посередине южной стены), y -- вверх.
public static partial class BoomboxLevelTool
{
    public const string BossDir = "Assets/Game/Assets/Lvl2/Boombox/Boss/";          // tools/sprites/boss_sprites.py
    public const string SongPath = "Assets/Game/Assets/Sounds/Boss/versatile_slowed.mp3";
    public const string RpgDir = "Assets/Game/Assets/SpecialItem/RPG7/";              // tools/blender/rpg7_from_max.py
    public const string RpgPrefabPath = "Assets/Game/Prefabs/Items/RPG7.prefab";
    public const string RpgItemPath = RpgDir + "Item_RPG7.asset";

    public const float ArenaHalfWidth = 22f, ArenaDepth = 56f;
    public const float VoidHalfWidth = 12f, VoidZ0 = 12f, VoidZ1 = 44f;
    public const float TierHeight = 5.5f, RoofHeight = 21.5f;
    public const int Tiers = 3;                                        // галереи над полом
    public const float StackEnd = 5f;                                  // ряды стеллажей на галереях -- на столько от стены

    // ---------------------------------------------------------------- рамка арены

    public static Vector3 ArenaOrigin => Center(Exit) - Dir3(OpenSide(Exit)) * (Cell * 0.5f);
    public static Vector3 ArenaForward => -Dir3(OpenSide(Exit));
    public static Vector3 ArenaRight => Vector3.Cross(Vector3.up, ArenaForward);
    public static Vector3 A(float x, float y, float z) => ArenaOrigin + ArenaRight * x + Vector3.up * y + ArenaForward * z;

    static Vector3 Size(float x, float y, float z) => Abs(ArenaRight * x + ArenaForward * z) + Vector3.up * y;

    // Маршруты Свинтуса (локально): каждый начинается и кончается у «узла» (0, 0, 16) в атриуме
    public static readonly Vector3 Hub = new Vector3(0f, 0f, 16f);
    public static readonly Vector3 LandingLocal = new Vector3(0f, 0f, 20f);       // сюда садится ковёр после победы -- без мебели
    public static readonly Vector3 ExitDoorLocal = new Vector3(0f, 0f, 25f);      // отсюда после победы выезжает дверь на Lvl2
    public static List<Vector3[]> LocalRoutes()
    {
        float g1 = TierHeight, g2 = TierHeight * 2f, wx = VoidHalfWidth + 2.5f;
        return new List<Vector3[]>
        {
            // по атриуму вокруг
            new[] { Hub, new Vector3(8, 0, 18), new Vector3(10, 0, 28), new Vector3(8, 0, 40), new Vector3(0, 0, 41),
                    new Vector3(-8, 0, 40), new Vector3(-10, 0, 28), new Vector3(-8, 0, 18), Hub },
            // по первому этажу под галереями
            new[] { Hub, new Vector3(0, 0, 8), new Vector3(-16.5f, 0, 8), new Vector3(-16.5f, 0, 48), new Vector3(16.5f, 0, 48),
                    new Vector3(16.5f, 0, 8), new Vector3(2, 0, 8), Hub },
            // прыжок на первую галерею, круг по ней, прыжок вниз
            new[] { Hub, new Vector3(-wx, g1, 18), new Vector3(-wx, g1, 47.5f), new Vector3(wx, g1, 47.5f), new Vector3(wx, g1, 8.5f),
                    new Vector3(-2, g1, 8.5f), Hub },
            // восьмёрка по атриуму
            new[] { Hub, new Vector3(7, 0, 24), new Vector3(-7, 0, 34), new Vector3(0, 0, 41), new Vector3(7, 0, 34), new Vector3(-7, 0, 24), Hub },
            // большой прыжок на вторую галерею, круг в обратную сторону
            new[] { Hub, new Vector3(wx, g2, 18), new Vector3(wx, g2, 47.5f), new Vector3(-wx, g2, 47.5f), new Vector3(-wx, g2, 8.5f),
                    new Vector3(2, g2, 8.5f), Hub },
        };
    }

    // Колонны по краю атриума (локально, x и z)
    public static List<Vector2> Columns()
    {
        var list = new List<Vector2>();
        foreach (float sx in new[] { -1f, 1f })
            for (float z = VoidZ0; z <= VoidZ1 + 0.1f; z += 8f) list.Add(new Vector2(sx * VoidHalfWidth, z));
        foreach (float z in new[] { VoidZ0, VoidZ1 })
            foreach (float x in new[] { -4f, 4f }) list.Add(new Vector2(x, z));
        return list;
    }

    // ---------------------------------------------------------------- материалы

    static Material BTex(string name, string file, Color tint, float smooth)
    {
        Texture2D t = SurfaceTextures.Load(BossDir + file);
        return SurfaceTextures.Lit(Dir + name + ".mat", t, tint, smooth);
    }

    static Texture2D SpriteTex(string path, bool point)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogError("[BeerAndDragon] Нет картинки: " + path + " (tools/sprites/boss_sprites.py)"); return null; }
        FilterMode f = point ? FilterMode.Point : FilterMode.Bilinear;
        if (!imp.alphaIsTransparency || imp.filterMode != f || imp.mipmapEnabled || imp.wrapMode != TextureWrapMode.Clamp)
        {
            imp.alphaIsTransparency = true;
            imp.filterMode = f;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material CutoutMat(string name, Texture2D tex)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        string path = Dir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }

    class LibKit
    {
        public Material floor, marble, carpet, books, wood, woodDark, brass, skylight, green, glass, white, globeSea, globeLand,
                        palm, pot, paper, ceiling, charred;
        public Material[] bookColors;
    }

    static LibKit MakeLibKit()
    {
        var k = new LibKit();
        k.floor = BTex("Boss_MarbleFloor", "marble_floor.png", Color.white, 0.55f);
        k.marble = BTex("Boss_MarbleWhite", "marble_white.png", Color.white, 0.5f);
        k.carpet = BTex("Boss_GalleryCarpet", "gallery_carpet.png", Color.white, 0.05f);
        k.books = BTex("Boss_Books", "books.png", Color.white, 0.15f);
        k.wood = Sbs("Boss_Wood", "wood_panel", new Color(0.72f, 0.48f, 0.3f), 0.35f);
        k.woodDark = Mat("Boss_WoodDark", new Color(0.3f, 0.18f, 0.1f), 0.4f);
        k.brass = Mat("Boss_Brass", new Color(0.78f, 0.6f, 0.28f), 0.75f);
        k.skylight = Mat("Boss_Skylight", Color.white, 0.2f, new Color(0.85f, 0.9f, 1f) * 1.1f);
        Texture2D sky = SurfaceTextures.Load(BossDir + "skylight.png");
        k.skylight.SetTexture("_BaseMap", sky);
        k.skylight.SetTexture("_EmissionMap", sky);
        k.green = Mat("Boss_LampGreen", new Color(0.1f, 0.55f, 0.25f), 0.6f, new Color(0.25f, 1f, 0.45f) * 0.9f);
        k.glass = Glass("Boss_Glass", null, new Color(0.7f, 0.85f, 0.9f, 0.25f));
        k.white = Mat("Boss_GlobeLight", new Color(1f, 0.97f, 0.9f), 0.3f, new Color(1f, 0.92f, 0.75f) * 1.6f);
        k.globeSea = Mat("Boss_GlobeSea", new Color(0.25f, 0.45f, 0.6f), 0.5f);
        k.globeLand = Mat("Boss_GlobeLand", new Color(0.75f, 0.62f, 0.35f), 0.4f);
        k.palm = Mat("Boss_Palm", new Color(0.2f, 0.45f, 0.15f), 0.2f);
        k.pot = Mat("Boss_Pot", new Color(0.55f, 0.3f, 0.15f), 0.3f);
        k.paper = Mat("Boss_Paper", new Color(0.93f, 0.9f, 0.82f), 0.1f);
        k.ceiling = Mat("Boss_Ceiling", new Color(0.92f, 0.91f, 0.88f), 0.2f);
        k.charred = Mat("Boss_Charred", new Color(0.07f, 0.055f, 0.045f), 0.05f);
        k.bookColors = new[]
        {
            Mat("Boss_Book0", new Color(0.47f, 0.11f, 0.09f), 0.2f), Mat("Boss_Book1", new Color(0.15f, 0.23f, 0.16f), 0.2f),
            Mat("Boss_Book2", new Color(0.11f, 0.16f, 0.27f), 0.2f), Mat("Boss_Book3", new Color(0.59f, 0.47f, 0.27f), 0.2f),
            Mat("Boss_Book4", new Color(0.82f, 0.77f, 0.63f), 0.2f),
        };
        return k;
    }

    // ---------------------------------------------------------------- сборка

    public static GameObject BuildBossArena(Transform root)
    {
        LibKit k = MakeLibKit();
        Transform arena = Group(root, "Boss Arena");
        Vector3 f = ArenaForward;
        float hw = ArenaHalfWidth, d = ArenaDepth;
        int ground = LayerMask.NameToLayer("Ground");

        // пол и стены
        GameObject fl = Block(arena, "Floor", A(0f, -0.25f, d * 0.5f), Size(hw * 2f, 0.5f, d), k.floor, 8f);
        if (ground >= 0) fl.layer = ground;
        Transform walls = Group(arena, "Walls");
        Block(walls, "Wall_N", A(0f, RoofHeight * 0.5f, d + 0.3f), Size(hw * 2f + 1.2f, RoofHeight, 0.6f), k.marble, 4f);
        Block(walls, "Wall_W", A(-hw - 0.3f, RoofHeight * 0.5f, d * 0.5f), Size(0.6f, RoofHeight, d), k.marble, 4f);
        Block(walls, "Wall_E", A(hw + 0.3f, RoofHeight * 0.5f, d * 0.5f), Size(0.6f, RoofHeight, d), k.marble, 4f);
        float door = Cell * 0.5f;
        // южная стена -- тонкая и целиком по эту сторону края лабиринта: в стены лабиринта не залезает (иначе грани мерцают)
        Block(walls, "Wall_S_L", A(-(hw + door) * 0.5f, RoofHeight * 0.5f, 0.05f), Size(hw - door, RoofHeight, 0.1f), k.marble, 4f);
        Block(walls, "Wall_S_R", A((hw + door) * 0.5f, RoofHeight * 0.5f, 0.05f), Size(hw - door, RoofHeight, 0.1f), k.marble, 4f);
        Block(walls, "Wall_S_Top", A(0f, (WallHeight + RoofHeight) * 0.5f, 0.05f), Size(door * 2f, RoofHeight - WallHeight, 0.1f), k.marble, 4f);

        // галереи, парапеты, колонны
        Transform gal = Group(arena, "Galleries");
        for (int t = 1; t <= Tiers; t++)
        {
            float y = t * TierHeight;
            foreach (var (cx, cz, sx, sz) in GalleryBands())
            {
                GameObject slab = Block(gal, $"Slab{t}", A(cx, y - 0.27f, cz), Size(sx, 0.5f, sz), k.marble, 4f);
                if (ground >= 0) slab.layer = ground;
                Block(gal, $"Carpet{t}", A(cx, y + 0.005f, cz), Size(sx - 0.02f, 0.02f, sz - 0.02f), k.carpet, 3f, false);
            }
            Parapets(gal, k, y);
        }
        Transform cols = Group(arena, "Columns");
        foreach (Vector2 c in Columns())
        {
            Block(cols, "Column", A(c.x, (RoofHeight - 3.5f) * 0.5f, c.y), Size(1f, RoofHeight - 3.5f, 1f), k.marble, 3f);
            Branches(cols, k, c);
        }

        Roof(arena, k);
        Shelves(arena, k);
        GroundDecor(arena, k);
        Transform props = Group(arena, "Breakables");
        int placed = PlaceBreakables(props, k);
        placed += ShelfBreaks(props, k);

        // свет: солнце сквозь крышу (включает BossArena) и тёплые лампы под галереями
        var sunGo = new GameObject("Arena Sun");
        sunGo.transform.SetParent(arena, false);
        sunGo.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(25f, Vector3.up) * (f * 0.6f + Vector3.down), Vector3.up);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.None;
        sun.enabled = false;
        Transform lamps = Group(arena, "Lamps");
        foreach (Vector3 p in new[] { new Vector3(-17, 4f, 10), new Vector3(17, 4f, 10), new Vector3(-17, 4f, 30), new Vector3(17, 4f, 30),
                                      new Vector3(-17, 4f, 50), new Vector3(17, 4f, 50), new Vector3(0, 4f, 50), new Vector3(0, 4f, 6) })
            Lamp(lamps, A(p.x, p.y, p.z), new Color(1f, 0.82f, 0.6f), 2.2f, 14f);

        foreach (Transform group in arena)                        // неподвижное -- в статический батчинг
            if (group != props && group != lamps && group != sunGo.transform)
                foreach (Transform t in group.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

        LibraryHaze(arena);
        GameObject fight = BuildFight(root, arena, k, sun);
        Debug.Log($"[BeerAndDragon] Арена Свинтуса: {placed} ломающихся предметов");
        return fight;
    }

    // Внутри -- своя дымка поверх общей оранжевой (RetroColorVolume): светлая, тёплая, дальняя -- мрамор остаётся белым
    static void LibraryHaze(Transform arena)
    {
        string path = Dir + "Boss_LibraryHaze.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
        if (!profile.TryGet(out RetroColorVolume fog))
        {
            fog = profile.Add<RetroColorVolume>(false);
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, profile);
        }
        fog.fogColor.Override(new Color(0.93f, 0.89f, 0.8f));
        fog.fogStart.Override(18f);
        fog.fogEnd.Override(110f);
        fog.fogMax.Override(0.45f);
        fog.skyFog.Override(0.2f);
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(profile);

        var go = new GameObject("Library Haze");
        go.transform.SetParent(arena, false);
        go.transform.position = A(0f, RoofHeight * 0.5f, ArenaDepth * 0.5f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = Size(ArenaHalfWidth * 2f, RoofHeight + 4f, ArenaDepth);
        var v = go.AddComponent<Volume>();
        v.isGlobal = false;
        v.blendDistance = 3f;
        v.priority = 20f;
        v.sharedProfile = profile;
    }

    // Полосы галереи: центр x, центр z, размер x, размер z
    static IEnumerable<(float, float, float, float)> GalleryBands()
    {
        float hw = ArenaHalfWidth, d = ArenaDepth, vw = VoidHalfWidth;
        yield return (0f, VoidZ0 * 0.5f, hw * 2f, VoidZ0);
        yield return (0f, (VoidZ1 + d) * 0.5f, hw * 2f, d - VoidZ1);
        yield return (-(hw + vw) * 0.5f, (VoidZ0 + VoidZ1) * 0.5f, hw - vw, VoidZ1 - VoidZ0);
        yield return ((hw + vw) * 0.5f, (VoidZ0 + VoidZ1) * 0.5f, hw - vw, VoidZ1 - VoidZ0);
    }

    static void Parapets(Transform gal, LibKit k, float y)
    {
        float vw = VoidHalfWidth, len = VoidZ1 - VoidZ0;
        void Run(Vector3 c, Vector3 size)
        {
            Block(gal, "Parapet", c + Vector3.up * 0.55f, size + Vector3.up * 1.1f, k.marble, 2f);
            Block(gal, "Rail", c + Vector3.up * 1.15f, Abs(size) + new Vector3(0.12f, 0.1f, 0.12f), k.wood, 1f, false);
        }
        Run(A(-vw, y, (VoidZ0 + VoidZ1) * 0.5f), Size(0.35f, 0f, len));
        Run(A(vw, y, (VoidZ0 + VoidZ1) * 0.5f), Size(0.35f, 0f, len));
        Run(A(0f, y, VoidZ0), Size(vw * 2f, 0f, 0.35f));
        Run(A(0f, y, VoidZ1), Size(vw * 2f, 0f, 0.35f));
    }

    // Верх колонны -- «дерево»: четыре распорки к крыше
    static void Branches(Transform cols, LibKit k, Vector2 c)
    {
        Vector3 top = A(c.x, RoofHeight - 3.5f, c.y);
        foreach (var (dx, dz) in new[] { (2.6f, 2.6f), (-2.6f, 2.6f), (2.6f, -2.6f), (-2.6f, -2.6f) })
        {
            Vector3 end = A(c.x + dx, RoofHeight - 0.3f, c.y + dz);
            Strut(cols, k.marble, top, end, 0.22f);
        }
    }

    static void Strut(Transform parent, Material m, Vector3 a, Vector3 b, float thick)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Strut";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = (a + b) * 0.5f;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        go.transform.localScale = new Vector3(thick, Vector3.Distance(a, b) * 0.5f, thick);
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    // Крыша: над галереями -- белый потолок, над атриумом -- стеклянный фонарь из треугольников и решётка рёбер
    static void Roof(Transform arena, LibKit k)
    {
        Transform roof = Group(arena, "Roof");
        foreach (var (cx, cz, sx, sz) in GalleryBands())
            Block(roof, "Ceiling", A(cx, RoofHeight + 0.25f, cz), Size(sx, 0.5f, sz), k.ceiling, 4f);
        GameObject sky = Block(roof, "Skylight", A(0f, RoofHeight + 0.3f, (VoidZ0 + VoidZ1) * 0.5f),
                               Size(VoidHalfWidth * 2f, 0.4f, VoidZ1 - VoidZ0), k.skylight, 6f, false);
        sky.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        // рёбра: в трёх направлениях (0, 60, 120 градусов) через 4 м
        float vw = VoidHalfWidth, cz0 = (VoidZ0 + VoidZ1) * 0.5f, half = (VoidZ1 - VoidZ0) * 0.5f;
        foreach (float ang in new[] { 0f, 60f, 120f })
        {
            Vector2 dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            for (float o = -24f; o <= 24f; o += 4f)
            {
                // отрезок прямой p = nrm*o + dir*s внутри прямоугольника |x|<=vw, |z|<=half
                float s0 = -100f, s1 = 100f;
                Clip(nrm.x * o, dir.x, vw, ref s0, ref s1);
                Clip(nrm.y * o, dir.y, half, ref s0, ref s1);
                if (s1 - s0 < 1f) continue;
                Vector2 a = nrm * o + dir * s0, b = nrm * o + dir * s1;
                Strut(roof, k.ceiling, A(a.x, RoofHeight - 0.05f, cz0 + a.y), A(b.x, RoofHeight - 0.05f, cz0 + b.y), 0.25f);
            }
        }
    }

    static void Clip(float p, float d, float lim, ref float s0, ref float s1)
    {
        if (Mathf.Abs(d) < 1e-4f) { if (Mathf.Abs(p) > lim) { s0 = 1f; s1 = 0f; } return; }
        float a = (-lim - p) / d, b = (lim - p) / d;
        s0 = Mathf.Max(s0, Mathf.Min(a, b));
        s1 = Mathf.Min(s1, Mathf.Max(a, b));
    }

    // Стеллажи: по стенам на всех ярусах, на галереях -- ещё ряды поперёк от стены (StackEnd м)
    static void Shelves(Transform arena, LibKit k)
    {
        Transform sh = Group(arena, "Bookshelves");
        float hw = ArenaHalfWidth, d = ArenaDepth;
        for (int t = 0; t <= Tiers; t++)
        {
            float y = t * TierHeight, h = t == 0 ? 3.6f : 2.9f;
            // по стенам (на первом этаже у входа -- проём)
            Shelf(sh, k, A(-hw + 0.25f, y, d * 0.5f), d - 1f, h, ArenaRight);
            Shelf(sh, k, A(hw - 0.25f, y, d * 0.5f), d - 1f, h, -ArenaRight);
            Shelf(sh, k, A(0f, y, d - 0.25f), hw * 2f - 1f, h, -ArenaForward);
            float sideLen = hw - Cell * 0.5f - 1.5f;
            foreach (float s in new[] { -1f, 1f })
                Shelf(sh, k, A(s * (hw - sideLen * 0.5f - 0.5f), y, 0.25f), sideLen, h, ArenaForward);
            if (t == 0) continue;
            // ряды на галереях
            for (float z = VoidZ0 + 1.5f; z <= VoidZ1 - 1.5f; z += 3.2f)
                foreach (float s in new[] { -1f, 1f })
                    Stack(sh, k, A(s * (hw - 0.5f - StackEnd * 0.5f), y, z), StackEnd, h, ArenaRight);
            for (float x = -hw + 2f; x <= hw - 2f; x += 3.2f)
            {
                Stack(sh, k, A(x, y, d - 0.5f - StackEnd * 0.5f), StackEnd, h, ArenaForward);
                Stack(sh, k, A(x, y, 0.5f + StackEnd * 0.5f), StackEnd, h, ArenaForward);
            }
        }
    }

    // Стеллаж у стены: деревянный короб, лицом (книгами) к face
    static void Shelf(Transform p, LibKit k, Vector3 basePos, float length, float h, Vector3 face)
    {
        Vector3 along = Vector3.Cross(Vector3.up, face);
        Block(p, "Shelf", basePos + Vector3.up * h * 0.5f, Abs(along * length + face * 0.5f) + Vector3.up * h, k.woodDark, 2f, true);
        GameObject books = Block(p, "Books", basePos + Vector3.up * (h * 0.5f) + face * 0.26f, Abs(along * (length - 0.1f) + face * 0.02f) + Vector3.up * (h - 0.15f), k.books, h - 0.15f, false);
        books.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // Двусторонний ряд: книги с обеих сторон, торцы -- дерево
    static void Stack(Transform p, LibKit k, Vector3 basePos, float length, float h, Vector3 along)
    {
        Vector3 face = Vector3.Cross(along, Vector3.up);
        Block(p, "Stack", basePos + Vector3.up * h * 0.5f, Abs(along * length + face * 0.7f) + Vector3.up * h, k.woodDark, 2f, true);
        foreach (float s in new[] { -1f, 1f })
            Block(p, "Books", basePos + Vector3.up * (h * 0.5f) + face * (0.36f * s), Abs(along * (length - 0.2f) + face * 0.02f) + Vector3.up * (h - 0.15f), k.books, h - 0.15f, false);
    }

    // Атриум: мраморный бордюр по краю, низкие витрины вдоль колонн
    static void GroundDecor(Transform arena, LibKit k)
    {
        Transform g = Group(arena, "Atrium Decor");
        float vw = VoidHalfWidth;
        Block(g, "Border_W", A(-vw + 0.6f, 0.01f, (VoidZ0 + VoidZ1) * 0.5f), Size(0.5f, 0.02f, VoidZ1 - VoidZ0 - 1f), k.woodDark, 1f, false);
        Block(g, "Border_E", A(vw - 0.6f, 0.01f, (VoidZ0 + VoidZ1) * 0.5f), Size(0.5f, 0.02f, VoidZ1 - VoidZ0 - 1f), k.woodDark, 1f, false);
        Block(g, "Border_S", A(0f, 0.01f, VoidZ0 + 0.6f), Size(vw * 2f - 1f, 0.02f, 0.5f), k.woodDark, 1f, false);
        Block(g, "Border_N", A(0f, 0.01f, VoidZ1 - 0.6f), Size(vw * 2f - 1f, 0.02f, 0.5f), k.woodDark, 1f, false);
        Block(g, "Rug", A(0f, 0.012f, 29f), Size(9f, 0.02f, 12f), k.carpet, 3f, false);   // начинается за местом посадки ковра
    }

    // ---------------------------------------------------------------- что ломается

    enum Prop { GlobeLamp, Display, BookPile, Reading, BigGlobe, Bust, Catalog, Cart, Palm }

    static int PlaceBreakables(Transform props, LibKit k)
    {
        var rng = new System.Random(4242);
        List<Vector3[]> routes = LocalRoutes();
        var used = new List<Vector3>();
        int n = 0;
        foreach (Vector3[] route in routes)
            for (int i = 0; i + 1 < route.Length; i++)
            {
                Vector3 a = route[i], b = route[i + 1];
                if (Mathf.Abs(a.y - b.y) > 0.5f) continue;                       // прыжок -- нечего сносить
                Vector3 seg = b - a;
                float len = seg.magnitude;
                Vector3 dir = seg / Mathf.Max(len, 0.01f);
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                for (float s = 3f; s < len - 2f; s += 6.5f)
                {
                    Vector3 p = a + dir * s + side * (((n + i) % 2 == 0 ? 1f : -1f) * 1.3f);
                    if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(Hub.x, 0f, Hub.z)) < 4f) continue;
                    if (p.y < 0.5f && Vector3.Distance(new Vector3(p.x, 0f, p.z), LandingLocal) < 3.5f) continue;
                    if (p.y < 0.5f && Vector3.Distance(new Vector3(p.x, 0f, p.z), ExitDoorLocal) < 3f) continue;
                    if (Blocked(p, used)) continue;
                    used.Add(p);
                    Prop kind = PickProp(p, rng);
                    BuildProp(props, k, kind, A(p.x, p.y, p.z), Quaternion.LookRotation(ArenaRight * side.x + ArenaForward * side.z), rng);
                    n++;
                }
            }
        return n;
    }

    static bool Blocked(Vector3 p, List<Vector3> used)
    {
        foreach (Vector2 c in Columns()) if (Vector2.Distance(new Vector2(p.x, p.z), c) < 1.8f) return true;
        foreach (Vector3 u in used) if (Mathf.Abs(u.y - p.y) < 1f && Vector3.Distance(u, p) < 3f) return true;
        if (p.y > 0.5f && (Mathf.Abs(Mathf.Abs(p.x) - VoidHalfWidth) < 0.9f)) return true;    // в парапет не ставим
        return false;
    }

    static Prop PickProp(Vector3 p, System.Random rng)
    {
        bool atrium = p.y < 0.5f && Mathf.Abs(p.x) < VoidHalfWidth && p.z > VoidZ0 && p.z < VoidZ1;
        Prop[] set = atrium ? new[] { Prop.GlobeLamp, Prop.Display, Prop.BookPile, Prop.BigGlobe, Prop.Bust, Prop.Palm, Prop.Reading }
                   : p.y < 0.5f ? new[] { Prop.Reading, Prop.Catalog, Prop.Display, Prop.BookPile, Prop.GlobeLamp }
                   : new[] { Prop.Reading, Prop.Cart, Prop.BookPile, Prop.Palm, Prop.Catalog };
        return set[rng.Next(set.Length)];
    }

    static void BuildProp(Transform props, LibKit k, Prop kind, Vector3 pos, Quaternion rot, System.Random rng)
    {
        var go = new GameObject(kind.ToString());
        go.transform.SetParent(props, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        Transform v = new GameObject("Visual").transform;
        v.SetParent(go.transform, false);
        var br = go.AddComponent<Breakable>();
        br.visual = v;
        br.radius = 2.1f;
        Color wood = new Color(0.4f, 0.25f, 0.13f);
        Vector3 col = Vector3.zero;
        switch (kind)
        {
            case Prop.GlobeLamp:
                Part(v, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 1.5f, 0f), new Vector3(0.12f, 1.5f, 0.12f), k.brass);
                Part(v, PrimitiveType.Cylinder, "Foot", new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.05f, 0.6f), k.brass);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 72f * Mathf.Deg2Rad;
                    Vector3 o = i == 4 ? new Vector3(0f, 3.35f, 0f) : new Vector3(Mathf.Cos(a) * 0.32f, 3.05f, Mathf.Sin(a) * 0.32f);
                    Part(v, PrimitiveType.Sphere, "Globe", o, Vector3.one * 0.38f, k.white);
                }
                br.colors = new[] { new Color(0.78f, 0.6f, 0.28f), new Color(1f, 0.97f, 0.9f) };
                col = new Vector3(0.6f, 3.4f, 0.6f);
                break;
            case Prop.Display:
                Part(v, PrimitiveType.Cube, "Base", new Vector3(0f, 0.4f, 0f), new Vector3(1.8f, 0.8f, 0.9f), k.woodDark);
                Part(v, PrimitiveType.Cube, "Glass", new Vector3(0f, 0.95f, 0f), new Vector3(1.7f, 0.3f, 0.8f), k.glass);
                for (int i = 0; i < 4; i++)
                    Part(v, PrimitiveType.Cube, "Book", new Vector3(-0.6f + i * 0.4f, 0.84f, 0f), new Vector3(0.28f, 0.05f, 0.38f), k.bookColors[rng.Next(k.bookColors.Length)],
                         Quaternion.Euler(0f, rng.Next(-15, 15), 0f));
                br.colors = new[] { wood, new Color(0.75f, 0.85f, 0.9f) };
                br.books = true;
                col = new Vector3(1.8f, 1.1f, 0.9f);
                break;
            case Prop.BookPile:
                int count = rng.Next(6, 11);
                for (int i = 0; i < count; i++)
                    Part(v, PrimitiveType.Cube, "Book", new Vector3((float)rng.NextDouble() * 0.1f, 0.05f + i * 0.1f, 0f), new Vector3(0.5f, 0.09f, 0.36f),
                         k.bookColors[rng.Next(k.bookColors.Length)], Quaternion.Euler(0f, rng.Next(-25, 25), 0f));
                br.chunks = 4;
                br.books = true;
                br.colors = new[] { new Color(0.5f, 0.15f, 0.1f) };
                col = new Vector3(0.6f, count * 0.1f, 0.5f);
                break;
            case Prop.Reading:
                Part(v, PrimitiveType.Cube, "Top", new Vector3(0f, 0.78f, 0f), new Vector3(2.2f, 0.08f, 1.1f), k.wood);
                foreach (float x in new[] { -1f, 1f })
                    Part(v, PrimitiveType.Cube, "Side", new Vector3(x, 0.38f, 0f), new Vector3(0.08f, 0.76f, 1f), k.woodDark);
                foreach (float x in new[] { -0.55f, 0.55f })
                {
                    Part(v, PrimitiveType.Cylinder, "LampStem", new Vector3(x, 0.98f, 0.25f), new Vector3(0.04f, 0.18f, 0.04f), k.brass);
                    Part(v, PrimitiveType.Cylinder, "LampShade", new Vector3(x, 1.18f, 0.2f), new Vector3(0.45f, 0.07f, 0.2f), k.green, Quaternion.Euler(0f, 0f, 90f));
                    Part(v, PrimitiveType.Cube, "OpenBook", new Vector3(x, 0.83f, -0.15f), new Vector3(0.45f, 0.02f, 0.3f), k.paper);
                }
                br.colors = new[] { wood, new Color(0.1f, 0.55f, 0.25f) };
                br.books = true;
                col = new Vector3(2.2f, 0.85f, 1.1f);
                break;
            case Prop.BigGlobe:
                Part(v, PrimitiveType.Cylinder, "Stand", new Vector3(0f, 0.45f, 0f), new Vector3(0.25f, 0.45f, 0.25f), k.woodDark);
                Part(v, PrimitiveType.Sphere, "Globe", new Vector3(0f, 1.45f, 0f), Vector3.one * 1.3f, k.globeSea);
                Part(v, PrimitiveType.Sphere, "Land", new Vector3(0.25f, 1.6f, -0.3f), new Vector3(0.7f, 0.6f, 0.75f), k.globeLand);
                Part(v, PrimitiveType.Cylinder, "Ring", new Vector3(0f, 1.45f, 0f), new Vector3(1.5f, 0.02f, 1.5f), k.brass, Quaternion.Euler(0f, 0f, 70f));
                br.colors = new[] { new Color(0.25f, 0.45f, 0.6f), new Color(0.75f, 0.62f, 0.35f) };
                col = new Vector3(1.4f, 2.1f, 1.4f);
                break;
            case Prop.Bust:
                Part(v, PrimitiveType.Cube, "Pedestal", new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 1.2f, 0.6f), k.marble);
                Part(v, PrimitiveType.Sphere, "Chest", new Vector3(0f, 1.45f, 0f), new Vector3(0.7f, 0.45f, 0.4f), k.marble);
                Part(v, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.85f, 0f), new Vector3(0.36f, 0.44f, 0.38f), k.marble);
                br.colors = new[] { new Color(0.92f, 0.91f, 0.88f) };
                col = new Vector3(0.6f, 2.1f, 0.6f);
                break;
            case Prop.Catalog:
                Part(v, PrimitiveType.Cube, "Body", new Vector3(0f, 0.65f, 0f), new Vector3(1.2f, 1.3f, 0.6f), k.wood);
                for (int y = 0; y < 5; y++)
                    for (int x = 0; x < 4; x++)
                        Part(v, PrimitiveType.Cube, "Handle", new Vector3(-0.45f + x * 0.3f, 0.2f + y * 0.24f, 0.31f), new Vector3(0.08f, 0.03f, 0.02f), k.brass);
                br.colors = new[] { new Color(0.72f, 0.48f, 0.3f), new Color(0.93f, 0.9f, 0.82f) };
                col = new Vector3(1.2f, 1.3f, 0.6f);
                break;
            case Prop.Cart:
                Part(v, PrimitiveType.Cube, "Tray", new Vector3(0f, 0.55f, 0f), new Vector3(1.1f, 0.06f, 0.55f), k.woodDark);
                Part(v, PrimitiveType.Cube, "Tray2", new Vector3(0f, 0.2f, 0f), new Vector3(1.1f, 0.06f, 0.55f), k.woodDark);
                for (int i = 0; i < 7; i++)
                    Part(v, PrimitiveType.Cube, "Book", new Vector3(-0.45f + i * 0.15f, 0.72f, 0f), new Vector3(0.1f, 0.3f, 0.24f), k.bookColors[rng.Next(k.bookColors.Length)],
                         Quaternion.Euler(0f, 0f, rng.Next(-8, 8)));
                br.books = true;
                br.colors = new[] { new Color(0.3f, 0.18f, 0.1f) };
                col = new Vector3(1.1f, 0.9f, 0.55f);
                break;
            case Prop.Palm:
                Part(v, PrimitiveType.Cylinder, "Pot", new Vector3(0f, 0.35f, 0f), new Vector3(0.7f, 0.35f, 0.7f), k.pot);
                Part(v, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.2f, 0f), new Vector3(0.12f, 0.6f, 0.12f), k.woodDark);
                for (int i = 0; i < 6; i++)
                    Part(v, PrimitiveType.Sphere, "Leaf", new Vector3(0f, 1.9f, 0f), new Vector3(0.25f, 0.08f, 1.5f), k.palm,
                         Quaternion.Euler(-25f, i * 60f, 0f));
                br.colors = new[] { new Color(0.55f, 0.3f, 0.15f), new Color(0.2f, 0.45f, 0.15f) };
                col = new Vector3(0.7f, 2f, 0.7f);
                break;
        }
        br.wreck = Wreck(go.transform, k, kind, rng);
        br.papers = br.books ? 12 : 3;
        var bc = go.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, col.y * 0.5f, 0f);
        bc.size = col;
    }

    // Сломанный вид предмета (выключен; Breakable включает его после взрыва): всё повалено, погнуто, разбито
    static Transform Wreck(Transform go, LibKit k, Prop kind, System.Random rng)
    {
        var w = new GameObject("Wreck").transform;
        w.SetParent(go, false);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Quaternion Y(float deg) => Quaternion.Euler(0f, deg, 0f);
        void Books(int n, float r)
        {
            for (int i = 0; i < n; i++)
                Part(w, PrimitiveType.Cube, "Book", new Vector3(R(-r, r), 0.05f, R(-r, r)), new Vector3(0.36f, 0.09f, 0.26f),
                     k.bookColors[rng.Next(k.bookColors.Length)], Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f)));
        }
        void Sheets(int n, float r)
        {
            for (int i = 0; i < n; i++)
                Part(w, PrimitiveType.Cube, "Sheet", new Vector3(R(-r, r), 0.012f, R(-r, r)), new Vector3(0.22f, 0.01f, 0.3f), k.paper, Y(R(0f, 360f)));
        }
        void Shards(int n, float r, Material m, float s)
        {
            for (int i = 0; i < n; i++)
                Part(w, PrimitiveType.Cube, "Shard", new Vector3(R(-r, r), 0.02f, R(-r, r)), new Vector3(s * R(0.5f, 1.2f), 0.02f, s * R(0.4f, 1f)), m, Y(R(0f, 360f)));
        }
        switch (kind)
        {
            case Prop.GlobeLamp:      // торшер переломлен: низ стоит, верх с плафонами лежит, плафоны разбиты
                Part(w, PrimitiveType.Cylinder, "Foot", new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.05f, 0.6f), k.brass);
                Part(w, PrimitiveType.Cylinder, "Stump", new Vector3(0f, 0.55f, 0f), new Vector3(0.12f, 0.55f, 0.12f), k.brass, Quaternion.Euler(0f, 0f, 8f));
                Part(w, PrimitiveType.Cylinder, "Pole", new Vector3(1.05f, 0.12f, 0.2f), new Vector3(0.12f, 0.95f, 0.12f), k.brass, Quaternion.Euler(0f, 12f, 88f));
                for (int i = 0; i < 3; i++)
                    Part(w, PrimitiveType.Sphere, "Globe", new Vector3(1.9f + R(-0.3f, 0.4f), 0.12f, R(-0.6f, 0.6f)), new Vector3(0.38f, 0.2f, 0.38f), k.paper);
                Shards(7, 1.3f, k.paper, 0.14f);
                break;
            case Prop.Display:        // от витрины -- основание, стекло на полу, книги вывалились
                Part(w, PrimitiveType.Cube, "Base", new Vector3(0f, 0.32f, 0f), new Vector3(1.8f, 0.64f, 0.9f), k.woodDark, Quaternion.Euler(0f, 0f, 4f));
                Part(w, PrimitiveType.Cube, "Burnt", new Vector3(0.3f, 0.645f, 0f), new Vector3(1.1f, 0.01f, 0.8f), k.charred);
                Shards(10, 1.4f, k.glass, 0.3f);
                Books(4, 1.1f);
                break;
            case Prop.BookPile:       // стопка разлетелась по полу
                Books(9, 1.2f);
                Sheets(6, 1.4f);
                break;
            case Prop.Reading:        // стол сломан пополам, лампы на полу
                Part(w, PrimitiveType.Cube, "TopL", new Vector3(-0.6f, 0.42f, 0f), new Vector3(1.15f, 0.08f, 1.1f), k.wood, Quaternion.Euler(0f, 0f, 32f));
                Part(w, PrimitiveType.Cube, "TopR", new Vector3(0.75f, 0.05f, 0.15f), new Vector3(1.05f, 0.08f, 1.1f), k.wood, Y(14f));
                Part(w, PrimitiveType.Cube, "Side", new Vector3(-1f, 0.38f, 0f), new Vector3(0.08f, 0.76f, 1f), k.woodDark);
                Part(w, PrimitiveType.Cube, "SideDown", new Vector3(1.3f, 0.05f, -0.5f), new Vector3(0.76f, 0.08f, 1f), k.woodDark, Y(25f));
                Part(w, PrimitiveType.Cylinder, "Shade", new Vector3(0.2f, 0.12f, -0.8f), new Vector3(0.45f, 0.07f, 0.2f), k.green, Quaternion.Euler(0f, 40f, 90f));
                Part(w, PrimitiveType.Cube, "Burnt", new Vector3(0.75f, 0.1f, 0.15f), new Vector3(0.6f, 0.01f, 0.7f), k.charred, Y(14f));
                Sheets(5, 1.2f);
                break;
            case Prop.BigGlobe:       // глобус скатился с подставки, кольцо лежит
                Part(w, PrimitiveType.Cylinder, "Stand", new Vector3(0.35f, 0.25f, 0f), new Vector3(0.25f, 0.45f, 0.25f), k.woodDark, Quaternion.Euler(0f, 0f, 90f));
                Part(w, PrimitiveType.Sphere, "Globe", new Vector3(-0.9f, 0.5f, 0.4f), Vector3.one * 1.2f, k.globeSea);
                Part(w, PrimitiveType.Sphere, "Land", new Vector3(-0.7f, 0.75f, 0.1f), new Vector3(0.7f, 0.6f, 0.7f), k.globeLand);
                Part(w, PrimitiveType.Sphere, "Dent", new Vector3(-0.85f, 0.95f, 0.75f), new Vector3(0.5f, 0.3f, 0.4f), k.charred);
                Part(w, PrimitiveType.Cylinder, "Ring", new Vector3(0.4f, 0.03f, -0.6f), new Vector3(1.5f, 0.02f, 1.5f), k.brass, Quaternion.Euler(6f, 0f, 0f));
                break;
            case Prop.Bust:           // бюст отбит: пьедестал обломан, голова откатилась
                Part(w, PrimitiveType.Cube, "Pedestal", new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.6f), k.marble, Quaternion.Euler(0f, 0f, 3f));
                Part(w, PrimitiveType.Sphere, "Chest", new Vector3(0.7f, 0.2f, 0.3f), new Vector3(0.7f, 0.4f, 0.45f), k.marble, Quaternion.Euler(70f, 30f, 0f));
                Part(w, PrimitiveType.Sphere, "Head", new Vector3(-0.6f, 0.2f, 0.7f), new Vector3(0.36f, 0.44f, 0.38f), k.marble, Quaternion.Euler(0f, 0f, 80f));
                Shards(6, 1f, k.marble, 0.16f);
                break;
            case Prop.Catalog:        // картотека опрокинута, карточки по всему полу
                Part(w, PrimitiveType.Cube, "Body", new Vector3(0f, 0.3f, 0.5f), new Vector3(1.2f, 0.6f, 1.3f), k.wood, Y(-8f));
                Part(w, PrimitiveType.Cube, "Drawer", new Vector3(-0.9f, 0.1f, -0.4f), new Vector3(0.28f, 0.2f, 0.5f), k.wood, Y(35f));
                Part(w, PrimitiveType.Cube, "Drawer", new Vector3(0.8f, 0.1f, -0.7f), new Vector3(0.28f, 0.2f, 0.5f), k.wood, Y(-20f));
                Sheets(12, 1.6f);
                break;
            case Prop.Cart:           // тележка на боку, книги высыпались
                Part(w, PrimitiveType.Cube, "Tray", new Vector3(0f, 0.28f, 0.25f), new Vector3(1.1f, 0.55f, 0.06f), k.woodDark);
                Part(w, PrimitiveType.Cube, "Tray2", new Vector3(0f, 0.28f, -0.1f), new Vector3(1.1f, 0.55f, 0.06f), k.woodDark);
                Books(7, 1f);
                break;
            case Prop.Palm:           // кадка разбита, пальма лежит
                Part(w, PrimitiveType.Cylinder, "Pot", new Vector3(0f, 0.15f, 0f), new Vector3(0.7f, 0.15f, 0.7f), k.pot);
                Part(w, PrimitiveType.Cylinder, "Trunk", new Vector3(0.75f, 0.14f, 0.1f), new Vector3(0.12f, 0.6f, 0.12f), k.woodDark, Quaternion.Euler(0f, 10f, 85f));
                for (int i = 0; i < 4; i++)
                    Part(w, PrimitiveType.Sphere, "Leaf", new Vector3(1.4f + R(-0.2f, 0.5f), 0.06f, R(-0.8f, 0.8f)), new Vector3(0.25f, 0.06f, 1.4f), k.palm, Y(R(0f, 360f)));
                Shards(6, 0.9f, k.pot, 0.2f);
                break;
        }
        w.gameObject.SetActive(false);
        return w;
    }

    // Торцы рядов стеллажей на галереях, мимо которых бегает Свинтус: пробегает -- из полок вылетают книги
    // и листы, полки на конце остаются пустыми (тёмные провалы), книги -- на полу
    static int ShelfBreaks(Transform props, LibKit k)
    {
        var rng = new System.Random(777);
        float hw = ArenaHalfWidth, d = ArenaDepth, h = 2.9f;
        int n = 0;
        for (int t = 1; t <= 2; t++)
        {
            float y = t * TierHeight;
            for (float z = VoidZ0 + 1.5f; z <= VoidZ1 - 1.5f; z += 3.2f)
                foreach (float s in new[] { -1f, 1f })
                    { ShelfBreak(props, k, A(s * (hw - 0.5f - StackEnd), y, z), ArenaRight * s, h, 2.7f, rng); n++; }
            for (float x = -hw + 2f; x <= hw - 2f; x += 3.2f)
            {
                ShelfBreak(props, k, A(x, y, d - 0.5f - StackEnd), ArenaForward, h, 3.4f, rng); n++;
                ShelfBreak(props, k, A(x, y, 0.5f + StackEnd), -ArenaForward, h, 3.4f, rng); n++;
            }
        }
        return n;
    }

    static void ShelfBreak(Transform props, LibKit k, Vector3 end, Vector3 into, float h, float radius, System.Random rng)
    {
        var go = new GameObject("ShelfBreak");
        go.transform.SetParent(props, false);
        go.transform.position = end;
        go.transform.rotation = Quaternion.LookRotation(into);
        var br = go.AddComponent<Breakable>();
        br.radius = radius;
        br.chunks = 5;
        br.books = true;
        br.colors = new[] { new Color(0.47f, 0.11f, 0.09f), new Color(0.11f, 0.16f, 0.27f), new Color(0.59f, 0.47f, 0.27f) };
        br.papers = 16;
        br.fireChance = 0.12f;
        br.explosionSize = 3f;
        br.effectHeight = 1.4f;
        var w = new GameObject("Wreck").transform;
        w.SetParent(go.transform, false);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        foreach (float s in new[] { -1f, 1f })
        {
            Block(w, "Gap", new Vector3(s * 0.38f, h * 0.5f, 0.9f), new Vector3(0.02f, h - 0.3f, 1.6f), k.charred, 0f, false);
            for (int i = 0; i < 3; i++)                                     // несколько книг ещё держатся, падают набок
                Part(w, PrimitiveType.Cube, "Leftover", new Vector3(s * 0.31f, 0.3f + rng.Next(0, 4) * 0.62f + 0.12f, R(0.3f, 1.5f)),
                     new Vector3(0.22f, 0.26f, 0.06f), k.bookColors[rng.Next(k.bookColors.Length)], Quaternion.Euler(0f, 0f, s * R(25f, 60f)));
        }
        for (int i = 0; i < 7; i++)
            Part(w, PrimitiveType.Cube, "Book", new Vector3(R(-1.3f, 1.3f), 0.05f, R(-1.8f, -0.2f)), new Vector3(0.36f, 0.09f, 0.26f),
                 k.bookColors[rng.Next(k.bookColors.Length)], Quaternion.Euler(R(-8f, 8f), R(0f, 360f), 0f));
        for (int i = 0; i < 6; i++)
            Part(w, PrimitiveType.Cube, "Sheet", new Vector3(R(-1.5f, 1.5f), 0.012f, R(-2f, -0.2f)), new Vector3(0.22f, 0.01f, 0.3f), k.paper, Quaternion.Euler(0f, R(0f, 360f), 0f));
        w.gameObject.SetActive(false);
        br.wreck = w;
    }

    // ---------------------------------------------------------------- бой

    static GameObject BuildFight(Transform root, Transform arena, LibKit k, Light sun)
    {
        // Свинтус
        Texture2D pigTex = SpriteTex(BossDir + "svintus_boss.png", false);
        var pigGo = new GameObject("Svintus");
        pigGo.transform.SetParent(arena, false);
        pigGo.transform.position = A(0f, 0f, 30f);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Body";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(pigGo.transform, false);
        quad.GetComponent<MeshRenderer>().sharedMaterial = CutoutMat("Boss_Svintus", pigTex);
        quad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var pig = pigGo.AddComponent<PigBoss>();
        pig.body = quad.transform;
        pig.height = 4.4f;
        pig.transform.localScale = Vector3.one;
        pig.body.localScale = new Vector3(pig.height, pig.height, 1f);
        pig.body.localPosition = new Vector3(0f, pig.height * 0.5f, 0f);
        var routes = new List<PigBoss.Route>();
        foreach (Vector3[] lr in LocalRoutes())
        {
            var pts = new Vector3[lr.Length];
            for (int i = 0; i < lr.Length; i++) pts[i] = A(lr[i].x, lr[i].y, lr[i].z);
            routes.Add(new PigBoss.Route { points = pts });
        }
        pig.routes = routes.ToArray();

        // ковёр-самолёт
        var carpetGo = new GameObject("Flying Carpet", typeof(MeshFilter), typeof(MeshRenderer));
        carpetGo.transform.SetParent(arena, false);
        carpetGo.transform.position = A(0f, 3.4f, 6f);
        carpetGo.transform.rotation = Quaternion.LookRotation(ArenaForward);
        Material shyrdak = BTex("Boss_Shyrdak", "shyrdak.png", Color.white, 0.05f);
        carpetGo.GetComponent<MeshRenderer>().sharedMaterial = shyrdak;
        var carpet = carpetGo.AddComponent<FlyingCarpet>();
        carpet.Build();

        // бой
        var go = new GameObject("Boss Fight");
        go.transform.SetParent(root, false);
        var fight = go.AddComponent<PigBossFight>();
        fight.pig = pig;
        fight.carpet = carpet;
        fight.carpetStart = A(0f, 3.4f, 6f);
        fight.boardSpot = A(0f, 0.7f, 6.5f);                      // ковёр подлетает за игроком низко, у входа
        var area = new Bounds(A(0f, 9.9f, (VoidZ0 + VoidZ1) * 0.5f), Size((VoidHalfWidth - 1f) * 2f, 14.2f, VoidZ1 - VoidZ0 - 2f));
        fight.flyArea = area;
        fight.landing = A(LandingLocal.x, LandingLocal.y, LandingLocal.z);
        fight.song = Song();
        Chart(fight);
        fight.lemonPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Level2Tool.YogaLemonTex);
        fight.lemonMaterial = CutoutMat("Boss_Lemon", (Texture2D)fight.lemonPicture);
        fight.rpgModel = RpgPrefab();
        fight.rpgItem = RpgItem();
        fight.pigFace = pigTex;
        fight.crosshair = SpriteTex(BossDir + "crosshair.png", false);
        fight.explosionMaterial = CutoutMat("Boss_Explosion", SpriteTex(BossDir + "explosion_sheet.png", true));
        fight.defeatedFlag = Level2Tool.BossFlag;
        fight.exitDoor = BuildExitDoor(arena, k);

        var ar = go.AddComponent<BossArena>();
        ar.fight = fight;
        ar.sun = sun;
        ar.area = new Bounds(A(0f, RoofHeight * 0.5f, ArenaDepth * 0.5f), Size(ArenaHalfWidth * 2f, RoofHeight + 2f, ArenaDepth));
        ar.startZone = new Bounds(A(0f, 1.5f, 2.5f), Size(Cell, 4f, 3f));
        ar.checkpoint = A(0f, 0.1f, -1.5f);
        return go;
    }

    // Дверь после победы: мраморный портал с карнизом и деревянной створкой, за ней -- жёлтая неоновая панель
    // (SceneEntrance -> Lvl2, игрок появляется у входа в колонку). До победы спрятана под полом (BossExitDoor).
    static BossExitDoor BuildExitDoor(Transform arena, LibKit k)
    {
        var door = new GameObject("Exit Door (after boss)").transform;
        door.SetParent(arena, false);
        door.SetPositionAndRotation(A(ExitDoorLocal.x, ExitDoorLocal.y, ExitDoorLocal.z), Quaternion.LookRotation(-ArenaForward));   // лицом к ковру
        Transform rise = Group(door, "Rise");
        const float w = 1.6f, h = 2.8f, d = 0.6f;
        Block(rise, "Post_L", new Vector3(-w * 0.5f - 0.22f, (h + 0.3f) * 0.5f, 0f), new Vector3(0.44f, h + 0.3f, d), k.marble, 1f);
        Block(rise, "Post_R", new Vector3(w * 0.5f + 0.22f, (h + 0.3f) * 0.5f, 0f), new Vector3(0.44f, h + 0.3f, d), k.marble, 1f);
        Block(rise, "Lintel", new Vector3(0f, h + 0.5f, 0f), new Vector3(w + 1.1f, 0.4f, d + 0.06f), k.marble, 1f);
        Block(rise, "Cornice", new Vector3(0f, h + 0.78f, 0f), new Vector3(w + 1.4f, 0.16f, d + 0.24f), k.brass, 0f, false);
        Block(rise, "Back", new Vector3(0f, (h + 0.3f) * 0.5f, -d * 0.5f - 0.05f), new Vector3(w + 0.9f, h + 0.3f, 0.1f), k.woodDark, 1f);
        Block(rise, "Sill", new Vector3(0f, 0.04f, 0f), new Vector3(w + 0.9f, 0.08f, d + 0.2f), k.marble, 1f);
        foreach (float x in new[] { -1f, 1f })
            Block(rise, "Trim", new Vector3(x * (w * 0.5f + 0.03f), h * 0.5f, d * 0.5f + 0.01f), new Vector3(0.06f, h, 0.04f), k.brass, 0f, false);

        // неоновая панель в проёме -- переход
        var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "Вход (на вокзал)";
        panel.transform.SetParent(rise, false);
        panel.transform.localPosition = new Vector3(0f, h * 0.5f, -0.12f);
        panel.transform.localScale = new Vector3(w - 0.04f, h - 0.04f, 0.08f);
        Level2Tool.Neon(panel);
        var entrance = panel.GetComponent<SceneEntrance>();
        entrance.targetScene = "Lvl2";
        entrance.requiredFlag = Level2Tool.BossFlag;
        entrance.returnToEntrance = true;
        entrance.reach = 0.6f;
        if (entrance.glow != null) entrance.glow.transform.localPosition = new Vector3(0f, 0f, 6f);   // свет -- в проём, к игроку

        // створка на петлях (слева), распахивается к игроку
        var hinge = new GameObject("Hinge").transform;
        hinge.SetParent(rise, false);
        hinge.localPosition = new Vector3(-w * 0.5f, 0f, 0.12f);
        Block(hinge, "Leaf", new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(w - 0.02f, h - 0.02f, 0.1f), k.wood, 1f, false);
        foreach (float y in new[] { 0.75f, 2.05f })
            Block(hinge, "Inlay", new Vector3(w * 0.5f, y, 0.055f), new Vector3(w - 0.4f, 0.9f, 0.02f), k.woodDark, 0f, false);
        Block(hinge, "Knob", new Vector3(w - 0.22f, 1.1f, 0.09f), new Vector3(0.09f, 0.09f, 0.09f), k.brass, 0f, false);
        var blockerGo = new GameObject("Blocker");
        blockerGo.transform.SetParent(rise, false);
        var blocker = blockerGo.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, h * 0.5f, 0.12f);
        blocker.size = new Vector3(w, h, 0.3f);
        Lamp(rise, new Vector3(0f, h + 0.3f, 1.2f), new Color(1f, 0.85f, 0.55f), 1.6f, 5f);

        var ed = door.gameObject.AddComponent<BossExitDoor>();
        ed.rise = rise;
        ed.hinge = hinge;
        ed.blocker = blocker;
        ed.entrance = entrance;
        ed.requiredFlag = Level2Tool.BossFlag;
        ed.openAngle = -105f;
        return ed;
    }

    static AudioClip Song()
    {
        var imp = AssetImporter.GetAtPath(SongPath) as AudioImporter;
        if (imp == null) { Debug.LogError("[BeerAndDragon] Нет песни босса: " + SongPath); return null; }
        AudioImporterSampleSettings s = imp.defaultSampleSettings;
        if (s.loadType != AudioClipLoadType.DecompressOnLoad || !s.preloadAudioData)
        {
            s.loadType = AudioClipLoadType.DecompressOnLoad;            // GetData (ноты) -- только так
            s.preloadAudioData = true;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(SongPath);
    }

    // Ноты из песни: удары -> сетка долей -> ноты (PigRhythm.Detect)
    public static void Chart(PigBossFight fight)
    {
        AudioClip clip = fight.song;
        if (clip == null) return;
        clip.LoadAudioData();
        var data = new float[clip.samples * clip.channels];
        if (!clip.GetData(data, 0)) { Debug.LogError("[BeerAndDragon] Не прочитать песню босса"); return; }
        float[] mono = PigRhythm.Mono(data, clip.channels);
        List<PigRhythm.Note> notes = PigRhythm.Detect(mono, clip.frequency);
        float[] env = PigRhythm.Onsets(mono, clip.frequency, out float ft);
        PigRhythm.Grid(env, ft, out float period, out float phase);
        fight.noteTimes = new float[notes.Count];
        fight.noteLanes = new int[notes.Count];
        for (int i = 0; i < notes.Count; i++) { fight.noteTimes[i] = notes[i].time; fight.noteLanes[i] = notes[i].lane; }
        Debug.Log($"[BeerAndDragon] Песня босса: {clip.length:F1} с, {60f / period:F1} BPM (первая доля {phase:F2} с), нот {notes.Count}");
    }

    // ---------------------------------------------------------------- РПГ-7

    public static GameObject RpgPrefab()
    {
        string fbx = RpgDir + "rpg7.fbx";
        var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (mi == null) { Debug.LogError("[BeerAndDragon] Нет модели РПГ-7: " + fbx + " (tools/blender/rpg7_from_max.py)"); return null; }
        if (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation)
        {
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.SaveAndReimport();
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        Material launcher = RpgMat("rpg7_launcher");
        Material rocketM = RpgMat("rpg7_rocket");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.name = "RPG7";
        foreach (MeshRenderer r in inst.GetComponentsInChildren<MeshRenderer>())
            r.sharedMaterial = r.name.Contains("Rocket") ? rocketM : launcher;
        // в .fbx дуло смотрит в -Z; разворачиваем, чтобы у префаба (и у самой гранаты) «вперёд» было дулом
        Quaternion flip = Quaternion.Euler(0f, 180f, 0f);
        foreach (Transform child in inst.transform)
        {
            child.localPosition = flip * child.localPosition;
            child.localRotation = flip * child.localRotation;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(RpgPrefabPath));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(inst, RpgPrefabPath);
        Object.DestroyImmediate(inst);
        return prefab;
    }

    static Material RpgMat(string name)
    {
        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(RpgDir + name + ".png");
        return SurfaceTextures.Lit(RpgDir + name + ".mat", t, Color.white, 0.35f);
    }

    public static ItemDefinition RpgItem()
    {
        string icon = RpgDir + "rpg7_icon.png";
        var imp = AssetImporter.GetAtPath(icon) as TextureImporter;
        if (imp != null && imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(RpgItemPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(item, RpgItemPath);
        }
        item.displayName = "РПГ-7";
        item.description = "Подарок йога-лимона в самый нужный момент. Граната ушла в Свинтуса -- труба осталась на память.";
        item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(icon);
        item.kind = ItemDefinition.ItemKind.Quest;
        item.maxStack = 1;
        EditorUtility.SetDirty(item);
        return item;
    }
}
