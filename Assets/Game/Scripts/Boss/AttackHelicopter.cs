using System.Collections;
using UnityEngine;

// Боевой вертолёт Вендиго (Lvl3_Tower, вторая фаза). Ведёт его WendigoFight:
//   FlyTo     -- прилететь / улететь по точкам (ролики);
//   Orbit     -- активно летает вокруг крыши: радиус и высота «дышат», то и дело меняет направление, иногда
//                проносится над крышей на другую сторону; носом -- к игроку, с креном по ходу.
//                Раз в salvoEvery -- залп ракет (salvoSize штук по игроку; на летящую ракету можно запрыгнуть --
//                WendigoFight), между залпами -- очереди из пулемёта (трассеры, попадание -- немного урона);
//   Hits      -- сколько раз по нему уже рубанули мечом: дымит всё сильнее.
//   allGuns   -- третья фаза (Джавелин): дымит, кружит по краю арены (edgeRadius) без рывков и бьёт всем сразу --
//                залпы ракет и очереди пулемёта идут одновременно.
// Лопасти (MainRotor, TailRotor из Apache.fbx) крутятся вокруг осей самого вертолёта; поверх -- лёгкий диск «размытия».
public class AttackHelicopter : MonoBehaviour
{
    public enum State { Hidden, FlyTo, Orbit, Hover }

    public WendigoFight fight;
    public Transform body;                       // модель (носом к +Z)
    public Transform rotor, tailRotor;
    public float rotorSpeed = 620f, tailSpeed = 1500f;          // град/с
    public Transform[] pylons;                   // откуда вылетают ракеты (под крылышками)
    public Transform gun;                        // пулемёт под носом
    public Transform seat;                       // где сидит Вендиго
    public Transform deck;                       // куда игрок запрыгивает (на крылышко)
    public float radius = 46f, height = 15f, orbitSpeed = 16f;  // град/с
    public float salvoEvery = 6f, salvoGap = 0.32f;
    public int salvoSize = 5;
    public float burstEvery = 2.2f, roundsPerSecond = 11f, bulletDamage = 2.5f, bulletSpread = 2.2f;
    public int burstSize = 9;
    public ParticleSystem smoke;
    public bool allGuns;                         // третья фаза: дымит, кружит по краю арены и бьёт всем сразу (ракеты + пулемёт)
    public float edgeRadius = 47f;
    public Material tracer;
    public AudioClip rotorLoop, launch, gunShot;
    [Range(0f, 1f)] public float engineVolume = 1f;             // helicopter_loop.wav: слышно на всей арене, громче музыки боя

    public State Now { get; private set; } = State.Hidden;
    public int Hits { get; private set; }
    public int SalvoCount { get; private set; }
    public int Rounds { get; private set; }      // сколько пуль выпустил
    public int RoundsHit { get; private set; }
    public bool Arrived => Now != State.FlyTo;

    private Vector3 flyFrom, flyTo, center;
    private float flyT, flyTime, angle, nextSalvo, nextBurst, bank, dir = 1f, dirT, dash, dashT, life;
    private AudioSource engine, gunVoice;
    private Coroutine salvo, burst;

    void Awake()
    {
        engine = gameObject.AddComponent<AudioSource>();
        engine.clip = rotorLoop;
        engine.loop = true;
        engine.spatialBlend = 0.6f;                                 // наполовину «везде»: вертолёт за краем крыши -- всё равно гудит
        engine.minDistance = 45f;
        engine.maxDistance = 400f;
        engine.volume = engineVolume;
        gunVoice = gameObject.AddComponent<AudioSource>();
        gunVoice.spatialBlend = 0.7f;
        gunVoice.minDistance = 20f;
        gunVoice.maxDistance = 300f;
        if (smoke != null)
        {
            var em = smoke.emission;
            em.enabled = false;
        }
    }

    public void Show(Vector3 at, Vector3 lookAt)
    {
        gameObject.SetActive(true);
        transform.position = at;
        Look(lookAt, 1f, 0f);
        if (engine.clip != null && !engine.isPlaying) engine.Play();
    }

    public void FlyTo(Vector3 to, float seconds)
    {
        flyFrom = transform.position;
        flyTo = to;
        flyT = 0f;
        flyTime = Mathf.Max(0.1f, seconds);
        Now = State.FlyTo;
        StopSalvo();
    }

    public void Orbit(Vector3 arenaCenter)
    {
        center = arenaCenter;
        Vector3 d = transform.position - center;
        angle = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
        nextSalvo = 2.5f;
        nextBurst = 1.2f;
        dirT = Random.Range(8f, 13f);
        dashT = Random.Range(12f, 18f);
        Now = State.Orbit;
    }

    public void Hover() { Now = State.Hover; StopSalvo(); }

    public void StopSalvo()
    {
        if (salvo != null) StopCoroutine(salvo);
        if (burst != null) StopCoroutine(burst);
        salvo = burst = null;
    }

    public void Hit()
    {
        Hits++;
        Smoke(10f + Hits * 14f);
    }

    // Дым из вертолёта (частиц в секунду; 0 -- не дымит)
    public void Smoke(float rate)
    {
        if (smoke == null) return;
        var em = smoke.emission;
        em.enabled = rate > 0f;
        em.rateOverTime = rate;
    }

    public void SetHits(int n)
    {
        Hits = 0;
        for (int i = 0; i < n; i++) Hit();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        life += dt;
        if (rotor != null) rotor.Rotate(transform.up, rotorSpeed * dt, Space.World);
        if (tailRotor != null) tailRotor.Rotate(transform.right, tailSpeed * dt, Space.World);
        PlayerHealth p = PlayerReach.Player;
        Vector3 player = p != null ? p.transform.root.position : center;
        switch (Now)
        {
            case State.FlyTo:
            {
                flyT += dt;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flyT / flyTime));
                Vector3 before = transform.position;
                transform.position = Vector3.Lerp(flyFrom, flyTo, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 6f;
                Vector3 v = (transform.position - before) / Mathf.Max(dt, 1e-4f);
                Look(transform.position + (v.sqrMagnitude > 1f ? v : transform.forward), dt * 3f, v.magnitude);
                if (flyT >= flyTime) Now = State.Hover;
                break;
            }
            case State.Orbit:
            {
                // то по часовой, то против; иногда -- рывок через крышу (угол быстро на полкруга, радиус проседает)
                dirT -= dt;
                if (dirT <= 0f) { dir = -dir; dirT = Random.Range(8f, 14f); }
                dashT -= dt;
                if (dashT <= 0f && dash <= 0f && !allGuns) { dash = 1f; dashT = Random.Range(14f, 20f); }
                float speedNow = orbitSpeed * (1f + Mathf.Sin(life * 0.5f) * 0.35f) + dash * 60f;
                angle += speedNow * dir * dt;
                if (dash > 0f) dash = Mathf.Max(0f, dash - dt / 3f);
                float r = allGuns ? edgeRadius + Mathf.Sin(life * 0.6f) * 2.5f
                                  : radius + Mathf.Sin(life * 0.37f) * 9f + Mathf.Sin(life * 0.91f) * 3f - Mathf.Sin(dash * Mathf.PI) * 26f;
                float h = height + Mathf.Sin(life * 0.53f) * 5f + Mathf.Sin(life * 1.3f) * 1.5f;
                float a = angle * Mathf.Deg2Rad;
                Vector3 want = center + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                Vector3 before = transform.position;
                transform.position = Vector3.Lerp(transform.position, want, Mathf.Clamp01(dt * 2f));
                Vector3 v = (transform.position - before) / Mathf.Max(dt, 1e-4f);
                Look(player, dt * 2.5f, Vector3.Dot(v, transform.right));
                if (fight != null && fight.Busy) break;
                if (p == null || p.IsDead) break;
                nextSalvo -= dt;
                nextBurst -= dt;
                if (allGuns)                                            // всем сразу: ракеты и пулемёт друг друга не ждут
                {
                    if (nextSalvo <= 0f && salvo == null) salvo = StartCoroutine(Salvo(p));
                    if (nextBurst <= 0f && burst == null) burst = StartCoroutine(Burst(p));
                }
                else if (nextSalvo <= 0f && salvo == null && burst == null) salvo = StartCoroutine(Salvo(p));
                else if (nextBurst <= 0f && burst == null && salvo == null) burst = StartCoroutine(Burst(p));
                break;
            }
            case State.Hover:
                transform.position += Vector3.up * Mathf.Sin(Time.time * 1.4f) * 0.3f * dt;
                Look(player, dt * 2f, 0f);
                break;
        }
    }

    private void Look(Vector3 at, float k, float side)
    {
        Vector3 d = at - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        bank = Mathf.Lerp(bank, Mathf.Clamp(-side * 1.2f, -25f, 25f), Mathf.Clamp01(k));
        Quaternion yaw = Quaternion.Slerp(Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Quaternion.LookRotation(d.normalized), Mathf.Clamp01(k));
        transform.rotation = yaw * Quaternion.Euler(6f, 0f, bank);
    }

    private IEnumerator Salvo(PlayerHealth p)
    {
        SalvoCount++;
        for (int i = 0; i < salvoSize; i++)
        {
            if (p == null || p.IsDead || fight == null || fight.Busy) break;
            Transform from = pylons != null && pylons.Length > 0 ? pylons[i % pylons.Length] : transform;
            if (launch != null) AudioSource.PlayClipAtPoint(launch, from.position, 0.8f);
            fight.Rocket(from.position, p, SalvoCount, i);
            yield return new WaitForSeconds(salvoGap);
        }
        nextSalvo = salvoEvery * Mathf.Lerp(1f, 0.75f, Hits / 3f) * (allGuns ? 0.8f : 1f);
        if (!allGuns) nextBurst = Mathf.Max(nextBurst, 1.2f);
        salvo = null;
    }

    // Очередь из пулемёта: трассеры к игроку с разбросом; луч попал в игрока -- урон
    private IEnumerator Burst(PlayerHealth p)
    {
        int n = burstSize + Hits * 2;
        for (int i = 0; i < n; i++)
        {
            if (p == null || p.IsDead || fight == null || fight.Busy) break;
            Vector3 from = gun != null ? gun.position : transform.position + transform.forward * 7f - transform.up;
            Vector3 aim = p.transform.root.position + Vector3.up * 0.5f + Random.insideUnitSphere * bulletSpread;
            Vector3 dirTo = (aim - from).normalized;
            Rounds++;
            Vector3 end = from + dirTo * 200f;
            if (Physics.Raycast(from, dirTo, out RaycastHit hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
            {
                end = hit.point;
                if (hit.collider.GetComponentInParent<PlayerHealth>() == p) { p.TakeDamage(bulletDamage); RoundsHit++; }
                else TowerFx.Puff(hit.point, fight.smoke);
            }
            TowerFx.Tracer(from, end, tracer);
            if (gunShot != null) { gunVoice.pitch = Random.Range(0.75f, 0.85f); gunVoice.PlayOneShot(gunShot, 0.6f); }
            yield return new WaitForSeconds(1f / roundsPerSecond);
        }
        nextBurst = burstEvery * Random.Range(0.8f, 1.3f);
        burst = null;
    }
}
