using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

// Переход на другую сцену -- спиралью с размытием (шейдер Resources/UI/Transition/Swirl):
//  - кадр игры закручивается в размытую воронку к центру;
//  - есть видео (cutscene) -- оно проявляется из такой же воронки (раскручивается), играет по центру без
//    растяжения (по краям чёрное, на полосах радужные надписи LeftCaption / RightCaption), со звуком; пропустить -- Space / Enter / E / Esc; в конце (или при пропуске)
//    видео снова закручивается и звук затихает;
//  - сцена грузится заранее (пока идёт видео или крутится кадр) и включается, когда воронка готова; её первый кадр
//    раскручивается из воронки -- и игра идёт дальше.
// Пока идёт переход, управление игроком заблокировано.
// Вызывают: диалог (loadScene + cutscene у реплики или ответа), заглушка задания второго уровня.
public class SceneTransition : MonoBehaviour
{
    public const float SwirlIn = 1.1f;          // кадр игры -> воронка
    public const float SwirlOut = 1.0f;         // воронка -> картинка (видео, новая сцена)
    public const float Overlap = 0.45f;         // доля SwirlIn, на которой уже проявляется следующая картинка
    public const float VideoSwirl = 0.9f;       // конец видео -> воронка
    public const string LeftCaption = "ЗАГРУЗКА", RightCaption = "МОЗГА";   // радужные надписи на полосах по бокам видео

    public static bool Busy { get; private set; }
    public static string LastScene { get; private set; }
    // Сейчас играет видео (для проверок: время и пропуск)
    public static VideoPlayer Video { get; private set; }

    private static bool skipRequested;

    // Пропустить видео (то же, что Space / E / Esc)
    public static void SkipVideo() => skipRequested = true;

    private Image black;
    private Shader swirl;

    // Закрутить кадр, показать видео (null -- без видео) и загрузить сцену
    public static void Load(string scene, VideoClip cutscene = null)
    {
        LastScene = scene;
        if (!Application.isPlaying || Busy) return;
        SceneCarry.Capture(scene);                                   // предметы, патроны и здоровье -- с собой
        var go = new GameObject("SceneTransition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(go);
        var t = go.AddComponent<SceneTransition>();
        t.Build();
        t.StartCoroutine(t.Run(scene, cutscene));
    }

    private void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;                      // над HUD (100), диалогом (250) и паузой (300)
        swirl = Resources.Load<Shader>("UI/Transition/Swirl");
        black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(transform, false);
        black.color = new Color(0f, 0f, 0f, 0f);
        Stretch(black.rectTransform);
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    // Картинка на весь экран (или по центру с сохранением пропорций) с материалом спирали
    private RawImage Layer(string name, Texture tex, float aspect, bool fit)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        img.transform.SetParent(transform, false);
        Stretch(img.rectTransform);
        if (fit)
        {
            var f = img.gameObject.AddComponent<AspectRatioFitter>();
            f.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            f.aspectRatio = aspect;
        }
        img.texture = tex;
        if (swirl != null)
        {
            img.material = new Material(swirl);
            img.material.SetFloat("_Aspect", aspect);
        }
        return img;
    }

    private static void Set(RawImage img, float amount, float alpha)
    {
        if (img == null) return;
        if (img.material != null && img.material.HasProperty("_Amount")) img.material.SetFloat("_Amount", amount);
        img.color = new Color(1f, 1f, 1f, alpha);
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    private IEnumerator Run(string scene, VideoClip cutscene)
    {
        Busy = true;
        PlayerInputLock.Locked = true;
        LevelMusic.FadeOutAll(SwirlIn);                     // фоновая музыка тонет вместе с кадром
        float screenAspect = (float)Screen.width / Mathf.Max(1, Screen.height);

        // кадр игры, на котором кончился разговор
        RenderTexture from = CaptureView();
        RawImage a = Layer("From", from, screenAspect, false);
        Set(a, 0f, 1f);
        black.color = Color.black;                      // под кадром -- чёрное (за краями видео тоже)

        AsyncOperation load = null;                     // сцена грузится заранее, включается после спирали
        VideoPlayer player = null;
        RenderTexture videoRt = null;
        if (cutscene != null)
        {
            videoRt = new RenderTexture((int)Mathf.Max(16, cutscene.width), (int)Mathf.Max(16, cutscene.height), 0);
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.clip = cutscene;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = videoRt;
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            player.isLooping = false;
            player.Prepare();                           // готовится, пока крутится кадр игры
        }

        if (player != null)
        {
            // кадр игры закручивается; на последней части из воронки проявляется видео
            float vAspect = cutscene.height > 0 ? (float)cutscene.width / cutscene.height : 16f / 9f;
            RawImage v = Layer("Video", videoRt, vAspect, true);
            Set(v, 1f, 0f);
            CanvasGroup captions = Captions(vAspect, screenAspect);
            float startV = SwirlIn * (1f - Overlap);
            bool started = false;
            for (float t = 0f; t < startV + SwirlOut; t += Time.unscaledDeltaTime)
            {
                Set(a, Ease(Mathf.Clamp01(t / SwirlIn)), 1f - Ease(Mathf.Clamp01((t - startV) / (SwirlIn - startV))));
                if (t >= startV)
                {
                    if (!started && player.isPrepared) { player.Play(); started = true; }
                    if (!started) { t -= Time.unscaledDeltaTime; yield return null; continue; }    // ждём видео
                    float k = Mathf.Clamp01((t - startV) / SwirlOut);
                    Set(v, 1f - Ease(k), Mathf.Clamp01(k * 3f));
                    if (captions != null) captions.alpha = Ease(k);
                    SetVolume(player, k);
                }
                yield return null;
            }
            Set(a, 1f, 0f);
            Set(v, 0f, 1f);
            if (captions != null) captions.alpha = 1f;
            SetVolume(player, 1f);
            if (!started) { while (!player.isPrepared) yield return null; player.Play(); }
            load = Preload(scene);                      // пока идёт видео

            // видео до конца или до пропуска
            bool ended = false;
            player.loopPointReached += _ => ended = true;
            skipRequested = false;
            Video = player;
            float shown = Time.unscaledTime;
            while (!ended && !skipRequested)
            {
                if (Time.unscaledTime - shown > 0.4f && SkipPressed()) break;
                yield return null;
            }
            Video = null;

            // видео закручивается в воронку и тонет в темноте, звук затихает
            for (float t = 0f; t < VideoSwirl; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / VideoSwirl);
                Set(v, Ease(k), 1f - Ease(Mathf.Clamp01((k - 0.55f) / 0.45f)));
                if (captions != null) captions.alpha = 1f - Ease(k);
                SetVolume(player, 1f - k);
                yield return null;
            }
            Set(v, 1f, 0f);
            player.Stop();
            Destroy(v.gameObject);
            if (captions != null) Destroy(captions.gameObject);
        }
        else
        {
            // без видео: кадр закручивается и уходит в темноту
            load = Preload(scene);
            for (float t = 0f; t < SwirlIn; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / SwirlIn);
                Set(a, Ease(k), 1f - Ease(Mathf.Clamp01((k - 0.6f) / 0.4f)));
                yield return null;
            }
            Set(a, 1f, 0f);
        }
        Destroy(a.gameObject);
        from.Release();
        if (videoRt != null) videoRt.Release();

        // новая сцена: её первый кадр раскручивается из воронки; пока грузится и разогревается -- экран загрузки
        Time.timeScale = 1f;
        bool loaded = false;
        if (load != null)
        {
            LoadingScreen.Show(0.2f);
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
            yield return null;                          // кадр новой сцене -- встать на место
            yield return null;
            yield return LoadingScreen.Settle();        // первые кадры собирают шейдеры -- ждём, пока пойдут ровно
            loaded = true;
        }
        else
        {
            Debug.LogError($"[BeerAndDragon] Сцена «{scene}» не добавлена в Build Settings.");
            HudMessages.Post($"Уровень «{scene}» ещё не готов");
        }
        RenderTexture to = CaptureView();
        RawImage c = Layer("To", to, screenAspect, false);
        Set(c, 1f, 0f);
        LoadingScreen.Hide(0.3f);
        for (float t = 0f; t < SwirlOut; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / SwirlOut);
            Set(c, 1f - Ease(k), Mathf.Clamp01(k * 2.5f));
            yield return null;
        }
        Set(c, 0f, 1f);
        if (loaded) yield return null;                  // раскрученный кадр совпадает с живой картинкой -- убираем
        c.gameObject.SetActive(false);
        to.Release();
        PlayerInputLock.Locked = false;
        Busy = false;
        Destroy(gameObject);
    }

    private CanvasGroup captionGroup;
    private RectTransform captionL, captionR;
    private float captionAspect;

    // Радужные надписи на чёрных полосах слева и справа от видео (ширина полос -- по экрану, каждый кадр)
    private CanvasGroup Captions(float videoAspect, float screenAspect)
    {
        var group = new GameObject("Captions", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
        group.transform.SetParent(transform, false);
        Stretch((RectTransform)group.transform);
        group.alpha = 0f;
        captionGroup = group;
        captionAspect = videoAspect;
        captionL = Caption(group.transform, LeftCaption);
        captionR = Caption(group.transform, RightCaption);
        LayoutCaptions();
        return group;
    }

    void LateUpdate() => LayoutCaptions();

    private void LayoutCaptions()
    {
        if (captionGroup == null) return;
        Rect area = ((RectTransform)transform).rect;
        float bar = (1f - Mathf.Min(1f, captionAspect / Mathf.Max(0.01f, area.width / Mathf.Max(1f, area.height)))) * 0.5f;
        bool show = bar >= 0.08f;                         // полосы узкие -- без надписей
        captionL.gameObject.SetActive(show);
        captionR.gameObject.SetActive(show);
        captionL.anchorMin = new Vector2(0f, 0.3f);
        captionL.anchorMax = new Vector2(bar, 0.7f);
        captionR.anchorMin = new Vector2(1f - bar, 0.3f);
        captionR.anchorMax = new Vector2(1f, 0.7f);
        // оба слова одного размера: по самому длинному, чтобы влезло в полосу
        int longest = Mathf.Max(LeftCaption.Length, RightCaption.Length, 1);
        int size = Mathf.Clamp(Mathf.FloorToInt((bar * area.width - 24f) / (longest * 0.66f)), 8, 120);
        captionL.GetComponent<Text>().fontSize = size;
        captionR.GetComponent<Text>().fontSize = size;
    }

    private static RectTransform Caption(Transform parent, string text)
    {
        var t = new GameObject(text, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(parent, false);
        var r = t.rectTransform;
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(-24f, 0f);            // отступ от краёв полосы
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");   // с кириллицей
        t.text = text.ToUpperInvariant();
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;     // слово не переносится по буквам
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        t.gameObject.AddComponent<RainbowText>();
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.9f);
        o.effectDistance = new Vector2(2f, -2f);
        return r;
    }

    // Начать грузить сцену, не включая её (null -- такой сцены нет в Build Settings)
    private static AsyncOperation Preload(string scene)
    {
        if (!Application.CanStreamedLevelBeLoaded(scene)) return null;
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op != null) op.allowSceneActivation = false;
        return op;
    }

    // Кадр камеры игрока (без HUD) в текстуру размером с экран; камеры нет -- чёрная текстура
    private static RenderTexture CaptureView()
    {
        var rt = new RenderTexture(Mathf.Max(16, Screen.width), Mathf.Max(16, Screen.height), 24);
        Camera cam = FurryEnemy.ViewCamera();
        if (cam == null)
        {
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prevActive;
            return rt;
        }
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        return rt;
    }

    private static void SetVolume(VideoPlayer p, float v)
    {
        if (p == null) return;
        for (ushort i = 0; i < p.audioTrackCount; i++) p.SetDirectAudioVolume(i, Mathf.Clamp01(v));
    }

    private static bool SkipPressed() =>
        Input.GetKeyDown(KeyBindings.Map(KeyCode.Space)) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyBindings.Map(KeyCode.E)) || Input.GetKeyDown(KeyCode.Escape);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Busy = false; LastScene = null; Video = null; skipRequested = false; }

    void OnDestroy()
    {
        if (!Busy) return;
        Busy = false;
        PlayerInputLock.Locked = false;
    }
}
