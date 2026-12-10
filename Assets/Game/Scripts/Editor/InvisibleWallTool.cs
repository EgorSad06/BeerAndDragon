using UnityEditor;
using UnityEngine;

// Префаб невидимой стены (InvisibleWall) и пункт GameObject > BeerAndDragon > Invisible Wall:
// ставит стену из префаба туда, куда смотрит окно сцены (на землю под центром вида), и выделяет её -- тяни ручки масштаба.
public static class InvisibleWallTool
{
    public const string PrefabPath = GeneratedAssets.PrefabsRoot + "/Level/InvisibleWall.prefab";

    [MenuItem("Tools/BeerAndDragon/Build Invisible Wall Prefab")]
    public static GameObject BuildPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;
        GeneratedAssets.EnsureFolder(GeneratedAssets.PrefabsRoot + "/Level");
        GameObject go = new GameObject("InvisibleWall", typeof(BoxCollider));
        go.AddComponent<InvisibleWall>();
        go.layer = InvisibleWall.Layer;
        BoxCollider box = go.GetComponent<BoxCollider>();
        box.size = Vector3.one;
        box.center = new Vector3(0f, 0.5f, 0f);
        go.transform.localScale = new Vector3(10f, 5f, 0.5f);   // 10 м в ширину, 5 в высоту, 0.5 толщина
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        Debug.Log("[Wall] Префаб невидимой стены: " + PrefabPath);
        return prefab;
    }

    // Tools > BeerAndDragon > Wall In Terrain Edges
    // По каждому краю каждого Terrain открытой сцены -- невидимая стена во всю длину: снизу на 2 м ниже самой низкой
    // точки края, сверху на extraHeight выше самой высокой (не перепрыгнуть и не перелететь ударом с неба).
    // Стены лежат под объектом "Edge Walls" и пересоздаются при повторном запуске.
    public const float ExtraHeight = 25f;
    public const float Thickness = 1f;

    [MenuItem("Tools/BeerAndDragon/Wall In Terrain Edges")]
    public static int WallInTerrains()
    {
        GameObject prefab = BuildPrefab();
        Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        if (terrains.Length == 0)
        {
            Debug.LogWarning("[Wall] В открытой сцене нет Terrain.");
            return 0;
        }
        GameObject old = GameObject.Find("Edge Walls");
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject root = new GameObject("Edge Walls");
        Undo.RegisterCreatedObjectUndo(root, "Edge Walls");

        int walls = 0;
        foreach (Terrain t in terrains)
        {
            Vector3 o = t.transform.position, size = t.terrainData.size;
            // край: начало, направление вдоль, длина, сторона наружу
            var edges = new (string name, Vector3 from, Vector3 along, float length, Vector3 outward)[]
            {
                ("South", o, Vector3.right, size.x, Vector3.back),
                ("North", o + new Vector3(0f, 0f, size.z), Vector3.right, size.x, Vector3.forward),
                ("West", o, Vector3.forward, size.z, Vector3.left),
                ("East", o + new Vector3(size.x, 0f, 0f), Vector3.forward, size.z, Vector3.right),
            };
            foreach (var e in edges)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i <= 64; i++)
                {
                    Vector3 p = e.from + e.along * (e.length * i / 64f);
                    float y = o.y + t.SampleHeight(p);
                    lo = Mathf.Min(lo, y);
                    hi = Mathf.Max(hi, y);
                }
                float bottom = lo - 2f, top = hi + ExtraHeight;
                GameObject wall = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                wall.name = "Wall " + e.name;
                // стена снаружи края, вплотную к нему, и чуть длиннее -- углы закрыты
                Vector3 mid = e.from + e.along * (e.length * 0.5f) + e.outward * (Thickness * 0.5f);
                wall.transform.position = new Vector3(mid.x, bottom, mid.z);
                wall.transform.rotation = Quaternion.LookRotation(e.outward);   // толщина -- по Z, наружу
                wall.transform.localScale = new Vector3(e.length + Thickness * 2f, top - bottom, Thickness);
                walls++;
            }
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Wall] Невидимые стены по краям: {walls} шт. (объект \"Edge Walls\"). Сохрани сцену (Ctrl+S).");
        return walls;
    }

    [MenuItem("GameObject/BeerAndDragon/Invisible Wall", false, 11)]
    public static void Place(MenuCommand cmd)
    {
        GameObject prefab = BuildPrefab();
        GameObject wall = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        GameObjectUtility.SetParentAndAlign(wall, cmd.context as GameObject);
        if (cmd.context == null && SceneView.lastActiveSceneView != null)
        {
            Transform cam = SceneView.lastActiveSceneView.camera.transform;
            Vector3 p = SceneView.lastActiveSceneView.pivot;
            if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 1000f)) p = hit.point;
            wall.transform.position = p;
            Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            if (f.sqrMagnitude > 0.001f) wall.transform.rotation = Quaternion.LookRotation(f);   // лицом к камере
        }
        Undo.RegisterCreatedObjectUndo(wall, "Invisible Wall");
        Selection.activeGameObject = wall;
    }
}
