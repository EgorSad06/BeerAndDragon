using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Второй уровень днём (после победы над Свинтусом, Lvl2Daylight), всё -- в группе Sky Moon рядом с котом-луной:
//  - кот-солнце (Lvl2/cat_sun.png, tools/sprites/lvl2_sprites.py catsun) -- тот же SkyMoon на месте луны, спрятан;
//  - дневной Volume (Settings/Lvl2DayProfile): голубая дымка и небо, дальше видно; вес 0 -- ночью не мешает;
//  - ноты из колонки-бумбокса (Lvl2/sky_notes.png, ... notes): частицы с фасада колонки (к рельсам) летят вверх и к
//    вокзалу, покачиваются и тают; непрозрачные с вырезкой -- пишут глубину, дымка неба их не закрашивает.
// Пересобрать -- задача lvl2moon (ApplySkyMoonOnly) или весь уровень.
public static partial class Level2Tool
{
    public const string CatSunTex = "Assets/Game/Assets/Lvl2/cat_sun.png";
    public const string CatSunMat = "Assets/Game/Assets/Lvl2/Lvl2_CatSun.mat";
    public const string CatSunMaskMat = "Assets/Game/Assets/Lvl2/Lvl2_CatSunMask.mat";
    public const string SkyNotesTex = "Assets/Game/Assets/Lvl2/sky_notes.png";
    const string DayProfilePath = "Assets/Game/Settings/Lvl2DayProfile.asset";
    public static readonly Color DaySky = new Color(0.6f, 0.76f, 0.96f);

    static void BuildDaylight(Transform root, GameObject moon, Shader moonShader)
    {
        GameObject sun = null;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CatSunTex);
        if (tex == null) Debug.LogWarning("[BeerAndDragon] Нет кота-солнца: " + CatSunTex + " (tools/sprites/lvl2_sprites.py catsun)");
        else
        {
            SkyTexImport(CatSunTex);
            Material mat = MoonMaterial(CatSunMat, moonShader, tex, false), mask = MoonMaterial(CatSunMaskMat, moonShader, tex, true);
            mat.SetColor("_BaseColor", new Color(1.25f, 1.2f, 1.1f, 1f));     // днём ярче неба
            EditorUtility.SetDirty(mat);
            sun = SkyQuad(root, "Cat Sun", mat);
            SkyQuad(sun.transform, "Cat Sun Mask", mask);
            var s = sun.AddComponent<SkyMoon>();
            s.direction = MoonDirection;
            s.distance = MoonDistance;
            s.diameter = MoonDiameter * 1.15f;
            s.Place(null);
            sun.SetActive(false);
        }

        var volGo = new GameObject("Lvl2 Day Volume");
        volGo.transform.SetParent(root, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 11f;                                             // поверх ночного Lvl2 Volume (10)
        vol.weight = 0f;
        vol.sharedProfile = DayProfile();

        var day = root.gameObject.AddComponent<Lvl2Daylight>();
        day.dayFlag = LevelMusic.MusicFixedFlag;
        day.moon = moon;
        day.sun = sun;
        day.dayVolume = vol;
        foreach (GameObject g in root.gameObject.scene.GetRootGameObjects())
            if (g.name == "Directional Light") day.mainLight = g.GetComponent<Light>();
        day.notes = BuildSkyNotes(root);
    }

    static void SkyTexImport(string path)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp == null || (imp.alphaIsTransparency && imp.wrapMode == TextureWrapMode.Clamp && imp.mipmapEnabled)) return;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
    }

    static GameObject SkyQuad(Transform parent, string name, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return q;
    }

    static VolumeProfile DayProfile()
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DayProfilePath);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, DayProfilePath);
        }
        if (!p.TryGet(out RetroColorVolume fog))
        {
            fog = p.Add<RetroColorVolume>(false);
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, p);
        }
        fog.fogMax.Override(0.55f);
        fog.fogColor.Override(DaySky);
        fog.fogStart.Override(30f);
        fog.fogEnd.Override(170f);
        fog.skyFog.Override(1f);                                        // небо -- цвета дымки (голубое)
        EditorUtility.SetDirty(fog);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    // Ноты летят с фасада колонки (он смотрит к рельсам, -X) вверх и к вокзалу
    static ParticleSystem BuildSkyNotes(Transform root)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyNotesTex);
        if (tex == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет нот: " + SkyNotesTex + " (tools/sprites/lvl2_sprites.py notes)");
            return null;
        }
        SkyTexImport(SkyNotesTex);
        string matPath = Dir + "Lvl2_SkyNotes.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 0f);                                     // непрозрачные с вырезкой: пишут глубину
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);

        var go = new GameObject("Sky Notes");
        go.transform.SetParent(root, false);
        float face = BoomboxSpot.x - BoomboxSize.z * 0.5f - 1f;        // фасад колонки (к рельсам)
        go.transform.position = new Vector3(face, BoomboxSize.y * 0.45f, BoomboxSpot.z);
        go.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0.7f, 0.15f).normalized, Vector3.up);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(4f, 7.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        main.gravityModifier = -0.03f;                                 // ноты всплывают
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.55f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.9f, 0.35f), 0.25f),
                          new GradientColorKey(new Color(0.45f, 0.9f, 1f), 0.5f), new GradientColorKey(new Color(0.6f, 1f, 0.5f), 0.75f),
                          new GradientColorKey(new Color(0.8f, 0.6f, 1f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };

        var em = ps.emission;
        em.rateOverTime = 8f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(BoomboxSize.x * 0.85f, BoomboxSize.y * 0.6f, 1f);   // по ширине и высоте фасада
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 1.1f;
        noise.frequency = 0.12f;
        noise.scrollSpeed = 0.1f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;                                            // вырастают из колонки и тают (альфа не работает с вырезкой)
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.08f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.alignment = ParticleSystemRenderSpace.View;
        r.maxParticleSize = 2f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.SetActive(false);                                           // ночью нот нет
        return ps;
    }
}
