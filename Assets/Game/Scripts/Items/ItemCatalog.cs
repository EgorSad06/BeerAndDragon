using UnityEngine;

// Все предметы игры по имени ассета -- для сохранений (SaveGame): в файле предмет записан именем, а в новой сцене
// его ассет может быть ещё не загружен. Список -- Resources/ItemCatalog (Tools/BeerAndDragon/Refresh Item Catalog
// собирает все ItemDefinition проекта). Нет в списке -- ищем среди уже загруженных. Там же префаб скейта: он с
// вечеринки Арлекино остаётся навсегда, вызывается на T на любом уровне (SkateSummoner).
[CreateAssetMenu(menuName = "BeerAndDragon/Item Catalog", fileName = "ItemCatalog")]
public class ItemCatalog : ScriptableObject
{
    public const string ResourcePath = "ItemCatalog";
    public ItemDefinition[] items = new ItemDefinition[0];
    public GameObject skateboard;

    private static ItemCatalog loaded;

    public static GameObject Skateboard
    {
        get
        {
            if (loaded == null) loaded = Resources.Load<ItemCatalog>(ResourcePath);
            return loaded != null ? loaded.skateboard : null;
        }
    }

    public static ItemDefinition Find(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (loaded == null) loaded = Resources.Load<ItemCatalog>(ResourcePath);
        if (loaded != null)
            foreach (ItemDefinition i in loaded.items)
                if (i != null && i.name == name) return i;
        foreach (ItemDefinition i in Resources.FindObjectsOfTypeAll<ItemDefinition>())
            if (i != null && i.name == name) return i;
        return null;
    }
}
