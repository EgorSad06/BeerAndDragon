using UnityEditor;
using UnityEngine;

// Тестовый особый предмет в SampleScene: золотая банка «Монстра» в столбе света перед игроком.
// Коснулся -- экран особого предмета (SpecialItemReveal), кликнул -- банка в инвентаре.
// Задача метки "specialtest" или Tools > BeerAndDragon > Special Item Test.
public static class SpecialItemTestTool
{
    public const string ScenePath = "Assets/Game/Scenes/SampleScene.unity";
    public const string RootName = "SpecialItem_Test";
    public const string Dir = "Assets/Game/Assets/SpecialItem/";
    public const string ItemPath = Dir + "Item_TestSpecial.asset";
    public const string ModelPrefab = "Assets/Game/Prefabs/Items/Held_Monster.prefab";
    public const string IconSource = "Assets/Game/Assets/guns/Generated/Items/MonsterEnergy.asset";
    public const float AheadOfPlayer = 5f;

    [MenuItem("Tools/BeerAndDragon/Special Item Test")]
    public static void Apply() => CorridorTool.EditSavedScene(ScenePath, s =>
    {
        foreach (GameObject r in s.GetRootGameObjects())
            if (r.name == RootName) Object.DestroyImmediate(r);
        GameObject go = Build();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);
        go.transform.position = Spot(s);
    });

    // Перед игроком (по его взгляду), на земле
    static Vector3 Spot(UnityEngine.SceneManagement.Scene s)
    {
        Transform player = null;
        foreach (GameObject r in s.GetRootGameObjects())
        {
            var k = r.GetComponentInChildren<KnightMovement>(true);
            if (k != null) { player = k.transform; break; }
        }
        Vector3 p = player != null ? player.position + Flat(player.forward) * AheadOfPlayer : Vector3.zero;
        if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
        return p;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }

    public static GameObject Build()
    {
        var go = new GameObject(RootName);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 1f, 0f);
        box.size = new Vector3(1.4f, 2f, 1.4f);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        visual.localPosition = new Vector3(0f, 1.1f, 0f);
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefab);
        if (model != null)
        {
            var m = (GameObject)PrefabUtility.InstantiatePrefab(model, visual);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localScale = Vector3.one * 2.5f;
            foreach (var mb in m.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
        }

        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.8f, 0.3f);
        light.intensity = 1.5f;
        light.range = 5f;

        var pick = go.AddComponent<SpecialItemPickup>();
        pick.item = Item();
        pick.visual = visual;
        pick.model = model;
        pick.title = "Золотой Монстр";
        pick.description = "Тестовый особый предмет. Говорят, одна банка -- и ты видишь звуки.";
        pick.aura = new Color(1f, 0.78f, 0.25f);
        return go;
    }

    public static ItemDefinition Item()
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPath);
        if (item == null)
        {
            System.IO.Directory.CreateDirectory(Dir);
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(item, ItemPath);
        }
        item.displayName = "Золотой Монстр";
        item.description = "Тестовый особый предмет.";
        item.kind = ItemDefinition.ItemKind.Quest;
        item.maxStack = 1;
        var src = AssetDatabase.LoadAssetAtPath<ItemDefinition>(IconSource);
        if (src != null) item.icon = src.icon;
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssets();
        return item;
    }
}
