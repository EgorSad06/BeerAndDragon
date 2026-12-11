using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Префаб зоны-активатора (EventZone) и пункт GameObject > BeerAndDragon > Event Zone:
// ставит зону туда, куда смотрит окно сцены (на землю), и выделяет -- текст и действия задаются в инспекторе.
// Tools > BeerAndDragon > Add Example Event Zone -- пример в открытой сцене: зона в 10 м перед игроком.
public static class EventZoneTool
{
    public const string PrefabPath = GeneratedAssets.PrefabsRoot + "/Level/EventZone.prefab";

    [MenuItem("Tools/BeerAndDragon/Build Event Zone Prefab")]
    public static GameObject BuildPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;
        GeneratedAssets.EnsureFolder(GeneratedAssets.PrefabsRoot + "/Level");
        GameObject go = new GameObject("EventZone", typeof(BoxCollider));
        go.layer = InvisibleWall.Layer;
        BoxCollider box = go.GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = Vector3.one;
        box.center = new Vector3(0f, 0.5f, 0f);
        go.AddComponent<EventZone>();
        go.transform.localScale = new Vector3(4f, 3f, 4f);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        Debug.Log("[Zone] Префаб зоны-активатора: " + PrefabPath);
        return prefab;
    }

    [MenuItem("GameObject/BeerAndDragon/Event Zone", false, 12)]
    public static void Place(MenuCommand cmd)
    {
        GameObject zone = (GameObject)PrefabUtility.InstantiatePrefab(BuildPrefab());
        GameObjectUtility.SetParentAndAlign(zone, cmd.context as GameObject);
        if (cmd.context == null && SceneView.lastActiveSceneView != null)
        {
            Transform cam = SceneView.lastActiveSceneView.camera.transform;
            Vector3 p = SceneView.lastActiveSceneView.pivot;
            if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 1000f)) p = hit.point;
            zone.transform.position = p;
        }
        Undo.RegisterCreatedObjectUndo(zone, "Event Zone");
        Selection.activeGameObject = zone;
    }

    [MenuItem("Tools/BeerAndDragon/Add Example Event Zone")]
    public static void AddExample()
    {
        KnightMovement player = Object.FindFirstObjectByType<KnightMovement>();
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        Vector3 at = player != null ? player.transform.position + Vector3.forward * 10f : Vector3.forward * 10f;
        if (terrain != null) at.y = terrain.transform.position.y + terrain.SampleHeight(at);
        else at.y = 0f;

        GameObject root = GameObject.Find("Event Zones");
        if (root == null)
        {
            root = new GameObject("Event Zones");
            Undo.RegisterCreatedObjectUndo(root, "Event Zone");
        }
        GameObject zone = (GameObject)PrefabUtility.InstantiatePrefab(BuildPrefab(), root.transform);
        zone.name = "EventZone Example";
        zone.transform.position = at;
        EventZone z = zone.GetComponent<EventZone>();
        z.message = "Это зона-активатор. Текст меняется в инспекторе EventZone";
        z.duration = 4f;
        Undo.RegisterCreatedObjectUndo(zone, "Event Zone");
        EditorSceneManager.MarkSceneDirty(zone.scene);
        Selection.activeGameObject = zone;
        Debug.Log($"[Zone] Пример зоны у ({at.x:0.#}, {at.y:0.#}, {at.z:0.#}) -- зайди в неё в Play. Сохрани сцену (Ctrl+S).");
    }
}
