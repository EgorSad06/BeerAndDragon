using UnityEngine;

// Мини-тучка, из которой выпадает вызванный скейт (SkateSummoner): пухлые серо-белые шарики раздуваются, тучка
// чуть покачивается и сдувается. Строится кодом, сама себя убирает.
public class SkateCloud : MonoBehaviour
{
    public float grow = 0.25f, hold = 0.7f, shrink = 0.4f;

    private Transform[] puffs;
    private Vector3[] sizes;
    private float born;
    private static Material material;

    public float Life => grow + hold + shrink;

    public static SkateCloud Spawn(Vector3 at, float size = 1f, float hold = 0.7f)
    {
        var go = new GameObject("SkateCloud");
        go.transform.position = at;
        var c = go.AddComponent<SkateCloud>();
        c.hold = hold;
        c.Build(size);
        return c;
    }

    // Шарики тучки: центр крупнее, по бокам и сверху -- поменьше
    public static readonly Vector4[] Layout =
    {
        new Vector4(0f, 0f, 0f, 0.9f), new Vector4(-0.55f, -0.08f, 0.1f, 0.62f), new Vector4(0.55f, -0.05f, -0.08f, 0.66f),
        new Vector4(-0.2f, 0.3f, -0.12f, 0.6f), new Vector4(0.25f, 0.28f, 0.15f, 0.55f), new Vector4(0f, -0.12f, -0.35f, 0.55f),
        new Vector4(0.05f, -0.1f, 0.38f, 0.5f),
    };

    private void Build(float size)
    {
        if (material == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            material = new Material(sh != null ? sh : Shader.Find("Sprites/Default")) { name = "SkateCloud" };
            material.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.95f));
            material.color = new Color(0.9f, 0.9f, 0.95f);
        }
        puffs = new Transform[Layout.Length];
        sizes = new Vector3[Layout.Length];
        for (int i = 0; i < Layout.Length; i++)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.name = "Puff";
            s.transform.SetParent(transform, false);
            s.transform.localPosition = new Vector3(Layout[i].x, Layout[i].y, Layout[i].z) * size;
            sizes[i] = Vector3.one * Layout[i].w * size;
            s.transform.localScale = Vector3.zero;
            var r = s.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            puffs[i] = s.transform;
        }
        born = Time.time;
    }

    // Размер тучки (0..1) через t секунд после появления
    public static float Scale(float t, float grow, float hold, float shrink)
    {
        if (t < 0f) return 0f;
        if (t < grow) return Mathf.SmoothStep(0f, 1.15f, t / grow);              // раздувается с перебором
        if (t < grow + hold) return Mathf.Lerp(1.15f, 1f, (t - grow) / Mathf.Max(0.01f, hold * 0.3f));
        return Mathf.Clamp01(1f - (t - grow - hold) / Mathf.Max(0.01f, shrink));
    }

    void Update()
    {
        float t = Time.time - born;
        float k = Scale(t, grow, hold, shrink);
        for (int i = 0; i < puffs.Length; i++)
        {
            float wob = 1f + 0.06f * Mathf.Sin(t * 9f + i * 1.7f);
            puffs[i].localScale = sizes[i] * k * wob;
        }
        transform.position += Vector3.up * Mathf.Sin(t * 3f) * 0.002f;
        if (t > Life) Destroy(gameObject);
    }
}
