using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using G = GeneratedAssets;

// Третий уровень «Война» (Tools/BeerAndDragon/Level 3) -- сцена Lvl3, в неё ведёт дверь коридора с котом
// (CorridorTool.NextLevel). Раскладка -- по эскизу (запад слева, север сверху):
//  - ровное поле с травой (Terrain: слои и пучки -- как у леса, GroundSetupTool.ApplyLook), дорожки из утоптанной
//    земли: от места появления на западе к лагерю, от лагеря к батарее и к мосту, вдоль батареи;
//  - лагерь артиллерийского расчёта (зелёный овал эскиза): палатки, костёр с брёвнами, склад снарядов и ящиков
//    за мешками с песком, стол с картой, флаг, фонари. У костра солдаты курят и сидят, сержант -- с ним можно
//    поговорить (диалог Npc_Lvl3_Sergeant);
//  - батарея (красная полоса): пять пушек ww1_artillery (FBX -- tools/blender/artillery_to_fbx.py) смотрят на восток
//    к замку, у каждой -- полукруг мешков и снаряды; подносчики таскают снаряды со склада к пушкам, у сломанной
//    пушки (колесо снято) двое стучат молотками (ArtillerySoldier). Солдат -- тело из фигур, голова -- картинка;
//  - мост в замок (серая полоса): каменный мост через реку на юго-востоке, упирается в закрытые ворота замка
//    (створки и решётка; поднимаются, когда Астольфо отдала АК -- Level3Castle.cs); стены с зубцами, башни, донжон за стеной;
//  - уровень замкнут: по краям густой лес (деревья tree_pack на Terrain) и невидимые стены, вдоль реки --
//    колючая проволока, с моста не спрыгнуть.
// Пересобирает сцену целиком (меню -- с вопросом; метка "lvl3" -- без вопроса).
public static partial class Level3Tool
{
    public const string ScenePath = "Assets/Game/Scenes/Lvl3.unity";
    public const string SceneName = "Lvl3";
    const string Dir = "Assets/Game/Assets/Lvl3/";
    const string MatDir = Dir + "Materials/";
    const string ArtilleryDir = Dir + "Artillery/";
    const string SoldierTex = Dir + "Soldier/soldier_bust.png";
    const string SoldierMat = Dir + "Soldier/soldier_bust.mat";
    const string FxTex = Dir + "fx_soft.png";
    const string SkyPath = "Assets/Game/Assets/Sky/SunsetSky.mat";
    public const string SergeantDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Lvl3_Sergeant.asset";

    // ---- раскладка (м; X -- восток, Z -- север) ----
    const float TSize = 220f, THeight = 20f, TBase = 4f;
    public static readonly Vector3 Spawn = new Vector3(-56f, 0f, 11f);
    public static readonly Vector2 Camp = new Vector2(-15f, 15f);
    public static readonly Vector2 Fire = new Vector2(-17f, 17f);
    public static readonly Vector2 Dump = new Vector2(-3f, 14f);            // склад снарядов -- восточный край лагеря
    public const float BatteryX = 15f;
    public static readonly float[] GunZ = { -8f, 4f, 16f, 28f, 40f };
    const int BrokenGun = 3;                                                // эта пушка без колеса -- её чинят
    public const float RiverX0 = 40f, RiverX1 = 56f;
    public const float BridgeZ = -24f, BridgeW = 6f, BridgeX0 = 24f;
    public const float WallX = 63f;                                         // западный край крепостной стены
    // играбельная часть: дальше -- лес и невидимые стены
    public const float PlayX0 = -66f, PlayZ0 = -44f, PlayZ1 = 44f;

    // дорожки (ломаные) и ширина
    static readonly Vector2[][] Paths =
    {
        new[] { new Vector2(-60f, 11f), new Vector2(-44f, 12f), new Vector2(-32f, 14f), new Vector2(-25f, 16f) },
        new[] { new Vector2(-6f, 15f), new Vector2(3f, 15f), new Vector2(10f, 16f) },
        new[] { new Vector2(10f, -14f), new Vector2(10f, 4f), new Vector2(10f, 28f), new Vector2(10f, 44f) },
        new[] { new Vector2(-12f, 4f), new Vector2(-4f, -8f), new Vector2(8f, -18f), new Vector2(18f, -23f), new Vector2(BridgeX0 + 1f, BridgeZ) },
        new[] { new Vector2(10f, -14f), new Vector2(16f, -21f) },
    };
    const float PathHalf = 1.6f;

    [MenuItem("Tools/BeerAndDragon/Level 3")]
    public static void Menu()
    {
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Уровень 3", "Пересобрать сцену " + ScenePath + " заново?", "Пересобрать", "Нет")) return;
        Create();
    }

    public static void Create()
    {
        Scene was = SceneManager.GetActiveScene();
        bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
        if (additive && was.path == ScenePath) additive = false;
        Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(s);
        Build();
        PlayerToSceneTool.AddPlayer();
        PlacePlayer();
        CheckHeights();
        EditorSceneManager.SaveScene(s, ScenePath);
        if (additive)
        {
            if (was.IsValid()) SceneManager.SetActiveScene(was);
            EditorSceneManager.CloseScene(s, true);
        }
        LevelExitTool.AddToBuildSettings(ScenePath);
        Debug.Log("[BeerAndDragon] Уровень 3: " + ScenePath);
    }

    static void PlacePlayer()
    {
        var knight = Object.FindFirstObjectByType<KnightMovement>();
        if (knight == null) return;
        Transform root = knight.transform;
        while (root.parent != null) root = root.parent;
        float lift = root.position.y;                         // AddPlayer уже поставил над землёй (y = 0)
        root.position = new Vector3(Spawn.x, lift, Spawn.z);
        root.rotation = Quaternion.Euler(0f, 90f, 0f);        // лицом на восток -- к лагерю
        // постобработка на камере игрока -- для LUT (ColorLookup) в профиле уровня
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null && cam.targetTexture == null && cam.name == "PlayerCam") data.renderPostProcessing = true;
        }
        var hold = GameObject.Find("CameraHold");
        if (hold != null) hold.transform.position = new Vector3(Spawn.x, hold.transform.position.y, Spawn.z);
    }

    // ---------------------------------------------------------------- сцена

    static void Build()
    {
        G.EnsureFolder(Dir.TrimEnd('/'));
        G.EnsureFolder(MatDir.TrimEnd('/'));
        packCache.Clear();
        var root = new GameObject("Lvl3").transform;
        Terrain terrain = BuildGround();
        BuildRiverAndBridge(root);
        BuildCastle(root);
        BuildCamp(root);
        BuildBattery(root);
        BuildBounds(root);
        BuildRoadside(root);
        PlacePickups(root);
        BuildCastleRun(root);                                 // АК от Астольфо на мосту, коридоры замка (Level3Castle.cs)
        SetupLight(root);
        terrain.Flush();
    }

    // ---------------------------------------------------------------- земля

    static Terrain BuildGround()
    {
        G.EnsureFolder("Assets/Game/Assets/world");
        G.EnsureFolder("Assets/Game/Assets/world/Terrain");
        string dataPath = "Assets/Game/Assets/world/Terrain/Ground_Lvl3.asset";
        AssetDatabase.DeleteAsset(dataPath);
        var data = new TerrainData { heightmapResolution = 257, alphamapResolution = 256, baseMapResolution = 256 };
        data.size = new Vector3(TSize, THeight, TSize);
        ApplyHeights(data);                         // рельеф -- до сохранения ассета: на диск он попадает сразу с высотами
        AssetDatabase.CreateAsset(data, dataPath);
        GroundSetupTool.ApplyLook(data);
        PackGround(data);
        PaintPaths(data);
        TreeBrushTool.Apply(data);

        GameObject go = Terrain.CreateTerrainGameObject(data);
        go.name = "Ground";
        go.transform.position = new Vector3(-TSize * 0.5f, -TBase, -TSize * 0.5f);
        var t = go.GetComponent<Terrain>();
        t.detailObjectDistance = 70f;
        t.heightmapPixelError = 4f;
        t.drawInstanced = true;
        t.treeBillboardDistance = 80f;
        int ground = LayerMask.NameToLayer("Ground");
        if (ground >= 0) go.layer = ground;
        PlantForest(t);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return t;
    }

    // Высоты из HeightAt; деревья -- заново на землю. Зовётся и в конце сборки: в открытом редакторе (метка lvl3) рельеф
    // однажды пропал (земля плоская на 4 м ниже всего -- солдаты «летали», рва не было), поэтому -- ещё раз и проверка
    static void ApplyHeights(TerrainData data)
    {
        int res = data.heightmapResolution;
        var h = new float[res, res];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
                h[y, x] = HeightAt(x / (res - 1f) * TSize - TSize * 0.5f, y / (res - 1f) * TSize - TSize * 0.5f) / THeight;
        data.SetHeights(0, 0, h);
        if (data.treeInstanceCount > 0) data.SetTreeInstances(data.treeInstances, true);
        EditorUtility.SetDirty(data);
    }

    static void CheckHeights()
    {
        var t = Object.FindFirstObjectByType<Terrain>();
        if (t == null) return;
        ApplyHeights(t.terrainData);
        AssetDatabase.SaveAssets();
        float atSpawn = t.SampleHeight(Spawn) + t.transform.position.y;
        float inMoat = t.SampleHeight(new Vector3((RiverX0 + RiverX1) * 0.5f, 0f, 20f)) + t.transform.position.y;
        if (Mathf.Abs(atSpawn) > 0.3f || inMoat > -1.5f)
            Debug.LogError($"[Lvl3] Рельеф не тот: у появления {atSpawn:F2} м (нужно ~0), во рву {inMoat:F2} м (нужно < -1.5)");
    }

    // Ровно (y = 0), река -- ров с пологими берегами, по краям карты чуть холмов за лесом
    public static float HeightAt(float x, float z)
    {
        float hgt = TBase + (Mathf.PerlinNoise(x * 0.11f + 7f, z * 0.11f + 3f) - 0.5f) * 0.12f;
        float edge = Mathf.Max(Mathf.Abs(x) - 70f, Mathf.Abs(z) - 60f);
        if (edge > 0f) hgt += Mathf.Clamp01(edge / 30f) * (Mathf.PerlinNoise(x * 0.05f, z * 0.05f) * 4f + 1f);
        float mid = (RiverX0 + RiverX1) * 0.5f, half = (RiverX1 - RiverX0) * 0.5f;
        float d = Mathf.Abs(x - mid);
        if (d < half + 1f) hgt -= 3f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((half + 1f - d) / 3f));
        return Mathf.Clamp(hgt, 0f, THeight);
    }

    static float PathDistance(Vector2 p)
    {
        float best = 1e9f;
        foreach (Vector2[] line in Paths)
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], b = line[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
        return best;
    }

    // утоптано: дорожки, середина лагеря, пятачки у пушек, берега реки
    static float Trodden(Vector2 p)
    {
        float noise = (Mathf.PerlinNoise(p.x * 0.4f, p.y * 0.4f) - 0.5f) * 0.8f;
        float k = 1f - Mathf.SmoothStep(0f, 1f, (PathDistance(p) + noise - PathHalf + 0.6f) / 1.2f);
        k = Mathf.Max(k, 1f - Mathf.SmoothStep(0f, 1f, ((p - Fire).magnitude + noise - 6f) / 3f));
        k = Mathf.Max(k, 0.85f * (1f - Mathf.SmoothStep(0f, 1f, ((p - Dump).magnitude + noise - 4f) / 2f)));
        foreach (float z in GunZ)
            k = Mathf.Max(k, 0.9f * (1f - Mathf.SmoothStep(0f, 1f, ((p - new Vector2(BatteryX, z)).magnitude + noise - 3.5f) / 2f)));
        if (p.x > RiverX0 - 2f && p.x < RiverX1 + 2f) k = 1f;
        if (p.x > BridgeX0 - 1f && Mathf.Abs(p.y - BridgeZ) < BridgeW * 0.5f + 1f) k = 1f;      // под мостом трава не растёт
        if (p.x > WallX - 2f && Mathf.Abs(p.y) < 75f) k = Mathf.Max(k, 0.7f);
        return Mathf.Clamp01(k);
    }

    static void PaintPaths(TerrainData d)
    {
        int res = d.alphamapResolution, layers = d.alphamapLayers;
        float[,,] a = d.GetAlphamaps(0, 0, res, res);
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                var p = new Vector2(x / (res - 1f) * TSize - TSize * 0.5f, y / (res - 1f) * TSize - TSize * 0.5f);
                float k = Trodden(p);
                if (k <= 0f) continue;
                for (int l = 0; l < layers; l++) a[y, x, l] *= 1f - k;
                a[y, x, layers - 1] += k;                        // последний слой -- земля
            }
        d.SetAlphamaps(0, 0, a);

        int dres = d.detailResolution;
        for (int layer = 0; layer < d.detailPrototypes.Length; layer++)
        {
            int[,] det = d.GetDetailLayer(0, 0, dres, dres, layer);
            for (int y = 0; y < dres; y++)
                for (int x = 0; x < dres; x++)
                {
                    if (det[y, x] == 0) continue;
                    var p = new Vector2(x / (dres - 1f) * TSize - TSize * 0.5f, y / (dres - 1f) * TSize - TSize * 0.5f);
                    if (Trodden(p) > 0.35f) det[y, x] = 0;
                }
            d.SetDetailLayer(0, 0, layer, det);
        }
    }

    static bool InForestBelt(Vector2 p) =>
        (p.x < PlayX0 - 2f || p.y > PlayZ1 + 2f || p.y < PlayZ0 - 2f)
        && !(p.x > RiverX0 - 3f && p.x < RiverX1 + 3f)                       // не в реке
        && !(p.x > WallX - 3f && Mathf.Abs(p.y) < 70f);                     // не на месте замка

    static void PlantForest(Terrain t)
    {
        TerrainData d = t.terrainData;
        TreePrototype[] protos = d.treePrototypes;
        var trees = Enumerable.Range(0, protos.Length).Where(i => protos[i].prefab != null && !protos[i].prefab.name.StartsWith("bush")).ToList();
        var bushes = Enumerable.Range(0, protos.Length).Where(i => protos[i].prefab != null && protos[i].prefab.name.StartsWith("bush")).ToList();
        if (trees.Count == 0) return;
        var rng = new System.Random(3);
        var all = new List<TreeInstance>();
        float R() => (float)rng.NextDouble();
        void Add(Vector2 p, int kind, float hMin, float hMax)
        {
            float hs = Mathf.Lerp(hMin, hMax, R());
            all.Add(new TreeInstance
            {
                prototypeIndex = kind,
                position = new Vector3((p.x + TSize * 0.5f) / TSize, 0f, (p.y + TSize * 0.5f) / TSize),
                heightScale = hs, widthScale = hs * Mathf.Lerp(0.9f, 1.15f, R()),
                rotation = R() * Mathf.PI * 2f, color = Color.white, lightmapColor = Color.white,
            });
        }
        float half = TSize * 0.5f - 2f;
        // лес: сетка с разбросом
        for (float x = -half; x < half; x += 4.6f)
            for (float z = -half; z < half; z += 4.6f)
            {
                var p = new Vector2(x + (R() - 0.5f) * 3.6f, z + (R() - 0.5f) * 3.6f);
                if (!InForestBelt(p)) continue;
                Add(p, trees[rng.Next(trees.Count)], 0.9f, 1.4f);
            }
        // опушка: кусты и редкие деревья прямо по краю поля
        if (bushes.Count > 0)
            for (float x = -half; x < half; x += 2.4f)
                for (float z = -half; z < half; z += 2.4f)
                {
                    var p = new Vector2(x + (R() - 0.5f) * 2f, z + (R() - 0.5f) * 2f);
                    bool edge = InForestBelt(p) && !InForestBelt(p + new Vector2(5f, 0f)) || InForestBelt(p) && !InForestBelt(p + new Vector2(0f, 5f))
                             || InForestBelt(p) && !InForestBelt(p - new Vector2(0f, 5f));
                    if (edge) Add(p, bushes[rng.Next(bushes.Count)], 0.8f, 1.3f);
                }
        // по полю -- несколько одиноких деревьев и кустов (не на дорожках, не в лагере и не на батарее)
        var lone = new[] { new Vector2(-48f, 30f), new Vector2(-40f, -20f), new Vector2(-55f, -35f), new Vector2(-30f, 38f),
                           new Vector2(30f, 30f), new Vector2(28f, 8f), new Vector2(-25f, -32f), new Vector2(0f, 38f), new Vector2(32f, -38f) };
        foreach (Vector2 p in lone) Add(p, trees[rng.Next(trees.Count)], 0.8f, 1.1f);
        if (bushes.Count > 0)
            foreach (Vector2 p in new[] { new Vector2(-50f, 2f), new Vector2(-36f, 26f), new Vector2(-8f, -30f), new Vector2(24f, 40f), new Vector2(-62f, 24f) })
                Add(p, bushes[rng.Next(bushes.Count)], 0.8f, 1.2f);
        d.SetTreeInstances(all.ToArray(), true);
    }

    // ---------------------------------------------------------------- река, мост

    static void BuildRiverAndBridge(Transform root)
    {
        var r = Group(root, "River & Bridge");
        Material water = MatT("Water", PackTex("PS1/Textures/water.jpg"), new Color(0.7f, 0.85f, 0.85f), 0.9f);
        Material stone = Mat("BridgeStone", "stone_blocks", new Color(0.78f, 0.74f, 0.68f));
        Material dark = Mat("StoneDark", "stone_dark", new Color(0.6f, 0.58f, 0.55f));
        Block(r, "Water", new Vector3((RiverX0 + RiverX1) * 0.5f, -1.0f, 0f), new Vector3(RiverX1 - RiverX0 + 4f, 0.1f, TSize), water, false);

        float x1 = WallX + 0.5f, len = x1 - BridgeX0, cx = (BridgeX0 + x1) * 0.5f;
        CorridorTool.MarkGround(Block(r, "BridgeDeck", new Vector3(cx, -0.3f, BridgeZ), new Vector3(len, 0.7f, BridgeW), stone));
        for (int side = -1; side <= 1; side += 2)
        {
            float z = BridgeZ + side * (BridgeW * 0.5f - 0.2f);
            Block(r, "Parapet", new Vector3(cx, 0.45f, z), new Vector3(len, 0.9f, 0.4f), stone);
            for (float x = BridgeX0 + 1f; x < x1; x += 3f)
                Block(r, "ParapetCap", new Vector3(x, 0.98f, z), new Vector3(0.55f, 0.18f, 0.55f), dark, false);
        }
        // опоры в реке и арки
        for (float x = RiverX0 + 2f; x < RiverX1; x += 6f)
        {
            Block(r, "Pier", new Vector3(x, -2.3f, BridgeZ), new Vector3(2.2f, 3.6f, BridgeW + 0.6f), dark);
            Block(r, "Cutwater", new Vector3(x, -2.3f, BridgeZ + BridgeW * 0.5f + 0.6f), new Vector3(1.6f, 3.6f, 1.2f), dark, false);
        }
        SurfaceTextures.BoxUvAll(r, 2f, stone, dark);
        SurfaceTextures.BoxUvAll(r, 8f, water);
        // с моста не спрыгнуть
        Wall(r, new Vector3(cx, 0f, BridgeZ - BridgeW * 0.5f), new Vector3(len, 8f, 0.3f));
        Wall(r, new Vector3(cx, 0f, BridgeZ + BridgeW * 0.5f), new Vector3(len, 8f, 0.3f));
        // фонари у въезда на мост
        foreach (int side in new[] { -1, 1 })
            Lantern(r, new Vector3(BridgeX0 + 0.8f, 0f, BridgeZ + side * (BridgeW * 0.5f + 0.6f)), 2.6f);
    }

    // ---------------------------------------------------------------- замок

    // Замок из кусков Castle Pack (Packs/Castle, tools/blender/pack_pieces_to_fbx.py): кусок стены 2x4x2 м
    // увеличен в K раз; внизу -- сплошной блок (по нему ходят часовые), сверху -- стена с зубцами; ворота --
    // кусок с проёмом крупнее (GK), в проёме -- кованая дверь, за ней невидимая стенка: ворота не открываются.
    static void BuildCastle(Transform root)
    {
        var c = Group(root, "Castle");
        GameObject wall = Pack("Castle/Wall_2x4"), ruined = Pack("Castle/Wall_2x4_ruined"), block = Pack("Castle/Building_Shape_Beveled_rectangle"),
            gate = Pack("Castle/Gate_2x4"), door = Pack("Castle/Gate_Door");
        const float K = 4.5f, GK = 8f, Seg = 4f * K, H = 2f * K;           // стена: блок 9 м + зубчатая 9 м = 18 м
        float gate0 = BridgeZ - 2f * GK, gate1 = BridgeZ + 2f * GK;         // ворота -- 32 м по фронту
        // стена вдоль реки: от краёв ворот наружу
        var segs = new List<float>();
        for (float z = gate0 - Seg * 0.5f; z > -100f; z -= Seg) segs.Add(z);
        for (float z = gate1 + Seg * 0.5f; z < 100f; z += Seg) segs.Add(z);
        float south = segs.Min() - Seg * 0.5f, north = segs.Max() + Seg * 0.5f;
        foreach (float z in segs)
        {
            Piece(block, c, new Vector3(WallX + K, 0f, z), K, true);
            Piece(z == segs.Min() ? ruined : wall, c, new Vector3(WallX + 0.2f * K, H, z), K, true);
        }
        // северная и южная стены -- вглубь, на восток
        for (float x = WallX + 2f * K + Seg * 0.5f; x < WallX + 60f; x += Seg)
            foreach (float z in new[] { south, north })
            {
                Piece(block, c, new Vector3(x, 0f, z), K, false);
                Piece(wall, c, new Vector3(x, H, z), K, false);
            }
        // ворота: кусок с проёмом, кованая дверь, над ними -- надвратная стена с зубцами (выше остальных)
        Piece(gate, c, new Vector3(WallX + 0.28f * GK, 0f, BridgeZ), GK, true).name = "Gate";
        var leaf = Piece(door, c, new Vector3(WallX + 0.28f * GK, 0f, BridgeZ), GK, true);
        leaf.name = "GateLeaf";
        float gateTop = 2.05f * GK;
        foreach (float dz in new[] { -GK, GK })
            Piece(wall, c, new Vector3(WallX + 0.2f * 4f, gateTop, BridgeZ + dz), 4f, true);
        Block(c, "GateBlock", new Vector3(WallX + 2.2f, 6f, BridgeZ), new Vector3(1.2f, 12f, BridgeW + 4f), null, true, visible: false);
        // башни: у ворот -- самые толстые, по стене -- на стыках; донжон за стеной
        Tower(c, new Vector3(WallX + 2f, 0f, gate0), 6.5f, 3);
        Tower(c, new Vector3(WallX + 2f, 0f, gate1), 6.5f, 3);
        foreach (float z in new[] { south, gate0 - 2f * Seg, gate1 + 2f * Seg, gate1 + 4f * Seg, north })
            Tower(c, new Vector3(WallX + 2f, 0f, z), 5.5f, 3);
        Tower(c, new Vector3(100f, 0f, -14f), 8f, 3);
        Tower(c, new Vector3(100f, 0f, 22f), 8f, 3);
        Piece(block, c, new Vector3(100f, 0f, 4f), 7f, true);
        Piece(block, c, new Vector3(100f, 14f, 4f), 7f, true);
        Piece(wall, c, new Vector3(94f, 28f, 4f), 7f, true);

        // знамёна на стене и факелы у ворот
        Material wood = MatT("GateWood", PackTex("PS1/Textures/wood.JPG"), new Color(0.75f, 0.65f, 0.55f));
        Material banner = MatT("Banner", PackTex("Market/Textures/Fabric_2.png"), new Color(0.75f, 0.2f, 0.16f));
        foreach (float z in new[] { gate0 - Seg, gate1 + Seg, gate1 + 3f * Seg })
        {
            Block(c, "Banner", new Vector3(WallX - 0.08f, 12.5f, z), new Vector3(0.08f, 7f, 3f), banner, false);
            Block(c, "BannerPole", new Vector3(WallX - 0.15f, 16.1f, z), new Vector3(0.16f, 0.16f, 3.6f), wood, false);
        }
        foreach (float z in new[] { BridgeZ - 6f, BridgeZ + 6f })
        {
            var l = PointLight(c, "GateTorch", new Vector3(WallX - 0.7f, 4.4f, z), new Color(1f, 0.6f, 0.25f), 2.6f, 10f);
            l.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 2.6f;
            Block(c, "Torch", new Vector3(WallX - 0.35f, 3.8f, z), new Vector3(0.14f, 0.7f, 0.14f), wood, false);
            Flames(l.transform, 0.12f, 0.35f, 14f);
        }
        SurfaceTextures.BoxUvAll(c, 1f, wood, banner);
    }

    // Круглая башня из кусков: levels «бочонков» Tower_Mid, сверху зубцы Tower_top_1 и шатёр Roof_Cone (k -- масштаб)
    static void Tower(Transform parent, Vector3 basePos, float k, int levels)
    {
        GameObject mid = Pack("Castle/Tower_Mid"), top = Pack("Castle/Tower_top_1"), cone = Pack("Castle/Roof_Cone");
        var t = Group(parent, "Tower");
        t.localPosition = basePos;
        for (int i = 0; i < levels; i++) Piece(mid, t, new Vector3(0f, i * 2f * k, 0f), k, false);
        float y = levels * 2f * k;
        Piece(top, t, new Vector3(0f, y, 0f), k, false);
        Piece(cone, t, new Vector3(0f, y + 1.1f * k, 0f), k, false, solid: false);
    }

    // ---------------------------------------------------------------- лагерь

    static void BuildCamp(Transform root)
    {
        var c = Group(root, "Camp");
        Material canvas = MatT("TentCanvas", PackTex("Market/Textures/Tiles/TentCanvas.png"), new Color(0.95f, 0.95f, 0.85f));
        Material wood = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        Material logs = Mat("Logs", "wood_timber", new Color(0.6f, 0.48f, 0.38f));
        Material bags = MatT("Sandbags", PackTex("Market/Textures/Tiles/Burlap.png"), new Color(1f, 0.95f, 0.85f));
        Material crate = Mat("AmmoCrate", "metal_green", new Color(0.5f, 0.58f, 0.36f));
        Material stone = Mat("FireStone", "stone_dark", new Color(0.55f, 0.53f, 0.5f));
        Material paper = Mat("Map", null, new Color(0.86f, 0.8f, 0.62f));
        Material flag = Mat("Flag", "fabric", new Color(0.6f, 0.12f, 0.1f));
        Material brass = Mat("Brass", null, new Color(0.78f, 0.6f, 0.26f), 0.55f, 0.6f);

        // палатки по краю овала
        var tents = new (Vector2 p, float yaw)[] { (new Vector2(-24f, 30f), 20f), (new Vector2(-11f, 33f), -10f), (new Vector2(-28f, 10f), 80f), (new Vector2(-22f, -2f), 120f) };
        foreach (var t in tents) Tent(c, t.p, t.yaw, canvas, wood);

        // костёр: камни кругом, брёвна шалашом, огонь, свет
        var fire = Group(c, "Campfire");
        fire.localPosition = new Vector3(Fire.x, 0f, Fire.y);
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.PI * 2f / 9f;
            Block(fire, "Stone", new Vector3(Mathf.Cos(a) * 0.75f, 0.1f, Mathf.Sin(a) * 0.75f), new Vector3(0.32f, 0.22f, 0.28f), stone, false)
                .transform.localRotation = Quaternion.Euler(0f, a * 57f, 0f);
        }
        for (int i = 0; i < 4; i++)
        {
            var l = Cylinder(fire, "FireLog", new Vector3(0f, 0.25f, 0f), new Vector3(0.12f, 0.45f, 0.12f), logs, false);
            l.transform.localRotation = Quaternion.Euler(55f, i * 90f + 20f, 0f);
        }
        var fl = PointLight(fire, "FireLight", new Vector3(0f, 0.9f, 0f), new Color(1f, 0.55f, 0.2f), 2.4f, 11f);
        fl.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 2.4f;
        Flames(fire, 0.35f, 0.6f, 34f);
        // брёвна-лавки вокруг
        foreach (float a in new[] { 20f, 140f, 250f })
        {
            float r = a * Mathf.Deg2Rad;
            var bench = Cylinder(fire, "BenchLog", new Vector3(Mathf.Cos(r) * 2.6f, 0.22f, Mathf.Sin(r) * 2.6f), new Vector3(0.42f, 1.1f, 0.42f), logs);
            bench.transform.localRotation = Quaternion.Euler(0f, -a, 90f);
        }

        // стол с картой (готическая мебель), стулья, подсвечник, пачка патронов
        var table = Group(c, "MapTable");
        table.localPosition = new Vector3(-9f, 0f, 24f);
        table.localRotation = Quaternion.Euler(0f, 15f, 0f);
        GameObject desk = Prop(Pack("Gothic/DinnerTable"), table, Vector3.zero, 0.8f, 0f);
        float top = WorldBounds(desk).max.y;
        Block(table, "Map", new Vector3(0.1f, top + 0.005f, 0f), new Vector3(1.1f, 0.01f, 0.75f), paper, false).transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
        Prop(Pack("Gothic/Chair"), table, new Vector3(-0.4f, 0f, -1.3f), 1.15f, 0f);
        Prop(Pack("Gothic/Chair"), table, new Vector3(0.7f, 0f, 1.35f), 1.15f, 190f);
        Prop(Pack("Gothic/CandleStick", false), table, new Vector3(-0.85f, top, 0.25f), 0.5f, 0f, false);
        PointLight(table, "Candle", new Vector3(-0.85f, top + 0.6f, 0.25f), new Color(1f, 0.75f, 0.4f), 0.8f, 4f);
        Prop(Pack("Ammo/RifleAmmo_240", false), table, new Vector3(0.75f, top, -0.2f), 0.08f, 30f, false);
        Prop(Pack("Gothic/Bench"), c, new Vector3(-12.5f, 0f, 21.5f), 0.85f, 100f);
        // интендантский навес (Medieval Market): мешки, бочки, окорока -- кормят расчёт
        Prop(Pack("Market/MarketStall"), c, new Vector3(-1f, 0f, 31.5f), 3.6f, 180f);

        // склад снарядов за мешками
        var dump = Group(c, "AmmoDump");
        dump.localPosition = new Vector3(Dump.x, 0f, Dump.y);
        for (int i = 0; i < 12; i++)
        {
            float a = (i / 11f - 0.5f) * 220f * Mathf.Deg2Rad + Mathf.PI;          // полукруг с открытой стороной к батарее
            Block(dump, "Sandbags", new Vector3(Mathf.Cos(a) * 4f, 0.45f, Mathf.Sin(a) * 4f), new Vector3(1.4f, 0.9f, 0.7f), bags)
                .transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
        }
        // ящики с патронами (PSX Ammo Boxes) штабелем
        GameObject can = Pack("Ammo/large_ammo_box_240"), small = Pack("Ammo/Auto_Ammo_240");
        for (int i = 0; i < 8; i++)
            Prop(can, dump, new Vector3(-2.4f + (i % 3) * 1f, (i / 3) * 0.48f, -1.8f), 0.48f, (i % 2) * 180f).name = "AmmoCrate";
        Prop(small, dump, new Vector3(1f, 0f, -2f), 0.45f, 20f);
        Prop(small, dump, new Vector3(1.5f, 0f, -1.6f), 0.45f, -15f);
        ShellStack(dump, new Vector3(-1.5f, 0f, 1.2f), 5, brass);
        ShellStack(dump, new Vector3(0.2f, 0f, 1.6f), 4, brass);
        // флаг и фонари
        var pole = Cylinder(c, "FlagPole", new Vector3(-14f, 3.5f, 26f), new Vector3(0.12f, 3.5f, 0.12f), wood);
        Block(c, "Flag", new Vector3(-13.1f, 6.2f, 26f), new Vector3(1.8f, 1.1f, 0.04f), flag, false);
        foreach (var p in new[] { new Vector2(-26f, 20f), new Vector2(-6f, 26f), new Vector2(-7f, 6f), new Vector2(-24f, 4f) })
            Lantern(c, new Vector3(p.x, 0f, p.y), 2.4f);
        // бочки и ящики там-сям (Kenney Retro Medieval)
        GameObject barrel = Pack("Kenney/detail-barrel"), barrels = Pack("Kenney/barrels"), box = Pack("Kenney/detail-crate"), boxRopes = Pack("Kenney/detail-crate-ropes");
        Prop(barrels, c, new Vector3(-27.5f, 0f, 24.5f), 1.3f, 30f);
        Prop(barrel, c, new Vector3(-30f, 0f, 16f), 1.1f, 0f);
        Prop(barrel, c, new Vector3(-6.5f, 0f, 9f), 1.1f, 40f);
        Prop(box, c, new Vector3(-29f, 0f, 14.6f), 0.9f, 15f);
        Prop(boxRopes, c, new Vector3(-29.3f, 0.9f, 14.7f), 0.7f, 40f);
        Prop(boxRopes, c, new Vector3(-18f, 0f, 30.5f), 0.9f, -20f);
        Prop(box, c, new Vector3(5.2f, 0f, 9.5f), 0.9f, 10f);
        // плетень по западному краю лагеря (с проходом для дорожки)
        GameObject fence = Pack("Kenney/fence-wood");
        for (float z = 2f; z < 30f; z += 2.8f)
        {
            if (z > 10f && z < 19f) continue;
            Prop(fence, c, new Vector3(-33.5f + Mathf.Sin(z) * 0.3f, 0f, z), 0.95f, 90f + Mathf.Sin(z * 3f) * 6f);
        }
        SurfaceTextures.BoxUvAll(c, 1f, canvas, wood, bags, crate, flag);
        PlaceCampCrew(c);
    }

    static void Tent(Transform parent, Vector2 p, float yaw, Material canvas, Material wood)
    {
        var t = Group(parent, "Tent");
        t.localPosition = new Vector3(p.x, 0f, p.y);
        t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        const float w = 3.4f, len = 4.4f, h = 2.3f;
        float slope = Mathf.Atan2(h, w * 0.5f) * Mathf.Rad2Deg, side = Mathf.Sqrt(h * h + w * w * 0.25f);
        for (int s = -1; s <= 1; s += 2)
        {
            var panel = Block(t, "Canvas", new Vector3(s * w * 0.25f, h * 0.5f, 0f), new Vector3(side, 0.06f, len), canvas);
            panel.transform.localRotation = Quaternion.Euler(0f, 0f, -s * slope);       // внешний край -- вниз
        }
        Block(t, "Back", new Vector3(0f, h * 0.35f, len * 0.5f - 0.03f), new Vector3(w * 0.55f, h * 0.7f, 0.05f), canvas, false);
        Block(t, "Ridge", new Vector3(0f, h + 0.02f, 0f), new Vector3(0.08f, 0.08f, len + 0.4f), wood, false);
        Block(t, "PoleF", new Vector3(0f, h * 0.5f, -len * 0.5f - 0.1f), new Vector3(0.08f, h, 0.08f), wood, false);
        Block(t, "PoleB", new Vector3(0f, h * 0.5f, len * 0.5f + 0.1f), new Vector3(0.08f, h, 0.08f), wood, false);
        Block(t, "Bedroll", new Vector3(0.5f, 0.08f, 0.3f), new Vector3(0.7f, 0.16f, 1.8f), Mat("Bedroll", "fabric", new Color(0.35f, 0.3f, 0.25f)), false);
    }

    static void ShellStack(Transform parent, Vector3 at, int rows, Material brass)
    {
        // пирамида снарядов, лёжа
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < rows - r; i++)
            {
                Vector3 p = at + new Vector3((i - (rows - r - 1) * 0.5f) * 0.2f, 0.1f + r * 0.17f, 0f);
                var s = Cylinder(parent, "Shell", p, new Vector3(0.18f, 0.32f, 0.18f), brass, false);
                s.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
    }

    // ---------------------------------------------------------------- батарея

    static void BuildBattery(Transform root)
    {
        var b = Group(root, "Battery");
        Material bags = MatT("Sandbags", PackTex("Market/Textures/Tiles/Burlap.png"), new Color(1f, 0.95f, 0.85f));
        Material brass = Mat("Brass", null, new Color(0.78f, 0.6f, 0.26f), 0.55f, 0.6f);
        Material crate = Mat("AmmoCrate", "metal_green", new Color(0.5f, 0.58f, 0.36f));
        Material wood = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        GameObject[] guns = { Artillery("Artillery_V1"), Artillery("Artillery_V2") };
        var gunRoots = new List<Transform>();
        for (int i = 0; i < GunZ.Length; i++)
        {
            var e = Group(b, "Gun_" + (i + 1));
            e.localPosition = new Vector3(BatteryX, 0f, GunZ[i]);
            GameObject src = guns[i % 2] ?? guns[0] ?? guns[1];
            if (src != null)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, e);
                g.name = src.name;
                g.transform.localPosition = Vector3.zero;
                g.transform.localRotation = Quaternion.Euler(0f, MuzzleYaw(g), 0f);    // дуло -- на восток (+X)
                if (i == BrokenGun)
                {
                    g.transform.localRotation *= Quaternion.Euler(0f, 0f, 6f);       // без колеса -- завалилась набок
                    var wheel = Cylinder(e, "LooseWheel", new Vector3(-1.5f, 0.12f, 2f), new Vector3(1.3f, 0.06f, 1.3f), Mat("Wheel", "wood_dark", new Color(0.4f, 0.35f, 0.3f)));
                    wheel.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
                    Block(e, "Toolbox", new Vector3(-1.2f, 0.18f, -1.6f), new Vector3(0.7f, 0.36f, 0.35f), Mat("Toolbox", "metal_grey", new Color(0.55f, 0.15f, 0.1f), 0.4f));
                }
                foreach (var col in g.GetComponentsInChildren<MeshRenderer>())
                    if (col.GetComponent<Collider>() == null) col.gameObject.AddComponent<BoxCollider>();
            }
            // полукруг мешков перед пушкой (дуло -- на восток)
            for (int k = 0; k < 7; k++)
            {
                float a = (k / 6f - 0.5f) * 150f * Mathf.Deg2Rad;
                Block(e, "Sandbags", new Vector3(Mathf.Cos(a) * 4.2f, 0.4f, Mathf.Sin(a) * 4.2f), new Vector3(1.5f, 0.8f, 0.7f), bags)
                    .transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
            }
            ShellStack(e, new Vector3(-2.6f, 0f, 2.4f), 3, brass);
            Prop(Pack("Ammo/large_ammo_box_240"), e, new Vector3(-2.6f, 0f, -2.4f), 0.48f, 80f).name = "AmmoCrate";
            Prop(Pack("Ammo/large_ammo_box_240"), e, new Vector3(-2.5f, 0.48f, -2.45f), 0.48f, 95f).name = "AmmoCrate";
            gunRoots.Add(e);
        }
        // таблички-колышки с номерами расчётов и маскировочная сеть над двумя пушками
        Material net = Mat("Netting", "fabric", new Color(0.32f, 0.38f, 0.2f));
        foreach (int i in new[] { 1, 4 })
        {
            Vector3 c = new Vector3(BatteryX, 0f, GunZ[i]);
            foreach (var p in new[] { new Vector2(-2.6f, -2.6f), new Vector2(2.6f, -2.6f), new Vector2(-2.6f, 2.6f), new Vector2(2.6f, 2.6f) })
                Block(b, "NetPole", c + new Vector3(p.x, 1.4f, p.y), new Vector3(0.1f, 2.8f, 0.1f), wood, false);
            Block(b, "Net", c + new Vector3(0f, 2.85f, 0f), new Vector3(5.8f, 0.05f, 5.8f), net, false);
        }
        SurfaceTextures.BoxUvAll(b, 1f, bags, crate, wood, net);
        PlaceBatteryCrew(b, gunRoots);
    }

    static GameObject Artillery(string name)
    {
        string fbx = ArtilleryDir + name + ".fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (model == null)
        {
            Debug.LogWarning("[Lvl3] Нет модели " + fbx + " (tools/blender/artillery_to_fbx.py)");
            return null;
        }
        // материал из текстур glTF: цвет, нормали; металл/шероховатость -- числами (PS1-вид)
        string tex = ArtilleryDir + "Textures/" + name + "_Mat_";
        string normal = tex + "Normal.png";
        var ni = (TextureImporter)AssetImporter.GetAtPath(normal);
        if (ni != null && ni.textureType != TextureImporterType.NormalMap)
        {
            ni.textureType = TextureImporterType.NormalMap;
            ni.maxTextureSize = 1024;
            ni.SaveAndReimport();
        }
        Material m = SurfaceTextures.Lit(MatDir + "Lvl3_" + name + ".mat", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "BaseColor.png"), Color.white, 0.35f);
        var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        if (n != null)
        {
            m.SetTexture("_BumpMap", n);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0.45f);
        EditorUtility.SetDirty(m);

        // префаб: модель с этим материалом
        string prefabPath = ArtilleryDir + name + ".prefab";
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
        var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        return prefab;
    }

    // Куда смотрит дуло: длинная ось модели по горизонтали, дуло -- конец повыше (у хобота -- сошник на земле)
    static float MuzzleYaw(GameObject g)
    {
        var verts = new List<Vector3>();
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null)
                verts.AddRange(mf.sharedMesh.vertices.Select(v => g.transform.InverseTransformPoint(mf.transform.TransformPoint(v))));
        if (verts.Count == 0) return 0f;
        float spanX = verts.Max(v => v.x) - verts.Min(v => v.x), spanZ = verts.Max(v => v.z) - verts.Min(v => v.z);
        bool alongX = spanX > spanZ;
        var sorted = verts.OrderBy(v => alongX ? v.x : v.z).ToList();
        int k = Mathf.Max(1, sorted.Count / 20);
        float lowEnd = sorted.Take(k).Average(v => v.y), highEnd = sorted.Skip(sorted.Count - k).Average(v => v.y);
        bool muzzlePositive = highEnd > lowEnd;
        // нужен поворот, переводящий направление дула в +X
        if (alongX) return muzzlePositive ? 0f : 180f;
        return muzzlePositive ? 90f : -90f;     // +Z -> +X: поворот на +90 вокруг Y
    }

    // ---------------------------------------------------------------- солдаты

    static void PlaceCampCrew(Transform camp)
    {
        // сидят на брёвнах-лавках у костра (как лавки: 20 и 250 градусов, радиус 2.6), двое стоят рядом
        Vector3 Log(float deg) => new Vector3(Fire.x + Mathf.Cos(deg * Mathf.Deg2Rad) * 2.6f, 0f, Fire.y + Mathf.Sin(deg * Mathf.Deg2Rad) * 2.6f);
        Soldier(camp, "Soldier_Sitting1", Log(20f), ArtillerySoldier.Job.Idle, 2);
        Soldier(camp, "Soldier_Sitting2", Log(250f), ArtillerySoldier.Job.Idle, 2);
        Soldier(camp, "Soldier_Standing1", new Vector3(Fire.x - 3.2f, 0f, Fire.y + 1.6f), ArtillerySoldier.Job.Idle, 0);
        Soldier(camp, "Soldier_Standing2", new Vector3(-26f, 0f, 22f), ArtillerySoldier.Job.Idle, 0);

        // Астольфо -- встречает у входа в лагерь, рассказывает план штурма (диалог Npc_Lvl3_Astolfo)
        var astolfo = new GameObject("Npc_Lvl3_Astolfo");
        astolfo.transform.SetParent(camp, false);
        astolfo.transform.position = new Vector3(-37f, HeightAt(-37f, 16.2f) - TBase, 16.2f);   // у тропинки перед плетнём
        var acap = astolfo.AddComponent<CapsuleCollider>();
        acap.radius = 0.35f;
        acap.height = 1.8f;
        acap.center = new Vector3(0f, 0.9f, 0f);
        Transform asprite = SpriteQuad(astolfo.transform, "Sprite", AstolfoTex, Dir + "Npc/astolfo.mat", 1.85f);
        if (asprite != null) asprite.localPosition = new Vector3(0f, 1.85f * 0.5f, 0f);
        var anpc = astolfo.AddComponent<DialogueNpc>();
        anpc.dialogue = NpcSetupTool.EnsureDialogue(AstolfoDialoguePath, FillAstolfo);
        anpc.sprite = asprite;

        // сержант -- у стола с картой, с ним можно поговорить
        var sergeant = Soldier(camp, "Npc_Lvl3_Sergeant", new Vector3(-10.5f, 0f, 22f), ArtillerySoldier.Job.Idle, 0, talk: true);
        var npc = sergeant.AddComponent<DialogueNpc>();
        npc.dialogue = NpcSetupTool.EnsureDialogue(SergeantDialoguePath, FillSergeant);
        npc.sprite = sergeant.transform.Find("Sprite");
        npc.swayAngle = 3f;
    }

    static void PlaceBatteryCrew(Transform battery, List<Transform> guns)
    {
        // подносчики: склад -> позади пушки (с запада), каждый к своей
        int[] carryTo = { 0, 1, 2, 4 };
        for (int i = 0; i < carryTo.Length; i++)
        {
            Vector3 dump = new Vector3(Dump.x + 1.5f, 0f, Dump.y + (i - 1.5f) * 1.2f);
            Vector3 gun = new Vector3(BatteryX - 3.2f, 0f, GunZ[carryTo[i]] + 1.6f);
            var a = Soldier(battery, "Soldier_Carrier" + (i + 1), dump, ArtillerySoldier.Job.Carry, 0).GetComponent<ArtillerySoldier>();
            a.from = dump;
            a.to = gun;
            a.speed = 1.4f + i * 0.12f;
        }
        // ремонт сломанной пушки -- двое с молотками
        Transform broken = guns[BrokenGun];
        var target = new GameObject("RepairSpot").transform;
        target.SetParent(broken, false);
        target.localPosition = new Vector3(0f, 0.6f, 0f);
        Soldier(battery, "Soldier_Repair1", broken.position + new Vector3(-0.6f, 0f, 2.2f), ArtillerySoldier.Job.Repair, 0, target);
        Soldier(battery, "Soldier_Repair2", broken.position + new Vector3(0.4f, 0f, -2.1f), ArtillerySoldier.Job.Repair, 0, target);
        // наводчик стоит у пушки
        Soldier(battery, "Soldier_Gunner", new Vector3(BatteryX - 1.6f, 0f, GunZ[2] - 1.8f), ArtillerySoldier.Job.Idle, 0);
    }

    const float SoldierHeight = 1.75f;
    const string ShellTex = Dir + "Soldier/soldier_shell.png", HammerTex = Dir + "Soldier/soldier_hammer.png";

    // Солдат -- плоский спрайт на земле (как остальные НПС), без единой 3D-детали: картинка-бюст, у подносчика --
    // картинка снаряда в руках, у ремонтника -- картинка молотка. talk -- сержант: вместо ArtillerySoldier DialogueNpc
    static GameObject Soldier(Transform parent, string name, Vector3 pos, ArtillerySoldier.Job job, int style, Transform lookAt = null, bool talk = false)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(pos.x, HeightAt(pos.x, pos.z) - TBase, pos.z);
        var cap = root.AddComponent<CapsuleCollider>();
        cap.radius = 0.4f;
        cap.height = 1.8f;
        cap.center = new Vector3(0f, 0.9f, 0f);
        Transform sprite = SpriteQuad(root.transform, "Sprite", SoldierTex, SoldierMat, SoldierHeight);
        if (sprite != null) sprite.localPosition = new Vector3(0f, SoldierHeight * 0.5f, 0f);
        if (talk) return root;
        var a = root.AddComponent<ArtillerySoldier>();
        a.job = job;
        a.idleStyle = style;
        a.lookAt = lookAt;
        a.sprite = sprite;
        if (job == ArtillerySoldier.Job.Carry)
        {
            a.shell = SpriteQuad(root.transform, "Shell", ShellTex, Dir + "Soldier/soldier_shell.mat", 0.5f);
            if (a.shell != null)
            {
                a.shell.localPosition = new Vector3(0.18f, 0.55f, -0.08f);
                a.shell.localRotation = Quaternion.Euler(0f, 0f, -70f);       // держит снаряд поперёк, носиком вперёд
            }
        }
        if (job == ArtillerySoldier.Job.Repair)
        {
            var pivot = new GameObject("Hammer").transform;              // ось -- у кулака, картинка выше
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0.95f, 0.5f, -0.08f);           // сбоку от картинки, не на лице
            Transform h = SpriteQuad(pivot, "HammerSprite", HammerTex, Dir + "Soldier/soldier_hammer.mat", 0.5f);
            if (h != null) h.localPosition = new Vector3(0f, 0.2f, 0f);
            a.hammer = pivot;
        }
        return root;
    }

    // Картинка на квадрате (Unlit, вырезка по альфе, как у НПС); высота -- в метрах, ширина -- по картинке
    static Transform SpriteQuad(Transform parent, string name, string texPath, string matPath, float height)
    {
        NpcSetupTool.SetupTexture(texPath);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            Debug.LogWarning("[Lvl3] Нет картинки " + texPath + " (python -I tools/sprites/lvl3_ui.py)");
            return null;
        }
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        quad.transform.localScale = new Vector3(height * tex.width / tex.height, height, 1f);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = NpcSetupTool.BuildMaterial(tex, matPath);
        mr.shadowCastingMode = ShadowCastingMode.On;
        return quad.transform;
    }

    public const string AstolfoDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Lvl3_Astolfo.asset";
    public const string PlanFlag = "lvl3_plan";
    const string AstolfoTex = Dir + "Npc/astolfo.png";

    // Диалог -- из «3 лвл/диалог.docx»: план штурма; после него Астольфо только желает удачи (флаг PlanFlag)
    static void FillAstolfo(Dialogue d)
    {
        d.speaker = "Астольфо";
        var luck = NpcSetupTool.Line("luck", "Удачи ~~~", null);
        luck.condition = PlanFlag;
        var end = NpcSetupTool.Line("end", "До встречи господин ^-^", null);
        end.setFlag = PlanFlag;
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Господин рыцарь! Вы наконец-то прибыли ~~~\n\nМы разворачиваем артиллерию и готовимся к штурму замка.", null,
                ("На сколько готова артиллерия?", "2"), ("Будут ли ещё рыцари?", "3")),
            NpcSetupTool.Line("2", "Артиллерия готова на 80%. Осталось починить последнюю пушку.", null, ("Каков детальный план?", "4")),
            NpcSetupTool.Line("3", "К сожалению, нет, они все в отпуске.", null, ("Каков детальный план?", "4")),
            NpcSetupTool.Line("4", "План следующий: принцесса Тето находится не в самом замке, а в башне замка, попасть туда можно по мосту.", "5"),
            NpcSetupTool.Line("5", "Вам предстоит пробраться через весь замок и перейти через мост к Вендиго и спасти принцессу!", null,
                ("Звучит не так уж и сложно", "6"), ("А зачем артиллерия в таком случае?", "7")),
            NpcSetupTool.Line("6", "Может, и звучит не сложно, но есть один нюанс!", "8"),
            NpcSetupTool.Line("7", "О! Как раз об этом!", "8"),
            NpcSetupTool.Line("8", "Как только вы пойдёте по мосту в башню, вас заметят сторожевые и вызовут подмогу из замка. Чтобы они не могли к вам дойти, мы взорвём мост.", null,
                ("А по мне не попадёте?", "9"), ("Понятно", "10")),
            NpcSetupTool.Line("9", "Надеюсь, что нет >_<\n\nВы можете собраться здесь и отправляться в замок.", null, ("Ну ладно…\n\nДо встречи, Астольфо ~~~", "end")),
            NpcSetupTool.Line("10", "Отлично! Вы можете собраться здесь и отправляться в замок.", null, ("До встречи, Астольфо ~~~", "end")),
            end,
            luck,
        };
    }

    static void FillSergeant(Dialogue d)
    {
        d.speaker = "Сержант";
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("hello", "Стой, кто идёт? А, ещё один рыцарь. Born to LARP, как говорится. Чего надо?", null,
                ("Что тут у вас?", "what"), ("Как попасть в замок?", "castle"), ("Ничего, иду мимо.", "bye")),
            NpcSetupTool.Line("what", "Артиллерийский расчёт. Таскаем снаряды, чиним пушки. Стрелять пока не велено -- вот и таскаем.", "what2"),
            NpcSetupTool.Line("what2", "Третья пушка опять без колеса. Ребята стучат с утра, а толку...", "more"),
            NpcSetupTool.Line("castle", "Мост ведёт прямо к воротам, только ворота заперты. Решётку опустили и засов изнутри.", "castle2"),
            NpcSetupTool.Line("castle2", "Будет приказ -- откроем по-нашему, по-артиллерийски. А пока туда никого не велено.", "more"),
            NpcSetupTool.Line("more", "Ещё вопросы?", null,
                ("Что тут у вас?", "what"), ("Как попасть в замок?", "castle"), ("Нет, всё.", "bye")),
            NpcSetupTool.Line("bye", "Не путайся под ногами у подносчиков.", ""),
        };
    }

    // ---------------------------------------------------------------- границы, мелочи

    static void BuildBounds(Transform root)
    {
        var b = Group(root, "Bounds");
        float x0 = PlayX0 - 1f, x1 = RiverX0 - 1f, z0 = PlayZ0 - 1f, z1 = PlayZ1 + 1f;
        Wall(b, new Vector3(x0, 0f, 0f), new Vector3(0.3f, 12f, z1 - z0 + 2f));
        Wall(b, new Vector3((x0 + x1) * 0.5f, 0f, z1), new Vector3(x1 - x0 + 2f, 12f, 0.3f));
        Wall(b, new Vector3((x0 + x1) * 0.5f, 0f, z0), new Vector3(x1 - x0 + 2f, 12f, 0.3f));
        // вдоль реки -- с проходом на мост
        float gap0 = BridgeZ - BridgeW * 0.5f, gap1 = BridgeZ + BridgeW * 0.5f;
        Wall(b, new Vector3(x1, 0f, (z0 + gap0) * 0.5f), new Vector3(0.3f, 12f, gap0 - z0));
        Wall(b, new Vector3(x1, 0f, (gap1 + z1) * 0.5f), new Vector3(0.3f, 12f, z1 - gap1));
        // колючая проволока по берегу (видно, почему дальше нельзя)
        Material post = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        Material wire = Mat("Wire", null, new Color(0.22f, 0.2f, 0.18f), 0.4f, 0.5f);
        void Fence(float za, float zb)
        {
            for (float z = za; z < zb; z += 3f)
            {
                Block(b, "WirePost", new Vector3(x1 - 0.3f, 0.6f, z), new Vector3(0.1f, 1.2f, 0.1f), post, false)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, (z * 7f) % 10f - 5f);
                if (z + 3f > zb) break;
                for (int k = 0; k < 3; k++)
                    Block(b, "Wire", new Vector3(x1 - 0.3f, 0.3f + k * 0.35f, z + 1.5f), new Vector3(0.025f, 0.025f, 3f), wire, false);
            }
        }
        Fence(z0 + 1f, gap0 - 0.5f);
        Fence(gap1 + 0.5f, z1 - 1f);
    }

    static void BuildRoadside(Transform root)
    {
        var r = Group(root, "Roadside");
        // телеграфные столбы вдоль дорожки от места появления к лагерю
        var pole = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Poles/pole_wood_a.prefab");
        if (pole != null)
            for (float x = -58f; x < -26f; x += 9f)
            {
                var p = (GameObject)PrefabUtility.InstantiatePrefab(pole, r);
                p.transform.position = new Vector3(x, 0f, 14.5f + (x + 58f) * 0.06f);
            }
        // указатель на развилке к мосту
        Material wood = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        Block(r, "SignPost", new Vector3(-10f, 1f, 6f), new Vector3(0.12f, 2f, 0.12f), wood);
        var board = Block(r, "SignBoard", new Vector3(-9.4f, 1.6f, 5.8f), new Vector3(1.3f, 0.32f, 0.05f), wood, false);
        board.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
        var text = new GameObject("SignText").AddComponent<TextMesh>();
        text.transform.SetParent(board.transform, false);
        text.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        text.transform.localScale = new Vector3(1f / 1.3f, 1f / 0.32f, 1f) * 0.02f;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font;
        text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        text.text = "ЗАМОК →";
        text.anchor = TextAnchor.MiddleCenter;
        text.fontSize = 48;
        text.characterSize = 0.5f;
        text.color = new Color(0.95f, 0.92f, 0.85f);
        // пара воронок от снарядов и обломки
        Material mud = Mat("Mud", "dirt_dark", new Color(0.5f, 0.42f, 0.36f));
        foreach (var p in new[] { new Vector2(-36f, -8f), new Vector2(26f, -32f), new Vector2(-44f, 36f) })
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Block(r, "CraterRim", new Vector3(p.x + Mathf.Cos(a) * 1.6f, 0.08f, p.y + Mathf.Sin(a) * 1.6f), new Vector3(1.5f, 0.25f, 0.8f), mud, false)
                    .transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
            }
        }
        SurfaceTextures.BoxUvAll(r, 1f, wood, mud);
    }

    static void PlacePickups(Transform root)
    {
        var group = Group(root, "LevelPickups");
        var spots = new (string prefab, float x, float z)[]
        {
            ("Pickup_Cigarettes", -20f, 12f), ("Pickup_Cigarettes", -45f, 14f),
            ("Pickup_Monster", -12f, 27f), ("Pickup_Monster", 20f, -15f),
            ("Pickup_Whiskey", -8.5f, 24.2f),
            ("Pickup_Ammo", -2f, 11f), ("Pickup_Ammo", 12f, 30f), ("Pickup_Ammo", -30f, -4f),
        };
        foreach (var s in spots)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(G.PrefabsDir + "/" + s.prefab + ".prefab");
            if (prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            go.transform.position = new Vector3(s.x, 0f, s.z);
        }
    }

    static void SetupLight(Transform root)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(30f, 70f, 0f);         // закат за спиной у игрока: стена замка освещена
        sun.color = new Color(1f, 0.78f, 0.6f);
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.46f, 0.42f, 0.4f);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        RenderSettings.fog = false;
        // своя дымка (RetroColorVolume): общая (6..45 м) прячет замок за рекой -- здесь она дальше и прозрачнее
        var vol = new GameObject("Lvl3 Volume").AddComponent<Volume>();
        vol.transform.SetParent(root, false);
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = Profile();
    }

    const string ProfilePath = "Assets/Game/Settings/Lvl3Profile.asset";

    const string LutPath = PackDir + "LUT/LUT_War_Grit_32.png";

    static Texture2D LutTexture()
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(LutPath);
        if (imp == null) return null;
        if (imp.sRGBTexture || imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed || imp.npotScale != TextureImporterNPOTScale.None)
        {
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(LutPath);
    }

    static VolumeProfile Profile()
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, ProfilePath);
        }
        if (!p.TryGet(out RetroColorVolume fog))
        {
            fog = p.Add<RetroColorVolume>(false);
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, p);
        }
        fog.fogMax.Override(0.6f);
        fog.fogColor.Override(new Color(0.72f, 0.4f, 0.22f));
        fog.fogStart.Override(30f);
        fog.fogEnd.Override(150f);
        fog.skyFog.Override(0.2f);
        EditorUtility.SetDirty(fog);
        // цвет «как на войне»: LUT War Grit из Source_LUTs (пересчитан в 32^3 -- tools/sprites/lvl3_ui.py)
        Texture2D lut = LutTexture();
        if (lut != null)
        {
            if (!p.TryGet(out ColorLookup look))
            {
                look = p.Add<ColorLookup>(false);
                look.name = nameof(ColorLookup);
                look.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(look, p);
            }
            look.texture.Override(lut);
            look.contribution.Override(0.45f);
            EditorUtility.SetDirty(look);
        }
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    // ---------------------------------------------------------------- паки моделей и текстур (Packs/)

    const string PackDir = Dir + "Packs/";
    static readonly Dictionary<string, GameObject> packCache = new Dictionary<string, GameObject>();

    static Texture2D PackTex(string rel) => AssetDatabase.LoadAssetAtPath<Texture2D>(PackDir + rel);

    // Модель из пака (FBX от pack_pieces_to_fbx.py) -> префаб рядом: URP-материалы по именам картинок
    // (материал Walls -> Textures/Walls.png; Chair -> Chair_Texture.png), меш-коллайдеры (solid)
    static GameObject Pack(string rel, bool solid = true)
    {
        string fbx = PackDir + rel + ".fbx", prefabPath = PackDir + rel + (solid ? "" : "_Deco") + ".prefab";
        if (packCache.TryGetValue(prefabPath, out GameObject cached) && cached != null) return cached;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (model == null)
        {
            Debug.LogWarning("[Lvl3] Нет модели " + fbx + " (tools/blender/pack_pieces_to_fbx.py)");
            return null;
        }
        string dir = Path.GetDirectoryName(fbx).Replace('\\', '/');
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = PackMat(dir, mats[i] != null ? mats[i].name : "");
            r.sharedMaterials = mats;
            var mf = r.GetComponent<MeshFilter>();
            if (solid && mf != null && r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        packCache[prefabPath] = prefab;
        return prefab;
    }

    static string Norm(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    static Material PackMat(string dir, string name)
    {
        int dot = name.IndexOf('.');
        if (dot > 0) name = name.Substring(0, dot);                         // RifleAmmoText_240.001
        name = name.Replace(" (Instance)", "");
        string key = Norm(name);
        string texDir = dir + "/Textures";
        Texture2D tex = null;
        if (Directory.Exists(texDir) && key.Length > 0)
        {
            string[] files = Directory.GetFiles(texDir).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToArray();
            string hit = files.FirstOrDefault(f => Norm(Path.GetFileNameWithoutExtension(f)) == key)
                      ?? files.FirstOrDefault(f => Norm(Path.GetFileNameWithoutExtension(f)).StartsWith(key))
                      ?? files.FirstOrDefault(f => key.StartsWith(Norm(Path.GetFileNameWithoutExtension(f))));
            if (hit != null) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(hit);
        }
        G.EnsureFolder(dir + "/Materials");
        Material m = SurfaceTextures.Lit(dir + "/Materials/" + (name.Length > 0 ? name : "Plain") + ".mat", tex, tex != null ? Color.white : new Color(0.6f, 0.58f, 0.55f), 0.12f);
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    // Поставить кусок: низ -- на высоте pos.y, длинная сторона -- вдоль Z (alongZ) или вдоль X
    static GameObject Piece(GameObject prefab, Transform parent, Vector3 pos, float scale, bool alongZ, float yaw = 0f, bool solid = true)
    {
        if (prefab == null) return new GameObject("Missing");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * scale;
        go.transform.localRotation = Quaternion.identity;
        Bounds b = WorldBounds(go);
        bool longX = b.size.x > b.size.z;
        go.transform.localRotation = Quaternion.Euler(0f, yaw + (longX == alongZ ? 90f : 0f), 0f);
        if (!solid) foreach (var col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Поставить мелочь нужной высоты (м) -- масштаб по её размеру
    static GameObject Prop(GameObject prefab, Transform parent, Vector3 pos, float height, float yaw, bool solid = true)
    {
        if (prefab == null) return new GameObject("Missing");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        float h = Mathf.Max(0.01f, WorldBounds(go).size.y);
        go.transform.localScale = Vector3.one * (height / h);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        if (!solid) foreach (var col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        return go;
    }

    // Слои земли -- PS1-текстуры (трава двух оттенков, листва, земля тропинок); порядок -- как у GroundSetupTool
    static void PackGround(TerrainData data)
    {
        int res = data.alphamapResolution;
        float[,,] a = data.GetAlphamaps(0, 0, res, res);
        var layers = new[]
        {
            Layer("Lvl3_TL_Grass", "PS1/Textures/grass.jpg", 3f, Color.white),
            Layer("Lvl3_TL_GrassDry", "PS1/Textures/grass.jpg", 5.3f, new Color(1f, 0.92f, 0.7f)),
            Layer("Lvl3_TL_Leaf", "PS1/Textures/leaf.JPG", 2.5f, Color.white),
            Layer("Lvl3_TL_Dirt", "PS1/Textures/dirt.JPG", 3f, Color.white),
        };
        if (layers.Any(l => l == null)) return;
        data.terrainLayers = layers;
        if (a.GetLength(2) == layers.Length) data.SetAlphamaps(0, 0, a);
    }

    static TerrainLayer Layer(string name, string tex, float tile, Color tint)
    {
        var t = PackTex(tex);
        if (t == null) return null;
        G.EnsureFolder(PackDir + "PS1/Layers");
        string path = PackDir + "PS1/Layers/" + name + ".terrainlayer";
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (l == null)
        {
            l = new TerrainLayer();
            AssetDatabase.CreateAsset(l, path);
        }
        l.diffuseTexture = t;
        l.tileSize = new Vector2(tile, tile);
        l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
        EditorUtility.SetDirty(l);
        return l;
    }

    // ---------------------------------------------------------------- помощники

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool solid = true, bool visible = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        if (!visible) Object.DestroyImmediate(r);
        else r.sharedMaterial = m;
        return go;
    }

    static GameObject Cylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material m, bool solid = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (solid) go.AddComponent<CapsuleCollider>();
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    static void Wall(Transform parent, Vector3 bottomCenter, Vector3 size)
    {
        GameObject prefab = InvisibleWallTool.BuildPrefab();
        var w = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        w.name = "InvisibleWall";
        w.transform.localPosition = bottomCenter + Vector3.down * 0.5f;
        w.transform.localScale = size;
    }

    static Light PointLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    static void Lantern(Transform parent, Vector3 at, float height)
    {
        Material wood = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        Material glass = Mat("LanternGlass", null, new Color(1f, 0.8f, 0.45f));
        glass.EnableKeyword("_EMISSION");
        glass.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.35f) * 2f);
        var g = Group(parent, "Lantern");
        g.localPosition = at;
        Block(g, "Post", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.12f, height, 0.12f), wood);
        Block(g, "Arm", new Vector3(0.3f, height - 0.1f, 0f), new Vector3(0.6f, 0.08f, 0.08f), wood, false);
        Block(g, "Lamp", new Vector3(0.55f, height - 0.38f, 0f), new Vector3(0.22f, 0.3f, 0.22f), glass, false);
        PointLight(g, "LanternLight", new Vector3(0.55f, height - 0.45f, 0f), new Color(1f, 0.72f, 0.4f), 1.6f, 7f);
    }

    // Огонь: частицы (мягкие пятна, складываются в свечение) летят вверх и гаснут
    static void Flames(Transform parent, float radius, float size, float rate)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(FxTex);
        string matPath = MatDir + "Lvl3_Fire.mat";
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);                                       // сложение -- светится
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_BLENDMODE_ADD");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);

        var go = new GameObject("Flames");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.1f, 0.9f), new Color(1f, 0.8f, 0.3f, 0.9f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = radius;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 0.6f), new GradientColorKey(new Color(0.3f, 0.1f, 0.05f), 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = m;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();
    }

    // Материал URP Lit (tex -- имя текстуры SBS или null -- просто цвет)
    // tex -- имя текстуры SBS; на этом уровне вместо многих из них -- текстуры паков (PS1, Sewer, Market)
    static Material Mat(string name, string tex, Color tint, float smooth = 0.08f, float metal = 0f)
    {
        Texture2D t = null;
        if (tex != null && PackFor.TryGetValue(tex, out string packed)) t = PackTex(packed);
        if (tex != null && t == null) t = SurfaceTextures.Get(tex);
        return MatT(name, t, tint, smooth, metal);
    }

    static readonly Dictionary<string, string> PackFor = new Dictionary<string, string>
    {
        { "wood_planks", "PS1/Textures/woodplank.JPG" },
        { "wood_timber", "PS1/Textures/wood.JPG" },
        { "wood_dark", "PS1/Textures/wood.JPG" },
        { "stone_dark", "PS1/Textures/rock.jpg" },
        { "stone_blocks", "PS1/Textures/stonebuild.JPG" },
        { "dirt_dark", "Sewer/Textures/soil_mud.jpg" },
        { "metal_grey", "Sewer/Textures/concrete_dirty.jpg" },
    };

    static Material MatT(string name, Texture2D tex, Color tint, float smooth = 0.08f, float metal = 0f)
    {
        G.EnsureFolder(MatDir.TrimEnd('/'));
        Material m = SurfaceTextures.Lit(MatDir + "Lvl3_" + name + ".mat", tex, tint, smooth);
        m.SetFloat("_Metallic", metal);
        return m;
    }
}
