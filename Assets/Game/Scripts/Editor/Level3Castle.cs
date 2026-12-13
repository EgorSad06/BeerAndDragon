using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using G = GeneratedAssets;

// Lvl3, вторая половина: АК-47 от Астольфо на мосту и коридоры замка.
//  - АК-47: модель tools/blender/ak47_to_fbx.py (Assets/Game/Assets/Lvl3/AK47), звуки tools/audio/ak47_sfx.py; префаб
//    оружия AK47 (Weapon: очередями, 30 в магазине, патроны "rifle"), предмет Item_AK47, коробка Pickup_RifleAmmo
//    (модель Auto_Ammo_240 из пака);
//  - мост: BridgeCallout -- ступил на мост, Астольфо окликает, подбегает, разговор (Npc_Lvl3_AstolfoBridge),
//    экран особого предмета, АК в руки, ворота замка поднимаются;
//  - коридоры (CastleRun): в той же сцене, далеко к востоку от поля (инвентарь не теряется) -- лабиринт по картинке
//    из «3 лвл» (tools/sprites/src/lvl3_castle_maze.png, сетка 21x4 клетки: проход 6 м, стена 2 м, высота 7 м).
//    Путь от входа к выходу разбит на 5 секций (CastleSection): в каждой -- руины, королевские покои с синими
//    обоями и лилиями, готика с колоннами и люстрами (референсы); на переходах -- решётки, поднимаются, когда все
//    скелеты секции перебиты. Скелеты -- в каждой клетке секции (кроме первой), появляются разом, когда игрок зашёл
//    в секцию. По закоулкам -- патроны к АК и дробовику, «Монстр», сигареты, виски. Перед лабиринтом -- каменная
//    прихожая, после -- большой зал с лестницей к запертой двери в башню. Картины с лягушкой-волшебником.
public static partial class Level3Tool
{
    // ---- АК-47 ----
    const string AkDir = Dir + "AK47/";
    const string AkSounds = "Assets/Game/Assets/Sounds/AK47/";
    public const string AkPrefabPath = G.WeaponPrefabsDir + "/AK47.prefab";
    public const string AkItemPath = G.ItemsDir + "/Item_AK47.asset";
    public const string RifleAmmo = "rifle";
    public const string RifleAmmoPickup = "Pickup_RifleAmmo";
    public const string AstolfoBridgeDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Lvl3_AstolfoBridge.asset";
    const float AkLength = 0.8f;

    // ---- коридоры ----
    const string CastleTexDir = Dir + "Castle/";
    const string CastleProfilePath = "Assets/Game/Settings/Lvl3CastleProfile.asset";
    public static readonly Vector3 CastleOrigin = new Vector3(300f, 0f, 40f);     // северо-западный угол лабиринта
    public const float CellP = 6f, CellW = 2f, CastleH = 7f;
    public const int MazeSections = 5;
    // лабиринт: '#' -- стена, '.' -- проход; нечётные строка и столбец -- клетки, чётные -- стены между ними.
    // Вход -- слева во второй строке, выход -- справа в предпоследней
    public static readonly string[] Maze =
    {
        "###########################################",
        "....#.....#...#...#.......#...#...........#",
        "#.###.#.#.#.#.#.#.#.#.#####.#.#.###.#.#####",
        "#.#...#.#...#.#.#...#...#...#...#.#.#.#...#",
        "#.#.###.###.###.#######.#.#######.#.#####.#",
        "#...#...#...#...#.......#.#.......#.#...#.#",
        "#.###.#######.###.#######.#######.#.#.#.#.#",
        "#...#...........#.................#...#....",
        "###########################################",
    };
    public static readonly Vector2Int MazeIn = new Vector2Int(1, 1), MazeOut = new Vector2Int(41, 7);   // клетки (x -- столбец, y -- строка)
    enum Theme { Ruins, Royal, Gothic }
    static readonly Theme[] SectionTheme = { Theme.Ruins, Theme.Royal, Theme.Gothic, Theme.Royal, Theme.Gothic };

    // ---------------------------------------------------------------- АК

    static ItemDefinition AkItem()
    {
        string icon = AkDir + "ak47_icon.png";
        var ti = AssetImporter.GetAtPath(icon) as TextureImporter;
        if (ti != null && (ti.textureType != TextureImporterType.Sprite || !ti.alphaIsTransparency))
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
        }
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AkItemPath);
        bool fresh = item == null;
        if (fresh) item = ScriptableObject.CreateInstance<ItemDefinition>();
        item.displayName = "АК-47";
        item.description = "Подарок Астольфо. ЛКМ -- огонь, ПКМ -- прицел, V -- одиночные / очередь. 30 патронов в магазине, патроны -- коробки «Automatic Ammo».";
        item.kind = ItemDefinition.ItemKind.Weapon;
        item.maxStack = 1;
        item.weaponObjectName = "AK47";
        item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(icon);
        if (fresh) AssetDatabase.CreateAsset(item, AkItemPath);
        else EditorUtility.SetDirty(item);
        return item;
    }

    static GameObject AkPrefab()
    {
        G.EnsureFolder(G.WeaponPrefabsDir);
        var root = new GameObject("AK47");
        Vector3 hip = new Vector3(0.2f, -0.24f, 0.32f);                      // как у дробовика -- справа внизу
        root.transform.localPosition = hip;
        var aim = new GameObject("Aim").transform;                          // его двигает прицеливание (RifleControls)
        aim.SetParent(root.transform, false);
        var kick = new GameObject("Kick").transform;
        kick.SetParent(aim, false);
        float sightTop = 0.06f;
        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(kick, false);
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(AkDir + "ak47.fbx");
        if (fbx != null)
        {
            Material mat = MatT("AK47", AssetDatabase.LoadAssetAtPath<Texture2D>(AkDir + "AK.png"), Color.white, 0.3f);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            model.transform.SetParent(kick, false);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            muzzle.localPosition = FitAk(model.transform, kick);
            sightTop = G.BoundsOf(G.CollectVertices(model.transform, kick)).max.y;
        }
        else
        {
            Debug.LogWarning("[Lvl3] Нет модели " + AkDir + "ak47.fbx (tools/blender/ak47_to_fbx.py)");
            muzzle.localPosition = new Vector3(0f, 0f, AkLength * 0.6f);
        }

        Weapon w = root.AddComponent<Weapon>();
        w.fireMode = Weapon.FireMode.Automatic;
        w.fireKey = KeyCode.Mouse0;                   // ЛКМ -- огонь, ПКМ -- прицел (RifleControls)
        w.roundsPerMinute = 600f;
        w.pelletsPerShot = 1;
        w.damage = 28f;                               // 16 x 1.75: крип (60) -- 3 пули, щитовик (80) -- 3
        w.range = 120f;
        w.hitForce = 2f;
        w.falloffStart = 25f;
        w.falloffEnd = 70f;
        w.minDamageMultiplier = 0.5f;
        w.baseSpreadAngle = 0.6f;
        w.maxSpreadAngle = 4f;
        w.spreadPerShot = 0.45f;
        w.spreadRecoverySpeed = 6f;
        w.recoilKickPitch = 1.1f;
        w.recoilKickYawRange = new Vector2(-0.6f, 0.6f);
        w.recoilTransform = kick;
        w.viewKickBack = 0.04f;
        w.viewKickPitch = 4f;
        w.selfKnockback = 0f;
        w.ammoType = RifleAmmo;
        w.magazineSize = 30;
        w.reserveAmmo = 90;
        w.maxReserveAmmo = 270;
        w.infiniteReserve = false;
        w.reloadTime = 1.1f;                          // под короткий звук магазина (0.85 с)
        w.reloadOneByOne = false;
        w.autoReloadWhenEmpty = true;
        w.muzzlePoint = muzzle;
        w.drawTracers = false;
        w.muzzleFlashLifetime = 0.04f;
        w.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(AkSounds + "ak_fire.wav");
        w.fireVolume = 0.42f;
        w.reloadSound = AssetDatabase.LoadAssetAtPath<AudioClip>(AkSounds + "ak_reload.wav");
        w.reloadSoundWhole = true;                    // магазин -- один звук на всю перезарядку, не на каждый патрон
        w.emptySound = AssetDatabase.LoadAssetAtPath<AudioClip>(AkSounds + "ak_empty.wav");
        w.flipDecalNormal = true;
        w.decalOffset = 0.01f;
        w.decalLifetime = 15f;
        var rc = root.AddComponent<RifleControls>();
        rc.aimKey = KeyCode.Mouse1;
        rc.modeKey = KeyCode.V;
        rc.aimPivot = aim;
        rc.aimOffset = new Vector3(-hip.x, -hip.y - sightTop - 0.012f, -0.1f);   // мушка -- в центр экрана
        // камера, тело игрока, звук, вспышка и дырки от пуль -- как у дробовика (WeaponGift, при выдаче)
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, AkPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // АК стволом вперёд (+Z родителя), рукоять и магазин -- вниз, длиной AkLength; приклад немного за пивотом
    static Vector3 FitAk(Transform model, Transform parent)
    {
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        model.localScale = Vector3.one;
        Transform barrel = ChildNamed(model, "barrel"), grip = ChildNamed(model, "grip") ?? ChildNamed(model, "mag");
        Bounds all = G.BoundsOf(G.CollectVertices(model, parent));
        Vector3 s = all.size;
        int axis = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
        Vector3 dir = Vector3.zero;
        dir[axis] = barrel == null || G.BoundsOf(G.CollectVertices(barrel, parent)).center[axis] >= all.center[axis] ? 1f : -1f;
        Vector3 up = Vector3.zero;
        int upAxis = axis == 1 ? 2 : 1;
        float upSign = 1f;
        if (grip != null)
        {
            Vector3 g = G.BoundsOf(G.CollectVertices(grip, parent)).center - all.center;
            g[axis] = 0f;
            int a = Mathf.Abs(g.x) >= Mathf.Abs(g.y) && Mathf.Abs(g.x) >= Mathf.Abs(g.z) ? 0 : (Mathf.Abs(g.y) >= Mathf.Abs(g.z) ? 1 : 2);
            if (a != axis && Mathf.Abs(g[a]) > 1e-4f) { upAxis = a; upSign = -Mathf.Sign(g[a]); }
        }
        up[upAxis] = upSign;
        model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(dir, up));
        model.localScale = Vector3.one * (AkLength / Mathf.Max(0.0001f, s[axis]));
        Bounds b = G.BoundsOf(G.CollectVertices(model, parent));
        Vector3 shift = new Vector3(-b.center.x, -b.center.y, -(b.min.z + AkLength * 0.38f));
        model.localPosition = shift;
        if (barrel != null)
        {
            Bounds bb = G.BoundsOf(G.CollectVertices(barrel, parent));
            return new Vector3(bb.center.x, bb.center.y, bb.max.z + 0.02f);
        }
        return new Vector3(0f, 0f, b.max.z + shift.z);
    }

    static Transform ChildNamed(Transform root, string part)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && t.name.ToLowerInvariant().Contains(part) && t.GetComponent<MeshFilter>() != null) return t;
        return null;
    }

    // Коробка патронов к АК: модель Auto_Ammo_240, 30 патронов
    static GameObject RifleAmmoPrefab()
    {
        GameObject root = G.PickupBase(RifleAmmoPickup, out Transform visual);
        GameObject box = Pack("Ammo/Auto_Ammo_240", false);
        if (box != null)
        {
            var m = Prop(box, visual, Vector3.zero, 0.42f, 20f, false);
            m.name = "Model";
            Bounds b = WorldBounds(m);
            m.transform.position -= new Vector3(b.center.x, b.center.y - visual.position.y, b.center.z);
        }
        var a = root.AddComponent<AmmoPickup>();
        a.ammoType = RifleAmmo;
        a.amount = 30;
        a.displayName = "патронов к АК";
        a.visual = visual;
        return G.SavePrefab(root, RifleAmmoPickup);
    }

    // ---------------------------------------------------------------- мост: Астольфо и АК

    static void FillAstolfoBridge(Dialogue d)
    {
        d.speaker = "Астольфо";
        var luck = NpcSetupTool.Line("luck", "Колёсико мыши -- и у вас в руках автомат. Удачи, господин рыцарь ~~~", null);
        luck.setFlag = PlanFlag;
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Фух... догнала! Господин рыцарь, чуть не забыла самое главное >_<", "2"),
            NpcSetupTool.Line("2", "Вот, возьмите -- АК-47! В замке полно скелетов, с одним мечом и дробовиком там тяжко ^-^", null,
                ("Откуда у тебя АК?!", "3"), ("Спасибо, Астольфо!", "4")),
            NpcSetupTool.Line("3", "Военная тайна ~~~\n\nПатроны к нему -- коробки «Automatic Ammo», их полно по всему замку.", "luck"),
            NpcSetupTool.Line("4", "Не за что ^-^ Патроны к нему -- коробки «Automatic Ammo», их полно по всему замку.", "luck"),
            luck,
        };
    }

    static void BuildBridgeCallout(Transform root, GameObject ak, ItemDefinition item)
    {
        var go = new GameObject("BridgeCallout");
        go.transform.SetParent(root, false);
        var c = go.AddComponent<BridgeCallout>();
        c.trigger = new Bounds(new Vector3(47f, 2f, BridgeZ), new Vector3(22f, 8f, BridgeW + 2f));
        c.runFrom = new Vector3(BridgeX0 + 2f, 0.5f, BridgeZ);
        var astolfo = GameObject.Find("Npc_Lvl3_Astolfo");
        c.astolfo = astolfo != null ? astolfo.GetComponent<DialogueNpc>() : null;
        c.callout = NpcSetupTool.EnsureDialogue(AstolfoBridgeDialoguePath, FillAstolfoBridge);
        c.weaponPrefab = ak;
        c.revealModel = ak;
        c.item = item;
        var leaf = GameObject.Find("GateLeaf");
        var block = GameObject.Find("GateBlock");
        c.gateLeaf = leaf != null ? leaf.transform : null;
        c.gateBlock = block != null ? block.GetComponent<Collider>() : null;
        c.gateRise = 15f;
    }

    // ---------------------------------------------------------------- лабиринт: сетка

    static bool MazeOpen(Vector2Int b) =>
        b.y >= 0 && b.y < Maze.Length && b.x >= 0 && b.x < Maze[0].Length && Maze[b.y][b.x] == '.';

    static float BlockStart(int i) => (i / 2) * (CellP + CellW) + (i % 2 == 1 ? CellW : 0f);
    static float BlockSize(int i) => i % 2 == 1 ? CellP : CellW;

    // Центр блока сетки на полу (x -- столбец на восток, y -- строка на юг)
    public static Vector3 MazePoint(Vector2Int b) =>
        CastleOrigin + new Vector3(BlockStart(b.x) + BlockSize(b.x) * 0.5f, 0f, -(BlockStart(b.y) + BlockSize(b.y) * 0.5f));

    static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

    static List<Vector2Int> MazeNeighbours(Vector2Int cell)
    {
        var list = new List<Vector2Int>();
        foreach (var d in Dirs)
            if (MazeOpen(cell + d) && MazeOpen(cell + d * 2)) list.Add(cell + d * 2);
        return list;
    }

    // Путь от входа к выходу (поиск в ширину)
    public static List<Vector2Int> MazeSolution()
    {
        var prev = new Dictionary<Vector2Int, Vector2Int> { [MazeIn] = MazeIn };
        var q = new Queue<Vector2Int>();
        q.Enqueue(MazeIn);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            if (c == MazeOut) break;
            foreach (var n in MazeNeighbours(c))
                if (!prev.ContainsKey(n)) { prev[n] = c; q.Enqueue(n); }
        }
        var path = new List<Vector2Int>();
        if (!prev.ContainsKey(MazeOut)) return path;
        for (var c = MazeOut; ; c = prev[c])
        {
            path.Add(c);
            if (c == MazeIn) break;
        }
        path.Reverse();
        return path;
    }

    // Секция каждой клетки: путь поровну на MazeSections кусков, тупики -- к секции клетки, от которой отходят
    public static Dictionary<Vector2Int, int> MazeSectionsOf(List<Vector2Int> path)
    {
        var sec = new Dictionary<Vector2Int, int>();
        var q = new Queue<Vector2Int>();
        for (int i = 0; i < path.Count; i++)
        {
            sec[path[i]] = Mathf.Min(MazeSections - 1, i * MazeSections / path.Count);
            q.Enqueue(path[i]);
        }
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            foreach (var n in MazeNeighbours(c))
                if (!sec.ContainsKey(n)) { sec[n] = sec[c]; q.Enqueue(n); }
        }
        return sec;
    }

    // ---------------------------------------------------------------- коридоры замка

    static void BuildCastleInterior(Transform root)
    {
        List<Vector2Int> path = MazeSolution();
        if (path.Count == 0) { Debug.LogError("[Lvl3] Лабиринт замка: нет пути от входа к выходу"); return; }
        Dictionary<Vector2Int, int> sec = MazeSectionsOf(path);
        BusyWalls.Clear();
        TorchWalls.Clear();

        var castle = Group(root, "CastleInterior");
        var geo = Group(castle, "Geometry");                        // по нему строится карта путей скелетов
        var dress = Group(castle, "Dressing");
        var gatesRoot = Group(castle, "Gates");
        var sectionsRoot = Group(castle, "Sections");

        // материалы по оформлению: стены (низ, верх), пол, потолок
        Texture2D royalTex = CastleTex("wall_royal.png");
        var wallLow = new Dictionary<Theme, Material>
        {
            [Theme.Ruins] = MatT("CastleMoss", CastleTex("castle_stone_moss.png"), new Color(0.8f, 0.82f, 0.76f)),
            [Theme.Royal] = Mat("CastleWainscot", "wood_panel", new Color(0.55f, 0.38f, 0.26f)),
            [Theme.Gothic] = MatT("CastleGothic", CastleTex("castle_stone.png"), new Color(0.95f, 0.93f, 0.9f)),
        };
        var wallHigh = new Dictionary<Theme, Material>
        {
            [Theme.Ruins] = wallLow[Theme.Ruins],
            [Theme.Royal] = MatT("CastleRoyal", royalTex, Color.white),
            [Theme.Gothic] = wallLow[Theme.Gothic],
        };
        Material royalTorn = MatT("CastleRoyalTorn", CastleTex("wall_royal_torn.png"), Color.white);   // ободрано скелетами
        var floor = new Dictionary<Theme, Material>
        {
            [Theme.Ruins] = MatT("CastleFloorStone", PackTex("PS1/Textures/stone.JPG"), new Color(0.6f, 0.62f, 0.55f)),
            [Theme.Royal] = Mat("CastleFloorWood", "wood_planks", new Color(0.62f, 0.45f, 0.32f)),
            [Theme.Gothic] = Mat("CastleFloorMarble", "marble", new Color(0.78f, 0.76f, 0.72f), 0.3f),
        };
        var ceil = new Dictionary<Theme, Material>
        {
            [Theme.Ruins] = MatT("CastleCeilRock", PackTex("PS1/Textures/rock.jpg"), new Color(0.45f, 0.45f, 0.42f)),
            [Theme.Royal] = Mat("CastleCeilWood", "wood_dark", new Color(0.4f, 0.3f, 0.24f)),
            [Theme.Gothic] = Mat("CastleCeilStone", "stone_dark", new Color(0.55f, 0.53f, 0.5f)),
        };
        Material beam = Mat("CastleBeam", "wood_timber", new Color(0.42f, 0.3f, 0.22f));
        Material gold = Mat("CastleGold", null, new Color(0.85f, 0.66f, 0.25f), 0.55f, 0.8f);

        int rows = Maze.Length, cols = Maze[0].Length;
        Theme ThemeAt(Vector2Int b)
        {
            int best = int.MaxValue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (sec.TryGetValue(b + new Vector2Int(dx, dy), out int s)) best = Mathf.Min(best, s);
            if (best == int.MaxValue)
                foreach (var kv in sec) if ((kv.Key - b).sqrMagnitude <= 8) best = Mathf.Min(best, kv.Value);
            return SectionTheme[best == int.MaxValue ? 0 : best];
        }

        // стены, пол, потолок -- по блокам сетки
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var b = new Vector2Int(x, y);
                Vector3 c = MazePoint(b);
                var size = new Vector3(BlockSize(x), 0f, BlockSize(y));
                Theme t = ThemeAt(b);
                if (!MazeOpen(b))
                {
                    const float low = 1.3f;
                    if (t == Theme.Royal)
                    {
                        Block(geo, "Wall", c + Vector3.up * (low * 0.5f), new Vector3(size.x, low, size.z), wallLow[t]);
                        Block(geo, "Wall", c + Vector3.up * ((low + CastleH + 0.5f) * 0.5f), new Vector3(size.x, CastleH + 0.5f - low, size.z), Hash(b, 77) % 3 == 0 ? royalTorn : wallHigh[t]);
                        Block(dress, "Trim", c + Vector3.up * low, new Vector3(size.x + 0.08f, 0.1f, size.z + 0.08f), gold, false);
                    }
                    else Block(geo, "Wall", c + Vector3.up * ((CastleH + 0.5f) * 0.5f), new Vector3(size.x, CastleH + 0.5f, size.z), wallLow[t]);
                    if (t == Theme.Gothic && x % 2 == 0 && y % 2 == 0)
                    {
                        if (Hash(b, 78) % 4 == 0) BrokenColumn(dress, c, gold, wallLow[t], Hash(b, 79));   // обломана
                        else Column(dress, c, gold, wallLow[t]);
                    }
                    continue;
                }
                Block(geo, "Floor", c + Vector3.down * 0.25f, new Vector3(size.x, 0.5f, size.z), floor[t]);
                Block(geo, "Ceiling", c + Vector3.up * (CastleH + 0.25f), new Vector3(size.x, 0.5f, size.z), ceil[t]);
            }

        // своды: в королевских -- балки, в готике -- диагональные нервюры, в руинах -- ничего
        foreach (var kv in sec)
        {
            Theme t = SectionTheme[kv.Value];
            Vector3 c = MazePoint(kv.Key) + Vector3.up * (CastleH - 0.2f);
            if (t == Theme.Royal)
                foreach (float dz in new[] { -2f, 2f })
                    Block(dress, "Beam", c + new Vector3(0f, 0f, dz), new Vector3(CellP + CellW, 0.4f, 0.35f), beam, false);
            else if (t == Theme.Gothic)
                foreach (float yaw in new[] { 45f, -45f })
                {
                    var rib = Block(dress, "Rib", c, new Vector3(CellP * 1.41f, 0.3f, 0.3f), wallLow[t], false);
                    rib.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
        }

        BuildCastleEnds(castle, geo, dress, floor, wallLow, ceil, gold);
        DressCastle(dress, sec, path);
        var gatesBySection = BuildCastleGates(gatesRoot, sec);
        var sections = BuildCastleSections(sectionsRoot, castle, sec, path, gatesBySection);
        DressRuins(geo, dress, sec, path);
        PlaceCastlePickups(castle, sec, path);

        // карта путей скелетов -- при запуске, по коллайдерам Geometry
        var nav = geo.gameObject.AddComponent<NavMeshSurface>();
        nav.collectObjects = CollectObjects.Children;
        nav.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

        var run = castle.gameObject.AddComponent<CastleRun>();
        run.nav = nav;
        run.door = new Bounds(new Vector3(WallX + 5.5f, 3f, BridgeZ), new Vector3(4f, 8f, 10f));
        run.start = HallStart + Vector3.up * 1.1f;
        run.startYaw = 90f;
        Vector3 mazeSize = new Vector3(BlockStart(cols), CastleH, BlockStart(rows));
        run.inside = new Bounds(CastleOrigin + new Vector3(mazeSize.x * 0.5f + 6f, 6f, -mazeSize.z * 0.5f), new Vector3(mazeSize.x + 60f, 30f, mazeSize.z + 30f));
        run.sections = sections;
        run.endDoor = new Bounds(EndDoor + Vector3.up * 1.5f, new Vector3(3f, 4f, 5f));
        CastleVolume(castle, run.inside);

        SurfaceTextures.BoxUvAll(geo, 2.5f, wallLow[Theme.Ruins], wallLow[Theme.Gothic], floor[Theme.Ruins], floor[Theme.Gothic], ceil[Theme.Ruins], ceil[Theme.Gothic]);
        SurfaceTextures.BoxUvAll(geo, 1.6f, wallLow[Theme.Royal], floor[Theme.Royal], ceil[Theme.Royal]);
        SurfaceTextures.BoxUvAll(geo, 2.4f, wallHigh[Theme.Royal], royalTorn);
        SurfaceTextures.BoxUvAll(dress, 1f, beam, gold, wallLow[Theme.Gothic]);
        foreach (var r in geo.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
        Debug.Log($"[Lvl3] Замок: путь {path.Count} клеток, клеток всего {sec.Count}, секций {sections.Count}, " +
                  $"скелетов {sections.Sum(s => s.zones.Sum(z => z.creeps + z.shields + z.archers))}");
    }

    static Texture2D CastleTex(string file) => SurfaceTextures.Load(CastleTexDir + file);

    // Колонна на стыке стен (готика): круглый ствол чуть шире стыка, база и капитель
    static void Column(Transform parent, Vector3 at, Material gold, Material stone)
    {
        var g = Group(parent, "Column");
        g.localPosition = at;
        Cylinder(g, "Shaft", new Vector3(0f, CastleH * 0.5f, 0f), new Vector3(2.3f, CastleH * 0.5f, 2.3f), stone, false);
        Block(g, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(2.7f, 0.5f, 2.7f), stone, false);
        Block(g, "Capital", new Vector3(0f, CastleH - 0.35f, 0f), new Vector3(2.8f, 0.5f, 2.8f), stone, false);
        Block(g, "Ring", new Vector3(0f, 1.4f, 0f), new Vector3(2.45f, 0.12f, 2.45f), gold, false);
    }

    // ---- прихожая и большой зал ----
    static readonly Vector3 HallStart = new Vector3(291f, 0f, 34.5f);              // прихожая -- к западу от входа
    static Vector3 EndDoor => new Vector3(CastleOrigin.x + 170f + 23f, 3f, MazePoint(MazeOut).z);   // у восточной стены зала, на площадке

    static void BuildCastleEnds(Transform castle, Transform geo, Transform dress, Dictionary<Theme, Material> floor,
                                Dictionary<Theme, Material> wall, Dictionary<Theme, Material> ceil, Material gold)
    {
        // прихожая (руины со мхом): 12 x 11 (z 29..40 -- не выходит за северный край лабиринта), вход -- на востоке
        const float zc = 34.5f, half = 5.5f, ah = CastleH + 1.5f;
        var a = Group(geo, "Antechamber");
        Material moss = wall[Theme.Ruins];
        Block(a, "Floor", new Vector3(293.5f, -0.25f, zc), new Vector3(13f, 0.5f, half * 2f + 1f), floor[Theme.Ruins]);
        Block(a, "Ceiling", new Vector3(293.5f, ah + 0.25f, zc), new Vector3(13f, 0.5f, half * 2f + 1f), ceil[Theme.Ruins]);
        Block(a, "WallN", new Vector3(294f, ah * 0.5f, zc + half + 0.5f), new Vector3(14f, ah, 1f), moss);
        Block(a, "WallS", new Vector3(294f, ah * 0.5f, zc - half - 0.5f), new Vector3(14f, ah, 1f), moss);
        Block(a, "WallW", new Vector3(287.5f, ah * 0.5f, zc), new Vector3(1f, ah, half * 2f + 2f), moss);
        // над стеной лабиринта -- до потолка прихожей
        Block(a, "WallE_Top", new Vector3(301f, CastleH + 0.75f, zc), new Vector3(2f, 1.5f, half * 2f + 2f), moss);
        // винтовая лестница в стене (как на референсе) -- завалена камнями
        var stair = Group(dress, "RuinedStair");
        stair.localPosition = new Vector3(288f, 0f, zc + 3.6f);
        for (int i = 0; i < 7; i++)
            Block(stair, "Step", new Vector3(0.6f + i * 0.55f, 0.18f + i * 0.36f, 0f), new Vector3(0.6f, 0.36f, 2.2f), moss, false);
        Block(stair, "Arch", new Vector3(2.4f, 5.2f, 0f), new Vector3(5.5f, 0.9f, 2.6f), moss, false);
        Block(a, "Rubble", new Vector3(292.6f, 1.4f, zc + 3.6f), new Vector3(1.6f, 2.8f, 2.4f), moss);
        Block(a, "Rubble", new Vector3(289.5f, 0.4f, zc - 4f), new Vector3(2.2f, 0.8f, 1.6f), moss);

        // большой зал (готика): 24 x 24, потолок 12 м, лестница к двери в башню
        Vector3 hc = new Vector3(CastleOrigin.x + 170f + 12f, 0f, MazePoint(MazeOut).z);
        const float hh = 12f;
        var h = Group(geo, "GrandHall");
        Material stone = wall[Theme.Gothic];
        Block(h, "Floor", hc + new Vector3(0f, -0.25f, 0f), new Vector3(24f, 0.5f, 24f), floor[Theme.Gothic]);
        Block(h, "Ceiling", hc + new Vector3(0f, hh + 0.25f, 0f), new Vector3(24f, 0.5f, 24f), ceil[Theme.Gothic]);
        Block(h, "WallN", hc + new Vector3(0f, hh * 0.5f, 12.5f), new Vector3(26f, hh, 1f), stone);
        Block(h, "WallS", hc + new Vector3(0f, hh * 0.5f, -12.5f), new Vector3(26f, hh, 1f), stone);
        Block(h, "WallE", hc + new Vector3(12.5f, hh * 0.5f, 0f), new Vector3(1f, hh, 26f), stone);
        Block(h, "WallW_N", hc + new Vector3(-12.5f, hh * 0.5f, 7.75f), new Vector3(1f, hh, 9.5f), stone);
        Block(h, "WallW_S", hc + new Vector3(-12.5f, hh * 0.5f, -7.75f), new Vector3(1f, hh, 9.5f), stone);
        Block(h, "WallW_Top", hc + new Vector3(-12.5f, (hh + CastleH) * 0.5f, 0f), new Vector3(1f, hh - CastleH, 6f), stone);
        // лестница: 8 ступеней вверх к площадке у восточной стены (ходит игрок по невидимому пандусу)
        var steps = Group(dress, "GrandStair");
        steps.localPosition = hc;
        for (int i = 0; i < 8; i++)
            Block(steps, "Step", new Vector3(1f + i * 1f, 0.1875f + i * 0.375f, 0f), new Vector3(1f, 0.375f, 8f), stone, false);
        Block(h, "Landing", hc + new Vector3(10.25f, 1.5f, 0f), new Vector3(3.5f, 3f, 12f), stone);
        var ramp = Block(h, "StairRamp", hc + new Vector3(4.5f, 1.5f, 0f), new Vector3(8.6f, 0.2f, 8f), null, true, visible: false);
        ramp.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(3f, 8f) * Mathf.Rad2Deg);
        // перила лестницы и колонны зала
        foreach (float side in new[] { -1f, 1f })
        {
            var rail = Block(h, "Balustrade", hc + new Vector3(4.5f, 2.1f, side * 4.2f), new Vector3(8.6f, 1.1f, 0.4f), stone);
            rail.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(3f, 8f) * Mathf.Rad2Deg);
            for (int i = 0; i < 3; i++) Column(dress, hc + new Vector3(-8f + i * 6f, 0f, side * 9f), gold, stone);
        }
        // дверь в башню: створки на площадке
        Material doorWood = Mat("CastleDoor", "wood_dark", new Color(0.45f, 0.3f, 0.2f));
        Block(dress, "TowerDoor", EndDoor + new Vector3(0.85f, 2.6f, 0f), new Vector3(0.3f, 5.2f, 3.6f), doorWood, false);
        Block(dress, "TowerDoorFrame", EndDoor + new Vector3(0.8f, 5.4f, 0f), new Vector3(0.5f, 0.5f, 4.4f), gold, false);
        foreach (float dz in new[] { -0.6f, 0.6f })
            Block(dress, "DoorRing", EndDoor + new Vector3(0.65f, 2.3f, dz), new Vector3(0.1f, 0.35f, 0.35f), gold, false);
    }

    // ---- убранство: дорожка, факелы, люстры, картины, знамёна ----
    static void DressCastle(Transform dress, Dictionary<Vector2Int, int> sec, List<Vector2Int> path)
    {
        // красная дорожка по пути: от прихожей через лабиринт в зал и по лестнице
        Material carpet = CarpetMaterial();
        var rug = Group(dress, "Carpet");
        var pts = new List<Vector3> { new Vector3(HallStart.x, 0f, MazePoint(MazeIn).z) };
        pts.AddRange(path.Select(MazePoint));
        pts.Add(new Vector3(CastleOrigin.x + 170f + 2f, 0f, MazePoint(MazeOut).z));
        pts.Add(new Vector3(CastleOrigin.x + 170f + 12.5f, 0f, MazePoint(MazeOut).z));
        for (int i = 0; i + 1 < pts.Count; i++) CarpetStrip(rug, pts[i], pts[i + 1], carpet, i);

        // факел в каждой клетке -- на стене (через одну клетку -- на противоположной)
        var torches = Group(dress, "Torches");
        Material iron = Mat("CastleIron", null, new Color(0.16f, 0.15f, 0.14f), 0.4f, 0.7f);
        int k = 0;
        foreach (var cell in sec.Keys.OrderBy(c => c.y).ThenBy(c => c.x))
        {
            k++;
            var walls = Dirs.Where(d => !MazeOpen(cell + d)).ToList();
            if (walls.Count == 0) continue;
            Vector2Int d = walls[k % walls.Count];
            Vector3 n = new Vector3(d.x, 0f, -d.y);                               // к стене
            Torch(torches, MazePoint(cell) + n * (CellP * 0.5f - 0.18f) + Vector3.up * 3.3f, -n, iron);
            TorchWalls.Add((cell, d));                                            // рычаг -- на другую стену
        }
        Torch(torches, new Vector3(288.2f, 3.3f, 31.5f), Vector3.right, iron);
        Torch(torches, new Vector3(288.2f, 3.3f, 36f), Vector3.right, iron);

        // люстры: в готике -- на развилках, в зале -- две большие
        var lamps = Group(dress, "Chandeliers");
        foreach (var kv in sec)
            if (SectionTheme[kv.Value] == Theme.Gothic && MazeNeighbours(kv.Key).Count >= 3)
                Chandelier(lamps, MazePoint(kv.Key) + Vector3.up * CastleH, 0.9f, 3f, iron);
        Vector3 hall = new Vector3(CastleOrigin.x + 182f, 12f, MazePoint(MazeOut).z);
        Chandelier(lamps, hall + new Vector3(-5f, 0f, 0f), 1.8f, 5f, iron);
        Chandelier(lamps, hall + new Vector3(4f, 0f, 0f), 1.8f, 5f, iron);

        // картины с лягушкой-волшебником -- в тупиках королевских покоев и над площадкой в зале; знамёна -- в покоях
        var art = Group(dress, "Paintings");
        Material frog = MatT("FrogWizard", CastleTex("frog_wizard.png"), Color.white, 0.2f);
        Material banner = G.CutoutMaterial("M_Lvl3_BannerBlue", CastleTex("banner_blue.png"), Color.white);
        Material frame = Mat("CastleFrame", null, new Color(0.7f, 0.5f, 0.18f), 0.5f, 0.8f);
        int painted = 0, flags = 0;
        foreach (var kv in sec.OrderBy(kv => kv.Key.x))
        {
            Theme t = SectionTheme[kv.Value];
            var walls = Dirs.Where(d => !MazeOpen(kv.Key + d) && !TorchWalls.Contains((kv.Key, d))).ToList();   // не на стену с факелом
            if (walls.Count == 0) continue;
            Vector3 c = MazePoint(kv.Key);
            bool deadEnd = MazeNeighbours(kv.Key).Count == 1 && kv.Key != MazeIn;
            if ((deadEnd && t != Theme.Ruins) || (t != Theme.Ruins && Hash(kv.Key, 90) % 3 == 0))
            {
                Vector2Int d = walls[walls.Count - 1];
                Vector3 n = new Vector3(d.x, 0f, -d.y);
                Painting(art, c + n * (CellP * 0.5f - 0.06f) + Vector3.up * 3.4f, -n, 2.2f, frog, frame);
                if (Hash(kv.Key, 91) % 3 == 0)                                  // перекосило
                    art.GetChild(art.childCount - 1).rotation *= Quaternion.Euler(0f, 0f, Hash(kv.Key, 92) % 2 == 0 ? 9f : -12f);
                BusyWalls.Add((kv.Key, d));
                painted++;
            }
            else if (t == Theme.Royal && (kv.Key.x + kv.Key.y) % 4 == 0)
            {
                Vector2Int d = walls[0];
                Vector3 n = new Vector3(d.x, 0f, -d.y);
                Banner(art, c + n * (CellP * 0.5f - 0.04f) + Vector3.up * 4.1f, -n, banner);
                BusyWalls.Add((kv.Key, d));
                flags++;
            }
        }
        Painting(art, EndDoor + new Vector3(0.95f, 3.6f, 4.2f), Vector3.left, 3.2f, frog, frame);
        Painting(art, EndDoor + new Vector3(0.95f, 3.6f, -4.2f), Vector3.left, 3.2f, frog, frame);
        // подсвечники у лестницы
        GameObject candle = Pack("Gothic/CandleStick", false);
        foreach (float side in new[] { -1f, 1f })
            if (candle != null) Prop(candle, dress, EndDoor + new Vector3(-1.5f, 0f, side * 3f), 1.6f, 0f, false);
    }

    static Material CarpetMaterial()
    {
        Material m = MatT("CastleCarpet", CastleTex("carpet_red.png"), Color.white, 0.05f);
        m.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
        return m;
    }

    // Полоса дорожки от a до b (ширина 2.4 м, узор повторяется каждые 4.8 м) -- плоский меш с UV вдоль
    static void CarpetStrip(Transform parent, Vector3 a, Vector3 b, Material m, int i)
    {
        Vector3 d = b - a;
        d.y = 0f;
        float len = d.magnitude + 2.4f;
        var go = new GameObject("Carpet");
        go.transform.SetParent(parent, false);
        go.transform.position = (a + b) * 0.5f + Vector3.up * (0.02f + (i % 2) * 0.004f);
        go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        float w = 1.2f, v = len / 4.8f;
        var mesh = new Mesh { name = "CarpetStrip" };
        mesh.vertices = new[] { new Vector3(-w, 0f, -len * 0.5f), new Vector3(w, 0f, -len * 0.5f), new Vector3(-w, 0f, len * 0.5f), new Vector3(w, 0f, len * 0.5f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, v), new Vector2(1f, v) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string meshPath = MatDir + "Lvl3_CarpetStrip_" + Mathf.RoundToInt(len * 10f) + ".asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (saved == null) { AssetDatabase.CreateAsset(mesh, meshPath); saved = mesh; }
        go.AddComponent<MeshFilter>().sharedMesh = saved;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // Факел на стене: кронштейн, чаша, огонь, мерцающий свет; out -- от стены в коридор
    static void Torch(Transform parent, Vector3 at, Vector3 outward, Material iron)
    {
        var g = Group(parent, "Torch");
        g.position = at;
        g.rotation = Quaternion.LookRotation(outward, Vector3.up);
        Block(g, "Plate", new Vector3(0f, -0.2f, 0.03f), new Vector3(0.22f, 0.5f, 0.06f), iron, false);
        var arm = Block(g, "Arm", new Vector3(0f, -0.05f, 0.22f), new Vector3(0.07f, 0.07f, 0.45f), iron, false);
        arm.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
        Cylinder(g, "Cup", new Vector3(0f, 0.12f, 0.42f), new Vector3(0.22f, 0.08f, 0.22f), iron, false);
        var fire = Group(g, "Fire");
        fire.localPosition = new Vector3(0f, 0.12f, 0.42f);
        fire.rotation = Quaternion.identity;
        Flames(fire, 0.06f, 0.32f, 16f);
        var l = PointLight(g, "TorchLight", new Vector3(0f, 0.5f, 0.7f), new Color(1f, 0.62f, 0.32f), 3f, 11f);
        var f = l.gameObject.AddComponent<CampfireFlicker>();
        f.baseIntensity = 3f;
        f.amount = 0.25f;
        f.speed = 6f;
    }

    // Люстра: цепь с потолка, кованое кольцо, свечи, тёплый свет
    static void Chandelier(Transform parent, Vector3 ceiling, float radius, float drop, Material iron)
    {
        Material flame = Mat("CandleFlame", null, new Color(1f, 0.8f, 0.45f));
        flame.EnableKeyword("_EMISSION");
        flame.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.35f) * 3f);
        Material wax = Mat("CandleWax", null, new Color(0.95f, 0.9f, 0.8f));
        var g = Group(parent, "Chandelier");
        g.position = ceiling + Vector3.down * drop;
        Block(g, "Chain", new Vector3(0f, drop * 0.5f, 0f), new Vector3(0.06f, drop, 0.06f), iron, false);
        Cylinder(g, "Ring", Vector3.zero, new Vector3(radius * 2f, 0.05f, radius * 2f), iron, false);
        Cylinder(g, "Hub", new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.3f), iron, false);
        int n = Mathf.RoundToInt(radius * 8f);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Cylinder(g, "Candle", p + Vector3.up * 0.15f, new Vector3(0.08f, 0.15f, 0.08f), wax, false);
            Block(g, "Flame", p + Vector3.up * 0.36f, new Vector3(0.05f, 0.1f, 0.05f), flame, false);
        }
        var l = PointLight(g, "ChandelierLight", new Vector3(0f, -0.3f, 0f), new Color(1f, 0.75f, 0.45f), 3.5f, radius * 9f);
        var f = l.gameObject.AddComponent<CampfireFlicker>();
        f.baseIntensity = 3.5f;
        f.amount = 0.08f;
        f.speed = 3f;
    }

    // Картина в золочёной раме: лицом в facing, высотой height
    static void Painting(Transform parent, Vector3 at, Vector3 facing, float height, Material picture, Material frame)
    {
        float w = height * 0.72f;
        var g = Group(parent, "Painting");
        g.position = at;
        g.rotation = Quaternion.LookRotation(facing, Vector3.up);
        Block(g, "Frame", Vector3.zero, new Vector3(w + 0.3f, height + 0.3f, 0.08f), frame, false);
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Canvas";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(g, false);
        q.transform.localPosition = new Vector3(0f, 0f, 0.045f);
        q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);            // лицо квада -- в -Z, повернуть к коридору
        q.transform.localScale = new Vector3(w, height, 1f);
        q.GetComponent<MeshRenderer>().sharedMaterial = picture;
    }

    static void Banner(Transform parent, Vector3 at, Vector3 facing, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Banner";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.position = at;
        q.transform.rotation = Quaternion.LookRotation(-facing, Vector3.up);
        q.transform.localScale = new Vector3(1.4f, 2.8f, 1f);
        q.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    // ---- решётки между секциями ----
    static Dictionary<int, List<Transform>> BuildCastleGates(Transform parent, Dictionary<Vector2Int, int> sec)
    {
        var bySection = new Dictionary<int, List<Transform>>();
        Material iron = Mat("CastlePortcullis", null, new Color(0.2f, 0.19f, 0.18f), 0.45f, 0.8f);
        void Add(int s, Transform g)
        {
            if (!bySection.TryGetValue(s, out var list)) bySection[s] = list = new List<Transform>();
            list.Add(g);
        }
        var done = new HashSet<Vector2Int>();
        foreach (var kv in sec)
            foreach (var n in MazeNeighbours(kv.Key))
            {
                int a = kv.Value, b = sec[n];
                Vector2Int mid = (kv.Key + n) / 2;
                if (a == b || !done.Add(mid)) continue;
                bool acrossX = mid.y % 2 == 0;                                    // проём в горизонтальной стене -- решётка вдоль X
                Add(Mathf.Min(a, b), Portcullis(parent, MazePoint(mid), acrossX, iron));
            }
        // выход из лабиринта в зал -- решётка последней секции
        Add(MazeSections - 1, Portcullis(parent, MazePoint(MazeOut + Vector2Int.right), false, iron));
        return bySection;
    }

    static Transform Portcullis(Transform parent, Vector3 at, bool alongX, Material iron)
    {
        var g = Group(parent, "Portcullis");
        g.position = at;
        g.rotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
        float w = CellP;
        for (float x = -w * 0.5f + 0.25f; x < w * 0.5f; x += 0.5f)
            Block(g, "Bar", new Vector3(x, CastleH * 0.5f, 0f), new Vector3(0.12f, CastleH, 0.12f), iron, false);
        for (float y = 0.9f; y < CastleH; y += 1.3f)
            Block(g, "Cross", new Vector3(0f, y, 0f), new Vector3(w, 0.1f, 0.16f), iron, false);
        var box = g.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, CastleH * 0.5f, 0f);
        box.size = new Vector3(w, CastleH, 0.4f);
        return g;
    }

    // ---- секции: зоны скелетов в клетках, рычаг с проводом к решётке, сохранение у двери ----
    const string CastleSoundDir = "Assets/Game/Assets/Sounds/Castle/";
    static readonly Vector3 WireOffset = new Vector3(1.9f, 0.05f, 1.9f);            // провод -- сбоку от дорожки, в 1.1 м от стен +X / +Z

    static List<CastleSection> BuildCastleSections(Transform parent, Transform castle, Dictionary<Vector2Int, int> sec, List<Vector2Int> path,
                                                   Dictionary<int, List<Transform>> gates)
    {
        var creep = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/SkeletonCreep.prefab");
        var shield = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/SkeletonShield.prefab");
        var archer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/SkeletonArcher.prefab");
        Material wireOff = G.Material("M_Lvl3_WireOff", G.Unlit, new Color(1f, 0.9f, 0.08f), null);
        Material wireOn = G.Material("M_Lvl3_WireOn", G.Unlit, new Color(0.25f, 1f, 0.35f), null);
        Material lampOff = G.Material("M_Lvl3_LampRed", G.Unlit, new Color(1f, 0.12f, 0.08f), null);
        Material iron = Mat("CastleIron", null, new Color(0.16f, 0.15f, 0.14f), 0.4f, 0.7f);
        Material knob = G.Material("M_Lvl3_LeverKnob", G.Lit, new Color(0.85f, 0.1f, 0.08f), null, 0f, 0.5f);
        var leverSound = AssetDatabase.LoadAssetAtPath<AudioClip>(CastleSoundDir + "lever_pull.wav");
        var gateSound = AssetDatabase.LoadAssetAtPath<AudioClip>(CastleSoundDir + "gate_chain.wav");
        var wiresRoot = Group(castle, "Wires");
        var list = new List<CastleSection>();
        for (int s = 0; s < MazeSections; s++)
        {
            int first = path.FindIndex(c => sec[c] == s), last = path.FindLastIndex(c => sec[c] == s);
            var go = new GameObject("Section" + (s + 1) + "_" + SectionTheme[s]);
            go.transform.SetParent(parent, false);
            var cs = go.AddComponent<CastleSection>();
            cs.flag = "lvl3_sec" + (s + 1);
            cs.checkpointFlag = "lvl3_cp" + (s + 1);
            cs.gateSound = gateSound;
            cs.wireOn = wireOn;
            cs.lampOn = wireOn;
            if (first <= 0)
            {
                cs.entry = HallStart + Vector3.up * 1.1f;
                cs.entryYaw = 90f;
            }
            else
            {
                // у двери: в первой клетке секции, спиной к решётке
                Vector3 from = MazePoint(path[first - 1]), to = MazePoint(path[first]);
                cs.entry = to + Vector3.up * 1.1f;
                cs.entryYaw = Quaternion.LookRotation(to - from).eulerAngles.y;
            }
            if (gates.TryGetValue(s, out var g)) cs.gates = g;

            // скелеты: в каждой клетке, кроме первой (там после смерти появляется игрок); втрое больше, чем было
            var cells = sec.Where(kv => kv.Value == s).Select(kv => kv.Key).OrderBy(c => c.x).ThenBy(c => c.y).ToList();
            int j = 0;
            foreach (var cell in cells)
            {
                cs.areas.Add(new Bounds(MazePoint(cell) + Vector3.up * CastleH * 0.5f, new Vector3(CellP, CastleH, CellP)));
                if (first >= 0 && cell == path[first]) continue;
                var z = new GameObject("Skeletons").AddComponent<SkeletonSpawnZone>();
                z.transform.SetParent(go.transform, false);
                z.transform.position = MazePoint(cell);
                z.radius = 2.3f;
                z.minSpacing = 0.85f;
                z.spawnWhen = SkeletonSpawnZone.When.Manual;
                z.castFrom = 3f;
                z.seed = 1000 + s * 100 + j;
                z.creeps = 3 * (1 + (s >= 2 && j % 2 == 0 ? 1 : 0));
                z.shields = 3 * (j % 3 == 0 ? 1 : 0);
                z.archers = 3 * (j % 3 == 1 ? 1 : 0);
                z.creepPrefab = creep;
                z.shieldPrefab = shield;
                z.archerPrefab = archer;
                cs.zones.Add(z);
                j++;
            }

            // выход секции: клетка перед решёткой и сама решётка (проём между клетками)
            Vector2Int exitCell = path[last];
            Vector2Int exitMid = s == MazeSections - 1 ? MazeOut + Vector2Int.right : (path[last] + path[last + 1]) / 2;
            // рычаг -- в самой дальней (по коридорам) клетке секции от выхода, лучше в тупике
            var dist = new Dictionary<Vector2Int, int> { [exitCell] = 0 };
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var q = new Queue<Vector2Int>();
            q.Enqueue(exitCell);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var n in MazeNeighbours(c))
                    if (sec.TryGetValue(n, out int ns) && ns == s && !dist.ContainsKey(n)) { dist[n] = dist[c] + 1; prev[n] = c; q.Enqueue(n); }
            }
            Vector2Int leverCell = dist.Where(kv => kv.Key != path[Mathf.Max(0, first)] && Dirs.Any(d => !MazeOpen(kv.Key + d)))
                                       .OrderByDescending(kv => kv.Value + (MazeNeighbours(kv.Key).Count == 1 ? 2 : 0))
                                       .Select(kv => kv.Key).DefaultIfEmpty(exitCell).First();
            var leverWalls = Dirs.Where(d => !MazeOpen(leverCell + d)).ToList();
            Vector2Int lw = leverWalls.OrderBy(d => (BusyWalls.Contains((leverCell, d)) ? 2 : 0) + (TorchWalls.Contains((leverCell, d)) ? 1 : 0))
                                      .ThenBy(d => d.x + d.y).First();
            BusyWalls.Add((leverCell, lw));
            Vector3 ln = WallNormal(lw);
            Vector3 leverAt = MazePoint(leverCell) + ln * (CellP * 0.5f - 0.12f) + Vector3.up * 1.3f;
            cs.lever = Lever(go.transform, leverAt, -ln, cs, iron, knob, lampOff, wireOn, leverSound, out Renderer leverLamp);
            cs.lamps.Add(leverLamp);

            // провод: от рычага вниз, по клеткам к выходу (со сдвигом WireOffset), к стене у решётки и вверх к лампе
            var pts = new List<Vector3> { leverAt - ln * 0.05f + Vector3.down * 0.3f, MazePoint(leverCell) + ln * (CellP * 0.5f - 0.08f) + Vector3.up * 0.05f };
            for (var c = leverCell; ; c = prev[c])
            {
                pts.Add(MazePoint(c) + WireOffset);
                if (c == exitCell) break;
            }
            Vector3 m = MazePoint(exitMid);
            bool acrossX = exitMid.y % 2 == 0;
            Vector3 tan = acrossX ? Vector3.right : Vector3.forward;
            Vector3 back = (MazePoint(exitCell) - m);
            back.y = 0f;
            back = back.normalized;
            Vector3 foot = m + tan * 2.6f + back * 1.2f + Vector3.up * 0.05f;
            pts.Add(foot);
            pts.Add(foot + Vector3.up * 2.3f);
            var wire = Group(wiresRoot, "Wire" + (s + 1));
            Wire(wire, pts, wireOff, cs);
            var lamp = Block(wire, "GateLamp", foot + Vector3.up * 2.45f, new Vector3(0.32f, 0.32f, 0.32f), lampOff, false);
            Block(wire, "GateLampBox", foot + Vector3.up * 2.45f - back * 0.02f, new Vector3(0.42f, 0.42f, 0.2f), iron, false)
                .transform.rotation = Quaternion.LookRotation(back);
            cs.lamps.Add(lamp.GetComponent<Renderer>());
            list.Add(cs);
        }
        return list;
    }

    // Провод по точкам: толстые светящиеся отрезки, вдоль -- огоньки (секция перекрашивает их, когда рычаг опущен)
    static void Wire(Transform parent, List<Vector3> pts, Material m, CastleSection cs)
    {
        float sinceLight = 3f;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1], d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) continue;
            var seg = Block(parent, "WireSeg", (a + b) * 0.5f, new Vector3(0.1f, 0.1f, len + 0.1f), m, false);
            seg.transform.rotation = Quaternion.LookRotation(d / len, Mathf.Abs(d.y) > len * 0.9f ? Vector3.forward : Vector3.up);
            var r = seg.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            cs.wires.Add(r);
            for (float t = 0f; t < len; t += 0.5f)
            {
                sinceLight += 0.5f;
                if (sinceLight < 5f) continue;
                sinceLight = 0f;
                var l = PointLight(parent, "WireGlow", a + d * (t / len) + Vector3.up * 0.25f, new Color(1f, 0.85f, 0.1f), 0.9f, 2.6f);
                cs.wireLights.Add(l);
            }
        }
    }

    // Рычаг на стене: щиток, ручка с красным набалдашником (крутится на оси), лампа сверху
    static CastleLever Lever(Transform parent, Vector3 at, Vector3 facing, CastleSection cs, Material iron, Material knob,
                             Material lampOff, Material lampOn, AudioClip sound, out Renderer lamp)
    {
        var g = Group(parent, "Lever");
        g.position = at;
        g.rotation = Quaternion.LookRotation(facing);
        Block(g, "Plate", new Vector3(0f, 0f, 0.04f), new Vector3(0.55f, 0.85f, 0.08f), iron, false);
        Block(g, "Slot", new Vector3(0f, 0f, 0.085f), new Vector3(0.1f, 0.6f, 0.02f), Mat("CastleSlot", null, new Color(0.05f, 0.05f, 0.05f)), false);
        var pivot = Group(g, "Handle");
        pivot.localPosition = new Vector3(0f, 0f, 0.1f);
        Block(pivot, "Rod", new Vector3(0f, 0f, 0.3f), new Vector3(0.07f, 0.07f, 0.6f), iron, false);
        Block(pivot, "Knob", new Vector3(0f, 0f, 0.62f), new Vector3(0.16f, 0.16f, 0.16f), knob, false);
        var lampGo = Block(g, "Lamp", new Vector3(0f, 0.55f, 0.08f), new Vector3(0.18f, 0.18f, 0.12f), lampOff, false);
        lamp = lampGo.GetComponent<Renderer>();
        var col = g.gameObject.AddComponent<BoxCollider>();                  // чтобы не проходить сквозь щиток
        col.center = new Vector3(0f, 0f, 0.1f);
        col.size = new Vector3(0.55f, 0.85f, 0.2f);
        var lever = g.gameObject.AddComponent<CastleLever>();
        lever.section = cs;
        lever.handle = pivot;
        lever.lamp = lamp;
        lever.lampOn = lampOn;
        lever.pullSound = sound;
        PointLight(g, "LeverGlow", new Vector3(0f, 0.4f, 0.5f), new Color(1f, 0.85f, 0.2f), 1.2f, 3f);
        return lever;
    }

    // ---- патроны, «Монстр», сигареты, виски: сначала тупики, потом остальные клетки ----
    static void PlaceCastlePickups(Transform castle, Dictionary<Vector2Int, int> sec, List<Vector2Int> path)
    {
        var group = Group(castle, "CastlePickups");
        var cells = sec.Keys.Where(c => c != MazeIn && c != MazeOut)
                       .OrderBy(c => MazeNeighbours(c).Count == 1 ? 0 : 1).ThenBy(c => (c.x * 7 + c.y * 13) % 17).ToList();
        var items = new List<string>();
        for (int i = 0; i < 40; i++) items.Add(RifleAmmoPickup);          // патронов и сигарет -- щедро
        for (int i = 0; i < 16; i++) items.Add("Pickup_Ammo");
        for (int i = 0; i < 24; i++) items.Add("Pickup_Cigarettes");
        for (int i = 0; i < 8; i++) items.Add("Pickup_Monster");
        items.Add("Pickup_Whiskey");
        items.Add("Pickup_Whiskey");
        // вперемешку: по кругу через вид
        var order = items.Select((p, i) => (p, i)).OrderBy(t => (t.i * 11) % items.Count).Select(t => t.p).ToList();
        // по клетке на предмет; предметов больше, чем клеток -- второй круг кладёт в другой угол той же клетки
        for (int i = 0; i < order.Count && cells.Count > 0; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(G.PrefabsDir + "/" + order[i] + ".prefab");
            if (prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            int corner = i + 2 * (i / cells.Count);
            float ox = (corner % 2 == 0 ? 1f : -1f) * 1.7f, oz = (corner % 4 < 2 ? 1f : -1f) * 1.7f;
            go.transform.position = MazePoint(cells[i % cells.Count]) + new Vector3(ox, 0f, oz);
        }
        // у входа -- немного патронов к АК, чтобы было с чего начать
        var ak = AssetDatabase.LoadAssetAtPath<GameObject>(G.PrefabsDir + "/" + RifleAmmoPickup + ".prefab");
        if (ak != null)
            foreach (float dz in new[] { -1.2f, 1.2f })
                ((GameObject)PrefabUtility.InstantiatePrefab(ak, group)).transform.position = HallStart + new Vector3(4f, 0f, dz - 4f);
    }

    // ---- местная дымка замка: тёмная, ближе ----
    static void CastleVolume(Transform castle, Bounds inside)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CastleProfilePath);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, CastleProfilePath);
        }
        if (!p.TryGet(out RetroColorVolume fog))
        {
            fog = p.Add<RetroColorVolume>(false);
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, p);
        }
        fog.fogMax.Override(0.85f);
        fog.fogColor.Override(new Color(0.1f, 0.07f, 0.05f));
        fog.fogStart.Override(10f);
        fog.fogEnd.Override(48f);
        fog.skyFog.Override(0f);
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        var go = new GameObject("Castle Volume");
        go.layer = 2;                                                          // Ignore Raycast
        go.transform.SetParent(castle, false);
        go.transform.position = inside.center;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = inside.size;
        var v = go.AddComponent<Volume>();
        v.isGlobal = false;
        v.priority = 5f;
        v.blendDistance = 0f;
        v.sharedProfile = p;
    }

    // ---- всё вместе (из Build) ----
    static void BuildCastleRun(Transform root)
    {
        ItemDefinition item = AkItem();
        GameObject ak = AkPrefab();
        RifleAmmoPrefab();
        AssetDatabase.SaveAssets();
        BuildBridgeCallout(root, ak, item);
        BuildCastleInterior(root);
    }
}
