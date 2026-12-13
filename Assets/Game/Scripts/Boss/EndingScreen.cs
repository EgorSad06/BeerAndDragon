using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Финал игры (после «Ты меня спас!» у принцессы Тето, TetoPrincess.StartEnding): экран уходит в чёрное, две
// картинки-«катсцена» (пиксель-арт, Resources/UI/Ending/ending_1, ending_2 -- tools/sprites/ending_pictures.py)
// по очереди проявляются и медленно наезжают; потом на чёрном выпрыгивает лимон и говорит «Спасибо за игру, это
// конец!» -- и игра уходит в главное меню. Пробел / Enter / E / клик -- к следующей картинке (не раньше чем через
// полсекунды). Под картинками -- подписи (Captions): победа, медаль. Пока идёт -- управление заперто, музыка уровня
// и ветер затихают, играет своя весёлая музыка (Resources/Music/ending_victory -- tools/audio/ending_victory_music.py),
// у меню она затихает. Холст поверх всего (sortingOrder 300).
public class EndingScreen : MonoBehaviour
{
    public const string Res = "UI/Ending/";
    public const string Line = "Спасибо за игру, это конец!";
    public const string MusicClip = "ending_victory";
    // подписи к картинкам: заголовок и строка под ним
    public static readonly string[][] Captions =
    {
        new[] { "ПОБЕДА! УРА! УРА-А-А!", "Вендиго повержен, принцесса Тето спасена. Всё круто!" },
        new[] { "ВОТ ТЕБЕ МЕДАЛЬ, РЫЦАРЬ!", "Порядок в королевстве восстановлен." },
    };

    public static bool Running { get; private set; }
    public static string Stage { get; private set; } = "";     // для тестов: fade / picture1 / picture2 / lemon / menu
    public static float Speed = 1f;                             // тесты ускоряют

    public string menuScene = "MainMenu";
    public float pictureTime = 5f, fadeTime = 0.9f, lemonTime = 4.5f;
    public float musicVolume = 0.45f;

    private Image black;
    private RawImage picture, lemon;
    private AspectRatioFitter fitter;
    private RectTransform pictureRt, lemonRt, bubbleRt;
    private Text say, title, sub;
    private RectTransform captionRt;
    private Image band;
    private AudioSource music;
    private Font font;

    public static EndingScreen Play(string menu = "MainMenu")
    {
        if (Running) return null;
        var go = new GameObject("EndingScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(go);
        var e = go.AddComponent<EndingScreen>();
        e.menuScene = menu;
        return e;
    }

    void Awake()
    {
        Running = true;
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        Stretch(black.rectTransform, transform);
        black.color = new Color(0f, 0f, 0f, 0f);

        var frame = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
        Stretch(frame, transform);
        picture = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
        pictureRt = picture.rectTransform;
        pictureRt.SetParent(frame, false);
        pictureRt.anchorMin = pictureRt.anchorMax = pictureRt.pivot = new Vector2(0.5f, 0.5f);
        fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        picture.color = new Color(1f, 1f, 1f, 0f);
        picture.raycastTarget = false;

        // подпись: тёмная полоса внизу, крупный жёлтый заголовок и белая строка
        band = new GameObject("CaptionBand", typeof(RectTransform)).AddComponent<Image>();
        captionRt = band.rectTransform;
        captionRt.SetParent(transform, false);
        captionRt.anchorMin = new Vector2(0f, 0f);
        captionRt.anchorMax = new Vector2(1f, 0f);
        captionRt.pivot = new Vector2(0.5f, 0f);
        captionRt.anchoredPosition = new Vector2(0f, 40f);
        captionRt.sizeDelta = new Vector2(0f, 190f);
        band.color = new Color(0f, 0f, 0f, 0f);
        band.raycastTarget = false;
        title = Label("Title", captionRt, 76, new Color(1f, 0.84f, 0.2f), new Vector2(0f, 38f));
        sub = Label("Sub", captionRt, 40, Color.white, new Vector2(0f, -48f));

        lemon = new GameObject("Lemon", typeof(RectTransform)).AddComponent<RawImage>();
        lemonRt = lemon.rectTransform;
        lemonRt.SetParent(transform, false);
        lemonRt.anchorMin = lemonRt.anchorMax = new Vector2(0.5f, 0.5f);
        lemonRt.pivot = new Vector2(0.5f, 0f);
        lemonRt.anchoredPosition = new Vector2(-480f, -380f);
        lemon.texture = Resources.Load<Texture2D>(Res + "lemon");
        float aspect = lemon.texture != null ? lemon.texture.width / (float)lemon.texture.height : 0.72f;
        lemonRt.sizeDelta = new Vector2(560f * aspect, 560f);
        lemon.raycastTarget = false;
        lemon.gameObject.SetActive(false);

        // облачко речи: белая плашка с чёрной обводкой и хвостиком к лимону
        var bubble = new GameObject("Bubble", typeof(RectTransform)).AddComponent<Image>();
        bubbleRt = bubble.rectTransform;
        bubbleRt.SetParent(transform, false);
        bubbleRt.anchorMin = bubbleRt.anchorMax = new Vector2(0.5f, 0.5f);
        bubbleRt.pivot = new Vector2(0f, 0.5f);
        bubbleRt.anchoredPosition = new Vector2(-240f, 110f);
        bubbleRt.sizeDelta = new Vector2(980f, 150f);
        bubble.color = Color.white;
        var o = bubble.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.1f, 0.08f, 0.02f);
        o.effectDistance = new Vector2(6f, -6f);
        var tail = new GameObject("Tail", typeof(RectTransform)).AddComponent<Image>();
        tail.rectTransform.SetParent(bubbleRt, false);
        tail.rectTransform.anchorMin = tail.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        tail.rectTransform.anchoredPosition = new Vector2(4f, -50f);
        tail.rectTransform.sizeDelta = new Vector2(56f, 56f);
        tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        tail.color = Color.white;
        tail.transform.SetAsFirstSibling();
        say = new GameObject("Say", typeof(RectTransform)).AddComponent<Text>();
        Stretch(say.rectTransform, bubbleRt);
        say.rectTransform.offsetMin = new Vector2(30f, 10f);
        say.rectTransform.offsetMax = new Vector2(-30f, -10f);
        say.font = font;
        say.fontSize = 58;
        say.fontStyle = FontStyle.Bold;
        say.color = new Color(0.16f, 0.12f, 0.03f);
        say.alignment = TextAnchor.MiddleCenter;
        say.horizontalOverflow = HorizontalWrapMode.Wrap;
        say.verticalOverflow = VerticalWrapMode.Overflow;
        say.raycastTarget = false;
        say.text = "";
        bubbleRt.gameObject.SetActive(false);
    }

    void Start() => StartCoroutine(Run());

    void OnDestroy()
    {
        Running = false;
        Speed = 1f;
    }

    private Text Label(string name, RectTransform parent, int size, Color c, Vector2 pos)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        RectTransform rt = t.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(1800f, size * 1.3f);
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = c;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.12f, 0.02f, 0.04f, 1f);
        o.effectDistance = new Vector2(4f, -4f);
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
        sh.effectDistance = new Vector2(2f, -7f);
        return t;
    }

    // подпись к картинке i (null -- спрятать); a -- прозрачность, pop -- «выпрыгивает» заголовок
    private void Caption(string[] c, float a, float pop)
    {
        bool on = c != null && a > 0.001f;
        captionRt.gameObject.SetActive(on);
        CaptionText = on ? c[0] + " / " + (c.Length > 1 ? c[1] : "") : "";
        if (!on) return;
        title.text = c[0];
        sub.text = c.Length > 1 ? c[1] : "";
        band.color = new Color(0f, 0f, 0f, 0.55f * a);
        title.color = new Color(1f, 0.84f, 0.2f, a);
        sub.color = new Color(1f, 1f, 1f, a);
        float wob = Mathf.Sin(Time.unscaledTime * 6f) * 2.5f;
        title.rectTransform.localScale = Vector3.one * pop;
        title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wob);
    }

    // своя музыка: ветер и фон уровня -- прочь
    private void StartMusic()
    {
        LevelMusic.Hush(this, true);
        LevelMusic.Ambient(false);
        LevelMusic.FadeOutAll(1.2f);
        AudioClip clip = Resources.Load<AudioClip>("Music/" + MusicClip);
        if (clip == null) return;
        music = gameObject.AddComponent<AudioSource>();
        music.clip = clip;
        music.loop = true;
        music.spatialBlend = 0f;
        music.ignoreListenerPause = true;
        music.volume = 0f;
        music.Play();
    }

    public static float MusicLevel { get; private set; }       // для тестов: громкость своей музыки сейчас

    void Update()
    {
        if (music == null) return;
        float target = Stage == "menu" ? 0f : musicVolume;
        music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * musicVolume / (Stage == "menu" ? 1.2f : 1.5f));
        MusicLevel = music.isPlaying ? music.volume : 0f;
    }

    private IEnumerator Run()
    {
        Stage = "fade";
        PlayerInputLock.Locked = true;
        StartMusic();
        for (float t = 0f; t < 1f; t += Dt() / (fadeTime * 1.4f))
        {
            black.color = new Color(0f, 0f, 0f, t);
            yield return null;
        }
        black.color = Color.black;

        for (int i = 1; i <= 2; i++)
        {
            var tex = Resources.Load<Texture2D>(Res + "ending_" + i);
            if (tex == null) continue;
            Stage = "picture" + i;
            picture.texture = tex;
            fitter.aspectRatio = tex.width / (float)tex.height;
            string[] cap = Captions[Mathf.Min(i - 1, Captions.Length - 1)];
            float shown = 0f;
            yield return Show(t => { picture.color = new Color(1f, 1f, 1f, t); Caption(cap, t, Pop(shown)); }, pictureTime,
                k => { pictureRt.localScale = Vector3.one * Mathf.Lerp(1f, 1.07f, k); shown += Dt(); });
            Caption(null, 0f, 1f);
        }

        Stage = "lemon";
        lemon.gameObject.SetActive(true);
        bubbleRt.gameObject.SetActive(true);
        say.text = "";
        float typed = 0f, popT = 0f;
        yield return Show(t => { lemon.color = new Color(1f, 1f, 1f, t); bubbleRt.localScale = Vector3.one * (t < 1f ? t : 1f); },
            lemonTime, k =>
            {
                popT += Dt();
                float pop = popT < 0.45f ? Mathf.Sin(popT / 0.45f * Mathf.PI * 0.5f) * (1f + 0.25f * Mathf.Sin(popT / 0.45f * Mathf.PI)) : 1f;
                float bob = Mathf.Sin(popT * 3.2f) * 0.03f;
                lemonRt.localScale = new Vector3(1f - bob, 1f + bob, 1f) * pop;
                typed += Dt() * 26f;
                say.text = Line.Substring(0, Mathf.Clamp(Mathf.FloorToInt(typed), 0, Line.Length));
            });

        Stage = "menu";
        PlayerInputLock.Locked = false;
        PlayerInputLock.WeaponsBlocked = false;
        SceneCarry.DontCarry = true;                       // в меню ничего не уносим
        if (Application.CanStreamedLevelBeLoaded(menuScene)) LoadingScreen.Load(menuScene);
        else GameLog.Info("Ending", "Нет сцены " + menuScene + " в сборке");
        yield return null;
        while (LoadingScreen.Loading) yield return null;
        for (int i = 0; i < 5; i++) yield return null;
        Destroy(gameObject);
    }

    // проявить (fade 0 -> 1), подержать hold (или до нажатия), убрать; tick(k) -- каждый кадр, k 0..1 за всё время
    private IEnumerator Show(System.Action<float> fade, float hold, System.Action<float> tick)
    {
        float total = fadeTime * 2f + hold, t = 0f;
        bool skip = false;
        while (t < total)
        {
            t += Dt();
            float k = Mathf.Clamp01(t / total);
            float a = t < fadeTime ? t / fadeTime : t > total - fadeTime ? (total - t) / fadeTime : 1f;
            fade(Mathf.Clamp01(a));
            tick(k);
            if (!skip && t > fadeTime + 0.5f && t < total - fadeTime && Pressed())
            {
                skip = true;
                t = total - fadeTime;                      // сразу к затуханию
            }
            yield return null;
        }
        fade(0f);
    }

    // заголовок выпрыгивает: больше -- и пружинит к 1
    private static float Pop(float t)
    {
        if (t < 0.35f) return Mathf.Lerp(0.4f, 1.15f, t / 0.35f);
        return 1f + 0.15f * Mathf.Exp(-(t - 0.35f) * 6f) * Mathf.Cos((t - 0.35f) * 18f);
    }

    public static string CaptionText { get; private set; } = "";

    private static bool Pressed() =>
        Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
        || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0);

    private static float Dt() => Mathf.Min(Time.unscaledDeltaTime, 0.1f) * Speed;

    private static void Stretch(RectTransform rt, Transform parent)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
