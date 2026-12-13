using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Бой с Вендиго на крыше башни (Lvl3_Tower).
//  1. Встреча: игрок подошёл к Вендиго (greetDistance) -- рёв и диалог (Npc_Lvl3_Wendigo, пока заглушка).
//  2. Фаза 1: Вендиго летает над крышей (WendigoBoss): залпы огненных шаров (где упали -- горит огонь, FirePatch),
//     веер льда, огненный дождь, прыжок-удар, прыжок с огненными кольцами (FireRing -- перепрыгивать).
//     Здоровье -- полоса сверху. Кончилось -- он оседает у края. У игрока АК; по крыше разбросаны и снова
//     появляются патроны и сигареты (supplies).
//  3. Ролик: из тумана прилетает боевой вертолёт (AttackHelicopter), Вендиго прыгает в него. Флаг Phase2Flag --
//     умер дальше -- сразу снова вторая фаза.
//  4. Фаза 2: вертолёт носится вокруг крыши, пускает залпы ракет и строчит из пулемёта. Ракета рядом -- над ней [E]
//     (время идёт как шло -- успей нажать): нажал -- запрыгнул, время почти встало (rideSlowmo), как в бою
//     с вертолётом в MGR: Revengeance; камера -- сбоку. На ракете -- кольцо-тайминг: растёт от центра, [E], когда легло
//     на белый круг, -- прыжок на следующую (где слишком далеко -- в воздухе ещё ракеты). Рано, поздно, не нажал,
//     ракета долетела до крыши или края арены -- она взрывается, игрок падает на крышу. На вертолёте -- режим клинка
//     (из глаз): зажать [ЛКМ] и провести мышью -- разрез (сколько успеешь). Надписей нет -- только клавиши.
//  5. Третий удар мечом -- вертолёт дымит; время почти встаёт, справа снизу выпрыгивает йога-лимон (как на уровне со
//     Свинтусом): «Йоу, чувак!» -- и бросает Джавелин прямо в руки (экран особого предмета).
//  6. Фаза 3 (флаг Phase3Flag: умер -- сразу она, Джавелин в руках): дымящий вертолёт кружит по краю арены и бьёт
//     всем сразу -- ракеты и пулемёт. Своё оружие убрано. [ПКМ] -- прицел (CLU: зелёная картинка, кнопки режимов),
//     держи вертолёт в рамке lockTime секунд -- загорается «ОГОНЬ», [ЛКМ] -- пуск: ракета свечой вверх и пике на
//     вертолёт. Три попадания; третье -- ролик, камера летит за ракетой. Вертолёт взрывается, Вендиго вылетает и
//     взрывается тоже, а Тето-груша из его лап прыгает в центр арены и превращается в принцессу Тето (TetoPrincess) --
//     с ней можно поговорить. Победа: флаг TowerRoof.BossDownFlag.
public class WendigoFight : MonoBehaviour
{
    public enum Phase { Waiting, Greet, Fight1, Down, HeliArrive, Fight2, Ride, Lemon, Fight3, Missile, Victory, Done }

    public const string Phase2Flag = "lvl3_boss_phase2";
    public const string Phase3Flag = "lvl3_boss_phase3";

    [Header("Сцена")]
    public WendigoBoss boss;
    public AttackHelicopter heli;
    public TetoPrincess princess;                // в клетке на краю крыши; победа -- свободна
    public Dialogue greeting;
    public float greetDistance = 24f;
    public float roofRadius = 38f;

    [Header("Снаряды")]
    public Material fireCore, fireTrail, smoke, ice, warn;
    public Material fireSkin;                    // огненный шар: лава (fireball.png, едет по шару)
    public Material fireSheet;                   // языки пламени по кадрам (fire_sheet.png 4x4)
    public Material fireWall;                    // стена огня для колец (fire_wall.png)
    public GameObject rocketModel;               // ракета (меш, носом к +Z)
    public float fireballDamage = 18f, iceDamage = 9f, meteorDamage = 16f, rocketDamage = 14f;
    public float rocketSpeed = 16f;
    public float fireDps = 12f, fireLife = 4f, fireRadius = 1.8f;
    public float ringDamage = 22f, ringSpeed = 10f;
    public AudioClip fireHit, iceHit, rocketHit;

    [Header("Прыжки по ракетам")]
    public float boardNear = 2.2f, boardFar = 13f;
    public float ringTime = 1.4f;                // кольцо-тайминг на ракете: секунд (реальных) до края
    public float ringTarget = 0.72f, ringTolerance = 0.1f;      // белый круг-цель и допуск (доли радиуса)
    public float firstRingDelay = 1f, nextRingDelay = 0.25f;    // запрыгнул -- пауза, потом дрожит клавиша [E] (keyShake), потом кольца
    public float keyShake = 0.6f;
    public float arenaRadius = 44f;              // ракета дальше от центра (или у пола) -- взрывается
    public const float SideDistance = 6.5f;       // камера сбоку на ракетах -- в стольких метрах
    public float maxGap = 10f;                   // между «ступеньками» не дальше
    public float rideSlowmo = 0.06f;             // бег по ракетам: время почти стоит, ракеты ползут
    public float bladeTime = 3.5f;               // режим клинка: секунд (реальных) на разрезы
    public int bladeCuts = 5;
    public const float RocketLength = 3f;
    public float fallDamage = 10f;
    public AudioClip timeStop, swordHit, whoosh;

    [Header("Патроны и сигареты на крыше")]
    public GameObject ammoPickup, cigPickup;
    public int ammoAlive = 4, cigsAlive = 2;
    public float supplyEvery = 11f;
    public Vector3 supplyAvoid = new Vector3(-35.4f, 0f, 0f);    // турель -- не сыпать рядом (от центра)

    [Header("Финал")]
    public Texture lemonPicture;
    public Material lemonMaterial;
    public string lemonLine = "Йоу, чувак! Держи джавелин!";
    public GameObject javelinModel;              // целиком (Launcher + Missile, трубой к +Z)
    public string javelinTitle = "Джавелин";
    [TextArea] public string javelinDescription = "Подарок от лимона. Наведи на вертолёт -- ракета сама найдёт цель.";
    public Vector3 javelinHold = new Vector3(0.3f, -0.24f, 0.62f), javelinAim = new Vector3(0.22f, -0.2f, 0.56f), javelinEuler = new Vector3(3f, -8f, 2f);
    public float lockTime = 1.8f;                // фаза 3: столько держать вертолёт в рамке прицела, пока не загорится «ОГОНЬ»
    public float lockAngle = 6f;                 // рамка захвата -- столько градусов от центра прицела
    public float cluZoom = 0.4f;                 // в прицеле поле зрения -- такая доля обычного
    public float reloadTime = 2.2f;
    public AudioClip javelinLaunch;
    public Material explosionMaterial;
    public bool autoPlay;                        // для проверки: жмёт сам

    public static WendigoFight Current { get; private set; }
    public Phase Now { get; private set; } = Phase.Waiting;
    public bool Busy => Now != Phase.Fight1 && Now != Phase.Fight2 && Now != Phase.Fight3;
    public Vector3 ArenaCenter => transform.position;
    public WendigoFightUi Ui { get; private set; }
    public int Hops { get; private set; }        // сколько прыжков по ракетам за всё время
    public int Falls { get; private set; }
    public float LockProgress { get; private set; }
    public int JavelinHits { get; private set; }  // фаза 3: попаданий Джавелином
    public int JavelinFired { get; private set; }
    public Transform Missile { get; private set; }
    public Camera Cine { get; private set; }
    public float FeetAboveFloor { get; private set; }            // ноги игрока над полом (кольца, огонь -- перепрыгнуть)
    public int SuppliesSpawned { get; private set; }
    public int RingHits { get; private set; }    // кольцо-тайминг: попал в круг
    public int RingMisses { get; private set; }  // рано / поздно / не нажал -- ракета взорвалась
    public TimingRing.Result LastRing { get; private set; }
    public int Cuts { get; private set; }        // разрезов в режиме клинка за всё время
    public bool Won => Now == Phase.Done && won;
    public bool Shortcut { get; private set; }   // бой закончен «коротким путём»

    // ↑ ↑ ↓ ↓ ← → ← → B A: набрано целиком -- Вендиго сразу повержен (Finish), когда идёт сам бой
    static readonly KeyCode[] Sequence =
    {
        KeyCode.UpArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.DownArrow,
        KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.B, KeyCode.A,
    };
    static readonly KeyCode[] SequenceKeys = { KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.B, KeyCode.A };
    private int sequenceAt;
    private bool finishPending;

    private PlayerHealth player;
    private Transform root;
    private Rigidbody rb;
    private KnightMovement movement;
    private CameraPOV pov;
    private float phaseT, rootLift = 0.86f, standOffset = 1.5f, nextSupply, fov0 = 60f;
    private List<BossProjectile> path;
    private Vector3 side = Vector3.right;
    private KnightAnimator knight;
    private bool won, dialogueSeen;
    private Transform lemon;
    private GameObject held;
    private WeaponSwitcher switcher;
    private string weaponBefore;
    private bool weaponsTaken;
    private AudioSource sfx;
    private Coroutine running;
    private static readonly RaycastHit[] FloorHits = new RaycastHit[8];
    private readonly List<GameObject> ammo = new List<GameObject>(), cigs = new List<GameObject>();

    void Start()
    {
        Current = this;
        RoofWreck.Reset();
        BossExplosion.Sheet = explosionMaterial;
        Ui = WendigoFightUi.Create();
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.ignoreListenerPause = true;
        if (boss != null)
        {
            boss.fight = this;
            boss.Defeated += OnBossDown;
        }
        if (heli != null)
        {
            heli.fight = this;
            heli.gameObject.SetActive(false);
        }
        if (GameFlags.Has(TowerRoof.BossDownFlag))
        {
            if (boss != null) boss.gameObject.SetActive(false);
            Now = Phase.Done;
        }
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (player != null) player.Died -= OnPlayerDied;
        Time.timeScale = 1f;
        CameraPOV.FreeLook = false;
        PlayerStatusEffects.AimFovScale = 1f;
        if (weaponsTaken) PlayerInputLock.WeaponsBlocked = false;
        if (Ui != null) Destroy(Ui.gameObject);
    }

    private void SetPhase(Phase p)
    {
        Now = p;
        phaseT = 0f;
        // музыка по стадиям: до разговора -- только ветер; разговор и фаза 1 -- «1 стадия», вертолёт -- «2 стадия»,
        // Джавелин -- «3 стадия»; после победы музыка затихает и снова ветер
        int stage = p == Phase.Done ? 0 : p >= Phase.Lemon ? 3 : p >= Phase.HeliArrive ? 2 : p >= Phase.Greet ? 1 : -1;
        if (stage == 0 || stage > MusicStage) Music(stage);
    }

    public int MusicStage { get; private set; } = -1;
    public static readonly string[] StageMusic = { null, "lvl3_boss_stage1", "lvl3_boss_stage2", "lvl3_boss_stage3" };
    static readonly float[] StageVolume = { 0f, 0.45f, 0.45f, 0.3f };            // «3 стадия» громче остальных (RMS 0.41 против 0.27)

    private void Music(int stage)
    {
        MusicStage = stage;
        LevelMusic.Switch(StageMusic[stage], StageVolume[stage]);
        LevelMusic.Ambient(stage == 0);
    }

    void Update()
    {
        float udt = Time.unscaledDeltaTime;
        phaseT += udt;
        if (player == null && PlayerReach.Player != null) Grab(PlayerReach.Player);
        if (player == null || Now == Phase.Done) return;
        if (player.IsDead) return;
        ReadSequence();
        if (finishPending && !won && !DialogueBox.IsOpen && (Now == Phase.Fight1 || Now == Phase.Fight2 || Now == Phase.Fight3))
        {
            finishPending = false;
            Finish();
            return;
        }
        Feet();
        if (Now == Phase.Fight1 || Now == Phase.Fight2 || Now == Phase.Fight3) Supplies(Time.deltaTime);

        switch (Now)
        {
            case Phase.Waiting:
                if (phaseT < 0.5f) break;
                if (GameFlags.Has(Phase3Flag)) { running = StartCoroutine(Resume3()); break; }
                if (GameFlags.Has(Phase2Flag)) { running = StartCoroutine(Resume2()); break; }
                if (boss != null && Flat(root.position - boss.transform.position) < greetDistance) Greet();
                break;
            case Phase.Greet:
                if (dialogueSeen && !DialogueBox.IsOpen) BeginFight1();
                if (DialogueBox.IsOpen) dialogueSeen = true;
                if (greeting == null || phaseT > 30f) BeginFight1();
                break;
            case Phase.Fight1:
                Ui.SetBoss(boss.Fraction);
                break;
            case Phase.Fight2:
                Boarding(udt);
                break;
        }
    }

    private void ReadSequence()
    {
        if (PauseMenu.IsPaused) return;
        foreach (KeyCode k in SequenceKeys)
        {
            if (!Input.GetKeyDown(k)) continue;
            sequenceAt = SequenceStep(sequenceAt, k);
            if (sequenceAt >= Sequence.Length)
            {
                sequenceAt = 0;
                finishPending = true;
            }
            break;
        }
    }

    // Следующее состояние набора: верная клавиша -- шаг вперёд; неверная -- самое длинное начало кода, которым
    // заканчивается набранное (↑ ↑ ↑ ↓ ... тоже засчитывается: последние ↑ ↑ -- начало)
    public static int SequenceStep(int at, KeyCode k)
    {
        if (at < Sequence.Length && k == Sequence[at]) return at + 1;
        for (int j = Mathf.Min(at, Sequence.Length - 1); j > 0; j--)
        {
            if (Sequence[j] != k) continue;
            bool same = true;
            for (int i = 0; i < j && same; i++) same = Sequence[at - j + i] == Sequence[i];
            if (same) return j + 1;
        }
        return k == Sequence[0] ? 1 : 0;
    }

    public static int SequenceLength => Sequence.Length;

    // Сразу к победе: всё, что шло, остановлено; вертолёт (если прилетел) взрывается, Вендиго вылетает и взрывается,
    // груша -- в Тето (Boom), как после третьего попадания Джавелином
    public void Finish()
    {
        if (won || Now == Phase.Done) return;
        Shortcut = true;
        StopAllCoroutines();
        running = null;
        Time.timeScale = 1f;
        BossProjectile.ClearAll(false);
        FireRing.ClearAll();
        FirePatch.ClearAll();
        if (lemon != null) lemon.gameObject.SetActive(false);
        Ui.Say(false);
        Ui.Bar(false);
        CameraPOV.FreeLook = false;
        Vector3 at = ArenaCenter + Vector3.up * 12f;
        if (heli != null)
        {
            heli.StopSalvo();
            if (heli.gameObject.activeInHierarchy) at = heli.transform.position;
        }
        if (boss != null)
        {
            boss.StopAllCoroutines();
            boss.enabled = false;
            if (heli == null || !heli.gameObject.activeInHierarchy) at = boss.Center;
        }
        Now = Phase.Victory;                                   // без SetPhase: музыка стадии не меняется до победы
        phaseT = 0f;
        Lock(true);
        Cine = MakeCam();
        StartCoroutine(Boom(at));
    }

    private void Grab(PlayerHealth p)
    {
        player = p;
        root = p.transform.root;
        rb = root.GetComponent<Rigidbody>();
        movement = root.GetComponent<KnightMovement>();
        pov = FindFirstObjectByType<CameraPOV>();
        player.Died += OnPlayerDied;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    // Высота ног над полом: луч вниз до пола (мимо самого игрока) минус высота, на которой корень игрока стоя
    // (standOffset -- наименьшая замеренная стоя: кадр «ещё стоит» сразу после прыжка её не завысит)
    private void Feet()
    {
        float above = 50f;
        int n = Physics.RaycastNonAlloc(root.position + Vector3.up * 0.5f, Vector3.down, FloorHits, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!FloorHits[i].collider.transform.IsChildOf(root)) above = Mathf.Min(above, FloorHits[i].distance - 0.5f);
        bool grounded = movement != null && movement.enabled && movement.IsGrounded();
        if (grounded && above < 3f) standOffset = Mathf.Min(standOffset, above);
        FeetAboveFloor = Mathf.Max(0f, above - standOffset);
    }

    // ---------------------------------------------------------------- патроны и сигареты

    private void Supplies(float dt)
    {
        nextSupply -= dt;
        if (nextSupply > 0f) return;
        nextSupply = supplyEvery * Random.Range(0.85f, 1.15f);
        ammo.RemoveAll(g => g == null);
        cigs.RemoveAll(g => g == null);
        if (ammo.Count < ammoAlive) Drop(ammoPickup, ammo);
        if (cigs.Count < cigsAlive) Drop(cigPickup, cigs);
    }

    // Сразу на начало боя -- по полному набору
    private void StockUp()
    {
        ammo.RemoveAll(g => g == null);
        cigs.RemoveAll(g => g == null);
        while (ammo.Count < ammoAlive && Drop(ammoPickup, ammo)) { }
        while (cigs.Count < cigsAlive && Drop(cigPickup, cigs)) { }
        nextSupply = supplyEvery;
    }

    private bool Drop(GameObject prefab, List<GameObject> into)
    {
        if (prefab == null) return false;
        Vector3 at = ArenaCenter;
        for (int i = 0; i < 12; i++)
        {
            float a = Random.value * Mathf.PI * 2f, d = Mathf.Lerp(8f, roofRadius - 6f, Mathf.Sqrt(Random.value));
            Vector3 off = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            if ((off - supplyAvoid).sqrMagnitude < 36f) continue;
            if (princess != null && Flat(ArenaCenter + off - princess.transform.position) < 5f) continue;
            if (into.Exists(g => g != null && Flat(g.transform.position - ArenaCenter - off) < 5f)) continue;
            at = ArenaCenter + off;
            break;
        }
        // на пол: луч сверху (крыша неровная -- круги, плиты)
        if (Physics.Raycast(at + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            at = hit.point;
        GameObject go = Instantiate(prefab, at + Vector3.up * 0.15f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        go.name = prefab.name;
        into.Add(go);
        SuppliesSpawned++;
        BossExplosion.Spawn(at + Vector3.up * 0.3f, 1.2f, false);          // «пуф» -- заметно, где появилось
        return true;
    }

    // ---------------------------------------------------------------- встреча и фаза 1

    private void Greet()
    {
        SetPhase(Phase.Greet);
        boss.Roar();
        if (greeting != null) DialogueBox.Get().Open(greeting, null);
    }

    private void BeginFight1()
    {
        SetPhase(Phase.Fight1);
        boss.ResetHealth();
        boss.TakeOff();
        Ui.Bar(true, "ВЕНДИГО");
        Ui.Banner("ВЕНДИГО", new Color(1f, 0.35f, 0.2f), 2.6f);
        StockUp();
    }

    private void OnBossDown()
    {
        if (Now != Phase.Fight1) return;
        SetPhase(Phase.Down);
        BossProjectile.ClearAll(false);
        FireRing.ClearAll();
        FirePatch.ClearAll();
        running = StartCoroutine(HeliArrives());
    }

    // ---------------------------------------------------------------- снаряды (зовёт WendigoBoss / вертолёт)

    // Огненный шар: лава-шар (крутится), вокруг -- языки пламени по кадрам и ореол, сзади -- хвост.
    // side -- на сколько градусов вбок пустить (залп веером, дальше доворачивает на игрока)
    public void Fireball(Vector3 from, PlayerHealth p, float side = 0f)
    {
        GameObject go = FireBall("Fireball", from, 1.3f);
        var light = go.AddComponent<Light>();
        light.color = new Color(1f, 0.5f, 0.15f);
        light.range = 9f;
        light.intensity = 4f;
        light.shadows = LightShadows.None;
        TowerFx.Trail(go.transform, fireTrail, new Color(1f, 0.6f, 0.15f, 1f), new Color(1f, 0.25f, 0.05f, 1f), 1.8f, 9f, 0.5f);
        Halo(go.transform, 3.2f);
        var b = go.AddComponent<BossProjectile>();
        b.kind = BossProjectile.Kind.Fireball;
        b.velocity = Quaternion.AngleAxis(side, Vector3.up) * (Chest(p) - from).normalized * 15f;
        b.homing = 30f;
        b.leavesFire = true;
        b.damage = fireballDamage;
        b.radius = 3.2f;
        b.blastSize = 4.5f;
        b.hitRadius = 0.55f;
        b.owner = boss != null ? boss.transform : null;
        b.hitSound = fireHit;
    }

    public void IceFan(Vector3 from, PlayerHealth p, int count, float spread)
    {
        Vector3 dir = (Chest(p) - from).normalized;
        for (int i = 0; i < count; i++)
        {
            float a = count > 1 ? Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1)) : 0f;
            Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * dir;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "IceShard";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from;
            go.transform.rotation = Quaternion.LookRotation(d);
            go.transform.localScale = new Vector3(0.28f, 0.28f, 1.5f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = ice;
            r.shadowCastingMode = ShadowCastingMode.Off;
            TowerFx.Trail(go.transform, fireTrail, new Color(0.6f, 0.9f, 1f, 0.8f), new Color(0.3f, 0.6f, 1f, 0.6f), 0.5f, 5f, 0.3f);
            var b = go.AddComponent<BossProjectile>();
            b.kind = BossProjectile.Kind.Ice;
            b.velocity = d * 27f;
            b.damage = iceDamage;
            b.radius = 1.6f;
            b.hitRadius = 0.3f;
            b.owner = boss != null ? boss.transform : null;
            b.burstMaterial = ice;
            b.hitSound = iceHit;
        }
    }

    // Огненный дождь: круги вокруг игрока, через миг с неба падают метеоры
    public IEnumerator FireRain(PlayerHealth p, int count)
    {
        Vector3 c = p.transform.root.position;
        c.y = ArenaCenter.y;
        var spots = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            Vector2 r = i == 0 ? Vector2.zero : Random.insideUnitCircle * 9f;
            Vector3 s = c + new Vector3(r.x, 0f, r.y);
            Vector3 fromC = s - ArenaCenter;
            if (Flat(fromC) > roofRadius - 2f) s = ArenaCenter + fromC.normalized * (roofRadius - 2f);
            spots.Add(s);
        }
        foreach (Vector3 s in spots)
        {
            GameObject ring = WarnRing(s, 2.6f);
            GameObject go = FireBall("Meteor", s + Vector3.up * 30f + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f)), 1.4f);
            TowerFx.Trail(go.transform, fireTrail, new Color(1f, 0.6f, 0.15f, 1f), new Color(1f, 0.2f, 0.05f, 1f), 2f, 6f, 0.5f);
            Halo(go.transform, 3.5f);
            var b = go.AddComponent<BossProjectile>();
            b.kind = BossProjectile.Kind.Meteor;
            b.velocity = (s - go.transform.position).normalized * 24f;
            b.damage = meteorDamage;
            b.radius = 2.8f;
            b.blastSize = 4.2f;
            b.hitRadius = 0.6f;
            b.owner = boss != null ? boss.transform : null;
            b.marker = ring;
            b.hitSound = fireHit;
            b.leavesFire = true;
            b.Held = true;                                    // повисит, пока круг мигает
            StartCoroutine(Release(b, 0.9f));
            yield return new WaitForSeconds(0.18f);
        }
    }

    private IEnumerator Release(BossProjectile b, float after)
    {
        yield return new WaitForSeconds(after);
        if (b != null && Now != Phase.Ride) b.Held = false;
    }

    public GameObject WarnRing(Vector3 at, float radius) => TowerFx.Ring(at, radius, warn);

    // Огонь на полу там, где упал огненный шар / метеор (жжёт fireLife секунд). Взорвался в воздухе -- огонь на полу под ним;
    // за краем крыши -- не горит
    public void LeaveFire(Vector3 at)
    {
        if (fireSheet == null || Busy) return;
        if (Flat(at - ArenaCenter) > roofRadius) return;
        int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.5f, Vector3.down, FloorHits, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 floor = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Transform t = FloorHits[i].collider.transform;
            if ((root != null && t.IsChildOf(root)) || (boss != null && t.IsChildOf(boss.transform))) continue;   // по игроку / боссу -- не пол
            if (FloorHits[i].distance < best) { best = FloorHits[i].distance; floor = FloorHits[i].point; }
        }
        if (best == float.MaxValue) return;
        if (FirePatch.Live.Count >= 16 && FirePatch.Live[0] != null) Destroy(FirePatch.Live[0].gameObject);
        FirePatch.Spawn(floor + Vector3.up * 0.03f, fireSheet, fireRadius, fireDps, fireLife);
    }

    // Огненные кольца от места удара (Вендиго обрушился на крышу) -- одно за другим
    public void FireRings(Vector3 at, int count, float gap) => StartCoroutine(Rings(at, count, gap));

    private IEnumerator Rings(Vector3 at, int count, float gap)
    {
        for (int i = 0; i < count && Now == Phase.Fight1; i++)
        {
            FireRing.Spawn(at, fireWall, ringSpeed * (1f + i * 0.08f), roofRadius + 2f, ringDamage);
            RoofWreck.ShakeAt(at, i == 0 ? 0.4f : 0.15f, 60f);                   // каждое кольцо -- удар по крыше
            yield return new WaitForSeconds(gap);
        }
    }
    // Прыжок-удар Вендиго по полу
    public void Slam(Vector3 at, float radius, float damage)
    {
        BossExplosion.Spawn(at + Vector3.up * 0.5f, radius * 1.4f, true);
        if (player != null && !player.IsDead && Flat(root.position - at) < radius) player.TakeDamage(damage);
        RoofWreck.ShakeAt(at, 0.6f, 60f);
    }

    public void Rocket(Vector3 from, PlayerHealth p, int salvo, int index)
    {
        Vector3 aim = Chest(p) + Random.insideUnitSphere * 1.2f;
        BossProjectile b = MakeRocket(from, (aim - from).normalized);
        b.velocity = (aim - from).normalized * rocketSpeed;
        b.Salvo = salvo;
        b.life = 9f;
    }

    private BossProjectile MakeRocket(Vector3 at, Vector3 dir)
    {
        GameObject go = rocketModel != null ? Instantiate(rocketModel, at, Quaternion.LookRotation(dir)) : Ball("Rocket", at, 0.5f, fireCore);
        go.name = "HeliRocket";
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        go.transform.rotation = Quaternion.LookRotation(dir);
        Exhaust(go.transform);
        TowerFx.Trail(go.transform, smoke, new Color(0.75f, 0.73f, 0.72f, 0.7f), new Color(0.45f, 0.43f, 0.43f, 0.5f), 1.1f, 4f, 1.4f, 0.1f);
        var b = go.AddComponent<BossProjectile>();
        b.kind = BossProjectile.Kind.Rocket;
        b.velocity = dir * rocketSpeed;
        b.damage = rocketDamage;
        b.radius = 3.4f;
        b.blastSize = 4f;
        b.hitRadius = 0.45f;
        b.owner = heli != null ? heli.transform : null;
        b.hitSound = rocketHit;
        return b;
    }

    // Огонь из сопла: яркое ядро-капля по оси, два скрещённых языка пламени назад и ореол; всё мерцает (FlameFlicker)
    private void Exhaust(Transform rocket)
    {
        Transform nozzle = rocket.Find("Nozzle");
        var fx = new GameObject("Flame").transform;
        fx.SetParent(nozzle != null ? nozzle : rocket, false);
        if (nozzle == null) fx.localPosition = new Vector3(0f, 0f, -RocketLength * 0.5f);
        fx.localRotation = Quaternion.identity;
        GameObject core = Ball("Core", Vector3.zero, 1f, fireSkin != null ? fireSkin : fireCore);
        core.transform.SetParent(fx, false);
        core.transform.localPosition = new Vector3(0f, 0f, -0.25f);
        core.transform.localScale = new Vector3(0.22f, 0.22f, 0.6f);
        var flicker = fx.gameObject.AddComponent<FlameFlicker>();
        if (fireTrail != null)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(1.5f, 0.75f, 0.25f, 1f));
            var plume = new GameObject("Plume").transform;
            plume.SetParent(fx, false);
            plume.localPosition = new Vector3(0f, 0f, -1f);
            for (int i = 0; i < 2; i++)
            {
                GameObject q = BossFx.QuadObject("Tongue", fireTrail);
                q.transform.SetParent(plume, false);
                q.transform.localRotation = Quaternion.Euler(i * 90f, 90f, 0f);           // длина -- вдоль оси ракеты
                q.transform.localScale = new Vector3(2.1f, 0.7f, 1f);
                q.GetComponent<Renderer>().SetPropertyBlock(block);
            }
            flicker.plume = plume;
            Halo(fx, 1.1f);
        }
    }

    // Шар с лавой: текстура крутится вместе с шаром (Spin), вокруг -- языки пламени по кадрам (Flipbook)
    private GameObject FireBall(string name, Vector3 at, float size)
    {
        GameObject go = Ball(name, at, size, fireSkin != null ? fireSkin : fireCore);
        var spin = new GameObject("Skin").transform;               // крутим не сам снаряд (он смотрит по ходу), а меш
        spin.SetParent(go.transform, false);
        go.GetComponent<MeshRenderer>().enabled = false;
        var skin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(skin.GetComponent<Collider>());
        skin.transform.SetParent(spin, false);
        var sr = skin.GetComponent<MeshRenderer>();
        sr.sharedMaterial = fireSkin != null ? fireSkin : fireCore;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        skin.AddComponent<Spin>().speed = new Vector3(190f, 260f, 70f);
        if (fireSheet != null)
        {
            GameObject f = BossFx.QuadObject("Flames", fireSheet);
            f.transform.SetParent(go.transform, false);
            f.transform.localScale = new Vector3(2.1f, 2.4f, 1f);
            f.AddComponent<Flipbook>();
        }
        return go;
    }

    private GameObject Ball(string name, Vector3 at, float size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.position = at;
        go.transform.localScale = Vector3.one * size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    // Светящийся ореол вокруг огня (аддитивная сфера побольше)
    private void Halo(Transform parent, float size)
    {
        if (fireTrail == null) return;
        GameObject h = BossFx.QuadObject("Halo", fireTrail);
        h.AddComponent<FaceCamera>();
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", new Color(1f, 0.45f, 0.1f, 0.9f));
        h.GetComponent<Renderer>().SetPropertyBlock(block);
        h.transform.SetParent(parent, false);
        h.transform.localScale = Vector3.one * size / Mathf.Max(0.01f, parent.localScale.x);
    }

    private Vector3 Chest(PlayerHealth p) => p.transform.root.position + Vector3.up * 0.6f;

    // ---------------------------------------------------------------- ролик: прилёт вертолёта

    private IEnumerator HeliArrives()
    {
        Lock(true);
        Ui.Bar(false);
        Vector3 away = boss.transform.position - ArenaCenter;
        away.y = 0f;
        away = away.sqrMagnitude > 1f ? away.normalized : Vector3.right;
        Vector3 sink = ArenaCenter + away * (roofRadius - 9f);
        boss.SinkTo(sink);
        Vector3 hoverAt = sink + Vector3.up * 11f + away * 6f;
        heli.Show(ArenaCenter + away * 260f + Vector3.up * 50f, hoverAt);
        heli.FlyTo(hoverAt, 4.5f);
        Cine = MakeCam();
        Vector3 camAt = root.position + Vector3.up * 2.2f - away * 4f + Vector3.Cross(Vector3.up, away) * 3f;
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            Vector3 look = Vector3.Lerp(boss.Center, heli.transform.position, Mathf.Clamp01((t - 1.2f) / 2f));
            Aim(Cine, camAt, look, 4f);
            yield return null;
        }
        // Вендиго прыгает в вертолёт
        boss.Carry();
        boss.Roar();
        Vector3 from = boss.transform.position;
        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            float k = t / 1.1f;
            Vector3 to = heli.seat != null ? heli.seat.position : heli.transform.position;
            boss.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 6f;
            boss.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((k - 0.6f) / 0.4f));
            Aim(Cine, camAt, boss.Center, 5f);
            yield return null;
        }
        boss.gameObject.SetActive(false);
        heli.FlyTo(ArenaCenter + away * heli.radius + Vector3.up * heli.height, 2.5f);
        for (float t = 0f; t < 2.5f; t += Time.deltaTime)
        {
            Aim(Cine, camAt, heli.transform.position, 4f);
            yield return null;
        }
        KillCam();
        Lock(false);
        GameFlags.Set(Phase2Flag);
        BeginFight2(true);
    }

    private IEnumerator Resume2()
    {
        SetPhase(Phase.HeliArrive);
        if (boss != null) { boss.SkipToCarried(); boss.gameObject.SetActive(false); }
        Vector3 d = root.position - ArenaCenter;
        d.y = 0f;
        d = d.sqrMagnitude > 1f ? -d.normalized : Vector3.right;
        heli.Show(ArenaCenter + d * heli.radius + Vector3.up * heli.height, root.position);
        yield return new WaitForSeconds(1f);
        BeginFight2(true);
    }

    private void BeginFight2(bool banner)
    {
        SetPhase(Phase.Fight2);
        heli.Orbit(ArenaCenter);
        Ui.Bar(true, "ВЕНДИГО НА ВЕРТОЛЁТЕ");
        Ui.SetBoss(1f - heli.Hits / 3f);
        if (banner) StockUp();
    }

    // ---------------------------------------------------------------- фаза 2: посадка на ракету

    private BossProjectile Boardable()
    {
        BossProjectile best = null;
        float bestD = float.MaxValue;
        Vector3 chest = Chest(player);
        foreach (BossProjectile b in BossProjectile.Live)
        {
            if (b == null || b.Exploded || b.Held || b.kind != BossProjectile.Kind.Rocket) continue;
            Vector3 to = chest - b.transform.position;
            float d = to.magnitude;
            if (d < boardNear || d > boardFar) continue;
            if (Vector3.Dot(b.velocity.normalized, to / d) < 0.3f) continue;          // уже пролетела мимо
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    private void Boarding(float udt)
    {
        BossProjectile b = Boardable();
        Camera c = FurryEnemy.ViewCamera();
        if (b != null && c != null)
        {
            Vector3 sp = c.WorldToScreenPoint(b.transform.position);
            Ui.Prompt(sp.z > 0f, "[E]", sp, -1f);
            if (Pressed(KeyCode.E)) { Ui.Prompt(false); running = StartCoroutine(Ride(b)); }
        }
        else Ui.Prompt(false);
    }

    private bool Pressed(KeyCode k) => autoPlay || Input.GetKeyDown(KeyBindings.Map(k));

    // Посадка на ракету и прыжки (как бой с вертолётом в MGR: Revengeance): время почти встаёт (rideSlowmo), ракеты залпа
    // ползут дальше, камера -- сбоку. На каждой ракете -- кольцо-тайминг (TimingRing): от центра растёт кольцо, [E], когда
    // оно легло на белый круг, -- прыжок на следующую. Рано, поздно, не нажал или ракета долетела до крыши / края арены --
    // ракета взрывается вместе с игроком, он падает на крышу. Последний прыжок -- на вертолёт: режим клинка (из глаз).
    private IEnumerator Ride(BossProjectile first)
    {
        SetPhase(Phase.Ride);
        heli.StopSalvo();
        Ui.Prompt(false);
        Time.timeScale = rideSlowmo;
        if (timeStop != null) sfx.PlayOneShot(timeStop, 0.5f);
        Ui.Rush(1f);
        Freeze(true);
        Camera eye = FurryEnemy.ViewCamera();
        fov0 = eye != null ? eye.fieldOfView : 60f;
        HideHands(eye, true);
        ShowBody(true);
        Cine = MakeCam();

        // ступеньки: ракеты этого залпа ближе к вертолёту, где далеко -- ещё ракеты
        Vector3 deck = Deck();
        var rockets = new List<BossProjectile>();
        foreach (BossProjectile b in BossProjectile.Live)
            if (b != null && b != first && !b.Exploded && b.kind == BossProjectile.Kind.Rocket && b.Salvo == first.Salvo &&
                Vector3.Distance(b.transform.position, deck) < Vector3.Distance(first.transform.position, deck) - 1f)
                rockets.Add(b);
        rockets.Sort((a, c) => Vector3.Distance(a.transform.position, deck).CompareTo(Vector3.Distance(c.transform.position, deck)));
        rockets.Reverse();
        path = new List<BossProjectile> { first };
        foreach (BossProjectile r in rockets)
        {
            AddGaps(path, r.transform.position);
            path.Add(r);
        }
        AddGaps(path, deck);
        foreach (BossProjectile r in path) r.Held = true;          // летят дальше -- но двигает их Drift, медленно
        rootLift = 0.86f;

        // камера -- сбоку от линии «ракета -> вертолёт», со стороны крыши
        Vector3 run = deck - first.transform.position;
        run.y = 0f;
        side = Vector3.Cross(Vector3.up, run.sqrMagnitude > 0.01f ? run.normalized : Vector3.forward);
        Vector3 mid = first.transform.position;
        if ((mid + side * 10f - ArenaCenter).sqrMagnitude > (mid - side * 10f - ArenaCenter).sqrMagnitude) side = -side;
        Cine.transform.position = mid + side * SideDistance + Vector3.up * 1.5f;
        Cine.transform.rotation = Quaternion.LookRotation(mid - Cine.transform.position);

        yield return Leap(root.position, () => RocketTop(first));
        for (int i = 0; i < path.Count; i++)
        {
            BossProjectile on = path[i];
            bool last = i == path.Count - 1;
            BossProjectile nextRocket = last ? null : path[i + 1];
            System.Func<Vector3> next = () => last || nextRocket == null ? Deck() + Vector3.up * (0.6f + rootLift) : RocketTop(nextRocket);
            TimingRing.Result res = TimingRing.Result.None;
            yield return Timing(on, next, i == 0 ? firstRingDelay : nextRingDelay, r => res = r);
            LastRing = res;
            if (res != TimingRing.Result.Hit)
            {
                RingMisses++;
                yield return Blowup(on);
                yield break;
            }
            RingHits++;
            yield return Leap(root.position, next);
            Hops++;
        }

        // на вертолёте: режим клинка -- камера сбоку, в кадре рыцарь на вертолёте
        int cuts = 0;
        yield return Blade(n => cuts = n);
        if (cuts == 0) { yield return Fall(true); yield break; }
        heli.Hit();
        Ui.SetBoss(1f - heli.Hits / 3f);
        Time.timeScale = 1f;                                       // время пошло: искры, дым
        Ui.Rush(0f);
        Ui.Flash(Color.white, 0.5f);
        CameraBob.Shake(0.6f);
        for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime) yield return null;
        bool done = false;
        ScreenFade.Run(() =>
        {
            BossProjectile.ClearAll(false);
            Time.timeScale = 1f;
            Land();
            done = true;
        }, 0.35f, 0.2f, 0.5f);
        while (!done) yield return null;
        if (heli.Hits >= 3) running = StartCoroutine(Phase3Intro());
        else BeginFight2(false);
    }

    private void AddGaps(List<BossProjectile> path, Vector3 to)
    {
        Vector3 from = path[path.Count - 1].transform.position;
        float d = Vector3.Distance(from, to);
        int extra = Mathf.CeilToInt(d / maxGap) - 1;
        for (int k = 1; k <= extra; k++)
        {
            Vector3 p = Vector3.Lerp(from, to, k / (float)(extra + 1)) + Vector3.up * Mathf.Sin(k * 1.7f) * 1.5f
                        + Vector3.Cross(Vector3.up, to - from).normalized * Mathf.Sin(k * 2.3f) * 2f;
            BossProjectile r = MakeRocket(p, (from - to).normalized);
            r.Salvo = path[0].Salvo;
            r.Held = true;
            path.Add(r);
        }
    }

    private Vector3 Deck() => heli.deck != null ? heli.deck.position : heli.transform.position + Vector3.up * 2f;

    // Где стоит игрок на ракете (середина спины) -- с ростом
    private Vector3 RocketTop(BossProjectile r) => r.transform.position + Vector3.up * (0.3f + rootLift);

    // Ракета долетела до крыши или улетела за край арены -- дальше на ней нельзя
    public bool OutOfArena(Vector3 p)
    {
        Vector3 d = p - ArenaCenter;
        return p.y < ArenaCenter.y + 0.5f || new Vector2(d.x, d.z).magnitude > arenaRadius;
    }

    // Ракеты пути летят дальше в замедленном времени (сами не двигаются -- Held, чтобы не взорваться об игрока)
    private void Drift()
    {
        if (path == null) return;
        float dt = Time.deltaTime;
        foreach (BossProjectile r in path)
            if (r != null && !r.Exploded) r.transform.position += r.velocity * dt;
    }

    // Камера сбоку: в кадре игрок и, чуть впереди, куда прыгать
    private void SideCam(Vector3 me, Vector3 ahead, float k)
    {
        Vector3 mid = Vector3.Lerp(me, ahead, 0.3f);
        Aim(Cine, mid + side * SideDistance + Vector3.up * 1.2f, mid + Vector3.up * 0.1f, k);
    }

    // Стоять на ракете: delay секунд ничего, потом клавиша [E] (чуть дрожит, keyShake секунд), потом кольцо-тайминг;
    // done -- что вышло (Hit -- прыгать)
    private IEnumerator Timing(BossProjectile on, System.Func<Vector3> next, float delay, System.Action<TimingRing.Result> done)
    {
        var ring = new TimingRing(ringTarget, ringTolerance, ringTime);
        TimingRing.Result res = TimingRing.Result.Late;
        for (float t = -(delay + keyShake); ; t += Time.unscaledDeltaTime)
        {
            Drift();
            if (on == null || on.Exploded || OutOfArena(on.transform.position)) break;
            Place(RocketTop(on));
            Look(next(), Time.unscaledDeltaTime * 6f);
            SideCam(root.position, next(), 5f);
            Vector3 sp = Cine != null ? Cine.WorldToScreenPoint(root.position + Vector3.up * 0.5f) : Vector3.zero;
            Vector2 at = (Vector2)sp + new Vector2(Screen.height * 0.15f, Screen.height * 0.03f);       // справа от рыцаря
            at.x = Mathf.Clamp(at.x, Screen.height * 0.15f, Screen.width - Screen.height * 0.15f);
            at.y = Mathf.Clamp(at.y, Screen.height * 0.15f, Screen.height * 0.75f);
            if (t < 0f)
            {
                if (t >= -keyShake) Ui.TimingKey(at, 1f);
                else Ui.Timing(false);
                yield return null;
                continue;
            }
            Ui.Timing(true, at, ring.Radius(t), ring.target, ring.tolerance);
            bool press = autoPlay ? Mathf.Abs(ring.Radius(t) - ring.target) < ring.tolerance * 0.5f : Input.GetKeyDown(KeyBindings.Map(KeyCode.E));
            if (t > 0.05f && press) { res = ring.Judge(t); break; }
            if (ring.Expired(t)) break;
            yield return null;
        }
        Ui.TimingDone(res == TimingRing.Result.Hit);
        done(res);
    }

    // Прыжок на следующую ракету / вертолёт: дуга, камера сбоку ведёт
    private IEnumerator Leap(Vector3 from, System.Func<Vector3> to)
    {
        if (whoosh != null) sfx.PlayOneShot(whoosh, 0.8f);
        if (knight != null) knight.forceAirborne = true;
        float time = Mathf.Clamp(Vector3.Distance(from, to()) / 14f, 0.5f, 0.9f);
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = t / time;
            Drift();
            Vector3 end = to();
            Vector3 p = Vector3.Lerp(from, end, Mathf.SmoothStep(0f, 1f, k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.6f;
            Place(p);
            Look(end, Time.unscaledDeltaTime * 6f);
            SideCam(p, end, 6f);
            yield return null;
        }
        Place(to());
        if (knight != null) knight.forceAirborne = false;
    }

    // Не прыгнул: ракета взрывается под ногами, игрока отбрасывает -- и на крышу
    private IEnumerator Blowup(BossProjectile r)
    {
        Ui.Rush(0f);
        Time.timeScale = 1f;
        Vector3 v = Vector3.up * 7f + side * -2f;
        if (r != null && !r.Exploded)
        {
            v -= r.velocity.normalized * 4f;
            r.Held = false;
            r.Explode();                                            // урон -- от взрыва
        }
        if (knight != null) knight.forceAirborne = true;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            v += Physics.gravity * Time.deltaTime;
            Place(root.position + v * Time.deltaTime);
            if (Cine != null) Aim(Cine, Cine.transform.position, root.position, 4f);
            yield return null;
        }
        if (knight != null) knight.forceAirborne = false;
        yield return Fall(false);
    }

    private void ShowBody(bool on)
    {
        if (knight == null && root != null) knight = root.GetComponentInChildren<KnightAnimator>();
        if (knight == null) return;
        knight.showInCutscene = on;
        if (!on) knight.forceAirborne = false;
    }

    // Режим клинка: время почти встало, камера сбоку смотрит на вертолёт с рыцарем; зажать [ЛКМ] и провести мышью -- разрез в ту сторону
    // (линия-подсказка через центр экрана, отпустил -- разрез). Разрезов -- сколько успеешь за bladeTime (до bladeCuts)
    private IEnumerator Blade(System.Action<int> done)
    {
        Time.timeScale = 0.01f;
        CameraPOV.FreeLook = false;
        Ui.Blade(true);
        if (timeStop != null) sfx.PlayOneShot(timeStop, 0.6f);
        Vector3 cabin = heli.transform.position + heli.transform.forward * 2f + Vector3.up * 0.5f;
        int cuts = 0;
        bool held = false;
        Vector2 drag = Vector2.zero;
        float next = 0.5f;
        for (float t = 0f; t < bladeTime && cuts < bladeCuts; t += Time.unscaledDeltaTime)
        {
            Place(Deck() + Vector3.up * (0.6f + rootLift));             // вертолёт ползёт -- стоим на нём
            cabin = heli.transform.position + heli.transform.forward * 2f + Vector3.up * 0.5f;
            Look(cabin, Time.unscaledDeltaTime * 8f);
            Vector3 mid = Vector3.Lerp(heli.transform.position, root.position, 0.4f);
            Aim(Cine, mid + side * (SideDistance + 6f) + Vector3.up * 2.5f, mid, 4f);
            Camera c = Cine != null ? Cine : FurryEnemy.ViewCamera();
            if (c != null) c.fieldOfView = Mathf.Lerp(c.fieldOfView, fov0 - 8f, Time.unscaledDeltaTime * 3f);
            Vector2 mouseAt = c != null ? (Vector2)c.WorldToScreenPoint(cabin) : Vector2.zero;
            Ui.Prompt(!held, "[ЛКМ]", mouseAt, 1f - t / bladeTime);
            Ui.DragHint(!held, mouseAt);                                // стрелки слева и справа: зажми и тяни
            if (autoPlay)
            {
                if (t > next && cuts < 3) { Slice(Random.Range(-60f, 60f) + (cuts % 2) * 90f, cabin, ++cuts); next = t + 0.35f; }
                if (cuts >= 3) break;
            }
            else
            {
                KeyCode key = KeyBindings.Map(KeyCode.Mouse0);
                if (Input.GetKeyDown(key)) { held = true; drag = Vector2.zero; }
                if (held)
                {
                    drag += new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 0.08f;
                    float ang = Mathf.Atan2(drag.y, drag.x) * Mathf.Rad2Deg;
                    Ui.Guide(true, ang, drag.magnitude);
                    if (Input.GetKeyUp(key))
                    {
                        held = false;
                        Ui.Guide(false);
                        if (drag.magnitude >= 0.25f) Slice(ang, cabin, ++cuts);
                    }
                }
            }
            yield return null;
        }
        Ui.Prompt(false);
        Ui.DragHint(false);
        Ui.Guide(false);
        Ui.Blade(false);
        Cuts += cuts;
        done(cuts);
    }

    // Один разрез: полоса через экран, звон, искры по кабине
    private void Slice(float angle, Vector3 cabin, int n)
    {
        Ui.Cut(angle, new Vector2(Random.Range(-60f, 60f), Random.Range(-40f, 40f)));
        Ui.Flash(new Color(0.8f, 0.95f, 1f), 0.25f);
        if (swordHit != null) { sfx.pitch = Random.Range(0.9f, 1.2f); sfx.PlayOneShot(swordHit, 1f); sfx.pitch = 1f; }
        BossExplosion.Spawn(cabin + Random.insideUnitSphere * 1.5f, 2f + n * 0.3f, false);
    }

    // Сорвался (hurt -- ещё и урон: взрыв ракеты уже ударил сам): затемнение, на крышу
    private IEnumerator Fall(bool hurt)
    {
        Falls++;
        Ui.Prompt(false);
        Ui.DragHint(false);
        Ui.Timing(false);
        Ui.Blade(false);
        Ui.Rush(0f);
        bool done = false;
        ScreenFade.Run(() =>
        {
            BossProjectile.ClearAll(false);
            Time.timeScale = 1f;
            Land();
            if (hurt && player != null) player.TakeDamage(fallDamage);
            done = true;
        }, 0.3f, 0.2f, 0.5f);
        while (!done) yield return null;
        BeginFight2(false);
    }

    private void Place(Vector3 p)
    {
        root.position = p;
        if (rb != null) rb.position = p;
    }

    // Вернуть на крышу лицом к вертолёту, управление -- игроку
    private void Land()
    {
        Vector3 d = heli.transform.position - ArenaCenter;
        d.y = 0f;
        d = d.sqrMagnitude > 1f ? d.normalized : Vector3.right;
        Vector3 at = ArenaCenter - d * 6f + Vector3.up * 1.1f;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        Freeze(false);
        CameraPOV.FreeLook = false;
        path = null;
        KillCam();
        ShowBody(false);
        HideHands(null, false);
        Ui.Rush(0f);
        Ui.Timing(false);
        Ui.Blade(false);
        Camera eye = FurryEnemy.ViewCamera();
        if (eye != null) eye.fieldOfView = fov0;
        CastleRun.Move(at, yaw);
    }

    private void Freeze(bool on)
    {
        PlayerInputLock.Locked = on;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = on;
        }
        if (movement != null) movement.enabled = !on;
    }

    private void Look(Vector3 at, float k)
    {
        if (pov == null || root == null) return;
        Vector3 eye = root.position + Vector3.up * 0.8f;
        Vector3 d = at - eye;
        if (d.sqrMagnitude < 0.01f) return;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        pov.Yaw = Mathf.LerpAngle(pov.Yaw, yaw, Mathf.Clamp01(k));
        pov.Pitch = Mathf.Lerp(pov.Pitch, Mathf.Clamp(pitch, -80f, 80f), Mathf.Clamp01(k));
    }

    // ---------------------------------------------------------------- финал: вертолёт улетает, лимон, Джавелин

    // ---------------------------------------------------------------- фаза 3: лимон, Джавелин

    // Три удара мечом -- вертолёт дымит. Время почти встаёт, справа снизу выпрыгивает йога-лимон (как на уровне со
    // Свинтусом), крутясь, говорит -- и бросает Джавелин прямо в руки; экран особого предмета; дальше -- фаза 3.
    private IEnumerator Phase3Intro()
    {
        SetPhase(Phase.Lemon);
        Lock(true);
        BossProjectile.ClearAll(false);
        heli.allGuns = true;
        heli.SetHits(3);
        heli.Orbit(ArenaCenter);
        Time.timeScale = 0.05f;
        Camera cam = FurryEnemy.ViewCamera();
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            Look(heli.transform.position, Time.unscaledDeltaTime * 6f);
            yield return null;
        }
        Vector3 eye = cam != null ? cam.transform.position : root.position + Vector3.up * 0.8f;
        Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
        fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 spot = eye + fwd * 4.2f + right * 2.6f - Vector3.up * 0.9f;
        Vector3 from = spot - Vector3.up * 5f;
        if (lemon == null)
        {
            Material m = lemonMaterial;
            if (m == null && lemonPicture is Texture2D lt) m = BossFx.Cutout("TowerLemon", lt);
            lemon = BossFx.QuadObject("Yoga Lemon", m).transform;
            float aspect = lemonPicture != null ? lemonPicture.width / (float)lemonPicture.height : 0.72f;
            lemon.localScale = new Vector3(2.2f * aspect, 2.2f, 1f);
        }
        lemon.gameObject.SetActive(true);
        lemon.position = from;

        // выпрыгивает, крутясь, и говорит
        for (float t = 0f; t < 2.4f; t += Time.unscaledDeltaTime)
        {
            PoseLemon(from, spot, t, cam);
            int shown = Mathf.Clamp(Mathf.FloorToInt((t - 0.6f) / 0.8f * lemonLine.Length), 0, lemonLine.Length);
            SayLemon(cam, t > 0.6f, lemonLine.Substring(0, shown));
            yield return null;
        }
        // бросает Джавелин: летит по дуге, кувыркаясь, прямо в руки
        if (javelinModel != null && cam != null)
        {
            GameObject thrown = Instantiate(javelinModel, spot + Vector3.up * 0.15f, Random.rotation);
            thrown.name = "ThrownJavelin";
            foreach (Collider c in thrown.GetComponentsInChildren<Collider>()) Destroy(c);
            Vector3 a = spot + Vector3.up * 0.15f;                      // из рук лимона, низом: облачко -- над ним
            for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.9f;
                Vector3 b = cam.transform.position + cam.transform.forward * 0.9f - Vector3.up * 0.25f;
                thrown.transform.position = Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.2f;
                thrown.transform.rotation = Quaternion.Euler(k * 620f, k * 380f, k * 150f);
                PoseLemon(from, spot, 2.4f + t, cam);
                SayLemon(cam, true, lemonLine);
                yield return null;
            }
            Destroy(thrown);
        }
        Ui.Say(false);
        bool accepted = false;
        if (javelinModel != null) SpecialItemReveal.Show(javelinModel, javelinTitle, javelinDescription, () => accepted = true, new Color(0.4f, 1f, 0.5f));
        else accepted = true;
        if (autoPlay && javelinModel != null)
        {
            for (float t = 0f; t < 3f && !SpecialItemReveal.IsOpen && !accepted; t += Time.unscaledDeltaTime) yield return null;
            for (float t = 0f; t < 1.5f && !accepted; t += Time.unscaledDeltaTime) yield return null;
            if (!accepted && SpecialItemReveal.Current != null) SpecialItemReveal.Current.Accept();
        }
        while (!accepted) yield return null;
        TakeJavelin();
        // лимон прячется обратно вниз
        for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
        {
            lemon.position = Vector3.Lerp(spot, from, t / 0.8f);
            yield return null;
        }
        lemon.gameObject.SetActive(false);
        Time.timeScale = 1f;
        Lock(false);
        BeginFight3();
    }

    private void PoseLemon(Vector3 from, Vector3 spot, float t, Camera cam)
    {
        float rise = Mathf.Clamp01(t / 0.6f);
        float back = 1f - Mathf.Pow(1f - rise, 3f);
        lemon.position = Vector3.LerpUnclamped(from, spot, back) + Vector3.up * Mathf.Sin(Time.unscaledTime * 3f) * 0.08f;
        if (cam == null) return;
        Vector3 look = lemon.position - cam.transform.position;
        float spin = (1f - rise) * 720f;
        if (look.sqrMagnitude > 0.01f) lemon.rotation = Quaternion.LookRotation(look.normalized) * Quaternion.Euler(0f, spin, Mathf.Sin(Time.unscaledTime * 2f) * 6f);
    }

    private void SayLemon(Camera cam, bool on, string text)
    {
        if (cam == null || !on) { Ui.Say(false); return; }
        Vector3 sp = cam.WorldToScreenPoint(lemon.position + Vector3.up * 1.2f);         // над макушкой лимона
        Ui.Say(sp.z > 0f, text, sp);
    }

    // Джавелин в руки: своё оружие убрано (и не достать), руки камеры спрятаны, труба -- на плече
    private void TakeJavelin()
    {
        Camera cam = FurryEnemy.ViewCamera();
        if (switcher == null && root != null) switcher = root.GetComponentInChildren<WeaponSwitcher>(true);
        if (!weaponsTaken)
        {
            weaponBefore = switcher != null ? switcher.CurrentName : null;
            if (switcher != null) switcher.Equip(null);
            PlayerInputLock.WeaponsBlocked = true;
            weaponsTaken = true;
        }
        HideHands(cam, true);
        if (held != null) Destroy(held);
        if (javelinModel != null && cam != null)
        {
            held = Instantiate(javelinModel, cam.transform);
            held.name = "HeldJavelin";
            foreach (Collider c in held.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Renderer r in held.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            held.transform.localPosition = javelinHold;
            held.transform.localRotation = Quaternion.Euler(javelinEuler);
        }
    }

    // Отдать оружие обратно (победа / смерть)
    private void ReleaseJavelin(bool reequip)
    {
        if (held != null) Destroy(held);
        held = null;
        PlayerStatusEffects.AimFovScale = 1f;
        if (Ui != null) Ui.Clu(false);
        HideHands(null, false);
        if (!weaponsTaken) return;
        weaponsTaken = false;
        PlayerInputLock.WeaponsBlocked = false;
        if (reequip && switcher != null && !string.IsNullOrEmpty(weaponBefore)) switcher.Equip(weaponBefore);
    }

    // Фаза 3: дымящий вертолёт кружит по краю арены и бьёт всем сразу; Джавелином -- три попадания
    private void BeginFight3()
    {
        SetPhase(Phase.Fight3);
        GameFlags.Set(Phase3Flag);
        heli.allGuns = true;
        heli.SetHits(3);
        if (heli.Now != AttackHelicopter.State.Orbit) heli.Orbit(ArenaCenter);
        JavelinHits = 0;
        Ui.Bar(true, "ВЕНДИГО НА ВЕРТОЛЁТЕ");
        Ui.SetBoss(1f);
        if (held == null) TakeJavelin();
        StockUp();
        running = StartCoroutine(JavelinFight());
    }

    private IEnumerator Resume3()
    {
        Music(3);                                                               // сразу «3 стадия», без «2 стадии»
        SetPhase(Phase.HeliArrive);
        if (boss != null) { boss.SkipToCarried(); boss.gameObject.SetActive(false); }
        Vector3 d = root.position - ArenaCenter;
        d.y = 0f;
        d = d.sqrMagnitude > 1f ? -d.normalized : Vector3.right;
        heli.Show(ArenaCenter + d * heli.edgeRadius + Vector3.up * heli.height, root.position);
        heli.allGuns = true;
        heli.SetHits(3);
        yield return new WaitForSeconds(1f);
        heli.Orbit(ArenaCenter);
        BeginFight3();
    }

    // Наведение: зажал [ПКМ] -- смотришь в прицел (CLU): поле зрения уже, зелёная картинка. Держи вертолёт в рамке --
    // захват растёт (ушёл из рамки -- сползает); захватил -- горит «ОГОНЬ», [ЛКМ] -- пуск. Ракета сама уходит свечой вверх
    // и пикирует на вертолёт. Третье попадание -- ролик: камера летит за ракетой.
    private IEnumerator JavelinFight()
    {
        while (true)
        {
            LockProgress = 0f;
            float zoom = 0f;
            while (true)
            {
                float dt = Time.deltaTime;
                Camera cam = FurryEnemy.ViewCamera();
                bool aiming = !PauseMenu.IsPaused && (autoPlay || Input.GetKey(KeyBindings.Map(KeyCode.Mouse1)));
                Vector3 target = heli.transform.position;
                if (autoPlay) Look(target, dt * 5f);
                zoom = Mathf.MoveTowards(zoom, aiming ? 1f : 0f, dt * 5f);
                PlayerStatusEffects.AimFovScale = Mathf.Lerp(1f, cluZoom, zoom);
                Vector3 sp = cam != null ? cam.WorldToScreenPoint(target) : Vector3.zero;
                bool inBox = aiming && zoom > 0.8f && cam != null && sp.z > 0f && Vector3.Angle(cam.transform.forward, target - cam.transform.position) < lockAngle;
                LockProgress = inBox ? Mathf.MoveTowards(LockProgress, 1f, dt / lockTime) : Mathf.MoveTowards(LockProgress, 0f, dt / 0.6f);
                float dist = cam != null ? Vector3.Distance(cam.transform.position, target) : 0f;
                Ui.Clu(zoom > 0.5f, sp, sp.z > 0f, LockProgress, dist);
                if (held != null)
                {
                    held.SetActive(zoom < 0.5f);                        // в прицел смотрим через трубу -- её не видно
                    held.transform.localPosition = Vector3.Lerp(held.transform.localPosition, aiming ? javelinAim : javelinHold, dt * 6f);
                }
                Ui.Prompt(zoom < 0.5f, "[ПКМ]", new Vector2(Screen.width * 0.5f, Screen.height * 0.16f), -1f);
                if (LockProgress >= 1f && aiming && Pressed(KeyCode.Mouse0)) break;
                yield return null;
            }
            Ui.Prompt(false);
            if (JavelinHits >= 2)                                       // третья -- ролик и финал
            {
                Ui.Clu(false);
                PlayerStatusEffects.AimFovScale = 1f;
                if (held != null) held.SetActive(true);
                running = StartCoroutine(Launch());
                yield break;
            }
            yield return Strike();
        }
    }

    // Пуск без ролика: мягкий выход из трубы, свечой вверх, пике на вертолёт; попал -- взрыв, дым гуще; перезарядка
    private IEnumerator Strike()
    {
        if (javelinLaunch != null) sfx.PlayOneShot(javelinLaunch, 1f);
        JavelinFired++;
        Ui.Clu(false);
        PlayerStatusEffects.AimFovScale = 1f;
        Camera cam = FurryEnemy.ViewCamera();
        if (held != null) held.SetActive(true);
        Transform tube = held != null ? held.transform : null;
        Transform inTube = held != null ? held.transform.Find("Missile") : null;
        Vector3 fwd = cam != null ? cam.transform.forward : (heli.transform.position - root.position).normalized;
        Vector3 p0 = tube != null ? tube.position + fwd * 0.8f : root.position + Vector3.up * 1.4f;
        if (inTube != null) inTube.gameObject.SetActive(false);
        BossProjectile m = MakeRocket(p0, fwd);
        m.Held = true;
        m.owner = root;
        m.transform.localScale *= 0.8f;
        Transform missile = m.transform;
        Vector3 p1 = p0 + fwd * 5f - Vector3.up * 0.6f;
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            missile.position = Vector3.Lerp(p0, p1, t / 0.35f);
            yield return null;
        }
        BossExplosion.Spawn(p1, 1.2f, false);
        Vector3 target = heli.transform.position;
        Vector3 c1 = p1 + fwd * 20f + Vector3.up * 55f;
        Vector3 prev = p1;
        const float flight = 2.6f;
        for (float t = 0f; t < flight; t += Time.deltaTime)
        {
            float k = t / flight;
            target = heli.transform.position;
            Vector3 c2 = target + Vector3.up * 70f - (target - p1).normalized * 12f;
            Vector3 p = Bezier(p1, c1, c2, target, k);
            if (missile == null) break;
            missile.position = p;
            if ((p - prev).sqrMagnitude > 1e-4f) missile.rotation = Quaternion.LookRotation(p - prev);
            prev = p;
            if (inTube != null && t > reloadTime * 0.5f) inTube.gameObject.SetActive(true);   // новая ракета -- в трубе
            yield return null;
        }
        if (missile != null) Destroy(missile.gameObject);
        for (int i = 0; i < 3; i++) BossExplosion.Spawn(target + Random.insideUnitSphere * 2.5f, Random.Range(7f, 11f), i == 1);
        if (rocketHit != null) AudioSource.PlayClipAtPoint(rocketHit, target, 1f);
        JavelinHits++;
        heli.Smoke(60f + JavelinHits * 40f);
        Ui.SetBoss(1f - JavelinHits / 3f);
        CameraBob.Shake(0.45f);
        if (inTube != null) inTube.gameObject.SetActive(true);
    }

    // Пуск: мягкий выход из трубы, свечой вверх и пике на вертолёт; камера -- за ракетой
    private IEnumerator Launch()
    {
        SetPhase(Phase.Missile);
        Lock(true);
        heli.StopSalvo();
        BossProjectile.ClearAll(false);
        JavelinFired++;
        if (javelinLaunch != null) sfx.PlayOneShot(javelinLaunch, 1f);
        Camera eye = FurryEnemy.ViewCamera();
        Transform tube = held != null ? held.transform : null;
        Transform inTube = held != null ? held.transform.Find("Missile") : null;
        Vector3 p0 = tube != null ? tube.position + tube.forward * 0.6f : root.position + Vector3.up * 1.4f;
        Vector3 fwd = tube != null ? tube.forward : (heli.transform.position - p0).normalized;
        if (inTube != null) inTube.gameObject.SetActive(false);
        BossProjectile m = MakeRocket(p0, fwd);
        m.Held = true;                                      // летит по нашей кривой, а не сама
        m.owner = root;
        Missile = m.transform;
        Missile.localScale *= 0.8f;
        Cine = MakeCam();
        Vector3 p1 = p0 + fwd * 5f - Vector3.up * 0.8f;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)                  // мягкий старт: выпала из трубы
        {
            float k = t / 0.45f;
            Missile.position = Vector3.Lerp(p0, p1, k);
            Missile.rotation = Quaternion.LookRotation(Vector3.Slerp(fwd, fwd - Vector3.up * 0.2f, k));
            Aim(Cine, p0 - fwd * 2.5f + Vector3.up * 0.9f, Missile.position, 10f);
            yield return null;
        }
        if (held != null) held.SetActive(false);
        BossExplosion.Spawn(p1, 1.4f, false);                               // двигатель включился
        Vector3 target = heli.transform.position;
        Vector3 c1 = p1 + fwd * 25f + Vector3.up * 70f, c2 = target + Vector3.up * 90f - (target - p1).normalized * 15f;
        const float flight = 3.4f;
        Vector3 prev = p1;
        for (float t = 0f; t < flight; t += Time.deltaTime)
        {
            float k = t / flight;
            target = heli.transform.position;
            Vector3 p = Bezier(p1, c1, c2, target, k);
            Missile.position = p;
            if ((p - prev).sqrMagnitude > 1e-4f) Missile.rotation = Quaternion.LookRotation(p - prev);
            Vector3 v = (p - prev).normalized;
            prev = p;
            Time.timeScale = k > 0.82f ? 0.3f : 1f;
            if (k < 0.82f) Chase(Cine, p - v * 6f + Vector3.up * 1.4f, p + v * 12f);
            else Aim(Cine, target + (p1 - target).normalized * 30f + Vector3.up * 8f + Vector3.Cross(Vector3.up, target - p1).normalized * 18f, p, 8f);
            yield return null;
        }
        Time.timeScale = 1f;
        Destroy(Missile.gameObject);
        Missile = null;
        JavelinHits++;
        Ui.SetBoss(0f);
        yield return Boom(target);
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    // Вертолёт взрывается, обломки -- в пропасть; Вендиго вылетает и взрывается тоже
    private IEnumerator Boom(Vector3 at)
    {
        Ui.Flash(Color.white, 1f);
        CameraBob.Shake(0.8f);
        for (int i = 0; i < 6; i++) BossExplosion.Spawn(at + Random.insideUnitSphere * 4f, Random.Range(9f, 15f), i % 2 == 0);
        // обломки
        foreach (Renderer r in heli.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            Transform t = r.transform;
            t.SetParent(null, true);
            var body = t.gameObject.AddComponent<Rigidbody>();
            body.linearVelocity = Random.insideUnitSphere * 14f + Vector3.up * 8f;
            body.angularVelocity = Random.insideUnitSphere * 6f;
            Destroy(t.gameObject, 12f);
        }
        heli.StopSalvo();
        heli.gameObject.SetActive(false);
        // Вендиго вылетает, кувыркаясь
        boss.gameObject.SetActive(true);
        boss.transform.SetParent(null, true);
        boss.transform.position = at;
        boss.transform.localScale = Vector3.one;
        Vector3 v = (Cine != null ? Cine.transform.position - at : Vector3.up).normalized * 10f + Vector3.up * 14f;
        for (float t = 0f; t < 1.3f; t += Time.deltaTime)
        {
            v += Physics.gravity * Time.deltaTime * 0.6f;
            boss.transform.position += v * Time.deltaTime;
            boss.transform.rotation *= Quaternion.Euler(300f * Time.deltaTime, 140f * Time.deltaTime, 0f);
            if (Cine != null) Aim(Cine, Cine.transform.position, boss.Center, 6f);
            yield return null;
        }
        boss.Roar();
        Ui.Flash(new Color(1f, 0.6f, 0.3f), 0.9f);
        for (int i = 0; i < 8; i++) BossExplosion.Spawn(boss.Center + Random.insideUnitSphere * 3f, Random.Range(7f, 13f), i % 3 == 0);
        Transform pear = boss.pear;                                  // Тето-груша уцелела -- вылетела из лап
        if (pear != null)
        {
            pear.SetParent(null, true);
            pear.gameObject.SetActive(true);
        }
        boss.gameObject.SetActive(false);
        if (pear != null && princess != null) yield return PearToTeto(pear);
        else for (float t = 0f; t < 1.6f; t += Time.deltaTime) yield return null;
        KillCam();
        HideHands(FurryEnemy.ViewCamera(), false);
        Victory();
    }

    // Груша дугой прыгает в центр арены, подпрыгивает, дрожит -- вспышка, и это уже Тето (TetoPrincess.Appear)
    private IEnumerator PearToTeto(Transform pear)
    {
        Bounds b = new Bounds(pear.position, Vector3.zero);
        foreach (Renderer r in pear.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        float half = Mathf.Max(0.3f, b.extents.y);
        Vector3 from = pear.position, land = princess.transform.position + Vector3.up * half;
        Vector3 toPlayer = root.position - land;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 1f ? toPlayer.normalized : Vector3.left;
        Vector3 camAt = land + toPlayer * 7f + Vector3.up * 2f + Vector3.Cross(Vector3.up, toPlayer) * 2f;
        Vector3 scale = pear.localScale;
        float flight = 2.6f, lift = Mathf.Max(10f, Vector3.Distance(from, land) * 0.25f);
        for (float t = 0f; t < flight; t += Time.deltaTime)
        {
            float k = t / flight;
            pear.position = Vector3.Lerp(from, land, Mathf.SmoothStep(0f, 1f, k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * lift;
            pear.Rotate(420f * Time.deltaTime, 260f * Time.deltaTime, 0f, Space.World);
            if (k < 0.4f) { if (Cine != null) Aim(Cine, Cine.transform.position, pear.position, 6f); }
            else Aim(Cine, camAt, pear.position, 3f);
            yield return null;
        }
        PearLanded = true;
        Quaternion face = Quaternion.LookRotation(toPlayer);                 // лицом к игроку
        float[] hops = { 0.9f, 0.4f };
        foreach (float h in hops)                                            // приземлилась -- подпрыгивает, сплющивается
        {
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                float k = t / 0.4f;
                pear.position = land + Vector3.up * Mathf.Sin(k * Mathf.PI) * h;
                pear.rotation = Quaternion.Slerp(pear.rotation, face, Time.deltaTime * 10f);
                float squash = 1f - Mathf.Max(0f, 0.2f - k) * 1.5f;
                pear.localScale = new Vector3(scale.x * (2f - squash), scale.y * squash, scale.z * (2f - squash));
                Aim(Cine, camAt, land, 4f);
                yield return null;
            }
        }
        pear.position = land;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)                   // дрожит и раздувается
        {
            float k = t / 0.9f;
            pear.localScale = scale * (1f + k * 0.35f + Mathf.Sin(t * 60f) * 0.05f * k);
            pear.rotation = face * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 45f) * 8f * k);
            Aim(Cine, camAt, land, 4f);
            yield return null;
        }
        Ui.Flash(Color.white, 0.9f);
        BossExplosion.Spawn(land, 3f, false);
        pear.gameObject.SetActive(false);
        princess.Appear(true);
        for (float t = 0f; t < 2.4f; t += Time.deltaTime)
        {
            Aim(Cine, camAt + Vector3.up * -0.4f, princess.transform.position + Vector3.up * 1f, 3f);
            yield return null;
        }
    }

    public bool PearLanded { get; private set; }

    private void Victory()
    {
        won = true;
        GameFlags.Set(TowerRoof.BossDownFlag);
        GameFlags.Unset(Phase2Flag);
        GameFlags.Unset(Phase3Flag);
        Ui.Banner("ВЕНДИГО ПОВЕРЖЕН!", new Color(1f, 0.85f, 0.3f), 4f);
        if (princess != null && !princess.Free) princess.Appear(false);
        Lock(false);
        ReleaseJavelin(true);
        SetPhase(Phase.Done);
    }

    // ---------------------------------------------------------------- камера и управление

    private void Lock(bool on)
    {
        PlayerInputLock.Locked = on;
        if (rb != null) rb.linearVelocity = Vector3.zero;
    }

    private readonly List<Renderer> hands = new List<Renderer>();

    private void HideHands(Camera cam, bool hide)
    {
        if (hide && cam != null)
        {
            hands.Clear();
            foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) { r.enabled = false; hands.Add(r); }
        }
        else
        {
            foreach (Renderer r in hands) if (r != null) r.enabled = true;
            hands.Clear();
        }
    }

    private Camera MakeCam()
    {
        KillCam();
        Camera like = FurryEnemy.ViewCamera();
        var go = new GameObject("WendigoCam");
        Camera cam = go.AddComponent<Camera>();
        if (like != null)
        {
            cam.CopyFrom(like);
            cam.targetTexture = null;
            cam.depth = like.depth + 10f;
            go.transform.SetPositionAndRotation(like.transform.position, like.transform.rotation);
        }
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 1500f);
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        return cam;
    }

    private void KillCam()
    {
        if (Cine != null) Destroy(Cine.gameObject);
        Cine = null;
    }

    private static void Aim(Camera c, Vector3 at, Vector3 look, float k)
    {
        if (c == null) return;
        float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
        c.transform.position = Vector3.Lerp(c.transform.position, at, Mathf.Clamp01(dt * k));
        Vector3 d = look - c.transform.position;
        if (d.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.Slerp(c.transform.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(dt * k));
    }

    // Камера за ракетой: позиция -- сразу (ракета быстрая, догонять плавно -- отстаёт), поворот -- мягко
    private static void Chase(Camera c, Vector3 at, Vector3 look)
    {
        if (c == null) return;
        c.transform.position = at;
        Vector3 d = look - at;
        if (d.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.Slerp(c.transform.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(Time.unscaledDeltaTime * 10f));
    }


    // Игрок погиб: всё остановить (экран смерти перезапустит сцену; во второй фазе -- сразу с вертолётом)
    private void OnPlayerDied()
    {
        if (running != null) StopCoroutine(running);
        running = null;
        Time.timeScale = 1f;
        CameraPOV.FreeLook = false;
        KillCam();
        if (Ui != null) { Ui.Prompt(false); Ui.Lock(false); Ui.Say(false); Ui.Clu(false); Ui.Timing(false); }
        ReleaseJavelin(false);
        if (heli != null) heli.StopSalvo();
        BossProjectile.ClearAll(false);
        FireRing.ClearAll();
        FirePatch.ClearAll();
        if (rb != null) rb.isKinematic = false;
        if (movement != null) movement.enabled = true;
    }
}
