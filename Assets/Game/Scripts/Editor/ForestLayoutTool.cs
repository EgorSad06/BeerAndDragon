using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Уровень «Лес» по эскизу (Tools/BeerAndDragon/Lay Out Forest Level), в открытой сцене с Terrain (Lvl1):
//  - в каждом контуре ForestLayout.Forests -- густой лес: деревья (те же виды, что уже посажены на уровне),
//    по краю -- кусты; под лесом -- тёмная лесная земля (слой TL_ForestFloor, у края плавно);
//  - фурри -- зоны FurrySpawnZone в точках ForestLayout.FurrySpots (старая группа «Furry Zones» заменяется);
//  - у каждой зоны фурри -- хилка (сигареты) и энергетик (Монстр) на поляне рядом, группа «Furry Loot»
//    (отдельно -- Tools/BeerAndDragon/Place Furry Loot), трава под ними убрана, чтобы не прятались;
//  - у спавна (левый верхний угол) деревья не сажаются, уже посаженные деревья не трогаются.
// Повторный запуск почти ничего не добавит: новые деревья встают только на свободные места.
// NB: Refresh Grass Look перекрашивает землю заново -- лесная земля тогда пропадёт, запусти этот пункт ещё раз.
public static class ForestLayoutTool
{
    const string FloorLayer = "Assets/Game/Assets/world/Terrain/TL_ForestFloor.terrainlayer";
    const string FloorTexture = "Assets/Game/Assets/PSX_Forest_Level_byStarkCrafts/PSX_Forest_Level_byStarkCrafts/PSX_ForestGround_Tex/PSX_Seamless_ForestWildGround_128px.png";
    const float TreeSpacing = 3.6f, BushSpacing = 2.4f, MaxSlope = 32f;
    const int Seed = 1204;

    [MenuItem("Tools/BeerAndDragon/Lay Out Forest Level")]
    public static void Apply()
    {
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null)
        {
            Debug.LogWarning("[BeerAndDragon] Раскладка леса -- в сцене с Terrain (уровень «Лес», Lvl1).");
            return;
        }
        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Раскладка леса");
        int floor = PaintFloor(terrain);
        PlantForests(terrain, out int trees, out int bushes);
        FurrySetupTool.PlaceZones(true);
        int loot = PlaceFurryLoot();
        ForestEdgeTool.Apply();   // стены, изгородь, тропинки, фонари -- поверх новых лесов
        EditorUtility.SetDirty(terrain.terrainData);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[BeerAndDragon] Лес по эскизу: лесов {ForestLayout.Forests.Length}, деревьев +{trees}, кустов +{bushes}, " +
                  $"лесной земли {floor} точек, зон фурри {ForestLayout.FurrySpots.Length}, лута у них {loot}. Сохрани сцену (Ctrl+S).");
    }

    // ---------------------------------------------------------------- лут у фурри

    public const string LootGroup = "Furry Loot";

    [MenuItem("Tools/BeerAndDragon/Place Furry Loot")]
    public static void PlaceFurryLootMenu()
    {
        int n = PlaceFurryLoot();
        if (n >= 0) Debug.Log($"[BeerAndDragon] Лут у зон фурри: {n} предметов в «{LootGroup}». Сохрани сцену (Ctrl+S).");
    }

    // Хилка и энергетик у каждой зоны фурри (старая группа «Furry Loot» заменяется). -1 -- нет Terrain
    public static int PlaceFurryLoot()
    {
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null) return -1;
        var prefabs = ForestLayout.LootPrefabs.Select(FindPrefab).ToArray();
        GameObject old = GameObject.Find(LootGroup);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var group = new GameObject(LootGroup);
        Undo.RegisterCreatedObjectUndo(group, "Лут у фурри");
        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Лут у фурри");
        int placed = 0;
        foreach (Vector2 spot in ForestLayout.FurrySpots)
        {
            List<Vector2> points = ForestLayout.LootSpots(spot, prefabs.Length);
            for (int i = 0; i < points.Count; i++)
            {
                if (prefabs[i] == null) continue;
                var pos = new Vector3(points[i].x, 0f, points[i].y);
                pos.y = terrain.transform.position.y + terrain.SampleHeight(pos);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], group.transform);
                go.transform.position = pos;
                ClearGrass(terrain, pos, LootClearing);
                placed++;
            }
        }
        for (int i = 0; i < prefabs.Length; i++)
            if (prefabs[i] == null) Debug.LogWarning($"[BeerAndDragon] Нет префаба {ForestLayout.LootPrefabs[i]} -- Tools > BeerAndDragon > Setup Player");
        EditorUtility.SetDirty(terrain.terrainData);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(group.scene);
        return placed;
    }

    const float LootClearing = 1.5f;   // м: трава под предметом убрана, иначе он прячется в ней

    // Убрать траву (детали Terrain) в круге radius вокруг pos
    public static void ClearGrass(Terrain terrain, Vector3 pos, float radius)
    {
        TerrainData d = terrain.terrainData;
        int res = d.detailResolution;
        if (res <= 0 || d.detailPrototypes.Length == 0) return;
        Vector3 o = terrain.transform.position;
        float cx = (pos.x - o.x) / d.size.x * res, cz = (pos.z - o.z) / d.size.z * res;
        float r = radius / d.size.x * res;
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cx - r), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(cx + r), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(cz - r), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt(cz + r), 0, res - 1);
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        for (int layer = 0; layer < d.detailPrototypes.Length; layer++)
        {
            int[,] map = d.GetDetailLayer(x0, z0, w, h, layer);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x0 + x + 0.5f - cx, dz = z0 + z + 0.5f - cz;
                    if (dx * dx + dz * dz <= r * r) map[z, x] = 0;
                }
            d.SetDetailLayer(x0, z0, layer, map);
        }
    }

    // Префаб пикапа по имени (где бы он ни лежал: Prefabs/Items или старая папка Generated)
    static GameObject FindPrefab(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }

    // ---------------------------------------------------------------- деревья

    public static void PlantForests(Terrain terrain, out int trees, out int bushes)
    {
        TerrainData d = terrain.terrainData;
        TreePrototype[] protos = d.treePrototypes;
        bool IsBush(int i) => protos[i].prefab != null && protos[i].prefab.name.StartsWith("bush");
        // виды деревьев -- те, что уже растут на уровне (их выбирали руками); нет таких -- все деревья
        List<int> treeKinds = d.treeInstances.Select(t => t.prototypeIndex).Distinct().Where(i => i < protos.Length && !IsBush(i)).ToList();
        if (treeKinds.Count == 0) treeKinds = Enumerable.Range(0, protos.Length).Where(i => !IsBush(i)).ToList();
        List<int> bushKinds = Enumerable.Range(0, protos.Length).Where(IsBush).ToList();
        trees = bushes = 0;
        if (treeKinds.Count == 0) return;

        Vector3 origin = terrain.transform.position, size = d.size;
        var taken = d.treeInstances.Select(t => new Vector2(origin.x + t.position.x * size.x, origin.z + t.position.z * size.z)).ToList();
        var rng = new System.Random(Seed);
        bool Keep(Vector2 p)
        {
            if ((p - ForestLayout.Spawn).sqrMagnitude < ForestLayout.SpawnClear * ForestLayout.SpawnClear) return false;
            float u = (p.x - origin.x) / size.x, v = (p.y - origin.z) / size.z;
            return u >= 0f && u <= 1f && v >= 0f && v <= 1f && d.GetSteepness(u, v) <= MaxSlope;
        }
        var all = new List<TreeInstance>(d.treeInstances);
        foreach (ForestLayout.Forest f in ForestLayout.Forests)
        {
            foreach (Vector2 p in ForestLayout.Scatter(f.Points, TreeSpacing, 0.8f, rng, taken, Keep))
            {
                all.Add(Instance(d, origin, p, treeKinds[rng.Next(treeKinds.Count)], 0.85f, 1.3f, rng));
                trees++;
            }
            if (bushKinds.Count == 0) continue;
            foreach (Vector2 p in ForestLayout.Scatter(f.Points, BushSpacing, 0.5f, rng, taken, Keep, edgeBand: 4f))
            {
                all.Add(Instance(d, origin, p, bushKinds[rng.Next(bushKinds.Count)], 0.8f, 1.2f, rng));
                bushes++;
            }
        }
        d.SetTreeInstances(all.ToArray(), true);
        terrain.Flush();
    }

    static TreeInstance Instance(TerrainData d, Vector3 origin, Vector2 p, int kind, float hMin, float hMax, System.Random rng)
    {
        float u = (p.x - origin.x) / d.size.x, v = (p.y - origin.z) / d.size.z;
        float h = Mathf.Lerp(hMin, hMax, (float)rng.NextDouble());
        return new TreeInstance
        {
            prototypeIndex = kind,
            position = new Vector3(u, 0f, v),            // высоту ставит SetTreeInstances(snapToHeightmap)
            heightScale = h,
            widthScale = h * Mathf.Lerp(0.9f, 1.1f, (float)rng.NextDouble()),
            rotation = (float)rng.NextDouble() * Mathf.PI * 2f,
            color = Color.white,
            lightmapColor = Color.white,
        };
    }

    // ---------------------------------------------------------------- лесная земля

    public static int PaintFloor(Terrain terrain)
    {
        TerrainData d = terrain.terrainData;
        int layer = EnsureFloorLayer(d);
        int res = d.alphamapResolution, n = d.alphamapLayers;
        float[,,] a = d.GetAlphamaps(0, 0, res, res);
        Vector3 origin = terrain.transform.position;
        int changed = 0;
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var p = new Vector2(origin.x + x / (res - 1f) * d.size.x, origin.z + z / (res - 1f) * d.size.z);
                float w = 0f;
                foreach (ForestLayout.Forest f in ForestLayout.Forests)
                {
                    Rect b = ForestLayout.Bounds(f.Points);
                    if (p.x < b.xMin - 2f || p.x > b.xMax + 2f || p.y < b.yMin - 2f || p.y > b.yMax + 2f) continue;
                    w = Mathf.Max(w, ForestLayout.FloorWeight(ForestLayout.EdgeDistance(f.Points, p)));
                }
                if (w <= a[z, x, layer]) continue;
                float rest = 0f;
                for (int l = 0; l < n; l++) if (l != layer) rest += a[z, x, l];
                for (int l = 0; l < n; l++)
                    a[z, x, l] = l == layer ? w : (rest > 1e-5f ? a[z, x, l] / rest * (1f - w) : (1f - w) / (n - 1));
                changed++;
            }
        d.SetAlphamaps(0, 0, a);
        return changed;
    }

    // Слой лесной земли: добавить в Terrain, если его нет (веса остальных слоёв сохраняются)
    static int EnsureFloorLayer(TerrainData d)
    {
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(FloorLayer);
        if (layer == null)
        {
            layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTexture),
                tileSize = new Vector2(3f, 3f),
                smoothness = 0f,
                metallic = 0f,
            };
            AssetDatabase.CreateAsset(layer, FloorLayer);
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
}
