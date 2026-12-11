using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Лес «Лес» (Lvl1) для игрока (Tools/BeerAndDragon/Forest Walls, Hedges, Paths & Lamps), в открытой сцене с Terrain:
//  - невидимые стены по контурам лесов ForestLayout.Forests -- в лес не зайти (группа «Forest Walls», InvisibleWall:
//    держат игрока и врагов, пули пропускают); высота -- как у стен по краю карты, не перепрыгнуть ударом с неба;
//  - живая изгородь: по краю каждого леса плотный ряд высоких кустов -- лес не просвечивает насквозь;
//  - тропинки ForestLayout.Paths: слой земли TL_Path шириной ~3 м с плавным краем, трава на тропе убрана;
//  - фонари вдоль тропинок (столб + плафон из Utility Infrastructure, тёплый свет включён) -- группа «Forest Lamps»,
//    префаб Assets/Game/Prefabs/Level/ForestLamp.
// Стены и фонари пересоздаются при повторном запуске, кусты встают только на свободные места.
public static class ForestEdgeTool
{
    public const string WallsGroup = "Forest Walls";
    public const string LampsGroup = "Forest Lamps";
    public const string LampPrefabPath = GeneratedAssets.PrefabsRoot + "/Level/ForestLamp.prefab";
    const string PathLayer = "Assets/Game/Assets/world/Terrain/TL_Path.terrainlayer";
    const string PathTexture = "Assets/Game/Assets/PSX_Forest_Level_byStarkCrafts/PSX_Forest_Level_byStarkCrafts/PSX_ForestGround_Tex/PSX_Seamless_ForestDryGround_128px.png";
    const string PolesDir = GeneratedAssets.PrefabsRoot + "/Poles/";
    const float WallThickness = 0.6f;
    const float LampHeight = 4.6f;
    public static readonly Color LampColor = new Color(1f, 0.78f, 0.5f);

    [MenuItem("Tools/BeerAndDragon/Forest Walls, Hedges, Paths & Lamps")]
    public static void Apply()
    {
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null)
        {
            Debug.LogWarning("[BeerAndDragon] Стены, кусты, тропы и фонари леса -- в сцене с Terrain (уровень «Лес», Lvl1).");
            return;
        }
        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Края леса");
        int walls = BuildWalls(terrain);
        int bushes = PlantHedges(terrain);
        int path = PaintPaths(terrain);
        int lamps = PlaceLamps(terrain);
        EditorUtility.SetDirty(terrain.terrainData);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[BeerAndDragon] Края леса: стен {walls}, кустов изгороди +{bushes}, тропинок {ForestLayout.Paths.Length} " +
                  $"({path} точек земли), фонарей {lamps}. Сохрани сцену (Ctrl+S).");
    }

    // ---------------------------------------------------------------- стены

    public static int BuildWalls(Terrain terrain)
    {
        GameObject prefab = InvisibleWallTool.BuildPrefab();
        GameObject group = NewGroup(terrain, WallsGroup, "Стены леса");
        int n = 0;
        foreach (ForestLayout.Forest f in ForestLayout.Forests)
        {
            var forest = new GameObject("Forest_" + f.Name);
            forest.transform.SetParent(group.transform, false);
            for (int i = 0; i < f.Points.Length; i++)
            {
                Vector2 a = f.Points[i], b = f.Points[(i + 1) % f.Points.Length];
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 0.1f) continue;
                // высота края: самая низкая и высокая точка земли вдоль стены
                float lo = float.MaxValue, hi = float.MinValue;
                for (int k = 0; k <= 8; k++)
                {
                    float h = Ground(terrain, Vector2.Lerp(a, b, k / 8f));
                    lo = Mathf.Min(lo, h);
                    hi = Mathf.Max(hi, h);
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, forest.transform);
                go.name = "Wall_" + i;
                Vector2 mid = (a + b) * 0.5f;
                go.transform.position = new Vector3(mid.x, lo - 2f, mid.y);
                go.transform.rotation = Quaternion.Euler(0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0f);   // локальный X -- вдоль края
                go.transform.localScale = new Vector3(len + WallThickness, hi - lo + 2f + InvisibleWallTool.ExtraHeight, WallThickness);
                n++;
            }
        }
        return n;
    }

    // ---------------------------------------------------------------- живая изгородь

    public static int PlantHedges(Terrain terrain)
    {
        TerrainData d = terrain.terrainData;
        TreePrototype[] protos = d.treePrototypes;
        List<int> bushKinds = Enumerable.Range(0, protos.Length)
            .Where(i => protos[i].prefab != null && protos[i].prefab.name.StartsWith("bush")).ToList();
        if (bushKinds.Count == 0) return 0;
        Vector3 origin = terrain.transform.position, size = d.size;
        var taken = d.treeInstances.Select(t => new Vector2(origin.x + t.position.x * size.x, origin.z + t.position.z * size.z)).ToList();
        var rng = new System.Random(4321);
        var all = new List<TreeInstance>(d.treeInstances);
        int placed = 0;
        foreach (ForestLayout.Forest f in ForestLayout.Forests)
            foreach (Vector2 p in ForestLayout.Scatter(f.Points, 1.4f, 1.2f, rng, taken,
                         q => (q - ForestLayout.Spawn).magnitude >= ForestLayout.SpawnClear, edgeBand: 2.2f))
            {
                float u = (p.x - origin.x) / size.x, v = (p.y - origin.z) / size.z;
                float h = Mathf.Lerp(1.4f, 2.1f, (float)rng.NextDouble());   // выше обычных кустов -- закрывают вид в лес
                all.Add(new TreeInstance
                {
                    prototypeIndex = bushKinds[rng.Next(bushKinds.Count)],
                    position = new Vector3(u, 0f, v),
                    heightScale = h,
                    widthScale = h * Mathf.Lerp(0.95f, 1.25f, (float)rng.NextDouble()),
                    rotation = (float)rng.NextDouble() * Mathf.PI * 2f,
                    color = Color.white,
                    lightmapColor = Color.white,
                });
                placed++;
            }
        d.SetTreeInstances(all.ToArray(), true);
        terrain.Flush();
        return placed;
    }

    // ---------------------------------------------------------------- тропинки

    public static int PaintPaths(Terrain terrain)
    {
        TerrainData d = terrain.terrainData;
        int layer = EnsureLayer(d, PathLayer, PathTexture, 2.5f);
        int res = d.alphamapResolution, n = d.alphamapLayers;
        float[,,] a = d.GetAlphamaps(0, 0, res, res);
        Vector3 o = terrain.transform.position;
        float edge = ForestLayout.PathHalfWidth + 1.2f;
        int changed = 0;
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var p = new Vector2(o.x + x / (res - 1f) * d.size.x, o.z + z / (res - 1f) * d.size.z);
                float dist = float.MaxValue;
                foreach (Vector2[] path in ForestLayout.Paths) dist = Mathf.Min(dist, ForestLayout.PathDistance(path, p));
                if (dist >= edge) continue;
                float t = Mathf.Clamp01((edge - dist) / (edge - ForestLayout.PathHalfWidth));
                float w = t * t * (3f - 2f * t) * 0.95f;
                if (w <= a[z, x, layer]) continue;
                float rest = 0f;
                for (int l = 0; l < n; l++) if (l != layer) rest += a[z, x, l];
                for (int l = 0; l < n; l++)
                    a[z, x, l] = l == layer ? w : (rest > 1e-5f ? a[z, x, l] / rest * (1f - w) : (1f - w) / (n - 1));
                changed++;
            }
        d.SetAlphamaps(0, 0, a);
        foreach (Vector2[] path in ForestLayout.Paths)
            foreach (Vector2 p in ForestLayout.Sample(path, 0.8f))
                ForestLayoutTool.ClearGrass(terrain, new Vector3(p.x, 0f, p.y), ForestLayout.PathHalfWidth + 0.3f);
        return changed;
    }

    // Слой Terrain из текстуры: добавить, если его нет (веса остальных слоёв сохраняются)
    public static int EnsureLayer(TerrainData d, string layerPath, string texturePath, float tile)
    {
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        if (layer == null)
        {
            layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath),
                tileSize = new Vector2(tile, tile),
                smoothness = 0f,
                metallic = 0f,
            };
            AssetDatabase.CreateAsset(layer, layerPath);
        }
        TerrainLayer[] layers = d.terrainLayers;
        int i = System.Array.IndexOf(layers, layer);
        if (i >= 0) return i;
        int res = d.alphamapResolution, n = d.alphamapLayers;
        float[,,] old = d.GetAlphamaps(0, 0, res, res);
        d.terrainLayers = layers.Concat(new[] { layer }).ToArray();
        var a = new float[res, res, n + 1];
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                for (int l = 0; l < n; l++) a[z, x, l] = old[z, x, l];
        d.SetAlphamaps(0, 0, a);
        return n;
    }

    // ---------------------------------------------------------------- фонари

    public static int PlaceLamps(Terrain terrain)
    {
        GameObject prefab = BuildLampPrefab();
        if (prefab == null) return 0;
        GameObject group = NewGroup(terrain, LampsGroup, "Фонари");
        int n = 0;
        foreach (var (pos, face) in ForestLayout.LampSpots())
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            go.name = "ForestLamp_" + (++n);
            go.transform.position = new Vector3(pos.x, Ground(terrain, pos) - 0.1f, pos.y);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(face.x, 0f, face.y), Vector3.up);   // плафон -- к тропе
            ForestLayoutTool.ClearGrass(terrain, go.transform.position, 0.8f);
        }
        return n;
    }

    // Фонарь: деревянный столб (укорочен до LampHeight), на верхушке -- плафон prop_lamp, под ним свет и «лампочка».
    // Плафон смотрит вдоль +Z префаба.
    public static GameObject BuildLampPrefab()
    {
        var pole = AssetDatabase.LoadAssetAtPath<GameObject>(PolesDir + "pole_wood_a.prefab");
        var lamp = AssetDatabase.LoadAssetAtPath<GameObject>(PolesDir + "prop_lamp.prefab");
        if (pole == null || lamp == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет столба или плафона в " + PolesDir + " -- Tools > BeerAndDragon > Prepare New Asset Packs.");
            return null;
        }
        var root = new GameObject("ForestLamp");
        var p = (GameObject)PrefabUtility.InstantiatePrefab(pole, root.transform);
        float poleH = Bounds(p).size.y;
        p.transform.localScale = new Vector3(1f, LampHeight / Mathf.Max(0.1f, poleH), 1f);
        float poleR = Bounds(p).extents.x;

        var l = (GameObject)PrefabUtility.InstantiatePrefab(lamp, root.transform);
        l.transform.localScale = Vector3.one * 1.2f;
        // где у плафона стойка (самая нижняя точка) и куда смотрит рука с колпаком
        Mesh mesh = l.GetComponentInChildren<MeshFilter>().sharedMesh;
        Transform mt = l.GetComponentInChildren<MeshFilter>().transform;
        Vector3[] v = mesh.vertices.Select(x => root.transform.InverseTransformPoint(mt.TransformPoint(x))).ToArray();
        float minY = v.Min(x => x.y);
        Vector3 bar = Average(v.Where(x => x.y < minY + 0.05f));
        Vector3 far = v.OrderByDescending(x => Flat(x - bar).sqrMagnitude).First();
        Vector3 arm = Flat(far - bar).normalized;
        // повернуть так, чтобы рука смотрела в +Z, и прижать стойку к столбу под верхушкой
        l.transform.rotation = Quaternion.FromToRotation(arm, Vector3.forward) * l.transform.rotation;
        v = mesh.vertices.Select(x => root.transform.InverseTransformPoint(mt.TransformPoint(x))).ToArray();
        minY = v.Min(x => x.y);
        bar = Average(v.Where(x => x.y < minY + 0.05f));
        float top = v.Max(x => x.y);
        l.transform.position += new Vector3(-bar.x, LampHeight - 0.25f - top, poleR - bar.z);
        v = mesh.vertices.Select(x => root.transform.InverseTransformPoint(mt.TransformPoint(x))).ToArray();
        float reach = v.Max(x => x.z);
        Vector3[] shade = v.Where(x => x.z > reach - 0.35f).ToArray();
        Vector3 bulbAt = new Vector3(0f, shade.Min(x => x.y) + 0.08f, Average(shade).z);

        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "Bulb";
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.transform.SetParent(root.transform, false);
        bulb.transform.localPosition = bulbAt;
        bulb.transform.localScale = Vector3.one * 0.2f;
        var br = bulb.GetComponent<MeshRenderer>();
        br.sharedMaterial = BulbMaterial();
        br.shadowCastingMode = ShadowCastingMode.Off;

        var lightGo = new GameObject("Light");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = bulbAt + Vector3.down * 0.15f;
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = LampColor;
        light.range = 12f;
        light.intensity = 6f;
        light.shadows = LightShadows.None;

        GeneratedAssets.EnsureFolder(GeneratedAssets.PrefabsRoot + "/Level");
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, LampPrefabPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    static Material BulbMaterial()
    {
        const string path = GeneratedAssets.PrefabsRoot + "/Level/ForestLampBulb.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", new Color(1f, 0.9f, 0.6f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- мелочи

    // Пустая группа в сцене Terrain (старая с тем же именем в этой сцене -- удаляется)
    static GameObject NewGroup(Terrain terrain, string name, string undo)
    {
        UnityEngine.SceneManagement.Scene scene = terrain.gameObject.scene;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == name) Undo.DestroyObjectImmediate(r);
        var group = new GameObject(name);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(group, scene);
        Undo.RegisterCreatedObjectUndo(group, undo);
        return group;
    }

    static float Ground(Terrain t, Vector2 p) =>
        t.transform.position.y + t.SampleHeight(new Vector3(p.x, 0f, p.y));

    static Bounds Bounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Vector3 Average(IEnumerable<Vector3> pts)
    {
        Vector3 s = Vector3.zero;
        int n = 0;
        foreach (Vector3 p in pts) { s += p; n++; }
        return n > 0 ? s / n : Vector3.zero;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
