using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using G = GeneratedAssets;

// Tools > BeerAndDragon > Place VFX Showcase
//   Витрина эффектов из VFX Pack (Brady Games): дождь, ливень, снег, листопад, лепестки.
//   - пак рассчитан на встроенный рендер (в URP он розовый): материалы переводятся на URP Particles/Unlit,
//     стандартный материал частиц в префабах -- на ParticlesUnlit из URP;
//   - на уровне ищется ровное свободное место рядом с игроком; там сетка зон 4 x 2: на каждой площадка,
//     эффект (ужат под размер зоны; частиц в Density раз гуще, они в SizeBoost раз крупнее и плотнее -- чтобы было
//     отчётливо видно) и табличка с названием, обращённая к -Z;
//   - всё лежит под объектом "VFX Showcase" и пересоздаётся при повторном запуске.
// Эффекты идут в Play (в редакторе частицы видны у выделенного объекта).
public static class VfxShowcaseTool
{
    public const string PackDir = "Assets/Game/Assets/vfx/VFX Pack - Brady Games/VFX Brady Games";
    public const string EffectsDir = "Assets/Game/Prefabs/VFX";   // префабы эффектов пака
    const string UrpParticles = "Universal Render Pipeline/Particles/Unlit";
    const string UrpDefaultParticle = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
    const string RootName = "VFX Showcase";
    const float Zone = 7f;           // сторона площадки, м
    const float Step = 9.5f;         // шаг сетки, м
    const int Columns = 4;
    const float Density = 5f;        // во сколько раз больше частиц, чем в паке
    const float MinRate = 25f;       // и не меньше стольких в секунду (листопад в паке совсем редкий)
    const float SizeBoost = 1.35f;   // во сколько раз крупнее
    const float AlphaBoost = 1.6f;   // во сколько раз плотнее (непрозрачнее)

    [MenuItem("Tools/BeerAndDragon/Place VFX Showcase")]
    public static void Place()
    {
        string effectsDir = EffectsDir;
        if (!Directory.Exists(effectsDir))
        {
            Debug.LogWarning("[VFX] Нет пака эффектов " + effectsDir);
            return;
        }
        FixPackForUrp();

        string[] prefabs = Directory.GetFiles(effectsDir, "*.prefab").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();
        Physics.SyncTransforms();

        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        Vector3 origin = FindOpenArea(prefabs.Length, out int clearZones);
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Place VFX Showcase");
        root.transform.position = origin;

        Material[] pads =
        {
            G.Material("M_VfxPadA", G.Lit, new Color(0.22f, 0.24f, 0.28f), null),
            G.Material("M_VfxPadB", G.Lit, new Color(0.3f, 0.27f, 0.22f), null),
        };
        Material wood = G.Material("M_VfxSign", G.Lit, new Color(0.35f, 0.22f, 0.12f), null);

        Sign(root.transform, "VFX SHOWCASE", Ground(origin + new Vector3((Columns - 1) * Step * 0.5f, 0f, -Zone * 0.5f - 3f), origin.y), wood, 2.2f, 5f);

        for (int i = 0; i < prefabs.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[i]);
            if (prefab == null) continue;
            Vector3 c = Ground(origin + new Vector3((i % Columns) * Step, 0f, (i / Columns) * Step), origin.y);

            GameObject zone = new GameObject(prefab.name);
            zone.transform.SetParent(root.transform, false);
            zone.transform.position = c;

            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(pad.GetComponent<Collider>());   // не мешает ходить
            pad.name = "Pad";
            pad.transform.SetParent(zone.transform, false);
            pad.transform.localPosition = Vector3.up * 0.02f;
            pad.transform.localScale = new Vector3(Zone, 0.04f, Zone);
            pad.GetComponent<Renderer>().sharedMaterial = pads[i % 2];

            GameObject fx = (GameObject)PrefabUtility.InstantiatePrefab(prefab, zone.transform);
            fx.transform.localPosition = Vector3.up * Mathf.Max(5f, prefab.transform.localPosition.y);
            fx.transform.localRotation = prefab.transform.localRotation;
            FitToZone(fx);

            Sign(zone.transform, prefab.name, c + new Vector3(0f, 0f, -Zone * 0.5f - 0.6f), wood, 1f, 2.8f);
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[VFX] Витрина: {prefabs.Length} эффектов у ({origin.x:0.#}, {origin.y:0.#}, {origin.z:0.#}), свободных зон {clearZones}/{prefabs.Length}. " +
                  "Объект \"VFX Showcase\"; эффекты идут в Play. Сохрани сцену (Ctrl+S).");
    }

    // ---------------------------------------------------------------- пак под URP

    public static void FixPackForUrp()
    {
        Shader urp = Shader.Find(UrpParticles);
        if (urp == null)
        {
            Debug.LogWarning("[VFX] Нет шейдера " + UrpParticles);
            return;
        }
        int mats = 0, renderers = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { PackDir }))
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || IsUrp(m)) continue;
            Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Color color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            m.shader = urp;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            ItemUser.SetupTransparent(m);
            EditorUtility.SetDirty(m);
            mats++;
        }

        Material fallback = AssetDatabase.LoadAssetAtPath<Material>(UrpDefaultParticle);
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PackDir, EffectsDir }.Where(AssetDatabase.IsValidFolder).ToArray()))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            bool changed = false;
            foreach (ParticleSystemRenderer r in contents.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                Material[] list = r.sharedMaterials;
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] != null && IsUrp(list[i])) continue;
                    if (list[i] == null && i > 0) continue;   // пустой слот под след -- не трогаем
                    list[i] = fallback;
                    changed = true;
                    renderers++;
                }
                r.sharedMaterials = list;
                if (r.trailMaterial != null && !IsUrp(r.trailMaterial))
                {
                    r.trailMaterial = fallback;
                    changed = true;
                }
            }
            if (changed) PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
        }
        AssetDatabase.SaveAssets();
        if (mats + renderers > 0) Debug.Log($"[VFX] Переведено на URP: материалов {mats}, слотов частиц {renderers}");
    }

    static bool IsUrp(Material m) => m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline");

    // ---------------------------------------------------------------- место

    // Ровное свободное место для сетки зон: перебираем точки вокруг игрока, у каждой считаем, сколько зон
    // стоят на полу на одной высоте без препятствий; берём лучшую, при равенстве -- ближе к игроку
    static Vector3 FindOpenArea(int zones, out int bestClear)
    {
        KnightMovement player = Object.FindFirstObjectByType<KnightMovement>();
        Vector3 center = player != null ? player.transform.position : Vector3.zero;

        Vector3 best = center + new Vector3(0f, 0f, 15f);
        bestClear = -1;
        float bestDist = float.MaxValue;
        for (float dx = -80f; dx <= 80f; dx += 8f)
            for (float dz = -80f; dz <= 80f; dz += 8f)
            {
                Vector3 o = center + new Vector3(dx, 0f, dz);
                if (!Physics.Raycast(new Vector3(o.x, center.y + 40f, o.z), Vector3.down, out RaycastHit h, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                int clear = 0;
                for (int i = 0; i < zones; i++)
                    if (ZoneClear(h.point + new Vector3((i % Columns) * Step, 0f, (i / Columns) * Step), h.point.y)) clear++;
                float dist = dx * dx + dz * dz;
                if (clear > bestClear || (clear == bestClear && dist < bestDist))
                {
                    bestClear = clear;
                    bestDist = dist;
                    best = h.point;
                }
            }
        bestClear = Mathf.Min(bestClear, zones);
        return best;
    }

    static bool ZoneClear(Vector3 c, float height)
    {
        if (!Physics.Raycast(c + Vector3.up * 30f, Vector3.down, out RaycastHit h, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;
        if (Mathf.Abs(h.point.y - height) > 0.4f) return false;   // ступенька или яма
        return !Physics.CheckBox(h.point + Vector3.up * 1.6f, new Vector3(Zone * 0.5f, 1.4f, Zone * 0.5f), Quaternion.identity,
                                 Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    static Vector3 Ground(Vector3 p, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, out RaycastHit h, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return h.point;
        return new Vector3(p.x, fallbackY, p.z);
    }

    // ---------------------------------------------------------------- эффект в зоне

    // Эффекты пака рассчитаны на 15-50 м; ужимаем область рождения частиц до зоны, частоту -- по площади
    static void FitToZone(GameObject fx)
    {
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var shape = ps.shape;
            if (!shape.enabled) continue;
            bool round = shape.shapeType == ParticleSystemShapeType.Sphere || shape.shapeType == ParticleSystemShapeType.Hemisphere
                         || shape.shapeType == ParticleSystemShapeType.Circle || shape.shapeType == ParticleSystemShapeType.Cone;
            float unit = round ? shape.radius * 2f : 1f;
            Vector3 s = shape.scale;
            float size = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) * unit;
            if (size <= Zone * 0.9f) continue;
            float f = Zone * 0.9f / size;
            shape.scale = round ? s * f : new Vector3(s.x * f, s.y, s.z * f);
            var emission = ps.emission;
            emission.rateOverTimeMultiplier *= f * f;
            emission.rateOverDistanceMultiplier *= f * f;
        }
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true)) Boost(ps);
    }

    // Отчётливее: гуще, крупнее, плотнее; запас частиц под новую частоту
    static void Boost(ParticleSystem ps)
    {
        var emission = ps.emission;
        emission.rateOverTimeMultiplier *= Density;
        if (emission.rateOverTimeMultiplier > 0f) emission.rateOverTimeMultiplier = Mathf.Max(emission.rateOverTimeMultiplier, MinRate);
        emission.rateOverDistanceMultiplier *= Density;
        var main = ps.main;
        main.startSizeMultiplier *= SizeBoost;
        float lifetime = main.startLifetime.mode == ParticleSystemCurveMode.TwoConstants ? main.startLifetime.constantMax : main.startLifetimeMultiplier;
        main.maxParticles = Mathf.Max(main.maxParticles, Mathf.CeilToInt(emission.rateOverTimeMultiplier * lifetime * 1.3f));

        ParticleSystem.MinMaxGradient c = main.startColor;
        switch (c.mode)
        {
            case ParticleSystemGradientMode.Color:
                main.startColor = Denser(c.color);
                break;
            case ParticleSystemGradientMode.TwoColors:
                main.startColor = new ParticleSystem.MinMaxGradient(Denser(c.colorMin), Denser(c.colorMax));
                break;
        }
    }

    static Color Denser(Color c)
    {
        c.a = Mathf.Min(1f, c.a * AlphaBoost);
        return c;
    }

    // ---------------------------------------------------------------- табличка

    static void Sign(Transform parent, string text, Vector3 groundPoint, Material wood, float scale, float width)
    {
        GameObject sign = new GameObject("Sign " + text);
        sign.transform.SetParent(parent, false);
        sign.transform.position = groundPoint;

        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = "Post";
        post.transform.SetParent(sign.transform, false);
        post.transform.localPosition = new Vector3(0f, 0.8f * scale, 0f);
        post.transform.localScale = new Vector3(0.1f, 1.6f, 0.1f) * scale;
        post.GetComponent<Renderer>().sharedMaterial = wood;

        GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.name = "Board";
        board.transform.SetParent(sign.transform, false);
        board.transform.localPosition = new Vector3(0f, 1.75f * scale, 0f);
        board.transform.localScale = new Vector3(width, 0.7f * scale, 0.08f);
        board.GetComponent<Renderer>().sharedMaterial = wood;

        GameObject label = new GameObject("Label", typeof(RectTransform));
        label.transform.SetParent(sign.transform, false);
        label.transform.localPosition = new Vector3(0f, 1.75f * scale, -0.05f);   // перед доской, читается со стороны -Z
        TextMeshPro tmp = label.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.5f;
        tmp.fontSizeMax = 12f;
        tmp.color = new Color(1f, 0.92f, 0.75f);
        tmp.rectTransform.sizeDelta = new Vector2(width * 0.92f, 0.6f * scale);
    }
}
