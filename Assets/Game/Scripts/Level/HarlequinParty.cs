using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Вечеринка в комнате Арлекино (Lvl2): вход «Вход (дом)» открывается после занятия йогой, зашёл -- Begin:
//  - затемнение, игрок -- в комнату (она глубоко под домом, закрытая; вид -- по картине: бежевые стены, коричневый пол,
//    лестница у стены, окно с синим небом, чёрная звезда, синий стол), на середину танцпола;
//  - играет музыка (music; пусто -- заглушка-бит на placeholderLength секунд), рыцарь люто танцует
//    (KnightAnimator.dancing), гости (PartyDancer: Арлекино и его друзья) прыгают в такт, цветные огни крутятся;
//  - камера ездит по кругу и по очереди наводится на всех: на рыцаря и на каждого гостя (подлетает поближе);
//  - зажать пробел на skipHoldTime секунд -- пропустить всю песню; пока держишь, внизу проявляется надпись;
//  - песня кончилась -- затемнение, игрок снова у двери дома, а в подарок -- скейт: флаг skate_unlocked,
//    вызов на T (SkateSummoner), надпись об этом; квест «Вечеринка у Арлекино» выполнен.
// Время игровое: Esc-пауза останавливает и песню.
[DefaultExecutionOrder(1000)]
public class HarlequinParty : MonoBehaviour
{
    public const string DoneFlag = "harlequin_party_done";

    public Transform danceSpot;                      // середина танцпола (тут танцует рыцарь)
    public Transform exitPoint;                      // куда вернуть игрока после вечеринки (перед дверью, лицом от неё)
    public AudioClip music;                          // трек вечеринки
    [Range(0f, 1f)] public float musicVolume = 0.8f;
    public float musicBpm = 165f;                    // темп трека (у «Toc toc» -- 165)
    public float musicOffset = 0.32f;                // где в треке первая сильная доля, с
    public float placeholderLength = 40f;            // без трека -- столько играет заглушка
    public float skipHoldTime = 2f;
    public KeyCode skipKey = KeyCode.Space;
    public float fadeTime = 0.5f;

    [Header("Камера")]
    public float orbitRadius = 2.3f, orbitSpeed = 16f, camHeight = 2.1f;   // орбита -- внутри кольца гостей: все видны на фоне стен
    public float focusBeats = 8f;                    // через сколько долей переводить взгляд на следующего (смена -- в долю)
    [Range(0f, 1f)] public float closeUp = 0.45f;    // насколько подлетать к тому, на кого смотрим

    [Header("Огни")]
    public Light[] discoLights;
    public Transform discoRig;                       // крутится вместе с огнями
    public float discoSpeed = 0.6f;

    [TextArea] public string skipText = "Держи ПРОБЕЛ — пропустить вечеринку";
    public string giftTitle = "Скейт Арлекино";
    [TextArea] public string giftText = "Подарок за лучшую вечеринку в голове у кота.\n[T] — вызвать скейт из тучки, [E] — встать на него";
    [TextArea] public string giftHint = "[T] — вызвать скейт, [E] — встать на него";

    public static HarlequinParty Current { get; private set; }
    public bool Running { get; private set; }
    public bool Dancing { get; private set; }        // песня идёт (между затемнениями)
    public float Elapsed { get; private set; }
    public float Bpm => music != null ? musicBpm : 128f;          // заглушка-бит -- 128
    public float FocusEvery => focusBeats * 60f / Mathf.Max(1f, Bpm);
    // Время танца: от первой сильной доли песни (по самому плееру -- не разъезжается с музыкой)
    public float DanceTime => (source != null && source.isPlaying ? source.time : Elapsed) - (music != null ? musicOffset : 0f);
    public float SongLength { get; private set; }
    public float SkipHold { get; private set; }
    public int Focus { get; private set; }
    public bool Skipped { get; private set; }
    public bool skipNow;                             // пропустить сразу (для проверок)

    private PlayerHealth player;
    private KnightAnimator knight;
    private KnightMovement movement;
    private bool movementWasEnabled, wasLocked;
    private Camera cam;
    private Vector3 homeLocalPos, camPos;
    private Quaternion homeLocalRot, camRot;
    private readonly List<Renderer> hiddenViewModel = new List<Renderer>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<Transform> targets = new List<Transform>();
    private AudioSource source;
    private Image black;
    private Text skipLabel;
    private Canvas overlay;
    private float yaw0, faceYaw;

    // Набор долей зажатого пробела: держишь -- копится, отпустил -- быстро сходит
    public static float HoldStep(float hold, bool pressed, float dt, float holdTime) =>
        pressed ? Mathf.Min(holdTime, hold + dt) : Mathf.Max(0f, hold - dt * 2f);

    // На кого смотрит камера в момент t: по очереди, каждого every секунд
    public static int FocusIndex(float t, float every, int count) =>
        count <= 0 ? 0 : Mathf.FloorToInt(Mathf.Max(0f, t) / Mathf.Max(0.01f, every)) % count;

    public void Begin()
    {
        if (Running || Current != null) return;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        player = PlayerReach.Player;
        if (player == null || danceSpot == null) yield break;
        Running = true;
        Current = this;
        Skipped = false;
        skipNow = false;
        wasLocked = PlayerInputLock.Locked;
        PlayerInputLock.Locked = true;
        Transform root = player.transform.root;
        movement = root.GetComponent<KnightMovement>();
        if (movement != null)
        {
            movementWasEnabled = movement.enabled;
            movement.enabled = false;
        }
        knight = root.GetComponentInChildren<KnightAnimator>();
        BuildOverlay();

        yield return Fade(0f, 1f);
        Teleport(root, danceSpot.position, danceSpot.forward);
        yaw0 = faceYaw = danceSpot.eulerAngles.y;
        if (knight != null) knight.dancing = true;
        HideScreen();
        CollectTargets();
        StartMusic();
        Dancing = true;
        Elapsed = 0f;
        SkipHold = 0f;
        yield return Fade(1f, 0f);

        while (Elapsed < SongLength)
        {
            float dt = Time.deltaTime;
            Elapsed += dt;
            if (!PauseMenu.IsPaused) SkipHold = HoldStep(SkipHold, Input.GetKey(KeyBindings.Map(skipKey)), dt, skipHoldTime);
            Color c = skipLabel.color;
            c.a = Mathf.Clamp01(SkipHold / Mathf.Max(0.01f, skipHoldTime) * 1.2f);
            skipLabel.color = c;
            if (SkipHold >= skipHoldTime || skipNow) { Skipped = true; break; }
            yield return null;
        }

        skipLabel.color = Color.clear;
        float vol = source != null ? source.volume : 0f;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, t / fadeTime);
            if (source != null) source.volume = vol * (1f - t / fadeTime);
            yield return null;
        }
        black.color = Color.black;
        if (source != null) source.Stop();
        LevelMusic.Hush(this, false);
        Dancing = false;
        RestoreScreen();
        if (knight != null) { knight.dancing = false; knight.danceTime = -1f; }
        if (exitPoint != null) Teleport(root, exitPoint.position, exitPoint.forward);
        if (movement != null && movementWasEnabled) movement.enabled = true;
        PlayerInputLock.Locked = wasLocked;
        GameFlags.Set(DoneFlag);
        GameFlags.Set(SkateSummoner.UnlockFlag);
        yield return Fade(1f, 0f);
        if (overlay != null) Destroy(overlay.gameObject);
        Running = false;
        Current = null;
        // подарок -- на экране особого предмета: крутится в 3D, «вау», клик -- забрал
        SkateSummoner summoner = GetComponent<SkateSummoner>();
        string hint = giftHint;
        SpecialItemReveal.Show(summoner != null ? summoner.prefab : null, giftTitle, giftText,
            () => ScreenCaption.Show(hint, 5f, new Color(1f, 0.92f, 0.55f)), new Color(0.35f, 0.85f, 1f));
    }

    void Update()
    {
        if (!Dancing) return;
        float t = Elapsed;
        if (knight != null)
        {
            knight.danceBpm = Bpm;
            knight.danceTime = Mathf.Max(0f, DanceTime);
        }
        // рыцаря мотает: корпус туда-сюда, а каждые 16 долей -- оборот вокруг себя
        if (movement != null && movement.model != null)
        {
            float beat = Mathf.Max(0f, DanceTime) * Bpm / 60f;
            float spin = Mathf.Repeat(beat, 16f) < 1f ? Mathf.SmoothStep(0f, 360f, Mathf.Repeat(beat, 16f)) : 0f;
            // танцует лицом к камере (где бы она ни была), покачиваясь, а раз в 4 такта -- оборот вокруг себя
            float face = yaw0;
            if (cam != null)
            {
                Vector3 d = cam.transform.position - movement.model.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) face = Quaternion.LookRotation(d).eulerAngles.y;
            }
            faceYaw = Mathf.LerpAngle(faceYaw, face, 1f - Mathf.Exp(-3f * Time.deltaTime));
            movement.model.rotation = Quaternion.Euler(0f, faceYaw + Mathf.Sin(beat * Mathf.PI * 0.25f) * 35f + spin, 0f);
        }
        if (discoRig != null) discoRig.Rotate(0f, 50f * Time.deltaTime, 0f, Space.World);
        if (discoLights != null)
            for (int i = 0; i < discoLights.Length; i++)
                if (discoLights[i] != null) discoLights[i].color = HarlequinMood.PartyColor(t, i, discoSpeed);
    }

    // Камера: по кругу вокруг танцпола, взгляд -- по очереди на каждого; ближе к тому, на кого смотрит
    // Откуда смотреть на того, кто в фокусе: на рыцаря -- с орбиты; на гостя -- из-за спины рыцаря с другой стороны
    // круга: рыцарь танцует на переднем плане, гость -- за ним, у стены (соседи не лезут в кадр крупно)
    public static Vector3 GuestView(Vector3 center, Vector3 target, Vector3 orbit, float t, float closeUp)
    {
        Vector3 outward = target - center;
        outward.y = 0f;
        if (outward.sqrMagnitude < 1f) return orbit;
        outward.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, outward);
        float dist = Mathf.Lerp(2.4f, 1.6f, closeUp);
        return center - outward * dist + side * (0.6f + 0.25f * Mathf.Sin(t * 0.8f)) + Vector3.up * 1.6f;
    }

    // Шаг камеры к want по дуге вокруг центра (угол, радиус, высота) -- не пролетает сквозь рыцаря
    public static Vector3 ArcStep(Vector3 center, Vector3 from, Vector3 to, float k)
    {
        Vector3 a = from - center, b = to - center;
        float ra = new Vector2(a.x, a.z).magnitude, rb = new Vector2(b.x, b.z).magnitude;
        if (ra < 0.05f || rb < 0.05f) return Vector3.Lerp(from, to, k);
        float ang = Mathf.LerpAngle(Mathf.Atan2(a.z, a.x) * Mathf.Rad2Deg, Mathf.Atan2(b.z, b.x) * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
        float r = Mathf.Lerp(ra, rb, k);
        return center + new Vector3(Mathf.Cos(ang) * r, Mathf.Lerp(a.y, b.y, k), Mathf.Sin(ang) * r);
    }

    // Куда смотреть: на гостя -- между рыцарем и им, чтобы в кадре были оба
    public static Vector3 LookPoint(Vector3 center, Vector3 target)
    {
        Vector3 k = center + Vector3.up * 1.1f, g = target + Vector3.up * 1.1f;
        Vector3 d = target - center;
        d.y = 0f;
        return d.sqrMagnitude < 1f ? k : Vector3.Lerp(k, g, 0.45f) + Vector3.down * 0.2f;
    }

    void LateUpdate()
    {
        if (!Dancing || cam == null || danceSpot == null) return;
        float dt = Time.deltaTime;
        Vector3 c = danceSpot.position;
        float a = (Elapsed * orbitSpeed + 200f) * Mathf.Deg2Rad;
        Vector3 orbit = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitRadius + Vector3.up * camHeight;
        Focus = FocusIndex(Mathf.Max(0f, DanceTime), FocusEvery, targets.Count);
        Transform target = targets.Count > 0 ? targets[Focus] : danceSpot;
        Vector3 look = LookPoint(c, target != null ? target.position : c);
        Vector3 want = GuestView(c, target != null ? target.position : c, orbit, Elapsed, closeUp);
        float k = 1f - Mathf.Exp(-2.5f * dt);
        camPos = ArcStep(c, camPos, want, k);
        camRot = Quaternion.Slerp(camRot, Quaternion.LookRotation(look - camPos), 1f - Mathf.Exp(-4f * dt));
        cam.transform.SetPositionAndRotation(camPos, camRot);
    }

    void OnDestroy()
    {
        if (Running)
        {
            RestoreScreen();
            if (knight != null) { knight.dancing = false; knight.danceTime = -1f; }
            if (movement != null && movementWasEnabled) movement.enabled = true;
            PlayerInputLock.Locked = wasLocked;
        }
        if (Current == this) Current = null;
    }

    // ---------------- Сцена ----------------

    private static void Teleport(Transform root, Vector3 at, Vector3 facing)
    {
        Rigidbody rb = root.GetComponent<Rigidbody>();
        Vector3 lift = Vector3.up * 0.1f;
        if (rb != null)
        {
            rb.position = at + lift;
            rb.linearVelocity = Vector3.zero;
        }
        root.position = at + lift;
        KnightMovement m = root.GetComponent<KnightMovement>();
        facing.y = 0f;
        if (m != null && m.model != null && facing.sqrMagnitude > 1e-4f) m.model.rotation = Quaternion.LookRotation(facing);
        Physics.SyncTransforms();
    }

    // Рыцарь первым, дальше гости по кругу
    private void CollectTargets()
    {
        targets.Clear();
        if (knight != null) targets.Add(knight.transform);
        var guests = new List<PartyDancer>(GetComponentsInChildren<PartyDancer>());
        Vector3 c = danceSpot.position;
        guests.Sort((x, y) => Angle(x.transform.position - c).CompareTo(Angle(y.transform.position - c)));
        foreach (PartyDancer g in guests)
        {
            targets.Add(g.sprite != null ? g.sprite.parent : g.transform);
            g.bpm = Bpm;
        }
    }

    private static float Angle(Vector3 d) => Mathf.Atan2(d.z, d.x);

    private void HideScreen()
    {
        cam = FurryEnemy.ViewCamera();
        if (cam != null)
        {
            homeLocalPos = cam.transform.localPosition;
            homeLocalRot = cam.transform.localRotation;
            float a = 200f * Mathf.Deg2Rad;
            camPos = danceSpot.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitRadius + Vector3.up * camHeight;
            camRot = Quaternion.LookRotation(danceSpot.position + Vector3.up - camPos);
            hiddenViewModel.Clear();
            foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) { r.enabled = false; hiddenViewModel.Add(r); }
        }
        hiddenCanvases.Clear();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c != overlay && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace && c.sortingOrder < overlay.sortingOrder)
            {
                c.enabled = false;
                hiddenCanvases.Add(c);
            }
    }

    private void RestoreScreen()
    {
        if (cam != null)
        {
            cam.transform.localPosition = homeLocalPos;
            cam.transform.localRotation = homeLocalRot;
        }
        foreach (Renderer r in hiddenViewModel) if (r != null) r.enabled = true;
        hiddenViewModel.Clear();
        foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
        hiddenCanvases.Clear();
    }

    private void StartMusic()
    {
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
        }
        source.clip = music != null ? music : PlaceholderBeat();
        source.loop = music == null;
        source.volume = musicVolume;
        SongLength = music != null ? music.length : placeholderLength;
        source.Play();
        LevelMusic.Hush(this, true);                       // фоновая музыка уровня молчит, пока играет вечеринка
    }

    // ---------------- Экран: затемнение и надпись про пропуск ----------------

    private void BuildOverlay()
    {
        if (overlay != null) return;
        var go = new GameObject("PartyOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        overlay = go.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 260;                      // над HUD и окном разговора, под паузой (300)
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var b = new GameObject("Black", typeof(RectTransform), typeof(Image));
        b.transform.SetParent(go.transform, false);
        black = b.GetComponent<Image>();
        black.raycastTarget = false;
        black.color = Color.clear;
        var br = (RectTransform)b.transform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = br.offsetMax = Vector2.zero;

        var l = new GameObject("Skip", typeof(RectTransform), typeof(Text));
        l.transform.SetParent(go.transform, false);
        skipLabel = l.GetComponent<Text>();
        KeyText.Attach(skipLabel);
        skipLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        skipLabel.fontSize = 34;
        skipLabel.fontStyle = FontStyle.Bold;
        skipLabel.alignment = TextAnchor.LowerRight;
        skipLabel.raycastTarget = false;
        skipLabel.text = skipText;
        skipLabel.color = new Color(1f, 1f, 1f, 0f);
        skipLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        skipLabel.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        var lr = skipLabel.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(1f, 0f);
        lr.anchoredPosition = new Vector2(-50f, 40f);
        lr.sizeDelta = new Vector2(900f, 60f);
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / fadeTime));
            yield return null;
        }
        black.color = new Color(0f, 0f, 0f, to);
    }

    // ---------------- Заглушка вместо трека: бит 128 ударов в минуту, два такта по кругу ----------------

    private static AudioClip beat;

    public static AudioClip PlaceholderBeat()
    {
        if (beat != null) return beat;
        const int rate = 22050;
        const float bpm = 128f;
        float spb = 60f / bpm;                           // секунд на долю
        int len = Mathf.RoundToInt(spb * 8f * rate);     // 2 такта
        var data = new float[len];
        var rng = new System.Random(5);
        float[] bass = { 55f, 55f, 65.4f, 49f, 55f, 55f, 73.4f, 65.4f };   // A1 A1 C2 G1 ...
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            float inBeat = t % spb;
            int b = Mathf.FloorToInt(t / spb) % 8;
            // бочка: тон падает 150 -> 45 Гц
            float kf = Mathf.Lerp(150f, 45f, Mathf.Clamp01(inBeat / 0.12f));
            float kick = Mathf.Sin(2f * Mathf.PI * kf * inBeat) * Mathf.Exp(-inBeat * 9f);
            // хэт на слабую долю
            float off = (t + spb * 0.5f) % spb;
            float hat = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-off * 60f) * 0.35f;
            // бас: квадратик по восьмым
            float f = bass[b];
            float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.18f * Mathf.Exp(-((t % (spb * 0.5f))) * 4f);
            // аккорд-«стаб» на каждую вторую долю
            float stab = b % 2 == 1 ? (Mathf.Sin(2f * Mathf.PI * f * 4f * t) + Mathf.Sin(2f * Mathf.PI * f * 5f * t)
                                      + Mathf.Sin(2f * Mathf.PI * f * 6f * t)) * 0.06f * Mathf.Exp(-inBeat * 7f) : 0f;
            data[i] = Mathf.Clamp(kick * 0.7f + hat + sq + stab, -1f, 1f);
        }
        beat = AudioClip.Create("party_placeholder", len, 1, rate, false);
        beat.SetData(data, 0);
        return beat;
    }
}
