using System.Collections.Generic;
using UnityEngine;

// Следы боя со Свинтусом, которые остаются до конца: подпалины на полу (Scorch), листочки из книг, что парят
// в воздухе (FloatingPaper), и догорающие огоньки на обломках (WreckFire). Картинки -- процедурные, в духе
// пиксельной графики игры (точечная фильтрация, края -- альфа-срез), материал -- URP Unlit с вырезом.
public static class BossFx
{
    static Mesh quad;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    public static Mesh Quad
    {
        get
        {
            if (quad == null) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            return quad;
        }
    }

    public static Material Cutout(string name, Texture2D tex)
    {
        if (mats.TryGetValue(name, out Material m) && m != null) return m;
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        m = new Material(s != null ? s : Shader.Find("Unlit/Transparent Cutout")) { name = name, enableInstancing = true };
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = 2450;
        mats[name] = m;
        return m;
    }

    public static GameObject QuadObject(string name, Material m)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = Quad;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    public static Texture2D Pixels(int w, int h, System.Func<int, int, Color> f)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}

// Подпалина: тёмное рваное пятно на полу. Остаются до конца боя (самые старые -- заново, если их уже Limit)
public static class Scorch
{
    public const int Limit = 420;
    static readonly List<Transform> marks = new List<Transform>();
    static int next;
    static Material mat;
    static Transform holder;

    public static int Count => marks.Count;

    public static void Place(Vector3 pos, float size)
    {
        if (mat == null)
        {
            Texture2D t = BossFx.Pixels(48, 48, (x, y) =>
            {
                float dx = (x - 23.5f) / 24f, dy = (y - 23.5f) / 24f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * 0.21f, y * 0.21f) * 0.55f + Mathf.PerlinNoise(x * 0.6f + 9f, y * 0.6f) * 0.25f;
                float a = 1f - r * 1.25f + n - 0.35f;
                float dark = Mathf.Lerp(0.02f, 0.16f, Mathf.Clamp01(r * 1.3f + n * 0.3f));
                return new Color(dark * 1.15f, dark * 0.95f, dark * 0.8f, a > 0.1f ? 1f : 0f);
            });
            mat = BossFx.Cutout("BossScorch", t);
        }
        marks.RemoveAll(m => m == null);
        Transform s;
        if (marks.Count < Limit)
        {
            if (holder == null) holder = new GameObject("Boss Scorch Marks").transform;
            s = BossFx.QuadObject("Scorch", mat).transform;
            s.SetParent(holder, true);
            marks.Add(s);
        }
        else
        {
            next %= marks.Count;
            s = marks[next++];
        }
        int i = marks.IndexOf(s);
        s.position = pos + Vector3.up * (0.026f + (i % 24) * 0.0012f);          // выше ковровой дорожки; каждое чуть выше -- не мерцают внахлёст
        s.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
        float k = size * Random.Range(0.8f, 1.2f);
        s.localScale = new Vector3(k, k * Random.Range(0.75f, 1.1f), 1f);
    }

    public static void Clear()
    {
        foreach (Transform m in marks) if (m != null) Object.Destroy(m.gameObject);
        marks.Clear();
        next = 0;
    }
}
