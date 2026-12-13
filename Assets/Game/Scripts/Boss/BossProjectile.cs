using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Снаряд боя на крыше башни (WendigoFight): огненный шар (летит за игроком), ледяной осколок (прямо, веером),
// метеор (падает с неба в отмеченный круг), ракета вертолёта (на неё можно запрыгнуть -- WendigoFight).
// Огненные (leavesFire) оставляют на полу горящий огонь -- FirePatch.
// Попал в пол / стену / игрока или вышло время -- взрыв: урон игроку в радиусе (к краю меньше).
// Сам не сталкивается с хозяином (Вендиго, вертолёт); в остановленном времени (Time.timeScale = 0) стоит в воздухе.
public class BossProjectile : MonoBehaviour
{
    public enum Kind { Fireball, Ice, Meteor, Rocket }

    public static readonly List<BossProjectile> Live = new List<BossProjectile>();

    public Kind kind;
    public Vector3 velocity;
    public float damage = 15f, radius = 3f, hitRadius = 0.5f, life = 7f;
    public float homing;                         // град/с: доворачивает на игрока
    public float blastSize = 4f;
    public Transform owner;                      // по нему не взрывается
    public AudioClip hitSound;
    public Material burstMaterial;               // осколки льда при разбивании
    public GameObject marker;                    // круг на полу (метеор) -- убрать при взрыве
    public bool leavesFire;                      // упал -- на полу горит огонь (WendigoFight.LeaveFire, жжёт 4 с)

    public bool Held { get; set; }               // игрок стоит на ракете -- не летит и не взрывается
    public bool Exploded { get; private set; }
    public float Age { get; private set; }
    public int Salvo { get; set; }               // номер залпа вертолёта (ракеты одного залпа -- «ступеньки»)

    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    void OnEnable() => Live.Add(this);
    void OnDisable() => Live.Remove(this);

    void Update()
    {
        if (Exploded || Held) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Age += dt;
        PlayerHealth p = PlayerReach.Player;
        Vector3 chest = p != null ? p.transform.root.position + Vector3.up * 0.6f : transform.position + velocity;
        if (homing > 0f && p != null && !p.IsDead)
        {
            Vector3 want = (chest - transform.position).normalized * velocity.magnitude;
            velocity = Vector3.RotateTowards(velocity, want, homing * Mathf.Deg2Rad * dt, 0f);
        }
        Vector3 step = velocity * dt;
        float dist = step.magnitude;
        if (dist > 1e-5f)
        {
            int n = Physics.SphereCastNonAlloc(transform.position, hitRadius, step / dist, Hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 at = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i].collider;
                if (owner != null && c.transform.IsChildOf(owner)) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; at = Hits[i].distance > 0f ? Hits[i].point : transform.position; }
            }
            if (best < float.MaxValue)
            {
                transform.position = at;
                Explode();
                return;
            }
            transform.position += step;
            transform.rotation = Quaternion.LookRotation(step / dist);
        }
        if (p != null && !p.IsDead && (transform.position - chest).sqrMagnitude < (hitRadius + 0.7f) * (hitRadius + 0.7f)) { Explode(); return; }
        if (Age > life || transform.position.y < -60f) Explode();
    }

    public void Explode()
    {
        if (Exploded) return;
        Exploded = true;
        Vector3 pos = transform.position;
        PlayerHealth p = PlayerReach.Player;
        if (p != null && !p.IsDead)
        {
            float d = Vector3.Distance(p.transform.root.position + Vector3.up * 0.6f, pos);
            if (d < radius) p.TakeDamage(damage * Mathf.Lerp(1f, 0.45f, d / radius));
        }
        if (kind == Kind.Ice) TowerFx.Shards(pos, burstMaterial, 14);
        else BossExplosion.Spawn(pos, blastSize, kind != Kind.Fireball);
        if (kind == Kind.Rocket && WendigoFight.Current != null)                 // ракета: крыша ломается, экран трясёт
        {
            RoofWreck.Hit(pos, blastSize);
            RoofWreck.ShakeAt(pos, 0.35f);
        }
        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, pos, 0.9f);
        if (leavesFire && WendigoFight.Current != null) WendigoFight.Current.LeaveFire(pos);
        if (marker != null) Destroy(marker);
        Destroy(gameObject);
    }

    // Убрать все снаряды (смена фазы, ролик)
    public static void ClearAll(bool explode)
    {
        foreach (BossProjectile b in Live.ToArray())
        {
            if (b == null) continue;
            if (explode) b.Explode();
            else
            {
                if (b.marker != null) Destroy(b.marker);
                Destroy(b.gameObject);
            }
        }
    }
}

// Простые эффекты боя: шлейфы, вспышки, осколки, круги на полу -- частицы собираются в коде
public static class TowerFx
{
    // Шлейф за летящим (огонь, дым, иней): частицы в мире, гаснут и растут
    public static ParticleSystem Trail(Transform parent, Material m, Color a, Color b, float size, float rate, float lifetime, float spread = 0.15f)
    {
        var go = new GameObject("Trail");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = spread;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // Разлетающиеся осколки льда (кубики, кувыркаются, падают)
    public static void Shards(Vector3 pos, Material m, int count)
    {
        var go = new GameObject("IceShards");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
        main.startRotation3D = true;
        main.gravityModifier = 1.6f;
        main.startColor = new Color(0.75f, 0.92f, 1f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.separateAxes = true;
        rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = CubeMesh();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    public static void Tracer(Vector3 from, Vector3 to, Material m) => TracerFx.Spawn(from, to, m);

    // Пыль от пули: серое облачко и пара крошек
    public static void Puff(Vector3 pos, Material m)
    {
        var go = new GameObject("Puff");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startColor = new Color(0.55f, 0.5f, 0.47f, 0.7f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)6) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.1f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    private static Mesh cube;
    private static Mesh CubeMesh()
    {
        if (cube != null) return cube;
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(tmp);
        return cube;
    }

    // Круг-предупреждение на полу: куда упадёт метеор / прыгнет Вендиго
    public static GameObject Ring(Vector3 at, float radius, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "WarnRing";
        Object.Destroy(q.GetComponent<Collider>());
        q.transform.position = new Vector3(at.x, at.y + 0.06f, at.z);
        q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        q.AddComponent<RingPulse>();
        return q;
    }

    // Картинка кольца (белое с мягким краем) -- для круга-предупреждения
    public static Texture2D RingTexture()
    {
        return BossFx.Pixels(128, 128, (x, y) =>
        {
            float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.1f);
            float fill = d < 0.9f ? 0.22f : 0f;
            float a = Mathf.Max(ring, fill);
            return new Color(1f, 1f, 1f, a);
        });
    }
}
