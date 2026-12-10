using UnityEngine;
using UnityEngine.UI;

// Аниме-полоски скорости по краям экрана и надпись стрика подката (KickStreak).
//  - белые клинья смотрят к центру, каждые flickerEvery секунд перетасовываются -- рябят, как в аниме;
//  - чем выше ступень стрика, тем их больше, они ярче и ближе к центру; стрик кончился -- гаснут;
//  - надпись ступени ("kill", "not bad", "amazing", "WHO ARE YOU?") шрифтом меню и цветом дыма, под ней -- "x7";
//    на новой ступени надпись выпрыгивает с наклоном, на каждом сбитом -- подпрыгивает.
// Свой Canvas под HUD (100), появляется сам вместе со стриком (KickStreak.Spawned) -- в сцене ничего настраивать не нужно.
public class SpeedLines : MonoBehaviour
{
    public int lineCount = 72;
    public float flickerEvery = 0.05f;
    public float fadeSpeed = 4f;

    private KickStreak streak;
    private Image[] lines;
    private Text label, count;
    private RectTransform labelRect;
    private float intensity;
    private float nextFlicker;
    private float punch;        // подпрыжка надписи, 0..1
    private float tilt;         // наклон надписи на новой ступени, град

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        KickStreak.Spawned -= OnSpawned;
        KickStreak.Spawned += OnSpawned;
    }

    private static void OnSpawned(KickStreak streak) => Create(streak);

    public static SpeedLines Create(KickStreak streak)
    {
        GameObject go = new GameObject("SpeedLines", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;                          // под HUD (100), паузой (300) и экраном смерти (500)
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        SpeedLines s = go.AddComponent<SpeedLines>();
        s.streak = streak;
        s.Build();
        return s;
    }

    void OnDestroy()
    {
        if (streak == null) return;
        streak.Changed -= OnChanged;
        streak.LevelUp -= OnLevelUp;
    }

    private void Build()
    {
        Sprite sprite = MakeLineSprite();
        lines = new Image[lineCount];
        for (int i = 0; i < lineCount; i++)
        {
            GameObject go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0f);              // от внутреннего (узкого) конца наружу
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.enabled = false;
            lines[i] = img;
        }

        Font font = Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular");   // тот же, что в меню
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        label = NewText("StreakLabel", transform, font, 130);
        labelRect = label.rectTransform;
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 1f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.anchoredPosition = new Vector2(0f, -190f);
        labelRect.sizeDelta = new Vector2(1500f, 180f);

        count = NewText("StreakCount", labelRect, font, 60);
        count.rectTransform.anchoredPosition = new Vector2(0f, -105f);
        count.rectTransform.sizeDelta = new Vector2(400f, 80f);

        if (streak != null)
        {
            streak.Changed += OnChanged;
            streak.LevelUp += OnLevelUp;
        }
    }

    // Надпись в стиле стрика: шрифт меню, толстая тёмная обводка и тень (пользуется и CrushText)
    internal static Text NewText(string name, Transform parent, Font font, int size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline), typeof(Shadow));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = "";
        t.color = new Color(1f, 1f, 1f, 0f);
        Outline o = go.GetComponent<Outline>();        // толстая тёмная обводка, как у надписей в аниме
        o.effectColor = new Color(0.03f, 0.02f, 0.04f, 1f);
        o.effectDistance = new Vector2(5f, -5f);
        Shadow sh = go.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        sh.effectDistance = new Vector2(9f, -9f);
        return t;
    }

    private void OnChanged(int kicks)
    {
        if (kicks > 0) punch = Mathf.Max(punch, 0.5f);
        nextFlicker = 0f;
    }

    private void OnLevelUp(int level)
    {
        punch = 1f;
        tilt = Random.value < 0.5f ? -8f : 8f;
    }

    void Update()
    {
        if (streak == null) { Destroy(gameObject); return; }   // игрока не стало (смена сцены)
        KickStreakTiers.Tier tier = streak.Tier;
        float target = streak.Kicks == 0 ? 0f : tier.lines;
        intensity = Mathf.MoveTowards(intensity, target, Time.deltaTime * fadeSpeed);

        if (Time.time >= nextFlicker)
        {
            nextFlicker = Time.time + flickerEvery;
            Shuffle();
        }

        // надпись ступени цветом дыма и "x7" под ней; стрик кончился -- гаснут
        punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 3f);
        tilt = Mathf.MoveTowards(tilt, -3f, Time.deltaTime * 30f);
        if (streak.Kicks > 0)
        {
            label.text = tier.label;
            count.text = "x" + streak.Kicks;
            label.color = tier.smoke;
            count.color = Color.white;
        }
        else
        {
            label.color = Fade(label.color);
            count.color = Fade(count.color);
        }
        labelRect.localScale = Vector3.one * (1f + 0.7f * punch * punch);
        labelRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
    }

    private static Color Fade(Color c)
    {
        c.a = Mathf.MoveTowards(c.a, 0f, Time.deltaTime * 2.5f);
        return c;
    }

    private void Shuffle()
    {
        int active = Mathf.RoundToInt(lines.Length * intensity);
        Vector2 half = new Vector2(960f, 540f);
        for (int i = 0; i < lines.Length; i++)
        {
            Image img = lines[i];
            bool on = i < active;
            if (img.enabled != on) img.enabled = on;
            if (!on) continue;

            float angle = Random.value * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            // внутренний конец -- на эллипсе по форме экрана; сильнее стрик -- ближе к центру
            float k = Mathf.Lerp(0.78f, 0.52f, intensity) + Random.value * 0.14f;
            RectTransform r = (RectTransform)img.transform;
            r.anchoredPosition = new Vector2(dir.x * half.x, dir.y * half.y) * k;
            r.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f);
            r.sizeDelta = new Vector2(Random.Range(3f, 9f) * (0.7f + 0.6f * intensity), Random.Range(220f, 560f));
            img.color = new Color(1f, 1f, 1f, Random.Range(0.3f, 0.9f) * Mathf.Clamp01(0.4f + intensity));
        }
    }

    // Клин: узкий и прозрачный у центра экрана, широкий и яркий у края
    private static Sprite MakeLineSprite()
    {
        const int w = 16, h = 128;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (h - 1f);
            float halfWidth = Mathf.Lerp(0.08f, 1f, v);
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.6f));
            for (int x = 0; x < w; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f;
                float a = Mathf.Clamp01((halfWidth - u) * 6f) * fade;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
    }
}
