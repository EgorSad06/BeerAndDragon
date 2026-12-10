using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > BeerAndDragon > Add Player To Scene
//   Переносит игрока из SampleScene в открытую сцену (делалось для Lvl1): рыцарь со всем, что на нём (камера, оружие,
//   инвентарь, скейт...), держатель камеры CameraHold, интерфейс GameHUD и EventSystem -- копируются одним
//   дублированием, поэтому ссылки между ними сохраняются. SampleScene не меняется.
//   - ставит рыцаря в центр Terrain (или в (0, 0, 0)), на ту же высоту над землёй, что и в SampleScene;
//   - другие камеры сцены (например стандартная Main Camera) выключаются -- иначе две камеры и два AudioListener;
//   - в сцене уже есть игрок -- ничего не делает.
public static class PlayerToSceneTool
{
    const string Source = "Assets/Game/Scenes/SampleScene.unity";
    static readonly string[] Companions = { "CameraHold", "GameHUD", "EventSystem" };

    [MenuItem("Tools/BeerAndDragon/Add Player To Scene")]
    public static void AddPlayer()
    {
        Scene target = SceneManager.GetActiveScene();
        if (target.path == Source)
        {
            Debug.LogWarning("[Player] Открыта SampleScene -- игрок там уже есть. Открой сцену, куда его добавить.");
            return;
        }
        if (target.GetRootGameObjects().Any(g => g.GetComponentInChildren<KnightMovement>(true) != null))
        {
            Debug.Log("[Player] В сцене " + target.name + " игрок уже есть.");
            return;
        }

        Scene src = SceneManager.GetSceneByPath(Source);
        bool opened = !src.isLoaded;
        if (opened) src = EditorSceneManager.OpenScene(Source, OpenSceneMode.Additive);
        try
        {
            GameObject player = src.GetRootGameObjects().FirstOrDefault(g => g.GetComponentInChildren<KnightMovement>(true) != null);
            if (player == null)
            {
                Debug.LogWarning("[Player] В SampleScene не нашёл игрока (KnightMovement).");
                return;
            }
            var roots = new List<GameObject> { player };
            roots.AddRange(src.GetRootGameObjects().Where(g => Companions.Contains(g.name)));
            float heightAboveGround = HeightAboveGround(player);

            // одним дублированием -- ссылки между игроком, камерой и HUD переходят на копии
            Selection.objects = roots.ToArray();
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            GameObject[] copies = Selection.gameObjects;
            GameObject playerCopy = copies.FirstOrDefault(g => g.GetComponentInChildren<KnightMovement>(true) != null);
            foreach (GameObject c in copies)
            {
                c.name = c.name.Replace("(Clone)", "").Trim();
                SceneManager.MoveGameObjectToScene(c, target);
                Undo.RegisterCreatedObjectUndo(c, "Add Player");
            }

            // в центр земли новой сцены, на ту же высоту над землёй
            Vector3 spawn = Vector3.zero;
            Terrain terrain = target.GetRootGameObjects().Select(g => g.GetComponentInChildren<Terrain>()).FirstOrDefault(t => t != null);
            if (terrain != null)
            {
                Vector3 c = terrain.transform.position + new Vector3(terrain.terrainData.size.x * 0.5f, 0f, terrain.terrainData.size.z * 0.5f);
                spawn = new Vector3(c.x, terrain.transform.position.y + terrain.SampleHeight(c), c.z);
            }
            spawn.y += heightAboveGround;
            Vector3 delta = spawn - playerCopy.transform.position;
            foreach (GameObject c in copies)
                if (!(c.transform is RectTransform) && c.GetComponent<Canvas>() == null && c.GetComponent<UnityEngine.EventSystems.EventSystem>() == null)
                    c.transform.position += delta;

            // лишние камеры сцены -- выключить
            Camera[] ours = copies.SelectMany(c => c.GetComponentsInChildren<Camera>(true)).ToArray();
            int disabled = 0;
            foreach (GameObject g in target.GetRootGameObjects())
                foreach (Camera cam in g.GetComponentsInChildren<Camera>())
                {
                    if (ours.Contains(cam) || !cam.gameObject.activeSelf) continue;
                    Undo.RecordObject(cam.gameObject, "Add Player");
                    cam.gameObject.SetActive(false);
                    disabled++;
                }

            Selection.activeGameObject = playerCopy;
            EditorSceneManager.MarkSceneDirty(target);
            Debug.Log($"[Player] Игрок добавлен в {target.name} у ({spawn.x:0.#}, {spawn.y:0.#}, {spawn.z:0.#}): " +
                      string.Join(", ", copies.Select(c => c.name)) + (disabled > 0 ? $"; выключено камер сцены: {disabled}" : "") + ". Сохрани сцену (Ctrl+S).");
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(src, true);
            SceneManager.SetActiveScene(target);
        }
    }

    // Насколько центр игрока выше земли под ним (в его родной сцене)
    static float HeightAboveGround(GameObject player)
    {
        Physics.SyncTransforms();
        Vector3 p = player.transform.position;
        float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.IsChildOf(player.transform) || h.transform.gameObject.scene != player.scene) continue;   // только земля той же сцены
            best = Mathf.Min(best, h.distance - 0.5f);
        }
        return best < float.MaxValue ? Mathf.Max(best, 0f) + 0.05f : 1.1f;
    }
}
