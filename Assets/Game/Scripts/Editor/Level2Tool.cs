using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Второй уровень «в голове у кота» (Tools/BeerAndDragon/Level 2 Station): тёмная площадка Area, по земле стелется
// туман (FogPatch: заходишь -- растворяется, уходишь -- возвращается), посреди темноты -- вокзал:
//  - игрок появляется на перроне (z = 0) и смотрит вдоль него (+Z); первым делом видит Тесерика -- спрайт
//    (тессеракт, вращающийся в 4D, на ногах; лист кадров npc/Tesserik/tesserik_sheet.png рисует
//    tools/sprites/lvl2_sprites.py, листает SpriteSheet), с ним можно поговорить (Npc_Tesserik, пока заглушка);
//  - перрон с жёлтой линией, навес на столбах, скамейки, фонари, табличка станции, сходы на землю;
//  - рельсы уходят в огромный камин: камин -- это тоннель, из него выезжает паровоз; над камином -- зеркало в
//    золотой раме, на полке -- часы, шкатулка и подсвечники; за камином -- кусок стены комнаты и дощатый пол;
//  - далеко от вокзала (тропинка с фонарями) -- холм с серой травой, на нём дом с горящими окнами (дом Арлекино);
//  - край площадки: невидимые стены и туман EdgeFog -- подходишь к краю, туман наползает с краёв экрана,
//    закрыл экран -- игрок переносится на 10 м назад, вглубь уровня;
//  - поверхности -- текстуры паков SBS (SurfaceTextures), развёртка по метрам;
//  - пол перрона, тропинка, холм и земля -- на слое Ground (по ним рыцарь ходит);
//  - свет: почти темно, лунный свет, фонари, фара паровоза, окна дома, фиолетовые огни в тумане;
//    дымка своя (Volume, профиль Lvl2Profile).
// Пересборка удаляет только своё (корни из Roots) и строит заново. Открытая сцена не меняется.
public static partial class Level2Tool
{
    const string Dir = "Assets/Game/Assets/Lvl2/";
    const string FogShader = "BeerAndDragon/FogPuff";
    const string ProfilePath = "Assets/Game/Settings/Lvl2Profile.asset";
    const string LampPrefab = GeneratedAssets.PrefabsRoot + "/Level/ForestLamp.prefab";
    // Fireplace среди них нет: камин поправлен руками -- есть в сцене, пересборка его не трогает (строится, только если нет)
    static readonly string[] Roots = { "Office", "Fog", "Lvl2 Lights", "Lvl2 Volume", "Station", "House",
                                       "Hill", "NPCs", "Invisible Walls", "Edge Fog", "Boombox", "Sky Fish", "Sky Moon", "Yoga",
                                       RoomRoot, SkateRoot, ForestRoot, PathsRoot, BoothRoot };

    public const string SheetTex = "Assets/Game/Assets/npc/Tesserik/tesserik_sheet.png";
    public const string SheetMat = "Assets/Game/Assets/npc/Tesserik/tesserik_sheet.mat";
    public const int SheetCols = 6, SheetRows = 4, SheetFrames = 24;
    public const float TesserikW = 1.6f, TesserikH = 2.4f;               // кадр 256 x 384 px, 160 px на метр
    public const string TesserikDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Tesserik.asset";
    public const string TesserikPrefabPath = GeneratedAssets.PrefabsRoot + "/NPC/Npc_Tesserik.prefab";
    public const string SvintusCard = "Assets/Game/Assets/npc/Svintus/svintus_card.png";   // tools/sprites/lvl2_sprites.py
    public const string BoomboxShotId = "boombox";                 // точка камеры «Видишь то здание?»
    // входы в здания: неоновые жёлтые кубы (SceneEntrance) в группе Entrances -- пересборка уровня их не удаляет;
    // «Вход» -- в колонку (его ставят руками; нет -- появится у кассетника), «Вход (дом)» -- в дверь дома на холме
    public const string EntrancesRoot = "Entrances", EntranceName = "Вход", HouseEntranceName = "Вход (дом)";
    public static readonly Color NeonYellow = new Color(1f, 0.86f, 0.12f);

    // Арлекино -- у дома на холме, сбоку от тропинки к двери (картинка npc/Harlequin, tools/sprites/lvl2_sprites.py)
    public const string HarlequinTex = "Assets/Game/Assets/npc/Harlequin/harlequin.png";
    public const string HarlequinMat = "Assets/Game/Assets/npc/Harlequin/harlequin.mat";
    public const string HarlequinDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Harlequin.asset";
    public const string HarlequinPrefabPath = GeneratedAssets.PrefabsRoot + "/NPC/Npc_Harlequin.prefab";
    public const float HarlequinHeight = 3.2f;
    public static Vector3 HarlequinSpot
    {
        get
        {
            var off = new Vector3(7.2f, 0f, -2.8f);                 // перед фасадом (+X), левее двери
            return HillCenter + new Vector3(off.x, HillY(new Vector2(off.x, off.z).magnitude), off.z);
        }
    }
    // сюжет из «диалог.docx»: грамота «Почётный идиот» от Арлекино (HarlequinMood), точки камеры на класс йоги (реплика 4
    // Арлекино) и на пустой коврик игрока у мастера (реплика 3 Григория Лепса-Линова), флаг победы над боссом (Тесерик 14)
    public const string GramotaTex = "Assets/Game/Assets/npc/Harlequin/gramota.png";   // tools/sprites/lvl2_sprites.py gramota
    public const string GramotaItemPath = "Assets/Game/Assets/npc/Harlequin/Item_Gramota.asset";
    public const string YogaShotId = "yoga", YogaMatShotId = "yoga_mat";
    public const string BossFlag = "lvl2_boss_defeated";
    public static Vector3 YogaShotPos => YogaCenter + new Vector3(10f, 4.5f, 12f);
    // коврик игрока -- в стороне от класса, к углу уровня: в мини-игре камера смотрит от мастера, и за рыцарем -- пустота
    public static Vector3 PlayerMatSpot => YogaLemonSpot + new Vector3(-6f, -YogaPodiumHeight, -6f);
    // рыбы в небе: стаи над вокзалом, полем, колонкой и одна большая -- над всем уровнем (SkyFish)
    public const string SkyFishTex = "Assets/Game/Assets/Lvl2/sky_fish.png";       // tools/sprites/lvl2_sprites.py
    public const string SkyFishMat = "Assets/Game/Assets/Lvl2/Lvl2_SkyFish.mat";
    public struct School
    {
        public Vector3 center; public float rx, rz, height, speed, length; public int count; public bool clockwise;
        public School(Vector3 c, float rx, float rz, float h, float speed, float length, int count, bool cw)
        { center = c; this.rx = rx; this.rz = rz; height = h; this.speed = speed; this.length = length; this.count = count; clockwise = cw; }
    }
    public static readonly School[] Schools =
    {
        new School(new Vector3(2f, 0f, 16f), 18f, 26f, 13f, 0.12f, 3.2f, 5, false),          // над вокзалом
        new School(new Vector3(-30f, 0f, 22f), 20f, 14f, 16f, 0.13f, 3f, 4, true),           // над полем к холму
        new School(new Vector3(25f, 0f, -60f), 22f, 28f, 33f, 0.1f, 4f, 4, false),           // вокруг колонки, над крышей
        new School(new Vector3(-20f, 0f, -20f), 45f, 50f, 34f, 0.05f, 6.5f, 3, true),        // большие, высоко над всем (и над колонкой)
    };
    // кот-луна в небе (SkyMoon): над стеной с камином, чуть правее -- видна, как выйдешь из-под навеса
    public const string CatMoonTex = "Assets/Game/Assets/Lvl2/cat_moon.png";       // tools/sprites/lvl2_sprites.py catmoon
    public const string CatMoonMat = "Assets/Game/Assets/Lvl2/Lvl2_CatMoon.mat";
    public const string CatMoonMaskMat = "Assets/Game/Assets/Lvl2/Lvl2_CatMoonMask.mat";
    public static readonly Vector3 MoonDirection = new Vector3(0.5f, 0.8f, 1f);
    public const float MoonDistance = 300f, MoonDiameter = 64f, MoonHaze = 30f;
    public static readonly Vector3 BoomboxShotPos = new Vector3(-2f, 3.5f, -54f);   // из-за рельсов, здание целиком

    // класс йоги (группа Yoga) -- в углу площадки (-X, -Z), ближе к холму: друзья Арлекино (YogaFriend, картинки npc/YogaClass)
    // рядами на ковриках, лицом к Йог-мастеру Лимону (DialogueNpc, npc/YogaLemon) на подставке перед первым рядом.
    // Картинки режет tools/sprites/lvl2_sprites.py yoga. Ряды -- вдоль X, первый (к Лимону) -- со стороны -Z.
    public const string YogaClassDir = "Assets/Game/Assets/npc/YogaClass/";
    public const string YogaLemonTex = "Assets/Game/Assets/npc/YogaLemon/yoga_lemon.png";
    public const string YogaLemonMat = "Assets/Game/Assets/npc/YogaLemon/yoga_lemon.mat";
    public const string YogaLemonDialoguePath = "Assets/Game/Assets/Dialogues/Npc_YogaLemon.asset";
    public const string YogaLemonPrefabPath = GeneratedAssets.PrefabsRoot + "/NPC/Npc_YogaLemon.prefab";
    public static readonly Vector3 YogaCenter = new Vector3(-58f, 0f, -58f);
    public const float YogaColumn = 2.8f, YogaRow = 3f;            // шаг мест в ряду и между рядами
    public const float YogaLemonGap = 6.5f;                        // от первого ряда до Лимона
    public const float YogaLemonHeight = 2.2f, YogaPodiumHeight = 0.5f, YogaLemonTalk = 3f;
    public struct YogaSeat
    {
        public string name; public float height; public YogaFriend.Pose pose;
        public YogaSeat(string name, float height, YogaFriend.Pose pose) { this.name = name; this.height = height; this.pose = pose; }
    }
    // ряды: первый -- у Лимона (высокие), последний -- ближе к вокзалу, откуда приходит игрок (низкие)
    public static readonly YogaSeat[][] YogaRows =
    {
        new[]
        {
            new YogaSeat("pedestal_harlequin", 2.6f, YogaFriend.Pose.Reach), new YogaSeat("harlequin_guitar", 2f, YogaFriend.Pose.SideBend),
            new YogaSeat("blue_masks", 1.8f, YogaFriend.Pose.SideBend), new YogaSeat("spiky_beast", 1.7f, YogaFriend.Pose.Breathe),
            new YogaSeat("dice_bird", 1.7f, YogaFriend.Pose.SideBend), new YogaSeat("yellow_bird", 1.5f, YogaFriend.Pose.Breathe),
        },
        new[]
        {
            new YogaSeat("winged_bird", 1.5f, YogaFriend.Pose.Levitate), new YogaSeat("green_devil", 1.4f, YogaFriend.Pose.Reach),
            new YogaSeat("fire_star", 1.4f, YogaFriend.Pose.Reach), new YogaSeat("split_face", 1.3f, YogaFriend.Pose.Twist),
            new YogaSeat("black_devil", 1.3f, YogaFriend.Pose.Headstand),
        },
        new[]
        {
            new YogaSeat("dog", 1.1f, YogaFriend.Pose.Breathe), new YogaSeat("whisker_cat", 1.2f, YogaFriend.Pose.Headstand),
            new YogaSeat("fish", 0.8f, YogaFriend.Pose.Levitate), new YogaSeat("trumpeter", 1.2f, YogaFriend.Pose.Headstand),
            new YogaSeat("bee", 1.1f, YogaFriend.Pose.Levitate), new YogaSeat("eye_cone", 1.2f, YogaFriend.Pose.Twist),
        },
    };
    static readonly Color[] YogaMatColors =
    {
        new Color(0.85f, 0.2f, 0.18f), new Color(0.2f, 0.38f, 0.85f), new Color(0.95f, 0.78f, 0.15f),
        new Color(0.2f, 0.62f, 0.32f), new Color(0.6f, 0.3f, 0.75f), new Color(0.95f, 0.5f, 0.15f),
    };

    // Место друга: ряд row (0 -- первый, у Лимона), место seat из count в ряду (по X, середина ряда -- на оси класса)
    public static Vector3 YogaSeatSpot(int row, int seat, int count) =>
        YogaCenter + new Vector3((seat - (count - 1) * 0.5f) * YogaColumn, 0f, (row - (YogaRows.Length - 1) * 0.5f) * YogaRow);

    public static Vector3 YogaLemonSpot =>
        YogaCenter + new Vector3(0f, YogaPodiumHeight, -(YogaRows.Length - 1) * 0.5f * YogaRow - YogaLemonGap);

    // площадка уровня (X/Z): по краям -- невидимые стены и туман
    // была 130 x 202 м, урезана примерно на треть: юг -- сразу за колонкой-зданием, запад -- за холмом, восток -- за колонкой
    public static readonly Rect Area = new Rect(-78f, -90f, 124f, 152f);    // на юг -- рельсы и колонка-здание
    public const float EdgeFade = 7f, TeleportBack = 10f;

    // раскладка (игрок появляется в (0, PlatformTop, 0) и смотрит в +Z)
    public const float PlatformTop = 0.5f;
    public const float PlatformX0 = -4f, PlatformX1 = 3.2f, PlatformZ0 = -6f, PlatformZ1 = 34f;
    public const float TrackX = 5.2f, Gauge = 1.52f;
    public const float FireZ = 44f, WallZ = 45.6f;                 // передняя грань камина, стена комнаты
    public const float FireW = 12f, FireOpenW = 6.4f, FireOpenH = 6.6f, MantelY = 9f;
    public static bool WithTrain = false;                           // паровоз из камина -- пока убран
    public static readonly Vector3 TesserikSpot = new Vector3(0.2f, PlatformTop, 4.5f);

    // холм с домом -- далеко слева от вокзала, к нему тропинка от схода с перрона
    public static readonly Vector3 HillCenter = new Vector3(-55f, 0f, 22f);
    public const float HillRadius = 14f, HillTopRadius = 5.5f, HillHeight = 2.2f;
    public const float PathZ = 22f;                                // тропинка идёт прямо к двери
    public static readonly Vector3 HouseSpot = HillCenter + Vector3.up * HillHeight;   // середина дома, дверь -- к вокзалу (+X)

    // комната Арлекино (вечеринка, HarlequinParty) -- закрытая коробка глубоко под домом, по картине: бежевые стены,
    // коричневый пол, лестница у стены, окно с синим небом, чёрная звезда, синий стол. Вход -- «Вход (дом)» после йоги.
    // Текстуры -- tools/sprites/lvl2_sprites.py room. Гости -- Арлекино и его друзья с занятия (PartyDancer).
    public const string RoomRoot = "Harlequin Room";
    public const string RoomDir = "Assets/Game/Assets/Lvl2/HarlequinRoom/";
    public const string SkatePrefab = "Assets/Game/Prefabs/Items/Skateboard.prefab";
    public static readonly Vector3 RoomOrigin = HillCenter + new Vector3(0f, -60f, 0f);   // середина пола
    public const float RoomW = 14f, RoomD = 10f, RoomH = 6.5f;
    public static readonly string[] PartyGuests =
        { "harlequin_guitar", "blue_masks", "spiky_beast", "dice_bird", "yellow_bird", "winged_bird", "green_devil",
          "fire_star", "split_face", "whisker_cat", "dog", "bee" };
    public static readonly Vector2 GuestRing = new Vector2(3.4f, 2.7f);   // полуоси эллипса, по которому стоят гости
    // Место гостя i из count (Арлекино -- первым, у задней стены)
    public static Vector3 GuestSpot(int i, int count) =>
        RoomOrigin + new Vector3(Mathf.Sin(i * Mathf.PI * 2f / count) * GuestRing.x, 0f, Mathf.Cos(i * Mathf.PI * 2f / count) * GuestRing.y);

    // огромная старая колонка-бумбокс (Poly Haven «Boombox», CC0) -- здание за путями, к югу от вокзала, лицом к рельсам
    public const string BoomboxDir = "Assets/Game/Assets/Lvl2/Boombox/";
    public static readonly Vector3 BoomboxSpot = new Vector3(33f, 0f, -62f);
    public const float BoomboxScale = 60f;                         // 0.72 x 0.19 x 0.47 м -> 43 x 11 x 28 м
    public static readonly Vector3 BoomboxSize = new Vector3(0.724f, 0.47f, 0.186f) * BoomboxScale;   // ширина, высота, глубина
    public const float TracksSouthEnd = -20f;                      // рельсы уходят за южный край площадки, в туман

    [MenuItem("Tools/BeerAndDragon/Level 2 Station")]
    public static void Menu()
    {
        if (!File.Exists(LevelExitTool.Level2Path)) LevelExitTool.CreateLevel2();
        else ApplyToSavedScene();
    }

    // Сохранённый Lvl2: открыть рядом, пересобрать, сохранить (открытая сцена не меняется)
    public static void ApplyToSavedScene()
    {
        CorridorTool.EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            Scene was = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(s);            // свет и окружение пишутся в активную сцену
            try { Build(s); }
            finally { if (was.IsValid() && was != s) SceneManager.SetActiveScene(was); }
        });
        Debug.Log("[BeerAndDragon] Второй уровень: вокзал, камин, Тесерик, дом на холме -- " + LevelExitTool.Level2Path);
    }

    // Только вокзал (перрон, навес, рельсы, тропинка): пересобрать группу Station, остальное в сцене -- как есть
    public static void ApplyStationOnly()
    {
        ApplyPart("Station", BuildStation);
        Debug.Log("[BeerAndDragon] Второй уровень: вокзал пересобран (крыша навеса) -- " + LevelExitTool.Level2Path);
    }

    // Только рыбы в небе
    public static void ApplySkyFishOnly()
    {
        ApplyPart("Sky Fish", BuildSkyFish);
        Debug.Log("[BeerAndDragon] Второй уровень: рыбы в небе -- " + LevelExitTool.Level2Path);
    }

    // Только кот-луна (и лунный свет -- с её стороны)
    public static void ApplySkyMoonOnly()
    {
        ApplyPart("Sky Moon", BuildSkyMoon);
        Debug.Log("[BeerAndDragon] Второй уровень: кот-луна в небе -- " + LevelExitTool.Level2Path);
    }

    // Только класс йоги (друзья Арлекино и Йог-мастер Лимон)
    public static void ApplyYogaOnly()
    {
        ApplyPart("Yoga", BuildYoga);
        Debug.Log("[BeerAndDragon] Второй уровень: класс йоги у Лимона -- " + LevelExitTool.Level2Path);
    }

    // Только сюжет из «диалог.docx»: НПС (Тесерик, Арлекино и их точки камеры), класс йоги с ковриком игрока,
    // комната Арлекино с вечеринкой, замок на входе в дом. Остальное в сцене -- как есть
    public static void ApplyStoryOnly()
    {
        CorridorTool.EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            Scene was = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(s);
            try
            {
                foreach (string name in new[] { "NPCs", "Yoga", RoomRoot })
                {
                    Transform old = FindRoot(s, name);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }
                tiles.Clear();
                BuildNpcs(new GameObject("NPCs").transform);
                BuildYoga(new GameObject("Yoga").transform);
                BuildHarlequinRoom(new GameObject(RoomRoot).transform);
                BuildEntrances(s);
                EditorSceneManager.MarkSceneDirty(s);
            }
            finally { if (was.IsValid() && was != s) SceneManager.SetActiveScene(was); }
        });
        Debug.Log("[BeerAndDragon] Второй уровень: диалоги и сюжет (Арлекино, йога, Тесерик) -- " + LevelExitTool.Level2Path);
    }

    // Пересобрать одну группу name сохранённого Lvl2 (остальное в сцене -- как есть)
    static void ApplyPart(string name, System.Action<Transform> build)
    {
        CorridorTool.EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            Scene was = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(s);
            try
            {
                Transform old = FindRoot(s, name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                tiles.Clear();
                var root = new GameObject(name);
                SceneManager.MoveGameObjectToScene(root, s);
                build(root.transform);
                EditorSceneManager.MarkSceneDirty(s);
            }
            finally { if (was.IsValid() && was != s) SceneManager.SetActiveScene(was); }
        });
    }

    // Высота холма на расстоянии r от середины: плоская вершина, дальше -- мягкий спуск до земли
    public static float HillY(float r)
    {
        if (r <= HillTopRadius) return HillHeight;
        if (r >= HillRadius) return 0f;
        float t = (r - HillTopRadius) / (HillRadius - HillTopRadius);
        return HillHeight * (0.5f + 0.5f * Mathf.Cos(t * Mathf.PI));
    }

    // Всё содержимое уровня в сцене s (она должна быть активной)
    public static void Build(Scene s)
    {
        KeepEntrances(s);                                    // входы, поставленные руками, -- не трогать
        foreach (GameObject g in s.GetRootGameObjects())
            if (System.Array.IndexOf(Roots, g.name) >= 0) Object.DestroyImmediate(g);
        GeneratedAssets.EnsureFolder(Dir.TrimEnd('/'));
        tiles.Clear();

        foreach (GameObject g in s.GetRootGameObjects())
        {
            if (g.name == "Ground") SetupGround(g);
            if (g.name == "Directional Light")
            {
                var sun = g.GetComponent<Light>();
                sun.color = new Color(0.45f, 0.5f, 0.85f);    // луна
                sun.intensity = 0.25f;
                sun.shadows = LightShadows.Soft;
                g.transform.rotation = Quaternion.Euler(55f, 25f, 0f);
            }
        }

        BuildStation(new GameObject("Station").transform);
        if (FindRoot(s, "Fireplace") == null) BuildFireplace(new GameObject("Fireplace").transform);
        BuildHill(new GameObject("Hill").transform);
        BuildHouse(new GameObject("House").transform);
        BuildBoombox(new GameObject("Boombox").transform);
        BuildSkyFish(new GameObject("Sky Fish").transform);
        BuildSkyMoon(new GameObject("Sky Moon").transform);
        BuildFog(new GameObject("Fog").transform);
        BuildLights(new GameObject("Lvl2 Lights").transform);
        BuildEdge(new GameObject("Invisible Walls").transform, new GameObject("Edge Fog").transform);
        BuildNpcs(new GameObject("NPCs").transform);
        BuildYoga(new GameObject("Yoga").transform);
        BuildHarlequinRoom(new GameObject(RoomRoot).transform);
        BuildParkAndPaths();                                 // скейт-парк, лесок, дорожки (Level2ToolPark.cs)
        BuildBooth(new GameObject(BoothRoot).transform);     // касса Jolygolf и поезд (Level2ToolBooth.cs)
        BuildEntrances(s);
        PutPlayerOnPlatform(s);

        RemoveTaskStub(s);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.08f, 0.072f, 0.105f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        var vol = new GameObject("Lvl2 Volume").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = Profile();
        EditorSceneManager.MarkSceneDirty(s);
    }

    // Земля: на всю площадку с запасом (край скрыт туманом), тёмная земля пака
    static void SetupGround(GameObject g)
    {
        const float pad = 24f, tile = 5f;
        Vector2 size = Area.size + Vector2.one * pad * 2f;
        g.transform.position = new Vector3(Area.center.x, 0f, Area.center.y);
        g.transform.rotation = Quaternion.identity;
        g.transform.localScale = new Vector3(size.x / 10f, 1f, size.y / 10f);    // плоскость Unity -- 10 x 10 м
        Material m = SurfaceTextures.Lit(Dir + "Lvl2_Void.mat", SurfaceTextures.Get("dirt_dark"), new Color(0.32f, 0.29f, 0.38f), 0f);
        m.SetTextureScale("_BaseMap", size / tile);
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        CorridorTool.MarkGround(g);
    }

    // Игрок -- на перрон, в начало (по высоте -- как стоял над землёй, плюс высота перрона)
    static void PutPlayerOnPlatform(Scene s)
    {
        foreach (GameObject g in s.GetRootGameObjects())
        {
            KnightMovement km = g.GetComponentInChildren<KnightMovement>(true);
            if (km == null) continue;
            Vector3 target = new Vector3(0f, PlatformTop + 0.86f, 0f);
            g.transform.position += target - km.transform.position;
            g.transform.rotation = Quaternion.identity;
        }
    }

    // ---------------------------------------------------------------- вокзал

    static void BuildStation(Transform root)
    {
        Material concrete = Sbs("Concrete", "concrete", new Color(0.78f, 0.78f, 0.8f), 0.05f, 2.5f);
        Material edge = Sbs("PlatformEdge", "pavers", new Color(0.8f, 0.8f, 0.82f), 0.05f, 1.2f);
        Material yellow = Mat("Yellow", new Color(0.85f, 0.68f, 0.12f), 0.1f);
        Material iron = Sbs("Iron", "metal_green", new Color(0.62f, 0.75f, 0.68f), 0.35f, 1f);
        Material roof = Sbs("Roof", "roof_slate", new Color(0.7f, 0.66f, 0.72f), 0.1f, 1.6f);
        Material wood = Sbs("BenchWood", "wood_bench", Color.white, 0.2f, 1f);
        Material rail = Sbs("Rail", "metal_grey", new Color(0.85f, 0.85f, 0.85f), 0.7f, 1f);
        Material sleeper = Sbs("Sleeper", "wood_dark", new Color(0.7f, 0.65f, 0.6f), 0.05f, 0.8f);
        Material ballast = Sbs("Ballast", "gravel", new Color(0.75f, 0.73f, 0.75f), 0f, 1.5f);
        Material board = Mat("SignBoard", new Color(0.08f, 0.2f, 0.35f), 0.2f);
        Material path = Sbs("Path", "dirt_path", new Color(0.6f, 0.56f, 0.56f), 0f, 2f);

        // перрон
        float pw = PlatformX1 - PlatformX0, pl = PlatformZ1 - PlatformZ0;
        float px = (PlatformX0 + PlatformX1) * 0.5f, pz = (PlatformZ0 + PlatformZ1) * 0.5f;
        CorridorTool.MarkGround(Block(root, "Platform", new Vector3(px, PlatformTop * 0.5f, pz), new Vector3(pw, PlatformTop, pl), concrete));
        Block(root, "PlatformEdge", new Vector3(PlatformX1 - 0.2f, PlatformTop + 0.005f, pz), new Vector3(0.4f, 0.01f, pl), edge, false);
        Block(root, "SafetyLine", new Vector3(PlatformX1 - 0.65f, PlatformTop + 0.006f, pz), new Vector3(0.12f, 0.01f, pl), yellow, false);
        // сходы (пандусы) в начале перрона и к тропинке на холм
        Ramp(root, "RampStart", new Vector3(px, 0f, PlatformZ0), new Vector3(0f, 0f, -1f), 3.5f, 3f, concrete);
        Ramp(root, "RampHouse", new Vector3(PlatformX0, 0f, PathZ), new Vector3(-1f, 0f, 0f), 3f, 2.6f, concrete);

        // тропинка от схода до подножия холма, вдоль неё фонари
        float x0 = PlatformX0 - 3f, x1 = HillCenter.x + HillRadius - 1f;
        CorridorTool.MarkGround(Block(root, "PathToHouse", new Vector3((x0 + x1) * 0.5f, 0.02f, PathZ), new Vector3(x0 - x1, 0.04f, 2.4f), path));
        var lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampPrefab);
        if (lampPrefab != null)
        {
            int i = 0;
            for (float x = x0 - 6f; x > x1 + 2f; x -= 9f, i++)
            {
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, root);
                lamp.name = "PathLamp";
                lamp.transform.localPosition = new Vector3(x, 0f, PathZ + (i % 2 == 0 ? 1.8f : -1.8f));
                lamp.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 180f : 0f, 0f);
            }
        }

        // рельсы: из тумана за южным краем площадки, мимо колонки и перрона -- в камин (дальше, в тоннель)
        float tz0 = Area.yMin + TracksSouthEnd, tz1 = WallZ + 8f, tl = tz1 - tz0, tzm = (tz0 + tz1) * 0.5f;
        Block(root, "Ballast", new Vector3(TrackX, 0.06f, tzm), new Vector3(3.4f, 0.12f, tl), ballast, false);
        for (int i = -1; i <= 1; i += 2)
        {
            float x = TrackX + i * Gauge * 0.5f;
            Block(root, "Rail", new Vector3(x, 0.26f, tzm), new Vector3(0.08f, 0.14f, tl), rail, false);
            Block(root, "RailFoot", new Vector3(x, 0.2f, tzm), new Vector3(0.16f, 0.03f, tl), rail, false);
        }
        var sleepers = Group(root, "Sleepers", Vector3.zero);
        for (float z = tz0; z < tz1; z += 0.75f)
            Block(sleepers, "Sleeper", new Vector3(TrackX, 0.15f, z), new Vector3(2.5f, 0.1f, 0.24f), sleeper, false);

        // навес над серединой перрона: чугунные столбы и крыша
        float cz0 = 8f, cz1 = 28f, cx0 = -2.6f, cx1 = 1.9f;
        var canopy = Group(root, "Canopy", Vector3.zero);
        for (float z = cz0; z <= cz1 + 0.01f; z += 5f)
            foreach (float x in new[] { cx0, cx1 })
            {
                Cyl(canopy, "Column", new Vector3(x, PlatformTop + 1.7f, z), new Vector3(0.16f, 1.7f, 0.16f), iron, true);
                Cyl(canopy, "ColumnBase", new Vector3(x, PlatformTop + 0.12f, z), new Vector3(0.3f, 0.12f, 0.3f), iron, false);
                Block(canopy, "Bracket", new Vector3(x, PlatformTop + 3.25f, z), new Vector3(0.8f, 0.1f, 0.12f), iron, false);
            }
        Block(canopy, "Beam", new Vector3(cx0, PlatformTop + 3.4f, (cz0 + cz1) * 0.5f), new Vector3(0.2f, 0.2f, cz1 - cz0 + 1f), iron, false);
        Block(canopy, "Beam", new Vector3(cx1, PlatformTop + 3.4f, (cz0 + cz1) * 0.5f), new Vector3(0.2f, 0.2f, cz1 - cz0 + 1f), iron, false);
        // двускатная крыша без щели: скаты сходятся на коньке над серединой, по краям -- свес; твёрдая (коллайдеры)
        Roof(canopy, cx0, cx1, PlatformTop + 3.5f, cz0, cz1, roof, iron);
        for (float z = cz0 + 2.5f; z < cz1; z += 5f)
        {
            var lamp = Cyl(canopy, "HangingLamp", new Vector3(-0.35f, PlatformTop + 3.05f, z), new Vector3(0.32f, 0.08f, 0.32f), iron, false);
            var bulb = Sphere(canopy, "Bulb", lamp.transform.localPosition - new Vector3(0f, 0.12f, 0f), 0.16f, Unlit("Bulb", new Color(1f, 0.85f, 0.55f)));
            var l = new GameObject("CanopyLight").AddComponent<Light>();
            l.transform.SetParent(canopy, false);
            l.transform.localPosition = bulb.transform.localPosition - new Vector3(0f, 0.15f, 0f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.82f, 0.55f);
            l.range = 6.5f;
            l.intensity = 1.6f;
        }

        // скамейки (лицом к путям) и фонари вдоль перрона
        foreach (float z in new[] { 11f, 16.5f, 22f })
            Bench(root, new Vector3(-1.2f, PlatformTop, z), wood, iron);
        if (lampPrefab != null)
            foreach (float z in new[] { -3f, 4f, 31f })
            {
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, root);
                lamp.transform.localPosition = new Vector3(-3.4f, PlatformTop, z);
                lamp.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }

        // табличка станции под навесом
        var sign = Group(root, "StationSign", new Vector3(-0.35f, PlatformTop + 2.55f, cz0 + 0.3f));
        Block(sign, "Board", Vector3.zero, new Vector3(2.6f, 0.6f, 0.08f), board, false);
        Block(sign, "Rod", new Vector3(-0.9f, 0.5f, 0f), new Vector3(0.04f, 0.45f, 0.04f), iron, false);
        Block(sign, "Rod", new Vector3(0.9f, 0.5f, 0f), new Vector3(0.04f, 0.45f, 0.04f), iron, false);
        Label(sign, "Name", "МОЗГ", new Vector3(0f, 0f, -0.05f), 0.11f, Color.white);
        Label(sign, "NameBack", "МОЗГ", new Vector3(0f, 0f, 0.05f), 0.11f, Color.white).transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
    }

    public const float RoofSlope = 9f, RoofOverhang = 0.8f, RoofThickness = 0.14f;

    // Скаты навеса между столбами x0..x1 (балки на высоте beamTop), вдоль z0..z1 с запасом
    static void Roof(Transform canopy, float x0, float x1, float beamTop, float z0, float z1, Material roof, Material iron)
    {
        float mid = (x0 + x1) * 0.5f, half = (x1 - x0) * 0.5f;
        float tan = Mathf.Tan(RoofSlope * Mathf.Deg2Rad);
        float ridge = beamTop + half * tan + RoofThickness * 0.5f;      // над балками скат лежит на них
        float run = half + RoofOverhang;                                 // от конька до края свеса по горизонтали
        float slab = run / Mathf.Cos(RoofSlope * Mathf.Deg2Rad) + 0.12f; // +нахлёст на коньке
        float len = z1 - z0 + 2f, zc = (z0 + z1) * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            float cx = mid + side * (run * 0.5f - 0.06f);
            float cy = ridge - run * 0.5f * tan;
            var r = Block(canopy, side < 0f ? "RoofL" : "RoofR", new Vector3(cx, cy, zc), new Vector3(slab, RoofThickness, len), roof);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, -side * RoofSlope);
            CorridorTool.MarkGround(r);                                   // на крыше стоят, а не скользят
        }
        CorridorTool.MarkGround(Block(canopy, "RoofRidge", new Vector3(mid, ridge + 0.06f, zc), new Vector3(0.36f, 0.16f, len + 0.1f), iron));
    }

    // Высота конька и края свеса над перроном (для проверок)
    public static float RoofRidgeY(float beamTop, float x0, float x1) =>
        beamTop + (x1 - x0) * 0.5f * Mathf.Tan(RoofSlope * Mathf.Deg2Rad) + RoofThickness * 0.5f;

    static void Ramp(Transform root, string name, Vector3 at, Vector3 dir, float length, float width, Material m)
    {
        // наклонная плита от края перрона (высота PlatformTop) до земли
        float angle = Mathf.Atan2(PlatformTop, length) * Mathf.Rad2Deg;
        float slope = Mathf.Sqrt(length * length + PlatformTop * PlatformTop);
        var r = Block(root, name, at + dir * (length * 0.5f) + Vector3.up * (PlatformTop * 0.5f - 0.05f), new Vector3(width, 0.1f, slope), m);
        r.transform.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(angle, 0f, 0f);
        CorridorTool.MarkGround(r);
    }

    static void Bench(Transform root, Vector3 at, Material wood, Material iron)
    {
        var b = Group(root, "Bench", at);
        b.localRotation = Quaternion.Euler(0f, 90f, 0f);              // сидят лицом к путям (+X)
        for (int i = 0; i < 3; i++)
            Block(b, "Slat", new Vector3(0f, 0.45f, -0.12f + i * 0.13f), new Vector3(1.8f, 0.04f, 0.1f), wood, i == 1);
        for (int i = 0; i < 2; i++)
            Block(b, "BackSlat", new Vector3(0f, 0.65f + i * 0.16f, -0.22f), new Vector3(1.8f, 0.1f, 0.03f), wood, false);
        foreach (float x in new[] { -0.8f, 0.8f })
        {
            Block(b, "Leg", new Vector3(x, 0.22f, 0f), new Vector3(0.05f, 0.45f, 0.4f), iron, false);
            Block(b, "BackLeg", new Vector3(x, 0.65f, -0.24f), new Vector3(0.05f, 0.45f, 0.04f), iron, false);
        }
    }

    // ---------------------------------------------------------------- камин-тоннель, стена, паровоз

    static void BuildFireplace(Transform root)
    {
        Material marble = Sbs("Marble", "marble", new Color(0.86f, 0.95f, 0.9f), 0.35f, 2.5f);
        Material wallM = Sbs("RoomWall", "plaster_green", new Color(0.78f, 0.84f, 0.74f), 0.05f, 4f);
        Material panelWood = Sbs("PanelWood", "wood_panel", Color.white, 0.25f, 1.5f);
        Material panelDark = Sbs("PanelWoodDark", "wood_panel", new Color(0.6f, 0.55f, 0.5f), 0.25f, 1.5f);
        Material floor = Sbs("Planks", "wood_planks", new Color(0.95f, 0.9f, 0.85f), 0.2f, 2f);
        Material gold = Mat("Gold", new Color(0.82f, 0.62f, 0.25f), 0.75f);
        Material mirror = Mat("Mirror", new Color(0.16f, 0.19f, 0.18f), 0.95f);
        mirror.SetFloat("_Metallic", 0.7f);
        Material black = Sbs("BlackMarble", "stone_dark", new Color(0.28f, 0.28f, 0.3f), 0.6f, 1.5f);
        Material brass = Mat("Brass", new Color(0.62f, 0.48f, 0.22f), 0.7f);
        Material soot = Unlit("Soot", new Color(0.01f, 0.01f, 0.012f));          // тоннель -- непроглядно чёрный

        float cx = TrackX, fw = FireW, ow = FireOpenW, oh = FireOpenH, depth = 2.2f;
        float side = (fw - ow) * 0.5f;
        float z = FireZ + depth * 0.5f;
        // кусок стены комнаты за камином: зеленовато-серая стена, внизу деревянные панели, плинтус
        float ww = 34f, wh = 24f, wainH = 6.5f;
        // в стене -- дыра под проём камина (иначе в проёме видны стена и панели, а тоннель закрыт)
        WallAroundOpening(root, "RoomWall", new Vector3(cx, wh * 0.5f, WallZ + 0.3f), new Vector3(ww, wh, 0.6f), wallM, true);
        WallAroundOpening(root, "Wainscot", new Vector3(cx, wainH * 0.5f, WallZ - 0.05f), new Vector3(ww, wainH, 0.2f), panelWood, false);
        WallAroundOpening(root, "WainscotRail", new Vector3(cx, wainH, WallZ - 0.15f), new Vector3(ww, 0.3f, 0.3f), panelDark, false);
        WallAroundOpening(root, "Skirting", new Vector3(cx, 0.4f, WallZ - 0.2f), new Vector3(ww, 0.8f, 0.3f), panelDark, false);
        for (float x = cx - ww * 0.5f + 2.5f; x < cx + ww * 0.5f - 2f; x += 4.5f)
        {
            if (Mathf.Abs(x - cx) < fw * 0.5f + 1.5f) continue;                 // за камином панелей не видно
            Frame(root, "Panel", new Vector3(x, wainH * 0.5f + 0.3f, WallZ - 0.17f), new Vector2(3.4f, wainH - 2.2f), 0.18f, panelDark);
        }
        // дощатый пол перед стеной
        CorridorTool.MarkGround(Block(root, "WoodFloor", new Vector3(cx, 0.03f, WallZ - 6f), new Vector3(ww, 0.06f, 12f), floor));

        // камин: две пилястры, перемычка над проёмом, полка; проём -- чёрный тоннель
        Block(root, "PillarL", new Vector3(cx - ow * 0.5f - side * 0.5f, MantelY * 0.5f, z), new Vector3(side, MantelY, depth), marble);
        Block(root, "PillarR", new Vector3(cx + ow * 0.5f + side * 0.5f, MantelY * 0.5f, z), new Vector3(side, MantelY, depth), marble);
        Block(root, "Lintel", new Vector3(cx, (oh + MantelY) * 0.5f, z), new Vector3(ow, MantelY - oh, depth), marble);
        Block(root, "Mantel", new Vector3(cx, MantelY + 0.3f, FireZ + depth * 0.5f - 0.25f), new Vector3(fw + 1.6f, 0.6f, depth + 0.9f), marble);
        Block(root, "MantelLip", new Vector3(cx, MantelY - 0.1f, FireZ - 0.55f), new Vector3(fw + 1.2f, 0.25f, 0.3f), marble, false);
        foreach (float sx in new[] { -1f, 1f })        // выступы-капители и базы пилястр
        {
            float px = cx + sx * (ow * 0.5f + side * 0.5f);
            Block(root, "Capital", new Vector3(px, MantelY - 0.6f, FireZ - 0.1f), new Vector3(side + 0.3f, 0.5f, 0.4f), marble, false);
            Block(root, "Plinth", new Vector3(px, 0.6f, FireZ - 0.1f), new Vector3(side + 0.3f, 1.2f, 0.4f), marble, false);
            Block(root, "Inset", new Vector3(px, MantelY * 0.5f, FireZ - 0.03f), new Vector3(side - 0.8f, MantelY - 3.2f, 0.1f), marble, false);
        }
        Block(root, "LintelInset", new Vector3(cx, (oh + MantelY) * 0.5f, FireZ - 0.03f), new Vector3(ow - 0.6f, MantelY - oh - 0.9f, 0.1f), marble, false);
        Block(root, "Hearth", new Vector3(cx, 0.08f, FireZ - 0.9f), new Vector3(fw + 0.6f, 0.16f, 1.8f), marble, false);
        // тоннель: чёрная глубина за проёмом
        // тоннель: чёрная глубина начинается сразу за пилястрами (не заходит в них -- без мерцания граней);
        // стенки и свод чуть шире и выше проёма, их края спрятаны за мрамором
        float t0 = z + depth * 0.5f, t1 = WallZ + 13f, tl = t1 - t0, tz = (t0 + t1) * 0.5f, tw = ow + 0.3f, th = oh + 0.2f;
        Block(root, "TunnelTop", new Vector3(cx, th + 0.3f, tz), new Vector3(tw + 1.2f, 0.6f, tl), soot);
        Block(root, "TunnelL", new Vector3(cx - tw * 0.5f - 0.3f, th * 0.5f, tz), new Vector3(0.6f, th, tl), soot);
        Block(root, "TunnelR", new Vector3(cx + tw * 0.5f + 0.3f, th * 0.5f, tz), new Vector3(0.6f, th, tl), soot);
        Block(root, "TunnelEnd", new Vector3(cx, th * 0.5f, t1 + 0.3f), new Vector3(tw + 1.2f, th + 0.6f, 0.6f), soot);

        // зеркало в золотой раме над камином
        float my0 = MantelY + 0.9f, mh = 10.5f, mw = fw - 0.6f;
        Block(root, "Mirror", new Vector3(cx, my0 + mh * 0.5f, WallZ - 0.12f), new Vector3(mw, mh, 0.1f), mirror, false);
        Frame(root, "MirrorFrame", new Vector3(cx, my0 + mh * 0.5f, WallZ - 0.25f), new Vector2(mw + 0.7f, mh + 0.7f), 0.55f, gold);

        // на полке: часы чёрного мрамора, чёрная шкатулка, подсвечники по краям
        float top = MantelY + 0.6f, shelfZ = FireZ + 0.6f;
        var clock = Group(root, "Clock", new Vector3(cx + 0.8f, top, shelfZ));
        Block(clock, "Base", new Vector3(0f, 0.15f, 0f), new Vector3(3.6f, 0.3f, 1.5f), black, false);
        Block(clock, "Body", new Vector3(0f, 1.35f, 0f), new Vector3(3f, 2.1f, 1.2f), black, false);
        Block(clock, "Cap", new Vector3(0f, 2.5f, 0f), new Vector3(3.3f, 0.2f, 1.35f), black, false);
        Block(clock, "Step", new Vector3(0f, 0.38f, 0f), new Vector3(3.3f, 0.16f, 1.35f), black, false);
        var face = Cyl(clock, "Face", new Vector3(0f, 1.4f, -0.62f), new Vector3(1.5f, 0.02f, 1.5f), Tex("ClockFace", ClockFaceTexture(), Vector2.one, 0.4f, true), false);
        face.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var bezel = Cyl(clock, "Bezel", new Vector3(0f, 1.4f, -0.6f), new Vector3(1.65f, 0.015f, 1.65f), brass, false);
        bezel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        Block(root, "Casket", new Vector3(cx - 2.6f, top + 0.65f, shelfZ + 0.2f), new Vector3(2.4f, 1.3f, 1.1f), black, false);
        foreach (float sx in new[] { -1f, 1f })
            Candlestick(root, new Vector3(cx + sx * (fw * 0.5f - 0.9f), top, shelfZ), brass);

        if (WithTrain) BuildTrain(root);
    }

    // Кусок стены (center/size) без проёма камина: проём шириной FireOpenW и высотой FireOpenH над полом по TrackX.
    // Слева, справа и сверху от проёма -- отдельные блоки (развёртка по метрам у каждого своя).
    static void WallAroundOpening(Transform root, string name, Vector3 center, Vector3 size, Material m, bool solid)
    {
        float x0 = center.x - size.x * 0.5f, x1 = center.x + size.x * 0.5f;
        float y0 = center.y - size.y * 0.5f, y1 = center.y + size.y * 0.5f;
        float hx0 = TrackX - FireOpenW * 0.5f, hx1 = TrackX + FireOpenW * 0.5f, hy = FireOpenH;
        if (y0 >= hy || hx1 <= x0 || hx0 >= x1)
        {
            Block(root, name, center, size, m, solid);
            return;
        }
        float ly = Mathf.Min(y1, hy);                                    // до верха проёма -- слева и справа
        Block(root, name + "L", new Vector3((x0 + hx0) * 0.5f, (y0 + ly) * 0.5f, center.z), new Vector3(hx0 - x0, ly - y0, size.z), m, solid);
        Block(root, name + "R", new Vector3((hx1 + x1) * 0.5f, (y0 + ly) * 0.5f, center.z), new Vector3(x1 - hx1, ly - y0, size.z), m, solid);
        if (y1 > hy)                                                     // над проёмом -- на всю ширину
            Block(root, name + "Top", new Vector3(center.x, (hy + y1) * 0.5f, center.z), new Vector3(size.x, y1 - hy, size.z), m, solid);
    }

    static void Candlestick(Transform root, Vector3 at, Material brass)
    {
        var c = Group(root, "Candlestick", at);
        c.localScale = Vector3.one * 1.45f;                             // на картине -- выше часов
        Cyl(c, "Foot", new Vector3(0f, 0.08f, 0f), new Vector3(0.9f, 0.08f, 0.9f), brass, false);
        Cyl(c, "Foot2", new Vector3(0f, 0.22f, 0f), new Vector3(0.55f, 0.07f, 0.55f), brass, false);
        float y = 0.3f;
        float[] knobs = { 0.32f, 0.22f, 0.34f, 0.2f, 0.3f };
        foreach (float k in knobs)
        {
            Cyl(c, "Stem", new Vector3(0f, y + 0.25f, 0f), new Vector3(0.14f, 0.25f, 0.14f), brass, false);
            Sphere(c, "Knob", new Vector3(0f, y + 0.52f, 0f), k, brass);
            y += 0.55f;
        }
        Cyl(c, "Cup", new Vector3(0f, y + 0.12f, 0f), new Vector3(0.42f, 0.1f, 0.42f), brass, false);
        Cyl(c, "Socket", new Vector3(0f, y + 0.26f, 0f), new Vector3(0.24f, 0.1f, 0.24f), brass, false);
    }

    // Паровоз выезжает из камина (передом к перрону, -Z); дым из трубы -- тот же туман клубами
    static void BuildTrain(Transform root)
    {
        Material body = Mat("LocoBlack", new Color(0.05f, 0.05f, 0.055f), 0.55f);
        Material red = Mat("LocoRed", new Color(0.45f, 0.06f, 0.05f), 0.4f);
        Material steel = Sbs("LocoSteel", "metal_grey", new Color(0.6f, 0.6f, 0.62f), 0.7f, 1f);
        Material brass = Mat("Brass", new Color(0.62f, 0.48f, 0.22f), 0.7f);
        Material lamp = Unlit("Headlight", new Color(1f, 0.95f, 0.75f));
        float front = FireZ - 3.2f;                                     // нос паровоза -- на 3 м из камина
        var t = Group(root, "Locomotive", new Vector3(TrackX, 0f, front));
        float r = 1.05f, len = 7f;
        var boiler = Cyl(t, "Boiler", new Vector3(0f, 2.45f, len * 0.5f), new Vector3(r * 2f, len * 0.5f, r * 2f), body, true);
        boiler.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var smokebox = Cyl(t, "Smokebox", new Vector3(0f, 2.45f, 0.35f), new Vector3(r * 2.1f, 0.4f, r * 2.1f), body, false);
        smokebox.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var door = Cyl(t, "SmokeboxDoor", new Vector3(0f, 2.45f, -0.07f), new Vector3(r * 1.6f, 0.04f, r * 1.6f), steel, false);
        door.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Cyl(t, "Chimney", new Vector3(0f, 3.95f, 0.6f), new Vector3(0.55f, 0.6f, 0.55f), body, false);
        Cyl(t, "ChimneyLip", new Vector3(0f, 4.6f, 0.6f), new Vector3(0.75f, 0.08f, 0.75f), body, false);
        Cyl(t, "Dome", new Vector3(0f, 3.6f, 3f), new Vector3(0.8f, 0.3f, 0.8f), brass, false);
        Sphere(t, "DomeTop", new Vector3(0f, 3.85f, 3f), 0.8f, brass);
        Block(t, "Frame", new Vector3(0f, 1.05f, len * 0.5f), new Vector3(1.9f, 0.5f, len + 1f), body);
        Block(t, "BufferBeam", new Vector3(0f, 1.05f, -0.45f), new Vector3(2.6f, 0.55f, 0.25f), red, false);
        foreach (float sx in new[] { -0.85f, 0.85f })
        {
            var buf = Cyl(t, "Buffer", new Vector3(sx, 1.05f, -0.75f), new Vector3(0.36f, 0.25f, 0.36f), steel, false);
            buf.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (float wz in new[] { 1.4f, 3.2f, 5f })
            {
                var w = Cyl(t, "Wheel", new Vector3(sx * 1.08f, 0.95f, wz), new Vector3(1.6f, 0.08f, 1.6f), red, false);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            Block(t, "Rod", new Vector3(sx * 1.2f, 0.95f, 3.2f), new Vector3(0.06f, 0.12f, 3.8f), steel, false);
        }
        Block(t, "Cowcatcher", new Vector3(0f, 0.45f, -0.55f), new Vector3(2.2f, 0.5f, 0.5f), steel, false);
        Block(t, "Cab", new Vector3(0f, 2.6f, len + 0.6f), new Vector3(2.6f, 2.6f, 2.2f), body);     // в тоннеле, видно едва
        Cyl(t, "Lamp", new Vector3(0f, 3.75f, -0.1f), new Vector3(0.45f, 0.2f, 0.45f), body, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Sphere(t, "LampGlass", new Vector3(0f, 3.75f, -0.3f), 0.3f, lamp);
        var head = new GameObject("Headlight").AddComponent<Light>();
        head.transform.SetParent(t, false);
        head.transform.localPosition = new Vector3(0f, 3.75f, -0.5f);
        head.transform.localRotation = Quaternion.Euler(6f, 180f, 0f);
        head.type = LightType.Spot;
        head.spotAngle = 38f;
        head.range = 40f;
        head.intensity = 6f;
        head.color = new Color(1f, 0.92f, 0.75f);
        head.shadows = LightShadows.Soft;
        Patch(root, FogMaterial(), "Smoke", new Vector3(TrackX, 4.6f, front + 0.6f), new Vector2(1.6f, 2f), 21, 3f,
              new Vector2(0.3f, 2.6f), new Vector2(0.5f, 1.1f));
    }

    // ---------------------------------------------------------------- входы в здания

    // Всё, что называется «Вход...», вынести из групп, которые пересборка удаляет, -- в группу Entrances
    static void KeepEntrances(Scene s)
    {
        Transform keep = null;
        foreach (GameObject g in s.GetRootGameObjects())
        {
            if (g.name == EntrancesRoot) keep = g.transform;
            if (System.Array.IndexOf(Roots, g.name) < 0) continue;
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
            {
                if (t == g.transform || !t.name.StartsWith(EntranceName)) continue;
                if (keep == null) keep = EntrancesGroup(s);
                t.SetParent(keep, true);
            }
        }
    }

    static Transform EntrancesGroup(Scene s)
    {
        foreach (GameObject g in s.GetRootGameObjects())
            if (g.name == EntrancesRoot) return g.transform;
        var go = new GameObject(EntrancesRoot);
        SceneManager.MoveGameObjectToScene(go, s);
        return go.transform;
    }

    // Входы: в колонку (если руками не поставлен -- у кассетника) и в дом (в дверном проёме); все -- неоновые
    static void BuildEntrances(Scene s)
    {
        Transform group = EntrancesGroup(s);
        var found = new List<Transform>();
        foreach (GameObject g in s.GetRootGameObjects())
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(EntranceName)) found.Add(t);
        if (!found.Exists(t => t.name == EntranceName))
        {
            Transform boombox = FindRoot(s, "Boombox");
            if (boombox != null)
            {
                var e = NewEntranceCube(EntranceName, group);
                e.transform.SetPositionAndRotation(boombox.TransformPoint(new Vector3(0f, 3f, -BoomboxSize.z * 0.5f - 0.3f)), boombox.rotation);
                e.transform.localScale = new Vector3(5f, 6f, 0.6f);
                found.Add(e.transform);
            }
        }
        if (!found.Exists(t => t.name == HouseEntranceName))
        {
            Transform house = FindRoot(s, "House");
            Transform door = house != null ? house.Find("Door") : null;
            if (door != null)
            {
                var e = NewEntranceCube(HouseEntranceName, group);
                Vector3 outward = house.TransformDirection(Vector3.back);   // фасад дома -- локально -Z
                e.transform.SetPositionAndRotation(door.position + outward * 0.18f, door.rotation);
                e.transform.localScale = new Vector3(door.lossyScale.x + 0.1f, door.lossyScale.y + 0.1f, 0.3f);
                found.Add(e.transform);
            }
        }
        foreach (Transform t in found)
        {
            Neon(t.gameObject);
            if (t.name == HouseEntranceName) HouseDoor(s, t);
        }
    }

    // «Вход (дом)»: появляется после занятия йогой (если Арлекино не обижен), ведёт в его комнату -- вечеринка
    // (HarlequinParty.Begin); вернувшись, игрок стоит в паре метров перед дверью, лицом от неё
    public static string HouseDoorCondition => YogaClass.Done + ",!" + HarlequinMood.Insulted;

    static void HouseDoor(Scene s, Transform door)
    {
        var e = door.GetComponent<SceneEntrance>();
        e.requiredFlag = HouseDoorCondition;
        e.targetScene = "";
        for (int i = e.entered.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(e.entered, i);
        Transform room = FindRoot(s, RoomRoot);
        HarlequinParty party = room != null ? room.GetComponent<HarlequinParty>() : null;
        if (party != null)
        {
            UnityEventTools.AddVoidPersistentListener(e.entered, party.Begin);
            Vector3 outward = door.position - HouseSpot;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.right;
            Vector3 at = door.position + outward * 2.4f;
            at.y = HillCenter.y + HillY(new Vector2(at.x - HillCenter.x, at.z - HillCenter.z).magnitude);
            Transform exit = room.Find("PartyExit");
            if (exit == null) exit = Group(room, "PartyExit", Vector3.zero);
            exit.SetPositionAndRotation(at, Quaternion.LookRotation(outward));
            party.exitPoint = exit;
            EditorUtility.SetDirty(party);
        }
        EditorUtility.SetDirty(e);
    }

    static GameObject NewEntranceCube(string name, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        return go;
    }

    static Transform FindRoot(Scene s, string name)
    {
        foreach (GameObject g in s.GetRootGameObjects())
            if (g.name == name) return g.transform;
        return null;
    }

    // Неоновый жёлтый вход: светится (HDR-цвет без освещения), проходимый (триггер), с пульсирующим светом,
    // переход -- SceneEntrance (сцену задать в инспекторе; уже заданную не трогает)
    public static void Neon(GameObject go)
    {
        var r = go.GetComponent<MeshRenderer>();
        if (r != null)
        {
            r.sharedMaterial = Unlit("NeonYellow", new Color(NeonYellow.r * 2.6f, NeonYellow.g * 2.6f, NeonYellow.b * 2.6f, 1f));   // HDR: светится
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        var c = go.GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
        var e = go.GetComponent<SceneEntrance>();
        if (e == null) e = go.AddComponent<SceneEntrance>();
        if (e.glow == null)
        {
            Transform lt = go.transform.Find("NeonLight");
            e.glow = lt != null ? lt.GetComponent<Light>() : null;
            if (e.glow == null)
            {
                e.glow = new GameObject("NeonLight").AddComponent<Light>();
                e.glow.transform.SetParent(go.transform, false);
            }
        }
        Light l = e.glow;
        l.type = LightType.Point;
        l.color = NeonYellow;
        l.range = 9f;
        l.intensity = e.glowIntensity;
        l.shadows = LightShadows.None;
        EditorUtility.SetDirty(go);
    }

    // ---------------------------------------------------------------- рыбы в небе

    static void BuildSkyFish(Transform root)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyFishTex);
        if (tex == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет картинки рыбы: " + SkyFishTex + " (tools/sprites/lvl2_sprites.py skyfish)");
            return;
        }
        NpcSetupTool.SetupTexture(SkyFishTex);
        Material mat = NpcSetupTool.BuildMaterial(tex, SkyFishMat);       // без освещения, вырезка, двусторонний
        mat.SetColor("_BaseColor", new Color(0.78f, 0.8f, 0.9f));      // чуть приглушить в ночном небе
        float aspect = (float)tex.height / tex.width;
        var flock = root.gameObject.AddComponent<SkyFish>();
        var rng = new System.Random(20261208);
        int n = 0;
        foreach (School sc in Schools)
            for (int i = 0; i < sc.count; i++, n++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "SkyFish_" + (n + 1);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                float len = sc.length * (0.8f + 0.4f * (float)rng.NextDouble());
                q.transform.localScale = new Vector3(len, len * aspect, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                flock.fish.Add(new SkyFish.Swimmer
                {
                    fish = q.transform,
                    center = sc.center,
                    radiusX = sc.rx * (0.85f + 0.3f * (float)rng.NextDouble()),
                    radiusZ = sc.rz * (0.85f + 0.3f * (float)rng.NextDouble()),
                    height = sc.height + (float)rng.NextDouble() * 4f - 2f,
                    speed = sc.speed * (0.9f + 0.2f * (float)rng.NextDouble()),
                    phase = i * 0.35f + (float)rng.NextDouble() * 0.2f,        // стайкой, друг за другом
                    clockwise = sc.clockwise,
                    bob = 0.8f + (float)rng.NextDouble() * 0.8f,
                    bobSpeed = 0.5f + (float)rng.NextDouble() * 0.4f,
                    wiggle = 6f + (float)rng.NextDouble() * 4f,
                    wiggleSpeed = 2.4f + (float)rng.NextDouble() * 1.2f,
                });
            }
        flock.Place(0f);
    }

    // ---------------------------------------------------------------- кот-луна

    static void BuildSkyMoon(Transform root)
    {
        // лунный свет -- со стороны луны (тени от неё)
        foreach (GameObject g in root.gameObject.scene.GetRootGameObjects())
            if (g.name == "Directional Light")
            {
                g.transform.rotation = Quaternion.LookRotation(-MoonDirection.normalized, Vector3.up);
                EditorUtility.SetDirty(g.transform);
            }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CatMoonTex);
        var shader = Shader.Find("BeerAndDragon/SkyMoon");
        if (tex == null || shader == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет картинки или шейдера луны: " + CatMoonTex + " (tools/sprites/lvl2_sprites.py catmoon)");
            return;
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(CatMoonTex);
        if (imp != null && (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp || !imp.mipmapEnabled))
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;                   // далёкий диск -- без мерцания
            imp.SaveAndReimport();
        }
        Material mat = MoonMaterial(CatMoonMat, shader, tex, false), mask = MoonMaterial(CatMoonMaskMat, shader, tex, true);

        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Cat Moon";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(root, false);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // маска -- тот же квад (дочерний, рисуется раньше): где луну ничто не закрывает
        var m = GameObject.CreatePrimitive(PrimitiveType.Quad);
        m.name = "Cat Moon Mask";
        Object.DestroyImmediate(m.GetComponent<Collider>());
        m.transform.SetParent(q.transform, false);
        var mr = m.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mask;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        var moon = q.AddComponent<SkyMoon>();
        moon.direction = MoonDirection;
        moon.distance = MoonDistance;
        moon.diameter = MoonDiameter;
        moon.Place(null);
        BuildDaylight(root, q, shader);                      // день после победы над Свинтусом: кот-солнце, голубое небо, ноты
    }

    // Материал луны (шейдер BeerAndDragon/SkyMoon): mask -- отметка в трафарете, где луна не закрыта (очередь 2498);
    // иначе -- цвет в отмеченных пикселях и поддельная глубина для дымки (2499). Оба -- после вырезки, до копии глубины.
    static Material MoonMaterial(string path, Shader shader, Texture2D tex, bool mask)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        mat.SetColor("_BaseColor", new Color(1.1f, 1.08f, 1.02f, 1f));   // чуть ярче ночного неба
        mat.SetFloat("_HazeDistance", MoonHaze);
        mat.SetFloat("_FakeDepth", mask ? 0f : 1f);
        mat.SetFloat("_StencilComp", (float)(mask ? CompareFunction.Always : CompareFunction.Equal));
        mat.SetFloat("_StencilPass", (float)(mask ? StencilOp.Replace : StencilOp.Zero));
        mat.SetFloat("_ZTest", (float)(mask ? CompareFunction.LessEqual : CompareFunction.Always));
        mat.SetFloat("_ZWrite", mask ? 0f : 1f);
        mat.SetFloat("_ColorMask", mask ? 0f : 15f);
        mat.renderQueue = (int)RenderQueue.AlphaTest + (mask ? 48 : 49);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- колонка-здание

    static void BuildBoombox(Transform root)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(BoomboxDir + "boombox.fbx");
        if (model == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет " + BoomboxDir + "boombox.fbx (tools/blender/boombox_to_fbx.py)");
            return;
        }
        root.localPosition = BoomboxSpot;
        root.localRotation = Quaternion.Euler(0f, 90f, 0f);           // лицом (-Z группы) -- к рельсам (-X)
        var body = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
        body.name = "BoomboxModel";
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // динамики модели смотрят в +Z -- развернуть к -Z
        body.transform.localScale = Vector3.one * BoomboxScale;
        Material shell = SurfaceTextures.Lit(Dir + "Lvl2_Boombox.mat", BoomboxTexture("boombox_diff.png"), new Color(0.9f, 0.88f, 0.92f), 0.3f);
        Material speakers = SurfaceTextures.Lit(Dir + "Lvl2_BoomboxSpeakers.mat", BoomboxTexture("boombox_speakers_diff.png"), new Color(0.9f, 0.88f, 0.92f), 0.2f);
        foreach (MeshRenderer r in body.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                Material was = r.sharedMaterials[i];
                mats[i] = was != null && was.name.Contains("speakers") ? speakers : shell;
            }
            r.sharedMaterials = mats;
        }
        // стены здания -- простой ящик (ручка сверху игроку недоступна)
        var col = new GameObject("BoomboxCollider").AddComponent<BoxCollider>();
        col.transform.SetParent(root, false);
        col.size = BoomboxSize;
        col.center = new Vector3(0f, BoomboxSize.y * 0.5f, 0f);
        // подсветка фасада снизу: тёплые прожекторы у подножия
        foreach (float sx in new[] { -1f, 1f })
        {
            var l = new GameObject("BoomboxFlood").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(sx * BoomboxSize.x * 0.3f, 0.6f, -BoomboxSize.z * 0.5f - 9f);
            l.transform.LookAt(root.TransformPoint(new Vector3(sx * BoomboxSize.x * 0.2f, BoomboxSize.y * 0.55f, -BoomboxSize.z * 0.5f)));
            l.type = LightType.Spot;
            l.spotAngle = 80f;
            l.innerSpotAngle = 45f;
            l.range = 50f;
            l.intensity = 260f;
            l.color = new Color(1f, 0.82f, 0.62f);
            l.shadows = sx < 0f ? LightShadows.Soft : LightShadows.None;
        }
    }

    // Текстура колонки: без повтора, пиксельная (PS1), 1024 px
    static Texture2D BoomboxTexture(string file)
    {
        string path = BoomboxDir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        if (imp.filterMode != FilterMode.Point || imp.wrapMode != TextureWrapMode.Clamp || imp.maxTextureSize != 1024)
        {
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 1024;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------------------------------------------------------------- холм с серой травой

    static void BuildHill(Transform root)
    {
        root.localPosition = HillCenter;
        Material grass = Grassy("HillGrass", SurfaceTextures.Load(Dir + "tex_grass_grey.png"), new Color(0.8f, 0.8f, 0.82f));
        var hill = new GameObject("HillMound", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        hill.transform.SetParent(root, false);
        Mesh mesh = HillMesh(3f);
        hill.GetComponent<MeshFilter>().sharedMesh = mesh;
        hill.GetComponent<MeshCollider>().sharedMesh = mesh;
        hill.GetComponent<MeshRenderer>().sharedMaterial = grass;
        CorridorTool.MarkGround(hill);

        var tufts = new GameObject("GreyGrass", typeof(MeshFilter), typeof(MeshRenderer));
        tufts.transform.SetParent(root, false);
        tufts.GetComponent<MeshFilter>().sharedMesh = TuftMesh(1100, 11);
        var tr = tufts.GetComponent<MeshRenderer>();
        tr.sharedMaterial = TuftMaterial();
        tr.shadowCastingMode = ShadowCastingMode.Off;
    }

    // Холм: сетка по кругу HillRadius (+ запас под землёй), высота HillY, UV -- метры / tile
    static Mesh HillMesh(float tile)
    {
        const int n = 64;
        float half = HillRadius + 1f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float x = -half + 2f * half * i / n, z = -half + 2f * half * j / n;
                float r = Mathf.Sqrt(x * x + z * z);
                float y = r >= HillRadius ? -0.05f - (r - HillRadius) * 0.2f : HillY(r);   // край чуть уходит в землю
                verts.Add(new Vector3(x, y, z));
                uvs.Add(new Vector2(x / tile, z / tile));
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
        var mesh = new Mesh { name = "HillMesh" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Пучки травы: по два скрещенных квадрата, по всему холму, кроме места под домом и прохода к двери
    static Mesh TuftMesh(int count, int seed)
    {
        var rng = new System.Random(seed);
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int k = 0; k < count; k++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = Mathf.Sqrt((float)rng.NextDouble()) * (HillRadius + 1.5f);
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            // дом -- 7.4 x 6.4 м, фасад к +X; от тропинки к двери -- протоптанная полоса без травы
            if (Mathf.Abs(x) < 3.9f && Mathf.Abs(z) < 4.2f) continue;
            if (x > 2.5f && Mathf.Abs(z - (PathZ - HillCenter.z)) < 1.3f) continue;
            float y = r >= HillRadius ? 0f : HillY(r);
            float w = 0.55f + (float)rng.NextDouble() * 0.4f, h = 0.4f + (float)rng.NextDouble() * 0.45f;
            float rot = (float)rng.NextDouble() * Mathf.PI;
            for (int q = 0; q < 2; q++)
            {
                float ang = rot + q * Mathf.PI * 0.5f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (w * 0.5f);
                var p = new Vector3(x, y - 0.03f, z);
                int b = verts.Count;
                verts.Add(p - dir); verts.Add(p + dir); verts.Add(p + dir + Vector3.up * h); verts.Add(p - dir + Vector3.up * h);
                for (int i = 0; i < 4; i++) norms.Add(Vector3.up);         // освещение как у земли, без тёмных изнанок
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
        }
        var mesh = new Mesh { name = "GreyGrassTufts" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material TuftMaterial()
    {
        string path = Dir + "Lvl2_GreyTuft.mat";
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "tex_tuft_grey.png");
        var imp = AssetImporter.GetAtPath(Dir + "tex_tuft_grey.png") as TextureImporter;
        if (imp != null && (imp.wrapMode != TextureWrapMode.Clamp || !imp.alphaIsTransparency))
        {
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "tex_tuft_grey.png");
        }
        Material m = SurfaceTextures.Lit(path, tex, new Color(0.85f, 0.85f, 0.87f), 0f);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.45f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- дом (на холме)

    static void BuildHouse(Transform root)
    {
        Material plaster = Sbs("Plaster", "plaster_beige", new Color(0.92f, 0.88f, 0.82f), 0.05f, 2.5f);
        Material timber = Sbs("Timber", "wood_timber", new Color(0.55f, 0.48f, 0.42f), 0.15f, 1f);
        Material roofM = Sbs("RoofTiles", "roof_red", new Color(0.72f, 0.66f, 0.66f), 0.15f, 1.5f);
        Material stone = Sbs("Stone", "stone_blocks", new Color(0.75f, 0.74f, 0.76f), 0.1f, 1f);
        Material glow = Unlit("WindowGlow", new Color(1f, 0.88f, 0.5f));
        Material door = Sbs("HouseDoor", "wood_dark", new Color(0.8f, 0.7f, 0.62f), 0.2f, 1.2f);
        root.localPosition = HouseSpot;
        root.localRotation = Quaternion.Euler(0f, -90f, 0f);           // фасад (локально -Z) -- к вокзалу (+X)
        float w = 7f, d = 6f, h = 3.2f;
        Block(root, "Foundation", new Vector3(0f, 0.1f, 0f), new Vector3(w + 0.3f, 0.6f, d + 0.3f), stone);
        Block(root, "WallBack", new Vector3(0f, h * 0.5f + 0.4f, d * 0.5f), new Vector3(w, h, 0.25f), plaster);
        Block(root, "WallL", new Vector3(-w * 0.5f, h * 0.5f + 0.4f, 0f), new Vector3(0.25f, h, d), plaster);
        Block(root, "WallR", new Vector3(w * 0.5f, h * 0.5f + 0.4f, 0f), new Vector3(0.25f, h, d), plaster);
        // фасад с дверью посередине
        float dw = 1.2f, dh = 2.2f;
        Block(root, "FrontL", new Vector3(-(w + dw) * 0.25f, h * 0.5f + 0.4f, -d * 0.5f), new Vector3((w - dw) * 0.5f, h, 0.25f), plaster);
        Block(root, "FrontR", new Vector3((w + dw) * 0.25f, h * 0.5f + 0.4f, -d * 0.5f), new Vector3((w - dw) * 0.5f, h, 0.25f), plaster);
        Block(root, "FrontTop", new Vector3(0f, 0.4f + dh + (h - dh) * 0.5f, -d * 0.5f), new Vector3(dw, h - dh, 0.25f), plaster);
        Block(root, "Door", new Vector3(0f, 0.4f + dh * 0.5f, -d * 0.5f + 0.02f), new Vector3(dw, dh, 0.08f), door);
        Block(root, "Step", new Vector3(0f, 0.15f, -d * 0.5f - 0.4f), new Vector3(1.8f, 0.3f, 0.6f), stone);
        // фахверк: брусья по углам и поясом
        foreach (float x in new[] { -w * 0.5f, w * 0.5f })
            foreach (float zz in new[] { -d * 0.5f, d * 0.5f })
                Block(root, "Post", new Vector3(x, h * 0.5f + 0.4f, zz), new Vector3(0.32f, h, 0.32f), timber, false);
        Block(root, "BeltFront", new Vector3(0f, 0.4f + h, -d * 0.5f - 0.03f), new Vector3(w + 0.3f, 0.25f, 0.3f), timber, false);
        Block(root, "BeltBack", new Vector3(0f, 0.4f + h, d * 0.5f + 0.03f), new Vector3(w + 0.3f, 0.25f, 0.3f), timber, false);
        // окна с тёплым светом
        foreach (float x in new[] { -2.2f, 2.2f })
        {
            Block(root, "Window", new Vector3(x, 2f, -d * 0.5f - 0.15f), new Vector3(1.1f, 1.1f, 0.04f), glow, false);
            Block(root, "WindowBarH", new Vector3(x, 2f, -d * 0.5f - 0.18f), new Vector3(1.2f, 0.07f, 0.05f), timber, false);
            Block(root, "WindowBarV", new Vector3(x, 2f, -d * 0.5f - 0.18f), new Vector3(0.07f, 1.2f, 0.05f), timber, false);
            Block(root, "Sill", new Vector3(x, 1.4f, -d * 0.5f - 0.22f), new Vector3(1.4f, 0.08f, 0.2f), timber, false);
        }
        Block(root, "SideWindow", new Vector3(w * 0.5f + 0.15f, 2f, 0f), new Vector3(0.05f, 1.1f, 1.1f), glow, false);
        var inside = new GameObject("WindowLight").AddComponent<Light>();
        inside.transform.SetParent(root, false);
        inside.transform.localPosition = new Vector3(0f, 1.6f, -d * 0.5f - 2.6f);
        inside.type = LightType.Point;
        inside.color = new Color(1f, 0.72f, 0.4f);
        inside.range = 8f;
        inside.intensity = 2.2f;
        // двускатная крыша и труба
        float rh = 2.4f, top = 0.4f + h;
        float slope = Mathf.Sqrt((w * 0.5f + 0.5f) * (w * 0.5f + 0.5f) + rh * rh);
        float ang = Mathf.Atan2(rh, w * 0.5f + 0.5f) * Mathf.Rad2Deg;
        foreach (float sx in new[] { -1f, 1f })
        {
            var rp = Block(root, "Roof", new Vector3(sx * (w * 0.25f + 0.25f), top + rh * 0.5f, 0f), new Vector3(slope, 0.18f, d + 0.9f), roofM);
            rp.transform.localRotation = Quaternion.Euler(0f, 0f, -sx * ang);
        }
        for (int i = 0; i < 2; i++)                    // фронтоны -- ступеньками (PS1)
        {
            float zz = i == 0 ? -d * 0.5f : d * 0.5f;
            for (int k = 0; k < 4; k++)
            {
                float ww = w * (1f - (k + 0.5f) / 4f);
                Block(root, "Gable", new Vector3(0f, top + rh * k / 4f + rh / 8f, zz), new Vector3(ww, rh / 4f, 0.22f), plaster, false);
            }
        }
        Block(root, "Chimney", new Vector3(2f, top + rh + 0.2f, 1.2f), new Vector3(0.7f, 2.2f, 0.7f), stone);
        Patch(root, FogMaterial(), "ChimneySmoke", new Vector3(2f, top + rh + 1.4f, 1.2f), new Vector2(0.8f, 0.8f), 22, 5f,
              new Vector2(0.2f, 1.8f), new Vector2(0.35f, 0.8f));
    }

    // ---------------------------------------------------------------- край уровня: стены и туман

    static void BuildEdge(Transform walls, Transform fogRoot)
    {
        GameObject wallPrefab = InvisibleWallTool.BuildPrefab();
        Rect a = Area;
        // стена толщиной 1 м -- снаружи площадки, внутренняя грань ровно по краю
        Vector3[] pos =
        {
            new Vector3(a.center.x, -2f, a.yMin - 0.5f), new Vector3(a.center.x, -2f, a.yMax + 0.5f),
            new Vector3(a.xMin - 0.5f, -2f, a.center.y), new Vector3(a.xMax + 0.5f, -2f, a.center.y),
        };
        for (int i = 0; i < 4; i++)
        {
            var w = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, walls);
            w.name = "Wall_" + i;
            bool alongX = i < 2;
            w.transform.position = pos[i];
            w.transform.rotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
            w.transform.localScale = new Vector3((alongX ? a.width : a.height) + 2f, InvisibleWallTool.ExtraHeight + 2f, 1f);
        }

        var fog = fogRoot.gameObject.AddComponent<EdgeFog>();
        fog.area = a;
        fog.fadeDistance = EdgeFade;
        fog.teleportBack = TeleportBack;
        fog.groundMask = 1 << LayerMask.NameToLayer("Ground");
        // у самого края туман стоит стеной (не расходится)
        Material m = FogMaterial();
        const float band = 9f;
        FogPatch[] edges =
        {
            Patch(fogRoot, m, "EdgeFog_S", new Vector3(a.center.x, 0f, a.yMin + band * 0.5f), new Vector2(a.width, band), 31, 0.2f, new Vector2(0.3f, 2.4f), new Vector2(2f, 3.6f)),
            Patch(fogRoot, m, "EdgeFog_N", new Vector3(a.center.x, 0f, a.yMax - band * 0.5f), new Vector2(a.width, band), 32, 0.2f, new Vector2(0.3f, 2.4f), new Vector2(2f, 3.6f)),
            Patch(fogRoot, m, "EdgeFog_W", new Vector3(a.xMin + band * 0.5f, 0f, a.center.y), new Vector2(band, a.height - band * 2f), 33, 0.2f, new Vector2(0.3f, 2.4f), new Vector2(2f, 3.6f)),
            Patch(fogRoot, m, "EdgeFog_E", new Vector3(a.xMax - band * 0.5f, 0f, a.center.y), new Vector2(band, a.height - band * 2f), 34, 0.2f, new Vector2(0.3f, 2.4f), new Vector2(2f, 3.6f)),
        };
        foreach (FogPatch p in edges) p.dissolve = false;
    }

    // ---------------------------------------------------------------- Тесерик

    static void PlaceTesserik(Transform group)
    {
        GameObject prefab = BuildTesserikPrefab();
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        go.transform.localPosition = TesserikSpot;

        // точка камеры для диалога: колонка-здание целиком, чуть снизу
        var shot = new GameObject("Shot_Boombox").AddComponent<DialogueCameraShot>();
        shot.id = BoomboxShotId;
        shot.transform.SetParent(group, false);
        shot.transform.position = BoomboxShotPos;
        shot.transform.rotation = Quaternion.LookRotation(BoomboxSpot + new Vector3(0f, BoomboxSize.y * 0.45f, 0f) - BoomboxShotPos);
    }

    // НПС уровня: Тесерик на перроне (и точка камеры на колонку), Арлекино у дома (и точка камеры на класс йоги)
    static void BuildNpcs(Transform group)
    {
        PlaceTesserik(group);
        PlaceHarlequin(group);
        var shot = new GameObject("Shot_Yoga").AddComponent<DialogueCameraShot>();
        shot.id = YogaShotId;
        shot.transform.SetParent(group, false);
        shot.transform.position = YogaShotPos;
        shot.transform.rotation = Quaternion.LookRotation(YogaCenter + new Vector3(0f, 0.8f, 0f) - YogaShotPos);
    }

    // Диалог по тексту из «диалог.docx»: нет ассета -- создать; есть, но старый (stale) -- переписать заново
    static Dialogue EnsureDocDialogue(string path, System.Action<Dialogue> fill, System.Func<Dialogue, bool> stale)
    {
        Dialogue d = NpcSetupTool.EnsureDialogue(path, fill);
        if (stale(d))
        {
            fill(d);
            NpcSetupTool.LinkVoices(d);
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
        }
        return d;
    }

    // Арлекино -- картинка-спрайт с разговором; HarlequinMood: обида (грамота, крик, пинок) и вечеринка
    static void PlaceHarlequin(Transform group)
    {
        Dialogue d = EnsureDocDialogue(HarlequinDialoguePath, FillHarlequinDialogue, x => x.Find("yell") == null);
        GameObject prefab = NpcSetupTool.BuildSpriteNpc("Npc_Harlequin", HarlequinTex, HarlequinMat, HarlequinHeight, 0.5f, d, HarlequinPrefabPath);
        if (prefab == null) return;
        var npc = prefab.GetComponent<DialogueNpc>();
        npc.voicePitch = 1.3f;
        npc.swayAngle = 3.5f;
        npc.talkDistance = 3.5f;
        npc.promptText = "[E] Поговорить с Арлекино";
        npc.screamText = "ДЗЫНЬ-ДЗЫНЬ!!!";
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        go.transform.localPosition = HarlequinSpot;

        var mood = go.AddComponent<HarlequinMood>();
        mood.gramota = GramotaItem();
        Transform house = FindRoot(group.gameObject.scene, "House");
        if (house != null)
        {
            mood.house = house;
            var wins = new List<Renderer>();
            foreach (Transform t in house.GetComponentsInChildren<Transform>(true))
            {
                if ((t.name == "Window" || t.name == "SideWindow") && t.GetComponent<Renderer>() != null) wins.Add(t.GetComponent<Renderer>());
                if (t.name == "WindowLight") mood.windowLight = t.GetComponent<Light>();
            }
            mood.windows = wins.ToArray();
        }
    }

    // «Диалог с Арлекино, первая встреча» и «после помощи его друзьям» из «диалог.docx». Исправлено:
    // в документе у реплик буква «Т» (скопировано у Тесерика) -- это Арлекино; «Ну и где они?» ведёт к 4 («Они вон там»),
    // а «А они нам точно нужны?» -- к 3 («На что ты намекаешь?») (в документе наоборот); у 4-й пустой ответ «4)» убран.
    // С условиями (с них начинается разговор): yell -- обиделся (дальше -- пинок, HarlequinMood), party -- друзья
    // освободились, «Заходи скорее» (после неё с ним не поговорить, вход в дом открыт), 4 -- уже согласился позвать друзей.
    public static void FillHarlequinDialogue(Dialogue d)
    {
        d.speaker = "Арлекино";
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Привет! Не хочешь попасть на НЕВЕРОЯТНУЮ вечеринку? На самую лучшую вечеринку самого Арлекино?", null,
                              ("Да!", "2"), ("Откажусь, пожалуй.", "end")),
            NpcSetupTool.Line("2", "ОТЛИЧНО! Однако на вечеринке должно быть больше двух человек. Не мог бы ты пригласить моих КРУТЫХ друзей?", null,
                              ("Ну и где они?", "4"), ("А они нам точно нужны ( ͡° ͜ʖ ͡°)?", "3")),
            NpcSetupTool.Line("3", "НА ЧТО ТЫ НАМЕКАЕШЬ, ВАРВАР??? ТЫ ЧТО, ХОЧЕШЬ СКАЗАТЬ, ЧТО МОИ ДРУЗЬЯ НЕ КРУТЫЕ?", null,
                              ("Боже, прости, я просто пошутил... Где твои кенты тусуются?", "4"), ("НЕ ОРИ НА МЕНЯ!", "5"),
                              ("Да кто твоих друзей знает?", "6")),
            NpcSetupTool.Line("4", "Рад, что ты решил помочь! Они вон там! Они обещали притащить музыку.", ""),
            NpcSetupTool.Line("5", "Я ТУТ ОРУ??? А ТЫ ВАРВАР БЕЗ МАНЕР, СКОТИНА БЕЗРОГАЯ! МАТЬ ТВОЮ В КИНО ВОДИЛ!", null,
                              ("«МАТЬ МОЮ В КИНО ВОДИЛ»??? И ТЫ ЕЩЁ О МАНЕРАХ ЧТО-ТО ГОВОРИШЬ??? САМ-ТО НЕ ЛУЧШЕ ПЕСКАРЯ В НЕБЕ!", "7"),
                              ("ДА ПОШЁЛ ТЫ!", "end")),
            NpcSetupTool.Line("6", "Вижу, ты не местный и совсем не наслышан о нашей СВАГЕ. Мои кенты -- самые лютые заводилы в радиусе 14703054 км!", null,
                              ("Убедил. Где они?", "4"), ("Это, конечно, всё круто, но меня ждут дела, сори.", "end")),
            NpcSetupTool.Line("7", "ТАК ЗНАЕШЬ ЧТО? ТЫ НЕ ПРИГЛАШЁН. ТЫ ПОЗОРНИК. НА БУМАГУ!", ""),
            NpcSetupTool.Line("end", "Бай-бай, амиго!", ""),
            NpcSetupTool.Line("yell", "ПШЁЛ ОТСЮДА!", ""),
            NpcSetupTool.Line("party", "Вот и ты! Заходи скорее, все уже в сборе!", ""),
        };
        // порядок важен: из реплик с условием берётся первая подходящая
        d.lines.Insert(0, Take(d, "yell"));
        d.lines.Insert(1, Take(d, "party"));
        Dialogue.Line l4 = d.Find("4");
        l4.cameraShot = YogaShotId;
        l4.condition = HarlequinMood.Asked + ",!" + HarlequinMood.FriendsFree;
        l4.setFlag = HarlequinMood.Asked;
        d.Find("yell").condition = HarlequinMood.Insulted;
        d.Find("party").condition = HarlequinMood.FriendsFree;
        d.Find("party").setFlag = HarlequinMood.Party;
        Dialogue.Line l7 = d.Find("7");
        l7.setFlag = HarlequinMood.Insulted;
        l7.picture = null;           // грамоту показывает экран особого предмета после разговора (HarlequinMood) -- один раз
    }

    static Dialogue.Line Take(Dialogue d, string id)
    {
        Dialogue.Line l = d.Find(id);
        d.lines.Remove(l);
        return l;
    }

    // Грамота «Почётный идиот»: картинка (на экране -- в разговоре, в инвентаре -- значок) и сюжетный предмет
    static Texture2D GramotaTexture()
    {
        var imp = AssetImporter.GetAtPath(GramotaTex) as TextureImporter;
        if (imp == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет картинки грамоты: " + GramotaTex + " (tools/sprites/lvl2_sprites.py gramota)");
            return null;
        }
        if (imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(GramotaTex);
    }

    public static ItemDefinition GramotaItem()
    {
        GramotaTexture();
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(GramotaItemPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(item, GramotaItemPath);
        }
        item.displayName = "Грамота «Почётный идиот»";
        item.description = "Вручена лично Арлекино: «За выдающиеся достижения в области бессмысленных поступков и абсурдных решений». На вечеринку не приглашён.";
        item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(GramotaTex);
        item.kind = ItemDefinition.ItemKind.Quest;
        item.maxStack = 1;
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssets();
        return item;
    }

    // ---------------------------------------------------------------- класс йоги

    // Друзья Арлекино на ковриках (YogaFriend: на E -- надпись вместо разговора), Лимон на подставке (DialogueNpc), тёплый свет
    static void BuildYoga(Transform root)
    {
        GeneratedAssets.EnsureFolder(YogaClassDir.TrimEnd('/'));
        for (int r = 0; r < YogaRows.Length; r++)
            for (int i = 0; i < YogaRows[r].Length; i++)
            {
                YogaSeat seat = YogaRows[r][i];
                Vector3 at = YogaSeatSpot(r, i, YogaRows[r].Length);
                Material mat = Mat("YogaMat_" + (r * 7 + i) % YogaMatColors.Length, YogaMatColors[(r * 7 + i) % YogaMatColors.Length], 0.1f);
                Block(root, "Mat_" + seat.name, at + new Vector3(0f, 0.015f, 0f), new Vector3(0.95f, 0.03f, 1.9f), mat, false);
                GameObject friend = YogaFriendObject(seat, (r * 7 + i) * 1.3f);
                if (friend == null) continue;
                friend.transform.SetParent(root, false);
                friend.transform.localPosition = at + new Vector3(0f, 0.03f, 0f);
            }

        Vector3 lemonAt = YogaLemonSpot;
        GameObject podium = Cyl(root, "LemonPodium", new Vector3(lemonAt.x, YogaPodiumHeight * 0.5f, lemonAt.z),
            new Vector3(1.6f, YogaPodiumHeight * 0.5f, 1.6f), Mat("YogaPodium", new Color(0.55f, 0.42f, 0.25f), 0.2f), false);
        podium.AddComponent<BoxCollider>().size = new Vector3(0.8f, 2f, 0.8f);   // низкий цилиндр: капсула стала бы шаром
        Dialogue d = EnsureDocDialogue(YogaLemonDialoguePath, FillYogaLemonDialogue, x => x.Find("wait") == null);
        GameObject prefab = NpcSetupTool.BuildSpriteNpc("Npc_YogaLemon", YogaLemonTex, YogaLemonMat, YogaLemonHeight, 0.45f, d, YogaLemonPrefabPath);
        if (prefab != null)
        {
            var npc = prefab.GetComponent<DialogueNpc>();
            npc.voicePitch = 0.85f;
            npc.swayAngle = 2.5f;
            npc.talkDistance = YogaLemonTalk;
            npc.promptText = "[E] Поговорить с Григорием Лепсом-Линовым";
            npc.screamText = "ОМ-М-М-М!!!";
            SetLemonLock(npc);
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.localPosition = lemonAt;
        }

        var lamp = new GameObject("YogaLight").AddComponent<Light>();      // тёплый «лимонный» свет над классом
        lamp.transform.SetParent(root, false);
        lamp.transform.localPosition = YogaCenter + new Vector3(0f, 7f, -3f);
        lamp.type = LightType.Point;
        lamp.range = 20f;
        lamp.intensity = 28f;
        lamp.color = new Color(1f, 0.9f, 0.55f);
        lamp.shadows = LightShadows.Soft;

        // пустой коврик игрока у мастера: загорается, когда мастер позвал (YogaClass), на нём -- мини-игра (YogaMiniGame)
        Vector3 pm = PlayerMatSpot;
        GameObject playerMat = Block(root, "Mat_Player", pm + new Vector3(0f, 0.015f, 0f), new Vector3(0.95f, 0.03f, 1.9f),
            Unlit("YogaMatPlayer", new Color(1f, 0.88f, 0.2f)), false);
        var matGlow = new GameObject("MatGlow").AddComponent<Light>();
        matGlow.transform.SetParent(root, false);
        matGlow.transform.localPosition = pm + new Vector3(0f, 1.2f, 0f);
        matGlow.type = LightType.Point;
        matGlow.range = 4f;
        matGlow.color = new Color(1f, 0.85f, 0.3f);
        matGlow.shadows = LightShadows.None;
        matGlow.enabled = false;
        var yoga = root.gameObject.AddComponent<YogaClass>();
        yoga.mat = playerMat.transform;
        yoga.glow = matGlow;
        yoga.lemonPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(YogaLemonTex);   // мастер в углу экрана мини-игры
        var shot = new GameObject("Shot_YogaMat").AddComponent<DialogueCameraShot>();
        shot.id = YogaMatShotId;
        shot.transform.SetParent(root, false);
        Vector3 eye = pm + new Vector3(-1.6f, 2.4f, 3.4f);
        shot.transform.localPosition = eye;
        shot.transform.localRotation = Quaternion.LookRotation(pm - eye);
    }

    // Комната Арлекино: пол, стены, потолок; на задней стене окно с картинкой и звезда, у левой стены -- лестница,
    // справа спереди -- синий стол; свет тёплый, над танцполом -- зеркальный шар и цветные прожекторы.
    // Гости -- по эллипсу вокруг танцпола. На корне -- HarlequinParty и вызов скейта (SkateSummoner)
    static void BuildHarlequinRoom(Transform root)
    {
        GeneratedAssets.EnsureFolder(RoomDir.TrimEnd('/'));
        Texture2D wallTex = RoomTexture("wall.png"), floorTex = RoomTexture("floor.png"), winTex = RoomTexture("window.png");
        Material wall = Tex("RoomWall", wallTex, new Vector2(3f, 1.5f), 0.05f);
        Material floor = Tex("RoomFloor", floorTex, new Vector2(3f, 2f), 0.1f);
        Material window = Tex("RoomWindow", winTex, Vector2.one, 0f, true);
        Material dark = Mat("RoomDark", new Color(0.16f, 0.14f, 0.13f), 0.2f);
        Material frame = Mat("RoomFrame", new Color(0.3f, 0.22f, 0.15f), 0.1f);
        Material blue = Mat("RoomTable", new Color(0.12f, 0.27f, 0.7f), 0.25f);
        Material chrome = Mat("RoomMirrorBall", new Color(0.85f, 0.85f, 0.9f), 0.95f);
        Vector3 o = RoomOrigin;
        float hw = RoomW * 0.5f, hd = RoomD * 0.5f, t = 0.5f;

        GameObject f = Block(root, "Floor", o + new Vector3(0f, -t * 0.5f, 0f), new Vector3(RoomW + t * 2f, t, RoomD + t * 2f), floor);
        f.layer = LayerMask.NameToLayer("Ground");
        Block(root, "Ceiling", o + new Vector3(0f, RoomH + t * 0.5f, 0f), new Vector3(RoomW + t * 2f, t, RoomD + t * 2f), wall);
        Block(root, "WallBack", o + new Vector3(0f, RoomH * 0.5f, hd + t * 0.5f), new Vector3(RoomW + t * 2f, RoomH, t), wall);
        Block(root, "WallFront", o + new Vector3(0f, RoomH * 0.5f, -hd - t * 0.5f), new Vector3(RoomW + t * 2f, RoomH, t), wall);
        Block(root, "WallLeft", o + new Vector3(-hw - t * 0.5f, RoomH * 0.5f, 0f), new Vector3(t, RoomH, RoomD), wall);
        Block(root, "WallRight", o + new Vector3(hw + t * 0.5f, RoomH * 0.5f, 0f), new Vector3(t, RoomH, RoomD), wall);

        // окно в нише: рама и картинка неба (Unlit -- светится, как день за окном)
        Vector3 win = o + new Vector3(3.2f, 4.2f, hd - 0.02f);
        Frame(root, "WindowFrame", win + new Vector3(0f, 0f, -0.06f), new Vector2(1.7f, 2.2f), 0.14f, frame);
        GameObject pic = Prim(PrimitiveType.Quad, root, "WindowPicture", win, new Vector3(1.5f, 2f, 1f), window, false);
        pic.transform.rotation = Quaternion.identity;                     // лицевая сторона -- к -Z, в комнату
        var sky = new GameObject("WindowLight").AddComponent<Light>();
        sky.transform.SetParent(root, false);
        sky.transform.position = win + new Vector3(0f, 0f, -1f);
        sky.type = LightType.Point;
        sky.range = 5f;
        sky.intensity = 3f;
        sky.color = new Color(0.55f, 0.7f, 1f);

        // чёрная звезда справа от окна
        string starPath = RoomDir + "star.png";
        NpcSetupTool.SetupTexture(starPath);
        Material starMat = NpcSetupTool.BuildMaterial(AssetDatabase.LoadAssetAtPath<Texture2D>(starPath), RoomDir + "star.mat");
        Prim(PrimitiveType.Quad, root, "Star", o + new Vector3(4.9f, 4.7f, hd - 0.03f), new Vector3(0.95f, 0.95f, 1f), starMat, false);

        // лестница у левой стены, прислонена к задней
        Transform ladder = Group(root, "Ladder", o + new Vector3(-5.6f, 0f, 3.6f));
        ladder.localRotation = Quaternion.Euler(17f, 0f, 0f);             // верх -- к задней стене (+Z)
        const float ladderH = 4.8f;
        Block(ladder, "RailL", new Vector3(-0.28f, ladderH * 0.5f, 0f), new Vector3(0.07f, ladderH, 0.07f), dark, false);
        Block(ladder, "RailR", new Vector3(0.28f, ladderH * 0.5f, 0f), new Vector3(0.07f, ladderH, 0.07f), dark, false);
        for (int i = 0; i < 11; i++)
            Block(ladder, "Rung" + i, new Vector3(0f, 0.35f + i * 0.42f, 0f), new Vector3(0.56f, 0.05f, 0.05f), dark, false);

        // синий стол справа спереди
        Vector3 table = o + new Vector3(4.6f, 0f, -2.8f);
        Block(root, "TableTop", table + new Vector3(0f, 1f, 0f), new Vector3(2.6f, 0.12f, 1.6f), blue);
        foreach (Vector2 l in new[] { new Vector2(-1.15f, -0.68f), new Vector2(1.15f, -0.68f), new Vector2(-1.15f, 0.68f), new Vector2(1.15f, 0.68f) })
            Block(root, "TableLeg", table + new Vector3(l.x, 0.47f, l.y), new Vector3(0.12f, 0.94f, 0.12f), blue, false);

        // свет: тёплый общий и крутящиеся цветные прожекторы с зеркальным шаром
        var warm = new GameObject("RoomLight").AddComponent<Light>();
        warm.transform.SetParent(root, false);
        warm.transform.position = o + new Vector3(0f, RoomH - 0.6f, -1f);
        warm.type = LightType.Point;
        warm.range = 16f;
        warm.intensity = 14f;
        warm.color = new Color(1f, 0.86f, 0.62f);
        warm.shadows = LightShadows.Soft;
        Transform rig = Group(root, "DiscoRig", o + new Vector3(0f, RoomH - 0.9f, 0f));
        Sphere(rig, "MirrorBall", Vector3.zero, 0.6f, chrome);
        var discos = new List<Light>();
        for (int i = 0; i < 4; i++)
        {
            var l = new GameObject("Disco" + i).AddComponent<Light>();
            l.transform.SetParent(rig, false);
            float a = i * 90f;
            l.transform.localRotation = Quaternion.Euler(62f, a, 0f);
            l.type = LightType.Spot;
            l.spotAngle = 38f;
            l.range = 14f;
            l.intensity = 30f;
            l.color = HarlequinMood.PartyColor(0f, i, 0.6f);
            discos.Add(l);
        }

        // гости: Арлекино у задней стены, дальше его друзья по кругу
        int count = PartyGuests.Length + 1;
        PartyGuest(root, "Guest_Harlequin", HarlequinTex, HarlequinMat, 2.9f, GuestSpot(0, count), 0f);
        for (int i = 0; i < PartyGuests.Length; i++)
        {
            string name = PartyGuests[i];
            float h = 1.5f;
            foreach (YogaSeat[] row in YogaRows) foreach (YogaSeat seat in row) if (seat.name == name) h = seat.height;
            PartyGuest(root, "Guest_" + name, YogaClassDir + name + ".png", YogaClassDir + name + ".mat", h, GuestSpot(i + 1, count), i * 0.37f);
        }

        Transform spot = Group(root, "DanceSpot", o);
        spot.rotation = Quaternion.LookRotation(Vector3.back);              // рыцарь -- лицом к передней стене
        var party = root.gameObject.AddComponent<HarlequinParty>();
        party.danceSpot = spot;
        party.discoRig = rig;
        party.discoLights = discos.ToArray();
        party.music = PartyTrack();
        party.musicBpm = PartyMusicBpm;
        party.musicOffset = PartyMusicOffset;
        var summon = root.gameObject.AddComponent<SkateSummoner>();
        summon.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkatePrefab);
    }

    // Трек вечеринки: Patrick Sébastien -- «Toc toc» (прислал автор). Темп и первая сильная доля измерены
    // по огибающей громкости (автокорреляция за всю песню): 165.0 BPM, доля на 0.32 с -- по ним танцуют все.
    public const string PartyMusic = RoomDir + "toc_toc.mp3";
    public const float PartyMusicBpm = 165f, PartyMusicOffset = 0.32f;

    static AudioClip PartyTrack()
    {
        var imp = AssetImporter.GetAtPath(PartyMusic) as AudioImporter;
        if (imp == null) return null;
        AudioImporterSampleSettings st = imp.defaultSampleSettings;
        if (st.loadType != AudioClipLoadType.CompressedInMemory || imp.loadInBackground != true)
        {
            st.loadType = AudioClipLoadType.CompressedInMemory;   // 3.5 мин: распаковывать целиком незачем
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = 0.6f;
            imp.defaultSampleSettings = st;
            imp.loadInBackground = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(PartyMusic);
    }

    static Texture2D RoomTexture(string file)
    {
        string path = RoomDir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null && (imp.textureCompression != TextureImporterCompression.Uncompressed || imp.filterMode != FilterMode.Point))
        {
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Гость вечеринки: картинка-спрайт высотой height на полу (низ -- на полу), прыгает в такт (PartyDancer)
    static void PartyGuest(Transform root, string name, string texPath, string matPath, float height, Vector3 at, float phase)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет картинки гостя вечеринки: " + texPath);
            return;
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            NpcSetupTool.SetupTexture(texPath);
            mat = NpcSetupTool.BuildMaterial(tex, matPath);
        }
        var g = new GameObject(name);
        g.transform.SetParent(root, false);
        g.transform.position = at;
        var quad = Prim(PrimitiveType.Quad, g.transform, "Sprite", new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(height * tex.width / tex.height, height, 1f), mat, false);
        quad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        var d = g.AddComponent<PartyDancer>();
        d.sprite = quad.transform;
        d.phase = phase;
        d.hop = 0.18f + 0.1f * Mathf.Repeat(phase * 3.1f, 1f);
    }

    // Друг Арлекино: квадрат-картинка высотой seat.height (низ -- на коврике), капсула, YogaFriend с позой
    static GameObject YogaFriendObject(YogaSeat seat, float phase)
    {
        string texPath = YogaClassDir + seat.name + ".png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет картинки друга Арлекино: " + texPath + " (tools/sprites/lvl2_sprites.py yoga)");
            return null;
        }
        NpcSetupTool.SetupTexture(texPath);
        Material mat = NpcSetupTool.BuildMaterial(tex, YogaClassDir + seat.name + ".mat");
        var root = new GameObject("Yoga_" + seat.name);
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.radius = 0.3f;
        capsule.height = Mathf.Max(seat.height, 0.6f);
        capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        quad.transform.localScale = new Vector3(seat.height * tex.width / tex.height, seat.height, 1f);
        quad.transform.localPosition = new Vector3(0f, seat.height * 0.5f, 0f);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;
        var friend = root.AddComponent<YogaFriend>();
        friend.sprite = quad.transform;
        friend.pose = seat.pose;
        friend.phase = phase;
        return root;
    }

    // Лимон медитирует, пока Арлекино не попросил позвать друзей (флаг harlequin_asked): с ним не заговорить
    public const string LemonCondition = HarlequinMood.Asked;
    public const string LemonLockedPrompt = "Григорий Лепс-Линов в глубокой медитации. Не отвлекать.";

    static void SetLemonLock(DialogueNpc npc)
    {
        npc.requiredFlag = LemonCondition;
        npc.lockedPrompt = LemonLockedPrompt;
    }

    // Старая заглушка задания (кубик «Починить музыку» у дома Арлекино) -- убрать: задание теперь настоящее
    public const string TaskStubName = "TaskStub_Music";

    static int RemoveTaskStub(UnityEngine.SceneManagement.Scene s)
    {
        int n = 0;
        foreach (GameObject g in s.GetRootGameObjects())
            if (g.name == TaskStubName) { Object.DestroyImmediate(g); n++; }
        return n;
    }

    // Задача lvl2quests: на готовом Lvl2 убрать заглушку и закрыть Лимона до задания Арлекино (остальное -- как есть)
    public static void ApplyQuestsOnly()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(YogaLemonPrefabPath);
        DialogueNpc lemon = prefab != null ? prefab.GetComponent<DialogueNpc>() : null;
        if (lemon != null)
        {
            SetLemonLock(lemon);
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
        }
        int removed = 0;
        CorridorTool.EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            removed = RemoveTaskStub(s);
            foreach (GameObject g in s.GetRootGameObjects())
                foreach (DialogueNpc n in g.GetComponentsInChildren<DialogueNpc>(true))
                    if (n.name.StartsWith("Npc_YogaLemon")) SetLemonLock(n);
            EditorSceneManager.MarkSceneDirty(s);
        });
        Debug.Log($"[BeerAndDragon] Второй уровень: заглушка задания убрана ({removed}), Лимон -- после задания Арлекино");
    }

    // «Разговор с Григорием Лепсом-Линовым» из «диалог.docx» (мастер йоги -- лимон на подставке).
    // 3 -- камера на пустой коврик у мастера, коврик загорается (флаг yoga_mat_ready, YogaClass); дальше разговор
    // начинается с «Жду тебя на коврике», после занятия (yoga_done) -- с прощания. «Конец» -- реплика end.
    public static void FillYogaLemonDialogue(Dialogue d)
    {
        d.speaker = "Григорий Лепс-Линов";
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("wait", "Жду тебя на коврике.", ""),
            NpcSetupTool.Line("done", "टाटा", ""),
            NpcSetupTool.Line("1", "ОООООООММММ...", null, ("Кхэ-кхэ.", "2"), ("Привет!", "2")),
            NpcSetupTool.Line("2", "Привет! Не хочешь раскрыть чакры на моих занятиях по йоге?", null,
                              ("Звучит интересно.", "3"),
                              ("Спасибо за предложение, но мне нужно позвать кентов Арлекино, он их ждёт.", "4"),
                              ("Я подумаю над этим.", "end")),
            NpcSetupTool.Line("3", "Я вижу, у тебя раскрыты некоторые чакры, но ты явно способен на большее. Пройди к этому коврику, " +
                                   "и я покажу тебе, как раскрыться духовно и физически. А после этого и ты, и друзья Арлекино " +
                                   "пойдёте по своим делам -- как раз занятие закончится.", ""),
            NpcSetupTool.Line("4", "К сожалению, так не выйдет: они в глубокой медитации, их нельзя сейчас отвлекать. " +
                                   "Ты можешь присоединиться к ним -- тогда время пролетит быстрее.", null,
                              ("Ну давай попробуем. Что делать?", "3"), ("А через сколько они закончат медитировать?", "5")),
            NpcSetupTool.Line("5", "Тебе повезло: у нас сегодня короткий урок, всего 1000 лет вместо обычных 10000.", null,
                              ("Боюсь, у меня нет столько времени.", "6"), ("Пойду, пожалуй.", "end")),
            NpcSetupTool.Line("6", "Если хочешь поскорее, можешь помедитировать с нами -- и время пролетит быстрее.", null,
                              ("Ну давай.", "3"), ("Откажусь, пожалуй.", "end")),
            NpcSetupTool.Line("end", "टाटा", ""),
        };
        d.Find("wait").condition = YogaClass.MatReady + ",!" + YogaClass.Done;
        d.Find("done").condition = YogaClass.Done;
        Dialogue.Line l3 = d.Find("3");
        l3.cameraShot = YogaMatShotId;
        l3.setFlag = YogaClass.MatReady;
    }

    // Тесерик -- целиком спрайт (всегда к камере): лист кадров, тессеракт крутится в 4D, ноги стоят; DialogueNpc
    public static GameObject BuildTesserikPrefab()
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetTex);
        if (tex == null)
        {
            Debug.LogError("[BeerAndDragon] Нет листа кадров Тесерика: " + SheetTex + " (tools/sprites/lvl2_sprites.py)");
            return null;
        }
        NpcSetupTool.SetupTexture(SheetTex);
        var imp = (TextureImporter)AssetImporter.GetAtPath(SheetTex);
        if (imp.maxTextureSize < 2048 || imp.filterMode != FilterMode.Point)
        {
            imp.maxTextureSize = 2048;                 // лист 1536 px -- не ужимать
            imp.filterMode = FilterMode.Point;
            imp.SaveAndReimport();
        }
        Material mat = NpcSetupTool.BuildMaterial(tex, SheetMat);

        var root = new GameObject("Npc_Tesserik");
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.radius = 0.45f;
        capsule.height = 2.1f;
        capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        quad.transform.localScale = new Vector3(TesserikW, TesserikH, 1f);
        quad.transform.localPosition = new Vector3(0f, TesserikH * 0.5f, 0f);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;
        var sheet = quad.AddComponent<SpriteSheet>();
        sheet.columns = SheetCols;
        sheet.rows = SheetRows;
        sheet.frames = SheetFrames;
        sheet.fps = 10f;
        sheet.Show(0);

        var glow = new GameObject("Glow").AddComponent<Light>();     // подсветка спереди (корень повёрнут от камеры)
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 1.5f, -1.2f);
        glow.type = LightType.Point;
        glow.color = new Color(0.6f, 0.72f, 1f);
        glow.range = 4.5f;
        glow.intensity = 1.6f;

        var npc = root.AddComponent<DialogueNpc>();
        npc.dialogue = EnsureTesserikDialogue();
        npc.sprite = quad.transform;
        npc.voicePitch = 0.75f;
        npc.swayAngle = 2.5f;
        npc.talkDistance = 3.5f;
        npc.promptText = "[E] Поговорить с Тесериком";
        npc.screamText = "ААААААААА!!!";

        GeneratedAssets.EnsureFolder(Path.GetDirectoryName(TesserikPrefabPath).Replace('\\', '/'));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TesserikPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Диалог Тесерика; старую заглушку (hello) заменяет диалогом из документа, правки в новом -- не трогает.
    // Фотокарточку Свинтуса подставляет, если у реплик с ней пусто.
    public static Dialogue EnsureTesserikDialogue()
    {
        Dialogue d = NpcSetupTool.EnsureDialogue(TesserikDialoguePath, FillTesserikDialogue);
        bool dirty = false;
        if ((d.Find("hello") != null && d.Find("1") == null) || d.Find("14") == null)
        {
            FillTesserikDialogue(d);
            NpcSetupTool.LinkVoices(d);
            dirty = true;
        }
        Texture2D card = SvintusTexture();
        foreach (Dialogue.Line l in d.lines)
            if ((l.id == "5" || l.id == "6") && l.picture == null && card != null) { l.picture = card; dirty = true; }
        if (dirty)
        {
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
        }
        return d;
    }

    // «Диалог с Тесериком. Встреча 1» из «диалог.docx»; id реплик -- как в документе. Опечатки переходов исправлены:
    // 9 -> 10 (в документе 9 -> 9), «Спасибо за информацию» -> 13 «До встречи!» (в документе -> 12, повтор).
    // 3..6 -- камера на колонке-здании (Shot_Boombox), 5..6 -- фотокарточка Свинтуса; с 7-й -- камера снова у игрока.
    public static void FillTesserikDialogue(Dialogue d)
    {
        d.speaker = "Тесерик";
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Приветствую, рыцарь! Очень жаль, что ты посетил наши края в столь сложные времена.", null,
                              ("Я слышал, у вас тут проблемы с музыкой.", "2")),
            NpcSetupTool.Line("2", "О! Не то слово! С момента поломки весь край стал тёмен.", null, ("А что именно сломалось?", "3")),
            NpcSetupTool.Line("3", "Видишь то здание?", "4"),
            NpcSetupTool.Line("4", "Это -- музыкальный центр, из него играла музыка. К сожалению, в наши края наведался " +
                                   "некий негодяй-пройдоха...", "5"),
            NpcSetupTool.Line("5", "МИСТЕР ЕСЕНИЙ СВИНТУС!", "6"),
            NpcSetupTool.Line("6", "Он начал пытаться вырезать из музыки то, что ему не нравится. Из-за этого новую музыку " +
                                   "перестали добавлять, а старая сломалась.", "7"),
            NpcSetupTool.Line("7", "Так и живёт тут.", "8"),
            NpcSetupTool.Line("8", "Что-то ещё?", null, ("А ты кто, собственно?", "9"), ("Откуда взялся Свинтус?", "11"),
                              ("Повтори про музыкальный центр.", "12"), ("Спасибо за информацию.", "13")),
            NpcSetupTool.Line("9", "Точно! Прошу прощения, что я не представился. Где же мои манеры!?", "10"),
            NpcSetupTool.Line("10", "Я -- Тесерик. Мне 1495646978109238 лет, работаю тут системным администратором.", "8"),
            NpcSetupTool.Line("11", "Приехал на поезде неделю назад, сказал, что у него какое-то поручение «сверху».", "8"),
            NpcSetupTool.Line("12", "Без проблем!", "3"),
            NpcSetupTool.Line("13", "До встречи!", ""),
            NpcSetupTool.Line("14", "Ты нас спас! Ты наш герой!", ""),
        };
        d.lines.Insert(0, Take(d, "14"));          // после победы над боссом локации разговор начинается с неё
        d.Find("14").condition = BossFlag;
        Texture2D card = SvintusTexture();
        foreach (Dialogue.Line l in d.lines)
        {
            if (l.id == "3" || l.id == "4" || l.id == "5" || l.id == "6") l.cameraShot = BoomboxShotId;
            if (l.id == "5" || l.id == "6") l.picture = card;
        }
    }

    // Фотокарточка для экрана: без сжатия и мипов, пиксельная
    static Texture2D SvintusTexture()
    {
        var imp = AssetImporter.GetAtPath(SvintusCard) as TextureImporter;
        if (imp == null) return null;
        if (imp.mipmapEnabled || imp.filterMode != FilterMode.Point || imp.textureCompression != TextureImporterCompression.Uncompressed)
        {
            imp.textureType = TextureImporterType.Default;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(SvintusCard);
    }

    // ---------------------------------------------------------------- туман и свет

    static void BuildFog(Transform root)
    {
        Material m = FogMaterial();
        Patch(root, m, "Fog_Left", new Vector3(-10f, 0f, 6f), new Vector2(10f, 14f), 1, 0.42f, new Vector2(0.15f, 1f), new Vector2(1.5f, 2.7f));
        Patch(root, m, "Fog_Tracks", new Vector3(12f, 0f, 10f), new Vector2(11f, 30f), 3, 0.38f, new Vector2(0.15f, 1.1f), new Vector2(1.6f, 2.8f));
        Patch(root, m, "Fog_Back", new Vector3(1f, 0f, -18f), new Vector2(24f, 14f), 4, 0.35f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_Hearth", new Vector3(TrackX, 0.05f, FireZ - 5f), new Vector2(24f, 6f), 6, 0.35f, new Vector2(0.05f, 0.5f), new Vector2(1f, 1.8f));
        Patch(root, m, "Fog_FarRight", new Vector3(22f, 0f, 22f), new Vector2(10f, 36f), 7, 0.3f, new Vector2(0.2f, 1.3f), new Vector2(1.8f, 3f));
        // поле между вокзалом и холмом: пятна по обе стороны тропинки
        Patch(root, m, "Fog_Field_N1", new Vector3(-18f, 0f, 30f), new Vector2(16f, 16f), 8, 0.32f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_Field_S1", new Vector3(-22f, 0f, 2f), new Vector2(18f, 20f), 9, 0.32f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_Field_N2", new Vector3(-36f, 0f, 38f), new Vector2(14f, 14f), 10, 0.3f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_Field_S2", new Vector3(-38f, 0f, 0f), new Vector2(16f, 16f), 11, 0.3f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_HillSouth", new Vector3(HillCenter.x, 0f, HillCenter.z - HillRadius - 7f), new Vector2(26f, 10f), 12, 0.32f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_TracksSouth", new Vector3(TrackX + 4f, 0f, -45f), new Vector2(14f, 40f), 14, 0.3f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_TracksFar", new Vector3(TrackX, 0f, -105f), new Vector2(16f, 40f), 15, 0.32f, new Vector2(0.2f, 1.3f), new Vector2(1.8f, 3.2f));
        Patch(root, m, "Fog_BoomboxFoot", new Vector3(BoomboxSpot.x - BoomboxSize.z * 0.5f - 5f, 0f, BoomboxSpot.z), new Vector2(9f, BoomboxSize.x + 6f), 16, 0.3f, new Vector2(0.1f, 1f), new Vector2(1.8f, 3f));
        Patch(root, m, "Fog_HillWest", new Vector3(HillCenter.x - HillRadius - 4f, 0f, HillCenter.z), new Vector2(8f, 26f), 13, 0.32f, new Vector2(0.2f, 1.2f), new Vector2(1.8f, 3f));
    }

    static FogPatch Patch(Transform root, Material m, string name, Vector3 pos, Vector2 size, int seed, float density, Vector2 height, Vector2 puff)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var f = go.AddComponent<FogPatch>();
        f.size = size;
        f.seed = seed;
        f.density = density;
        f.height = height;
        f.puffSize = puff;
        f.Rebuild();
        return f;
    }

    // Фиолетовые огоньки в тумане и прожекторы на стену с камином (как ровный свет картины)
    static void BuildLights(Transform root)
    {
        Vector3[] spots = { new Vector3(-8f, 0.8f, 4f), new Vector3(11f, 0.8f, 2f), new Vector3(-20f, 0.8f, 32f),
                            new Vector3(13f, 0.8f, 22f), new Vector3(1f, 0.8f, -14f), new Vector3(-24f, 0.8f, 2f),
                            new Vector3(-38f, 0.8f, 38f), new Vector3(-40f, 0.8f, 2f), new Vector3(-58f, 0.8f, 4f) };
        for (int i = 0; i < spots.Length; i++)
        {
            var l = new GameObject("FogGlow_" + (i + 1)).AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = spots[i];
            l.type = LightType.Point;
            l.color = i % 2 == 0 ? new Color(0.55f, 0.4f, 0.95f) : new Color(0.35f, 0.45f, 0.95f);
            l.range = 7f;
            l.intensity = 1.1f;
            l.shadows = LightShadows.None;
        }
        // свет на стену с камином: ровный, тёплый (как на картине); затухание с расстоянием -- отсюда большая сила
        foreach (float sx in new[] { -1f, 1f })
        {
            var s = new GameObject("WallSpot").AddComponent<Light>();
            s.transform.SetParent(root, false);
            s.transform.localPosition = new Vector3(TrackX + sx * 8f, 13f, FireZ - 14f);
            s.transform.LookAt(new Vector3(TrackX - sx * 2f, MantelY + 1f, WallZ));
            s.type = LightType.Spot;
            s.spotAngle = 75f;
            s.innerSpotAngle = 40f;
            s.range = 45f;
            s.intensity = 180f;
            s.color = new Color(1f, 0.9f, 0.76f);
            s.shadows = sx < 0f ? LightShadows.Soft : LightShadows.None;
        }
        var mantel = new GameObject("MantelLight").AddComponent<Light>();     // часы, подсвечники, зеркало
        mantel.transform.SetParent(root, false);
        mantel.transform.localPosition = new Vector3(TrackX, MantelY + 4f, FireZ - 4f);
        mantel.type = LightType.Point;
        mantel.range = 14f;
        mantel.intensity = 30f;
        mantel.color = new Color(1f, 0.88f, 0.7f);
        // лунный свет на холм, чтобы дом был виден издалека
        var moon = new GameObject("HillMoon").AddComponent<Light>();
        moon.transform.SetParent(root, false);
        moon.transform.localPosition = HouseSpot + new Vector3(10f, 12f, -6f);
        moon.transform.LookAt(HouseSpot);
        moon.type = LightType.Spot;
        moon.spotAngle = 70f;
        moon.range = 40f;
        moon.intensity = 60f;
        moon.color = new Color(0.55f, 0.6f, 0.95f);
        moon.shadows = LightShadows.Soft;
    }

    // ---------------------------------------------------------------- примитивы и ассеты

    static readonly Dictionary<Material, float> tiles = new Dictionary<Material, float>();

    static Transform Group(Transform parent, string name, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    // Куб; у материала с текстурой пака -- развёртка по метрам
    static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool solid = true)
    {
        var go = Prim(PrimitiveType.Cube, parent, name, pos, size, m, solid);
        if (tiles.TryGetValue(m, out float tile)) SurfaceTextures.BoxUv(go, tile);
        return go;
    }

    static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material m, bool solid)
        => Prim(PrimitiveType.Cylinder, parent, name, pos, scale, m, solid);

    static GameObject Sphere(Transform parent, string name, Vector3 pos, float diameter, Material m)
        => Prim(PrimitiveType.Sphere, parent, name, pos, Vector3.one * diameter, m, false);

    static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool solid)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    // Рамка из четырёх брусьев (панели стены, рама зеркала)
    static void Frame(Transform root, string name, Vector3 center, Vector2 size, float bar, Material m)
    {
        var f = Group(root, name, center);
        Block(f, "Top", new Vector3(0f, size.y * 0.5f - bar * 0.5f, 0f), new Vector3(size.x, bar, bar), m, false);
        Block(f, "Bottom", new Vector3(0f, -size.y * 0.5f + bar * 0.5f, 0f), new Vector3(size.x, bar, bar), m, false);
        Block(f, "Left", new Vector3(-size.x * 0.5f + bar * 0.5f, 0f, 0f), new Vector3(bar, size.y, bar), m, false);
        Block(f, "Right", new Vector3(size.x * 0.5f - bar * 0.5f, 0f, 0f), new Vector3(bar, size.y, bar), m, false);
    }

    // Материал надписей: шрифтовая текстура, но с проверкой глубины (встроенный рисуется поверх всего)
    static Material TextMaterial(Font font)
    {
        string path = Dir + "Lvl2_SignText.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("BeerAndDragon/WorldText"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.mainTexture = font.material.mainTexture;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Надпись (3D-текст встроенным шрифтом с кириллицей)
    public static GameObject Label(Transform parent, string name, string text, Vector3 pos, float charSize, Color c)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var tm = go.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = c;
        tm.fontStyle = FontStyle.Bold;
        go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(font);
        return go;
    }

    // Материал с текстурой пака SBS (tile -- метров на повтор, кубы получают развёртку по метрам)
    static Material Sbs(string name, string texture, Color tint, float smooth, float tile)
    {
        Material m = SurfaceTextures.Lit(Dir + "Lvl2_" + name + ".mat", SurfaceTextures.Get(texture), tint, smooth);
        tiles[m] = tile;
        return m;
    }

    // Материал для своей сетки с UV в метрах (холм)
    static Material Grassy(string name, Texture2D tex, Color tint) => SurfaceTextures.Lit(Dir + "Lvl2_" + name + ".mat", tex, tint, 0f);

    static Material Mat(string name, Color c, float smooth)
    {
        string path = Dir + "Lvl2_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", null);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Tex(string name, Texture2D tex, Vector2 tiling, float smooth, bool unlit = false)
    {
        Material m = unlit ? Unlit(name, Color.white) : Mat(name, Color.white, smooth);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Unlit(string name, Color c)
    {
        string path = Dir + "Lvl2_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Universal Render Pipeline/Unlit");
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Material FogMaterial()
    {
        string path = Dir + "Lvl2_FogPuff.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(FogShader));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_ColorLow", new Color(0.2f, 0.18f, 0.28f));
        m.SetColor("_ColorHigh", new Color(0.48f, 0.45f, 0.6f));
        m.SetFloat("_Opacity", 0.6f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- циферблат (генерируется один раз)

    static Texture2D ClockFaceTexture()
    {
        string path = Dir + "tex_clockface.png";
        if (!File.Exists(path))
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGB24, false);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++) px[y * s + x] = ClockPixel(x, y);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Циферблат: белый круг, кольцо, риски, стрелки (без пятнадцати час)
    static Color ClockPixel(int x, int y)
    {
        Vector2 p = new Vector2(x - 63.5f, y - 63.5f) / 63.5f;
        float r = p.magnitude;
        if (r > 1f) return new Color(0.06f, 0.065f, 0.07f);
        if (r > 0.9f) return new Color(0.75f, 0.6f, 0.3f);
        Color c = new Color(0.93f, 0.92f, 0.86f);
        float ang = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;                 // 0 -- вверх, по часовой
        if (ang < 0f) ang += 360f;
        float tick = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 30f) * 30f));
        if (r > 0.7f && r < 0.86f && tick < 3.5f) c = new Color(0.08f, 0.08f, 0.08f);
        if (r > 0.8f && r < 0.86f && Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 6f) * 6f)) < 1.2f) c = new Color(0.1f, 0.1f, 0.1f);
        if (Hand(p, 45f * 6f, 0.75f, 0.035f) || Hand(p, 12.75f * 30f, 0.48f, 0.05f) || r < 0.06f) c = new Color(0.05f, 0.05f, 0.06f);
        return c;
    }

    static bool Hand(Vector2 p, float angleDeg, float len, float width)
    {
        float a = angleDeg * Mathf.Deg2Rad;
        Vector2 d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        float t = Vector2.Dot(p, d);
        return t > -0.08f && t < len && Mathf.Abs(d.x * p.y - d.y * p.x) < width;
    }

    // Своя дымка: тёмно-фиолетовая, вдали густеет (камин виден силуэтом), небо -- целиком в дымке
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
        fog.fogMax.Override(0.82f);
        fog.fogColor.Override(new Color(0.07f, 0.06f, 0.11f));
        fog.fogStart.Override(14f);
        fog.fogEnd.Override(80f);
        fog.skyFog.Override(1f);
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }
}
