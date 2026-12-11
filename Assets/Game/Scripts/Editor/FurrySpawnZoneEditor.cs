using UnityEditor;
using UnityEngine;

// Зона появления фурри в редакторе: маркер на краю круга тянет радиус; создание из меню GameObject.
[CustomEditor(typeof(FurrySpawnZone))]
public class FurrySpawnZoneEditor : Editor
{
    void OnSceneGUI()
    {
        var zone = (FurrySpawnZone)target;
        Vector3 center = zone.transform.position;
        Vector3 edge = center + Vector3.right * zone.radius;
        Handles.color = new Color(1f, 0.55f, 0.8f);
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.Slider(edge, Vector3.right, HandleUtility.GetHandleSize(edge) * 0.12f,
                                       Handles.SphereHandleCap, 0f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Радиус зоны фурри");
            zone.radius = Mathf.Max(0.5f, moved.x - center.x);
        }
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var zone = (FurrySpawnZone)target;
        if (zone.furryPrefab == null)
            EditorGUILayout.HelpBox("Нет префаба фурри: Tools > BeerAndDragon > Build Furry Enemy.", MessageType.Warning);
        EditorGUILayout.HelpBox($"Появится фурри: {zone.count}. " +
                                "Круг виден только в редакторе; радиус -- маркер на краю круга.", MessageType.None);
        if (Application.isPlaying && !zone.HasSpawned && GUILayout.Button("Появиться сейчас")) zone.Spawn();
    }

    [MenuItem("GameObject/BeerAndDragon/Furry Spawn Zone", false, 11)]
    public static void Create(MenuCommand command)
    {
        var go = new GameObject("FurrySpawnZone");
        go.AddComponent<FurrySpawnZone>();             // Reset() подставит префаб фурри
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        if (command.context == null && SceneView.lastActiveSceneView != null)
            go.transform.position = SceneView.lastActiveSceneView.pivot;
        Undo.RegisterCreatedObjectUndo(go, "Зона фурри");
        Selection.activeObject = go;
    }
}
