using System;
using System.Collections;
using UnityEngine;

// Мини-игра «батарея ларперов» (Lvl3_Bridge): игрок -- солдат-ларпер в окопе с пушкой (по схеме: окоп с деревянными
// стенами, пушка справа сверху, ящик со снарядами слева снизу, правее -- другие пушки). Пока играет песня (Bosanska Artiljerija):
//   ящик -- E -- снаряд в руках (видно руки солдата со снарядом) -- к пушке -- E -- зарядил -- наводка: кольцо-тайминг
//   (TimingNotebook), три раза ПРОБЕЛ в такт, наводчик сам пишет в блокнот;
//   по дороге -- лужи грязи (MudPuddles: высыхают и появляются в новых местах): наступил со снарядом -- можно
//   поскользнуться (на бегу -- почти наверняка), камера кувыркается, снаряд вылетает из рук и катится по земле,
//   над ним -- красная стрелка -- E -- поднять; на земле тот же снаряд, что и в руках;
//   с неба падают стреляные гильзы соседних пушек (CasingRain): тень -- куда упадёт; прилетело по каске со снарядом --
//   выронил; лежащие гильзы -- споткнулся о гильзу (как в луже);
//   подкат (Shift) -- видно ногу солдата в берцах (спрайт, PlayerSlide.SetLegSprite), а не рыцаря;
//   выстрел -- камеру трясёт (CameraBob.Shake); через reloadDelay секунд можно нести следующий снаряд, не дожидаясь
//   разрыва; в правом верхнем углу запись с FPV-дрона: дрон заходит издалека и облетает мост, на записи -- армия
//   скелетов и за ней толпа спрайтов (SpriteCrowd), всегда много; все три точно -- снаряд ложится в армию
//   (в радиусе -- все), и справа выползает телеграфная лента с донесением (TelegraphTape, морзянка); хоть один
//   мимо -- снаряд летит мимо, в пропасть.
// Очки (ShotCounter справа снизу, значок снаряда и N/shotsNeeded): попадание +1 (снаряд дёргается), промах -1 (не ниже 0).
// Набрал shotsNeeded -- победа. Песня крутится по кругу, пока не набрал. maxMisses > 0 -- столько промахов подряд
// за попытку -- проигрыш (по умолчанию выключено).
// Рядом стреляют другие пушки ларперов (LarpGun) -- по обе стороны окопа. Слева внизу вместо рыцаря -- солдат.
public class LarpArtillery : MonoBehaviour
{
    public enum State { Idle, Playing, Aiming, Firing, Over }

    [Header("Поле")]
    public Transform crate;                   // ящик со снарядами
    public Transform cannon;                  // пушка игрока (откат -- весь корень)
    public Transform muzzle;                  // конец ствола
    public Vector3 start;                     // где появляется солдат
    public float startYaw;
    public float reach = 3.2f;
    public LarpGun[] others = new LarpGun[0];

    [Header("Цель")]
    public SkeletonArmy army;
    public float hitRadius = 4.2f;
    public float flightTime = 2.2f;
    public Vector3 droneOffset = new Vector3(-11f, 6.5f, -7.5f);  // где висит дрон относительно точки, куда смотрит (близко -- толпа крупно)

    [Header("Правила")]
    public int shotsNeeded = 5;               // столько очков набрать (попадание +1, промах -1)
    public int maxMisses = 0;                 // > 0 -- столько промахов за попытку -- заново; 0 -- выключено
    public float reloadDelay = 3f;            // через сколько секунд после выстрела можно брать новый снаряд
    public float ringTolerance = 0.07f;       // допуск кольца-тайминга (доля радиуса)
    public float ringMinTime = 1.35f, ringMaxTime = 1.95f;   // за сколько секунд кольцо дорастает до края

    [Header("Грязь")]
    public Vector3[] puddles = new Vector3[0];    // лужи по дороге от ящика к пушке (мир), если нет mud
    public MudPuddles mud;                        // лужи, которые высыхают и появляются снова
    public float flipTime = 0.75f;                // кувырок камеры, когда поскользнулся в луже
    public float puddleRadius = 1.7f;
    [Range(0f, 1f)] public float slipChanceWalk = 0.3f;   // наступил шагом
    [Range(0f, 1f)] public float slipChanceRun = 0.9f;    // забежал на бегу (Ctrl)
    public CasingRain casings;                // гильзы с неба
    [Range(0f, 1f)] public float tripChanceWalk = 0.25f;   // наступил на гильзу шагом
    [Range(0f, 1f)] public float tripChanceRun = 0.8f;
    public float casingHitRadius = 0.9f;      // упала ближе -- по каске
    public float fireShake = 0.85f;           // встряска камеры от своего выстрела
    public int reinforceBelow = 10;           // живых меньше -- из башни выбегает подкрепление
    public int reinforceCount = 14;

    [Header("Картинки и звук")]
    public Texture2D notebook, explosion, soldierFace;
    public Material shellMaterial;
    public Material bootLeg;                  // нога солдата в берцах для подката (спрайт с прозрачностью)
    public float bootLegAspect = 0.4f;
    public Material arrowMaterial;            // красная стрелка над выроненным снарядом
    public Texture2D shellIcon;               // значок снаряда у счётчика
    public Texture2D tapePaper;               // бумага телеграфной ленты
    public AudioClip morse;                   // морзянка: на ленту берётся случайный кусок tapeTime секунд
    public float tapeTime = 2f, tapeHold = 2f;
    public SpriteCrowd crowd;                 // толпа спрайтов за армией -- только на записи дрона
    public AudioClip song, loadSound, fireSound, blastSound, pencil, slipSound;
    [Range(0f, 1f)] public float songVolume = 0.5f;

    public State Now { get; private set; } = State.Idle;
    public int Hits { get; private set; }
    public int Misses { get; private set; }
    public int Score { get; private set; }
    public int Reported { get; private set; }     // сколько накрыло -- по донесению на ленте (всегда больше 35)
    public bool InFlight { get; private set; }    // снаряд ещё летит / запись ещё идёт
    public bool Carrying { get; private set; }
    public bool LastShotHit { get; private set; }
    public Vector3 LastImpact { get; private set; }
    public int Slips { get; private set; }
    public GameObject Dropped => dropped;     // выроненный снаряд на земле
    public GameObject DropArrow => arrow;     // стрелка над ним
    public Vector3[] PuddleCenters => mud != null ? mud.Centers() : puddles;
    public bool Flipping { get; private set; }
    public event Action<bool> Finished;       // true -- победа

    private AudioSource music, sfx;
    private GameObject shellInHand;
    private string weaponBefore;
    private WeaponSwitcher switcher;
    private KnightMovement movement;
    private ThirdPersonCamera thirdPerson;
    private CameraPOV pov;
    private GameHUD hud;
    private Vector3 cannonHome;
    private GameObject dropped, arrow;
    private PlayerSlide slide;
    private Rigidbody body;
    private int inPuddle = -1;
    private Transform onCasing;
    private float slipUntil;
    private Transform handsRoot;
    private Vector3 handsRest;
    private int attempt;

    void Awake()
    {
        music = gameObject.AddComponent<AudioSource>();
        music.spatialBlend = 0f;
        music.playOnAwake = false;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        if (cannon != null) cannonHome = cannon.localPosition;
        if (casings != null) casings.Landed += OnCasingLanded;
    }

    void OnDestroy()
    {
        if (casings != null) casings.Landed -= OnCasingLanded;
    }

    // Начать (экран уже чёрный: игрок переносится на поле)
    public void Begin()
    {
        attempt++;
        StopAllCoroutines();                                 // прошлая попытка: снаряд в полёте и т.п.
        InFlight = false;
        Hits = Misses = Score = 0;
        Carrying = false;
        Now = State.Playing;
        PlayerHealth p = PlayerReach.Player;
        Transform root = p != null ? p.transform.root : null;
        if (root != null)
        {
            switcher = root.GetComponentInChildren<WeaponSwitcher>(true);
            movement = root.GetComponentInChildren<KnightMovement>(true);
            thirdPerson = root.GetComponentInChildren<ThirdPersonCamera>(true);
            body = root.GetComponent<Rigidbody>();
            slide = root.GetComponentInChildren<PlayerSlide>(true);
        }
        pov = FindFirstObjectByType<CameraPOV>();
        hud = FindFirstObjectByType<GameHUD>();
        if (switcher != null)
        {
            if (!PlayerInputLock.WeaponsBlocked) weaponBefore = switcher.CurrentName;
            switcher.Equip(null);
        }
        PlayerInputLock.WeaponsBlocked = true;               // солдат без оружия -- руки для снарядов
        if (hud != null)
        {
            hud.ShowWeaponFrame(false);
            if (hud.Portrait != null) hud.Portrait.SetOverride(soldierFace);
        }
        CastleRun.Move(start, startYaw);
        LevelMusic.Hush(this, true);
        if (song != null)
        {
            music.clip = song;
            music.volume = songVolume;
            music.loop = true;                               // крутится, пока не набрал очки
            music.time = 0f;
            music.Play();
        }
        SetShell(false);
        ShotCounter.Show(shellIcon, shotsNeeded);
        if (others != null) foreach (LarpGun g in others) if (g != null) g.firing = true;
        if (army != null && army.Alive < reinforceBelow) army.Reinforce(reinforceCount);
        ClearDropped();
        if (slide != null) slide.SetLegSprite(bootLeg, bootLegAspect);
        if (mud != null)
        {
            mud.ResetAll();
            mud.running = true;
        }
        if (casings != null)
        {
            casings.Clear();
            casings.target = root;
            casings.raining = true;
        }
        ScreenCaption.Show(attempt == 1 ? $"Ты -- ларпер-артиллерист! Снаряд из ящика -- в пушку. Набери {shotsNeeded} попаданий!" : "Ещё раз! Песня -- с начала.",
                           4f, new Color(1f, 0.85f, 0.45f));
    }

    // Вернуть рыцаря (победа -- уходим на мост)
    public void Leave()
    {
        Now = State.Idle;
        music.Stop();
        LevelMusic.Hush(this, false);
        SetShell(false);
        if (TimingNotebook.Current != null) Destroy(TimingNotebook.Current.gameObject);
        ClearDropped();
        StopFlip();
        if (slide != null) slide.SetLegSprite(null);
        if (mud != null) mud.running = false;
        HideFeed();
        ShotCounter.Hide();
        TelegraphTape.Hide();
        if (others != null) foreach (LarpGun g in others) if (g != null) g.firing = false;
        if (casings != null) { casings.raining = false; casings.Clear(); }
        PlayerInputLock.WeaponsBlocked = false;
        PlayerInputLock.Locked = false;
        if (movement != null) movement.enabled = true;
        if (switcher != null && !string.IsNullOrEmpty(weaponBefore)) switcher.Equip(weaponBefore);
        if (hud != null)
        {
            hud.ShowWeaponFrame(true);
            if (hud.Portrait != null) hud.Portrait.SetOverride(null);
        }
    }

    void Update()
    {
        if (Now == State.Idle || Now == State.Over) return;
        if (thirdPerson != null && thirdPerson.thirdPerson) thirdPerson.thirdPerson = false;   // солдат -- от первого лица
        if (Now != State.Playing) return;
        PlayerHealth p = PlayerReach.Player;
        if (p == null || p.IsDead || PlayerInputLock.Locked) return;
        Vector3 pos = p.transform.root.position;
        if (Time.time < slipUntil) return;                 // лежит в грязи
        if (Carrying) CheckSlip(pos);
        if (!Carrying && dropped != null && NearPoint(dropped.transform.position, pos, 2f))
        {
            DialogueBox.Get().RequestPrompt("E -- поднять снаряд");
            if (Input.GetKeyDown(KeyBindings.Map(KeyCode.E))) PickDropped();
        }
        else if (!Carrying && Near(crate, pos))
        {
            DialogueBox.Get().RequestPrompt("E -- взять снаряд");
            if (Input.GetKeyDown(KeyBindings.Map(KeyCode.E))) PickShell();
        }
        else if (Carrying && Near(cannon, pos))
        {
            DialogueBox.Get().RequestPrompt("E -- зарядить пушку");
            if (Input.GetKeyDown(KeyBindings.Map(KeyCode.E))) LoadShell();
        }
    }

    private static bool NearPoint(Vector3 a, Vector3 b, float r)
    {
        Vector3 d = a - b;
        d.y = 0f;
        return d.magnitude < r;
    }

    // Шанс поскользнуться, наступив в лужу на скорости speed: стоя -- никогда, шагом -- walkChance, бегом -- runChance
    public static float SlipChance(float speed, float walkSpeed, float runSpeed, float walkChance, float runChance)
    {
        if (speed < 0.5f) return 0f;
        if (speed <= walkSpeed) return walkChance * Mathf.Clamp01(speed / Mathf.Max(0.01f, walkSpeed));
        return Mathf.Lerp(walkChance, runChance, Mathf.InverseLerp(walkSpeed, runSpeed, speed));
    }

    // Зашёл в лужу со снарядом -- бросаем кубик (один раз на лужу)
    private void CheckSlip(Vector3 pos)
    {
        int now = -1;
        if (mud != null) now = mud.Find(pos);
        else if (puddles != null)
            for (int i = 0; i < puddles.Length; i++)
                if (NearPoint(puddles[i], pos, puddleRadius)) { now = i; break; }
        if (now >= 0 && now != inPuddle)
        {
            Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
            float speed = new Vector2(v.x, v.z).magnitude;
            float walk = movement != null ? movement.walkSpeed : 4f, run = movement != null ? movement.sprintSpeed : 7f;
            bool running = movement != null && movement.state == KnightMovement.MovementState.sprinting;
            float chance = running ? slipChanceRun : SlipChance(Mathf.Max(speed, walk), walk, run, slipChanceWalk, slipChanceRun);   // вошёл в лужу -- не медленнее шага
            if (UnityEngine.Random.value < chance) Slip(pos, flip: true);
        }
        inPuddle = now;
        if (!Carrying || casings == null) return;
        Transform c = casings.NearestLying(pos, 0.55f);
        if (c != null && c != onCasing)
        {
            Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
            bool running = movement != null && movement.state == KnightMovement.MovementState.sprinting;
            float walk = movement != null ? movement.walkSpeed : 4f, run = movement != null ? movement.sprintSpeed : 7f;
            float chance = running ? tripChanceRun : SlipChance(Mathf.Max(new Vector2(v.x, v.z).magnitude, walk), walk, run, tripChanceWalk, tripChanceRun);
            if (UnityEngine.Random.value < chance) Slip(pos, "Поскользнулся на гильзе");
        }
        onCasing = c;
    }

    // Гильза упала: рядом с игроком -- по каске (со снарядом в руках -- выронил)
    private void OnCasingLanded(Vector3 at)
    {
        if (Now == State.Idle || Now == State.Over) return;
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        Vector3 pos = p.transform.root.position;
        if (!NearPoint(at, pos, casingHitRadius)) return;
        CameraBob.Shake(0.45f);
        if (Carrying && Now == State.Playing) Slip(pos, "Гильза по каске!");
        else ScreenCaption.Show("Бдзынь! Гильза по каске.", 1.5f, new Color(1f, 0.8f, 0.5f));
    }

    // Поскользнулся: камера клюёт вниз (в луже -- кувыркается), снаряд вылетает из рук и катится по земле
    public void Slip(Vector3 pos, string why = "Лужа", bool flip = false)
    {
        if (!Carrying) return;
        Carrying = false;
        Slips++;
        SetShell(false);
        slipUntil = Time.time + 0.9f;
        Camera cam = FurryEnemy.ViewCamera();
        Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        dropped = MakeDroppedShell(pos + fwd * 0.9f + Vector3.up * 0.9f);
        var rb = dropped.GetComponent<Rigidbody>();
        rb.linearVelocity = fwd * 3.5f + Vector3.up * 1.5f;
        rb.angularVelocity = UnityEngine.Random.onUnitSphere * 6f;
        CameraBob.Shake(0.55f);
        if (flip) StartCoroutine(Somersault());
        else if (pov != null) pov.AddRecoil(-12f, UnityEngine.Random.Range(-6f, 6f));   // клюнул носом
        if (body != null) body.linearVelocity = Vector3.zero;
        if (slipSound != null) sfx.PlayOneShot(slipSound);
        ScreenCaption.Show(why, 1.8f, new Color(1f, 0.7f, 0.4f));
    }

    // Кувырок через голову: камера проворачивается на 360° вперёд (CameraPOV.Flip), пока лежим в грязи
    private IEnumerator Somersault()
    {
        if (pov == null) yield break;
        Flipping = true;
        slipUntil = Mathf.Max(slipUntil, Time.time + flipTime + 0.2f);
        for (float t = 0f; t < 1f && Flipping; t += Time.deltaTime / Mathf.Max(0.05f, flipTime))
        {
            float k = t * t * (3f - 2f * t);
            pov.Flip = k * 360f;
            yield return null;
        }
        pov.Flip = 0f;
        if (!Flipping) yield break;                          // прервали (ушли с поля)
        Flipping = false;
        CameraBob.Shake(0.3f);                               // шлёпнулся
    }

    private void StopFlip()
    {
        if (pov != null) pov.Flip = 0f;
        Flipping = false;
    }

    private void ClearDropped()
    {
        if (dropped != null) Destroy(dropped);
        if (arrow != null) Destroy(arrow);
        dropped = arrow = null;
    }

    public void PickDropped()
    {
        if (Now != State.Playing || Carrying || dropped == null) return;
        ClearDropped();
        Carrying = true;
        SetShell(true);
        if (loadSound != null) sfx.PlayOneShot(loadSound, 0.35f);
    }

    // Выроненный снаряд: та же модель, что в руках (BuildShell), с физикой; над ним -- красная стрелка
    private GameObject MakeDroppedShell(Vector3 at)
    {
        if (arrow != null) Destroy(arrow);
        var go = new GameObject("DroppedShell");
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
        BuildShell(go.transform);
        var col = go.AddComponent<CapsuleCollider>();
        col.direction = 1;
        col.center = new Vector3(0f, 0.045f, 0f);
        col.height = 0.53f;
        col.radius = 0.08f;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 8f;
        rb.linearDamping = 0.6f;
        rb.angularDamping = 1.2f;
        if (arrowMaterial != null)
        {
            arrow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            arrow.name = "DropArrow";
            Destroy(arrow.GetComponent<Collider>());
            arrow.transform.localScale = new Vector3(0.45f, 0.56f, 1f);
            var r = arrow.GetComponent<MeshRenderer>();
            r.sharedMaterial = arrowMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PlaceArrow();
        }
        return go;
    }

    // Стрелка висит над снарядом, покачивается и поворачивается к камере
    private void PlaceArrow()
    {
        if (arrow == null || dropped == null) return;
        arrow.transform.position = dropped.transform.position + Vector3.up * (0.9f + Mathf.Sin(Time.time * 5f) * 0.12f);
        Camera cam = FurryEnemy.ViewCamera();
        if (cam == null) return;
        Vector3 d = Vector3.ProjectOnPlane(arrow.transform.position - cam.transform.position, Vector3.up);
        if (d.sqrMagnitude > 0.0001f) arrow.transform.rotation = Quaternion.LookRotation(d);
    }

    private bool Near(Transform t, Vector3 pos)
    {
        if (t == null) return false;
        Vector3 d = t.position - pos;
        d.y = 0f;
        return d.magnitude < reach;
    }

    public void PickShell()
    {
        if (Now != State.Playing || Carrying) return;
        ClearDropped();                                      // новый из ящика -- старый ларперы подберут
        Carrying = true;
        SetShell(true);
        if (loadSound != null) sfx.PlayOneShot(loadSound, 0.35f);
    }

    // Снаряд -- в казённик, затем блокнот с наводкой
    public void LoadShell()
    {
        if (Now != State.Playing || !Carrying) return;
        Carrying = false;
        SetShell(false);
        Now = State.Aiming;
        if (loadSound != null) sfx.PlayOneShot(loadSound);
        if (movement != null) movement.enabled = false;           // подкат кончается сразу (KnightMovement.OnDisable)
        Halt();
        PlayerInputLock.Locked = true;
        TimingNotebook.Open(notebook, pencil, OnAimed, ringTolerance, ringMinTime, ringMaxTime);
    }

    // Подошёл к пушке на бегу или в подкате -- встаёт как вкопанный: без этого Rigidbody по инерции катится дальше,
    // пока идёт наводка (скрипт движения выключен -- торможения нет). Падение не трогаем -- только по горизонтали.
    private void Halt()
    {
        if (body == null) return;
        body.linearVelocity = new Vector3(0f, Mathf.Min(0f, body.linearVelocity.y), 0f);
        body.angularVelocity = Vector3.zero;
    }

    private void OnAimed(bool correct)
    {
        PlayerInputLock.Locked = false;
        if (movement != null) movement.enabled = true;
        if (Now != State.Aiming) return;
        StartCoroutine(Fire(correct));
    }

    // Очки: попадание +1, промах -1, не ниже нуля
    public static int NextScore(int score, bool hit) => hit ? score + 1 : Mathf.Max(0, score - 1);

    // Сколько накрыло -- по донесению: не меньше 36 (на записи -- вся толпа), но и не меньше, чем убило на самом деле
    public static int ReportedKills(int killed, float roll) => Mathf.Max(killed, 36 + Mathf.FloorToInt(Mathf.Clamp01(roll) * 0.999f * 28f));

    // Текст телеграммы
    public static string Telegram(int covered) => $"ПОПАДАНИЕ ТЧК НАКРЫТО ВРАГОВ {covered} ТЧК";

    private IEnumerator Fire(bool correct)
    {
        Now = State.Firing;
        while (InFlight) yield return null;                  // прошлый снаряд ещё не долетел -- ждём
        yield return new WaitForSeconds(0.4f);
        LastShotHit = correct;
        Vector3 m = muzzle != null ? muzzle.position : (cannon != null ? cannon.position + Vector3.up : transform.position);
        Shot(m, fireSound, sfx);
        CameraBob.Shake(fireShake);
        if (pov != null) pov.AddRecoil(4f, UnityEngine.Random.Range(-1.5f, 1.5f));
        StartCoroutine(Recoil());
        InFlight = true;
        StartCoroutine(Flight(correct));
        yield return new WaitForSeconds(reloadDelay);        // через 3 с -- можно нести следующий
        if (Now == State.Firing) Now = State.Playing;
    }

    // Полёт и разрыв: дрон летит над мостом и смотрит на армию, снаряд падает сверху; очки, лента
    private IEnumerator Flight(bool correct)
    {
        Vector3 target = army != null ? army.Center : Vector3.zero;
        float deck = army != null ? army.deckY : 0f;
        Vector3 impact;
        if (correct)
            impact = target + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f));
        else
        {
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;           // мимо моста -- в пропасть, сбоку
            impact = new Vector3(target.x + UnityEngine.Random.Range(-14f, 10f), deck - UnityEngine.Random.Range(6f, 16f),
                                 side * UnityEngine.Random.Range(12f, 20f));
        }
        impact.y = correct ? deck : impact.y;
        LastImpact = impact;
        if (crowd != null) crowd.Show(true);
        DroneFeed feed = DroneFeed.Create();
        // промах -- дрон с той же стороны моста, что и место падения (иначе разрыв внизу закрыт настилом)
        Vector3 off = droneOffset;                           // дрон -- перед строем (строй смотрит по army.facing)
        if (army != null) off.x = Mathf.Abs(off.x) * Mathf.Sign(army.facing);
        feed.Show(Vector3.Lerp(target, impact, 0.5f) + Vector3.up, correct ? off : new Vector3(off.x, off.y, Mathf.Sign(impact.z) * Mathf.Abs(off.z)) * 1.25f);
        GameObject shell = MakeFlyingShell();
        // летит со стороны батареи (она к югу от моста, -Z)
        Vector3 toBattery = Vector3.ProjectOnPlane(transform.position - impact, Vector3.up).normalized;
        if (toBattery.sqrMagnitude < 0.01f) toBattery = Vector3.back;
        Vector3 from = impact + toBattery * 55f + Vector3.up * 70f;
        float t0 = Time.time;
        while (Time.time - t0 < flightTime)
        {
            float k = (Time.time - t0) / flightTime;
            if (shell != null) shell.transform.position = Vector3.Lerp(from, impact, k * k);
            yield return null;
        }
        if (shell != null) Destroy(shell);

        ExplosionFx.Spawn(explosion, impact, correct ? 8f : 10f, 16f, Color.white, feed.Cam, 2f);
        if (blastSound != null) sfx.PlayOneShot(blastSound, 0.8f);
        feed.Shake(1f);
        Score = NextScore(Score, correct);
        if (correct)
        {
            int killed = army != null ? army.KillAround(impact, hitRadius) : 0;
            if (crowd != null) killed += crowd.Blast(impact, hitRadius * 1.4f);
            Hits++;
            Reported = ReportedKills(killed, UnityEngine.Random.value);
            TelegraphTape.Print(Telegram(Reported), tapePaper, morse, tapeTime, tapeHold);
        }
        else
        {
            Misses++;
            ScreenCaption.Show($"Мимо! Ошибка в наводке.  Минус очко: {Score}/{shotsNeeded}", 3f, new Color(1f, 0.45f, 0.35f));
        }
        if (ShotCounter.Instance != null) ShotCounter.Instance.Set(Score, correct);
        bool won = Score >= shotsNeeded;
        if (won) Now = State.Over;                           // больше не носим -- дослушать ленту и на мост
        yield return new WaitForSeconds(2.6f);
        HideFeed();
        InFlight = false;
        if (won)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, tapeTime + tapeHold - 2.6f));
            End(true);
            yield break;
        }
        if (maxMisses > 0 && Misses >= maxMisses)
        {
            End(false);
            yield break;
        }
        if (army != null && army.Alive < reinforceBelow) army.Reinforce(reinforceCount);
    }

    private void HideFeed()
    {
        if (DroneFeed.Instance != null) DroneFeed.Instance.Hide();
        if (crowd != null) crowd.Show(false);
    }

    private void End(bool won)
    {
        Now = State.Over;
        StopAllCoroutines();
        StopFlip();
        InFlight = false;
        if (mud != null) mud.running = false;
        if (casings != null) casings.raining = false;
        HideFeed();
        SetShell(false);
        ClearDropped();
        if (TimingNotebook.Current != null) Destroy(TimingNotebook.Current.gameObject);
        PlayerInputLock.Locked = false;
        if (movement != null) movement.enabled = true;
        if (won)
        {
            ScreenCaption.Show($"Батарея своё отстреляла! Очков: {Score}/{shotsNeeded}", 4f, new Color(0.6f, 1f, 0.5f));
            StartCoroutine(After(2.5f, () => Finished?.Invoke(true)));
            return;
        }
        music.Stop();
        ScreenCaption.Show($"Промахов: {Misses} -- армия скелетов цела... Ещё раз!", 4f, new Color(1f, 0.45f, 0.35f));
        Finished?.Invoke(false);
        StartCoroutine(After(3f, () => ScreenFade.Run(Begin)));
    }

    private IEnumerator After(float seconds, Action then)
    {
        yield return new WaitForSeconds(seconds);
        then();
    }

    // Пушка (своя или соседняя) стреляет: пламя, дым, звук
    public void Shot(Vector3 at, AudioClip clip, AudioSource source)
    {
        ExplosionFx.Spawn(explosion, at, 2.2f, 34f, new Color(1f, 0.95f, 0.8f), null, 1.5f);
        ExplosionFx.Spawn(explosion, at + Vector3.up * 0.6f, 4f, 7f, new Color(0.55f, 0.53f, 0.5f, 0.85f), null, 0f, 9);
        if (clip != null && source != null) source.PlayOneShot(clip);
    }

    private IEnumerator Recoil()
    {
        if (cannon == null) yield break;
        Vector3 back = cannonHome - (cannon.parent != null ? cannon.parent.InverseTransformDirection(cannon.forward) : cannon.forward) * 0.5f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.9f;
            float k = t < 0.1f ? t / 0.1f : 1f - (t - 0.1f) / 0.9f;
            cannon.localPosition = Vector3.Lerp(cannonHome, back, Mathf.Clamp01(k));
            yield return null;
        }
        cannon.localPosition = cannonHome;
    }

    private GameObject MakeFlyingShell()
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = "FlyingShell";
        Destroy(s.GetComponent<Collider>());
        s.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
        if (shellMaterial != null) s.GetComponent<Renderer>().sharedMaterial = shellMaterial;
        return s;
    }

    // Снаряд в руках солдата: обеими руками перед собой, внизу кадра (рукава хаки, ладони), качается в такт шагам
    private void SetShell(bool on)
    {
        if (on && shellInHand == null)
        {
            Camera cam = FurryEnemy.ViewCamera();
            if (cam == null) return;
            shellInHand = new GameObject("ShellInHands");
            shellInHand.transform.SetParent(cam.transform, false);
            handsRoot = shellInHand.transform;
            handsRest = new Vector3(0.02f, -0.19f, 0.6f);         // в кадре: низ кадра на 0.6 м -- около -0.33 м
            handsRoot.localPosition = handsRest;
            handsRoot.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Material khaki = Tint(new Color(0.36f, 0.38f, 0.22f)), skin = Tint(new Color(0.93f, 0.74f, 0.6f));
            // снаряд лежит поперёк, носиком влево-вперёд
            var shell = new GameObject("Shell").transform;
            shell.SetParent(handsRoot, false);
            shell.localRotation = Quaternion.Euler(0f, 20f, 90f);
            BuildShell(shell);
            // руки: рукав от края кадра, ладонь под снарядом
            foreach (float side in new[] { -1f, 1f })
            {
                var arm = new GameObject(side < 0f ? "ArmL" : "ArmR").transform;
                arm.SetParent(handsRoot, false);
                arm.localPosition = new Vector3(side * 0.14f, -0.07f, 0.02f);
                arm.localRotation = Quaternion.Euler(55f, side * -30f, 0f);          // рукав уходит вниз-назад, к углу кадра
                Part(PrimitiveType.Capsule, arm, new Vector3(0f, -0.26f, 0f), new Vector3(0.1f, 0.24f, 0.1f), khaki);
                Part(PrimitiveType.Sphere, arm, new Vector3(0f, 0.01f, 0f), new Vector3(0.085f, 0.06f, 0.1f), skin);
            }
            foreach (Renderer r in shellInHand.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (shellInHand != null) shellInHand.SetActive(on);
    }

    // Снаряд (общий для рук и земли): латунная гильза-цилиндр, носик, ободок; длинная ось -- Y
    private void BuildShell(Transform shell)
    {
        Part(PrimitiveType.Cylinder, shell, Vector3.zero, new Vector3(0.15f, 0.21f, 0.15f), shellMaterial);
        Part(PrimitiveType.Sphere, shell, new Vector3(0f, 0.21f, 0f), new Vector3(0.15f, 0.2f, 0.15f), shellMaterial);
        Part(PrimitiveType.Cylinder, shell, new Vector3(0f, -0.21f, 0f), new Vector3(0.165f, 0.015f, 0.165f), Tint(new Color(0.55f, 0.4f, 0.18f)));
    }

    private static void Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
    }

    private readonly System.Collections.Generic.Dictionary<Color, Material> tints = new System.Collections.Generic.Dictionary<Color, Material>();

    private Material Tint(Color c)
    {
        if (tints.TryGetValue(c, out Material m) && m != null) return m;
        m = shellMaterial != null ? new Material(shellMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
        tints[c] = m;
        return m;
    }

    // Руки со снарядом качаются в такт шагам (быстрее и сильнее на бегу)
    void LateUpdate()
    {
        PlaceArrow();
        if (handsRoot == null || !handsRoot.gameObject.activeSelf) return;
        Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
        float speed = new Vector2(v.x, v.z).magnitude;
        float k = Mathf.Clamp01(speed / 6f);
        float t = Time.time * (6f + 4f * k);
        handsRoot.localPosition = handsRest + new Vector3(Mathf.Sin(t) * 0.025f, -Mathf.Abs(Mathf.Cos(t)) * 0.03f, 0f) * k;
    }

    void OnDisable()
    {
        LevelMusic.Hush(this, false);
    }
}
