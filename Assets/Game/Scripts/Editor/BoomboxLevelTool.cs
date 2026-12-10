using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Уровень «Музыкальный центр» (Tools > BeerAndDragon > Boombox Maze Level) -- сцена Lvl2_Boombox, в неё ведёт
// неоновый «Вход» у колонки-бумбокса на Lvl2:
//  - лабиринт по картинке tools/sprites/src/boombox_maze.png (17 x 17 клеток, Maze ниже): клетка Cell м, стены
//    обтянуты тканью динамика, под потолком цветные лампы; пол -- слой Ground;
//  - игрок появляется в тамбуре перед входом (слева на картинке) и смотрит в лабиринт (+Z);
//  - враги «Цензура» (Prefabs/Enemies/Censor -- фурри с картинкой CENSORED, звуки Sounds/Censor) появляются из зон
//    по пути, гоняются по клеткам лабиринта (MazeNav), а не сквозь стены;
//  - патроны, виски, Монстры и сигареты -- в тупиках и по коридорам;
//  - выход (справа внизу на картинке) закрыт дверью (ButtonDoor): открыть можно, только нажав кнопку (MazeButton)
//    в самом дальнем тупике; без кнопки -- «звонок царю» и подсказка. За дверью -- следующая комната (пока пустая).
// Сцена создаётся, если её нет (задача метки boombox пересобирает), открытая сцена не меняется.
public static partial class BoomboxLevelTool
{
    public const string ScenePath = "Assets/Game/Scenes/Lvl2_Boombox.unity";
    public const string SceneName = "Lvl2_Boombox";
    public const string Dir = "Assets/Game/Assets/Lvl2/Boombox/Maze/";
    public const string CensorTex = "Assets/Game/Assets/enemies/Censor/censor.png";
    public const string CensorMat = "Assets/Game/Assets/enemies/Censor/censor.mat";
    public const string CensorPrefabPath = "Assets/Game/Prefabs/Enemies/Censor.prefab";
    public const string SoundDir = "Assets/Game/Assets/Sounds/Censor/";
    public const string RootName = "Boombox Maze";

    public const float Cell = 4f, WallHeight = 4.5f;
    public static readonly Vector3 Origin = new Vector3(-Cell, 0f, 6f);   // клетка (1, 0) -- вход -- в (0, 0, 6)

    // '#' -- стена, '.' -- проход. Строка -- ось +X мира, столбец -- +Z (картинка повёрнута: вход слева -- впереди игрока)
    public static readonly string[] Maze =
    {
        "#################",
        "......#.....#...#",
        "#.#.#.###.#.#.#.#",
        "#.#.#.....#...#.#",
        "#.#.#####.#######",
        "#.#...#...#.....#",
        "#####.#####.###.#",
        "#...#.....#.#...#",
        "#.#.#####.#.#.###",
        "#.#.....#.#.#...#",
        "#.#######.#.###.#",
        "#.#.....#.#.#...#",
        "#.#.###.#.#.#.#.#",
        "#...#.#.#...#.#.#",
        "#####.#.#####.#.#",
        "#.............#..",
        "#################",
    };

    public const int CensorsPerZone = 4;
    public static readonly int[] ZoneSteps = { 6, 10, 15, 19, 24, 30, 36, 42, 48, 56, 63, 70, 76, 80 };   // зоны врагов -- столько клеток от входа
    public const float CensorHealth = 45f * 1.5f;

    static readonly Vector2Int[] Steps = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

    // ---------------------------------------------------------------- сетка

    public static bool Open(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Maze.Length && c.y < Maze[0].Length && Maze[c.x][c.y] != '#';

    public static Vector3 Center(Vector2Int c) => Origin + new Vector3(c.x * Cell, 0f, c.y * Cell);

    static bool OnBorder(Vector2Int c) => c.x == 0 || c.y == 0 || c.x == Maze.Length - 1 || c.y == Maze[0].Length - 1;

    // Вход -- открытая клетка на левом краю картинки, выход -- другая открытая клетка на краю
    public static Vector2Int Entrance
    {
        get
        {
            for (int j = 0; j < Maze.Length; j++) if (Maze[j][0] == '.') return new Vector2Int(j, 0);
            return new Vector2Int(1, 0);
        }
    }

    public static Vector2Int Exit
    {
        get
        {
            Vector2Int e = Entrance;
            for (int j = 0; j < Maze.Length; j++)
                for (int i = 0; i < Maze[0].Length; i++)
                {
                    var c = new Vector2Int(j, i);
                    if (c != e && Open(c) && OnBorder(c)) return c;
                }
            return e;
        }
    }

    // Расстояния в клетках от from до всех достижимых клеток
    public static Dictionary<Vector2Int, int> Distances(Vector2Int from)
    {
        var d = new Dictionary<Vector2Int, int> { [from] = 0 };
        var q = new Queue<Vector2Int>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            foreach (Vector2Int s in Steps)
            {
                Vector2Int n = c + s;
                if (!Open(n) || d.ContainsKey(n)) continue;
                d[n] = d[c] + 1;
                q.Enqueue(n);
            }
        }
        return d;
    }

    public static int OpenNeighbours(Vector2Int c)
    {
        int n = 0;
        foreach (Vector2Int s in Steps) if (Open(c + s)) n++;
        return n;
    }

    // Тупики (кроме входа и выхода), от дальнего к ближнему
    public static List<Vector2Int> DeadEnds()
    {
        Dictionary<Vector2Int, int> d = Distances(Entrance);
        var list = new List<Vector2Int>();
        foreach (Vector2Int c in d.Keys)
            if (OpenNeighbours(c) == 1 && c != Entrance && c != Exit) list.Add(c);
        list.Sort((a, b) => d[b].CompareTo(d[a]));
        return list;
    }

    // Кнопка -- в самом дальнем от входа тупике
    public static Vector2Int ButtonCell => DeadEnds()[0];

    // Куда открыт тупик (единственный сосед-проход)
    public static Vector2Int OpenSide(Vector2Int c)
    {
        foreach (Vector2Int s in Steps) if (Open(c + s)) return s;
        return Vector2Int.zero;
    }

    static Vector3 Dir3(Vector2Int s) => new Vector3(s.x, 0f, s.y);

    // Клетки зон врагов: первая клетка на нужном расстоянии от входа
    public static List<Vector2Int> ZoneCells()
    {
        Dictionary<Vector2Int, int> d = Distances(Entrance);
        var cells = new List<Vector2Int>();
        foreach (int step in ZoneSteps)
            foreach (var kv in Sorted(d))
                if (kv.Value == step && kv.Key != ButtonCell && !cells.Contains(kv.Key)) { cells.Add(kv.Key); break; }
        return cells;
    }

    static List<KeyValuePair<Vector2Int, int>> Sorted(Dictionary<Vector2Int, int> d)
    {
        var l = new List<KeyValuePair<Vector2Int, int>>(d);
        l.Sort((a, b) => a.Key.x != b.Key.x ? a.Key.x.CompareTo(b.Key.x) : a.Key.y.CompareTo(b.Key.y));
        return l;
    }

    // Добыча: по 2 предмета в каждом тупике (кроме кнопки) и по одному в каждой 5-й клетке пути
    public static readonly string[] LootCycle =
        { "Pickup_Ammo", "Pickup_Monster", "Pickup_Cigarettes", "Pickup_Ammo", "Pickup_Whiskey", "Pickup_Monster", "Pickup_Ammo", "Pickup_Cigarettes", "Pickup_Whiskey" };

    public static List<(string prefab, Vector3 pos)> Loot()
    {
        var list = new List<(string, Vector3)>();
        int k = 0;
        Dictionary<Vector2Int, int> d = Distances(Entrance);
        foreach (Vector2Int c in DeadEnds())
        {
            if (c == ButtonCell) continue;
            Vector3 back = -Dir3(OpenSide(c)) * (Cell * 0.22f);
            Vector3 side = Vector3.Cross(Vector3.up, Dir3(OpenSide(c))) * (Cell * 0.18f);
            list.Add((LootCycle[k++ % LootCycle.Length], Center(c) + back + side));
            list.Add((LootCycle[k++ % LootCycle.Length], Center(c) + back - side));
        }
        foreach (var kv in Sorted(d))
        {
            Vector2Int c = kv.Key;
            if (kv.Value < 3 || kv.Value % 5 != 0 || OpenNeighbours(c) == 1 || c == Exit) continue;
            list.Add((LootCycle[k++ % LootCycle.Length], Center(c)));
        }
        return list;
    }

    // ---------------------------------------------------------------- меню и задачи

    [MenuItem("Tools/BeerAndDragon/Boombox Maze Level")]
    public static void Menu()
    {
        bool rebuild = File.Exists(ScenePath) &&
                       EditorUtility.DisplayDialog("Музыкальный центр", "Сцена " + ScenePath + " уже есть. Пересобрать её заново?", "Пересобрать", "Нет");
        Create(rebuild);
    }

    public static void Create(bool rebuild)
    {
        GameObject censor = BuildCensorPrefab();
        if (!File.Exists(ScenePath) || rebuild)
        {
            Scene was = SceneManager.GetActiveScene();
            bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
            if (additive && was.path == ScenePath) additive = false;
            if (additive && SceneManager.GetSceneByPath(ScenePath).isLoaded) EditorSceneManager.CloseScene(SceneManager.GetSceneByPath(ScenePath), true);
            Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(s);
            BuildLevel(censor);
            PlayerToSceneTool.AddPlayer();
            EditorSceneManager.SaveScene(s, ScenePath);
            if (additive)
            {
                if (was.IsValid()) SceneManager.SetActiveScene(was);
                EditorSceneManager.CloseScene(s, true);
            }
            Debug.Log("[BeerAndDragon] Музыкальный центр: " + ScenePath);
        }
        LevelExitTool.AddToBuildSettings(ScenePath);
        LinkLevel2Entrance();
    }

    // Неоновый «Вход» у колонки на Lvl2 (поставлен руками) -- ведёт сюда. Сам куб не трогаем, только куда ведёт.
    public static void LinkLevel2Entrance()
    {
        CorridorTool.EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            SceneEntrance best = null;
            float bestD = 25f;
            Vector3 spot = Level2Tool.BoomboxSpot;
            foreach (GameObject r in s.GetRootGameObjects())
                foreach (SceneEntrance e in r.GetComponentsInChildren<SceneEntrance>(true))
                {
                    if (e.name.Contains("дом")) continue;
                    Vector3 p = e.transform.position;
                    float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(spot.x, spot.z));
                    if (dist < bestD) { bestD = dist; best = e; }
                }
            if (best == null)
            {
                Debug.LogWarning("[BeerAndDragon] На Lvl2 не нашёл «Вход» у колонки -- поставь SceneEntrance с targetScene = " + SceneName);
                return;
            }
            best.targetScene = SceneName;
            EditorUtility.SetDirty(best);
            Debug.Log("[BeerAndDragon] «" + best.name + "» у колонки ведёт в " + SceneName);
        });
    }

    // ---------------------------------------------------------------- враг «Цензура»

    [MenuItem("Tools/BeerAndDragon/Build Censor Enemy")]
    public static GameObject BuildCensorPrefab()
    {
        var imp = AssetImporter.GetAtPath(CensorTex) as TextureImporter;
        if (imp == null)
        {
            Debug.LogError("[BeerAndDragon] Нет картинки цензуры: " + CensorTex);
            return null;
        }
        if (!imp.alphaIsTransparency || imp.filterMode != FilterMode.Point || imp.mipmapEnabled)
        {
            imp.alphaIsTransparency = true;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CensorTex);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(CensorMat);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, CensorMat);
        }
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

        var root = new GameObject("Censor");
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 50f;
        cc.stepOffset = 0.4f;
        cc.skinWidth = 0.05f;

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;

        var health = root.AddComponent<Damageable>();
        health.maxHealth = CensorHealth;
        health.destroyOnDeath = false;

        var e = root.AddComponent<FurryEnemy>();
        e.skins = new[] { m };
        e.sprite = quad.transform;
        e.height = 2f;
        e.speed = 5f;
        e.detectRange = 40f;
        e.nya = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + "censor_attack.mp3");
        e.deathScream = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + "censor_death.mp3");
        e.shout = "CENSORED!";
        e.shoutColor = Color.white;
        e.shoutOutline = Color.black;
        quad.transform.localScale = new Vector3(e.height * tex.width / tex.height, e.height, 1f);
        quad.transform.localPosition = new Vector3(0f, e.height * 0.5f, 0f);

        Directory.CreateDirectory(Path.GetDirectoryName(CensorPrefabPath));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CensorPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    // ---------------------------------------------------------------- сцена

    static Material Mat(string name, Color c, float smooth, Color emission = default)
    {
        Directory.CreateDirectory(Dir);
        string path = Dir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        if (emission != default)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Sbs(string name, string texture, Color tint, float smooth)
    {
        Directory.CreateDirectory(Dir);
        return SurfaceTextures.Lit(Dir + name + ".mat", SurfaceTextures.Get(texture), tint, smooth);
    }

    static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material m, float tile = 2f, bool collide = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        if (!collide) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (tile > 0f) SurfaceTextures.BoxUv(go, tile);
        return go;
    }

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static Light Lamp(Transform parent, Vector3 pos, Color c, float intensity, float range)
    {
        var l = new GameObject("Lamp").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    public static readonly Color[] LampColors =
    {
        new Color(1f, 0.25f, 0.8f), new Color(0.25f, 0.85f, 1f), new Color(1f, 0.8f, 0.3f), new Color(0.55f, 0.4f, 1f),
    };

    // Весь уровень в активной сцене
    public static GameObject BuildLevel(GameObject censor)
    {
        var root = new GameObject(RootName).transform;
        // ретро-офис 70-х: деревянные панели, обои с кругами, рыжий ковёр, тёмный потолок (текстуры -- tools/sprites/office_textures.py)
        Material fabric = Sbs("Maze_WoodWall", "wood_panel", new Color(0.78f, 0.5f, 0.3f), 0.25f);
        Material paper = Tex("Maze_Wallpaper", "wallpaper.png", new Color(0.78f, 0.72f, 0.66f), 0.15f);
        Material floor = Tex("Maze_Carpet", "carpet.png", Color.white, 0.05f);
        Material ceil = Mat("Maze_Ceiling", new Color(0.09f, 0.06f, 0.05f), 0.2f);
        Material trim = Mat("Maze_Trim", new Color(0.85f, 0.38f, 0.1f), 0.5f);

        int rowsN = Maze.Length, colsN = Maze[0].Length;
        float x0 = Origin.x - Cell * 1.5f, x1 = Origin.x + (rowsN + 0.5f) * Cell;
        float z0 = -6f, z1 = Origin.z + (colsN - 0.5f) * Cell;   // до края клетки выхода: дальше -- арена Свинтуса
        GameObject fl = Block(root, "Floor", new Vector3((x0 + x1) * 0.5f, -0.25f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.5f, z1 - z0), floor, 3f);
        CorridorTool.MarkGround(fl);
        Block(root, "Ceiling", new Vector3((x0 + x1) * 0.5f, WallHeight + 0.25f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.5f, z1 - z0), ceil, 3f);

        // стены лабиринта: подряд идущие '#' в строке -- одним блоком; по низу -- чёрный плинтус
        Transform walls = Group(root, "Walls");
        for (int j = 0; j < rowsN; j++)
            for (int i = 0; i < colsN; i++)
            {
                if (Maze[j][i] != '#') continue;
                int i1 = i;
                while (i1 + 1 < colsN && Maze[j][i1 + 1] == '#') i1++;
                Vector3 a = Center(new Vector2Int(j, i)), b = Center(new Vector2Int(j, i1));
                float len = (i1 - i + 1) * Cell;
                Material wm = len <= Cell * 2f && (j * 7 + i * 3) % 3 == 0 ? paper : fabric;   // обои с кругами -- только на коротких стенах, акцентом
                Block(walls, $"Wall_{j}_{i}", new Vector3(a.x, WallHeight * 0.5f, (a.z + b.z) * 0.5f), new Vector3(Cell, WallHeight, len), wm, wm == paper ? 1.6f : 2f);
                Block(walls, "Trim", new Vector3(a.x, 0.15f, (a.z + b.z) * 0.5f), new Vector3(Cell + 0.06f, 0.3f, len + 0.06f), trim, 0f, false);
                i = i1;
            }

        // тамбур перед входом: игрок появляется в (0, 0, 0) и смотрит в лабиринт
        Vector3 ent = Center(Entrance);
        Transform hall = Group(root, "Entry Hall");
        float hallZ0 = -5f, hallZ1 = ent.z - Cell * 0.5f;
        Block(hall, "Wall_L", new Vector3(ent.x - Cell, WallHeight * 0.5f, (hallZ0 + hallZ1) * 0.5f), new Vector3(Cell, WallHeight, hallZ1 - hallZ0), fabric);
        Block(hall, "Wall_R", new Vector3(ent.x + Cell, WallHeight * 0.5f, (hallZ0 + hallZ1) * 0.5f), new Vector3(Cell, WallHeight, hallZ1 - hallZ0), fabric);
        Block(hall, "Wall_Back", new Vector3(ent.x, WallHeight * 0.5f, hallZ0 - 0.5f), new Vector3(Cell * 3f, WallHeight, 1f), fabric);
        Lamp(hall, new Vector3(ent.x, WallHeight - 0.6f, -1f), new Color(1f, 0.85f, 0.6f), 2.5f, 9f);
        Lamp(hall, new Vector3(ent.x, WallHeight - 0.6f, hallZ1 - 0.5f), new Color(1f, 0.6f, 0.25f), 3f, 8f);

        // сетка для врагов
        var nav = root.gameObject.AddComponent<MazeNav>();
        nav.rows = Maze;
        nav.cell = Cell;
        nav.origin = Origin;
        nav.detectCells = 7;

        // зоны «Цензуры»
        Transform zones = Group(root, "Censor Zones");
        int groundMask = 1 << LayerMask.NameToLayer(CorridorTool.GroundLayerName);
        int zi = 0;
        foreach (Vector2Int c in ZoneCells())
        {
            var go = new GameObject("CensorZone_" + (++zi));
            go.transform.SetParent(zones, false);
            go.transform.localPosition = Center(c);
            var z = go.AddComponent<FurrySpawnZone>();
            z.furryPrefab = censor;
            z.count = CensorsPerZone;
            z.radius = 1.5f;
            z.minSpacing = 0.8f;
            z.spawnWhen = FurrySpawnZone.When.PlayerNear;
            z.triggerDistance = Cell * 2.5f;
            z.groundMask = groundMask;
            z.seed = 100 + zi;
        }

        // добыча
        Transform loot = Group(root, "Loot");
        foreach (var (prefabName, pos) in Loot())
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GeneratedAssets.PrefabsDir + "/" + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning("[BeerAndDragon] Нет префаба " + prefabName + " -- сначала Tools > BeerAndDragon > Setup Player");
                continue;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, loot);
            go.transform.position = pos;
        }

        MazeButton button = BuildButton(root);
        ButtonDoor door = BuildDoorAndRoom(root, button, fabric, trim);
        BuildOffice(root, button, door);
        BuildBossArena(root);

        // свет и туман: тёплый полумрак, пыль в воздухе
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.2f, 0.14f, 0.1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.1f, 0.06f, 0.04f);
        RenderSettings.fogDensity = 0.03f;
        RenderSettings.skybox = null;
        return root.gameObject;
    }

    // Кнопка на торцевой стене дальнего тупика, смотрит в коридор; над ней красная лампа
    static MazeButton BuildButton(Transform root)
    {
        Vector2Int c = ButtonCell;
        Vector3 open = Dir3(OpenSide(c));
        Vector3 wallFace = Center(c) - open * (Cell * 0.5f);
        var go = new GameObject("MazeButton");
        go.transform.SetParent(root, false);
        go.transform.localPosition = wallFace + Vector3.up * 1.3f;
        go.transform.localRotation = Quaternion.LookRotation(open, Vector3.up);

        Material plate = Mat("Maze_ButtonPlate", new Color(0.75f, 0.75f, 0.78f), 0.7f);
        Material red = Mat("Maze_ButtonRed", new Color(0.9f, 0.08f, 0.08f), 0.5f, new Color(0.9f, 0.05f, 0.05f) * 1.5f);
        Block(go.transform, "Plate", new Vector3(0f, 0f, 0.05f), new Vector3(0.7f, 0.7f, 0.1f), plate, 0f, false);
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = "Cap";
        Object.DestroyImmediate(cap.GetComponent<Collider>());
        cap.transform.SetParent(go.transform, false);
        cap.transform.localPosition = new Vector3(0f, 0f, 0.16f);
        cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        cap.transform.localScale = new Vector3(0.38f, 0.06f, 0.38f);
        cap.GetComponent<MeshRenderer>().sharedMaterial = red;

        var b = go.AddComponent<MazeButton>();
        b.cap = cap.transform;
        b.lamp = cap.GetComponent<MeshRenderer>();
        b.glow = Lamp(go.transform, new Vector3(0f, 1.2f, 0.8f), new Color(1f, 0.15f, 0.1f), 3f, 7f);
        return b;
    }

    // Дверь в клетке выхода и следующая комната за ней
    static ButtonDoor BuildDoorAndRoom(Transform root, MazeButton button, Material fabric, Material trim)
    {
        Vector2Int ex = Exit;
        Vector2Int inward = OpenSide(ex);                 // в лабиринт
        Vector3 outDir = -Dir3(inward);                   // из лабиринта наружу
        Vector3 c = Center(ex);
        Vector3 doorPos = c - outDir * (Cell * 0.5f - 0.3f);
        Quaternion face = Quaternion.LookRotation(-outDir, Vector3.up);   // лицом к игроку в лабиринте

        Material wood = Sbs("Maze_Door", "wood_dark", new Color(0.55f, 0.4f, 0.32f), 0.2f);
        Material frame = Mat("Maze_DoorFrame", new Color(0.12f, 0.1f, 0.14f), 0.4f);

        var door = new GameObject("ExitDoor").transform;
        door.SetParent(root, false);
        door.localPosition = doorPos;
        door.localRotation = face;
        const float w = 2f, h = 3f;
        float side = (Cell - w) * 0.5f;
        Block(door, "Fill_L", new Vector3(-(w + side) * 0.5f, WallHeight * 0.5f, 0f), new Vector3(side, WallHeight, 0.4f), fabric);
        Block(door, "Fill_R", new Vector3((w + side) * 0.5f, WallHeight * 0.5f, 0f), new Vector3(side, WallHeight, 0.4f), fabric);
        Block(door, "Fill_Top", new Vector3(0f, (h + WallHeight) * 0.5f, 0f), new Vector3(w, WallHeight - h, 0.4f), fabric);
        Block(door, "Frame_L", new Vector3(-w * 0.5f - 0.06f, h * 0.5f, 0f), new Vector3(0.12f, h, 0.5f), frame, 0f, false);
        Block(door, "Frame_R", new Vector3(w * 0.5f + 0.06f, h * 0.5f, 0f), new Vector3(0.12f, h, 0.5f), frame, 0f, false);
        Block(door, "Frame_Top", new Vector3(0f, h + 0.06f, 0f), new Vector3(w + 0.24f, 0.12f, 0.5f), frame, 0f, false);
        var hinge = new GameObject("Hinge").transform;
        hinge.SetParent(door, false);
        hinge.localPosition = new Vector3(-w * 0.5f, 0f, 0f);
        Block(hinge, "Leaf", new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(w, h, 0.12f), wood, 1f, false);
        Block(hinge, "Knob", new Vector3(w - 0.25f, 1.05f, 0.1f), new Vector3(0.1f, 0.1f, 0.1f), trim, 0f, false);
        var blockerGo = new GameObject("Blocker");
        blockerGo.transform.SetParent(door, false);
        var blocker = blockerGo.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, h * 0.5f, 0f);
        blocker.size = new Vector3(w, h, 0.3f);

        var bd = door.gameObject.AddComponent<ButtonDoor>();
        bd.button = button;
        bd.hinge = hinge;
        bd.blocker = blocker;
        bd.openAngle = 100f;                              // от игрока -- внутрь следующей комнаты
        bd.oneSided = true;                               // из арены (после Retry игрок уже за дверью) -- не открывается и не звонит
        bd.lockedSound = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + "call_tsar.mp3");
        // табло справа от двери: красное -- заперто, зелёное -- кнопка нажата (к нему приходит провод)
        Material panelM = Mat("Maze_DoorPanel", new Color(0.2f, 0.2f, 0.22f), 0.5f);
        Material lampM = Mat("Maze_DoorStatus", new Color(1f, 0.12f, 0.08f), 0.4f, new Color(1f, 0.1f, 0.05f) * 2f);
        Vector3 panelPos = new Vector3((w + side) * 0.5f, 1.4f, 0.23f);   // +Z двери -- в лабиринт, к игроку
        Block(door, "Panel", panelPos, new Vector3(0.35f, 0.5f, 0.06f), panelM, 0f, false);
        GameObject status = Block(door, "StatusLamp", panelPos + new Vector3(0f, 0.08f, 0.04f), new Vector3(0.16f, 0.16f, 0.04f), lampM, 0f, false);
        bd.statusLamp = status.GetComponent<MeshRenderer>();
        bd.statusLight = Lamp(door, panelPos + new Vector3(0f, 0.1f, 0.4f), new Color(1f, 0.12f, 0.08f), 1.2f, 3f);
        Lamp(door, new Vector3(0f, h + 0.6f, 0.8f), new Color(1f, 0.85f, 0.5f), 2.5f, 6f);

        return bd;
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
