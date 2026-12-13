using UnityEngine;
using UnityEngine.UI;

// Окно разговора с НПС (одно на сцену, создаётся само при первом разговоре или подсказке).
//  - взгляд игрока плавно наводится на собеседника (DialogueStage.Focus), имя, реплика и ответы -- на чёрной
//    полупрозрачной плашке внизу; игра замирает (timeScale 0, звуки игры на паузе, а фоновая музыка уровня -- 2D-звук по
//    кругу -- играет дальше; управление и оружие заблокированы, курсор свободен); HUD и прочие экранные надписи под окном прячутся; пауза (Esc), журнал (J) и колесо предметов (Tab) во время
//    разговора не открываются;
//  - снизу -- имя НПС, реплика печатается по буквам, под ней -- варианты ответа;
//  - реплика: Space / Enter / E / клик -- допечатать сразу, потом -- дальше;
//    варианты: цифры 1..9, W/S или стрелки + Enter, или мышью (Space и E ответ не выбирают -- чтобы не ткнуть
//    случайно: пока печатается, они только допечатывают реплику);
//  - голос: у реплики есть файл (Dialogue.Line.voice) -- играет он, нет -- заглушка-бормотание по буквам;
//    пока НПС говорит (печатает или звучит голос), он покачивается (DialogueNpc.SetTalking);
//  - у реплики задан speaker (например «Ты») -- имя над репликой его, бормотание ниже, НПС не качается;
//  - у реплики или выбранного ответа задан loadScene -- окно закрывается, сцена загружается через SceneTransition
//    (затемнение, видео cutscene, если есть);
//  - у реплики задан cameraShot / picture -- камера улетает на точку, сверху фотокарточка (DialogueStage);
//  - OpenScream -- одна реплика-крик (враги рядом с НПС): бормотание выше и чаще, после неё окно закрывается само.
public class DialogueBox : MonoBehaviour
{
    public float charsPerSecond = 38f;
    public float fadeTime = 0.2f;
    [Range(0f, 1f)] public float shade = 0.62f;        // плашка под текстом: чёрная, настолько непрозрачная
    public int blipEvery = 2;                          // заглушка голоса: «слог» через столько букв
    public float playerVoicePitch = 0.8f;              // бормотание реплик игрока (speaker у реплики)

    public static bool IsOpen { get; private set; }
    public static DialogueBox Instance { get; private set; }

    public DialogueRunner Runner { get; private set; }
    public bool Typing => Runner != null && !Runner.Finished && shownChars < Runner.Current.text.Length;
    public bool Talking => Typing || (voice != null && voice.isPlaying);
    // Реплику говорит не НПС (у неё свой speaker)
    public bool OtherSpeaker => Runner != null && Runner.Current != null && !string.IsNullOrEmpty(Runner.Current.speaker) &&
                                Runner.Current.speaker != Runner.Dialogue.speaker;
    public int Selected => selected;
    public bool Screaming => screaming;
    public float screamHold = 0.6f;                    // крик допечатан -- через столько секунд окно закроется

    private const int MaxChoices = 6;
    private static readonly Color NameColor = new Color(1f, 0.8f, 0.45f);
    private static readonly Color ChoiceColor = new Color(0.82f, 0.8f, 0.76f);
    private static readonly Color ChoiceHover = new Color(1f, 0.86f, 0.4f);

    private DialogueNpc npc;
    private DialogueStage stage;
    public DialogueStage Stage => stage;
    private Font font;
    private CanvasGroup group;
    private Text nameText, lineText, hint, prompt;
    private RectTransform backing;
    public RectTransform Backing => backing;
    private readonly System.Collections.Generic.List<AudioSource> music = new System.Collections.Generic.List<AudioSource>();
    public int MusicKept => music.Count;
    private readonly Text[] choiceTexts = new Text[MaxChoices];
    private AudioSource voice;
    private AudioClip blip;
    private float shownChars;
    private int lastShown, selected, openedFrame, promptFrame = -1;
    private float prevTimeScale = 1f;
    private bool wasLocked, wasAudioPaused, movementWasEnabled;
    private KnightMovement movement;
    private bool screaming;
    private float screamDoneAt = -1f;
    private Dialogue screamDialogue;
    private readonly System.Collections.Generic.List<Canvas> hidden = new System.Collections.Generic.List<Canvas>();

    public static DialogueBox Get()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("DialogueBox", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Instance = go.AddComponent<DialogueBox>();
        Instance.Build();
        return Instance;
    }

    void OnDestroy()
    {
        if (IsOpen && Instance == this) Unfreeze();
        if (Instance == this) { Instance = null; IsOpen = false; }
    }

    // Подсказка «[E] Поговорить» -- НПС просит её каждый кадр, пока игрок рядом
    public void RequestPrompt(string text)
    {
        prompt.text = text;
        promptFrame = Time.frameCount;
    }

    public void Open(Dialogue dialogue, DialogueNpc speaker)
    {
        if (IsOpen || dialogue == null || dialogue.lines.Count == 0) return;
        if (dialogue.StartLine() == null) return;           // все реплики с условиями, и ни одно не выполнено
        npc = speaker;
        Runner = new DialogueRunner(dialogue);
        Runner.LineChanged += OnLine;
        GameFlags.Set(QuestBook.Talked(dialogue.name));     // с кем уже говорили -- для журнала заданий
        nameText.text = dialogue.speaker;
        IsOpen = true;
        openedFrame = Time.frameCount;
        Freeze();
        stage.Focus(speaker != null ? speaker.transform : null);
        OnLine(Runner.Current);
    }

    // НПС не до разговоров: крик одной репликой, окно закроется само
    public void OpenScream(DialogueNpc speaker, string text, AudioClip clip)
    {
        if (IsOpen) return;
        var d = ScriptableObject.CreateInstance<Dialogue>();
        d.hideFlags = HideFlags.DontSave;
        d.speaker = speaker != null && speaker.dialogue != null ? speaker.dialogue.speaker : "???";
        d.lines.Add(new Dialogue.Line { id = "scream", text = text, voice = clip, next = "" });
        screamDialogue = d;
        screaming = true;
        screamDoneAt = -1f;
        Open(d, speaker);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        screaming = false;
        if (screamDialogue != null)
        {
            if (Application.isPlaying) Destroy(screamDialogue); else DestroyImmediate(screamDialogue);
            screamDialogue = null;
        }
        voice.Stop();
        stage.End();
        if (npc != null) npc.SetTalking(false);
        if (Runner != null) Runner.LineChanged -= OnLine;
        Unfreeze();
        npc?.OnDialogueClosed();
        npc = null;
    }

    // Выбрать вариант (для мыши, клавиш и тестов)
    public void Choose(int index)
    {
        if (!IsOpen || Typing || !Runner.HasChoices || index < 0 || index >= Runner.Current.choices.Count) return;
        Dialogue.Choice c = Runner.Current.choices[index];
        if (!string.IsNullOrEmpty(c.loadScene)) LoadAfter(c.loadScene, c.cutscene);
        else Runner.Choose(index);
    }

    // Дальше: допечатать реплику или перейти к следующей
    public void Next()
    {
        if (!IsOpen) return;
        if (Typing) { shownChars = Runner.Current.text.Length; return; }
        if (Runner.HasChoices) Choose(selected);
        else if (!string.IsNullOrEmpty(Runner.Current.loadScene)) LoadAfter(Runner.Current.loadScene, Runner.Current.cutscene);
        else Runner.Advance();
    }

    // Сцена, которую загрузил последний разговор (для проверок)
    public static string LastLoadRequest { get; private set; }

    private void LoadAfter(string scene, UnityEngine.Video.VideoClip cutscene)
    {
        Close();
        LastLoadRequest = scene;
        if (!Application.isPlaying) return;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError($"[BeerAndDragon] Сцена «{scene}» из диалога не добавлена в Build Settings.");
            return;
        }
        SceneTransition.Load(scene, cutscene);
    }

    private void OnLine(Dialogue.Line line)
    {
        if (line == null) { Close(); return; }
        stage.Show(line);
        nameText.text = OtherSpeaker ? line.speaker : Runner.Dialogue.speaker;
        shownChars = 0f;
        lastShown = 0;
        selected = 0;
        voice.Stop();
        if (line.voice != null)
        {
            voice.pitch = 1f;
            voice.clip = line.voice;
            voice.Play();
        }
        Refresh();
    }

    void Update()
    {
        bool show = IsOpen;
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime);
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, step);
        if (group.gameObject.activeSelf != group.alpha > 0f) group.gameObject.SetActive(group.alpha > 0f);
        if (!IsOpen) return;

        if (Typing)
        {
            shownChars = Mathf.Min(Runner.Current.text.Length, shownChars + charsPerSecond * Time.unscaledDeltaTime);
            int n = (int)shownChars;
            for (int i = lastShown; i < n; i++)
                if (!char.IsWhiteSpace(Runner.Current.text[i]) && (screaming || i % Mathf.Max(1, blipEvery) == 0)) Blip();
            lastShown = n;
        }
        if (npc != null) npc.SetTalking(Talking && !OtherSpeaker);
        if (screaming && !Talking)
        {
            if (screamDoneAt < 0f) screamDoneAt = Time.unscaledTime;
            if (Time.unscaledTime - screamDoneAt >= screamHold) { Close(); return; }
        }
        if (Time.frameCount != openedFrame) HandleInput();
        if (IsOpen) Refresh();
    }

    void LateUpdate()
    {
        prompt.enabled = !IsOpen && promptFrame >= Time.frameCount - 1 && !PauseMenu.IsPaused;
    }

    private void HandleInput()
    {
        bool confirm = Input.GetKeyDown(KeyBindings.Map(KeyCode.Space)) || Input.GetKeyDown(KeyCode.Return) ||
                       Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyBindings.Map(KeyCode.E));
        bool click = Input.GetMouseButtonDown(0);
        if (Typing)
        {
            if (confirm || click) Next();
            return;
        }
        if (!Runner.HasChoices)
        {
            if (confirm || click) Next();
            return;
        }
        // ответы: Space и E не выбирают (ими только допечатывают реплику) -- только цифры, Enter или мышь
        confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        int count = Runner.Current.choices.Count;
        for (int i = 0; i < Mathf.Min(count, 9); i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { Choose(i); return; }
        if (Input.GetKeyDown(KeyBindings.Map(KeyCode.W)) || Input.GetKeyDown(KeyCode.UpArrow)) selected = (selected + count - 1) % count;
        if (Input.GetKeyDown(KeyBindings.Map(KeyCode.S)) || Input.GetKeyDown(KeyCode.DownArrow)) selected = (selected + 1) % count;
        int hover = -1;
        for (int i = 0; i < Mathf.Min(count, MaxChoices); i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(choiceTexts[i].rectTransform, Input.mousePosition, CanvasCamera()))
                hover = i;
        if (hover >= 0 && (Input.GetAxisRaw("Mouse X") != 0f || Input.GetAxisRaw("Mouse Y") != 0f || click)) selected = hover;
        if (confirm || (click && hover >= 0)) Choose(selected);
    }

    private Camera CanvasCamera()
    {
        Canvas c = GetComponent<Canvas>();
        return c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
    }

    private void Refresh()
    {
        Dialogue.Line line = Runner.Current;
        if (line == null) return;
        lineText.text = line.text.Substring(0, Mathf.Clamp((int)shownChars, 0, line.text.Length));
        bool choices = line.choices.Count > 0 && !Typing;
        float y = ChoiceTop;
        for (int i = 0; i < MaxChoices; i++)
        {
            bool on = choices && i < line.choices.Count;
            choiceTexts[i].enabled = on;
            if (!on) continue;
            Text t = choiceTexts[i];
            t.text = (i + 1) + ".  " + line.choices[i].text;
            t.color = i == selected ? ChoiceHover : ChoiceColor;
            // длинный ответ переносится на вторую строку -- следующий ставим ниже на его настоящую высоту (не налезают)
            float h = ChoiceHeight(t);
            RectTransform rt = t.rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            rt.anchoredPosition = new Vector2(i == selected ? 300f : 290f, y);
            y -= h + ChoiceGap;
        }
        hint.enabled = !Typing && line.choices.Count == 0 && !screaming;
        // плашка: от имени до последнего ответа (или до подсказки под репликой)
        float bottom = choices ? y + ChoiceGap : 420f - Mathf.Max(60f, Mathf.Ceil(lineText.preferredHeight)) - 10f;
        if (hint.enabled) bottom = Mathf.Min(bottom, 90f - 40f);
        backing.offsetMin = new Vector2(backing.offsetMin.x, Mathf.Max(20f, bottom - 26f));
        hint.text = string.IsNullOrEmpty(line.next) || !string.IsNullOrEmpty(line.loadScene) ? "Space — закончить" : "Space — дальше";
    }

    private const float ChoiceTop = 250f, ChoiceLine = 48f, ChoiceGap = 6f;

    // Высота ответа по тексту с переносами (не меньше одной строки)
    public static float ChoiceHeight(Text t) => Mathf.Max(ChoiceLine, Mathf.Ceil(t.preferredHeight) + 4f);

    public Text ChoiceText(int i) => choiceTexts[i];

    // Заглушка голоса: короткий «слог» с разной высотой
    private void Blip()
    {
        if (Runner.Current.voice != null) return;
        float basePitch = OtherSpeaker ? playerVoicePitch : npc != null ? npc.voicePitch : 1f;
        voice.pitch = screaming ? basePitch * Random.Range(1.7f, 2.3f) : basePitch * Random.Range(0.88f, 1.15f);
        voice.PlayOneShot(blip, screaming ? 0.85f : 0.55f);
    }

    // ---------------- заморозка игры ----------------

    private void Freeze()
    {
        prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        wasAudioPaused = AudioListener.pause;
        // фоновая музыка (2D-звук по кругу: LevelMusic, музыка вечеринки, йоги) -- не замирает
        music.Clear();
        foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (s.isPlaying && s.loop && s.spatialBlend <= 0.01f && !s.ignoreListenerPause)
            {
                s.ignoreListenerPause = true;
                music.Add(s);
            }
        AudioListener.pause = true;                     // звуки игры замирают, голос и музыка -- нет (ignoreListenerPause)
        wasLocked = PlayerInputLock.Locked;
        PlayerInputLock.Locked = true;
        movement = FindFirstObjectByType<KnightMovement>();
        if (movement != null)
        {
            movementWasEnabled = movement.enabled;
            movement.enabled = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // HUD (портрет, хотбар, патроны, подписи) -- спрятать, чтобы не лез на текст разговора
        Canvas own = GetComponent<Canvas>();
        hidden.Clear();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c != own && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace && c.sortingOrder < own.sortingOrder)
            {
                c.enabled = false;
                hidden.Add(c);
            }
    }

    private void Unfreeze()
    {
        Time.timeScale = prevTimeScale;
        AudioListener.pause = wasAudioPaused;
        foreach (AudioSource s in music) if (s != null) s.ignoreListenerPause = false;
        music.Clear();
        PlayerInputLock.Locked = wasLocked;
        if (movement != null && movementWasEnabled) movement.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;     // как после паузы: обратно в игру с захваченной мышью
        Cursor.visible = false;
        foreach (Canvas c in hidden) if (c != null) c.enabled = true;
        hidden.Clear();
    }

    // ---------------- Build ----------------

    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");   // с кириллицей
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;                       // над HUD (100), под паузой (300)
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.ignoreListenerPause = true;
        voice.spatialBlend = 0f;
        blip = MakeBlip();
        stage = gameObject.AddComponent<DialogueStage>();

        prompt = NewText("Prompt", transform, 32, TextAnchor.MiddleCenter, Color.white);
        Place(prompt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(800f, 50f));
        prompt.enabled = false;
        KeyText.Attach(prompt);                                  // [E] -- картинкой кнопки

        RectTransform content = NewRect("Content", transform);
        Stretch(content);
        group = content.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.alpha = 0f;

        // плашка под текстом: чёрная полупрозрачная, со скруглёнными углами; высота -- по ответам (Refresh)
        Image dark = NewRect("Backing", content).gameObject.AddComponent<Image>();
        dark.sprite = RoundedSprite();
        dark.type = Image.Type.Sliced;
        dark.color = new Color(0f, 0f, 0f, shade);
        dark.raycastTarget = false;
        backing = dark.rectTransform;
        backing.anchorMin = backing.anchorMax = Vector2.zero;
        backing.pivot = Vector2.zero;
        backing.offsetMin = new Vector2(220f, 60f);
        backing.offsetMax = new Vector2(1700f, 470f + 30f);

        nameText = NewText("Name", content, 36, TextAnchor.UpperLeft, NameColor);
        nameText.fontStyle = FontStyle.Bold;
        PlaceBottom(nameText.rectTransform, new Vector2(260f, 470f), new Vector2(1400f, 50f));
        lineText = NewText("Line", content, 38, TextAnchor.UpperLeft, new Color(0.96f, 0.95f, 0.92f));
        PlaceBottom(lineText.rectTransform, new Vector2(260f, 420f), new Vector2(1400f, 150f));
        for (int i = 0; i < MaxChoices; i++)
        {
            choiceTexts[i] = NewText("Choice" + (i + 1), content, 34, TextAnchor.UpperLeft, ChoiceColor);
            PlaceBottom(choiceTexts[i].rectTransform, new Vector2(290f, 250f - i * 54f), new Vector2(1300f, 48f));
        }
        hint = NewText("Hint", content, 28, TextAnchor.UpperRight, new Color(1f, 1f, 1f, 0.6f));
        PlaceBottom(hint.rectTransform, new Vector2(1260f, 90f), new Vector2(400f, 40f));
        KeyText.Attach(hint).iconScale = 1.7f;             // кнопка -- чуть выше строки, внутри плашки (а не на полэкрана вниз)
        content.gameObject.SetActive(false);
    }

    private Text NewText(string name, Transform parent, int size, TextAnchor anchor, Color color)
    {
        Text t = NewRect(name, parent).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Shadow s = t.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0f, 0f, 0f, 0.8f);
        s.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    private static void PlaceBottom(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // Белый прямоугольник со скруглёнными углами (радиус 18) для 9-slice; цвет и прозрачность -- у Image
    private static Sprite RoundedSprite()
    {
        const int n = 64, r = 18;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
    }

    // «Слог» заглушки: 70 мс тона с мягкой атакой и затуханием
    private static AudioClip MakeBlip()
    {
        const int rate = 22050;
        int n = (int)(rate * 0.07f);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Min(1f, i / (rate * 0.005f)) * Mathf.Exp(-t * 38f);
            float wave = Mathf.Sin(2f * Mathf.PI * 420f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 840f * t);
            data[i] = wave * env * 0.5f;
        }
        AudioClip clip = AudioClip.Create("DialogueBlip", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
