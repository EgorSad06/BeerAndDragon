using System.Collections.Generic;
using UnityEngine;

// Удар с неба: Shift в прыжке -- рыцарь камнем летит вниз (само падение -- в KnightMovement), а приземлившись,
// бьёт по кругу на земле:
//  - урон и радиус растут с высотой падения (Damage / Radius), к краю круга урон слабее (Falloff);
//  - всех в круге отбрасывает от центра и вверх, живых скелетов ещё и отталкивает в сторону (SkeletonAI.Shove);
//  - камеру дёргает вниз; бонус урона стрика подката (PlayerStatusEffects.DamageMultiplier) тоже работает;
//  - поднимается пыль цвета поверхности, на которую упали (SurfaceColor): ударная волна (толстое кольцо с обводкой
//    по земле до края зоны удара), густое кольцо клубов и столб вверх; чем выше падали -- тем больше.
// Удар в голову: если в homingRange есть живой скелет (видно его голову, она не выше нас) -- падение наводится
// ногами на голову ближайшего. Коснулись -- встаём на неё (KnightMovement.Pin): сочный хруст черепа, скелет замирает
// на crushTime (SkeletonAI.Freeze), игрок неуязвим. Потом голова разбита (crushDamage), на экране "SHATTERED!"
// (событие HeadCrushed -> UI CrushText), а мы падаем дальше вниз и бьём по области, как обычно (высота -- от места,
// где нажали Shift). Не долетели за homingTimeout -- просто падаем вниз.
// Звуки -- Resources/Sounds/Player/Slam (синтез: tools/audio/slam_sounds.py): head_crush и slam_land (громче с высоты).
// Добавляется сам из KnightMovement -- в сцене ничего настраивать не нужно.
[RequireComponent(typeof(KnightMovement))]
public class PlayerSlam : MonoBehaviour
{
    [Header("Урон по области (зависит от высоты падения)")]
    public float baseDamage = 15f;
    public float damagePerMeter = 10f;
    public float maxDamage = 160f;
    public float baseRadius = 2f;
    public float radiusPerMeter = 0.25f;
    public float maxRadius = 6f;
    [Range(0f, 1f)] public float edgeDamage = 0.4f;     // доля урона на краю круга
    public float knockOut = 5f;                          // м/с от центра
    public float knockUp = 4f;                           // м/с вверх
    public LayerMask hitMask = ~0;

    [Header("Удар в голову")]
    public float homingRange = 12f;                      // ищем врагов в этом радиусе
    public float homingTimeout = 1.2f;                   // не долетели за столько секунд -- падаем вниз
    public float contactDistance = 0.9f;                 // ноги ближе к макушке -- встали на голову
    public float crushTime = 0.3f;                       // сколько стоим на голове (враг замер, хрустит)
    public float crushDamage = 250f;                     // урон по голове в конце
    public float crushShake = 0.6f;                      // дрожь камеры во время хруста, град

    [Header("Камера и пыль")]
    public float cameraKick = 3f;                        // град вниз, плюс по 0.3 за метр
    public float fullDustHeight = 12f;                   // с такой высоты пыли больше всего
    public Color fallbackDust = new Color(0.6f, 0.58f, 0.55f);

    [Header("Звук")]
    public AudioClip crushSound;                         // пусто -- Resources/Sounds/Player/Slam/head_crush
    public AudioClip landSound;                          // пусто -- Resources/Sounds/Player/Slam/slam_land
    [Range(0f, 1f)] public float crushVolume = 1f;
    public Vector2 landVolume = new Vector2(0.45f, 1f);  // с малой высоты .. с fullDustHeight и выше

    // Голову раздавили -- UI показывает надпись
    public static event System.Action<PlayerSlam> HeadCrushed;

    private KnightMovement movement;
    private PlayerStatusEffects status;
    private CameraPOV look;
    private ParticleSystem ring, plume, wave;
    private Material waveMat;
    private Texture2D waveTex;
    private readonly Collider[] buffer = new Collider[64];
    private readonly HashSet<object> hitThisSlam = new HashSet<object>();
    private readonly RaycastHit[] rays = new RaycastHit[8];

    private PlayerHealth health;
    private readonly List<Collider> ownColliders = new List<Collider>();
    private readonly List<Collider> ignoredColliders = new List<Collider>();
    private SkeletonAI target;
    private Transform targetHead;
    private float homingSince;
    private bool crushing;
    private float crushEnd;
    private float nextShake;
    private AudioSource source;
    private Vector3 headTop;                             // от кости головы до макушки (TopOffset)

    // ---- формулы (покрыты PlayerSlamTests) ----

    public static float Damage(float height, float baseDamage, float perMeter, float max)
        => Mathf.Clamp(baseDamage + perMeter * Mathf.Max(0f, height), 0f, max);

    public static float Radius(float height, float baseRadius, float perMeter, float max)
        => Mathf.Clamp(baseRadius + perMeter * Mathf.Max(0f, height), baseRadius, max);

    // 1 в центре -> edge на краю -> 0 за кругом
    public static float Falloff(float distance, float radius, float edge)
    {
        if (radius <= 0f || distance > radius) return 0f;
        return Mathf.Lerp(1f, edge, distance / radius);
    }

    void Awake()
    {
        movement = GetComponent<KnightMovement>();
        status = GetComponent<PlayerStatusEffects>();
        health = GetComponent<PlayerHealth>();
        movement.Slammed += OnSlammed;
        movement.SlamStarted += OnSlamStarted;
    }

    void Start()
    {
        look = GetComponentInChildren<CameraPOV>();
        ItemUser items = GetComponent<ItemUser>();
        Material dust = items != null ? items.smokeMaterial : null;
        if (crushSound == null) crushSound = Resources.Load<AudioClip>("Sounds/Player/Slam/head_crush");
        if (landSound == null) landSound = Resources.Load<AudioClip>("Sounds/Player/Slam/slam_land");
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            if (!c.isTrigger) ownColliders.Add(c);
        ring = BuildRing(dust);
        plume = BuildPlume(dust);
        wave = BuildWave(dust);
    }

    void OnDestroy()
    {
        if (movement != null)
        {
            movement.Slammed -= OnSlammed;
            movement.SlamStarted -= OnSlamStarted;
        }
        if (crushing && health != null) health.invulnerable = false;
        if (ring != null) Destroy(ring.gameObject);
        if (plume != null) Destroy(plume.gameObject);
        if (wave != null) Destroy(wave.gameObject);
        if (waveMat != null) Destroy(waveMat);
        if (waveTex != null) Destroy(waveTex);
    }

    // ---------------------------------------------------------------- удар в голову

    private void OnSlamStarted()
    {
        SkeletonAI ai = FindTarget(out Transform head);
        if (ai == null) return;
        target = ai;
        targetHead = head;
        headTop = TopOffset(head);
        homingSince = Time.time;
        movement.SlamHoming = head;
        movement.SlamHomingOffset = headTop;
        IgnoreTarget(true);   // летим сквозь его тело прямо к макушке
    }

    void FixedUpdate()
    {
        if (target == null) return;
        if (crushing)
        {
            movement.Pin(targetHead.position + headTop + Vector3.up * (movement.playerHeight * 0.5f));
            if (Time.time >= crushEnd) EndCrush();
            return;
        }
        bool lost = !movement.IsSlamming || targetHead == null || !target.enabled || Time.time - homingSince > homingTimeout;
        if (lost)
        {
            DropTarget();
            return;
        }
        if (Vector3.Distance(movement.FeetPosition, targetHead.position + headTop) < contactDistance) BeginCrush();
    }

    void Update()
    {
        if (!crushing || look == null || Time.time < nextShake) return;
        nextShake = Time.time + 0.07f;
        look.AddRecoil(Random.Range(-crushShake, crushShake), Random.Range(-crushShake, crushShake));   // дрожь в такт хрусту
    }

    private void BeginCrush()
    {
        crushing = true;
        crushEnd = Time.time + crushTime;
        movement.Pin(targetHead.position + headTop + Vector3.up * (movement.playerHeight * 0.5f));
        if (health != null) health.invulnerable = true;
        target.Freeze(crushTime + 0.1f);
        Play(crushSound, crushVolume, Random.Range(0.95f, 1.05f));
        if (look != null) look.AddRecoil(-4f, 0f);
        GameLog.Info("Slam", $"Удар в голову: {target.name}");
    }

    private void EndCrush()
    {
        SkeletonAI ai = target;
        Transform head = targetHead;
        crushing = false;
        if (health != null) health.invulnerable = false;
        ai.Unfreeze();

        // голова разбита: урон сверху вниз, кости летят под ноги
        Damageable d = ai.GetComponent<Damageable>();
        if (d == null) d = ai.GetComponentInChildren<Damageable>();
        float damage = crushDamage * (status != null ? status.DamageMultiplier : 1f);
        Vector3 forward = movement.orientation != null ? movement.orientation.forward : transform.forward;
        if (d != null) d.TakeHit(damage, head.position, Vector3.down * 6f + forward * 2f);
        if (look != null) look.AddRecoil(-5f, 0f);
        HeadCrushed?.Invoke(this);

        DropTarget();
        movement.Unpin();   // дальше -- вниз, на земле удар по области
    }

    private void DropTarget()
    {
        IgnoreTarget(false);
        movement.SlamHoming = null;
        target = null;
        targetHead = null;
    }

    private void IgnoreTarget(bool ignore)
    {
        if (ignore)
        {
            foreach (Collider c in target.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                foreach (Collider own in ownColliders)
                    if (own != null) Physics.IgnoreCollision(own, c, true);
                ignoredColliders.Add(c);
            }
            return;
        }
        foreach (Collider c in ignoredColliders)
        {
            if (c == null) continue;
            foreach (Collider own in ownColliders)
                if (own != null) Physics.IgnoreCollision(own, c, false);
        }
        ignoredColliders.Clear();
    }

    // Ближайший живой скелет в homingRange, чья голова видна и не выше нас
    private SkeletonAI FindTarget(out Transform head)
    {
        head = null;
        SkeletonAI best = null;
        float bestDist = float.MaxValue;
        int n = Physics.OverlapSphereNonAlloc(transform.position, homingRange, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            SkeletonAI ai = buffer[i].GetComponentInParent<SkeletonAI>();
            if (ai == null || !ai.enabled || ai == best) continue;
            Transform h = HeadOf(ai.transform);
            Vector3 top = h.position + TopOffset(h);
            if (top.y > transform.position.y + 0.5f) continue;
            float dist = Vector3.Distance(transform.position, top);
            if (dist >= bestDist || !CanSee(top, ai.transform)) continue;
            best = ai;
            bestDist = dist;
            head = h;
        }
        return best;
    }

    private bool CanSee(Vector3 point, Transform enemy)
    {
        Vector3 from = transform.position;
        Vector3 to = point - from;
        int n = Physics.RaycastNonAlloc(from, to.normalized, rays, to.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = rays[i].transform;
            if (t.IsChildOf(transform) || t.IsChildOf(enemy)) continue;
            if (t.GetComponentInParent<SkeletonAI>() != null) continue;   // другие скелеты не заслоняют
            return false;
        }
        return true;
    }

    // Кость головы: макушка Mixamo (HeadTop_End) -> кость Head гуманоида -> что-то с "head" в имени -> сам объект
    public static Transform HeadOf(Transform root)
    {
        Transform named = null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.EndsWith("headtop_end")) return t;
            if (named == null && n.EndsWith("head")) named = t;
        }
        Animator a = root.GetComponent<Animator>();
        if (a != null && a.isHuman)
        {
            Transform h = a.GetBoneTransform(HumanBodyBones.Head);
            if (h != null) return h;
        }
        return named != null ? named : root;
    }

    // От найденной кости до макушки: HeadTop_End -- уже макушка, кость Head -- у основания черепа,
    // голову не нашли (сам объект) -- рост скелета по его CharacterController
    public static Vector3 TopOffset(Transform head)
    {
        string n = head.name.ToLowerInvariant();
        if (n.EndsWith("headtop_end")) return Vector3.up * 0.03f;
        CharacterController cc = head.GetComponent<CharacterController>();
        if (cc != null) return Vector3.up * (cc.center.y + cc.height * 0.5f) * head.lossyScale.y;
        return Vector3.up * 0.18f;
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || source == null) return;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume);
    }

    // ---------------------------------------------------------------- удар о землю

    private void OnSlammed(float height)
    {
        // земля под ногами: точка, нормаль и чем покрыта
        Vector3 ground = transform.position + Vector3.down * (movement.playerHeight * 0.5f);
        Vector3 normal = Vector3.up;
        Color surface = fallbackDust;
        int n = Physics.RaycastNonAlloc(transform.position, Vector3.down, rays, movement.playerHeight * 0.5f + 1.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            if (rays[i].transform.IsChildOf(transform) || rays[i].distance >= best) continue;
            best = rays[i].distance;
            ground = rays[i].point;
            normal = rays[i].normal;
            surface = SurfaceColor.Sample(rays[i], fallbackDust);
        }

        float radius = Radius(height, baseRadius, radiusPerMeter, maxRadius);
        float damage = Damage(height, baseDamage, damagePerMeter, maxDamage) * (status != null ? status.DamageMultiplier : 1f);
        int targets = HitArea(ground, radius, damage, 1f + height * 0.08f);

        if (look != null) look.AddRecoil(-(cameraKick + Mathf.Min(height, 20f) * 0.3f), 0f);
        float amount = Mathf.Clamp01(height / fullDustHeight);
        Dust(ground, normal, SurfaceColor.Dust(surface), amount, radius);
        Play(landSound, Mathf.Lerp(landVolume.x, landVolume.y, amount), Mathf.Lerp(1.08f, 0.88f, amount));   // выше -- громче и ниже
        GameLog.Info("Slam", $"Удар с высоты {height:0.0} м: урон {damage:0}, радиус {radius:0.0} м, целей {targets}");
    }

    private int HitArea(Vector3 center, float radius, float damage, float force)
    {
        hitThisSlam.Clear();
        int targets = 0;
        int n = Physics.OverlapSphereNonAlloc(center, radius, buffer, hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider col = buffer[i];
            if (col.transform.IsChildOf(transform)) continue;
            bool convex = col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex);
            Vector3 point = convex ? col.ClosestPoint(center) : col.bounds.ClosestPoint(center);
            Vector3 flat = point - center;
            flat.y = 0f;
            float k = Falloff(flat.magnitude, radius, edgeDamage);
            if (k <= 0f) continue;
            Vector3 outward = flat.sqrMagnitude > 0.0001f ? flat.normalized : Random.insideUnitSphere.normalized;
            outward.y = 0f;
            Vector3 push = (outward * knockOut + Vector3.up * knockUp) * force * k;

            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && hitThisSlam.Add(target))
            {
                targets++;
                if (target is Damageable d) d.TakeHit(damage * k, point, push);
                else target.TakeDamage(damage * k);
                SkeletonAI ai = col.GetComponentInParent<SkeletonAI>();
                if (ai != null && ai.enabled) ai.Shove(outward * knockOut * force * k);
            }
            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic && hitThisSlam.Add(rb))
                rb.AddForce(push, ForceMode.VelocityChange);
        }
        return targets;
    }

    // ---------------------------------------------------------------- пыль

    private void Dust(Vector3 point, Vector3 normal, Color color, float amount, float radius)
    {
        if (ring == null || plume == null) return;
        Quaternion onGround = Quaternion.FromToRotation(Vector3.up, normal);
        ring.transform.SetPositionAndRotation(point + normal * 0.1f, onGround);
        plume.transform.SetPositionAndRotation(point + normal * 0.1f, onGround);

        if (wave != null) wave.transform.position = point + normal * 0.06f;

        float size = Mathf.Lerp(1.3f, 2.4f, amount);
        var rm = ring.main;
        rm.startSize = new ParticleSystem.MinMaxCurve(0.9f * size, 2.0f * size);
        rm.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.5f, radius * 3.2f);   // кольцо докатывается до края удара и дальше
        var pm = plume.main;
        pm.startSize = new ParticleSystem.MinMaxCurve(1.3f * size, 2.6f * size);
        pm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f + 5f * amount);

        Color c = color;
        c.a = 1f;
        var p = new ParticleSystem.EmitParams { startColor = c };
        ring.Emit(p, Mathf.RoundToInt(Mathf.Lerp(45f, 120f, amount)));
        plume.Emit(p, Mathf.RoundToInt(Mathf.Lerp(14f, 40f, amount)));

        if (wave != null)
        {
            // ударная волна: плоское кольцо на земле разлетается до края зоны удара и чуть дальше, за ним второе поменьше
            var outerWave = new ParticleSystem.EmitParams { startColor = c, startSize = radius * 2.6f, startLifetime = 0.4f + 0.15f * amount };
            wave.Emit(outerWave, 1);
            var innerWave = new ParticleSystem.EmitParams { startColor = c, startSize = radius * 1.5f, startLifetime = 0.3f };
            wave.Emit(innerWave, 1);
        }
    }

    // Кольцо: клубы катятся по земле от центра и тормозят
    private ParticleSystem BuildRing(Material material)
    {
        ParticleSystem ps = NewDust("SlamDustRing", material);
        var main = ps.main;
        main.gravityModifier = -0.03f;

        main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;   // круг в плоскости земли, частицы -- наружу
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.radius = 0.5f;

        var vel = ps.velocityOverLifetime;   // и потихоньку поднимаются
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.2f, 1.0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.6f;
        limit.dampen = 0.08f;
        return ps;
    }

    // Столб: несколько крупных клубов вверх из центра
    private ParticleSystem BuildPlume(Material material)
    {
        ParticleSystem ps = NewDust("SlamDustPlume", material);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
        main.gravityModifier = 0.05f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;     // конус смотрит по +Z системы -> поворачиваем вверх
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.angle = 40f;
        shape.radius = 0.6f;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.8f;
        limit.dampen = 0.05f;
        return ps;
    }

    // Ударная волна: плоское толстое кольцо с тёмной обводкой лежит на земле и разлетается, тает в конце
    private ParticleSystem BuildWave(Material template)
    {
        waveTex = MakeWaveTexture(128);
        if (template != null) waveMat = new Material(template);
        else
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) return null;
            waveMat = new Material(s);
            ItemUser.SetupTransparent(waveMat);
        }
        waveMat.SetTexture("_BaseMap", waveTex);
        waveMat.mainTexture = waveTex;

        ParticleSystem ps = NewDust("SlamShockwave", waveMat);
        var main = ps.main;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.maxParticles = 8;
        var shape = ps.shape;             // из одной точки -- центра удара
        shape.enabled = false;
        var size = ps.sizeOverLifetime;   // быстро разлетается и почти останавливается у края
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 4f), new Keyframe(0.45f, 0.9f), new Keyframe(1f, 1f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = false;
        var col = ps.colorOverLifetime;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;   // лежит на земле
        return ps;
    }

    // Толстое кольцо: светлая заливка (красится цветом пыли), тёмная обводка снаружи и изнутри
    private static Texture2D MakeWaveTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "SlamWave", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        Color32[] px = new Color32[size * size];
        const float inner = 0.30f, outer = 0.48f, ink = 0.035f;
        float aa = 1.5f / size;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(new Vector2((x + 0.5f) / size, (y + 0.5f) / size), new Vector2(0.5f, 0.5f));
                float alpha = Mathf.Clamp01((outer - r) / aa) * Mathf.Clamp01((r - inner) / aa);
                float edge = Mathf.Min(r - inner, outer - r);                 // до ближнего края кольца
                float v = Mathf.Lerp(0.07f, 1f, Mathf.Clamp01((edge - ink) / aa));
                byte b = (byte)(v * 255f);
                px[y * size + x] = new Color32(b, b, b, (byte)(alpha * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static ParticleSystem NewDust(string name, Material material)
    {
        GameObject go = new GameObject(name);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;                         // всегда "играет" -- Emit срабатывает в любой момент
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 600;
        var emission = ps.emission;
        emission.enabled = false;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) });   // плотная, тает только под конец
        col.color = g;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        if (material == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s != null)
            {
                material = new Material(s);
                material.SetTexture("_BaseMap", ItemUser.MakeSoftCircle(64));
                ItemUser.SetupTransparent(material);
            }
        }
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }
}
