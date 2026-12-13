using UnityEngine;
using UnityEngine.UI;

// Экран боя с Вендиго: полоса здоровья, большой баннер, подсказка-клавиша над целью (с кольцом-таймером), рамка
// наведения Джавелина, облачко лимона, вспышка и «росчерк» удара мечом; на ракетах -- лёгкая дымка замедления по краям
// и кольцо-тайминг (растёт к белому кругу, в центре -- клавиша); режим клинка -- тёмный экран, линия будущего разреза
// и вспышки разрезов, у мышки -- стрелки «зажми и тяни»; фаза 3 -- прицел Джавелина (CLU): тёмная рамка, зелёная
// картинка, перекрестие, круглые кнопки режимов по краям, дальность, рамка захвата и кнопка «ОГОНЬ», когда захватил.
// Надписей-подсказок нет -- только клавиши. Всё -- в коде, своим Canvas поверх HUD.
public class WendigoFightUi : MonoBehaviour
{
    public Canvas Canvas { get; private set; }

    private Font font;
    private RectTransform barRoot, fill, prompt, lockBox, bubble;
    private Text barName, banner, bannerSub, promptText, bubbleText, lockText, timingKey;
    private Image ring, flash, slash, haze, blade, guide, timingBand, timingRing;
    private RectTransform timing;
    private float bandTarget = -1f, bandTol, timingT = 1f;
    private bool timingHit;
    private Image arrowL, arrowR, bubbleTail;
    private bool barOn;
    private RectTransform clu;
    private CanvasGroup cluGroup;
    private float cluA, cluWant;
    private Image[] cluButtons;
    private Image cluFire;
    private Text cluRange, cluFireText, cluFireKey;
    private static readonly string[] CluLabels = { "DAY", "WFOV", "NFOV", "SEEK", "NIGHT", "RNG", "CLU", "TOP", "DIR", "FLTR", "BCU", "HANG" };
    private static readonly Vector2[] CluSpots =
    {
        new Vector2(-330f, 430f), new Vector2(-110f, 430f), new Vector2(110f, 430f), new Vector2(330f, 430f),
        new Vector2(-820f, 250f), new Vector2(-820f, 20f), new Vector2(-820f, -210f),
        new Vector2(820f, 250f), new Vector2(820f, 20f), new Vector2(820f, -210f),
        new Vector2(-330f, -430f), new Vector2(330f, -430f),
    };
    private readonly Image[] cuts = new Image[6];
    private readonly float[] cutT = new float[6];
    private float bannerT, bannerTime, flashA, slashT = 1f, hazeA, hazeWant, bladeA, bladeWant;
    private int nextCut;

    public static WendigoFightUi Create()
    {
        var go = new GameObject("WendigoFightUi");
        var ui = go.AddComponent<WendigoFightUi>();
        ui.Build();
        return ui;
    }

    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Canvas = gameObject.AddComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas.sortingOrder = 60;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        flash = Img("Flash", transform, Color.clear, Vector2.zero, Vector2.zero);
        Stretch(flash.rectTransform);
        haze = Img("SlowmoHaze", transform, new Color(0.55f, 0.68f, 0.85f, 0f), Vector2.zero, Vector2.zero);
        haze.sprite = VignetteSprite();
        Stretch(haze.rectTransform);
        blade = Img("BladeTint", transform, new Color(0.02f, 0.05f, 0.14f, 0f), Vector2.zero, Vector2.zero);
        Stretch(blade.rectTransform);
        guide = Img("CutGuide", transform, new Color(0.7f, 0.95f, 1f, 0.8f), Vector2.zero, new Vector2(900f, 5f));
        guide.gameObject.SetActive(false);
        for (int i = 0; i < cuts.Length; i++)
        {
            cuts[i] = Img("Cut", transform, new Color(1f, 1f, 1f, 0f), Vector2.zero, new Vector2(2600f, 70f));
            cuts[i].sprite = SlashSprite();
            cutT[i] = 1f;
        }

        BuildClu();

        // полоса здоровья сверху
        barRoot = Rect("BossBar", transform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 70f));
        barName = Label("Name", barRoot, 34, TextAnchor.MiddleCenter, new Vector2(0f, 20f), new Vector2(900f, 40f));
        barName.color = new Color(1f, 0.86f, 0.7f);
        Img("Back", barRoot, new Color(0f, 0f, 0f, 0.7f), new Vector2(0f, -16f), new Vector2(860f, 22f));
        var f = Img("Fill", barRoot, new Color(0.78f, 0.1f, 0.08f), new Vector2(-428f, -16f), new Vector2(856f, 16f));
        fill = f.rectTransform;
        fill.pivot = new Vector2(0f, 0.5f);
        barRoot.gameObject.SetActive(false);

        banner = Label("Banner", transform, 96, TextAnchor.MiddleCenter, new Vector2(0f, 160f), new Vector2(1600f, 130f));
        banner.rectTransform.anchorMin = banner.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        bannerSub = Label("BannerSub", transform, 36, TextAnchor.MiddleCenter, new Vector2(0f, 80f), new Vector2(1600f, 60f));
        bannerSub.rectTransform.anchorMin = bannerSub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        Outline(banner);
        Outline(bannerSub);

        // кольцо-тайминг на ракете: белый круг-цель, растущее кольцо, клавиша в центре
        timing = Rect("Timing", transform, Vector2.zero, Vector2.zero, new Vector2(TimingSize, TimingSize));
        timingBand = Img("Target", timing, new Color(1f, 1f, 1f, 0.85f), Vector2.zero, new Vector2(TimingSize, TimingSize));
        timingRing = Img("Ring", timing, new Color(1f, 0.85f, 0.3f), Vector2.zero, new Vector2(TimingSize, TimingSize));
        timingRing.sprite = RingSprite();
        timingKey = Label("Key", timing, 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(200f, 80f));   // клавиша -- меньше круга
        timingKey.text = "[E]";
        Outline(timingKey);
        KeyText.Attach(timingKey);
        timing.gameObject.SetActive(false);

        // режим клинка: стрелки слева и справа от мышки -- «зажми и тяни»
        arrowL = Img("ArrowL", transform, Color.white, Vector2.zero, new Vector2(110f, 80f));
        arrowR = Img("ArrowR", transform, Color.white, Vector2.zero, new Vector2(110f, 80f));
        arrowL.sprite = arrowR.sprite = ArrowSprite();
        arrowL.rectTransform.anchorMin = arrowL.rectTransform.anchorMax = Vector2.zero;
        arrowR.rectTransform.anchorMin = arrowR.rectTransform.anchorMax = Vector2.zero;
        arrowL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        arrowL.gameObject.SetActive(false);
        arrowR.gameObject.SetActive(false);

        // подсказка-клавиша над целью
        prompt = Rect("Prompt", transform, Vector2.zero, Vector2.zero, new Vector2(160f, 160f));
        ring = Img("Ring", prompt, new Color(1f, 0.85f, 0.3f), Vector2.zero, new Vector2(150f, 150f));
        ring.sprite = RingSprite();
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        promptText = Label("Key", prompt, 64, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(400f, 100f));
        Outline(promptText);
        KeyText.Attach(promptText);
        prompt.gameObject.SetActive(false);

        // рамка наведения
        lockBox = Rect("Lock", transform, Vector2.zero, Vector2.zero, new Vector2(220f, 220f));
        var frame = Img("Frame", lockBox, new Color(0.3f, 1f, 0.35f), Vector2.zero, new Vector2(220f, 220f));
        frame.sprite = BoxSprite();
        frame.type = Image.Type.Sliced;
        lockText = Label("LockText", lockBox, 28, TextAnchor.MiddleCenter, new Vector2(0f, -140f), new Vector2(500f, 40f));
        lockText.color = new Color(0.3f, 1f, 0.35f);
        Outline(lockText);
        lockBox.gameObject.SetActive(false);

        // облачко лимона -- как у Свинтуса: скруглённое, кремовое, крупный тёмный текст; хвостик -- к лимону
        bubble = Rect("Bubble", transform, Vector2.zero, Vector2.zero, new Vector2(640f, 130f));
        bubble.pivot = new Vector2(0.5f, 0f);
        var cream = new Color(1f, 1f, 0.92f, 0.97f);
        bubbleTail = Img("Tail", bubble, cream, new Vector2(0f, -61f), new Vector2(46f, 46f));
        bubbleTail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image back = Img("Back", bubble, cream, Vector2.zero, new Vector2(640f, 130f));
        back.sprite = RoundSprite();
        back.type = Image.Type.Sliced;
        bubbleText = Label("Text", bubble, 44, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(600f, 120f));
        bubbleText.color = new Color(0.15f, 0.1f, 0.05f);
        bubble.gameObject.SetActive(false);

        slash = Img("Slash", transform, new Color(1f, 1f, 1f, 0f), Vector2.zero, new Vector2(1400f, 360f));
        slash.rectTransform.anchorMin = slash.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        slash.sprite = SlashSprite();
        slash.raycastTarget = false;
    }

    void Update()
    {
        float udt = Time.unscaledDeltaTime;
        if (bannerTime > 0f)
        {
            bannerT += udt;
            float a = Mathf.Clamp01(bannerT / 0.25f) * Mathf.Clamp01((bannerTime - bannerT) / 0.5f);
            banner.color = new Color(banner.color.r, banner.color.g, banner.color.b, a);
            bannerSub.color = new Color(1f, 1f, 1f, a);
            banner.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.25f - bannerT) * 1.5f);
            if (bannerT >= bannerTime) bannerTime = 0f;
        }
        flashA = Mathf.MoveTowards(flashA, 0f, udt * 1.6f);
        flash.color = new Color(flash.color.r, flash.color.g, flash.color.b, flashA);
        hazeA = Mathf.MoveTowards(hazeA, hazeWant, udt * 2f);
        haze.color = new Color(haze.color.r, haze.color.g, haze.color.b, hazeA * 0.22f);
        cluA = Mathf.MoveTowards(cluA, cluWant, udt * 6f);
        cluGroup.alpha = cluA;
        if (clu.gameObject.activeSelf != cluA > 0f) clu.gameObject.SetActive(cluA > 0f);
        bool bar = barOn && cluA < 0.5f;                                      // в прицеле полосы здоровья нет
        if (barRoot.gameObject.activeSelf != bar) barRoot.gameObject.SetActive(bar);
        bladeA = Mathf.MoveTowards(bladeA, bladeWant, udt * 4f);
        blade.color = new Color(blade.color.r, blade.color.g, blade.color.b, bladeA * 0.6f);
        if (timingT < 1f)                                                     // нажал: кольцо вспыхивает и гаснет
        {
            timingT += udt / 0.3f;
            float a = Mathf.Clamp01(1f - timingT);
            Color c = timingHit ? new Color(0.4f, 1f, 0.45f, a) : new Color(1f, 0.3f, 0.2f, a);
            timingRing.color = c;
            timingBand.color = new Color(1f, 1f, 1f, a * 0.85f);
            timingKey.color = new Color(1f, 1f, 1f, a);
            timing.localScale = Vector3.one * (1f + (timingHit ? timingT * 0.25f : 0f));
            if (timingT >= 1f) timing.gameObject.SetActive(false);
        }
        for (int i = 0; i < cuts.Length; i++)
        {
            if (cutT[i] >= 1f) continue;
            cutT[i] += udt / 0.6f;
            cuts[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - cutT[i]));
            cuts[i].rectTransform.localScale = new Vector3(Mathf.Min(1f, cutT[i] * 6f), 1f - cutT[i] * 0.6f, 1f);
        }
        if (slashT < 1f)
        {
            slashT += udt / 0.35f;
            slash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - slashT) * 0.95f);
            slash.rectTransform.localScale = new Vector3(0.6f + slashT * 0.6f, 1f, 1f);
        }
    }

    // ---------------------------------------------------------------- для боя

    public void Bar(bool on, string name = null)
    {
        barOn = on;
        barRoot.gameObject.SetActive(on && cluA < 0.5f);
        if (name != null) barName.text = name;
    }

    public void SetBoss(float fraction) => fill.sizeDelta = new Vector2(856f * Mathf.Clamp01(fraction), 16f);

    // На ракетах: лёгкая дымка замедления по краям экрана (0..1)
    public void Rush(float slowmo) => hazeWant = slowmo;

    public float Haze => hazeA;

    // Кольцо-тайминг: at -- точка на экране (пиксели), radius -- кольцо сейчас (0..1), target/tolerance -- белый круг
    public void Timing(bool on, Vector2 at = default, float radius = 0f, float target = 0.7f, float tolerance = 0.1f)
    {
        if (!on)
        {
            if (timingT >= 1f) timing.gameObject.SetActive(false);
            return;
        }
        if (!Mathf.Approximately(bandTarget, target) || !Mathf.Approximately(bandTol, tolerance))
        {
            bandTarget = target;
            bandTol = tolerance;
            timingBand.sprite = BandSprite(target - tolerance, target + tolerance);
        }
        timingT = 1f;
        timing.gameObject.SetActive(true);
        timingBand.gameObject.SetActive(true);
        timingRing.gameObject.SetActive(true);
        timing.localScale = Vector3.one;
        timing.localRotation = Quaternion.identity;
        timing.anchoredPosition = ToCanvas(at);
        bool inside = Mathf.Abs(radius - target) <= tolerance;
        timingRing.color = inside ? new Color(1f, 1f, 1f) : new Color(1f, 0.85f, 0.3f);
        timingBand.color = new Color(1f, 1f, 1f, 0.85f);
        timingKey.color = Color.white;
        float d = Mathf.Max(8f, radius * TimingSize / 0.88f);               // в RingSprite кольцо -- на 0.88 полуразмера
        timingRing.rectTransform.sizeDelta = new Vector2(d, d);
    }

    // Перед кольцами: только клавиша, чуть дрожит (shake 0..1)
    public void TimingKey(Vector2 at, float shake)
    {
        timingT = 1f;
        timing.gameObject.SetActive(true);
        timingBand.gameObject.SetActive(false);
        timingRing.gameObject.SetActive(false);
        timingKey.color = Color.white;
        float t = Time.unscaledTime;
        Vector2 jitter = new Vector2(Mathf.Sin(t * 53f), Mathf.Sin(t * 41f + 1.3f)) * 7f * shake;
        timing.anchoredPosition = ToCanvas(at) + jitter;
        timing.localScale = Vector3.one * (1f + Mathf.Sin(t * 30f) * 0.04f * shake);
        timing.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 37f) * 5f * shake);
    }

    public bool TimingKeyOnly => timing.gameObject.activeSelf && !timingRing.gameObject.activeSelf;

    // Нажал (или не успел): hit -- кольцо вспыхивает зелёным, нет -- красным
    public void TimingDone(bool hit)
    {
        timingHit = hit;
        timingT = 0f;
    }

    public bool TimingShown => timing.gameObject.activeSelf;

    // Режим клинка: стрелки слева и справа от точки at (там -- клавиша мыши), покачиваются наружу
    public void DragHint(bool on, Vector2 at = default)
    {
        arrowL.gameObject.SetActive(on);
        arrowR.gameObject.SetActive(on);
        if (!on) return;
        Vector2 c = ToCanvas(at);
        float off = 150f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 30f;
        arrowL.rectTransform.anchoredPosition = c - new Vector2(off, 0f);
        arrowR.rectTransform.anchoredPosition = c + new Vector2(off, 0f);
    }

    public bool DragHintShown => arrowR.gameObject.activeSelf;

    // Прицел Джавелина (CLU): on -- смотрим в прицел; target -- вертолёт на экране (пиксели), visible -- он перед нами;
    // lockProgress 0..1 (1 -- захват: «ОГОНЬ»); distance -- до цели, м
    public void Clu(bool on, Vector2 target = default, bool visible = false, float lockProgress = 0f, float distance = 0f)
    {
        cluWant = on ? 1f : 0f;
        if (!on)
        {
            if (cluA > 0f || lockBox.gameObject.activeSelf) Lock(false);
            return;
        }
        Lock(visible, target, lockProgress);
        cluRange.text = Mathf.RoundToInt(distance) + " m";
        bool ready = lockProgress >= 1f;
        float pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 10f) * 0.25f;
        Color lit = new Color(0.35f, 1f, 0.45f, 0.95f), dim = new Color(0.35f, 1f, 0.45f, 0.45f);
        for (int i = 0; i < cluButtons.Length; i++)
        {
            string l = CluLabels[i];
            bool on2 = l == "DAY" || l == "NFOV" || l == "TOP" || l == "RNG" || (l == "SEEK" && lockProgress > 0f);
            cluButtons[i].color = on2 ? lit : dim;
            cluButtons[i].transform.GetChild(0).GetComponent<Image>().color = new Color(0.35f, 1f, 0.45f, on2 ? 0.28f : 0f);
        }
        cluFire.color = ready ? new Color(1f, 0.25f, 0.15f, pulse) : new Color(0.35f, 1f, 0.45f, 0.35f);
        cluFire.transform.GetChild(0).GetComponent<Image>().color = ready ? new Color(1f, 0.2f, 0.1f, 0.45f * pulse) : Color.clear;
        cluFireText.color = ready ? Color.white : new Color(0.35f, 1f, 0.45f, 0.45f);
        cluFireKey.gameObject.SetActive(ready);
        cluFire.transform.localScale = Vector3.one * (ready ? 1f + (pulse - 0.75f) * 0.2f : 1f);
    }

    public bool CluShown => cluA > 0.5f;
    public bool FireShown => CluShown && cluFireKey.gameObject.activeSelf;

    // Режим клинка: экран темнеет
    public void Blade(bool on)
    {
        bladeWant = on ? 1f : 0f;
        if (!on) guide.gameObject.SetActive(false);
    }

    public bool BladeOn => bladeWant > 0f;

    // Линия будущего разреза через центр экрана: angle -- градусы, length -- 0..1 (насколько протянул мышью)
    public void Guide(bool on, float angle = 0f, float length = 0f)
    {
        guide.gameObject.SetActive(on);
        if (!on) return;
        guide.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        guide.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(200f, 2200f, Mathf.Clamp01(length)), 5f);
    }

    // Разрез: яркая полоса через весь экран под углом angle, гаснет
    public void Cut(float angle, Vector2 offset = default)
    {
        Image c = cuts[nextCut];
        cutT[nextCut] = 0f;
        nextCut = (nextCut + 1) % cuts.Length;
        c.rectTransform.anchoredPosition = offset;
        c.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void Banner(string text, Color c, float seconds, string sub = "")
    {
        banner.text = text;
        banner.color = c;
        bannerSub.text = sub;
        bannerT = 0f;
        bannerTime = seconds;
    }

    // Клавиша над целью: key -- «[E]», at -- точка на экране (пиксели), timer -- 0..1 (сколько осталось), <0 -- без кольца;
    // ready -- цель наведена (клавиша зелёная), нет -- серая; null -- обычная (белая)
    public void Prompt(bool on, string key = "", Vector2 at = default, float timer = -1f, bool? ready = null)
    {
        prompt.gameObject.SetActive(on);
        if (!on) return;
        if (promptText.text != key) promptText.text = key;
        promptText.color = ready == null ? Color.white : ready.Value ? new Color(0.35f, 1f, 0.4f) : new Color(0.75f, 0.75f, 0.75f, 0.75f);
        prompt.anchoredPosition = ToCanvas(at);
        ring.gameObject.SetActive(timer >= 0f);
        ring.fillAmount = Mathf.Clamp01(timer);
        ring.color = Color.Lerp(new Color(1f, 0.25f, 0.15f), new Color(1f, 0.85f, 0.3f), timer);
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 10f) * 0.06f;
        prompt.localScale = Vector3.one * pulse;
    }

    public bool PromptShown => prompt.gameObject.activeSelf;
    public string PromptKey => promptText.text;

    public void Lock(bool on, Vector2 at = default, float progress = 0f, string text = "")
    {
        lockBox.gameObject.SetActive(on);
        if (!on) return;
        lockBox.anchoredPosition = ToCanvas(at);
        float s = Mathf.Lerp(420f, 150f, progress);
        lockBox.sizeDelta = new Vector2(s, s);
        lockBox.GetChild(0).GetComponent<RectTransform>().sizeDelta = new Vector2(s, s);
        Color c = progress >= 1f ? new Color(1f, 0.3f, 0.2f) : new Color(0.3f, 1f, 0.35f);
        lockBox.GetChild(0).GetComponent<Image>().color = c;
        lockText.color = c;
        lockText.text = text;
    }

    public void Say(bool on, string text = "", Vector2 at = default)
    {
        bubble.gameObject.SetActive(on);
        if (!on) return;
        bubbleText.text = text;
        var rt = (RectTransform)transform;
        Vector2 head = ToCanvas(at) + new Vector2(0f, 24f);                  // низ облачка (кончик хвостика) -- над лимоном
        float w = rt.rect.width, h = rt.rect.height;
        Vector2 pos = new Vector2(Mathf.Clamp(head.x, 340f, w - 340f), Mathf.Clamp(head.y, 40f, h - 180f));
        bubble.anchoredPosition = pos;
        bubbleTail.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(head.x - pos.x, -270f, 270f), -61f);
    }

    public void Flash(Color c, float a)
    {
        flash.color = new Color(c.r, c.g, c.b, a);
        flashA = a;
    }

    public void Slash()
    {
        slashT = 0f;
        slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-35f, -20f));
    }

    // ---------------------------------------------------------------- построение

    private void BuildClu()
    {
        clu = Rect("Clu", transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(clu);
        cluGroup = clu.gameObject.AddComponent<CanvasGroup>();
        cluGroup.alpha = 0f;
        cluGroup.blocksRaycasts = false;
        var tint = Img("Tint", clu, new Color(0.15f, 0.85f, 0.3f, 0.14f), Vector2.zero, Vector2.zero);
        Stretch(tint.rectTransform);
        var frame = Img("Frame", clu, Color.white, Vector2.zero, Vector2.zero);
        frame.sprite = CluFrameSprite();
        Stretch(frame.rectTransform);
        Color line = new Color(0.35f, 1f, 0.45f, 0.75f);
        Img("CrossL", clu, line, new Vector2(-395f, 0f), new Vector2(670f, 3f));       // перекрестие с зазором посередине
        Img("CrossR", clu, line, new Vector2(395f, 0f), new Vector2(670f, 3f));
        Img("CrossU", clu, line, new Vector2(0f, 250f), new Vector2(3f, 400f));
        Img("CrossD", clu, line, new Vector2(0f, -250f), new Vector2(3f, 400f));
        for (int i = -3; i <= 3; i++)                                        // засечки
        {
            if (i == 0) continue;
            Img("TickH", clu, line, new Vector2(i * 110f, 0f), new Vector2(3f, 22f));
            Img("TickV", clu, line, new Vector2(0f, i * 75f), new Vector2(22f, 3f));
        }
        cluButtons = new Image[CluLabels.Length];
        for (int i = 0; i < CluLabels.Length; i++)
        {
            cluButtons[i] = CluButton(CluLabels[i], CluSpots[i], 130f, out Text t);
            if (CluLabels[i] == "RNG") { cluRange = t; t.fontSize = 30; }
        }
        cluFire = CluButton("ОГОНЬ", new Vector2(0f, -430f), 170f, out cluFireText);
        cluFireText.fontSize = 32;
        cluFireKey = Label("FireKey", cluFire.transform, 40, TextAnchor.MiddleCenter, new Vector2(0f, 135f), new Vector2(200f, 80f));
        cluFireKey.text = "[ЛКМ]";
        KeyText.Attach(cluFireKey);
        cluFireKey.gameObject.SetActive(false);
        clu.gameObject.SetActive(false);
    }

    private Image CluButton(string label, Vector2 at, float size, out Text text)
    {
        var ring = Img("Btn_" + label, clu, new Color(0.35f, 1f, 0.45f, 0.45f), at, new Vector2(size, size));
        ring.sprite = RingSprite();
        var fillImg = Img("Fill", ring.transform, Color.clear, Vector2.zero, new Vector2(size * 0.82f, size * 0.82f));
        fillImg.sprite = DiscSprite();
        text = Label("Text", ring.transform, 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(size, 50f));
        text.text = label;
        text.color = new Color(0.35f, 1f, 0.45f, 0.95f);
        return ring;
    }

    private Vector2 ToCanvas(Vector2 screen)
    {
        var rt = (RectTransform)transform;
        float k = rt.rect.width / Mathf.Max(1f, Screen.width);
        return screen * k;
    }

    private RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    private Image Img(string name, Transform parent, Color c, Vector2 pos, Vector2 size)
    {
        var r = Rect(name, parent, new Vector2(0.5f, 0.5f), pos, size);
        var i = r.gameObject.AddComponent<Image>();
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    private Text Label(string name, Transform parent, int sizePx, TextAnchor a, Vector2 pos, Vector2 size)
    {
        var r = Rect(name, parent, new Vector2(0.5f, 0.5f), pos, size);
        var t = r.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = sizePx;
        t.alignment = a;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static void Outline(Text t)
    {
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.85f);
        o.effectDistance = new Vector2(3f, -3f);
    }

    private static Sprite RingSprite()
    {
        Texture2D t = BossFx.Pixels(128, 128, (x, y) =>
        {
            float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.08f));
        });
        return Sprite.Create(t, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));
    }

    private static Sprite BoxSprite()
    {
        Texture2D t = BossFx.Pixels(64, 64, (x, y) =>
        {
            bool edge = x < 5 || y < 5 || x > 58 || y > 58;
            bool corner = (x < 20 || x > 43) && (y < 20 || y > 43);
            return new Color(1f, 1f, 1f, edge && corner ? 1f : 0f);
        });
        return Sprite.Create(t, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
    }

    const float TimingSize = 360f;

    // Скруглённый прямоугольник (9-slice): круг 64 px, края по 28 px не растягиваются
    private static Sprite RoundSprite()
    {
        Texture2D t = BossFx.Pixels(64, 64, (x, y) =>
        {
            float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 20f));
        });
        return Sprite.Create(t, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(28f, 28f, 28f, 28f));
    }

    private static Sprite DiscSprite()
    {
        Texture2D t = BossFx.Pixels(64, 64, (x, y) =>
        {
            float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 20f));
        });
        return Sprite.Create(t, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
    }

    // Рамка прицела: всё тёмное, посередине -- окно со скруглёнными углами (там видно мир)
    private static Sprite CluFrameSprite()
    {
        const int w = 192, h = 108;
        Texture2D t = BossFx.Pixels(w, h, (x, y) =>
        {
            float hx = 0.6f * w * 0.5f, hy = 0.74f * h * 0.5f, r = 10f;       // окно: 60% ширины, 74% высоты
            float dx = Mathf.Max(Mathf.Abs(x + 0.5f - w * 0.5f) - (hx - r), 0f), dy = Mathf.Max(Mathf.Abs(y + 0.5f - h * 0.5f) - (hy - r), 0f);
            float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
            float a = Mathf.Clamp01(d / 1.5f + 0.5f);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 1f) / 1.2f);           // тонкий зелёный край окна
            Color c = new Color(0.02f, 0.05f, 0.03f, a * 0.96f);
            return Color.Lerp(c, new Color(0.35f, 1f, 0.45f, 0.9f), rim * 0.8f);
        });
        t.filterMode = FilterMode.Bilinear;
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    // Бумажная стрелка вправо: белая с тёмной обводкой
    private static Sprite ArrowSprite()
    {
        const int w = 96, h = 64;
        bool Inside(float x, float y, float grow)
        {
            float cy = h * 0.5f;
            bool shaft = x >= 6f - grow && x <= 58f && Mathf.Abs(y - cy) <= 9f + grow;
            float hx = x - 50f + grow;                                       // наконечник: треугольник 50..90
            bool head = hx >= 0f && x <= 90f + grow && Mathf.Abs(y - cy) <= (40f - (x - 50f)) * 0.75f + grow;
            return shaft || head;
        }
        Texture2D t = BossFx.Pixels(w, h, (x, y) =>
        {
            if (Inside(x + 0.5f, y + 0.5f, 0f)) return new Color(0.97f, 0.95f, 0.9f, 1f);
            if (Inside(x + 0.5f, y + 0.5f, 4f)) return new Color(0.12f, 0.1f, 0.1f, 1f);
            return new Color(0f, 0f, 0f, 0f);
        });
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    // Белый круг-цель кольца-тайминга: полоса от inner до outer (доли полуразмера)
    private static Sprite BandSprite(float inner, float outer)
    {
        Texture2D t = BossFx.Pixels(128, 128, (x, y) =>
        {
            float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float edge = 1.5f / 63.5f;
            float a = Mathf.Clamp01((d - inner) / edge + 0.5f) * Mathf.Clamp01((outer - d) / edge + 0.5f);
            return new Color(1f, 1f, 1f, a * 0.55f);
        });
        return Sprite.Create(t, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));
    }

    // Края экрана -- цветная дымка, центр -- чистый
    private static Sprite VignetteSprite()
    {
        Texture2D t = BossFx.Pixels(128, 72, (x, y) =>
        {
            float dx = (x - 63.5f) / 63.5f, dy = (y - 35.5f) / 35.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.41f;
            return new Color(1f, 1f, 1f, Mathf.SmoothStep(0.45f, 1f, d));
        });
        return Sprite.Create(t, new Rect(0, 0, 128, 72), new Vector2(0.5f, 0.5f));
    }

    private static Sprite SlashSprite()
    {
        Texture2D t = BossFx.Pixels(256, 64, (x, y) =>
        {
            float u = x / 255f, v = (y - 31.5f) / 31.5f;
            float w = Mathf.Sin(u * Mathf.PI) * 0.9f;
            float a = Mathf.Clamp01(1f - Mathf.Abs(v) / Mathf.Max(0.02f, w)) * Mathf.Sin(u * Mathf.PI);
            return new Color(1f, 1f, 1f, a);
        });
        return Sprite.Create(t, new Rect(0, 0, 256, 64), new Vector2(0.5f, 0.5f));
    }
}
