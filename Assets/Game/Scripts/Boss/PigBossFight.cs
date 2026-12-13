using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Бой с мистером Есением Свинтусом в библиотеке за дверью лабиринта (запускает BossArena, когда игрок вошёл).
//  1. Посадка (кат-сцена): ковёр-самолёт подлетает, камера сбоку, рыцарь запрыгивает на ковёр, ковёр взмывает,
//     камера переходит в глаза рыцаря (дальше тело спрятано, ходьба, оружие и обзор мышью выключены).
//  2. Обучение: «РИТМ-БОЙ!», выезжает дорожка, по очереди вспыхивают D F J K, четыре пробные ноты (без урона),
//     отсчёт 3-2-1 -- и только тогда песня.
//  3. Ритм-бой под песню (PigRhythm, ноты -- из песни, их кладёт сюда BoomboxLevelTool): ковёр летит за Свинтусом,
//     тот носится по арене, сносит всё (Breakable) и оставляет след из взрывов. Попал в такт -- удар по Свинтусу
//     (noteDamage, точнее -- сильнее), промах -- взрыв у ковра и минус здоровье. Песня кончилась, а он жив --
//     сначала. Здоровье игрока кончилось -- бой прерывается, дальше экран смерти.
//  4. Осталось меньше finaleAt -- замедление, Свинтус набрасывается и зависает перед ковром; из-за края выпрыгивает
//     йога-лимон (спрайт прямо на арене): «Йоу, возьми это, чувак!» -- и бросает РПГ-7, тот летит в руки,
//     экран особого предмета (РПГ-7 -- в рюкзак).
//  5. Три QTE (кнопка в кружке, кольцо сжимается -- жать, когда легло): R -- вставить гранату, ПКМ -- прицелиться,
//     ЛКМ -- огонь. Рано, не та минута или не успел -- Свинтус бьёт (punchDamage), этот шаг заново.
//  6. Выстрел: граната летит, Свинтус взрывается и улетает. Победа: надпись, ковёр садится, игрок снова ходит;
//     флаг lvl2_boss_defeated, задание выполнено.
[DefaultExecutionOrder(1000)]
public class PigBossFight : MonoBehaviour
{
    public enum Phase { Waiting, Board, Intro, Rhythm, Lunge, Lemon, Throw, Reveal, Load, Aim, Shoot, Fire, Victory, Done }

    [Header("Сцена")]
    public PigBoss pig;
    public FlyingCarpet carpet;
    public Vector3 carpetStart;                  // где ковёр висит, пока идёт обучение
    public Vector3 boardSpot;                    // куда ковёр подлетает за игроком (низко, перед ним)
    public Bounds flyArea = new Bounds(Vector3.zero, Vector3.one * 20f);   // где может летать ковёр
    public Vector3 landing;                       // куда ковёр садится после победы
    public float seatHeight = 1.05f, followDistance = 10f, followHeight = 3.4f, boardJump = 1.6f;

    [Header("Ритм")]
    public AudioClip song;
    [Range(0f, 1f)] public float songVolume = 0.85f;
    public float[] noteTimes;
    public int[] noteLanes;
    public float approach = 1.35f;               // сколько секунд нота летит по дорожке
    public float latency;                        // поправка на задержку звука, с
    public float firstNoteAfter = 2.5f;          // раньше этого в песне нот нет -- сначала оглядеться
    public float noteDamage = 1.5f;              // во сколько раз сильнее бьёт нота
    public float missDamage = 3f;
    public float finaleAt = 0.06f;
    public bool autoPlay;                        // для проверки: играет сам, всё -- PERFECT

    [Header("Финал")]
    public Texture lemonPicture;
    public Material lemonMaterial;               // йога-лимон на арене (вырезанная картинка)
    [TextArea] public string lemonLine = "Йоу, возьми это, чувак!";
    public GameObject rpgModel;
    public ItemDefinition rpgItem;
    public string rpgTitle = "РПГ-7";
    [TextArea] public string rpgDescription = "Подарок от лимона. Одна граната -- один шанс. Целься в пятачок.";
    public Vector3 rpgHipPosition = new Vector3(0.28f, -0.3f, 0.4f), rpgHipEuler = new Vector3(4f, -7f, 3f);
    public Vector3 rpgAimPosition = new Vector3(0.16f, -0.22f, 0.3f), rpgAimEuler;
    public float qteTime = 1.6f, punchDamage = 15f, aimFov = 38f;
    public bool autoQte;                         // для проверки: жмёт сам, когда кольцо легло

    [Header("Вид")]
    public Texture pigFace, crosshair;
    public Material explosionMaterial;
    public string defeatedFlag = "lvl2_boss_defeated";
    public string musicFixedFlag = "lvl2_music_fixed";   // музыка на втором уровне починена (мир потом меняется)
    public BossExitDoor exitDoor;                        // выезжает из пола после победы -- назад на Lvl2
    public string questId = "lvl2_svintus";

    public const int QteSteps = 3;
    static readonly string[] QteKeys = { "R", "ПКМ", "ЛКМ" };
    static readonly string[] QteTitles = { "ЗАРЯДИ ГРАНАТУ!", "ПРИЦЕЛЬСЯ!", "ОГОНЬ!" };

    public static PigBossFight Current { get; private set; }
    public Phase Now { get; private set; }
    public PigRhythm Rhythm { get; private set; }
    public PigRhythm Practice { get; private set; }
    public PigRhythmUi Ui { get; private set; }
    public float Clock { get; private set; }
    public int Loops { get; private set; }
    public int QteFails { get; private set; }
    public int QteStep => Now == Phase.Load ? 1 : Now == Phase.Aim ? 2 : Now == Phase.Shoot ? 3 : 0;
    public float QteRing { get; private set; } = 1f;
    public bool Won => Now == Phase.Done && won;
    public Vector2 AimPoint { get; private set; }
    public Vector3 CameraPosition => cam != null ? cam.transform.position : Vector3.zero;
    public GameObject HeldRpg => held;
    public Transform Lemon => lemon;
    public bool RocketLoaded { get; private set; }
    public Pose ViewPose { get; private set; }    // куда бой поставил камеру в этом кадре
    private bool hasView;

    private PlayerHealth player;
    private Transform root;
    private Rigidbody rb;
    private KnightAnimator knight;
    private bool rbKinematic, wasLocked, won;
    private Vector3 finaleSpot, finaleVel, playerStart, boardFwd;
    private float rootLift = 0.86f;
    private KnightMovement movement;
    private bool movementWasEnabled;
    private Camera cam;
    private Vector3 camLocalPos;
    private Quaternion camLocalRot, camRot;
    private float camFov;
    private readonly List<Renderer> hidden = new List<Renderer>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private AudioSource music, sfx;
    private float phaseT, basePower, shake, lastNote, qteT, qteWait;
    private bool clockFromSong = true, bodyHidden;
    private Vector3 carpetPos, carpetVel;
    private float bank;
    private GameObject held, thrown;
    private Transform rocket, lemon;
    private Vector3 rocketHome, lemonSpot, lemonFrom;
    private Quaternion rocketHomeRot;
    private float rpgPose;                        // 0 -- у бедра, 1 -- на плече
    private float lemonLeave = -1f;
    private AudioClip click;
    private Vector3 boardCam;                    // откуда камера смотрит на посадку
    private float losTimer, followYaw;           // обход колонн: под каким углом от следа Свинтуса висеть
    private static readonly RaycastHit[] Hits = new RaycastHit[16];
    private static readonly Collider[] Near = new Collider[24];

    static readonly KeyCode[][] LaneKeys =
    {
        new[] { KeyCode.D, KeyCode.LeftArrow }, new[] { KeyCode.F, KeyCode.DownArrow },
        new[] { KeyCode.J, KeyCode.UpArrow }, new[] { KeyCode.K, KeyCode.RightArrow },
    };

    public bool Running => Now != Phase.Waiting && Now != Phase.Done;

    void OnDestroy()
    {
        if (Current == this) { Restore(false); Current = null; }
    }

    // ---------------------------------------------------------------- начало

    public void Begin()
    {
        if (Running || Current != null) return;
        player = PlayerReach.Player;
        if (player == null || player.IsDead) return;
        Current = this;
        won = false;
        hasView = false;
        Loops = 0;
        QteFails = 0;
        RocketLoaded = false;
        root = player.transform.root;
        rb = root.GetComponent<Rigidbody>();
        if (rb != null) { rbKinematic = rb.isKinematic; rb.linearVelocity = Vector3.zero; rb.isKinematic = true; }
        movement = root.GetComponent<KnightMovement>();
        if (movement != null) { movementWasEnabled = movement.enabled; movement.enabled = false; }
        knight = root.GetComponentInChildren<KnightAnimator>();
        wasLocked = PlayerInputLock.Locked;
        PlayerInputLock.Locked = true;
        cam = FurryEnemy.ViewCamera();
        if (cam != null)
        {
            camLocalPos = cam.transform.localPosition;
            camLocalRot = cam.transform.localRotation;
            camRot = cam.transform.rotation;
            camFov = cam.fieldOfView;
            // оружие в руках висит на камере: в кат-сцене (камера сбоку) оно летало бы отдельно от рыцаря
            hidden.Clear();
            foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) { r.enabled = false; hidden.Add(r); }
        }

        BossExplosion.Sheet = explosionMaterial;
        Breakable.ResetCount();
        Ui = PigRhythmUi.Create(pigFace, crosshair);
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c != Ui.Canvas && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace && c.sortingOrder < Ui.Canvas.sortingOrder)
            {
                c.enabled = false;                           // HUD -- спрятать, у боя свой
                hiddenCanvases.Add(c);
            }

        music = gameObject.AddComponent<AudioSource>();
        music.clip = song;
        music.volume = songVolume;
        music.spatialBlend = 0f;
        music.playOnAwake = false;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;

        pig.gameObject.SetActive(true);
        pig.ResetHealth();
        NewChart();
        basePower = pig.maxHealth * (1f - finaleAt) / Mathf.Max(1f, Rhythm.notes.Count * 0.8f);

        // посадка: ковёр прилетает сверху из глубины арены к игроку
        playerStart = root.position;
        rootLift = Mathf.Clamp(playerStart.y - landing.y, 0f, 1.5f);
        boardFwd = boardSpot - playerStart;
        boardFwd.y = 0f;
        boardFwd = boardFwd.sqrMagnitude > 0.01f ? boardFwd.normalized : Vector3.forward;
        carpetPos = boardSpot + boardFwd * 12f + Vector3.up * 7f;
        carpetVel = Vector3.zero;
        if (carpet != null)
        {
            carpet.gameObject.SetActive(true);
            carpet.transform.SetPositionAndRotation(carpetPos, Quaternion.LookRotation(boardFwd));
        }
        boardCam = BoardCamera();
        followYaw = 0f;
        losTimer = 0f;
        bodyHidden = false;
        if (knight != null) knight.showInCutscene = true;       // CameraPosition в Update ставит камеру в голову -- аниматор не должен прятать тело
        SetPhase(Phase.Board);
    }

    private void NewChart()
    {
        var notes = new List<PigRhythm.Note>();
        if (noteTimes != null && noteLanes != null)
            for (int i = 0; i < Mathf.Min(noteTimes.Length, noteLanes.Length); i++)
                if (noteTimes[i] >= firstNoteAfter) notes.Add(new PigRhythm.Note(noteTimes[i], noteLanes[i]));
        Rhythm = new PigRhythm(notes);
        lastNote = notes.Count > 0 ? notes[notes.Count - 1].time : 0f;
        Clock = -0.01f;
        clockFromSong = true;
    }

    private void SetPhase(Phase p)
    {
        Now = p;
        phaseT = 0f;
    }

    private void HideBody()
    {
        if (bodyHidden) return;
        bodyHidden = true;
        if (knight != null) knight.showInCutscene = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
            if (r.enabled) { r.enabled = false; hidden.Add(r); }
    }

    // ---------------------------------------------------------------- кадр

    void Update()
    {
        if (!Running) return;
        float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
        bool unscaled = Now >= Phase.Lemon && Now <= Phase.Shoot || Now == Phase.Victory;
        phaseT += unscaled ? udt : dt;
        if (player == null || player.IsDead) { Abort(); return; }
        // CameraPosition в своём Update возвращает камеру в голову -- вернуть её туда, где её держит бой,
        // чтобы бросок, облачко лимона и прицел в этом кадре считались от настоящего вида
        if (hasView && cam != null) cam.transform.SetPositionAndRotation(ViewPose.position, ViewPose.rotation);
        bool frozen = PauseMenu.IsPaused || SpecialItemReveal.IsOpen;
        if (Now == Phase.Intro) Ui.SetHint(false);
        if (music != null && music.clip != null)
        {
            if (frozen && music.isPlaying) music.Pause();
            else if (!frozen && !music.isPlaying && music.time > 0f && Now != Phase.Victory) music.UnPause();
        }
        shake = Mathf.Max(0f, shake - udt * 2.5f);
        Ui.SetBoss(pig.Fraction);
        Ui.SetPlayer(player.maxHealth > 0f ? player.Health / player.maxHealth : 0f);
        UpdateLemon(udt);

        switch (Now)
        {
            case Phase.Board: if (phaseT >= 4.4f) { HideBody(); SetPhase(Phase.Intro); } break;
            case Phase.Intro: if (!frozen) Intro(dt); break;
            case Phase.Rhythm: if (!frozen) Play(dt); break;
            case Phase.Lunge:
                Ui.SetRhythmVisible(Mathf.MoveTowards(Ui.RhythmAlpha, 0f, udt * 3f));
                if (pig.Mode == PigBoss.State.Hover) BeginLemon();
                break;
            case Phase.Lemon:
                if (phaseT > 2.4f) BeginThrow();
                break;
            case Phase.Throw: Throw(); break;
            case Phase.Load:
            case Phase.Aim:
            case Phase.Shoot:
                if (!frozen) Qte(udt);
                break;
            case Phase.Victory: Victory(); break;
        }
        PoseRpg(udt);
    }

    // Обучение перед песней: что это за бой и какие клавиши
    private void Intro(float dt)
    {
        float t = phaseT, prev = t - dt;
        bool At(float m) => t >= m && prev < m;
        if (At(0.01f)) Ui.Banner("РИТМ-БОЙ!", new Color(1f, 0.45f, 0.75f), 1.6f, "Мистер Есений Свинтус вызывает тебя на ритм-баттл");
        Ui.SetRhythmVisible(Mathf.Clamp01((t - 1.4f) / 0.6f));
        for (int i = 0; i < 4; i++) if (At(2.2f + i * 0.6f)) Ui.Highlight(i);
        if (t >= 2f && t < 8.6f)
            Ui.SetTutorial(t < 4.8f ? "Четыре дорожки -- четыре клавиши: D  F  J  K"
                                    : "Нота доехала до белой линии -- жми клавишу её дорожки!");
        else Ui.SetTutorial("");
        if (At(4.8f))
        {
            var notes = new List<PigRhythm.Note>();
            for (int i = 0; i < 4; i++) notes.Add(new PigRhythm.Note(1.4f + i * 0.6f, i));
            Practice = new PigRhythm(notes);
            Ui.Banner("ПОПРОБУЙ!", new Color(0.4f, 1f, 0.6f), 0.8f);
        }
        if (Practice != null && t >= 4.8f && t < 8.8f)
        {
            float clock = t - 4.8f;
            Keys(Practice, clock, false);
            if (Practice.Tick(clock) > 0) Ui.Judge(PigRhythm.Grade.Miss, -1);
            Ui.Notes(Practice, clock, approach);
            Ui.SetCombo(Practice.Combo);
        }
        if (At(8.8f)) { Ui.Notes(new PigRhythm(new List<PigRhythm.Note>()), 0f, approach); Ui.SetCombo(0); }
        string[] count = { "3", "2", "1" };
        for (int i = 0; i < 3; i++) if (At(9f + i * 0.6f)) Ui.Banner(count[i], Color.white, 0.35f);
        if (t >= 10.8f)
        {
            Ui.Banner("ЖГИ!", new Color(1f, 0.85f, 0.2f), 0.5f);
            Practice = null;
            music.time = 0f;
            music.pitch = 1f;
            music.Play();
            pig.StartRunning();
            SetPhase(Phase.Rhythm);
        }
    }

    // Клавиши дорожек; real -- по-настоящему (урон Свинтусу), иначе пробные ноты
    private void Keys(PigRhythm r, float clock, bool real)
    {
        for (int lane = 0; lane < 4; lane++)
        {
            bool down = false;
            foreach (KeyCode k in LaneKeys[lane]) down |= Input.GetKeyDown(k);
            if (!down) continue;
            Ui.Pressed(lane);
            OnPress(lane, r.Press(lane, clock, out _), real);
        }
        if (autoPlay)
            for (int i = 0; i < r.notes.Count; i++)
            {
                if (r.notes[i].time > clock) break;
                if (r.done[i]) continue;
                PigRhythm.Note n = r.notes[i];
                Ui.Pressed(n.lane);
                OnPress(n.lane, r.Press(n.lane, n.time, out _), real);
            }
    }

    private void Play(float dt)
    {
        Ui.SetRhythmVisible(1f);
        Ui.SetHint(false);                           // клавиши уже показало обучение
        // часы: по самому плееру; если звук не идёт (нет устройства) -- по игровому времени
        Clock += dt * music.pitch;
        if (clockFromSong && music.isPlaying)
        {
            float st = music.time + latency;
            if (st <= 0.001f && Clock > 0.3f) clockFromSong = false;
            else if (Mathf.Abs(st - Clock) > 0.06f) Clock = st;
        }

        Keys(Rhythm, Clock, true);
        int missed = Rhythm.Tick(Clock);
        if (missed > 0)
        {
            Ui.Judge(PigRhythm.Grade.Miss, -1);
            player.TakeDamage(missDamage * missed);
            shake = Mathf.Max(shake, 0.5f);
            if (cam != null)
            {
                Vector3 near = cam.transform.position + cam.transform.forward * 5f + cam.transform.right * Random.Range(-2.5f, 2.5f) + Vector3.down * 2.5f;
                BossExplosion.Spawn(near, 2.6f);
            }
        }
        Ui.Notes(Rhythm, Clock, approach);
        Ui.SetScore(Rhythm.Score);
        Ui.SetCombo(Rhythm.Combo);

        if (pig.Fraction <= finaleAt) { BeginLunge(); return; }
        if (Rhythm.Finished && Clock > lastNote + 1.5f)
        {
            Loops++;
            int score = Rhythm.Score;
            NewChart();
            music.Stop();
            music.time = 0f;
            music.Play();
            Ui.Banner("ЕЩЁ РАЗ!", new Color(1f, 0.4f, 0.4f), 1.2f, "Свинтус ещё держится -- песня сначала");
            Ui.SetScore(score);
        }
    }

    private void OnPress(int lane, PigRhythm.Grade g, bool real)
    {
        if (g == PigRhythm.Grade.None) return;
        Ui.Judge(g, lane);
        if (!real) return;
        pig.Hit(basePower * PigRhythm.Power(g) * noteDamage);
        if (g == PigRhythm.Grade.Perfect || Random.value < 0.5f)
            BossExplosion.Spawn(pig.Center + Random.insideUnitSphere * pig.height * 0.3f - Vector3.up * 1.2f, 1.6f, false);
    }

    // ---------------------------------------------------------------- финал

    private void BeginLunge()
    {
        SetPhase(Phase.Lunge);
        Time.timeScale = 0.35f;
        music.pitch = 0.75f;
        Ui.Banner("СВИНТУС НАБРАСЫВАЕТСЯ!", new Color(1f, 0.25f, 0.25f), 1.6f);
        Ui.SetHint(false);
        // ковёр уходит к краю атриума ближе к себе, Свинтус бросается навстречу вдоль длинной стороны -- всё открыто
        Vector3 mid = flyArea.center;
        bool alongZ = flyArea.size.z >= flyArea.size.x;
        Vector3 axis = alongZ ? Vector3.forward : Vector3.right;
        float ext = alongZ ? flyArea.extents.z : flyArea.extents.x;
        float side = Vector3.Dot(carpetPos - mid, axis) >= 0f ? 1f : -1f;
        finaleSpot = mid + axis * side * ext * 0.6f;
        finaleSpot.y = flyArea.min.y + 1.4f;
        finaleVel = Vector3.zero;
        Vector3 eye = finaleSpot + Vector3.up * seatHeight;
        pig.Lunge(eye - axis * side * 7f - Vector3.up * (pig.height * 0.55f), 0.6f);
    }

    // Лимон выпрыгивает справа от Свинтуса, крутясь, и говорит
    private void BeginLemon()
    {
        SetPhase(Phase.Lemon);
        Time.timeScale = 0.05f;
        music.pitch = 0.55f;
        Vector3 eye = finaleSpot + Vector3.up * seatHeight;
        Vector3 fwd = pig.Center - eye;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        lemonSpot = eye + fwd * 4.2f + right * 2.6f - Vector3.up * 0.9f;
        lemonFrom = lemonSpot - Vector3.up * 5f;
        lemonLeave = -1f;
        if (lemon == null)
        {
            Material m = lemonMaterial;
            if (m == null && lemonPicture is Texture2D lt) m = BossFx.Cutout("BossLemon", lt);
            lemon = BossFx.QuadObject("Yoga Lemon", m).transform;
            float aspect = lemonPicture != null ? lemonPicture.width / (float)lemonPicture.height : 0.72f;
            lemon.localScale = new Vector3(2.2f * aspect, 2.2f, 1f);
        }
        lemon.gameObject.SetActive(true);
        lemon.position = lemonFrom;
    }

    // Лимон бросает РПГ-7: летит по дуге, кувыркаясь, прямо в руки
    private void BeginThrow()
    {
        SetPhase(Phase.Throw);
        if (rpgModel == null || cam == null) { BeginReveal(); return; }
        thrown = Instantiate(rpgModel, lemon.position + Vector3.up * 0.3f, Random.rotation);
        thrown.name = "ThrownRPG7";
        foreach (Collider col in thrown.GetComponentsInChildren<Collider>()) Destroy(col);
    }

    private void Throw()
    {
        if (thrown == null) { BeginReveal(); return; }
        float k = Mathf.Clamp01(phaseT / 0.9f);
        Vector3 from = lemonSpot + Vector3.up * 0.7f;
        Vector3 to = cam.transform.position + cam.transform.forward * 0.9f - Vector3.up * 0.25f;
        thrown.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.5f;
        thrown.transform.rotation = Quaternion.Euler(k * 620f, k * 380f, k * 150f);
        if (k >= 1f)
        {
            Destroy(thrown);
            thrown = null;
            BeginReveal();
        }
    }

    private void BeginReveal()
    {
        SetPhase(Phase.Reveal);
        if (rpgModel == null) { OnRpgAccepted(); return; }
        SpecialItemReveal.Show(rpgModel, rpgTitle, rpgDescription, OnRpgAccepted, new Color(1f, 0.55f, 0.15f));
    }

    private void OnRpgAccepted()
    {
        if (rpgItem != null && root != null)
        {
            Inventory inv = root.GetComponentInChildren<Inventory>();
            if (inv != null) inv.Add(rpgItem, 1);
        }
        lemonLeave = 0f;
        if (rpgModel != null && cam != null)
        {
            held = Instantiate(rpgModel, cam.transform);
            held.name = "HeldRPG7";
            rpgPose = 0f;
            foreach (Collider col in held.GetComponentsInChildren<Collider>()) Destroy(col);
            foreach (Renderer r in held.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rocket = held.transform.Find("Rocket");
            if (rocket != null)
            {
                rocketHome = rocket.localPosition;
                rocketHomeRot = rocket.localRotation;
                rocket.localPosition = rocketHome + new Vector3(-0.3f, -0.2f, 0.45f);       // граната в руке, перед трубой
                rocket.localRotation = rocketHomeRot * Quaternion.Euler(0f, -25f, 15f);
            }
            PoseRpg(1f);
        }
        BeginQte(Phase.Load);
    }

    // ---------------------------------------------------------------- QTE

    private void BeginQte(Phase step)
    {
        SetPhase(step);
        qteT = -0.45f;                 // кнопка уже видна, кольцо -- через миг
        qteWait = 0f;
        QteRing = 1f;
    }

    private void Qte(float udt)
    {
        int i = QteStep - 1;
        if (qteWait > 0f)                                       // пауза после удара или после удачи
        {
            qteWait -= udt;
            Ui.Qte(false);
            if (qteWait <= 0f) BeginQte(Now);
            return;
        }
        qteT += udt;
        QteRing = qteT < 0f ? 1f : Mathf.Clamp01(1f - qteT / qteTime);
        bool hot = qteT >= 0f && QteRing >= 0.12f && QteRing <= 0.28f;
        Ui.Qte(true, QteKeys[i], QteTitles[i], i + 1, QteSteps, qteT < 0f ? -1f : QteRing, hot);
        if (Now == Phase.Shoot) AimCrosshair();

        bool pressed = Now == Phase.Load ? Input.GetKeyDown(KeyBindings.Map(KeyCode.R))
                     : Now == Phase.Aim ? Input.GetKeyDown(KeyBindings.Map(KeyCode.Mouse1))
                     : Input.GetKeyDown(KeyBindings.Map(KeyCode.Mouse0));
        if (autoQte && qteT >= 0f && QteRing <= 0.2f) pressed = true;
        if (pressed && hot) { QteDone(); return; }
        if (pressed && qteT < 0f) return;                       // кольца ещё нет -- не считается
        if (pressed) { Punch("МИМО!"); return; }
        if (qteT >= qteTime) Punch("НЕ УСПЕЛ!");
    }

    // Прицел сходится на Свинтусе вместе с кольцом: кольцо легло -- прицел на нём
    private void AimCrosshair()
    {
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(pig.Center);
        Vector2 center = new Vector2(sp.x, sp.y);
        float h = Screen.height, t = Time.unscaledTime;
        float amp = Mathf.Clamp01(Mathf.Abs(QteRing - 0.2f) / 0.8f) * 1.3f;
        AimPoint = center + new Vector2(Mathf.Sin(t * 2.3f + 0.6f) * h * 0.24f, Mathf.Sin(t * 3.7f) * h * 0.15f) * amp;
        Ui.Aim(true, AimPoint);
    }

    private void QteDone()
    {
        Ui.Qte(false);
        if (click == null) click = Click();
        sfx.PlayOneShot(click, 0.9f);
        switch (Now)
        {
            case Phase.Load:
                RocketLoaded = true;
                StartCoroutine(LoadRocket());
                Ui.Banner("ЗАРЯЖЕНО!", new Color(0.5f, 1f, 0.5f), 0.5f);
                SetPhase(Phase.Aim);
                qteWait = 0.55f;
                break;
            case Phase.Aim:
                Ui.Banner("НА ПРИЦЕЛЕ!", new Color(0.5f, 1f, 0.5f), 0.5f);
                SetPhase(Phase.Shoot);
                qteWait = 0.55f;
                break;
            default:
                Fire();
                break;
        }
    }

    private IEnumerator LoadRocket()
    {
        if (rocket == null) yield break;
        Vector3 p0 = rocket.localPosition;
        Quaternion r0 = rocket.localRotation;
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            if (rocket == null || rocket.parent == null) yield break;
            float k = t / 0.3f;
            rocket.localPosition = Vector3.Lerp(p0, rocketHome, k * k);
            rocket.localRotation = Quaternion.Slerp(r0, rocketHomeRot, k);
            yield return null;
        }
        if (rocket != null && rocket.parent != null) { rocket.localPosition = rocketHome; rocket.localRotation = rocketHomeRot; }
    }

    // РПГ у бедра (до прицеливания) или на плече; камера на прицеливании приближает
    private void PoseRpg(float udt)
    {
        if (held == null || Now == Phase.Victory) return;
        float target = Now == Phase.Shoot || Now == Phase.Fire ? 1f : 0f;
        rpgPose = Mathf.MoveTowards(rpgPose, target, udt * 3f);
        float k = rpgPose * rpgPose * (3f - 2f * rpgPose);
        held.transform.localPosition = Vector3.Lerp(rpgHipPosition, rpgAimPosition, k);
        held.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(rpgHipEuler), Quaternion.Euler(rpgAimEuler), k);
        if (cam != null && Now != Phase.Victory) cam.fieldOfView = Mathf.Lerp(camFov, aimFov, k);
    }

    private void Punch(string what)
    {
        QteFails++;
        Ui.Qte(false);
        Ui.Aim(false, Vector2.zero);
        player.TakeDamage(punchDamage);
        shake = 1f;
        Ui.Flash(new Color(1f, 0f, 0f), 0.6f);
        Ui.Banner(what, new Color(1f, 0.3f, 0.3f), 0.8f, "Свинтус врезал тебе. Ещё раз!");
        qteWait = 1f;
    }

    private void Fire()
    {
        SetPhase(Phase.Fire);
        Ui.Aim(false, Vector2.zero);
        StartCoroutine(Rocket());
    }

    private IEnumerator Rocket()
    {
        Time.timeScale = 0.5f;
        shake = 0.6f;
        Vector3 start = rocket != null ? rocket.position : (cam != null ? cam.transform.position : carpetPos);
        if (rocket != null) rocket.SetParent(null, true);
        Vector3 end = pig.Center;
        float t = 0f, puff = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            Vector3 p = Vector3.Lerp(start, end, t / 0.35f);
            if (rocket != null)
            {
                rocket.position = p;
                rocket.rotation = Quaternion.LookRotation(end - start);          // у префаба дуло -- +Z
            }
            puff += Time.deltaTime;
            if (puff > 0.03f) { puff = 0f; BossExplosion.Spawn(p - Vector3.up * 0.3f, 0.7f, false); }
            yield return null;
        }
        if (rocket != null) Destroy(rocket.gameObject);
        Time.timeScale = 1f;
        Ui.Flash(Color.white, 1f);
        shake = 1.6f;
        pig.Die(cam != null ? cam.transform.position : carpetPos);
        for (int i = 0; i < 8; i++)
        {
            BossExplosion.Spawn(end + Random.insideUnitSphere * 2.5f - Vector3.up * 3f, Random.Range(6f, 10f), i % 2 == 0);
            yield return new WaitForSeconds(0.09f);
        }
        won = true;
        SetPhase(Phase.Victory);
        Ui.Banner("СВИНТУС ПОВЕРЖЕН!", new Color(1f, 0.82f, 0.25f), 3.4f,
                  "Счёт: " + Rhythm.Score.ToString("N0") + "   ·   Макс. серия: " + Rhythm.MaxCombo);
    }

    private void Victory()
    {
        music.pitch = Mathf.MoveTowards(music.pitch, 1f, Time.unscaledDeltaTime);
        music.volume = Mathf.Max(0f, songVolume * (1f - phaseT / 4f));
        if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, camFov, Time.unscaledDeltaTime * 3f);
        if (held != null && phaseT > 1f)
            held.transform.localPosition = Vector3.Lerp(held.transform.localPosition, rpgHipPosition + Vector3.down * 0.8f, Time.unscaledDeltaTime * 2f);
        if (phaseT >= 4.2f && phaseT < 6.5f)
            carpetPos = Vector3.Lerp(carpetPos, landing, Time.unscaledDeltaTime * 2f);
        if (phaseT >= 6.5f) Finish();
    }

    private void Finish()
    {
        GameFlags.Set(defeatedFlag);
        GameFlags.Set(musicFixedFlag);
        QuestKeys.Add(CorridorReturn.DefaultDoneKey);         // задание второго уровня: кот в коридоре пропустит к двери
        if (!string.IsNullOrEmpty(questId)) QuestLog.Current.SetStatus(questId, QuestStatus.Completed);
        carpetPos = landing;
        Restore(true);
        SetPhase(Phase.Done);
        if (Current == this) Current = null;
        if (carpet != null) carpet.landed = true;
        Debris.ClearAround(landing, 2.2f);                     // ковёр ложится на чистый пол
        if (exitDoor != null) exitDoor.Rise();
        ScreenCaption.Show("Свинтус повержен! РПГ-7 -- в рюкзаке.", 4f, new Color(1f, 0.85f, 0.35f));
    }

    // Игрок погиб: бой прерывается (экран смерти перезапустит уровень)
    private void Abort()
    {
        Restore(false);
        SetPhase(Phase.Done);
        if (Current == this) Current = null;
    }

    private void Restore(bool landed)
    {
        Time.timeScale = 1f;
        if (music != null) music.Stop();
        if (Ui != null) Destroy(Ui.gameObject);
        Ui = null;
        if (held != null) Destroy(held);
        held = null;
        if (thrown != null) Destroy(thrown);
        if (rocket != null) Destroy(rocket.gameObject);
        if (lemon != null) lemon.gameObject.SetActive(false);
        if (knight != null) { knight.forceAirborne = false; knight.showInCutscene = false; }
        foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
        bodyHidden = false;
        foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
        hiddenCanvases.Clear();
        if (root != null)
        {
            if (landed)
            {
                Vector3 p = landing + Vector3.up * (rootLift + 0.05f);    // на пол по росту, а не по пояс в нём
                root.position = p;
                if (rb != null) rb.position = p;
            }
            if (rb != null) { rb.isKinematic = rbKinematic; rb.linearVelocity = Vector3.zero; }
        }
        if (movement != null && movementWasEnabled) movement.enabled = true;
        PlayerInputLock.Locked = wasLocked;
        if (cam != null)
        {
            cam.transform.localPosition = camLocalPos;
            cam.transform.localRotation = camLocalRot;
            cam.fieldOfView = camFov > 1f ? camFov : cam.fieldOfView;
        }
        if (carpet != null && landed)
            carpet.transform.SetPositionAndRotation(landing + Vector3.up * 0.05f, Quaternion.Euler(0f, carpet.transform.eulerAngles.y, 0f));
    }

    // ---------------------------------------------------------------- лимон

    private void UpdateLemon(float udt)
    {
        if (lemon == null || !lemon.gameObject.activeSelf) return;
        float t = Now == Phase.Lemon ? phaseT : 9f;
        float rise = Mathf.Clamp01(t / 0.7f);
        float back = 1f + 2.2f * Mathf.Pow(rise - 1f, 3f) + 1.2f * Mathf.Pow(rise - 1f, 2f);     // с перелётом
        Vector3 p = Vector3.LerpUnclamped(lemonFrom, lemonSpot, back) + Vector3.up * Mathf.Sin(Time.unscaledTime * 3f) * 0.08f;
        if (lemonLeave >= 0f)
        {
            lemonLeave += udt;
            p = Vector3.Lerp(lemonSpot, lemonFrom, Mathf.Clamp01(lemonLeave / 0.8f));
            if (lemonLeave > 0.8f) { lemon.gameObject.SetActive(false); Ui.LemonSay(false, "", Vector2.zero); return; }
        }
        lemon.position = p;
        if (cam != null)
        {
            Vector3 look = lemon.position - cam.transform.position;
            look.y = 0f;
            float spin = Now == Phase.Lemon ? (1f - rise) * 720f : 0f;
            if (look.sqrMagnitude > 0.01f) lemon.rotation = Quaternion.LookRotation(look.normalized) * Quaternion.Euler(0f, spin, Mathf.Sin(Time.unscaledTime * 2f) * 6f);
        }
        // облачко: печатает реплику и висит над лимоном
        bool say = (Now == Phase.Lemon && t > 0.6f) || Now == Phase.Throw;
        if (say && cam != null)
        {
            int shown = Mathf.Clamp(Mathf.FloorToInt((t - 0.6f) / 0.8f * lemonLine.Length), 0, lemonLine.Length);
            Vector3 sp = cam.WorldToScreenPoint(lemon.position + Vector3.up * 1.25f);
            Ui.LemonSay(sp.z > 0f, Now == Phase.Throw ? lemonLine : lemonLine.Substring(0, shown), new Vector2(sp.x, sp.y));
        }
        else Ui.LemonSay(false, "", Vector2.zero);
    }

    // ---------------------------------------------------------------- полёт и камера

    void LateUpdate()
    {
        if (!Running || pig == null) return;
        float udt = Time.unscaledDeltaTime, dt = Time.deltaTime;
        if (Now == Phase.Board) { Board(dt); return; }
        if (Now == Phase.Intro || Now == Phase.Rhythm || Now == Phase.Lunge)
        {
            Vector3 dir = pig.Velocity;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1f) { dir = pig.transform.position - carpetPos; dir.y = 0f; }
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Vector3 want = Now == Phase.Intro ? carpetStart : Follow(dir, dt);
            want = flyArea.ClosestPoint(want);
            Vector3 before = carpetPos;
            if (Now == Phase.Lunge) carpetPos = Vector3.SmoothDamp(carpetPos, finaleSpot, ref finaleVel, 0.35f, 60f, Mathf.Max(udt, 1e-4f));
            else carpetPos = KeepClear(Vector3.SmoothDamp(carpetPos, want, ref carpetVel, 0.7f, 30f, Mathf.Max(dt, 1e-4f)));
            Vector3 v = (carpetPos - before) / Mathf.Max(Now == Phase.Lunge ? udt : dt, 1e-4f);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-Vector3.Dot(v, cam != null ? cam.transform.right : Vector3.right) * 1.5f, -15f, 15f), udt * 3f);
        }
        else if (Now >= Phase.Lemon && Now <= Phase.Fire)
        {
            carpetPos = Vector3.SmoothDamp(carpetPos, finaleSpot, ref finaleVel, 0.35f, 60f, Mathf.Max(udt, 1e-4f));
            bank = Mathf.Lerp(bank, 0f, udt * 3f);
        }

        Vector3 look = pig.Center + Vector3.up * 0.4f;
        Vector3 eye = Eye();
        PlaceCarpet(look, eye, udt);
        if (root != null)
        {
            Vector3 rp = carpetPos + Vector3.up * rootLift;
            root.position = rp;
            if (rb != null) rb.position = rp;
        }
        if (cam == null) return;
        Quaternion want2 = Quaternion.LookRotation((look - eye).sqrMagnitude > 0.01f ? look - eye : Vector3.forward);
        if (Now >= Phase.Lemon && Now <= Phase.Fire) want2 = Quaternion.LookRotation(pig.Center - eye);
        camRot = Quaternion.Slerp(camRot, want2, Mathf.Clamp01(udt * 5f));
        Vector3 jitter = shake > 0f ? Random.insideUnitSphere * shake * 0.12f : Vector3.zero;
        ViewPose = new Pose(eye + jitter, camRot * Quaternion.Euler(0f, 0f, bank * 0.4f));
        hasView = true;
        cam.transform.SetPositionAndRotation(ViewPose.position, ViewPose.rotation);
    }

    private Vector3 Eye() => carpetPos + Vector3.up * (seatHeight + Mathf.Sin(Time.time * 2.1f) * 0.06f);

    private void PlaceCarpet(Vector3 look, Vector3 eye, float udt)
    {
        if (carpet == null || Now == Phase.Done) return;
        Vector3 flat = look - eye;
        flat.y = 0f;
        Quaternion yaw = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat.normalized) : carpet.transform.rotation;
        carpet.transform.position = carpetPos + Vector3.up * Mathf.Sin(Time.time * 2.1f) * 0.05f;
        carpet.transform.rotation = Quaternion.Slerp(carpet.transform.rotation, yaw * Quaternion.Euler(0f, 0f, bank), udt * 4f);
    }

    // Кат-сцена посадки: ковёр подлетает, рыцарь прыгает на него (камера сбоку), ковёр взмывает, камера -- в глаза
    private void Board(float dt)
    {
        float t = phaseT;
        // ковёр
        if (t < 2.4f) carpetPos = Vector3.SmoothDamp(carpetPos, boardSpot, ref carpetVel, 0.45f, 40f, Mathf.Max(dt, 1e-4f));
        else if (t < 2.75f) carpetPos = boardSpot - Vector3.up * Mathf.Sin((t - 2.4f) / 0.35f * Mathf.PI) * 0.22f;   // прогнулся под рыцарем
        else carpetPos = Vector3.SmoothDamp(carpetPos, carpetStart, ref carpetVel, 0.6f, 20f, Mathf.Max(dt, 1e-4f));
        if (carpet != null)
        {
            carpet.transform.position = carpetPos;
            Quaternion face = Quaternion.LookRotation(boardFwd) * Quaternion.Euler(0f, 0f, t < 1.5f ? Mathf.Sin(t * 3f) * 8f : 0f);
            carpet.transform.rotation = Quaternion.Slerp(carpet.transform.rotation, face, dt * 4f);
        }
        // рыцарь: стоит, прыгает, едет
        Vector3 seat = carpetPos + Vector3.up * (rootLift + 0.04f);
        Vector3 rp = playerStart;
        bool air = false;
        if (t >= 1.6f && t < 2.4f)
        {
            float k = (t - 1.6f) / 0.8f;
            rp = Vector3.Lerp(playerStart, boardSpot + Vector3.up * (rootLift + 0.04f), k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * boardJump;
            air = true;
        }
        else if (t >= 2.4f) rp = seat;
        if (knight != null) knight.forceAirborne = air;
        if (root != null)
        {
            root.position = rp;
            if (rb != null) rb.position = rp;
            root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(boardFwd), dt * 6f);
        }
        if (cam == null) return;
        // камера: сбоку и чуть сзади, следит за рыцарем; в конце -- перелёт в его глаза
        Vector3 third = boardCam;
        Quaternion thirdRot = Quaternion.LookRotation((rp + boardFwd * 0.6f + Vector3.up * 0.2f) - third);
        Vector3 eye = Eye();
        Quaternion fp = Quaternion.LookRotation(pig.Center + Vector3.up * 0.4f - eye);
        float b = Mathf.Clamp01((t - 3.3f) / 1.1f);
        b = b * b * (3f - 2f * b);
        camRot = Quaternion.Slerp(thirdRot, fp, b);
        ViewPose = new Pose(Vector3.Lerp(third, eye, b), camRot);
        hasView = true;
        cam.transform.SetPositionAndRotation(ViewPose.position, ViewPose.rotation);
        if (b >= 0.92f) HideBody();
    }

    // Камера посадки: сбоку от пути «игрок -> ковёр», с той стороны, где просторнее (у входа -- стены)
    private Vector3 BoardCamera()
    {
        Vector3 mid = (playerStart + boardSpot) * 0.5f;
        mid.y = boardSpot.y + 1f;
        Vector3 side = Vector3.Cross(Vector3.up, boardFwd);
        float best = -1f;
        Vector3 pick = mid + side * 4f;
        foreach (float s in new[] { 1f, -1f })
        {
            Vector3 off = side * s * 4.4f + boardFwd * 0.8f + Vector3.up * 0.7f;
            float d = off.magnitude;
            int n = Physics.SphereCastNonAlloc(mid, 0.3f, off / d, Hits, d, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!Hits[i].transform.IsChildOf(root) && Hits[i].distance > 0f) d = Mathf.Min(d, Hits[i].distance - 0.25f);
            if (d > best) { best = d; pick = mid + off.normalized * Mathf.Max(1.5f, d); }
        }
        return pick;
    }

    // Куда лететь за Свинтусом: позади него по ходу, а если оттуда его заслоняет колонна или галерея --
    // под углом (пробуем ±35°, ±70°, ±110°); выбранный угол держим, пока он видит
    private Vector3 Follow(Vector3 dir, float dt)
    {
        losTimer -= dt;
        if (losTimer <= 0f)
        {
            losTimer = 0.2f;
            float[] tries = { followYaw, 0f, 35f, -35f, 70f, -70f, 110f, -110f };
            foreach (float a in tries)
                if (Sees(FollowPoint(dir, a) + Vector3.up * seatHeight)) { followYaw = a; break; }
        }
        return FollowPoint(dir, followYaw);
    }

    private Vector3 FollowPoint(Vector3 dir, float yaw) =>
        flyArea.ClosestPoint(pig.transform.position - Quaternion.Euler(0f, yaw, 0f) * dir * followDistance + Vector3.up * followHeight);

    // Колонна, стена, галерея -- то, что заслоняет вид (мелочь, обломки, сам Свинтус, ковёр и игрок -- нет)
    private bool IsWall(Collider c, Transform t)
    {
        if (c.attachedRigidbody != null || t.IsChildOf(pig.transform)) return false;
        if (root != null && t.IsChildOf(root)) return false;
        if (carpet != null && t.IsChildOf(carpet.transform)) return false;
        Vector3 size = c.bounds.size;
        return size.y >= 2.6f || Mathf.Max(size.x, size.z) >= 4f;
    }

    // Ковёр не лезет в колонны и стены: глаз держится от них не ближе clearance
    private Vector3 KeepClear(Vector3 p)
    {
        const float clearance = 1.1f;
        Vector3 eye = p + Vector3.up * seatHeight;
        int n = Physics.OverlapSphereNonAlloc(eye, clearance, Near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = Near[i];
            if (!IsWall(c, c.transform) || (c is MeshCollider mc && !mc.convex)) continue;
            Vector3 q = c.ClosestPoint(eye);
            Vector3 away = eye - q;
            float d = away.magnitude;
            if (d < 1e-3f || d >= clearance) continue;
            Vector3 push = away / d * (clearance - d);
            eye += push;
            p += push;
        }
        return p;
    }

    // Видно ли Свинтуса из точки: мелкие предметы и обломки не в счёт -- только колонны, стены, галереи
    private bool Sees(Vector3 from)
    {
        Vector3 d = pig.Center - from;
        float len = d.magnitude - pig.height * 0.4f;
        if (len <= 0.1f) return true;
        int n = Physics.SphereCastNonAlloc(from, 0.3f, d.normalized, Hits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (IsWall(Hits[i].collider, Hits[i].transform)) return false;
        return true;
    }

    // Короткий щелчок затвора для QTE
    static AudioClip Click()
    {
        const int rate = 44100;
        int n = rate / 8;
        var data = new float[n];
        var rng = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * 60f) + 0.6f * Mathf.Exp(-Mathf.Abs(t - 0.05f) * 120f);
            data[i] = Mathf.Clamp(((float)rng.NextDouble() * 2f - 1f) * env * 0.7f + Mathf.Sin(t * 2f * Mathf.PI * 1800f) * env * 0.3f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("qte_click", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
