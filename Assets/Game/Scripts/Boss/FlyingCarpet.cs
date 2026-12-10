using UnityEngine;

// Ковёр-самолёт (киргизский шырдак, Lvl2/Boombox/Boss/shyrdak.png): сетка width x length, по ней бегут волны,
// края и кисточки колышутся. Летает сам по себе (позу задаёт PigBossFight), здесь -- только вид.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FlyingCarpet : MonoBehaviour
{
    public float width = 1.7f, length = 2.6f;
    public int segX = 10, segZ = 16;
    public float wave = 0.07f, waveSpeed = 5f;
    public bool landed;                          // лежит на полу: волны затихают, ковёр ложится ровно

    private float calm = 1f;                     // 1 -- летит, 0 -- лежит

    private Mesh mesh;
    private Vector3[] rest, verts;

    void Awake() => Build();

    public void Build()
    {
        mesh = new Mesh { name = "Carpet" };
        int nx = segX + 1, nz = segZ + 1;
        rest = new Vector3[nx * nz * 2];
        var uv = new Vector2[rest.Length];
        var tris = new int[segX * segZ * 12];
        for (int side = 0; side < 2; side++)
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int i = side * nx * nz + z * nx + x;
                    rest[i] = new Vector3((x / (float)segX - 0.5f) * width, side == 0 ? 0f : -0.01f, (z / (float)segZ - 0.5f) * length);
                    uv[i] = new Vector2(x / (float)segX, z / (float)segZ);
                }
        int t = 0;
        for (int side = 0; side < 2; side++)
            for (int z = 0; z < segZ; z++)
                for (int x = 0; x < segX; x++)
                {
                    int o = side * nx * nz;
                    int a = o + z * nx + x, b = a + 1, c = a + nx, d = c + 1;
                    if (side == 0) { tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = b; tris[t++] = c; tris[t++] = d; }
                    else { tris[t++] = a; tris[t++] = b; tris[t++] = c; tris[t++] = b; tris[t++] = d; tris[t++] = c; }
                }
        verts = (Vector3[])rest.Clone();
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(width + 1f, 1f, length + 1f));
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    void Update()
    {
        if (mesh == null) return;
        calm = Mathf.MoveTowards(calm, landed ? 0f : 1f, Time.deltaTime * 0.8f);
        if (calm <= 0f && landed && verts[0] == rest[0]) return;
        float time = Time.time * waveSpeed;
        for (int i = 0; i < rest.Length; i++)
        {
            Vector3 r = rest[i];
            float edge = Mathf.Abs(r.x) / (width * 0.5f);              // края колышутся сильнее середины
            float front = r.z / (length * 0.5f);
            float y = Mathf.Sin(time - r.z * 2.4f) * wave * (0.4f + edge) + Mathf.Sin(time * 0.7f + r.x * 3f) * wave * 0.3f * edge;
            y += Mathf.Max(0f, front - 0.7f) * 0.25f;                   // передний край чуть загнут вверх
            verts[i] = calm <= 0f ? r : new Vector3(r.x, r.y + y * calm, r.z);
        }
        mesh.vertices = verts;
        mesh.RecalculateNormals();
    }
}
