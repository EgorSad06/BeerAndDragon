using System.IO;
using UnityEditor;
using UnityEngine;

// Паркур (зацеп за стену WallClimb, автобег по стене WallRunSurface) удалён: на уровнях не использовался.
// Задача метки noparkour: во всех сценах с игрока (объекты с KnightMovement) снять оставшиеся от них
// компоненты без скрипта. Чужие объекты не трогает.
public static class ParkourCleanupTool
{
    public static int Run()
    {
        int removed = 0;
        foreach (string path in Directory.GetFiles("Assets/Game/Scenes", "*.unity"))
        {
            string p = path.Replace('\\', '/');
            CorridorTool.EditSavedScene(p, s =>
            {
                foreach (GameObject root in s.GetRootGameObjects())
                    foreach (KnightMovement km in root.GetComponentsInChildren<KnightMovement>(true))
                        removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(km.gameObject);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(s);
            });
        }
        Debug.Log("[BeerAndDragon] Паркур убран с игрока: компонентов снято " + removed);
        return removed;
    }
}
