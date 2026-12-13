using System.Linq;
using UnityEditor;
using UnityEngine;

// Resources/ItemCatalog: все предметы проекта (ItemDefinition) -- по ним сохранения находят предметы по имени.
// Новый предмет -- Tools/BeerAndDragon/Refresh Item Catalog. Там же префаб скейта (вызов на T на любом уровне).
public static class ItemCatalogTool
{
    const string Path = "Assets/Game/Resources/" + ItemCatalog.ResourcePath + ".asset";

    [MenuItem("Tools/BeerAndDragon/Refresh Item Catalog")]
    public static void Refresh()
    {
        var cat = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Path);
        if (cat == null) { cat = ScriptableObject.CreateInstance<ItemCatalog>(); AssetDatabase.CreateAsset(cat, Path); }
        cat.items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Game" })
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null).OrderBy(i => i.name).ToArray();
        cat.skateboard = AssetDatabase.LoadAssetAtPath<GameObject>(Level2Tool.SkatePrefab);
        EditorUtility.SetDirty(cat);
        AssetDatabase.SaveAssets();
        Debug.Log("[BeerAndDragon] ItemCatalog: " + cat.items.Length + " предметов");
    }
}
