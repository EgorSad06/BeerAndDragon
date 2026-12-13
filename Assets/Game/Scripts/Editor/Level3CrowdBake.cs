using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Спрайты толпы скелетов для записи с FPV-дрона (SpriteCrowd): «скриншоты» настоящих скелетов (SkeletonCreep,
// SkeletonShield) в позе из их анимаций, анфас и вполоборота. Снимаются ортокамерой дважды -- на чёрном и на белом
// фоне, прозрачность -- по разнице (так не важно, сохраняет ли конвейер альфу). Результат -- Lvl3/Bridge/skeleton_crowd_N.png.
// Запуск: меню Tools/Level 3/Bake skeleton crowd sprites (нужна графика: не в -nographics).
public static partial class Level3Tool
{
    public const int CrowdSprites = 6;
    const int CrowdW = 96, CrowdH = 192;

    [MenuItem("Tools/Level 3/Bake skeleton crowd sprites")]
    public static void BakeCrowdSprites()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);              // спереди-сбоку, со стороны камеры
        var cam = new GameObject("BakeCam").AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.enabled = false;
        var rt = new RenderTexture(CrowdW, CrowdH, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;

        string[] prefabs = { "Assets/Game/Prefabs/Enemies/SkeletonCreep.prefab", "Assets/Game/Prefabs/Enemies/SkeletonShield.prefab" };
        float[] yaws = { 0f, 22f, -18f };
        int n = 0;
        foreach (string path in prefabs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[Lvl3] Нет " + path); continue; }
            for (int v = 0; v < yaws.Length && n < CrowdSprites; v++, n++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f + yaws[v], 0f));   // лицом к камере (-Z)
                CastleSection.BrightenSkeleton(go, 0.85f);
                Pose(go, v);
                Bounds b = new Bounds(go.transform.position + Vector3.up, Vector3.zero);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                float aspect = CrowdW / (float)CrowdH;
                cam.orthographicSize = Mathf.Max(b.extents.y, b.extents.x / aspect) * 1.04f;
                cam.transform.SetPositionAndRotation(new Vector3(b.center.x, b.center.y, -6f), Quaternion.identity);
                Texture2D black = Grab(cam, rt, Color.black), white = Grab(cam, rt, Color.white);
                var outTex = new Texture2D(CrowdW, CrowdH, TextureFormat.RGBA32, false);
                Color[] k = black.GetPixels(), w = white.GetPixels(), o = new Color[k.Length];
                for (int i = 0; i < k.Length; i++)
                {
                    float a = Mathf.Clamp01(1f - ((w[i].r - k[i].r) + (w[i].g - k[i].g) + (w[i].b - k[i].b)) / 3f);
                    o[i] = a < 0.02f ? Color.clear : new Color(k[i].r / a, k[i].g / a, k[i].b / a, a > 0.5f ? 1f : 0f);
                }
                outTex.SetPixels(o);
                outTex.Apply();
                File.WriteAllBytes(BridgeDir + "skeleton_crowd_" + n + ".png", outTex.EncodeToPNG());
                Object.DestroyImmediate(black);
                Object.DestroyImmediate(white);
                Object.DestroyImmediate(outTex);
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(go);
            }
        }
        cam.targetTexture = null;
        rt.Release();
        AssetDatabase.Refresh();
        Debug.Log($"[Lvl3] спрайтов толпы: {n} -> {BridgeDir}skeleton_crowd_*.png");
    }

    // Поза из анимаций скелета: стойка (Idle/Move), разные моменты клипа -- чтобы толпа не была одинаковой
    static void Pose(GameObject go, int variant)
    {
        var anim = go.GetComponentInChildren<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null) return;
        AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
        AnimationClip clip = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle"))
                             ?? clips.FirstOrDefault(c => !c.name.ToLowerInvariant().Contains("die") && !c.name.ToLowerInvariant().Contains("death"))
                             ?? clips.FirstOrDefault();
        if (clip == null) return;
        AnimationMode.StartAnimationMode();
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(anim.gameObject, clip, clip.length * (0.15f + 0.3f * variant));
        AnimationMode.EndSampling();
    }

    static Texture2D Grab(Camera cam, RenderTexture rt, Color bg)
    {
        cam.backgroundColor = bg;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        t.Apply();
        RenderTexture.active = prev;
        return t;
    }
}
