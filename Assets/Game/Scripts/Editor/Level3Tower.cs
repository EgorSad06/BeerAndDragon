using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using G = GeneratedAssets;

// Сцена «Крыша башни» (Lvl3_Tower) -- арена финального босса; сюда ведут ворота башни на мосту (BridgeRun.EnterTower).
//  - крыша -- огромный плоский круг (RoofR = 40 м) из каменных плит (flagstones.png), по ней тёмные кольца-инкрустации и спицы;
//  - в центре -- светящийся ритуальный круг Вендиго (rune_circle.png, tools/sprites/lvl3_tower_tex.py) и BossSpawn;
//  - финальный бой (Вендиго, вертолёт, Джавелин) -- Level3TowerBoss.cs;
//  - по краю -- зубчатый парапет на консолях-машикулях (невидимая стена выше роста -- не упасть), по углам -- четыре
//    башенки-шпиля, у западного края -- башенка с лестницей (дверь, факелы): из неё выходит игрок;
//  - шесть жаровен (огонь, мерцающий свет), обломанные колонны и обломки (укрытия от босса);
//  - сама башня уходит вниз, в туман и облака (как на мосту); вокруг вдали -- другие шпили в дымке.
public static partial class Level3Tool
{
    public const string TowerScenePath = "Assets/Game/Scenes/Lvl3_Tower.unity";
    const string TowerDir = Dir + "Tower/";
    const string TowerProfilePath = "Assets/Game/Settings/Lvl3TowerProfile.asset";

    public const float RoofR = 40f;                                         // радиус крыши
    const float ParapetH = 1.15f, RoofSlab = 1.4f;
    const float TurretR = 4f;
    static readonly Vector3 Turret = new Vector3(-(RoofR - TurretR - 0.6f), 0f, 0f);       // башенка с лестницей -- запад
    static readonly Vector3 RoofSpawn = Turret + new Vector3(TurretR + 3f, 0f, 0f);
    static readonly Color TowerFogTint = new Color(0.47f, 0.44f, 0.5f);      // сумрачная лиловая дымка

    [MenuItem("Tools/BeerAndDragon/Level 3 Tower Roof (Boss)")]
    public static void TowerMenu()
    {
        if (File.Exists(TowerScenePath) &&
            !EditorUtility.DisplayDialog("Крыша башни", "Пересобрать сцену " + TowerScenePath + " заново?", "Пересобрать", "Нет")) return;
        CreateTower();
    }

    public static void CreateTower()
    {
        Scene was = SceneManager.GetActiveScene();
        bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
        if (additive && was.path == TowerScenePath) additive = false;
        Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(s);
        G.EnsureFolder(Dir.TrimEnd('/'));
        G.EnsureFolder(MatDir.TrimEnd('/'));
        G.EnsureFolder(TowerDir.TrimEnd('/'));
        packCache.Clear();
        var root = new GameObject("Lvl3_Tower").transform;
        TowerLight(root);
        BuildTowerRoof(root);
        PlayerToSceneTool.AddPlayer();
        PlacePlayerAt(RoofSpawn, 90f);
        EditorSceneManager.SaveScene(s, TowerScenePath);
        if (additive)
        {
            if (was.IsValid()) SceneManager.SetActiveScene(was);
            EditorSceneManager.CloseScene(s, true);
        }
        LevelExitTool.AddToBuildSettings(TowerScenePath);
        Debug.Log("[BeerAndDragon] Крыша башни: " + TowerScenePath);
    }

    static void PlacePlayerAt(Vector3 at, float yaw)
    {
        var knight = Object.FindFirstObjectByType<KnightMovement>();
        if (knight == null) return;
        Transform root = knight.transform;
        while (root.parent != null) root = root.parent;
        root.position = new Vector3(at.x, Mathf.Max(root.position.y, 1.1f), at.z);
        root.rotation = Quaternion.Euler(0f, yaw, 0f);
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data != null && cam.targetTexture == null && cam.name == "PlayerCam") data.renderPostProcessing = true;
        }
        var hold = GameObject.Find("CameraHold");
        if (hold != null) hold.transform.position = new Vector3(at.x, hold.transform.position.y, at.z);
    }

    // Низкое багровое солнце сквозь лиловую дымку; туман гуще, чем на мосту: вокруг -- только шпили и облака
    static void TowerLight(Transform root)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(22f, 130f, 0f);
        sun.color = new Color(1f, 0.66f, 0.5f);
        sun.intensity = 0.95f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.36f, 0.34f, 0.42f);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        RenderSettings.fog = false;
        var vol = new GameObject("Tower Volume").AddComponent<Volume>();
        vol.transform.SetParent(root, false);
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = FogProfile(TowerProfilePath, TowerFogTint, 0.84f, 45f, 230f, 0.93f);   // лес на скайбоксе не виден
    }

    static void BuildTowerRoof(Transform root)
    {
        Texture2D stoneTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Castle/castle_stone.png");
        Material stone = MatT("BridgeStone", stoneTex, new Color(0.82f, 0.8f, 0.78f));
        Material moss = MatT("BridgeStoneMoss", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Castle/castle_stone_moss.png"), new Color(0.8f, 0.8f, 0.78f));
        Material floor = MatT("TowerFloor", FloorTexture() ?? stoneTex, new Color(0.9f, 0.88f, 0.9f));
        Material inlay = MatT("TowerInlay", stoneTex, new Color(0.36f, 0.33f, 0.36f));
        Material slate = Mat("TowerSlate", null, new Color(0.2f, 0.18f, 0.22f), 0.15f);
        Material iron = Mat("CastleIron", null, new Color(0.16f, 0.15f, 0.14f), 0.4f, 0.7f);
        Material dark = G.Material("M_Lvl3_Dark", G.Unlit, new Color(0.03f, 0.02f, 0.02f), null);
        Material abyss = G.Material("M_Lvl3_TowerAbyss", G.Unlit, TowerFogTint, null);

        var world = Group(root, "TowerTop");
        Block(world, "CloudFloor", new Vector3(0f, -150f, 0f), new Vector3(8000f, 1f, 8000f), abyss, false);

        // ---- шпили по углам (сначала: под ними не ставим зубцы)
        var spires = Group(world, "Spires");
        var spireAt = new List<(Vector3 at, float r)>();
        foreach (float deg in new[] { 45f, 135f, 225f, 315f })
        {
            var g = Group(spires, "Spire");
            TowerDown(g, Vector3.zero, 3.6f, 3);
            float r = TowerRadius(g);
            Vector3 at = Polar(RoofR + r * 0.55f, deg);                        // вросли в парапет, на крышу почти не заходят
            g.localPosition = at;
            spireAt.Add((at, r));
        }

        // ---- крыша: плиты, кольца-инкрустации и спицы, торец плиты
        var roof = Group(world, "Roof");
        MeshObj(roof, "RoofFloor", Ring(Vector3.zero, 0f, RoofR, 0f, 128, 6f), floor, true);
        MeshObj(roof, "InlayInner", Ring(Vector3.zero, 13.2f, 14.6f, 0.02f, 128, 3f), inlay, false);
        MeshObj(roof, "InlayOuter", Ring(Vector3.zero, 27f, 28.2f, 0.02f, 160, 3f), inlay, false);
        for (int i = 0; i < 8; i++)
        {
            float deg = i * 45f + 22.5f;
            var spoke = Block(roof, "InlaySpoke", Polar(20.8f, deg) + Vector3.up * 0.01f, new Vector3(12.4f, 0.02f, 0.9f), inlay, false);
            spoke.transform.localRotation = Quaternion.Euler(0f, -deg, 0f);
        }

        // ---- ритуальный круг Вендиго и место босса
        var circle = GameObject.CreatePrimitive(PrimitiveType.Quad);
        circle.name = "RuneCircle";
        Object.DestroyImmediate(circle.GetComponent<Collider>());
        circle.transform.SetParent(roof, false);
        circle.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        circle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        circle.transform.localScale = new Vector3(24f, 24f, 1f);
        var cr = circle.GetComponent<MeshRenderer>();
        cr.sharedMaterial = RuneMaterial();
        cr.shadowCastingMode = ShadowCastingMode.Off;
        var glow = PointLight(roof, "RuneGlow", new Vector3(0f, 2.5f, 0f), new Color(1f, 0.25f, 0.12f), 2.2f, 18f);
        glow.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 2.2f;
        var bossSpawn = new GameObject("BossSpawn").transform;
        bossSpawn.SetParent(roof, false);

        // ---- парапет: стенка по краю, сверху зубцы; снаружи нависает на консолях; невидимая стена выше роста
        var par = Group(world, "Parapet");
        float r0 = RoofR - 0.8f, r1 = RoofR + 0.9f, body = RoofR - 0.5f;
        MeshObj(par, "ParapetInner", Band(Vector3.zero, r0, 0f, ParapetH, 160, 2f, true), stone, false);
        MeshObj(par, "ParapetTop", Ring(Vector3.zero, r0, r1, ParapetH, 160, 2f), stone, false);
        MeshObj(par, "ParapetOuter", Band(Vector3.zero, r1, -RoofSlab, ParapetH, 160, 2f, false), stone, false);
        MeshObj(par, "Overhang", Ring(Vector3.zero, body, r1, -RoofSlab, 160, 2f, true), stone, false);
        const int merlons = 72;
        for (int i = 0; i < merlons; i++)
        {
            float deg = i * 360f / merlons;
            Vector3 at = Polar((r0 + r1) * 0.5f, deg);
            if (spireAt.Exists(s => (s.at - at).magnitude < s.r + 1.2f)) continue;
            var m = Block(par, "Merlon", at + Vector3.up * (ParapetH + 0.7f), new Vector3(r1 - r0, 1.4f, 1.8f), (i % 5 == 2) ? moss : stone, false);
            m.transform.localRotation = Quaternion.Euler(0f, -deg, 0f);
        }
        for (int i = 0; i < 96; i++)                                           // консоли-машикули под нависающим краем
        {
            float deg = (i + 0.5f) * 360f / 96f;
            for (int step = 0; step < 2; step++)
            {
                float len = 1.5f - step * 0.55f;
                var c = Block(par, "Corbel", Polar(body + len * 0.5f, deg) + Vector3.up * (-RoofSlab - 0.45f - step * 0.9f), new Vector3(len, 0.9f, 0.8f), stone, false);
                c.transform.localRotation = Quaternion.Euler(0f, -deg, 0f);
            }
        }
        var walls = Group(par, "EdgeWalls");
        const int wallSeg = 64;
        for (int i = 0; i < wallSeg; i++)
        {
            float deg = i * 360f / wallSeg;
            var w = new GameObject("EdgeWall");
            w.transform.SetParent(walls, false);
            w.transform.localPosition = Polar(r0 + 0.3f, deg) + Vector3.up * 3f;
            w.transform.localRotation = Quaternion.Euler(0f, -deg, 0f);
            w.AddComponent<BoxCollider>().size = new Vector3(0.6f, 6f, 2f * Mathf.PI * r0 / wallSeg + 0.4f);
        }

        // ---- сама башня: ствол до самого низа, пояса, бойницы
        var trunk = Group(world, "TowerBody");
        MeshObj(trunk, "Body", Band(Vector3.zero, body, AbyssBottom, -RoofSlab, 128, 4f, false), stone, false);
        foreach (float y in new[] { -9f, -34f, -70f })
            MeshObj(trunk, "Belt", Merge(Band(Vector3.zero, body + 0.5f, y - 0.5f, y + 0.5f, 128, 2f, false),
                                          Ring(Vector3.zero, body, body + 0.5f, y + 0.5f, 128, 2f),
                                          Ring(Vector3.zero, body, body + 0.5f, y - 0.5f, 128, 2f, true)), stone, false);
        for (int i = 0; i < 16; i++)
        {
            float deg = i * 22.5f + 11f;
            foreach (float y in new[] { -5f, -21f })
            {
                var slit = Block(trunk, "ArrowSlit", Polar(body + 0.05f, deg) + Vector3.up * y, new Vector3(0.3f, 2.4f, 0.5f), dark, false);
                slit.transform.localRotation = Quaternion.Euler(0f, -deg, 0f);
            }
        }

        // ---- башенка с лестницей: круглая, конусная крыша, дверь к центру, факелы
        var turret = Group(world, "StairTurret");
        MeshObj(turret, "TurretWall", Merge(Band(Turret, TurretR, 0f, 7f, 40, 2f, false), Ring(Turret, TurretR - 0.6f, TurretR + 0.4f, 7f, 40, 2f),
                                             Band(Turret, TurretR + 0.4f, 6.4f, 7f, 40, 2f, false)), stone, true);
        MeshObj(turret, "TurretRoof", Cone(Turret + Vector3.up * 7f, TurretR + 0.8f, 5.5f, 24), slate, false);
        Vector3 door = Turret + new Vector3(TurretR - 0.05f, 0f, 0f);
        Block(turret, "Doorway", door + new Vector3(0.08f, 1.45f, 0f), new Vector3(0.3f, 2.9f, 1.9f), dark, false);
        Block(turret, "DoorFrameL", door + new Vector3(0.2f, 1.5f, 1.15f), new Vector3(0.5f, 3f, 0.4f), stone, false);
        Block(turret, "DoorFrameR", door + new Vector3(0.2f, 1.5f, -1.15f), new Vector3(0.5f, 3f, 0.4f), stone, false);
        Block(turret, "DoorLintel", door + new Vector3(0.2f, 3.15f, 0f), new Vector3(0.55f, 0.45f, 2.7f), stone, false);
        foreach (float side in new[] { -1f, 1f })
            WallTorch(turret, door + new Vector3(0.35f, 2.5f, side * 1.75f), iron);

        // ---- жаровни (свет на арене) и обломанные колонны с обломками (укрытия)
        var props = Group(world, "Props");
        for (int i = 0; i < 6; i++) Brazier(props, Polar(21f, i * 60f + 30f), stone, iron);
        var rng = new System.Random(31);
        for (int i = 0; i < 8; i++)
        {
            float deg = i * 45f + 22.5f;
            if (Mathf.Abs(Mathf.DeltaAngle(deg, 180f)) < 30f) continue;          // у башенки -- свободно
            Vector3 at = Polar(31.5f, deg);
            float h = 1.6f + (float)rng.NextDouble() * 3.2f;
            MeshObj(props, "BrokenColumn", Merge(Band(at, 0.95f, 0f, h, 16, 2f, false), Ring(at, 0f, 0.95f, h, 16, 2f),
                                                             Band(at, 1.25f, 0f, 0.5f, 16, 2f, false), Ring(at, 0.95f, 1.25f, 0.5f, 16, 2f)),
                              (i % 3 == 0) ? moss : stone, true);
            for (int k = 0; k < 3; k++)
            {
                Vector3 off = new Vector3((float)rng.NextDouble() * 4f - 2f, 0f, (float)rng.NextDouble() * 4f - 2f);
                float s = 0.5f + (float)rng.NextDouble() * 0.8f;
                var chunk = Block(props, "Rubble", at + off + new Vector3(0f, s * 0.35f, 0f), new Vector3(s * 1.4f, s * 0.7f, s), (k == 1) ? moss : stone);
                chunk.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 20f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f);
            }
        }

        // ---- вдали: другие шпили выходят из тумана; туман -- под крышей и кольцом вокруг (над ареной -- чисто)
        var far = Group(world, "FarSpires");
        TowerDown(far, new Vector3(95f, -42f, 80f), 9f, 3);
        TowerDown(far, new Vector3(-110f, -60f, 70f), 11f, 3);
        TowerDown(far, new Vector3(70f, -70f, -120f), 10f, 3);
        TowerDown(far, new Vector3(-80f, -30f, -105f), 7f, 3);
        var fog = Group(world, "Fog");
        FogBank(fog, "FogBelow", new Vector3(0f, -24f, 0f), new Vector3(150f, 30f, 150f), new Vector2(26f, 44f), 0.55f, 110);
        FogBank(fog, "FogRingN", new Vector3(0f, -2f, 78f), new Vector3(170f, 18f, 40f), new Vector2(20f, 36f), 0.42f, 50);
        FogBank(fog, "FogRingS", new Vector3(0f, -2f, -78f), new Vector3(170f, 18f, 40f), new Vector2(20f, 36f), 0.42f, 50);
        FogBank(fog, "FogRingE", new Vector3(78f, -2f, 0f), new Vector3(40f, 18f, 110f), new Vector2(20f, 36f), 0.42f, 40);
        FogBank(fog, "FogRingW", new Vector3(-78f, -2f, 0f), new Vector3(40f, 18f, 110f), new Vector2(20f, 36f), 0.42f, 40);
        FogBank(fog, "CloudSea", new Vector3(0f, -125f, 0f), new Vector3(900f, 30f, 900f), new Vector2(60f, 90f), 0.7f, 160);
        SurfaceTextures.BoxUvAll(world, 2f, stone, moss, inlay, iron);

        // ---- сценарий арены
        var run = new GameObject("TowerRoof").AddComponent<TowerRoof>();
        run.transform.SetParent(root, false);
        run.start = RoofSpawn + Vector3.up * 1.1f;
        run.startYaw = 90f;                                                     // из двери -- лицом к центру
        run.bossSpawn = bossSpawn;
        run.radius = RoofR;
        run.akPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AkPrefabPath) ?? AkPrefab();
        run.akItem = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AkItemPath) ?? AkItem();

        BuildBoss(root, bossSpawn);                                             // Вендиго, вертолёт, бой -- Level3TowerBoss.cs
    }

    static Vector3 Polar(float r, float deg)
    {
        float a = deg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
    }

    // Жаровня: каменная тумба, железная чаша с углями, огонь и мерцающий свет
    static void Brazier(Transform parent, Vector3 at, Material stone, Material iron)
    {
        var g = Group(parent, "Brazier");
        g.localPosition = at;
        MeshObj(g, "Pedestal", Merge(Band(Vector3.zero, 0.55f, 0f, 1f, 12, 1f, false), Band(Vector3.zero, 0.8f, 0f, 0.3f, 12, 1f, false),
                                      Ring(Vector3.zero, 0.55f, 0.8f, 0.3f, 12, 1f)), stone, true);
        MeshObj(g, "Bowl", Merge(Band(Vector3.up * 1f, 0.95f, 0f, 0.45f, 16, 1f, false), Band(Vector3.up * 1f, 0.85f, 0.1f, 0.45f, 16, 1f, true),
                                  Ring(Vector3.up * 1f, 0f, 0.95f, 0f, 16, 1f, true), Ring(Vector3.up * 1f, 0.85f, 0.95f, 0.45f, 16, 1f)), iron, false);
        Material coal = Mat("Coal", null, new Color(0.25f, 0.08f, 0.04f));
        coal.EnableKeyword("_EMISSION");
        coal.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.08f) * 1.4f);
        MeshObj(g, "Coals", Ring(Vector3.up * 1.32f, 0f, 0.86f, 0f, 16, 1f), coal, false);
        var fire = Group(g, "Fire");
        fire.localPosition = Vector3.up * 1.3f;
        Flames(fire, 0.55f, 1.2f, 42f);
        var l = PointLight(g, "FireLight", new Vector3(0f, 2.6f, 0f), new Color(1f, 0.52f, 0.2f), 3.2f, 17f);
        l.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 3.2f;
    }

    static void WallTorch(Transform parent, Vector3 at, Material iron)
    {
        var g = Group(parent, "WallTorch");
        g.localPosition = at;
        Block(g, "Bracket", new Vector3(-0.1f, 0f, 0f), new Vector3(0.35f, 0.12f, 0.12f), iron, false);
        Block(g, "Cup", new Vector3(0.05f, 0.12f, 0f), new Vector3(0.22f, 0.22f, 0.22f), iron, false);
        var f = Group(g, "Fire");
        f.localPosition = new Vector3(0.05f, 0.2f, 0f);
        Flames(f, 0.08f, 0.38f, 16f);
        var l = PointLight(g, "TorchLight", new Vector3(0.4f, 0.4f, 0f), new Color(1f, 0.55f, 0.25f), 2.2f, 9f);
        l.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 2.2f;
    }

    static Texture2D FloorTexture()
    {
        string path = TowerDir + "flagstones.png";
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp != null && (imp.wrapMode != TextureWrapMode.Repeat || imp.filterMode != FilterMode.Point))
        {
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Point;                                 // как у остальных текстур уровня -- пиксели
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Светящийся круг: аддитивный, красно-оранжевый (линии на картинке белые)
    static Material RuneMaterial()
    {
        string path = TowerDir + "RuneCircle.mat";
        string tex = TowerDir + "rune_circle.png";
        var imp = (TextureImporter)AssetImporter.GetAtPath(tex);
        if (imp != null && (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp))
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        m.SetColor("_BaseColor", new Color(1f, 0.22f, 0.08f, 1f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_BLENDMODE_ADD");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- круглые меши (UV в метрах)

    static GameObject MeshObj(Transform parent, string name, Mesh mesh, Material mat, bool collide)
    {
        mesh.name = name;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    // Плоское кольцо r0..r1 на высоте y (r0 = 0 -- круг); down -- лицом вниз
    static Mesh Ring(Vector3 c, float r0, float r1, float y, int seg, float tile, bool down = false)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 pi = c + d * r0 + Vector3.up * y, po = c + d * r1 + Vector3.up * y;
            v.Add(pi);
            v.Add(po);
            uv.Add(new Vector2(pi.x, pi.z) / tile);
            uv.Add(new Vector2(po.x, po.z) / tile);
            if (i == seg) break;
            int b = i * 2;
            if (!down) t.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
            else t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
        }
        return Build(v, uv, t);
    }

    // Цилиндрическая стенка радиуса r от y0 до y1; inward -- лицом внутрь
    static Mesh Band(Vector3 c, float r, float y0, float y1, int seg, float tile, bool inward)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(c + d * r + Vector3.up * y0);
            v.Add(c + d * r + Vector3.up * y1);
            float u = a * r / tile;
            uv.Add(new Vector2(u, (c.y + y0) / tile));
            uv.Add(new Vector2(u, (c.y + y1) / tile));
            if (i == seg) break;
            int b = i * 2;
            if (!inward) t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
            else t.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
        }
        return Build(v, uv, t);
    }

    // Конусная крыша: основание радиуса r в c, вершина -- на h выше; грани плоские (как в PS1)
    static Mesh Cone(Vector3 c, float r, float h, int seg)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        Vector3 apex = c + Vector3.up * h;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
            Vector3 p0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, p1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
            int b = v.Count;
            v.Add(p0); v.Add(apex); v.Add(p1);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0.5f, 1f)); uv.Add(new Vector2(1f, 0f));
            t.AddRange(new[] { b, b + 1, b + 2 });
        }
        return Build(v, uv, t);
    }

    static Mesh Build(List<Vector3> v, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh();
        if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh Merge(params Mesh[] parts)
    {
        var ci = new CombineInstance[parts.Length];
        for (int i = 0; i < parts.Length; i++) ci[i] = new CombineInstance { mesh = parts[i], transform = Matrix4x4.identity };
        var m = new Mesh();
        m.CombineMeshes(ci, true, true);
        m.RecalculateBounds();
        foreach (var p in parts) Object.DestroyImmediate(p);
        return m;
    }
}
