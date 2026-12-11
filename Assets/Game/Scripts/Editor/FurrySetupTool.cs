using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Фурри: материалы спрайтов, префаб и зоны на уровне «Лес».
//  - Build Furry Enemy: на каждую картинку enemies/Furries/furry_N.png -- свой материал (URP Unlit, вырезка по
//    альфе, без отсечения граней) и префаб Prefabs/Enemies/Furry: CharacterController + Damageable + FurryEnemy,
//    дочерний квадрат Sprite; звуки -- Sounds/Furry (nya, wilhelm_scream).
//  - Place Furry Zones In Level: в открытой сцене с Terrain (Lvl1) -- группа «Furry Zones» из зон FurrySpawnZone
//    в красных кружках эскиза уровня -- ForestLayout.FurrySpots (фурри появляются, когда игрок подходит).
public static class FurrySetupTool
{
    public const string TexDir = "Assets/Game/Assets/enemies/Furries/";
    public const string MatDir = TexDir + "Materials/";
    public const string SoundDir = "Assets/Game/Assets/Sounds/Furry/";
    public const string PrefabPath = "Assets/Game/Prefabs/Enemies/Furry.prefab";
    public const string ZonesName = "Furry Zones";

    // Зоны на уровне -- красные кружки эскиза уровня (ForestLayout.FurrySpots, мировые X, Z), по ZoneCount фурри
    public static Vector2[] LevelZones => ForestLayout.FurrySpots;
    public const int ZoneCount = 3;

    [MenuItem("Tools/BeerAndDragon/Build Furry Enemy")]
    public static GameObject BuildPrefab()
    {
        List<Material> skins = BuildMaterials();
        if (skins.Count == 0)
        {
            Debug.LogError("[BeerAndDragon] Нет картинок фурри в " + TexDir);
            return null;
        }

        var root = new GameObject("Furry");
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 50f;
        cc.stepOffset = 0.4f;
        cc.skinWidth = 0.05f;

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = skins[0];
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;

        var health = root.AddComponent<Damageable>();
        health.maxHealth = 45f;
        health.destroyOnDeath = false;

        var furry = root.AddComponent<FurryEnemy>();
        furry.skins = skins.ToArray();
        furry.sprite = quad.transform;
        furry.nya = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + "nya.wav");
        furry.deathScream = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + "wilhelm_scream.wav");
        Texture t = skins[0].mainTexture;
        quad.transform.localScale = new Vector3(furry.height * t.width / t.height, furry.height, 1f);
        quad.transform.localPosition = new Vector3(0f, furry.height * 0.5f, 0f);

        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log($"[BeerAndDragon] Префаб фурри: {PrefabPath} ({skins.Count} картинок)");
        return prefab;
    }

    // Материал на каждую картинку (отдельные материалы, а не MaterialPropertyBlock: вспышку урона Damageable
    // делает через MPB и потом сбрасывает его)
    public static List<Material> BuildMaterials()
    {
        var list = new List<Material>();
        Directory.CreateDirectory(MatDir);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        for (int i = 1; ; i++)
        {
            string texPath = TexDir + "furry_" + i + ".png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) break;
            string matPath = MatDir + "furry_" + i + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f, 1f));
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            list.Add(m);
        }
        AssetDatabase.SaveAssets();
        return list;
    }

    [MenuItem("Tools/BeerAndDragon/Place Furry Zones In Level")]
    public static void PlaceZonesMenu() => PlaceZones(true);

    // rebuild -- заменить уже стоящую группу зон (иначе, если она есть, ничего не делать)
    public static void PlaceZones(bool rebuild = false)
    {
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null)
        {
            Debug.LogWarning("[BeerAndDragon] Зоны фурри ставятся в сцене с Terrain (уровень «Лес», Lvl1).");
            return;
        }
        GameObject old = GameObject.Find(ZonesName);
        if (old != null && rebuild) Undo.DestroyObjectImmediate(old);
        else if (old != null)
        {
            Debug.Log($"[BeerAndDragon] «{ZonesName}» уже есть в сцене -- не трогаю.");
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = BuildPrefab();

        var group = new GameObject(ZonesName);
        Undo.RegisterCreatedObjectUndo(group, "Зоны фурри");
        int n = 0;
        foreach (Vector2 spot in LevelZones)
        {
            Vector3 pos = new Vector3(spot.x, 0f, spot.y);
            pos.y = terrain.transform.position.y + terrain.SampleHeight(pos);
            var go = new GameObject("FurrySpawnZone_" + (++n));
            go.transform.SetParent(group.transform, false);
            go.transform.position = pos;
            var zone = go.AddComponent<FurrySpawnZone>();
            zone.furryPrefab = prefab;
            zone.count = ZoneCount;
            zone.radius = 6f;
            zone.spawnWhen = FurrySpawnZone.When.PlayerNear;
            zone.triggerDistance = 15f;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(group.scene);
        Debug.Log($"[BeerAndDragon] Зоны фурри: {n} шт. в «{ZonesName}».");
    }
}
