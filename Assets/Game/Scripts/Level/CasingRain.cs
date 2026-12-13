using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Гильзы с неба (Lvl3_Bridge, батарея ларперов): соседние пушки отстреливают гильзы, и они дугой прилетают в окоп.
// За warn секунд до падения на земле темнеет тень -- куда упадёт (можно отскочить). Гильза звякает, катится
// и остаётся лежать (не больше maxLying, старые убираются) -- мешает таскать снаряды: LarpArtillery
// по Landed проверяет «прилетело по каске», по Lying -- «споткнулся о гильзу».
// Часть гильз (aimAtTarget) летит поближе к игроку, остальные -- куда попало по окопу, кроме keepClear.
public class CasingRain : MonoBehaviour
{
    public GameObject casingPrefab;            // стреляная гильза (Lvl3/Battery/Casing.fbx), стоит вдоль Y
    public Material shadowMaterial;
    public Vector3 areaCenter;                 // окоп (мир)
    public Vector2 areaSize = new Vector2(16f, 16f);
    public Vector3 comeFrom = Vector3.right;   // откуда летят -- к соседним пушкам
    public bool bothSides;                     // соседние пушки с обеих сторон: летят то справа, то слева (X зеркалится)
    public Vector2 interval = new Vector2(1.6f, 3.4f);
    public float warn = 1.0f;                  // полёт = сколько видна тень
    public int maxLying = 30;
    public Vector3[] keepClear = new Vector3[0];   // у пушки и ящика не падают
    public float keepClearRadius = 2.2f;
    public Transform target;                   // игрок
    [Range(0f, 1f)] public float aimAtTarget = 0.35f;
    public float aimSpread = 2.5f;
    public AudioClip clank;
    public bool raining;

    public event Action<Vector3> Landed;
    public readonly List<Transform> Lying = new List<Transform>();
    public int Fallen { get; private set; }

    private float next;
    private readonly List<GameObject> flying = new List<GameObject>();

    void Update()
    {
        if (!raining) return;
        if (next <= 0f) next = Time.time + UnityEngine.Random.Range(interval.x, interval.y) * 0.5f;
        if (Time.time < next) return;
        next = Time.time + UnityEngine.Random.Range(interval.x, interval.y);
        Drop(PickPoint());
    }

    // Куда упадёт: возле игрока (иногда) или в случайное место окопа; не у пушки и ящика
    public Vector3 PickPoint()
    {
        for (int tries = 0; tries < 20; tries++)
        {
            Vector3 p;
            if (target != null && UnityEngine.Random.value < aimAtTarget)
            {
                Vector2 o = UnityEngine.Random.insideUnitCircle * aimSpread;
                p = target.position + new Vector3(o.x, 0f, o.y);
            }
            else
                p = areaCenter + new Vector3((UnityEngine.Random.value - 0.5f) * areaSize.x, 0f, (UnityEngine.Random.value - 0.5f) * areaSize.y);
            p.x = Mathf.Clamp(p.x, areaCenter.x - areaSize.x * 0.5f + 0.5f, areaCenter.x + areaSize.x * 0.5f - 0.5f);
            p.z = Mathf.Clamp(p.z, areaCenter.z - areaSize.y * 0.5f + 0.5f, areaCenter.z + areaSize.y * 0.5f - 0.5f);
            p.y = areaCenter.y;
            if (Clear(p)) return p;
        }
        return areaCenter;
    }

    public bool Clear(Vector3 p)
    {
        if (keepClear != null)
            foreach (Vector3 k in keepClear)
                if (new Vector2(p.x - k.x, p.z - k.z).magnitude < keepClearRadius) return false;
        return true;
    }

    // Точка на дуге полёта: t 0..1, из from в to с высотой арки h
    public static Vector3 Arc(Vector3 from, Vector3 to, float h, float t)
    {
        Vector3 p = Vector3.Lerp(from, to, t);
        p.y += h * 4f * t * (1f - t);
        return p;
    }

    public void Drop(Vector3 at)
    {
        StartCoroutine(Fly(at));
    }

    private IEnumerator Fly(Vector3 at)
    {
        Vector3 dir = Vector3.ProjectOnPlane(comeFrom, Vector3.up).normalized;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
        if (bothSides && UnityEngine.Random.value < 0.5f) dir.x = -dir.x;
        Vector3 from = at + dir * 14f + Vector3.up * 9f;
        GameObject c = MakeCasing(from);
        GameObject shadow = MakeShadow(at);
        flying.Add(c);
        Vector3 spin = UnityEngine.Random.onUnitSphere * 720f;
        float t0 = Time.time;
        while (Time.time - t0 < warn && c != null)
        {
            float k = (Time.time - t0) / warn;
            Vector3 p = Arc(from, at + Vector3.up * 0.25f, 6f, k);
            c.transform.position = p;
            c.transform.Rotate(spin * Time.deltaTime, Space.World);
            if (shadow != null) shadow.transform.localScale = new Vector3(0.25f + 0.45f * k, 0.01f, 0.25f + 0.45f * k);
            yield return null;
        }
        if (shadow != null) Destroy(shadow);
        flying.Remove(c);
        if (c == null) yield break;
        c.transform.position = at + Vector3.up * 0.25f;
        var col = c.GetComponent<CapsuleCollider>();
        if (col != null) col.enabled = true;
        var rb = c.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = -dir * 2.5f + Vector3.down * 3f;
            rb.angularVelocity = UnityEngine.Random.onUnitSphere * 8f;
        }
        if (clank != null) AudioSource.PlayClipAtPoint(clank, at, 0.9f);
        Fallen++;
        Lying.Add(c.transform);
        while (Lying.Count > maxLying)
        {
            if (Lying[0] != null) Destroy(Lying[0].gameObject);
            Lying.RemoveAt(0);
        }
        Landed?.Invoke(at);
    }

    private GameObject MakeCasing(Vector3 at)
    {
        GameObject c;
        if (casingPrefab != null)
            c = Instantiate(casingPrefab, at, Quaternion.identity, transform);
        else
        {
            c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.transform.SetParent(transform, true);
            c.transform.position = at;
            c.transform.localScale = new Vector3(0.14f, 0.23f, 0.14f);
        }
        c.name = "Casing";
        foreach (Collider col in c.GetComponentsInChildren<Collider>()) Destroy(col);
        var cap = c.AddComponent<CapsuleCollider>();
        cap.direction = 1;
        cap.radius = casingPrefab != null ? 0.07f : 0.5f;
        cap.height = casingPrefab != null ? 0.47f : 2f;
        cap.center = casingPrefab != null ? new Vector3(0f, 0.235f, 0f) : Vector3.zero;
        cap.enabled = false;                                        // в полёте никого не толкает
        var rb = c.AddComponent<Rigidbody>();
        rb.mass = 2f;
        rb.linearDamping = 0.4f;
        rb.angularDamping = 0.8f;
        rb.isKinematic = true;                                      // в полёте -- по дуге, на земле -- физика
        return c;
    }

    private GameObject MakeShadow(Vector3 at)
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        s.name = "CasingShadow";
        Destroy(s.GetComponent<Collider>());
        s.transform.SetParent(transform, true);
        s.transform.position = at + Vector3.up * 0.04f;
        s.transform.localScale = new Vector3(0.25f, 0.01f, 0.25f);
        var r = s.GetComponent<Renderer>();
        if (shadowMaterial != null) r.sharedMaterial = shadowMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return s;
    }

    // Убрать все гильзы (новая попытка)
    public void Clear()
    {
        StopAllCoroutines();
        foreach (Transform t in Lying) if (t != null) Destroy(t.gameObject);
        foreach (GameObject g in flying) if (g != null) Destroy(g);
        foreach (Transform t in transform) if (t.name == "CasingShadow") Destroy(t.gameObject);
        Lying.Clear();
        flying.Clear();
        next = 0f;
    }

    // Ближайшая лежащая гильза в радиусе r от pos (по горизонтали), или null
    public Transform NearestLying(Vector3 pos, float r)
    {
        Transform best = null;
        float bestD = r;
        foreach (Transform t in Lying)
        {
            if (t == null) continue;
            float d = new Vector2(t.position.x - pos.x, t.position.z - pos.z).magnitude;
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }
}
