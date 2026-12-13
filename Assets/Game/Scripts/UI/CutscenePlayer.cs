using System;
using UnityEngine;
using UnityEngine.UI;

// Проигрывает кат-сцену (Cutscene) поверх всего: картинки во весь экран с медленным наездом, текст печатается по буквам
// на тёмной полосе внизу шрифтом игры (Pirata One), у каждого слайда своя музыкальная петля.
// Каждый слайд ждёт игрока (порядок -- CutsceneFlow):
//  - пробел / Enter / ЛКМ, пока текст печатается -- дописать сразу; когда дописан -- следующий слайд;
//  - через 3 с после того, как текст дописан, внизу по центру мигает подсказка «Press SPACE to continue»;
//  - после последнего слайда -- финальный аккорд и затемнение;
//  - пропустить всю сцену: удерживать Esc ~1 с (подсказка справа внизу появляется при нажатии Esc).
public class CutscenePlayer : MonoBehaviour
{
    public const float SkipHoldTime = 0.9f;
    private const float SkipFade = 0.5f, FlashTime = 0.35f, SkipHintTime = 2.5f, LoopFade = 0.25f;
    private static readonly Color TextColor = new Color(1f, 0.93f, 0.8f);

    public static bool IsPlaying => current != null;
    private static CutscenePlayer current;

    private Cutscene scene;
    private CutsceneFlow flow;
    private Action onFinished;
    private AudioSource sting;
    private readonly AudioSource[] loops = new AudioSource[2];
    private int loopNow;
    private RawImage back, front;
    private Image flash, black, skipBar;
    private Text caption, nextHint, skipHint;
    private CanvasGroup skipGroup;
    private RectTransform rootRect;
    private float clock;           // свои часы: подвисание (загрузка уровня в фоне) не съедает печать текста и переходы
    private const float MaxStep = 0.1f;
    private float hold, skipHintUntil = -1f, skipAt = -1f;
    private int shown = -1;
    private bool finished, destroyOnFinish;

    // destroyOnFinish = false -- после конца остаётся чёрный экран (пока грузится следующая сцена, меню не мелькает)
    public static CutscenePlayer Play(Cutscene cutscene, Action onFinished, bool destroyOnFinish = true)
    {
        if (current != null) Destroy(current.gameObject);
        GameObject go = new GameObject("Cutscene", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        CutscenePlayer p = go.AddComponent<CutscenePlayer>();
        p.scene = cutscene;
        p.onFinished = onFinished;
        p.destroyOnFinish = destroyOnFinish;
        p.Build();
        current = p;
        return p;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    // ---------------- Build ----------------

    private void Build()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;   // над меню и всем HUD
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        rootRect = (RectTransform)transform;

        Image bg = Fill("Black", Color.black);
        bg.raycastTarget = true;     // меню под кат-сценой не нажимается
        back = FillRaw("Back");
        front = FillRaw("Front");

        Image band = Fill("TextBand", Color.white);   // тёмная полоса под текстом: снизу плотнее
        band.sprite = Sprite.Create(GradientTexture(), new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f));
        RectTransform br = band.rectTransform;
        br.anchorMin = new Vector2(0f, 0f);
        br.anchorMax = new Vector2(1f, 0f);
        br.pivot = new Vector2(0.5f, 0f);
        br.sizeDelta = new Vector2(0f, 360f);
        flash = Fill("Flash", new Color(1f, 1f, 1f, 0f));   // над полосой: вспышка на весь кадр, текст ещё не начат

        Font font = Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        caption = SpeedLines.NewText("Caption", transform, font, 64);
        caption.horizontalOverflow = HorizontalWrapMode.Wrap;
        caption.supportRichText = true;
        caption.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);
        caption.GetComponent<Shadow>().effectDistance = new Vector2(5f, -6f);
        RectTransform cr = caption.rectTransform;
        cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 0f);
        cr.anchoredPosition = new Vector2(0f, 120f);
        cr.sizeDelta = new Vector2(1700f, 170f);

        nextHint = SpeedLines.NewText("NextHint", transform, font, 40);
        nextHint.text = "Press SPACE to continue";
        nextHint.GetComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        nextHint.GetComponent<Shadow>().enabled = false;
        RectTransform nr = nextHint.rectTransform;
        nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(0.5f, 0f);
        nr.anchoredPosition = new Vector2(0f, 34f);
        nr.sizeDelta = new Vector2(800f, 60f);

        black = Fill("FadeBlack", new Color(0f, 0f, 0f, 1f));

        GameObject hint = new GameObject("SkipHint", typeof(RectTransform), typeof(CanvasGroup));
        hint.transform.SetParent(transform, false);
        skipGroup = hint.GetComponent<CanvasGroup>();
        skipGroup.alpha = 0f;
        RectTransform hr = (RectTransform)hint.transform;
        hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(1f, 0f);
        hr.anchoredPosition = new Vector2(-50f, 34f);
        hr.sizeDelta = new Vector2(360f, 50f);
        skipHint = SpeedLines.NewText("Text", hint.transform, font, 32);
        skipHint.text = "Hold ESC to skip";
        skipHint.color = new Color(1f, 1f, 1f, 0.85f);
        skipHint.alignment = TextAnchor.MiddleRight;
        skipHint.GetComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        skipHint.GetComponent<Shadow>().enabled = false;
        Stretch(skipHint.rectTransform);
        skipBar = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        skipBar.transform.SetParent(hint.transform, false);
        skipBar.color = new Color(1f, 0.93f, 0.8f, 0.9f);
        skipBar.raycastTarget = false;
        RectTransform sr = skipBar.rectTransform;
        sr.anchorMin = sr.anchorMax = new Vector2(1f, 0f);
        sr.pivot = new Vector2(1f, 0.5f);
        sr.anchoredPosition = new Vector2(0f, -2f);
        sr.sizeDelta = new Vector2(0f, 4f);

        if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();   // в меню своего «уха» нет
        sting = NewSource(false);
        loops[0] = NewSource(true);
        loops[1] = NewSource(true);

        Cursor.visible = false;
        if (scene != null && scene.slides.Count > 0)
        {
            flow = new CutsceneFlow(scene, clock);
            StartSlideAudio();
        }
    }

    private AudioSource NewSource(bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    private Image Fill(string name, Color c)
    {
        Image img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(transform, false);
        img.color = c;
        img.raycastTarget = false;
        Stretch(img.rectTransform);
        return img;
    }

    private RawImage FillRaw(string name)
    {
        RawImage img = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        img.transform.SetParent(transform, false);
        img.raycastTarget = false;
        img.enabled = false;
        Stretch(img.rectTransform);
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Texture2D GradientTexture()
    {
        Texture2D tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++)
        {
            float k = 1f - y / 63f;
            tex.SetPixel(0, y, new Color(0f, 0f, 0f, 0.8f * k * k * (3f - 2f * k)));
        }
        tex.Apply();
        return tex;
    }

    // ---------------- Play ----------------

    void Update()
    {
        if (finished) return;
        if (flow == null)
        {
            Finish();
            return;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        clock += dt;
        float now = clock;
        HandleSkip(dt);
        if (skipAt < 0f && AdvancePressed()) Press();

        int i = flow.Index;
        Cutscene.Slide s = flow.Slide;
        float local = now - flow.SlideStart;
        if (i != shown)
        {
            if (shown >= 0)
            {
                back.texture = front.texture;
                back.uvRect = front.uvRect;
                back.enabled = front.enabled;
            }
            front.texture = s.image;
            front.enabled = s.image != null;
            shown = i;
        }

        float alpha = scene.SlideAlpha(i, local);
        front.uvRect = Frame(s, local);
        front.color = new Color(1f, 1f, 1f, i == 0 ? 1f : alpha);
        if (alpha >= 1f) back.enabled = false;
        flash.color = new Color(1f, 1f, 1f, s.flash ? Mathf.Clamp01(1f - local / FlashTime) : 0f);

        // текст: по буквам; ещё не напечатанное -- прозрачное, чтобы строки не прыгали
        string text = s.text ?? "";
        int n = flow.VisibleChars(now);
        caption.text = n >= text.Length ? text : text.Substring(0, n) + "<color=#00000000>" + text.Substring(n) + "</color>";
        caption.color = TextColor;

        // подсказка «пробел»: появляется через hintDelay, потом мягко дышит
        float hintA = flow.HintAlpha(now) * (0.75f + 0.25f * Mathf.Sin(now * 3f));
        nextHint.color = new Color(TextColor.r, TextColor.g, TextColor.b, skipAt >= 0f ? 0f : hintA);

        float end = Mathf.Max(i == 0 ? 1f - alpha : 0f, flow.EndBlack(now));
        if (skipAt >= 0f) end = Mathf.Max(end, (now - skipAt) / SkipFade);
        end = Mathf.Clamp01(end);
        black.color = new Color(0f, 0f, 0f, end);
        UpdateMusic(dt, i == 0 ? alpha : 1f, end);

        bool over = flow.Finished(now) || (skipAt >= 0f && now - skipAt >= SkipFade);
        if (over) Finish();
    }

    // Нажатие «дальше» (пробел / Enter / ЛКМ)
    internal CutsceneFlow.Step Press()
    {
        if (flow == null || finished) return CutsceneFlow.Step.None;
        CutsceneFlow.Step step = flow.Advance(clock);
        if (step == CutsceneFlow.Step.NextSlide) StartSlideAudio();
        else if (step == CutsceneFlow.Step.Ended) EndAudio();
        return step;
    }

    private static bool AdvancePressed() =>
        Input.GetKeyDown(KeyBindings.Map(KeyCode.Space)) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
        Input.GetMouseButtonDown(0);

    // Музыка слайда: удар поверх, петля сменяет прошлую с коротким переходом
    private void StartSlideAudio()
    {
        Cutscene.Slide s = flow.Slide;
        if (s.sting != null) sting.PlayOneShot(s.sting, scene.musicVolume);
        loopNow = 1 - loopNow;
        AudioSource next = loops[loopNow];
        next.Stop();
        next.clip = s.loop;
        next.volume = scene.musicVolume;
        if (s.loop != null) next.Play();
    }

    private void EndAudio()
    {
        if (scene.endSting != null) sting.PlayOneShot(scene.endSting, scene.musicVolume);
        loopNow = 1 - loopNow;   // обе петли гаснут
        loops[loopNow].Stop();
    }

    private void UpdateMusic(float dt, float fadeIn, float black)
    {
        float k = scene.musicVolume * fadeIn * (1f - black * black);
        for (int j = 0; j < loops.Length; j++)
        {
            AudioSource src = loops[j];
            if (!src.isPlaying) continue;
            if (j == loopNow) src.volume = k;
            else
            {
                src.volume = Mathf.MoveTowards(src.volume, 0f, dt * scene.musicVolume / LoopFade);
                if (src.volume <= 0f) src.Stop();
            }
        }
        if (skipAt >= 0f || flow.Ending) sting.volume = 1f - black;   // финальный аккорд гаснет вместе с картинкой
    }

    // Кадр картинки: закрыть весь экран (лишнее по краям обрезается), за moveTime наехать в zoom раз и сдвинуться по pan
    private Rect Frame(Cutscene.Slide s, float local)
    {
        if (s.image == null) return new Rect(0f, 0f, 1f, 1f);
        Vector2 size = rootRect.rect.size;
        float screen = size.y > 0f ? size.x / size.y : 16f / 9f;
        float pic = s.image.width / (float)Mathf.Max(1, s.image.height);
        float w = pic > screen ? screen / pic : 1f;
        float h = pic > screen ? 1f : pic / screen;
        float p = s.moveTime > 0f ? Mathf.Clamp01(local / s.moveTime) : 1f;
        p = 1f - (1f - p) * (1f - p);                     // к концу замедляется и встаёт
        float z = Mathf.Lerp(1f, Mathf.Max(1f, s.zoom), p);
        w /= z;
        h /= z;
        float k = p * 2f - 1f;
        float cx = 0.5f + s.pan.x * (1f - w) * 0.5f * k;
        float cy = 0.5f + s.pan.y * (1f - h) * 0.5f * k;
        if (s.shake > 0f)
        {
            float a = s.shake * 0.012f * Mathf.Clamp01(1f - local / 0.6f);
            cx += (Mathf.PerlinNoise(local * 40f, 0.3f) - 0.5f) * 2f * a;
            cy += (Mathf.PerlinNoise(0.7f, local * 40f) - 0.5f) * 2f * a;
        }
        cx = Mathf.Clamp(cx, w * 0.5f, 1f - w * 0.5f);
        cy = Mathf.Clamp(cy, h * 0.5f, 1f - h * 0.5f);
        return new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h);
    }

    private void HandleSkip(float dt)
    {
        if (skipAt >= 0f) return;
        bool holding = Input.GetKey(KeyCode.Escape);
        if (holding) skipHintUntil = clock + SkipHintTime;
        hold = holding ? hold + dt : 0f;
        skipBar.rectTransform.sizeDelta = new Vector2(240f * Mathf.Clamp01(hold / SkipHoldTime), 4f);
        skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, clock < skipHintUntil ? 1f : 0f, dt * 4f);
        if (hold >= SkipHoldTime) skipAt = clock;
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        black.color = Color.black;
        skipGroup.alpha = 0f;
        nextHint.color = Color.clear;
        foreach (AudioSource src in loops) src.Stop();
        Action done = onFinished;
        onFinished = null;
        done?.Invoke();
        if (destroyOnFinish) Destroy(gameObject);
    }
}
