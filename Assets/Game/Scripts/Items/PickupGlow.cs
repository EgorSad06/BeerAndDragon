using System.Collections.Generic;
using UnityEngine;

// Сияние предмета на земле (виски, банка, сигареты, патроны): светлая обводка по силуэту (копия меша, раздутая
// наружу, шейдер Resources/FX/PickupGlowHull) и мягкие белые лучи за предметом, медленно крутятся и «дышат»
// (Resources/FX/PickupGlowRays, текстура лучей рисуется в коде). Всё -- дочерние объекты модели: крутится и
// покачивается вместе с ней, подобрали -- исчезает с предметом. Ставят ItemPickup и AmmoPickup сами в Start.
public class PickupGlow : MonoBehaviour
{
    public const string HullShader = "FX/PickupGlowHull", RaysShader = "FX/PickupGlowRays";

    public Color color = new Color(1f, 0.97f, 0.88f, 1f);
    public float width = 0.022f;          // толщина обводки, м
    public float hullAlpha = 0.75f;
    public float raysAlpha = 0.85f;
    public float raysScale = 2.6f;        // размер лучей от размера предмета

    public Transform target;
    public readonly List<Renderer> hulls = new List<Renderer>();
    public Renderer rays;

    private Material hullMat, raysMat;
    private static Texture2D raysTex;
    private static Mesh quad;
    private static readonly int CenterId = Shader.PropertyToID("_Center");

    public static PickupGlow Attach(GameObject pickup, Transform visual)
    {
        if (pickup.GetComponent<PickupGlow>() != null) return pickup.GetComponent<PickupGlow>();
        var g = pickup.AddComponent<PickupGlow>();
        g.target = visual != null ? visual : pickup.transform;
        g.Build();
        return g;
    }

    private void Build()
    {
        Shader hs = Resources.Load<Shader>(HullShader), rs = Resources.Load<Shader>(RaysShader);
        if (hs == null || rs == null || target == null) return;
        float phase = Random.value * 6.28f;

        hullMat = new Material(hs) { name = "PickupGlowHull" };
        hullMat.SetColor("_Color", new Color(color.r, color.g, color.b, hullAlpha));
        hullMat.SetFloat("_Width", width);
        hullMat.SetFloat("_Phase", phase);
        var sources = new List<MeshRenderer>(target.GetComponentsInChildren<MeshRenderer>());
        Bounds b = default; bool any = false;
        foreach (MeshRenderer mr in sources)
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var go = new GameObject("GlowHull");
            go.transform.SetParent(mr.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            var mats = new Material[mf.sharedMesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++) mats[i] = hullMat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            hulls.Add(r);
            if (!any) { b = mr.bounds; any = true; } else b.Encapsulate(mr.bounds);
        }
        if (!any) return;

        raysMat = new Material(rs) { name = "PickupGlowRays", mainTexture = RaysTexture() };
        float size = Mathf.Max(b.size.x, b.size.y, b.size.z) * raysScale;
        raysMat.SetColor("_Color", new Color(color.r, color.g, color.b, raysAlpha));
        raysMat.SetFloat("_Size", size);
        raysMat.SetFloat("_Push", Mathf.Max(b.extents.x, b.extents.z) + 0.05f);
        raysMat.SetFloat("_Phase", phase);
        var rgo = new GameObject("GlowRays");
        rgo.transform.SetParent(target, false);
        rgo.transform.position = b.center;
        rgo.AddComponent<MeshFilter>().sharedMesh = Quad();
        rays = rgo.AddComponent<MeshRenderer>();
        rays.sharedMaterial = raysMat;
        rays.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rays.receiveShadows = false;
        rays.localBounds = new Bounds(Vector3.zero, Vector3.one * (size * 2f / Mathf.Max(0.0001f, target.lossyScale.x)));
        LateUpdate();
    }

    void LateUpdate()
    {
        if (hullMat != null && rays != null) hullMat.SetVector(CenterId, rays.transform.position);   // центр -- для раздувания углов
    }

    void OnDestroy()
    {
        if (hullMat != null) Destroy(hullMat);
        if (raysMat != null) Destroy(raysMat);
    }

    // Квадрат -0.5..0.5 (разворачивает к камере шейдер)
    private static Mesh Quad()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "PickupGlowQuad" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
        return quad;
    }

    // Лучи: узкие клинья разной длины и ширины от центра + мягкое пятно в середине, к краю -- в ноль
    public static Texture2D RaysTexture()
    {
        if (raysTex != null) return raysTex;
        const int N = 128;
        const int Count = 14;
        var rnd = new System.Random(58);
        var ang = new float[Count]; var wid = new float[Count]; var len = new float[Count];
        for (int i = 0; i < Count; i++)
        {
            ang[i] = (i + (float)rnd.NextDouble() * 0.6f) / Count * Mathf.PI * 2f;
            wid[i] = 0.05f + (float)rnd.NextDouble() * 0.09f;
            len[i] = 0.55f + (float)rnd.NextDouble() * 0.45f;
        }
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float ray = 0f;
                for (int i = 0; i < Count; i++)
                {
                    float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, ang[i] * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                    float w = wid[i] * (1f - 0.6f * Mathf.Clamp01(r));                     // клин сужается к концу
                    float k = Mathf.Clamp01(1f - d / w);
                    k *= Mathf.Clamp01(1f - r / len[i]);
                    ray = Mathf.Max(ray, k * k * (3f - 2f * k));
                }
                float core = Mathf.Clamp01(1f - r / 0.32f);
                float alpha = Mathf.Clamp01(ray * 0.9f + core * core * 0.55f) * Mathf.Clamp01((1f - r) * 3f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        raysTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PickupGlowRays", wrapMode = TextureWrapMode.Clamp };
        raysTex.SetPixels32(px);
        raysTex.Apply(true, true);
        return raysTex;
    }
}
