using System.Collections.Generic;
using UnityEngine;

// Пятно стелющегося тумана (прямоугольник size по X/Z вокруг объекта, клубы -- шейдер BeerAndDragon/FogPuff).
//  - сквозь туман можно ходить (коллайдеров нет);
//  - игрок зашёл в пятно -- туман растворяется вокруг него, растворение расходится от игрока на всё пятно
//    (за clearTime секунд); вышел -- туман возвращается: сначала дальние клубы, ближние -- последними (returnTime);
//  - клубы раскладываются случайно (seed) при включении, в сцене не хранятся; видны и в редакторе.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FogPatch : MonoBehaviour
{
    public Vector2 size = new Vector2(10f, 10f);
    [Tooltip("Клубов на квадратный метр")]
    public float density = 0.45f;
    public Vector2 height = new Vector2(0.15f, 0.9f);       // центры клубов над землёй
    public Vector2 puffSize = new Vector2(1.4f, 2.6f);      // радиус клуба
    public int seed = 1;

    [Header("Растворение вокруг игрока")]
    public bool dissolve = true;                             // нет -- туман не расходится (у края уровня)
    public float clearTime = 1.6f;
    public float returnTime = 2.6f;
    public float margin = 0.6f;                              // запас к краю пятна, считается «внутри»
    public float soft = 2.5f;                                // ширина мягкого края растворения

    public float Clear { get; private set; }                 // 0 -- туман весь, 1 -- растворён на всё пятно
    public float ClearRadius => Smooth(Clear) * (size.magnitude + soft);
    public int PuffCount { get; private set; }

    private static readonly int PlayerId = Shader.PropertyToID("_Player");
    private static readonly int RadiusId = Shader.PropertyToID("_ClearRadius");
    private static readonly int SoftId = Shader.PropertyToID("_Soft");

    private Mesh mesh;
    private MaterialPropertyBlock block;
    private Transform player;
    private float nextLook;

    void OnEnable() => Rebuild();

    void OnValidate()
    {
        if (isActiveAndEnabled) Rebuild();
    }

    void OnDisable()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        mesh = null;
    }

    // Точка внутри пятна (по горизонтали, с запасом margin)
    public bool Inside(Vector3 world)
    {
        Vector3 p = transform.InverseTransformPoint(world);
        return Mathf.Abs(p.x) <= size.x * 0.5f + margin && Mathf.Abs(p.z) <= size.y * 0.5f + margin;
    }

    // Шаг растворения: игрок внутри -- туман уходит, снаружи -- возвращается
    public void Tick(Vector3 playerPos, float dt)
    {
        float step = dissolve && Inside(playerPos) ? dt / Mathf.Max(0.01f, clearTime) : -dt / Mathf.Max(0.01f, returnTime);
        Clear = Mathf.Clamp01(Clear + step);
        Apply(playerPos);
    }

    void Update()
    {
        if (!Application.isPlaying)
        {
            Clear = 0f;
            Apply(new Vector3(0f, -1000f, 0f));
            return;
        }
        Transform p = FindPlayer();
        if (p != null) Tick(p.position, Time.deltaTime);
    }

    private Transform FindPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        if (Time.unscaledTime < nextLook) return null;
        nextLook = Time.unscaledTime + 1f;
        PlayerHealth hp = FindFirstObjectByType<PlayerHealth>();
        if (hp != null) player = hp.transform;
        else
        {
            Camera cam = FurryEnemy.ViewCamera();
            player = cam != null ? cam.transform : null;
        }
        return player;
    }

    private void Apply(Vector3 playerPos)
    {
        var r = GetComponent<MeshRenderer>();
        if (block == null) block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetVector(PlayerId, playerPos);
        block.SetFloat(RadiusId, ClearRadius);
        block.SetFloat(SoftId, soft);
        r.SetPropertyBlock(block);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    // Клубы: случайно по прямоугольнику, к середине -- гуще и выше, к краям -- ниже и прозрачнее
    public void Rebuild()
    {
        var rng = new System.Random(seed);
        int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * density), 1, 4000);
        var verts = new List<Vector3>(count * 4);
        var uv0 = new List<Vector4>(count * 4);
        var uv1 = new List<Vector4>(count * 4);
        var tris = new List<int>(count * 6);
        Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        for (int i = 0; i < count; i++)
        {
            float x = ((float)rng.NextDouble() - 0.5f) * size.x;
            float z = ((float)rng.NextDouble() - 0.5f) * size.y;
            float edge = Mathf.Max(Mathf.Abs(x) / (size.x * 0.5f), Mathf.Abs(z) / (size.y * 0.5f));   // 0 -- середина, 1 -- край
            float inner = 1f - edge * edge;
            float y = Mathf.Lerp(height.x, height.y, (float)rng.NextDouble() * (0.4f + 0.6f * inner));
            float s = Mathf.Lerp(puffSize.x, puffSize.y, (float)rng.NextDouble()) * (0.75f + 0.25f * inner);
            float alpha = Mathf.Lerp(0.45f, 1f, inner) * Mathf.Lerp(0.7f, 1f, (float)rng.NextDouble());
            float spin = ((float)rng.NextDouble() - 0.5f) * 0.12f;
            float sd = (float)rng.NextDouble();
            int b = verts.Count;
            foreach (Vector2 c in corners)
            {
                verts.Add(new Vector3(x, y, z));
                uv0.Add(new Vector4(c.x, c.y, s, sd));
                uv1.Add(new Vector4(alpha, spin, 0f, 0f));
            }
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
        }
        if (mesh == null)
        {
            mesh = new Mesh { name = "FogPuffs", hideFlags = HideFlags.DontSave };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetTriangles(tris, 0);
        float pad = puffSize.y + 1.5f;                  // клубы шире точек-центров и плывут
        mesh.bounds = new Bounds(new Vector3(0f, (height.x + height.y) * 0.5f, 0f),
                                 new Vector3(size.x + pad * 2f, height.y + pad * 2f, size.y + pad * 2f));
        GetComponent<MeshFilter>().sharedMesh = mesh;
        PuffCount = count;
    }
}
