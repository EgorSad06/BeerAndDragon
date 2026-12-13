using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Огненное кольцо-волна: Вендиго обрушился на крышу (прыжок с кольцами) -- от места удара по полу расходится
// стена огня высотой height (fire_wall.png, картинка едет по кругу). Догнала игрока на полу -- урон (раз за кольцо);
// перепрыгнул (ноги выше clearHeight) -- мимо. Доходит до края крыши и гаснет.
public class FireRing : MonoBehaviour
{
    public const int Segments = 72;

    public static readonly List<FireRing> Live = new List<FireRing>();

    public float speed = 10f, maxRadius = 38f, height = 1.1f, damage = 22f, band = 0.8f, clearHeight = 0.55f;
    public float Radius { get; private set; } = 1.5f;
    public bool HitPlayer { get; private set; }
    public bool Jumped { get; private set; }     // игрок был над ним, когда волна проходила

    private MeshRenderer view;
    private MaterialPropertyBlock block;
    private float scroll;
    private bool passed;
    private static Mesh unit;

    void OnEnable() => Live.Add(this);
    void OnDisable() => Live.Remove(this);

    public static FireRing Spawn(Vector3 center, Material wall, float speed, float maxRadius, float damage)
    {
        var go = new GameObject("FireRing", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.position = center + Vector3.up * 0.02f;
        go.GetComponent<MeshFilter>().sharedMesh = UnitRing();
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = wall;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var f = go.AddComponent<FireRing>();
        f.view = r;
        f.block = new MaterialPropertyBlock();
        f.speed = speed;
        f.maxRadius = maxRadius;
        f.damage = damage;
        f.Apply();
        return f;
    }

    // Стенка-цилиндр радиуса 1, высотой 1 (масштаб -- в transform), UV: u -- по кругу (0..1), v -- снизу вверх
    private static Mesh UnitRing()
    {
        if (unit != null) return unit;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= Segments; i++)
        {
            float a = i / (float)Segments * Mathf.PI * 2f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(d);
            v.Add(d + Vector3.up);
            uv.Add(new Vector2(i / (float)Segments, 0f));
            uv.Add(new Vector2(i / (float)Segments, 1f));
            if (i == Segments) break;
            int k = i * 2;
            t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
        }
        unit = new Mesh { name = "FireRing" };
        unit.SetVertices(v);
        unit.SetUVs(0, uv);
        unit.SetTriangles(t, 0);
        unit.RecalculateBounds();
        return unit;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Radius += speed * dt;
        scroll += dt * 0.25f;
        if (Radius >= maxRadius) { Destroy(gameObject); return; }
        Apply();

        PlayerHealth p = PlayerReach.Player;
        if (p == null || p.IsDead || HitPlayer || passed) return;
        Vector3 pos = p.transform.root.position;
        float d = new Vector2(pos.x - transform.position.x, pos.z - transform.position.z).magnitude;
        if (Mathf.Abs(d - Radius) > band) return;
        WendigoFight fight = WendigoFight.Current;
        float feet = fight != null ? fight.FeetAboveFloor : 0f;
        if (feet > clearHeight)
        {
            Jumped = true;
            return;
        }
        if (Jumped && d < Radius) { passed = true; return; }       // перепрыгнул -- волна уже за спиной
        HitPlayer = true;
        p.TakeDamage(damage);
        if (fight != null && fight.Ui != null) fight.Ui.Flash(new Color(1f, 0.4f, 0.1f), 0.35f);
    }

    private void Apply()
    {
        float h = height * Mathf.Lerp(1.15f, 0.7f, Radius / maxRadius);
        transform.localScale = new Vector3(Radius, h, Radius);
        float fade = Mathf.Clamp01((maxRadius - Radius) / 4f);
        block.SetVector("_BaseMap_ST", new Vector4(Mathf.Max(1f, Mathf.Round(Radius * 2f * Mathf.PI / 5f)), 1f, scroll, 0f));
        block.SetColor("_BaseColor", new Color(1f, 1f, 1f, fade));
        view.SetPropertyBlock(block);
    }

    public static void ClearAll()
    {
        foreach (FireRing f in Live.ToArray()) if (f != null) Destroy(f.gameObject);
    }
}
