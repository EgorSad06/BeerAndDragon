using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Ключ, дверь и второй уровень (Tools/BeerAndDragon/Key, Exit Door & Level 2):
//  - префаб Prefabs/Level/ExitKey -- золотой ключ из простых фигур, крутится и светится (KeyPickup);
//  - префаб Prefabs/Level/ExitDoor -- каменная арка Door_Frame_01 и створка Door_02 из PSX_Dungeon (ExitDoor),
//    открывается ключом и ведёт в коридор с котом Lvl2_Corridor (CorridorTool), оттуда кот пускает на Lvl2;
//  - в открытой сцене с Terrain (Lvl1) ставит ключ в жёлтую «1» эскиза (ForestLayout.KeySpot) и дверь в «[1]»
//    (ExitSpot), лицом к середине уровня -- группа «Level Exit»;
//  - сцена Assets/Game/Scenes/Lvl2 -- настоящий второй уровень, пока пустой (если её ещё нет): площадка 100x100 м
//    со светом, невидимыми стенами по краю и игроком;
//  - коридор Lvl2_Corridor (CorridorTool.Create, если его ещё нет); обе сцены -- в Build Settings (иначе их не
//    загрузить). Открытая сцена не меняется.
public static class LevelExitTool
{
    public const string KeyPrefabPath = GeneratedAssets.PrefabsRoot + "/Level/ExitKey.prefab";
    public const string DoorPrefabPath = GeneratedAssets.PrefabsRoot + "/Level/ExitDoor.prefab";
    public const string GoldMatPath = GeneratedAssets.PrefabsRoot + "/Level/ExitKeyGold.mat";
    public const string Level2Path = "Assets/Game/Scenes/Lvl2.unity";
    public const string Level2Name = "Lvl2";
    public const string GroupName = "Level Exit";
    public const string KeyId = "lvl1_exit";
    const string Models = "Assets/Game/Assets/PSX_Dungeon/PSX_Dungeon/Models/";
    const string GroundMatSrc = "Assets/Game/Assets/DevAssets/Materials/greybox_light_grid.mat";
    const string GroundMatPath = "Assets/Game/Assets/DevAssets/Materials/Lvl2_Ground.mat";
    const float Level2Size = 100f;

    [MenuItem("Tools/BeerAndDragon/Key, Exit Door & Level 2")]
    public static void Apply()
    {
        GameObject key = BuildKeyPrefab();
        GameObject door = BuildDoorPrefab();
        CreateLevel2();
        CorridorTool.Create();
        if (Object.FindFirstObjectByType<Terrain>() != null && key != null && door != null) Place(key, door);
        else Debug.Log("[BeerAndDragon] Ключ и дверь встают на уровень в сцене с Terrain (Lvl1).");
    }

    // ---------------------------------------------------------------- ключ

    public static GameObject BuildKeyPrefab()
    {
        var root = new GameObject("ExitKey");
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 1.3f;
        trigger.center = new Vector3(0f, 0.8f, 0f);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        visual.localPosition = new Vector3(0f, 0.55f, 0f);
        visual.localScale = Vector3.one * 1.5f;
        Material gold = GoldMaterial();
        // кольцо из брусков, стержень, две бородки -- «PS1-ключ»
        const int ringParts = 10;
        for (int i = 0; i < ringParts; i++)
        {
            float a = i * Mathf.PI * 2f / ringParts;
            Part(visual, gold, new Vector3(Mathf.Cos(a) * 0.1f, 0.42f + Mathf.Sin(a) * 0.1f, 0f), new Vector3(0.07f, 0.035f, 0.035f), a * Mathf.Rad2Deg + 90f);
        }
        Part(visual, gold, new Vector3(0f, 0.15f, 0f), new Vector3(0.04f, 0.36f, 0.04f), 0f);
        Part(visual, gold, new Vector3(0.05f, 0.0f, 0f), new Vector3(0.08f, 0.035f, 0.035f), 0f);
        Part(visual, gold, new Vector3(0.04f, 0.07f, 0f), new Vector3(0.06f, 0.035f, 0.035f), 0f);

        var lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.82f, 0.35f);
        light.range = 4.5f;
        light.intensity = 2.5f;
        light.shadows = LightShadows.None;

        var pickup = root.AddComponent<KeyPickup>();
        pickup.keyId = KeyId;
        pickup.visual = visual;
        return Save(root, KeyPrefabPath);
    }

    static void Part(Transform parent, Material m, Vector3 pos, Vector3 size, float rollDeg)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rollDeg);
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Material GoldMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(GoldMatPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            GeneratedAssets.EnsureFolder(GeneratedAssets.PrefabsRoot + "/Level");
            AssetDatabase.CreateAsset(m, GoldMatPath);
        }
        m.SetColor("_BaseColor", new Color(1f, 0.78f, 0.22f));     // без освещения -- ключ видно и в синей дымке
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- дверь

    public static GameObject BuildDoorPrefab()
    {
        var frameModel = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Door_Frame_01.fbx");
        var doorModel = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Door_02.fbx");
        if (frameModel == null || doorModel == null)
        {
            Debug.LogError("[BeerAndDragon] Нет моделей двери в " + Models + " (пак PSX_Dungeon).");
            return null;
        }
        var root = new GameObject("ExitDoor");
        var frame = (GameObject)PrefabUtility.InstantiatePrefab(frameModel, root.transform);
        frame.name = "Frame";
        ResetLocal(frame.transform);                            // в FBX пака у моделей сохранён сдвиг по сцене автора
        // арка 4x4 м, проём 2x3 м посередине: столбы и перемычка -- твёрдые
        Box(frame, new Vector3(-1.5f, 2f, 0f), new Vector3(1f, 4f, 1f));
        Box(frame, new Vector3(1.5f, 2f, 0f), new Vector3(1f, 4f, 1f));
        Box(frame, new Vector3(0f, 3.5f, 0f), new Vector3(2f, 1f, 1f));

        var hinge = new GameObject("Hinge").transform;
        hinge.SetParent(root.transform, false);
        hinge.localPosition = new Vector3(-1f, 0f, 0f);        // у створки Door_02 петли -- на её левом краю (x = 0)
        var leaf = (GameObject)PrefabUtility.InstantiatePrefab(doorModel, hinge);
        leaf.name = "Leaf";
        ResetLocal(leaf.transform);
        Box(leaf, new Vector3(1f, 1.5f, 0f), new Vector3(2f, 3f, 0.3f));

        var door = root.AddComponent<ExitDoor>();
        door.keyId = KeyId;
        door.targetScene = CorridorTool.SceneName;
        door.hinge = hinge;
        return Save(root, DoorPrefabPath);
    }

    static void ResetLocal(Transform t)
    {
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
    }

    static void Box(GameObject go, Vector3 center, Vector3 size)
    {
        var b = go.AddComponent<BoxCollider>();
        b.center = center;
        b.size = size;
    }

    static GameObject Save(GameObject root, string path)
    {
        GeneratedAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- на уровень

    public static void Place(GameObject keyPrefab, GameObject doorPrefab)
    {
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        Scene scene = terrain.gameObject.scene;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == GroupName) Undo.DestroyObjectImmediate(r);
        var group = new GameObject(GroupName);
        SceneManager.MoveGameObjectToScene(group, scene);
        Undo.RegisterCreatedObjectUndo(group, "Ключ и дверь");

        Vector3 keyPos = Ground(terrain, ForestLayout.KeySpot);
        var key = (GameObject)PrefabUtility.InstantiatePrefab(keyPrefab, group.transform);
        key.transform.position = keyPos;
        ForestLayoutTool.ClearGrass(terrain, keyPos, 1.5f);

        Vector3 doorPos = Ground(terrain, ForestLayout.ExitSpot);
        var door = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab, group.transform);
        door.transform.position = doorPos - Vector3.up * 0.05f;
        Vector3 toCenter = -new Vector3(doorPos.x, 0f, doorPos.z);
        door.transform.rotation = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
        ForestLayoutTool.ClearGrass(terrain, doorPos, 3f);

        EditorUtility.SetDirty(terrain.terrainData);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[BeerAndDragon] Ключ {keyPos}, дверь в {CorridorTool.SceneName} {doorPos} (группа «{GroupName}»). Сохрани сцену (Ctrl+S).");
    }

    static Vector3 Ground(Terrain t, Vector2 p)
    {
        var v = new Vector3(p.x, 0f, p.y);
        v.y = t.transform.position.y + t.SampleHeight(v);
        return v;
    }

    // ---------------------------------------------------------------- второй уровень

    // Второй уровень (кабинет в тумане -- Level2Tool); уже есть -- только проверить Build Settings. Открытая сцена остаётся как была.
    public static void CreateLevel2()
    {
        if (!File.Exists(Level2Path))
        {
            Scene was = SceneManager.GetActiveScene();
            bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
            Scene lvl = additive
                ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(lvl);
            FillLevel2(lvl);
            PlayerToSceneTool.AddPlayer();
            Level2Tool.Build(lvl);                      // вокзал с камином в тумане
            EditorSceneManager.SaveScene(lvl, Level2Path);
            if (additive)
            {
                if (was.IsValid()) SceneManager.SetActiveScene(was);
                EditorSceneManager.CloseScene(lvl, true);
            }
            Debug.Log("[BeerAndDragon] Создан пустой второй уровень: " + Level2Path);
        }
        AddToBuildSettings(Level2Path);
    }

    static void FillLevel2(Scene scene)
    {
        var sun = new GameObject("Directional Light");
        var light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(Level2Size / 10f, 1f, Level2Size / 10f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial();
        CorridorTool.MarkGround(ground);              // слой Ground -- иначе рыцарь «в воздухе» и не ходит

        // края площадки -- невидимые стены (держат игрока, пули пропускают)
        GameObject wallPrefab = InvisibleWallTool.BuildPrefab();
        var walls = new GameObject("Invisible Walls");
        float h = Level2Size * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            var w = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, walls.transform);
            w.name = "Wall_" + i;
            bool alongX = i < 2;
            float s = i % 2 == 0 ? 1f : -1f;
            w.transform.position = alongX ? new Vector3(0f, -2f, s * h) : new Vector3(s * h, -2f, 0f);
            w.transform.rotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
            w.transform.localScale = new Vector3(Level2Size + 2f, InvisibleWallTool.ExtraHeight + 2f, 1f);
        }
        foreach (GameObject g in new[] { sun, ground, walls }) SceneManager.MoveGameObjectToScene(g, scene);
    }

    static Material GroundMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(GroundMatPath);
        if (m != null) return m;
        var src = AssetDatabase.LoadAssetAtPath<Material>(GroundMatSrc);
        m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.mainTextureScale = new Vector2(Level2Size / 4f, Level2Size / 4f);
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", m.mainTextureScale);
        AssetDatabase.CreateAsset(m, GroundMatPath);
        return m;
    }

    public static bool InBuildSettings(string path) => EditorBuildSettings.scenes.Any(s => s.path == path);

    public static void AddToBuildSettings(string path)
    {
        if (InBuildSettings(path)) return;
        EditorBuildSettings.scenes = EditorBuildSettings.scenes.Concat(new[] { new EditorBuildSettingsScene(path, true) }).ToArray();
        Debug.Log("[BeerAndDragon] " + path + " добавлен в Build Settings.");
    }
}
