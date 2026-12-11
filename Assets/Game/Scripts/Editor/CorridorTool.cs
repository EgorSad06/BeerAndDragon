using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Коридор перед вторым уровнем (Tools/BeerAndDragon/Level 2 Corridor (Cat)) -- сцена Lvl2_Corridor, в неё ведёт
// дверь с уровня «Лес»:
//  - небольшой «мультяшный» коридор: персиковые стены, фиолетовый ковёр, розовый потолок с деревянными балками,
//    плинтусы; игрок появляется в начале и смотрит вдоль коридора (+Z);
//  - в конце -- дверь (рама, створка чуть приоткрыта, за ней темнота); к двери не пройти: сразу за котом
//    невидимая стена;
//  - пол -- на слое Ground (по нему KnightMovement понимает, что стоит на земле; на другом слое рыцарь не ходит);
//  - кот (картинка npc/Cat/npc_cat.png, DialogueNpc): разговор с ним -- диалог Npc_Cat (из «диалог.docx»):
//    кот просит залезть ему в голову и починить музыку; ответ «Ладно, давай залезу» (loadScene + cutscene)
//    переносит на второй уровень Lvl2. Реплики названы по id из документа (1..7) -- так же называются файлы голоса;
//  - на Lvl2 победил Свинтуса и сел в поезд у кассы (TicketBooth) -- назад в коридор; там (CorridorReturn) стены нет, кот
//    отходит в сторону и благодарит (Npc_Cat_Thanks), дверь (ExitDoor, ключ lvl2_music) ведёт на Lvl3;
//  - свет -- лампы под потолком, дымки в коридоре нет (свой Volume).
// Сцена создаётся, если её нет; из меню -- пересобирается (с вопросом). Уже созданная сцена (и Lvl2) правится на
// месте (PatchScenes: слой пола, место стены и кота), остальное в ней не трогается. Открытая сцена не меняется.
public static class CorridorTool
{
    public const string ScenePath = "Assets/Game/Scenes/Lvl2_Corridor.unity";
    public const string SceneName = "Lvl2_Corridor";
    public const string CatTex = "Assets/Game/Assets/npc/Cat/npc_cat.png";
    public const string CatMat = "Assets/Game/Assets/npc/Cat/npc_cat.mat";
    public const string CatDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Cat.asset";
    public const string CatThanksPath = "Assets/Game/Assets/Dialogues/Npc_Cat_Thanks.asset";
    public const string CatCutscenePath = "Assets/Game/Assets/Video/Cat_DiveIn.mp4";   // видео «залезаем коту в голову»
    public const string NextLevel = "Lvl3";                       // куда ведёт дверь коридора (пока такой сцены нет)
    public const string CatPrefabPath = GeneratedAssets.PrefabsRoot + "/NPC/Npc_Cat.prefab";
    const string MatDir = "Assets/Game/Assets/Corridor/";
    const string ProfilePath = "Assets/Game/Settings/CorridorProfile.asset";

    public const float Width = 3.2f, Height = 3f, Length = 13f;   // от точки появления (z = 0) до двери (z = Length)
    public const float CatZ = Length - 2.7f;
    public const float WallZ = CatZ + 0.75f;                      // невидимая стена сразу за котом (до двери -- ещё 2 м)
    public const string GroundLayerName = "Ground";               // KnightMovement.whatIsGround
    public const float CatHeight = 0.95f;

    [MenuItem("Tools/BeerAndDragon/Level 2 Corridor (Cat)")]
    public static void Menu()
    {
        bool rebuild = File.Exists(ScenePath) &&
                       EditorUtility.DisplayDialog("Коридор с котом", "Сцена " + ScenePath + " уже есть. Пересобрать её заново?", "Пересобрать", "Нет");
        Create(rebuild);
    }

    // Коридор и кот; rebuild -- пересобрать уже существующую сцену
    public static void Create(bool rebuild = false)
    {
        GameObject cat = BuildCatPrefab();
        if (cat == null) return;
        if (!File.Exists(ScenePath) || rebuild)
        {
            Scene was = SceneManager.GetActiveScene();
            bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
            if (additive && was.path == ScenePath) additive = false;
            Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(s);
            BuildCorridor(cat);
            PlayerToSceneTool.AddPlayer();
            EditorSceneManager.SaveScene(s, ScenePath);
            if (additive)
            {
                if (was.IsValid()) SceneManager.SetActiveScene(was);
                EditorSceneManager.CloseScene(s, true);
            }
            Debug.Log("[BeerAndDragon] Коридор с котом: " + ScenePath);
        }
        else PatchScenes();
        LevelExitTool.AddToBuildSettings(ScenePath);
    }

    // Дверь в конце (откроется после задания второго уровня) и поведение коридора «после задания»
    static void AddDoorAndReturn(Transform root, Transform hinge, GameObject wall, GameObject cat)
    {
        Transform doorT = root.Find("Door");
        if (doorT == null)
        {
            doorT = new GameObject("Door").transform;
            doorT.SetParent(root, false);
            doorT.localPosition = new Vector3(0f, 0f, Length);
        }
        var door = doorT.GetComponent<ExitDoor>();
        if (door == null) door = doorT.gameObject.AddComponent<ExitDoor>();
        door.hinge = hinge;
        door.keyId = CorridorReturn.DefaultDoneKey;
        door.targetScene = NextLevel;
        door.lockedPrompt = "";                                     // пока задание не сделано -- дверь молчит
        door.openAngle = -80f;

        var ret = root.GetComponent<CorridorReturn>();
        if (ret == null) ret = root.gameObject.AddComponent<CorridorReturn>();
        ret.doneKey = CorridorReturn.DefaultDoneKey;
        ret.cat = cat != null ? cat.GetComponent<DialogueNpc>() : null;
        ret.wall = wall;
        ret.thanks = NpcSetupTool.EnsureDialogue(CatThanksPath, FillCatThanks);
        ret.catAside = new Vector3(Width * 0.5f - 0.5f, 0f, CatZ + 0.3f);
    }

    // Слой Ground на объект (если такого слоя в проекте нет -- false)
    public static bool MarkGround(GameObject go)
    {
        int layer = LayerMask.NameToLayer(GroundLayerName);
        if (layer < 0)
        {
            Debug.LogWarning("[BeerAndDragon] В проекте нет слоя «" + GroundLayerName + "» -- рыцарь не поймёт, что стоит на полу.");
            return false;
        }
        go.layer = layer;
        return true;
    }

    // Уже созданные сцены: пол коридора и площадка Lvl2 -- на слой Ground, невидимая стена -- сразу за котом
    public static void PatchScenes()
    {
        EnsureCatDialogue();
        EditSavedScene(ScenePath, s =>
        {
            foreach (GameObject g in s.GetRootGameObjects())
            {
                if (g.name != "Corridor") continue;
                GameObject wall = null, cat = null;
                foreach (Transform t in g.transform)
                {
                    if (t.name == "Floor") MarkGround(t.gameObject);
                    else if (t.name == "InvisibleWall_BeforeDoor") { t.localPosition = new Vector3(0f, -0.5f, WallZ); wall = t.gameObject; }
                    else if (t.name == "Npc_Cat") { t.localPosition = new Vector3(0f, 0f, CatZ); cat = t.gameObject; }
                }
                Transform hinge = g.transform.Find("DoorHinge");
                if (hinge != null) AddDoorAndReturn(g.transform, hinge, wall, cat);
                TextureCorridor(g.transform);
            }
        });
        EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            foreach (GameObject g in s.GetRootGameObjects())
                if (g.name == "Ground") MarkGround(g);
        });
    }

    // Открыть сохранённую сцену рядом с текущей, поправить, сохранить и закрыть (если была открыта -- только сохранить)
    public static void EditSavedScene(string path, System.Action<Scene> edit)
    {
        if (!File.Exists(path)) return;
        Scene s = SceneManager.GetSceneByPath(path);
        bool opened = !s.isLoaded;
        if (opened) s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        edit(s);
        EditorSceneManager.MarkSceneDirty(s);
        EditorSceneManager.SaveScene(s);
        if (opened) EditorSceneManager.CloseScene(s, true);
    }

    // ---------------------------------------------------------------- кот

    public static GameObject BuildCatPrefab()
    {
        Dialogue d = EnsureCatDialogue();
        GameObject prefab = NpcSetupTool.BuildSpriteNpc("Npc_Cat", CatTex, CatMat, CatHeight, 0.45f, d, CatPrefabPath);
        if (prefab == null) return null;
        var npc = prefab.GetComponent<DialogueNpc>();
        npc.voicePitch = 1.7f;              // «мяукающее» бормотание
        npc.swayAngle = 3f;
        npc.talkDistance = 3f;
        npc.promptText = "[E] Поговорить с котом";
        npc.screamText = "МРРРЯЯЯУ!!!";
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    // Диалог кота; старую заглушку (hello/who/pass) заменяет диалогом из документа, правки в новом -- не трогает
    public static Dialogue EnsureCatDialogue()
    {
        Dialogue d = NpcSetupTool.EnsureDialogue(CatDialoguePath, FillCatDialogue);
        if (d.Find("hello") != null && d.Find("1") == null)
        {
            FillCatDialogue(d);
            NpcSetupTool.LinkVoices(d);
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
        }
        if (LinkCutscene(d) > 0)
        {
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
        }
        return d;
    }

    // Видео перед вторым уровнем -- в ответы, которые туда ведут (если там ещё пусто); возвращает, сколько подставлено
    public static int LinkCutscene(Dialogue d)
    {
        var clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(CatCutscenePath);
        if (clip == null) return 0;
        int n = 0;
        foreach (Dialogue.Line l in d.lines)
            foreach (Dialogue.Choice c in l.choices)
                if (c.loadScene == LevelExitTool.Level2Name && c.cutscene == null) { c.cutscene = clip; n++; }
        return n;
    }

    public const string PlayerName = "Ты";

    // Диалог из «диалог.docx» (Кот -- к, Игрок -- И); id реплик -- как в документе.
    // «Ладно, давай залезу» -- видео Video/Cat_DiveIn.mp4 (cutscene у ответа, подставляет LinkCutscene) и переход на Lvl2.
    public static void FillCatDialogue(Dialogue d)
    {
        d.speaker = "Кот";
        d.lines = new System.Collections.Generic.List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Привет!", null, ("Привет, можно пройти?", "2"), ("Ты кто?", "3")),
            NpcSetupTool.Line("2", "Я дам тебе пройти, если поможешь мне кое с чем.", "4"),
            NpcSetupTool.Line("3", "Я кот, лежу тут и слушаю музыку у себя в голове.", null, ("А можно пройти к двери?", "2")),
            NpcSetupTool.Line("4", "Ну и как тебе помочь?", "5"),
            NpcSetupTool.Line("5", "Можешь залезть мне в мозг и помочь включить там музыку? А то она там перестала играть.", null,
                              ("Куда залезть?", "6"), ("А как она могла перестать там играть?", "7")),
            NpcSetupTool.Line("6", "Как, куда? Ко мне в голову. Что тут непонятно?", null, (DiveIn, "")),
            NpcSetupTool.Line("7", "Я скачал себе с GitHub какую-то программу в мозг, и там типа какое-то умное что-то сидит и " +
                                   "подбирает плейлист. Но там что-то сломалось, а у меня лапки, и починить не могу.", null, (DiveIn, "")),
        };
        d.lines[3].speaker = PlayerName;                            // 4 -- говорит игрок
        foreach (Dialogue.Line l in d.lines)
            foreach (Dialogue.Choice c in l.choices)
                if (c.text == DiveIn) c.loadScene = LevelExitTool.Level2Name;
    }

    public const string DiveIn = "Ладно, давай залезу.";

    // После задания второго уровня: кот отошёл и благодарит
    public static void FillCatThanks(Dialogue d)
    {
        d.speaker = "Кот";
        d.lines = new System.Collections.Generic.List<Dialogue.Line>
        {
            NpcSetupTool.Line("thanks", "Спасибо! Всё работает, музыка снова играет. Проходи.", ""),
        };
    }

    // ---------------------------------------------------------------- коридор

    static void BuildCorridor(GameObject catPrefab)
    {
        var root = new GameObject("Corridor").transform;
        float hw = Width * 0.5f, back = -1.5f, zMid = (Length + back) * 0.5f, len = Length - back;
        Material wall = Mat("Wall", new Color(0.96f, 0.8f, 0.64f));
        Material carpet = Mat("Carpet", new Color(0.6f, 0.43f, 0.76f));
        Material ceiling = Mat("Ceiling", new Color(0.9f, 0.63f, 0.56f));
        Material wood = Mat("Wood", new Color(0.6f, 0.38f, 0.2f));
        Material trim = Mat("Trim", new Color(0.92f, 0.76f, 0.52f));
        Material door = Mat("Door", new Color(0.5f, 0.46f, 0.53f));
        Material knob = Mat("Knob", new Color(0.95f, 0.72f, 0.2f));
        Material dark = Mat("Dark", new Color(0.02f, 0.02f, 0.03f));

        MarkGround(Block(root, "Floor", new Vector3(0f, -0.1f, zMid), new Vector3(Width + 0.4f, 0.2f, len + 0.4f), carpet));
        Block(root, "Ceiling", new Vector3(0f, Height + 0.1f, zMid), new Vector3(Width + 0.4f, 0.2f, len + 0.4f), ceiling);
        Block(root, "WallLeft", new Vector3(-hw - 0.1f, Height * 0.5f, zMid), new Vector3(0.2f, Height, len + 0.4f), wall);
        Block(root, "WallRight", new Vector3(hw + 0.1f, Height * 0.5f, zMid), new Vector3(0.2f, Height, len + 0.4f), wall);
        Block(root, "WallBack", new Vector3(0f, Height * 0.5f, back - 0.1f), new Vector3(Width, Height, 0.2f), wall);
        // торцевая стена с проёмом под дверь (1.1 x 2.2 м)
        const float dw = 1.1f, dh = 2.2f;
        float side = (Width - dw) * 0.5f;
        Block(root, "WallEndL", new Vector3(-hw + side * 0.5f, Height * 0.5f, Length + 0.1f), new Vector3(side, Height, 0.2f), wall);
        Block(root, "WallEndR", new Vector3(hw - side * 0.5f, Height * 0.5f, Length + 0.1f), new Vector3(side, Height, 0.2f), wall);
        Block(root, "WallEndTop", new Vector3(0f, (dh + Height) * 0.5f, Length + 0.1f), new Vector3(dw, Height - dh, 0.2f), wall);
        Block(root, "BehindDoor", new Vector3(0f, dh * 0.5f, Length + 0.45f), new Vector3(dw + 0.2f, dh + 0.1f, 0.3f), dark);

        // балки под потолком и плинтусы
        for (float z = back + 0.6f; z < Length; z += 0.9f)
            Block(root, "Beam", new Vector3(0f, Height - 0.08f, z), new Vector3(Width, 0.16f, 0.22f), wood, false);
        Block(root, "BaseL", new Vector3(-hw + 0.03f, 0.08f, zMid), new Vector3(0.06f, 0.16f, len), trim, false);
        Block(root, "BaseR", new Vector3(hw - 0.03f, 0.08f, zMid), new Vector3(0.06f, 0.16f, len), trim, false);

        // дверь: рама, створка чуть приоткрыта (видна тёмная щель), ручка
        Block(root, "FrameL", new Vector3(-dw * 0.5f - 0.07f, dh * 0.5f, Length - 0.03f), new Vector3(0.14f, dh + 0.14f, 0.1f), trim, false);
        Block(root, "FrameR", new Vector3(dw * 0.5f + 0.07f, dh * 0.5f, Length - 0.03f), new Vector3(0.14f, dh + 0.14f, 0.1f), trim, false);
        Block(root, "FrameTop", new Vector3(0f, dh + 0.07f, Length - 0.03f), new Vector3(dw + 0.28f, 0.14f, 0.1f), trim, false);
        var hinge = new GameObject("DoorHinge").transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(-dw * 0.5f, 0f, Length + 0.02f);
        hinge.localRotation = Quaternion.Euler(0f, -9f, 0f);
        Block(hinge, "DoorLeaf", new Vector3(dw * 0.5f, dh * 0.5f, 0f), new Vector3(dw - 0.02f, dh - 0.02f, 0.06f), door);
        var k = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        k.name = "Knob";
        Object.DestroyImmediate(k.GetComponent<Collider>());
        k.transform.SetParent(hinge, false);
        k.transform.localPosition = new Vector3(dw - 0.14f, 1.0f, -0.07f);
        k.transform.localScale = Vector3.one * 0.08f;
        k.GetComponent<MeshRenderer>().sharedMaterial = knob;

        // кот и сразу за ним невидимая стена (к двери не пройти)
        GameObject wallPrefab = InvisibleWallTool.BuildPrefab();
        var inv = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, root);
        inv.name = "InvisibleWall_BeforeDoor";
        inv.transform.localPosition = new Vector3(0f, -0.5f, WallZ);
        inv.transform.localScale = new Vector3(Width + 0.4f, Height + 1f, 0.3f);
        var cat = (GameObject)PrefabUtility.InstantiatePrefab(catPrefab, root);
        cat.transform.localPosition = new Vector3(0f, 0f, CatZ);
        AddDoorAndReturn(root, hinge, inv, cat);

        TextureCorridor(root);

        // свет: лампы под потолком, мягкий общий свет, без дымки
        for (int i = 0; i < 3; i++)
        {
            var l = new GameObject("Lamp_" + (i + 1)).AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0f, Height - 0.3f, back + 1.5f + i * (len - 3f) / 2f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.9f, 0.78f);
            l.range = 7f;
            l.intensity = 1.6f;
            l.shadows = LightShadows.None;
        }
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.5f, 0.5f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        var vol = new GameObject("Corridor Volume").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = Profile();
    }

    // Текстуры пака SBS на коридор: материалы получают текстуры, кубы -- развёртку по метрам (не растягиваются)
    public static void TextureCorridor(Transform root)
    {
        var set = new (string mat, string tex, Color tint, float tile)[]
        {
            ("Wall", "plaster_beige", new Color(1f, 0.9f, 0.8f), 2f),
            ("Carpet", "fabric", new Color(0.85f, 0.66f, 1f), 1.5f),
            ("Ceiling", "plaster_light", new Color(1f, 0.86f, 0.8f), 2.5f),
            ("Wood", "wood_panel", new Color(0.9f, 0.8f, 0.7f), 1.5f),
            ("Trim", "wood_light", Color.white, 1f),
            ("Door", "wood_dark", new Color(0.85f, 0.8f, 0.88f), 1.2f),
        };
        foreach (var e in set)
        {
            Material m = SurfaceTextures.Lit(MatDir + "Corridor_" + e.mat + ".mat", SurfaceTextures.Get(e.tex), e.tint, 0.1f);
            SurfaceTextures.BoxUvAll(root, e.tile, m);
        }
    }

    static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool solid = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static Material Mat(string name, Color c)
    {
        string path = MatDir + "Corridor_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            GeneratedAssets.EnsureFolder(MatDir.TrimEnd('/'));
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Свой профиль: дымка выключена (в остальном -- как DefaultVolumeProfile: пикселизация, дизеринг)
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
        fog.fogMax.Override(0f);
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }
}
