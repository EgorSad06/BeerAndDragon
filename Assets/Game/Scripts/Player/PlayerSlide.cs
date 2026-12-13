using System.Collections.Generic;
using UnityEngine;

// Подкат (Shift, само движение и присед -- в KnightMovement): бьёт ногой всех, в кого въехал, и видно ногу.
//  - урон и отброс (вперёд и вверх) каждому IDamageable перед ногами, каждому один раз за подкат;
//  - от первого лица снизу выезжает правая нога рыцаря (кусок его же модели); камеру опускает CameraBob;
//    вместо неё можно показать плоский спрайт ноги (SetLegSprite) -- например, солдата в берцах на батарее Lvl3_Bridge;
//  - при попадании камеру дёргает;
//  - о каждом, в кого попали, сообщает KickedTarget -- по нему считает стрик KickStreak;
//  - толпа расступается: скелеты впереди отъезжают в стороны (SkeletonAI.Shove), а сквозь их капсулы в подкате
//    проезжаем (столкновения отключены до конца подката) -- в толпе не застрять.
// Добавляется сам из KnightMovement -- в сцене ничего настраивать не нужно.
[RequireComponent(typeof(KnightMovement))]
public class PlayerSlide : MonoBehaviour
{
    [Header("Удар ногой")]
    public float damage = 40f;
    public float knockback = 9f;            // вперёд, м/с для Rigidbody / импульс для Damageable
    public float knockUp = 4f;
    public float hitRadius = 0.7f;
    public float hitReach = 0.8f;           // центр зоны удара впереди игрока, у ног
    public Vector2 hitKick = new Vector2(1.5f, 0f);
    public LayerMask hitMask = ~0;

    [Header("Толпа расступается")]
    // зона у самого тела: дальний край не дальше зоны удара ногой -- сначала удар (стрик), потом отлетает в сторону
    public float partAhead = 0.3f;          // центр зоны впереди игрока
    public float partRadius = 1.1f;         // скелеты в этом круге отъезжают с пути
    public float partSpeed = 6f;            // м/с вбок

    [Header("Вид от первого лица")]
    public Vector3 legPosition = new Vector3(0.4f, -0.3f, 0.1f);       // бедро относительно камеры (справа снизу)
    public Vector3 legEuler = new Vector3(-92f, -35f, 0f);              // нога вперёд к центру экрана, носок вверх
    public float legSlideIn = 0.1f;         // секунд на то, чтобы нога выехала снизу
    // спрайт ноги (SetLegSprite): низ спрайта -- бедро у края кадра, верх -- носок ботинка
    public Vector3 spriteLegPosition = new Vector3(0.16f, -0.25f, 0.62f);
    public Vector3 spriteLegEuler = new Vector3(58f, 0f, 24f);         // лежит вперёд по земле, носком к центру экрана
    public float spriteLegHeight = 0.62f;

    private KnightMovement movement;
    private ThirdPersonCamera thirdPersonCamera;
    private SkaterController skater;
    private CameraPOV look;
    private PlayerStatusEffects status;
    private bool wasSliding;
    private float slideTime;
    private readonly HashSet<object> hitThisSlide = new HashSet<object>();
    private readonly Collider[] buffer = new Collider[32];
    private readonly HashSet<SkeletonAI> passedThrough = new HashSet<SkeletonAI>();
    private readonly List<Collider> ignoredColliders = new List<Collider>();
    private readonly List<Collider> ownColliders = new List<Collider>();

    private GameObject leg;
    private Mesh legMesh;
    private Vector3 footLocal;              // носок ноги в координатах leg
    private GameObject spriteLeg;           // замена ноги рыцаря (SetLegSprite), пока задана

    // Попали ногой: коллайдер цели и была ли она жива до удара
    public event System.Action<Collider, bool> KickedTarget;

    // Нога от первого лица в кадре и где её носок (оттуда идёт дым стрика)
    public bool FootVisible => Leg != null && Leg.activeInHierarchy;
    public Vector3 FootWorld => Leg == null ? transform.position
                              : Leg == spriteLeg ? spriteLeg.transform.TransformPoint(new Vector3(0f, 0.45f, 0f)) : leg.transform.TransformPoint(footLocal);
    public bool SpriteLeg => spriteLeg != null;
    private GameObject Leg => spriteLeg != null ? spriteLeg : leg;

    public bool IsSliding => movement != null && movement.state == KnightMovement.MovementState.sliding;

    void Awake()
    {
        movement = GetComponent<KnightMovement>();
        thirdPersonCamera = GetComponent<ThirdPersonCamera>();
        skater = GetComponent<SkaterController>();
        status = GetComponent<PlayerStatusEffects>();
    }

    void Start()
    {
        look = GetComponentInChildren<CameraPOV>();
        if (look == null) look = FindFirstObjectByType<CameraPOV>();
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            if (!c.isTrigger) ownColliders.Add(c);
        BuildLeg();
    }

    void OnDestroy()
    {
        if (legMesh != null) Destroy(legMesh);
    }

    // Показывать в подкате плоский спрайт ноги вместо ноги рыцаря (material -- текстура с прозрачностью, aspect -- ширина/высота);
    // null -- снова нога рыцаря
    public void SetLegSprite(Material material, float aspect = 0.4f)
    {
        if (spriteLeg != null) Destroy(spriteLeg);
        spriteLeg = null;
        if (material == null) return;
        if (look == null) look = GetComponentInChildren<CameraPOV>();
        if (look == null) look = FindFirstObjectByType<CameraPOV>();
        if (look == null) return;
        spriteLeg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        spriteLeg.name = "FirstPersonLegSprite";
        Destroy(spriteLeg.GetComponent<Collider>());
        spriteLeg.transform.SetParent(look.transform, false);
        spriteLeg.transform.localScale = new Vector3(spriteLegHeight * aspect, spriteLegHeight, 1f);
        MeshRenderer mr = spriteLeg.GetComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spriteLeg.SetActive(false);
        if (leg != null) leg.SetActive(false);
    }

    void Update()
    {
        bool sliding = IsSliding;
        if (sliding && !wasSliding)
        {
            hitThisSlide.Clear();
            slideTime = 0f;
        }
        if (!sliding && wasSliding) RestoreCollisions();
        wasSliding = sliding;
        if (sliding) slideTime += Time.deltaTime;

        if (sliding)
        {
            Kick();
            PartCrowd();
        }
        UpdateView(sliding);
    }

    // ---------------- толпа ----------------

    // Скелеты на пути отъезжают в сторону от линии подката (кто левее -- влево, правее -- вправо),
    // а с их коллайдерами игрок до конца подката не сталкивается
    private void PartCrowd()
    {
        Vector3 forward = movement.orientation != null ? movement.orientation.forward : transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) return;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        int n = Physics.OverlapSphereNonAlloc(transform.position + forward * partAhead, partRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            SkeletonAI ai = buffer[i].GetComponentInParent<SkeletonAI>();
            if (ai == null || !ai.enabled) continue;   // мёртвые выключают ИИ

            Vector3 to = ai.transform.position - transform.position;
            float side = Vector3.Dot(to, right);
            float sign = Mathf.Abs(side) < 0.05f ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(side);
            float centered = 1f - Mathf.Clamp01(Mathf.Abs(side) / partRadius);   // чем ближе к линии -- тем резче отскок
            ai.Shove((right * sign * (0.6f + 0.6f * centered) + forward * 0.3f) * partSpeed);

            if (passedThrough.Add(ai))
            {
                foreach (Collider c in ai.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger) continue;
                    foreach (Collider own in ownColliders)
                        if (own != null) Physics.IgnoreCollision(own, c, true);
                    ignoredColliders.Add(c);
                }
            }
        }
    }

    private void RestoreCollisions()
    {
        foreach (Collider c in ignoredColliders)
        {
            if (c == null) continue;
            foreach (Collider own in ownColliders)
                if (own != null) Physics.IgnoreCollision(own, c, false);
        }
        ignoredColliders.Clear();
        passedThrough.Clear();
    }

    // ---------------- удар ----------------

    private void Kick()
    {
        Vector3 forward = movement.orientation != null ? movement.orientation.forward : transform.forward;
        Vector3 feet = transform.position + Vector3.down * (movement.playerHeight * 0.5f - 0.35f);
        Vector3 center = feet + forward * hitReach;
        int n = Physics.OverlapSphereNonAlloc(center, hitRadius, buffer, hitMask, QueryTriggerInteraction.Ignore);
        bool hitEnemy = false;
        for (int i = 0; i < n; i++)
        {
            Collider col = buffer[i];
            if (col.transform.IsChildOf(transform)) continue;
            bool convex = col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex);
            Vector3 point = convex ? col.ClosestPoint(center) : col.bounds.ClosestPoint(center);
            Vector3 push = forward * knockback + Vector3.up * knockUp;

            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && hitThisSlide.Add(target))
            {
                hitEnemy = true;
                bool wasAlive = !(target is Damageable dead && dead.IsDead);
                float dmg = damage * (status != null ? status.DamageMultiplier : 1f);   // бонус стрика
                if (target is Damageable d) d.TakeHit(dmg, point, push);
                else target.TakeDamage(dmg);
                KickedTarget?.Invoke(col, wasAlive);
            }
            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.transform != transform && hitThisSlide.Add(rb))
                rb.AddForce(push, ForceMode.VelocityChange);
        }
        if (hitEnemy && look != null) look.AddRecoil(hitKick.x, Random.Range(-hitKick.y, hitKick.y));
    }

    void OnDrawGizmosSelected()
    {
        if (DebugGizmos.Hidden) return;   // в окне Game во время игры не рисуем
        KnightMovement m = movement != null ? movement : GetComponent<KnightMovement>();
        if (m == null) return;
        Vector3 forward = m.orientation != null ? m.orientation.forward : transform.forward;
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position + Vector3.down * (m.playerHeight * 0.5f - 0.35f) + forward * hitReach, hitRadius);
    }

    // ---------------- вид ----------------

    private bool FirstPerson => (thirdPersonCamera == null || !thirdPersonCamera.thirdPerson) && (skater == null || !skater.IsRiding);

    private void UpdateView(bool sliding)
    {
        // нога -- ребёнок камеры, вместе с ней опускается в присед (CameraBob)
        if (leg != null && spriteLeg != null && leg.activeSelf) leg.SetActive(false);
        GameObject l = Leg;
        if (l == null) return;
        bool show = sliding && FirstPerson;
        if (l.activeSelf != show) l.SetActive(show);
        if (!show) return;
        float k = Mathf.Clamp01(slideTime / Mathf.Max(0.01f, legSlideIn));
        k = 1f - (1f - k) * (1f - k);
        Vector3 shake = Random.insideUnitSphere * 0.006f;   // дрожит, пока едем по земле
        bool flat = l == spriteLeg;
        l.transform.localPosition = (flat ? spriteLegPosition : legPosition) + Vector3.down * (0.35f * (1f - k)) + shake;
        l.transform.localRotation = Quaternion.Euler(flat ? spriteLegEuler : legEuler);
    }

    // Правая нога рыцаря: треугольники, привязанные к костям правой ноги, в позе покоя.
    // Координаты -- от бедра: нога висит по -Y, носок смотрит в +Z; под камерой её поворачивает legEuler.
    private void BuildLeg()
    {
        if (look == null) return;
        KnightAnimator knight = GetComponentInChildren<KnightAnimator>(true);
        SkinnedMeshRenderer smr = knight != null ? knight.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return;
        Mesh src = smr.sharedMesh;
        Transform[] bones = smr.bones;
        int Bone(string name) { for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == name) return i; return -1; }
        int hip = Bone("UpperLeg.r"), knee = Bone("LowerLeg.r"), foot = Bone("Foot.r");
        int head = Bone("Head"), body = Bone("Body"), armL = Bone("UpperArm.l"), armR = Bone("UpperArm.r");
        if (hip < 0 || knee < 0 || foot < 0 || head < 0 || armL < 0 || armR < 0) return;
        Matrix4x4[] bind = src.bindposes;
        Vector3 BonePos(int i) => bind[i].inverse.MultiplyPoint3x4(Vector3.zero);

        Vector3 up = (BonePos(head) - BonePos(body >= 0 ? body : hip)).normalized;
        Vector3 right = (BonePos(armR) - BonePos(armL)).normalized;
        Vector3 forward = Vector3.Cross(right, up).normalized;
        Vector3 origin = BonePos(hip);

        var verts = new List<Vector3>(); src.GetVertices(verts);
        var normals = new List<Vector3>(); src.GetNormals(normals);
        var uvs = new List<Vector2>(); src.GetUVs(0, uvs);
        BoneWeight[] w = src.boneWeights;
        var legBones = new HashSet<int> { hip, knee, foot };
        bool IsLeg(int v) => legBones.Contains(Dominant(w[v]));

        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var tris = new List<int>();
        Vector3 ToLeg(Vector3 p) => new Vector3(Vector3.Dot(p, right), Vector3.Dot(p, up), Vector3.Dot(p, forward));
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] t = src.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3)
            {
                if (!(IsLeg(t[i]) && IsLeg(t[i + 1]) && IsLeg(t[i + 2]))) continue;
                for (int j = 0; j < 3; j++)
                {
                    int v = t[i + j];
                    if (!map.TryGetValue(v, out int m))
                    {
                        m = nv.Count;
                        map[v] = m;
                        nv.Add(ToLeg(verts[v] - origin));
                        nn.Add(normals.Count > v ? ToLeg(normals[v]) : Vector3.up);
                        nu.Add(uvs.Count > v ? uvs[v] : Vector2.zero);
                    }
                    tris.Add(m);
                }
            }
        }
        if (tris.Count == 0) return;

        // Модель рыцаря может быть отмасштабирована -- нога в кадре того же размера, что и в мире
        float scale = smr.transform.lossyScale.y;
        legMesh = new Mesh { name = "FirstPersonLeg" };
        legMesh.SetVertices(nv.ConvertAll(p => p * scale));
        legMesh.SetNormals(nn);
        legMesh.SetUVs(0, nu);
        legMesh.SetTriangles(tris, 0);
        legMesh.RecalculateBounds();
        Bounds lb = legMesh.bounds;               // нога висит по -Y, носок -- в +Z
        footLocal = new Vector3(lb.center.x, lb.min.y + 0.04f, Mathf.Lerp(lb.center.z, lb.max.z, 0.6f));

        leg = new GameObject("FirstPersonLeg");
        leg.transform.SetParent(look.transform, false);
        leg.AddComponent<MeshFilter>().sharedMesh = legMesh;
        MeshRenderer mr = leg.AddComponent<MeshRenderer>();
        mr.sharedMaterial = smr.sharedMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // тень даёт сама модель рыцаря
        leg.SetActive(false);
    }

    private static int Dominant(BoneWeight b)
    {
        int i = b.boneIndex0;
        float best = b.weight0;
        if (b.weight1 > best) { best = b.weight1; i = b.boneIndex1; }
        if (b.weight2 > best) { best = b.weight2; i = b.boneIndex2; }
        if (b.weight3 > best) i = b.boneIndex3;
        return i;
    }
}
