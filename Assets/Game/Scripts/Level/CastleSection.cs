using System.Collections.Generic;
using UnityEngine;

// Секция коридоров замка (Lvl3). Решётку на выходе открывает рычаг (CastleLever) где-то в секции -- к нему от решётки
// тянется яркий провод (wires: жёлтый, после рычага -- зелёный, с огоньками wireLights); скелетов убивать не обязательно.
//  - игрок зашёл в одну из клеток секции (areas): во всех зонах секции появляются скелеты (по нескольку зон за кадр,
//    ближние первыми), быстрее обычных (speedScale), гонятся дальше обычного (huntRange);
//  - вход в секцию -- сохранение (checkpointFlag, «Сохранено» в ленте): умер -- снова здесь, у двери (entry);
//  - рычаг опущен -- флаг flag, решётки (gates) уезжают вверх, лампы у решёток (lamps) зеленеют;
//  - далёкие скелеты (дальше cullDistance от игрока) выключаются целиком -- в замке их сотни.
// Флаг уже стоит (перезапуск после смерти) -- скелетов нет, решётки подняты, рычаг опущен.
public class CastleSection : MonoBehaviour
{
    public enum State { Waiting, Fighting }

    public string flag;                          // рычаг опущен -- решётки подняты
    public string checkpointFlag;                // игрок дошёл сюда -- сохранение у входа
    public List<Bounds> areas = new List<Bounds>();
    public Vector3 entry;                        // где начинать после смерти (у двери в секцию)
    public float entryYaw;
    public List<SkeletonSpawnZone> zones = new List<SkeletonSpawnZone>();
    public List<Transform> gates = new List<Transform>();
    public CastleLever lever;
    public float gateRise = 7.6f;
    public float gateTime = 2.2f;
    public AudioClip gateSound;

    [Header("Провод и лампы")]
    public List<Renderer> wires = new List<Renderer>();
    public List<Light> wireLights = new List<Light>();
    public List<Renderer> lamps = new List<Renderer>();
    public Material wireOn;
    public Material lampOn;
    public Color wireLightOn = new Color(0.3f, 1f, 0.45f);

    [Header("Скелеты")]
    public float speedScale = 1.6f;
    public float huntRange = 45f;
    public float cullDistance = 38f;
    public int zonesPerFrame = 2;
    [Tooltip("Свечение костей в темноте замка: эмиссия по своей текстуре (0 -- как обычно)")]
    public float boneGlow = 0.85f;

    public State Now { get; private set; } = State.Waiting;
    public bool Opened { get; private set; }     // рычаг опущен
    public float GateOpen { get; private set; }  // 0..1
    public int Alive { get; private set; }
    public int Total { get; private set; }
    public int Active { get; private set; }      // включённых (не отсечённых по расстоянию)
    public bool SpawnFinished => pending.Count == 0 && Now == State.Fighting;
    public IReadOnlyList<GameObject> Skeletons => skeletons;

    private readonly List<Vector3> gateHome = new List<Vector3>();
    private readonly List<SkeletonSpawnZone> pending = new List<SkeletonSpawnZone>();
    private readonly List<GameObject> skeletons = new List<GameObject>();
    private float nextCull;
    private AudioSource gateVoice;

    void Start()
    {
        foreach (Transform g in gates) gateHome.Add(g != null ? g.localPosition : Vector3.zero);
        if (!string.IsNullOrEmpty(flag) && GameFlags.Has(flag))
        {
            foreach (SkeletonSpawnZone z in zones) if (z != null) z.gameObject.SetActive(false);
            Opened = true;
            ShowOpened();
            SetGates(1f);
            if (lever != null) lever.ShowPulled();
        }
    }

    void Update()
    {
        PlayerHealth p = PlayerReach.Player;
        bool inside = p != null && !p.IsDead && Contains(p.transform.root.position);
        if (inside && Now == State.Waiting)
        {
            if (Opened) Save();
            else Begin();
        }
        if (pending.Count > 0) SpawnSome();
        if (Now == State.Fighting && Time.time >= nextCull && p != null)
        {
            nextCull = Time.time + 0.4f;
            Cull(p.transform.root.position);
        }
        if (Opened && GateOpen < 1f)
        {
            SetGates(Mathf.MoveTowards(GateOpen, 1f, Time.deltaTime / Mathf.Max(0.1f, gateTime)));
            if (GateOpen >= 1f && gateVoice != null) gateVoice.Stop();
        }
    }

    public bool Contains(Vector3 pos)
    {
        foreach (Bounds b in areas) if (b.Contains(pos)) return true;
        return false;
    }

    // Зашёл в секцию: сохранение, скелеты во всех зонах (ближние -- первыми)
    public void Begin()
    {
        if (Now != State.Waiting) return;
        Now = State.Fighting;
        Save();
        PlayerHealth p = PlayerReach.Player;
        Vector3 from = p != null ? p.transform.root.position : transform.position;
        foreach (SkeletonSpawnZone z in zones) if (z != null && !z.HasSpawned) pending.Add(z);
        pending.Sort((a, b) => (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
        if (gates.Count > 0 && !Opened)
            ScreenCaption.Show("Решётка заперта -- найди рычаг: к нему ведёт жёлтый провод.", 3.5f, new Color(1f, 0.9f, 0.35f));
    }

    private void Save()
    {
        if (string.IsNullOrEmpty(checkpointFlag) || GameFlags.Has(checkpointFlag)) return;
        GameFlags.Set(checkpointFlag);
        PlayerHealth p = PlayerReach.Player;
        if (p != null) CheckpointState.Save(p.transform.root.GetComponentInChildren<Inventory>(), checkpointFlag);
        HudMessages.Post("Сохранено");
    }

    // Все зоны -- сразу (проверки)
    public void SpawnAll()
    {
        if (Now == State.Waiting) Begin();
        while (pending.Count > 0) SpawnSome();
    }

    private void SpawnSome()
    {
        for (int i = 0; i < zonesPerFrame && pending.Count > 0; i++)
        {
            SkeletonSpawnZone z = pending[0];
            pending.RemoveAt(0);
            if (z == null) continue;
            z.Spawn();
            foreach (GameObject s in z.Spawned)
            {
                if (s == null) continue;
                skeletons.Add(s);
                var ai = s.GetComponent<SkeletonAI>();
                if (ai != null)
                {
                    ai.loseRange = Mathf.Max(ai.loseRange, huntRange);
                    ai.SetSpeedScale(speedScale);
                }
                Brighten(s);
                var anim = s.GetComponent<Animator>();
                if (anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;   // за кадром -- не считать
            }
        }
        Total = skeletons.Count;
    }

    // Скелет ярче: материалы заменяются копиями со свечением по своей текстуре (копия на материал -- одна на всех).
    // Имя копии -- как у оригинала (по нему SkeletonCreep находит краску щита).
    private static readonly Dictionary<(Material, float), Material> glowCopies = new Dictionary<(Material, float), Material>();

    private void Brighten(GameObject skeleton) => BrightenSkeleton(skeleton, boneGlow);

    // То же для любого скелета (армия на мосту Lvl3_Bridge)
    public static void BrightenSkeleton(GameObject skeleton, float boneGlow)
    {
        if (boneGlow <= 0f || skeleton == null) return;
        foreach (Renderer r in skeleton.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = Glow(mats[i], boneGlow);
            r.sharedMaterials = mats;
        }
    }

    private static Material Glow(Material m, float k)
    {
        if (m == null || !m.HasProperty("_EmissionColor")) return m;
        if (glowCopies.TryGetValue((m, k), out Material copy) && copy != null) return copy;
        copy = new Material(m) { name = m.name };
        if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", Color.white);
        Texture map = copy.HasProperty("_BaseMap") ? copy.GetTexture("_BaseMap") : null;
        if (map != null) copy.SetTexture("_EmissionMap", map);
        copy.SetColor("_EmissionColor", new Color(0.85f, 0.95f, 1.15f) * k);   // холодный -- не сливается с жёлтым камнем
        copy.EnableKeyword("_EMISSION");
        copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        glowCopies[(m, k)] = copy;
        return copy;
    }

    private void Cull(Vector3 player)
    {
        int alive = 0, active = 0;
        foreach (GameObject s in skeletons)
        {
            if (s == null) continue;
            if (s.GetComponent<SkeletonCreep>().IsDead) continue;
            alive++;
            Vector3 d = s.transform.position - player;
            d.y = 0f;
            bool on = d.magnitude < cullDistance;
            if (s.activeSelf != on) s.SetActive(on);
            if (on) active++;
        }
        Alive = alive;
        Active = active;
    }

    // Рычаг опущен: решётки вверх, провод зеленеет
    public void Open()
    {
        if (Opened) return;
        Opened = true;
        if (!string.IsNullOrEmpty(flag)) GameFlags.Set(flag);
        ShowOpened();
        if (gates.Count > 0) ScreenCaption.Show("Рычаг опущен -- решётка поднимается!", 2.5f, new Color(0.5f, 1f, 0.55f));
        if (gateSound != null && gates.Count > 0)
        {
            gateVoice = gates[0].gameObject.AddComponent<AudioSource>();
            gateVoice.clip = gateSound;
            gateVoice.loop = true;
            gateVoice.spatialBlend = 0.6f;
            gateVoice.maxDistance = 40f;
            gateVoice.Play();
        }
    }

    private void ShowOpened()
    {
        if (wireOn != null) foreach (Renderer r in wires) if (r != null) r.sharedMaterial = wireOn;
        foreach (Light l in wireLights) if (l != null) l.color = wireLightOn;
        if (lampOn != null) foreach (Renderer r in lamps) if (r != null) r.sharedMaterial = lampOn;
    }

    private void SetGates(float k)
    {
        GateOpen = k;
        float y = gateRise * Mathf.SmoothStep(0f, 1f, k);
        for (int i = 0; i < gates.Count; i++)
            if (gates[i] != null) gates[i].localPosition = gateHome[i] + Vector3.up * y;
    }
}
