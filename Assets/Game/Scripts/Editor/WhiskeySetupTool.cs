using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using A = ArtUpgradeTool;
using G = GeneratedAssets;

// Tools > BeerAndDragon > Setup Whiskey
//   Виски -- как банка энергетика, только эффект другой (ConsumableEffect.DamageBoost: урон выше, камеру шатает):
//   - бутылка из PS1 Bottles Asset Pack, у которой больше всего развёртки на чёрной этикетке виски;
//   - Held_Whiskey (в руке, ноль -- горлышко: его подносим ко рту), Pickup_Whiskey (крутится на земле), иконка;
//   - предмет Whiskey.asset (Drink, 1.2 с, урон x1.5 на 12 с, до 3 в стопке);
//   - две бутылки на уровне (LevelPickups/Whiskey).
// Можно запускать повторно.
public static class WhiskeySetupTool
{
    const string PackDir = "Assets/Game/Assets/things/PS1BottlesAssetPackV1.1/PS1BottlesAssetPack";
    const string Atlas = PackDir + "/Textures/256 Pixels/Bottles_D.png";   // 256 px -- PS1-вид
    // Где в атласе чёрная этикетка виски (UV, низ = 0)
    static readonly Rect LabelUV = new Rect(0.65f, 0.17f, 0.32f, 0.10f);
    const float BottleHeight = 0.24f;
    const string ItemPath = G.ItemsDir + "/Whiskey.asset";

    // Точки под SampleScene (x, z): у старта и у дальней площадки -- рядом с другими предметами
    static readonly Vector2[] Spots = { new Vector2(-9.5f, 6f), new Vector2(-30f, 5f) };

    [MenuItem("Tools/BeerAndDragon/Setup Whiskey")]
    public static void Setup()
    {
        Mesh mesh = FindBottle(out float share);
        if (mesh == null)
        {
            Debug.LogWarning("[Whiskey] Не нашёл бутылку с этикеткой виски в " + PackDir);
            return;
        }
        Debug.Log($"[Whiskey] Бутылка: {mesh.name} ({share:P0} развёртки на этикетке)");
        G.EnsureFolder(G.PrefabsDir);
        G.EnsureFolder(G.ItemsDir);
        G.EnsureFolder(G.IconsDir);

        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(Atlas);
        if (ti != null && ti.filterMode != FilterMode.Point)
        {
            ti.filterMode = FilterMode.Point;
            ti.SaveAndReimport();
        }
        Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Atlas);
        Material mat = G.Material("M_Whiskey", G.Lit, Color.white, atlas, 0.1f, 0.75f);   // стекло блестит

        // В руке: вертикально, ноль -- горлышко
        Matrix4x4 upright = A.UprightMatrix(mesh);
        Bounds b = A.TransformedBounds(mesh, upright);
        float k = BottleHeight / Mathf.Max(0.0001f, b.size.y);
        Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z) * k;
        Matrix4x4 held = Matrix4x4.TRS(-top, Quaternion.identity, Vector3.one) * Matrix4x4.Scale(Vector3.one * k) * upright;
        GameObject heldRoot = new GameObject("Held_Whiskey");
        A.MeshChild("Model", heldRoot.transform, mesh, mat, held);
        GameObject heldPrefab = G.SavePrefab(heldRoot, "Held_Whiskey");

        // Иконка: бутылка этикеткой к нам
        Texture2D readable = A.LoadReadable(Atlas);
        Matrix4x4 front = Matrix4x4.Rotate(Quaternion.Euler(8f, BestYaw(mesh, upright), 0f)) * upright;
        Sprite icon = A.SaveIcon(A.RenderIcon(mesh, front, readable, 128, true), "Icon_Whiskey");

        ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(item, ItemPath);
        }
        item.displayName = "Виски";
        item.description = "Урон x1.5 на 12 секунд, но мир шатается. Стакается по времени.";
        item.kind = ItemDefinition.ItemKind.Consumable;
        item.effect = ItemDefinition.ConsumableEffect.DamageBoost;
        item.amount = 1.5f;
        item.duration = 12f;
        item.maxStack = 3;
        item.useStyle = ItemDefinition.UseStyle.Drink;
        item.useTime = 1.2f;
        item.heldPrefab = heldPrefab;
        if (icon != null) item.icon = icon;
        ItemDefinition monster = AssetDatabase.LoadAssetAtPath<ItemDefinition>(G.ItemsDir + "/MonsterEnergy.asset");
        if (monster != null && item.useSound == null) item.useSound = monster.useSound;
        EditorUtility.SetDirty(item);

        // На земле
        GameObject root = G.PickupBase("Pickup_Whiskey", out Transform visual);
        GameObject model = A.MeshChild("Model", visual, mesh, mat, upright);
        G.FitToSize(model.transform, 0.5f);
        ItemPickup pickup = root.AddComponent<ItemPickup>();
        pickup.item = item;
        pickup.count = 1;
        pickup.visual = visual;
        G.SavePrefab(root, "Pickup_Whiskey");

        AssetDatabase.SaveAssets();
        int placed = PlaceInScene();
        Debug.Log($"[Whiskey] Готово: предмет {ItemPath}, бутылок на уровне: {placed}. Сохрани сцену (Ctrl+S).");
    }

    // Бутылки на уровень (LevelPickups/Whiskey); зовёт и Place Level Pickups, чтобы они не терялись при перекладке
    internal static int PlaceInScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(G.PrefabsDir + "/Pickup_Whiskey.prefab");
        if (prefab == null || Object.FindFirstObjectByType<KnightMovement>() == null) return 0;   // нет префаба / не уровень
        Physics.SyncTransforms();
        GameObject level = GameObject.Find("LevelPickups");
        if (level == null)
        {
            level = new GameObject("LevelPickups");
            Undo.RegisterCreatedObjectUndo(level, "Place Whiskey");
        }
        Transform old = level.transform.Find("Whiskey");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        GameObject group = new GameObject("Whiskey");
        Undo.RegisterCreatedObjectUndo(group, "Place Whiskey");
        group.transform.SetParent(level.transform, false);

        int placed = 0;
        foreach (Vector2 s in Spots)
        {
            if (!SkateSetupTool.GroundAt(s.x, s.y, out Vector3 p)) continue;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            go.transform.position = p;
            placed++;
        }
        EditorSceneManager.MarkSceneDirty(group.scene);
        return placed;
    }

    // Бутылка из пака, у которой больше всего развёртки попадает на этикетку виски
    static Mesh FindBottle(out float bestShare)
    {
        Mesh best = null;
        bestShare = 0f;
        if (!Directory.Exists(PackDir + "/Assets")) return null;
        foreach (string file in Directory.GetFiles(PackDir + "/Assets", "*_SM.fbx"))
        {
            if (file.Contains("Combined")) continue;   // все бутылки одним мешем -- не то
            foreach (Mesh m in AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\', '/')).OfType<Mesh>())
            {
                Vector2[] uv = m.uv;
                if (uv.Length == 0) continue;
                float share = uv.Count(p => LabelUV.Contains(p)) / (float)uv.Length;
                if (share > bestShare)
                {
                    bestShare = share;
                    best = m;
                }
            }
        }
        return best;
    }

    // Поворот вокруг вертикали, при котором к камере (+Z) обращено больше всего этикетки
    static float BestYaw(Mesh mesh, Matrix4x4 upright)
    {
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] tris = mesh.triangles;
        float bestYaw = 0f, bestArea = -1f;
        for (int yaw = 0; yaw < 360; yaw += 15)
        {
            Matrix4x4 m = Matrix4x4.Rotate(Quaternion.Euler(0f, yaw, 0f)) * upright;
            float centerZ = A.TransformedBounds(mesh, m).center.z;
            float area = 0f;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector2 c = (uv[tris[i]] + uv[tris[i + 1]] + uv[tris[i + 2]]) / 3f;
                if (!LabelUV.Contains(c)) continue;
                Vector3 a = m.MultiplyPoint3x4(v[tris[i]]), b = m.MultiplyPoint3x4(v[tris[i + 1]]), d = m.MultiplyPoint3x4(v[tris[i + 2]]);
                if ((a.z + b.z + d.z) / 3f <= centerZ) continue;
                area += Mathf.Abs(Vector3.Cross(b - a, d - a).z);
            }
            if (area > bestArea)
            {
                bestArea = area;
                bestYaw = yaw;
            }
        }
        return bestYaw;
    }
}
