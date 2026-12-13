using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Сцена Tutorial -- сон рыцаря, уровень-обучение (TutorialDirector): крошечный летающий остров в небе (трава сверху,
// скала конусом снизу), вокруг облака и пара островков вдали. На острове: место, где спит рыцарь (циновка), флажок,
// сержант Гвоздёв (плоская картинка, DrillSergeant; вырезает из картинки автора tools/sprites/tutorial_sergeant_photo.py,
// нарисованный вариант -- tools/sprites/tutorial_sergeant.py, sergeant_drawn_*.png), скелет-болванчик
// (модель скелета, TrainingDummy) и точки, где он появляется. По краю -- невидимый бортик. Игрок -- из SampleScene
// (PlayerToSceneTool), без стартовых предметов: всё выдаёт сержант. Сцена -- в Build Settings.
// Запуск: Tools/BeerAndDragon/Tutorial (Dream Island) или -executeMethod TutorialTool.CreateTutorial; метка "tutorial".
public static class TutorialTool
{
    public const string ScenePath = "Assets/Game/Scenes/Tutorial.unity";
    public const string Level1Path = "Assets/Game/Scenes/Lvl1.unity";
    const string Dir = "Assets/Game/Assets/Tutorial/";
    const string ItemsDir = "Assets/Game/Assets/guns/Generated/Items/";
    const string SkeletonDir = "Assets/Game/Assets/enemies/Skeleton/";
    const float R = 8f;                                         // радиус острова
    static readonly Vector3 Spawn = new Vector3(0f, 0f, -5f);
    const float SpawnYaw = 0f;

    [MenuItem("Tools/BeerAndDragon/Tutorial (Dream Island)")]
    public static void Menu()
    {
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Сон-обучение", "Пересобрать сцену " + ScenePath + " заново?", "Пересобрать", "Нет")) return;
        CreateTutorial();
    }

    public static void CreateTutorial()
    {
        Scene was = SceneManager.GetActiveScene();
        bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
        if (additive && was.path == ScenePath) additive = false;
        Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(s);
        GeneratedAssets.EnsureFolder(Dir.TrimEnd('/'));

        var root = new GameObject("Tutorial").transform;
        Sky(root);
        Island(root);
        Scenery(root);
        var sergeant = Sergeant(root, new Vector3(-3.2f, 0f, 1f));
        var dummy = Dummy(root);
        var flag = Flag(root, new Vector3(3.6f, 0f, 4.2f));

        var dirGo = new GameObject("TutorialDirector");
        dirGo.transform.SetParent(root, false);
        var d = dirGo.AddComponent<TutorialDirector>();
        d.sergeant = sergeant;
        d.dummy = dummy;
        d.flag = flag;
        d.dummySpots = new[]
        {
            Spot(root, "DummySpot_Near", new Vector3(1.8f, 0f, -0.5f)),
            Spot(root, "DummySpot_Far", new Vector3(0.5f, 0f, 6.3f)),
            Spot(root, "DummySpot_Slam", new Vector3(-0.8f, 0f, 2.2f)),
        };
        d.shotgun = Item("Shotgun");
        d.sword = Item("Sword");
        d.cigarettes = Item("Cigarettes");
        d.energy = Item("MonsterEnergy");
        d.whisky = Item("Whiskey");
        d.spawn = Spawn + Vector3.up * 1.1f;
        d.spawnYaw = SpawnYaw;
        d.nextScene = Path.GetFileNameWithoutExtension(Level1Path);

        PlayerToSceneTool.AddPlayer();
        PlacePlayer(Spawn, SpawnYaw);
        var inv = Object.FindFirstObjectByType<Inventory>();
        if (inv != null) { inv.startingItems.Clear(); EditorUtility.SetDirty(inv); }   // во сне всё выдаёт сержант

        EditorSceneManager.SaveScene(s, ScenePath);
        if (additive)
        {
            if (was.IsValid()) SceneManager.SetActiveScene(was);
            EditorSceneManager.CloseScene(s, true);
        }
        LevelExitTool.AddToBuildSettings(ScenePath);
        LevelExitTool.AddToBuildSettings(Level1Path);              // после сна -- первый уровень (лес)
        Debug.Log("[BeerAndDragon] Сон-обучение: " + ScenePath);
    }

    // ---------------------------------------------------------------- небо и свет
    static void Sky(Transform root)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        sun.color = new Color(1f, 0.95f, 0.86f);
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;

        string skyPath = Dir + "TutorialSky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetColor("_SkyTint", new Color(0.52f, 0.68f, 1f));
        sky.SetColor("_GroundColor", new Color(0.86f, 0.88f, 0.96f));    // внизу -- как море облаков
        sky.SetFloat("_AtmosphereThickness", 0.75f);
        sky.SetFloat("_Exposure", 1.35f);
        sky.SetFloat("_SunSize", 0.05f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.78f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.8f, 0.86f, 0.97f);
        RenderSettings.fogStartDistance = 35f;
        RenderSettings.fogEndDistance = 170f;
    }

    // ---------------------------------------------------------------- остров
    static void Island(Transform root)
    {
        var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Assets/Lvl3/Packs/PS1/Textures/grass.jpg");
        var rockTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Assets/Lvl3/Castle/castle_stone.png");
        Material grass = Mat("M_Tut_Grass", GeneratedAssets.Lit, new Color(0.62f, 0.86f, 0.5f), grassTex, new Vector2(0.5f, 0.5f));
        Material rock = Mat("M_Tut_Rock", GeneratedAssets.Lit, new Color(0.5f, 0.47f, 0.45f), rockTex, new Vector2(0.35f, 0.35f));

        var island = new GameObject("Island").transform;
        island.SetParent(root, false);
        Mesh top = TopMesh(R, 7);
        MeshObj(island, "Grass", top, grass, true);
        MeshObj(island, "Rock", UnderMesh(R, 9.5f, 11), rock, true);

        // бортик: невидимые стенки по краю
        var edge = new GameObject("IslandEdge").transform;
        edge.SetParent(island, false);
        for (int i = 0; i < 28; i++)
        {
            float a = i * Mathf.PI * 2f / 28f;
            var w = new GameObject("Wall").AddComponent<BoxCollider>();
            w.transform.SetParent(edge, false);
            w.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (R - 0.3f) + Vector3.up * 1.5f;
            w.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
            w.size = new Vector3(2f * Mathf.PI * R / 28f + 0.3f, 3f, 0.4f);
        }

        // далёкие островки -- та же форма меньше
        var far = new GameObject("FarIslands").transform;
        far.SetParent(root, false);
        Vector4[] spots = { new Vector4(-34f, -3f, 22f, 0.45f), new Vector4(38f, 5f, 30f, 0.35f), new Vector4(12f, -9f, -42f, 0.55f), new Vector4(-26f, 8f, -30f, 0.28f) };
        foreach (Vector4 v in spots)
        {
            var g = new GameObject("FarIsland").transform;
            g.SetParent(far, false);
            g.localPosition = new Vector3(v.x, v.y, v.z);
            g.localScale = Vector3.one * v.w;
            MeshObj(g, "Grass", TopMesh(R, (int)(v.x * 3)), grass, false);
            MeshObj(g, "Rock", UnderMesh(R, 9.5f, (int)(v.z * 5)), rock, false);
        }
    }

    // Верх: ровный диск с неровным краем
    static Mesh TopMesh(float radius, int seed)
    {
        const int n = 56;
        var rnd = new System.Random(seed);
        var v = new List<Vector3> { new Vector3(0f, 0.05f, 0f) };
        var uv = new List<Vector2> { Vector2.zero };
        var tris = new List<int>();
        for (int ring = 1; ring <= 3; ring++)
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, k = ring / 3f;
                float r = radius * k * (ring == 3 ? 1f + ((float)rnd.NextDouble() - 0.5f) * 0.12f : 1f);
                var p = new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r);       // ровный: на склоне рыцарь бегает иначе (KnightMovement.OnSlope)
                v.Add(p);
                uv.Add(new Vector2(p.x, p.z));
            }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tris.AddRange(new[] { 0, 1 + j, 1 + i });
            for (int ring = 0; ring < 2; ring++)
            {
                int a0 = 1 + ring * n + i, a1 = 1 + ring * n + j, b0 = 1 + (ring + 1) * n + i, b1 = 1 + (ring + 1) * n + j;
                tris.AddRange(new[] { a0, a1, b1, a0, b1, b0 });
            }
        }
        var m = new Mesh { name = "IslandTop" };
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // Низ: скала конусом вниз, неровная (кольца уже с глубиной)
    static Mesh UnderMesh(float radius, float depth, int seed)
    {
        const int n = 40;
        var rnd = new System.Random(seed);
        float[] ky = { 0.02f, 0.14f, 0.34f, 0.56f, 0.78f, 1f };
        float[] kr = { 1.0f, 0.93f, 0.74f, 0.5f, 0.24f, 0f };
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        for (int ring = 0; ring < ky.Length; ring++)
            for (int i = 0; i <= n; i++)
            {
                float a = (i % n) * Mathf.PI * 2f / n;
                float jitter = ring == 0 ? 1f : 1f + ((float)rnd.NextDouble() - 0.5f) * 0.3f;
                float r = radius * kr[ring] * jitter;
                v.Add(new Vector3(Mathf.Cos(a) * r, -depth * ky[ring] - (ring > 0 ? (float)rnd.NextDouble() * 0.6f : 0f), Mathf.Sin(a) * r));
                uv.Add(new Vector2(i / (float)n * radius * 2f, ky[ring] * depth));
            }
        var tris = new List<int>();
        for (int ring = 0; ring < ky.Length - 1; ring++)
            for (int i = 0; i < n; i++)
            {
                int a0 = ring * (n + 1) + i, a1 = a0 + 1, b0 = a0 + n + 1, b1 = b0 + 1;
                tris.AddRange(new[] { a0, b1, b0, a0, a1, b1 });          // наружу и вниз
            }
        var m = new Mesh { name = "IslandRock" };
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // облака, камни, циновка, где спит рыцарь
    static void Scenery(Transform root)
    {
        Material cloud = Mat("M_Tut_Cloud", GeneratedAssets.Lit, new Color(1f, 1f, 1f), null, Vector2.one);
        cloud.SetFloat("_Smoothness", 0f);
        Material stone = Mat("M_Tut_Stone", GeneratedAssets.Lit, new Color(0.6f, 0.58f, 0.55f), null, Vector2.one);
        Material straw = Mat("M_Tut_Straw", GeneratedAssets.Lit, new Color(0.86f, 0.74f, 0.45f), null, Vector2.one);
        Material cloth = Mat("M_Tut_Pillow", GeneratedAssets.Lit, new Color(0.9f, 0.88f, 0.84f), null, Vector2.one);

        var clouds = new GameObject("Clouds").transform;
        clouds.SetParent(root, false);
        var rnd = new System.Random(5);
        for (int c = 0; c < 26; c++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f, dist = 16f + (float)rnd.NextDouble() * 70f;
            float y = c < 14 ? -12f - (float)rnd.NextDouble() * 10f : -4f + (float)rnd.NextDouble() * 18f;
            var g = new GameObject("Cloud").transform;
            g.SetParent(clouds, false);
            g.localPosition = new Vector3(Mathf.Cos(a) * dist, y, Mathf.Sin(a) * dist);
            int puffs = 4 + rnd.Next(4);
            for (int p = 0; p < puffs; p++)
            {
                var s = Prim(PrimitiveType.Sphere, g, "Puff", cloud);
                float size = 3f + (float)rnd.NextDouble() * 4f;
                s.localPosition = new Vector3(((float)rnd.NextDouble() - 0.5f) * 9f, ((float)rnd.NextDouble() - 0.3f) * 1.5f, ((float)rnd.NextDouble() - 0.5f) * 5f);
                s.localScale = new Vector3(size * 1.4f, size * 0.7f, size);
            }
        }

        var props = new GameObject("Props").transform;
        props.SetParent(root, false);
        Vector3[] rocks = { new Vector3(5.6f, 0f, -2.4f), new Vector3(-5.2f, 0f, -3.6f), new Vector3(-1.5f, 0f, 6.3f), new Vector3(6.2f, 0f, 1.8f) };
        foreach (Vector3 p in rocks)
        {
            var r = Prim(PrimitiveType.Sphere, props, "Rock", stone);
            r.localPosition = p + Vector3.up * 0.15f;
            r.localScale = new Vector3(0.9f, 0.55f, 0.75f) * (0.8f + Mathf.Abs(p.x) * 0.08f);
            r.localRotation = Quaternion.Euler(0f, p.z * 40f, 8f);
        }
        var mat = Prim(PrimitiveType.Cube, props, "SleepingMat", straw);
        mat.localPosition = Spawn + new Vector3(0f, 0.04f, -0.6f);
        mat.localScale = new Vector3(1.1f, 0.08f, 2.1f);
        Object.DestroyImmediate(mat.GetComponent<Collider>());
        var pillow = Prim(PrimitiveType.Cube, props, "Pillow", cloth);
        pillow.localPosition = Spawn + new Vector3(0f, 0.14f, -1.45f);
        pillow.localScale = new Vector3(0.7f, 0.14f, 0.35f);
        Object.DestroyImmediate(pillow.GetComponent<Collider>());
    }

    // ---------------------------------------------------------------- сержант, болванчик, флажок
    static DrillSergeant Sergeant(Transform root, Vector3 at)
    {
        string calmPath = Dir + "sergeant_calm.png", yellPath = Dir + "sergeant_yell.png";
        NpcSetupTool.SetupTexture(calmPath);
        NpcSetupTool.SetupTexture(yellPath);
        var calm = AssetDatabase.LoadAssetAtPath<Texture2D>(calmPath);
        var yell = AssetDatabase.LoadAssetAtPath<Texture2D>(yellPath);
        Material m = NpcSetupTool.BuildMaterial(calm, Dir + "M_Tut_Sergeant.mat");

        var go = new GameObject("Sergeant_Gvozdev");
        go.transform.SetParent(root, false);
        go.transform.position = at;
        var cap = go.AddComponent<CapsuleCollider>();
        cap.radius = 0.5f;
        cap.height = 2.2f;
        cap.center = new Vector3(0f, 1.1f, 0f);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(go.transform, false);
        const float h = 2.3f;
        float aspect = calm != null ? calm.width / (float)calm.height : 0.8f;
        quad.transform.localScale = new Vector3(h * aspect, h, 1f);
        quad.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.On;
        var s = go.AddComponent<DrillSergeant>();
        s.sprite = quad.transform;
        s.spriteRenderer = r;
        s.calm = calm;
        s.yell = yell;
        return s;
    }

    static TrainingDummy Dummy(Transform root)
    {
        var go = new GameObject("TrainingDummy");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(1.8f, 0f, -0.5f);
        var cap = go.AddComponent<CapsuleCollider>();
        cap.radius = 0.38f;
        cap.height = 1.85f;
        cap.center = new Vector3(0f, 0.92f, 0f);
        var wobble = new GameObject("Wobble").transform;
        wobble.SetParent(go.transform, false);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonDir + "Skeleton.fbx");
        if (model != null)
        {
            var m = (GameObject)PrefabUtility.InstantiatePrefab(model, wobble);
            m.name = "Skeleton";
            var anim = m.GetComponent<Animator>();
            if (anim != null)
            {
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SkeletonDir + "Skeleton.controller");
                anim.applyRootMotion = false;
            }
        }
        else Debug.LogWarning("[Tutorial] Нет модели скелета " + SkeletonDir + "Skeleton.fbx");
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.maxDistance = 30f;
        var t = go.AddComponent<TrainingDummy>();
        t.model = wobble;
        t.audioSource = src;
        var cracks = new List<AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets("bones_crack_ t:AudioClip", new[] { "Assets/Game/Assets/Sounds/Skeleton" }))
            cracks.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
        t.cracks = cracks.ToArray();
        return t;
    }

    static Transform Flag(Transform root, Vector3 at)
    {
        Material pole = Mat("M_Tut_Pole", GeneratedAssets.Lit, new Color(0.45f, 0.32f, 0.2f), null, Vector2.one);
        Material red = Mat("M_Tut_Flag", GeneratedAssets.Lit, new Color(0.85f, 0.12f, 0.1f), null, Vector2.one);
        var g = new GameObject("Flag").transform;
        g.SetParent(root, false);
        g.position = at;
        var p = Prim(PrimitiveType.Cylinder, g, "Pole", pole);
        p.localPosition = Vector3.up * 1.3f;
        p.localScale = new Vector3(0.07f, 1.3f, 0.07f);
        var f = Prim(PrimitiveType.Cube, g, "Cloth", red);
        f.localPosition = new Vector3(0.42f, 2.25f, 0f);
        f.localScale = new Vector3(0.8f, 0.5f, 0.03f);
        Object.DestroyImmediate(f.GetComponent<Collider>());
        return g;
    }

    static Transform Spot(Transform root, string name, Vector3 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        t.position = at;
        return t;
    }

    // ---------------------------------------------------------------- помощники
    static ItemDefinition Item(string name) => AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemsDir + name + ".asset");

    static Material Mat(string name, string shader, Color color, Texture tex, Vector2 tiling)
    {
        string path = Dir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color);
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Transform Prim(PrimitiveType type, Transform parent, string name, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        if (type == PrimitiveType.Sphere && name == "Puff") Object.DestroyImmediate(g.GetComponent<Collider>());
        return g.transform;
    }

    static void MeshObj(Transform parent, string name, Mesh mesh, Material m, bool collide)
    {
        string path = Dir + "Mesh_" + parent.name + "_" + name + "_" + Mathf.Abs(parent.localPosition.GetHashCode() % 1000) + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        if (collide) g.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static void PlacePlayer(Vector3 at, float yaw)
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
}
