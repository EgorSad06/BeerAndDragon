using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using G = GeneratedAssets;

// Tools > BeerAndDragon > Add Tree Brush
//   Деревья и кусты из tree_pack_1.1 -- в кисть Terrain (Paint Trees): у всех Terrain в открытой сцене появляются
//   прототипы деревьев, их можно рисовать кистью, раскидывать Mass Place Trees и т.д.
//   - для каждой модели -- префаб в Assets/Game/Prefabs/Trees: LODGroup на корне (так Terrain принимает модель
//     с рендерером внутри), у деревьев -- CapsuleCollider по стволу (Terrain Collider -> Enable Tree Colliders),
//     кусты без коллайдера -- сквозь них ходят;
//   - материалы листвы -- с GPU instancing (Terrain рисует деревья пачками);
//   - если пак ещё не подготовлен (нет tree_pack_1.1/Materials_URP) -- сначала Prepare New Asset Packs (текстуры, вырез листвы).
// Можно запускать повторно: прототипы не дублируются, уже нарисованные деревья остаются.
public static class TreeBrushTool
{
    const string PackDir = "Assets/Game/Assets/tree_pack_1.1/tree_pack_1.1";
    const string PrefabDir = "Assets/Game/Prefabs/Trees";

    [MenuItem("Tools/BeerAndDragon/Add Tree Brush")]
    public static void Add()
    {
        Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        if (terrains.Length == 0)
        {
            Debug.LogWarning("[Trees] В открытой сцене нет Terrain -- сначала Tools > BeerAndDragon > Make Grass Ground.");
            return;
        }
        foreach (Terrain t in terrains)
        {
            int added = Apply(t.terrainData);
            Debug.Log($"[Trees] {t.name}: в кисти Paint Trees {t.terrainData.treePrototypes.Length} деревьев/кустов (новых {added}).");
        }
        EditorSceneManager.MarkSceneDirty(terrains[0].gameObject.scene);
    }

    // Добавить прототипы деревьев в TerrainData (зовёт и Make Grass Ground, чтобы кисть была сразу)
    public static int Apply(TerrainData data)
    {
        List<GameObject> prefabs = BuildPrefabs();
        if (prefabs.Count == 0) return 0;
        var list = data.treePrototypes.ToList();
        int added = 0;
        foreach (GameObject p in prefabs)
        {
            if (list.Any(tp => tp.prefab == p)) continue;
            list.Add(new TreePrototype { prefab = p, bendFactor = 0f });
            added++;
        }
        data.treePrototypes = list.ToArray();
        data.RefreshPrototypes();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return added;
    }

    static List<GameObject> BuildPrefabs()
    {
        var result = new List<GameObject>();
        string models = PackDir + "/models";
        if (!Directory.Exists(models))
        {
            Debug.LogWarning("[Trees] Нет пака " + models);
            return result;
        }
        if (!Directory.Exists("Assets/Game/Assets/tree_pack_1.1/Materials_URP")) AssetPrepTool.Prepare();   // текстуры и вырез листвы
        G.EnsureFolder(PrefabDir);

        foreach (string file in Directory.GetFiles(models, "*.fbx").OrderBy(f => f))
        {
            string path = file.Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(path);
            string prefabPath = PrefabDir + "/" + name + ".prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null)
            {
                result.Add(existing);
                continue;
            }
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fbx == null) continue;

            GameObject root = new GameObject(name);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            foreach (Material m in renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null))
                if (!m.enableInstancing && AssetDatabase.GetAssetPath(m).EndsWith(".mat"))
                {
                    m.enableInstancing = true;
                    EditorUtility.SetDirty(m);
                }
            LODGroup lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.01f, renderers) });
            lod.RecalculateBounds();

            if (!name.StartsWith("bush"))
            {
                Bounds b = Bounds(renderers, root.transform);
                CapsuleCollider c = root.AddComponent<CapsuleCollider>();
                c.radius = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.06f, 0.25f, 0.6f);   // ствол
                c.height = b.size.y;
                c.center = new Vector3(0f, b.min.y + b.size.y * 0.5f, 0f);
            }
            result.Add(PrefabUtility.SaveAsPrefabAsset(root, prefabPath));
            Object.DestroyImmediate(root);
        }
        return result;
    }

    static Bounds Bounds(Renderer[] renderers, Transform space)
    {
        Bounds b = new Bounds(space.position, Vector3.zero);
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        b.center -= space.position;
        return b;
    }
}
