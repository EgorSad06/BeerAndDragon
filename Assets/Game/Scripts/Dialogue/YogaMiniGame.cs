using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Мини-игра на коврике у Григория Лепса-Линова (запускает YogaClass): тыкалки и тянулки в ритм (правила -- YogaRhythm).
//  - камера улетает с головы рыцаря и смотрит на него со стороны класса: за рыцарем -- только пустота мира (коврик
//    стоит в стороне, лицом от класса); рыцарь встаёт в центр коврика лицом к камере и на каждое попадание принимает
//    новую нелепую асану (KnightAnimator.exercising), на промахе его шатает;
//  - прямо поверх мира -- круги с номерами, вокруг каждого сжимается кольцо: кликнуть (ЛКМ, Z или X), когда кольцо легло
//    на круг; у тянулки после клика держать кнопку и вести курсор за шариком по дорожке до конца;
//  - слева сверху «SCORE n/10000» и серия, слева снизу лимон с облачком: шуточки, на серию и промах -- свои,
//    иногда переходит на хинди;
//  - фоном тихое «ОМ» (136 Гц), щелчок на попадание, глухой стук на промах.
// Время игровое: пауза (Esc) останавливает и игру. HUD на время игры прячется, ходьба выключена.
// Конец -- итог в облачке, через outro секунд всё на место и onDone(очки). Игрок умер -- выходим с onDone(-1).
[DefaultExecutionOrder(1000)]
public class YogaMiniGame : MonoBehaviour
{
    [Header("Ритм")]
    public int noteCount = 28;
    public float intro = 2.6f;                       // до первого круга лимон тянет «ОМ»
    public float slowStep = 0.95f, fastStep = 0.6f;  // шаг между кругами: в начале и к концу
    public float approach = 1.1f;                    // сколько секунд сжимается кольцо
    public float outro = 3.2f;
    public bool autoPlay;                            // для проверки: кликает сам, точно в такт

    [Header("Вид")]
    public Vector2 fieldSize = new Vector2(1000f, 700f);        // где появляются круги (середина экрана, без фона)
    public Vector2 fieldOffset = new Vector2(150f, 20f);
    public float circleSize = 118f;
    public float followRadius = 1.3f;                // курсор «на шарике» тянулки -- в стольких радиусах круга
    public Color sliderColor = new Color(0.45f, 0.03f, 0.12f, 0.9f);
    public Color scoreColor = new Color(0.55f, 0.02f, 0.09f);
    public float cameraDistance = 3.3f, cameraHeight = 1.45f, flyTime = 0.8f;

    [Header("Лимон")]
    public float talkEvery = 3.6f;
    [Range(0f, 1f)] public float hindiChance = 0.3f;
    [TextArea] public string chant = "ОООООООММММОМ ОМОМОМОМОМОМО МОМОМОМОМОМО МО";
    public string[] jokes =
    {
        "Вдох — через нос. Выдох — через забрало.",
        "Чакры открываем, а не консервную банку.",
        "Колено туда не гнётся? Это пока.",
        "Представь, что ты лимон. Нет, не так. Сочнее.",
        "Твоя аура пахнет пивом и драконом.",
        "Энергия ци течёт... и застревает в наплечниках.",
        "Отпусти мысли. И меч тоже отпусти.",
        "Позвоночник — это просто совет.",
        "Улыбнись. Вселенная видит сквозь шлем.",
        "Не скрипи доспехом, бабочки медитируют.",
        "Ещё чуть-чуть, и ты достигнешь кислотности.",
    };
    public string[] hindi =
    {
        "ओम... ओम... ओम...",
        "धीरे धीरे...",
        "साँस लो... साँस छोड़ो...",
        "योग करो, खुश रहो!",
        "आराम से, आराम से.",
        "सब ठीक है.",
        "चलो चलो!",
        "जय हो!",
    };
    public string[] praise =
    {
        "Вот! Вот это поток!",
        "Ты гибок, как лимонная долька!",
        "Карма плюс сто!",
        "Чувствую, как щёлкают твои чакры!",
        "वाह वाह!",
    };
    public string[] scold =
    {
        "Ой. Карма это запомнит.",
        "Ты не промахнулся. Ты выбрал другой путь.",
        "Это была не асана, это был спотыкатель.",
        "Дыши. Не плачь. Дыши.",
        "अरे बाप रे!",
    };
    [TextArea] public string winText = "Просветление достигнуто! {0} из {1}. Иди, друзья Арлекино свободны.";
    [TextArea] public string loseText = "{0} из {1}. Не просветление, но уже не тьма. Иди, друзья Арлекино свободны.";

    public static YogaMiniGame Current { get; private set; }
    public YogaRhythm Rhythm { get; private set; }
    public string LemonLine => bubbleText != null ? bubbleText.text : null;
    public bool Outro => outroAt >= 0f;
    public KnightAnimator Knight => knight;

    private Action<int> onDone;
    private bool finished;
    private float startTime, outroAt = -1f;
    private float Now => Time.time - startTime;
    private System.Random rng;

    // сцена
    private PlayerHealth player;
    private KnightAnimator knight;
    private KnightMovement movement;
    private bool movementWasEnabled, wasLocked;
    private Camera cam;
    private Vector3 homePos, homeLocalPos, shotPos;
    private Quaternion homeRot, homeLocalRot, shotRot;
    private float blend;
    private readonly List<Renderer> hiddenViewModel = new List<Renderer>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    // экран
    private Font font;
    private RectTransform field, notesLayer, lemonRect, bubbleRect;
    private Text scoreText, comboText, hintText, bubbleText;
    private float shownScore, saidAt = -10f, nextTalk, lastScold = -10f;
    private Vector2 lemonHome;
    private readonly List<NoteView> views = new List<NoteView>();
    private readonly List<Popup> popups = new List<Popup>();
    private int spawned;

    // звук
    private AudioSource om, sfx;
    private AudioClip tick, thud;

    // Нота на экране: root растянут на всё поле (дочерние стоят по долям поля), head -- круг с номером и кольцом;
    // у тянулки ещё дорожка из кружков, конец, шарик и кольцо вокруг шарика
    private class NoteView
    {
        public int index;
        public RectTransform root, head, ring, ball, follow;
        public CanvasGroup group;
        public RawImage disc;
        public float doneAt = -1f;
        public bool hit, headHit;
    }

    private class Popup
    {
        public Text text;
        public Vector2 from;
        public float at;
    }

    // Запуск: lemon -- картинка мастера; mat -- центр коврика (туда встаёт рыцарь); master -- где стоит мастер
    // (камера -- между ними, смотрит от мастера: класс остаётся за камерой, за рыцарем -- пустота)
    public static YogaMiniGame Begin(Texture lemon, Vector3 mat, Vector3 master, Action<int> onDone)
    {
        if (Current != null) return Current;
        var go = new GameObject("YogaMiniGame", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var game = go.AddComponent<YogaMiniGame>();
        game.onDone = onDone;
        Current = game;
        game.Setup(lemon, mat, master);
        return game;
    }

    private void Setup(Texture lemon, Vector3 mat, Vector3 master)
    {
        rng = new System.Random(Environment.TickCount);
        Rhythm = new YogaRhythm(YogaRhythm.Chart(noteCount, intro, slowStep, fastStep, rng.Next()));
        startTime = Time.time;
        nextTalk = intro + 1.5f;

        Build(lemon);
        Say(chant);
        StageKnight(mat, master);

        wasLocked = PlayerInputLock.Locked;
        PlayerInputLock.Locked = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        om = gameObject.AddComponent<AudioSource>();
        om.clip = OmClip();
        om.loop = true;
        om.volume = 0.16f;
        om.spatialBlend = 0f;
        om.Play();
        LevelMusic.Hush(this, true);                       // фоновая музыка уровня молчит, пока поют «ом»
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        tick = Blip("yoga_tick", 0.07f, 1250f, 900f, 0.5f);
        thud = Blip("yoga_thud", 0.18f, 190f, 90f, 0.8f);
    }

    // Рыцарь -- в центр коврика, лицом к камере (к мастеру); камера -- на шаг перед ним, со стороны мастера
    private void StageKnight(Vector3 mat, Vector3 master)
    {
        player = PlayerReach.Player;
        Vector3 dir = mat - master;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        if (player != null)
        {
            Transform root = player.transform.root;
            Rigidbody rb = root.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = new Vector3(mat.x, rb.position.y, mat.z);
                rb.linearVelocity = Vector3.zero;
            }
            root.position = new Vector3(mat.x, root.position.y, mat.z);
            movement = root.GetComponent<KnightMovement>();
            if (movement != null)
            {
                movementWasEnabled = movement.enabled;
                movement.enabled = false;
                if (movement.model != null) movement.model.rotation = Quaternion.LookRotation(-dir);
            }
            knight = root.GetComponentInChildren<KnightAnimator>();
            if (knight != null)
            {
                knight.exercising = true;
                knight.exercisePose = 0;
                knight.exerciseWobble = 0f;
            }
        }
        // ноги рыцаря -- примерно на коврике: смотрим на пояс
        float feet = knight != null ? knight.transform.position.y : mat.y;
        Vector3 look = new Vector3(mat.x, feet + 0.95f, mat.z);
        shotPos = look - dir * cameraDistance + Vector3.up * (cameraHeight - 0.95f);
        shotRot = Quaternion.LookRotation(look - shotPos);

        cam = FurryEnemy.ViewCamera();
        if (cam == null) return;
        Transform t = cam.transform;
        homePos = t.position;
        homeRot = t.rotation;
        homeLocalPos = t.localPosition;
        homeLocalRot = t.localRotation;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            if (r.enabled) { r.enabled = false; hiddenViewModel.Add(r); }
    }

    void Update()
    {
        if (finished) return;
        if (player != null && player.IsDead) { Finish(-1); return; }
        if (!PauseMenu.IsPaused)
        {
            Cursor.lockState = CursorLockMode.None;    // пауза при выходе ловит мышь -- отпускаем обратно
            Cursor.visible = true;
        }
        float now = Now;
        float dt = Time.deltaTime;

        if (!Outro)
        {
            SpawnDue(now);
            if (!PauseMenu.IsPaused) HandleInput(now, dt);
            int missed = Rhythm.Tick(now);
            if (missed > 0) OnMiss(missed);
            if (Rhythm.Finished)
            {
                outroAt = now;
                string text = Rhythm.Score >= YogaRhythm.Goal ? winText : loseText;
                Say(string.Format(text, Rhythm.Score, YogaRhythm.Goal));
            }
            else if (now >= nextTalk) Say(Chatter());
        }
        else if (now - outroAt >= outro)
        {
            Finish(Rhythm.Score);
            return;
        }

        UpdateViews(now);
        UpdatePopups(now);
        UpdateHud(now, dt);
        if (knight != null) knight.exerciseWobble = Mathf.MoveTowards(knight.exerciseWobble, 0f, dt * 1.4f);
    }

    void LateUpdate()
    {
        if (finished || cam == null) return;
        blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime / Mathf.Max(0.01f, flyTime));
        float t = Mathf.SmoothStep(0f, 1f, blend);
        cam.transform.SetPositionAndRotation(Vector3.Lerp(homePos, shotPos, t), Quaternion.Slerp(homeRot, shotRot, t));
    }

    void OnDestroy()
    {
        if (!finished) Restore();                    // сцену выгрузили посреди игры -- просто вернуть всё
        if (Current == this) Current = null;
    }

    // ---------------- Игра ----------------

    private void SpawnDue(float now)
    {
        while (spawned < Rhythm.notes.Count && now >= Rhythm.notes[spawned].time - approach)
        {
            views.Add(NewView(spawned));
            spawned++;
        }
    }

    private void HandleInput(float now, float dt)
    {
        if (Rhythm.Finished) return;
        NoteView v = ViewFor(Rhythm.Next);
        if (v == null) return;
        YogaRhythm.Note n = Rhythm.notes[Rhythm.Next];
        int index = Rhythm.Next;

        if (Rhythm.Sliding)
        {
            Vector2 ball = n.PointAt((now - n.time) / Mathf.Max(0.01f, n.length));
            bool held = autoPlay || Input.GetKey(KeyBindings.Map(KeyCode.Mouse0)) || Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.X);
            bool onBall = autoPlay || PointerNear(ball, circleSize * 0.5f * followRadius);
            YogaRhythm.Grade s = Rhythm.Slide(now, dt, held, onBall);
            if (s == YogaRhythm.Grade.None) return;
            v.doneAt = now;
            if (s == YogaRhythm.Grade.Miss)
            {
                AddPopup(n.PointAt((now - n.time) / Mathf.Max(0.01f, n.length)), "сорвался", new Color(1f, 0.35f, 0.3f), now);
                Wobble(now);
                return;
            }
            v.hit = true;
            AddPopup(n.end, GradeText(s), s == YogaRhythm.Grade.Perfect ? new Color(1f, 0.85f, 0.3f) : Color.white, now);
            Scored(Rhythm.Combo);
            return;
        }

        bool onCircle;
        if (autoPlay)
        {
            if (now < n.time) return;
            onCircle = true;
        }
        else
        {
            if (!(Input.GetKeyDown(KeyBindings.Map(KeyCode.Mouse0)) || Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.X))) return;
            onCircle = PointerNear(n.pos, circleSize * 0.55f);
        }
        YogaRhythm.Grade g = Rhythm.Click(now, onCircle);
        if (g == YogaRhythm.Grade.None) return;
        v.headHit = true;
        if (!n.slider)
        {
            v.hit = true;
            v.doneAt = now;
        }
        AddPopup(n.pos, GradeText(g), g == YogaRhythm.Grade.Perfect ? new Color(1f, 0.85f, 0.3f) : Color.white, now);
        Scored(Rhythm.Combo);
    }

    // Попадание: щелчок, новая асана, на каждой 8-й серии -- похвала
    private void Scored(int combo)
    {
        if (sfx != null && tick != null) sfx.PlayOneShot(tick, 0.7f);
        if (knight != null) knight.exercisePose++;
        if (combo > 0 && combo % 8 == 0) Say(Pick(praise));
    }

    private void Wobble(float now)
    {
        if (sfx != null && thud != null) sfx.PlayOneShot(thud, 0.8f);
        if (knight != null) knight.exerciseWobble = 1f;
        if (now - lastScold > 2.5f)
        {
            lastScold = now;
            Say(Pick(scold));
        }
    }

    // Курсор не дальше radius (в пикселях эталонного экрана) от точки поля p (доли 0..1)
    private bool PointerNear(Vector2 p, float radius)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(notesLayer, Input.mousePosition, null, out Vector2 local))
            return false;
        return (local - FieldPoint(p)).magnitude <= radius;
    }

    private Vector2 FieldPoint(Vector2 p) => Vector2.Scale(p - new Vector2(0.5f, 0.5f), notesLayer.rect.size);

    private void OnMiss(int missed)
    {
        float now = Now;
        for (int i = Rhythm.Next - missed; i < Rhythm.Next; i++)
        {
            NoteView v = ViewFor(i);
            if (v != null) v.doneAt = now;
            AddPopup(Rhythm.notes[i].pos, "мимо", new Color(1f, 0.35f, 0.3f), now);
        }
        Wobble(now);
    }

    public static string GradeText(YogaRhythm.Grade g) =>
        g == YogaRhythm.Grade.Perfect ? "ОМ!" : g == YogaRhythm.Grade.Good ? "норм" : g == YogaRhythm.Grade.Meh ? "ну такое" : "мимо";

    private string Chatter() => rng.NextDouble() < hindiChance ? Pick(hindi) : Pick(jokes);

    private string Pick(string[] list) => list == null || list.Length == 0 ? "" : list[rng.Next(list.Length)];

    private void Say(string text)
    {
        if (bubbleText == null) return;
        bubbleText.text = text;
        saidAt = Now;
        nextTalk = Now + talkEvery;
    }

    private void Finish(int score)
    {
        if (finished) return;
        finished = true;
        Restore();
        Action<int> done = onDone;
        onDone = null;
        if (Current == this) Current = null;
        Destroy(gameObject);
        done?.Invoke(score);
    }

    private void Restore()
    {
        LevelMusic.Hush(this, false);
        if (cam != null)
        {
            cam.transform.localPosition = homeLocalPos;
            cam.transform.localRotation = homeLocalRot;
        }
        foreach (Renderer r in hiddenViewModel) if (r != null) r.enabled = true;
        hiddenViewModel.Clear();
        foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
        hiddenCanvases.Clear();
        if (knight != null)
        {
            knight.exercising = false;
            knight.exerciseWobble = 0f;
        }
        if (movement != null && movementWasEnabled) movement.enabled = true;
        PlayerInputLock.Locked = wasLocked;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ---------------- Экран ----------------

    private void Build(Texture lemon)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");   // с кириллицей; хинди -- через шрифт системы
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;                       // над HUD (100), под паузой (300) -- как окно разговора
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c != canvas && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace && c.sortingOrder < canvas.sortingOrder)
            {
                c.enabled = false;                       // HUD (портрет, хотбар, патроны) -- спрятать
                hiddenCanvases.Add(c);
            }

        // поле: только место для кругов, без фона -- круги прямо поверх мира
        field = new GameObject("Field", typeof(RectTransform)).GetComponent<RectTransform>();
        field.SetParent(transform, false);
        field.anchorMin = field.anchorMax = new Vector2(0.5f, 0.5f);
        field.anchoredPosition = fieldOffset;
        field.sizeDelta = fieldSize;
        notesLayer = new GameObject("Notes", typeof(RectTransform)).GetComponent<RectTransform>();
        notesLayer.SetParent(field, false);
        Stretch(notesLayer);

        // счёт
        Text title = NewText("ScoreTitle", transform, 92, TextAnchor.UpperLeft);
        title.text = "SCORE";
        Corner(title.rectTransform, new Vector2(70f, -40f), new Vector2(700f, 110f));
        scoreText = NewText("Score", transform, 92, TextAnchor.UpperLeft);
        Corner(scoreText.rectTransform, new Vector2(40f, -140f), new Vector2(800f, 110f));
        comboText = NewText("Combo", transform, 46, TextAnchor.UpperLeft);
        Corner(comboText.rectTransform, new Vector2(46f, -250f), new Vector2(600f, 60f));
        foreach (Text t in new[] { title, scoreText, comboText })
        {
            t.color = scoreColor;
            Outline o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1f, 0.95f, 0.85f, 0.85f);
            o.effectDistance = new Vector2(3f, -3f);
        }

        hintText = NewText("Hint", transform, 28, TextAnchor.MiddleCenter);
        KeyText.Attach(hintText);
        RectTransform h = hintText.rectTransform;
        h.anchorMin = h.anchorMax = new Vector2(0.5f, 1f);
        h.anchoredPosition = new Vector2(fieldOffset.x, -60f);
        h.sizeDelta = new Vector2(1300f, 60f);
        hintText.text = "Кликай по кругам по порядку, когда кольцо сожмётся до круга (ЛКМ, Z или X)";
        hintText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

        // лимон и облачко
        var lemonImg = NewGraphic<RawImage>("Lemon", transform);
        lemonImg.texture = lemon;
        lemonRect = lemonImg.rectTransform;
        lemonRect.anchorMin = lemonRect.anchorMax = lemonRect.pivot = Vector2.zero;
        float aspect = lemon != null && lemon.height > 0 ? (float)lemon.width / lemon.height : 0.72f;
        lemonRect.sizeDelta = new Vector2(370f * aspect, 370f);
        lemonHome = new Vector2(16f, -6f);
        lemonRect.anchoredPosition = lemonHome;
        if (lemon == null) lemonImg.color = new Color(1f, 0.85f, 0.2f);

        var bubble = NewGraphic<RawImage>("Bubble", transform);
        bubble.texture = BubbleTexture();
        bubbleRect = bubble.rectTransform;
        bubbleRect.anchorMin = bubbleRect.anchorMax = Vector2.zero;
        bubbleRect.pivot = new Vector2(0.1f, 0.05f);     // кончик хвостика -- к лимону
        bubbleRect.anchoredPosition = new Vector2(250f, 230f);
        bubbleRect.sizeDelta = new Vector2(440f, 275f);
        bubbleText = NewText("Line", bubbleRect, 29, TextAnchor.MiddleCenter);
        bubbleText.color = Color.black;
        RectTransform bt = bubbleText.rectTransform;
        bt.anchorMin = new Vector2(0.24f, 0.4f);       // внутри овала
        bt.anchorMax = new Vector2(0.86f, 0.84f);
        bt.offsetMin = bt.offsetMax = Vector2.zero;
        bubbleText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bubbleText.verticalOverflow = VerticalWrapMode.Overflow;
        bubbleText.resizeTextForBestFit = true;
        bubbleText.resizeTextMinSize = 18;
        bubbleText.resizeTextMaxSize = 29;
    }

    private NoteView NewView(int index)
    {
        YogaRhythm.Note n = Rhythm.notes[index];
        var go = new GameObject("Note" + (index + 1), typeof(RectTransform), typeof(CanvasGroup));
        var v = new NoteView { index = index, root = (RectTransform)go.transform, group = go.GetComponent<CanvasGroup>() };
        v.root.SetParent(notesLayer, false);
        v.root.SetAsFirstSibling();                      // ранние ноты -- поверх поздних
        Stretch(v.root);
        v.group.blocksRaycasts = false;
        v.group.alpha = 0f;

        if (n.slider)
        {
            // дорожка: белая кайма и тёмно-красная середина из кружков вдоль кривой, на конце -- круг поменьше
            float len = 0f;
            Vector2 prev = FieldPoint(n.pos);
            for (int k = 1; k <= 16; k++) { Vector2 q = FieldPoint(n.PointAt(k / 16f)); len += (q - prev).magnitude; prev = q; }
            int dots = Mathf.Clamp(Mathf.CeilToInt(len / (circleSize * 0.12f)), 4, 90);
            foreach (bool rim in new[] { true, false })
                for (int k = 0; k <= dots; k++)
                {
                    RawImage d = NewGraphic<RawImage>(rim ? "Rim" : "Body", v.root);
                    d.texture = DotTexture();
                    d.color = rim ? new Color(0.95f, 0.93f, 0.92f, 0.95f) : sliderColor;
                    At(d.rectTransform, n.PointAt((float)k / dots), circleSize * (rim ? 1f : 0.86f));
                }
            RawImage tail = NewGraphic<RawImage>("Tail", v.root);
            tail.texture = DiscTexture();
            tail.color = new Color(1f, 1f, 1f, 0.85f);
            At(tail.rectTransform, n.end, circleSize * 0.8f);
        }

        var head = new GameObject("Head", typeof(RectTransform));
        v.head = (RectTransform)head.transform;
        v.head.SetParent(v.root, false);
        At(v.head, n.pos, circleSize);
        v.disc = NewGraphic<RawImage>("Disc", v.head);
        v.disc.texture = DiscTexture();
        Stretch(v.disc.rectTransform);
        Text num = NewText("Number", v.head, 58, TextAnchor.MiddleCenter);
        num.text = n.number.ToString();
        num.color = Color.white;
        Stretch(num.rectTransform);
        num.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.5f);
        RawImage ring = NewGraphic<RawImage>("Ring", v.head);
        ring.texture = RingTexture();
        v.ring = ring.rectTransform;
        Stretch(v.ring);

        if (n.slider)
        {
            RawImage follow = NewGraphic<RawImage>("Follow", v.root);
            follow.texture = RingTexture();
            follow.color = new Color(1f, 0.9f, 0.5f, 0.9f);
            v.follow = follow.rectTransform;
            At(v.follow, n.pos, circleSize * followRadius);
            RawImage ball = NewGraphic<RawImage>("Ball", v.root);
            ball.texture = DotTexture();
            ball.color = new Color(1f, 0.88f, 0.35f);
            v.ball = ball.rectTransform;
            At(v.ball, n.pos, circleSize * 0.62f);
            v.follow.gameObject.SetActive(false);
            v.ball.gameObject.SetActive(false);
        }
        return v;
    }

    // Поставить r в точку p поля (доли), размером size
    private static void At(RectTransform r, Vector2 p, float size)
    {
        r.anchorMin = r.anchorMax = p;
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(size, size);
    }

    private NoteView ViewFor(int index)
    {
        foreach (NoteView v in views) if (v.index == index) return v;
        return null;
    }

    private void UpdateViews(float now)
    {
        for (int i = views.Count - 1; i >= 0; i--)
        {
            NoteView v = views[i];
            YogaRhythm.Note n = Rhythm.notes[v.index];
            if (v.doneAt < 0f)
            {
                float k = Mathf.Clamp01((n.time - now) / approach);   // 1 -- только появилась, 0 -- пора
                v.group.alpha = Mathf.Clamp01((1f - k) / 0.3f);
                v.ring.localScale = Vector3.one * (1f + 2.2f * k);
                if (v.headHit)
                {
                    // тянулка: голову нажали -- она гаснет, по дорожке катится шарик в кольце
                    v.ring.gameObject.SetActive(false);
                    v.head.localScale = Vector3.one * Mathf.MoveTowards(v.head.localScale.x, 0f, Time.deltaTime * 6f);
                    Vector2 at = n.PointAt((now - n.time) / Mathf.Max(0.01f, n.length));
                    v.ball.gameObject.SetActive(true);
                    v.follow.gameObject.SetActive(true);
                    v.ball.anchorMin = v.ball.anchorMax = at;
                    v.follow.anchorMin = v.follow.anchorMax = at;
                    v.follow.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(now * 18f));
                }
                continue;
            }
            float e = Mathf.Clamp01((now - v.doneAt) / 0.28f);
            v.ring.gameObject.SetActive(false);
            if (v.ball != null) v.ball.gameObject.SetActive(false);
            if (v.follow != null) v.follow.gameObject.SetActive(false);
            if (v.hit && !n.slider) v.head.localScale = Vector3.one * (1f + 0.45f * e);
            else if (!v.hit)
            {
                v.disc.color = new Color(0.45f, 0.45f, 0.45f);
                v.root.anchoredPosition = new Vector2(0f, -40f * e);
            }
            v.group.alpha = 1f - e;
            if (e >= 1f)
            {
                Destroy(v.root.gameObject);
                views.RemoveAt(i);
            }
        }
    }

    private void AddPopup(Vector2 at, string text, Color color, float now)
    {
        Text t = NewText("Popup", notesLayer, 40, TextAnchor.MiddleCenter);
        t.text = text;
        t.color = color;
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = at;
        r.sizeDelta = new Vector2(300f, 60f);
        var p = new Popup { text = t, from = new Vector2(0f, circleSize * 0.65f), at = now };
        r.anchoredPosition = p.from;
        popups.Add(p);
    }

    private void UpdatePopups(float now)
    {
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            Popup p = popups[i];
            float e = (now - p.at) / 0.6f;
            if (e >= 1f || p.text == null)
            {
                if (p.text != null) Destroy(p.text.gameObject);
                popups.RemoveAt(i);
                continue;
            }
            p.text.rectTransform.anchoredPosition = p.from + new Vector2(0f, 36f * e);
            Color c = p.text.color;
            c.a = 1f - e * e;
            p.text.color = c;
        }
    }

    private void UpdateHud(float now, float dt)
    {
        shownScore = Mathf.MoveTowards(shownScore, Rhythm.Score, Mathf.Max(400f, Mathf.Abs(Rhythm.Score - shownScore) * 8f) * dt);
        scoreText.text = Mathf.RoundToInt(shownScore) + "/" + YogaRhythm.Goal;
        comboText.text = Rhythm.Combo >= 2 ? "серия x" + Rhythm.Combo : "";
        Color hc = hintText.color;
        hc.a = Mathf.Clamp01(1f - (now - 5f) / 1f);
        hintText.color = hc;

        // лимон покачивается, когда говорит -- подпрыгивает; облачко «выдувается»
        float talk = Mathf.Clamp01(1f - (now - saidAt) / 0.35f);
        lemonRect.anchoredPosition = lemonHome + new Vector2(0f, Mathf.Sin(now * 2.2f) * 7f + talk * 18f);
        lemonRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 1.3f) * 3f);
        float pop = Mathf.Clamp01((now - saidAt) / 0.18f);
        bubbleRect.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, pop));
    }

    // ---------------- Мелочи построения ----------------

    private T NewGraphic<T>(string name, Transform parent) where T : Graphic
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(T));
        go.transform.SetParent(parent, false);
        T g = go.GetComponent<T>();
        g.raycastTarget = false;
        return g;
    }

    private Text NewText(string name, Transform parent, int size, TextAnchor align)
    {
        Text t = NewGraphic<Text>(name, parent);
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static void Corner(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    // ---------------- Картинки и звуки (рисуются кодом) ----------------

    private static Texture2D disc, ring, bubble;

    // Круг: красный с бликом сверху, белый обод
    public static Texture2D DiscTexture()
    {
        if (disc != null) return disc;
        const int S = 128;
        disc = NewTex("yoga_disc", S, S);
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                Color c;
                if (r > 0.97f) c = Color.clear;
                else if (r > 0.8f) c = new Color(0.93f, 0.91f, 0.9f);
                else
                {
                    float top = Mathf.Clamp01(0.5f + dy * 0.6f);
                    c = Color.Lerp(new Color(0.72f, 0.05f, 0.17f), new Color(0.96f, 0.25f, 0.38f), top);
                }
                c.a *= Mathf.Clamp01((0.97f - r) * S * 0.5f);   // мягкий край
                px[y * S + x] = c;
            }
        disc.SetPixels32(px);
        disc.Apply();
        return disc;
    }

    // Белый кружок с мягким краем: из них собрана дорожка тянулки и шарик (красятся цветом RawImage)
    private static Texture2D dot;

    public static Texture2D DotTexture()
    {
        if (dot != null) return dot;
        const int S = 64;
        dot = NewTex("yoga_dot", S, S);
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * S * 0.5f));
            }
        dot.SetPixels32(px);
        dot.Apply();
        return dot;
    }

    // Сжимающееся кольцо: тонкое красное
    public static Texture2D RingTexture()
    {
        if (ring != null) return ring;
        const int S = 256;
        ring = NewTex("yoga_ring", S, S);
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.955f) / 0.035f);
                px[y * S + x] = new Color(0.86f, 0.08f, 0.2f, a);
            }
        ring.SetPixels32(px);
        ring.Apply();
        return ring;
    }

    // Облачко комикса: белый овал с чёрной обводкой и хвостиком вниз-влево
    public static Texture2D BubbleTexture()
    {
        if (bubble != null) return bubble;
        const int W = 320, H = 200;
        const float line = 5f;
        bubble = NewTex("yoga_bubble", W, H);
        var center = new Vector2(180f, 118f);
        var radii = new Vector2(132f, 74f);
        Vector2 a = new Vector2(95f, 78f), b = new Vector2(140f, 62f), tip = new Vector2(30f, 10f);
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool inner = InEllipse(p, center, radii, 0f) || InTriangle(p, a, b, tip);
                bool outer = InEllipse(p, center, radii, line) || InTriangle(p, a, b, tip) ||
                             SegDist(p, a, tip) <= line || SegDist(p, b, tip) <= line;
                px[y * W + x] = inner ? new Color32(255, 255, 255, 245) : outer ? new Color32(0, 0, 0, 255) : new Color32(0, 0, 0, 0);
            }
        bubble.SetPixels32(px);
        bubble.Apply();
        return bubble;
    }

    private static Texture2D NewTex(string name, int w, int h) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

    private static bool InEllipse(Vector2 p, Vector2 c, Vector2 r, float grow)
    {
        float dx = (p.x - c.x) / (r.x + grow), dy = (p.y - c.y) / (r.y + grow);
        return dx * dx + dy * dy <= 1f;
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

    private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    // «ОМ»: 136 Гц с обертонами, ровно 2 секунды (целое число периодов -- петля без щелчка), медленно дышит
    private static AudioClip OmClip()
    {
        const int rate = 22050, len = rate * 2;
        var data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            float breath = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI);                       // период 2 с
            float s = Mathf.Sin(2f * Mathf.PI * 136f * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * 272f * t)
                    + 0.2f * Mathf.Sin(2f * Mathf.PI * 408f * t);
            data[i] = s * 0.4f * breath;
        }
        AudioClip c = AudioClip.Create("yoga_om", len, 1, rate, false);
        c.SetData(data, 0);
        return c;
    }

    // Короткий звук: тон скользит от f0 к f1 и затухает, с щепоткой шума
    private static AudioClip Blip(string name, float seconds, float f0, float f1, float noise)
    {
        const int rate = 22050;
        int len = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
        var data = new float[len];
        var r = new System.Random(len);
        float phase = 0f;
        for (int i = 0; i < len; i++)
        {
            float k = (float)i / len;
            phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, k) / rate;
            float env = Mathf.Pow(1f - k, 2.2f);
            float n = (float)(r.NextDouble() * 2.0 - 1.0) * noise * Mathf.Pow(1f - k, 6f);
            data[i] = (Mathf.Sin(phase) + n) * 0.6f * env;
        }
        AudioClip c = AudioClip.Create(name, len, 1, rate, false);
        c.SetData(data, 0);
        return c;
    }
}
