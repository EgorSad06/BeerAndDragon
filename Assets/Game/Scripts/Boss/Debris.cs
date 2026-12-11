using System.Collections.Generic;
using UnityEngine;

// Обломок: летит с физикой; обычный через life секунд проваливается в пол и исчезает, а «остающийся» (книги,
// часть кусков) ложится и лежит до конца боя (без физики; самые старые убираются, если их больше KeptLimit)
public class Debris : MonoBehaviour
{
    public const float Life = 5f;
    public static int Alive { get; private set; }
    const int Limit = 260;
    public const int KeptLimit = 520;
    public const float SettleTime = 2.6f;
    static readonly Queue<GameObject> kept = new Queue<GameObject>();
    public static int Kept => kept.Count;

    // Убрать оставшиеся обломки вокруг точки (куда садится ковёр, откуда поднимается дверь)
    public static int ClearAround(Vector3 center, float radius)
    {
        int n = 0, count = kept.Count;
        for (int i = 0; i < count; i++)
        {
            GameObject g = kept.Dequeue();
            if (g == null) continue;
            Vector3 d = g.transform.position - center;
            d.y = 0f;
            if (d.magnitude < radius) { Destroy(g); n++; }
            else kept.Enqueue(g);
        }
        return n;
    }

    private float age;
    private bool sinking, keep;
    private Rigidbody rb;

    void Awake() => rb = GetComponent<Rigidbody>();
    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

    public static void Spawn(Vector3 p, Vector3 size, Color c, Vector3 velocity, Material m, bool keep = false)
    {
        if (Alive >= Limit) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Debris";
        go.transform.position = p;
        go.transform.rotation = Random.rotation;
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor(ColorId, c);
        r.SetPropertyBlock(mpb);
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.linearVelocity = velocity;
        rb.angularVelocity = Random.insideUnitSphere * 10f;
        go.AddComponent<Debris>().keep = keep;
        Alive++;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (keep && age > SettleTime && (rb == null || rb.linearVelocity.sqrMagnitude < 0.1f || age > SettleTime * 2f))
        {
            StopPhysics();
            kept.Enqueue(gameObject);
            while (kept.Count > KeptLimit)
            {
                GameObject old = kept.Dequeue();
                if (old != null) Destroy(old);
            }
            Destroy(this);                                   // лежит дальше просто кубиком
            return;
        }
        if (age > Life - 1f)
        {
            if (!sinking) StopPhysics();
            transform.position += Vector3.down * Time.deltaTime * 0.6f;
        }
        if (age > Life) Destroy(gameObject);
    }

    // дальше без физики -- тонет в полу
    private void StopPhysics()
    {
        sinking = true;
        Destroy(GetComponent<Rigidbody>());
        foreach (Collider c in GetComponents<Collider>()) Destroy(c);
    }

    void OnDestroy() => Alive--;
}
