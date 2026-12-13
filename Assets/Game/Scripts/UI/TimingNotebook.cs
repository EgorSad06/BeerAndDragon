using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Кольцо-тайминг (Timing Circle / Expanding Ring): от центра расширяется кольцо, неподвижный круг-цель -- посередине.
// Нажал, когда кольцо легло на цель (в пределах допуска), -- попал; раньше -- рано; кольцо ушло за край -- поздно.
public sealed class TimingRing
{
    public enum Result { None, Hit, Early, Late }

    public readonly float target;      // радиус цели (доля от наибольшего радиуса, 0..1)
    public readonly float tolerance;   // допуск по радиусу (в тех же долях)
    public readonly float duration;    // за сколько секунд кольцо дорастает до наибольшего радиуса

    public TimingRing(float target, float tolerance, float duration)
    {
        this.target = Mathf.Clamp01(target);
        this.tolerance = Mathf.Max(0.005f, tolerance);
        this.duration = Mathf.Max(0.05f, duration);
    }

    // Радиус кольца через t секунд после старта (0..1; после конца -- 1)
    public float Radius(float t) => Mathf.Clamp01(t / duration);

    public bool InWindow(float t) => Mathf.Abs(Radius(t) - target) <= tolerance;

    // Нажал в момент t
    public Result Judge(float t)
    {
        float r = Radius(t);
        if (Mathf.Abs(r - target) <= tolerance) return Result.Hit;
        return r < target ? Result.Early : Result.Late;
    }

    // Не нажал, а кольцо уже ушло за цель с допуском -- поздно
    public bool Expired(float t) => Radius(t) > target + tolerance;
}

// Наводка пушки (мини-игра Lvl3_Bridge): слева -- блокнот (картинка Assets/Game/Assets/Lvl3/Bridge/notebook.png), справа --
// кольцо-тайминг. Три замера подряд (угол, азимут, заряд): ПРОБЕЛ, когда расширяющееся кольцо легло на белый круг.
// Пока жмёшь, наводчик сам пишет в блокнот: попал -- ровная запись с галочкой, промахнулся -- кривые цифры, зачёркнуто.
// Все три точно -- данные верные (снаряд ляжет в армию), хоть один мимо -- полетит мимо.
public class TimingNotebook : MonoBehaviour
{
    public static TimingNotebook Current { get; private set; }
    public static bool IsOpen => Current != null;

    public static readonly string[] Labels = { "Угол возвышения", "Азимут", "Заряд" };

    public int Round => round;
    public int Rounds => Labels.Length;
    public IReadOnlyList<TimingRing.Result> Results => results;
    public TimingRing Ring => ring;
    public float RingTime => Time.time - ringStart;
    public bool InWindow => ring != null && !finished && !waiting && ring.InWindow(RingTime);
    public bool Waiting => waiting;

    private readonly List<TimingRing.Result> results = new List<TimingRing.Result>();
    private readonly System.Random rnd = new System.Random();
    private TimingRing ring;
    private float ringStart, waitUntil, tolerance, minTime, maxTime;
    private int round;
    private bool finished, waiting;
    private Action<bool> onDone;
    private AudioClip pencil;
    private AudioSource source;

    private RectTransform ringRoot;
    private Image growing, targetImg, centerDot;
    private Text verdict, hint;
    private Text[] rows;
    private string[] written;
    private float[] writeStart;
    private RectTransform pencilIcon;
    private const float MaxRadiusPx = 230f;

    public static TimingNotebook Open(Texture2D paper, AudioClip pencil, Action<bool> onDone, float tolerance = 0.07f, float minTime = 1.0f, float maxTime = 1.5f)
    {
        if (Current != null) Destroy(Current.gameObject);
        var go = new GameObject("TimingNotebook");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;                       // над HUD, под затемнением (480)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        var nb = go.AddComponent<TimingNotebook>();
        nb.tolerance = tolerance;
        nb.minTime = minTime;
        nb.maxTime = maxTime;
        nb.Build(paper, pencil, onDone);
        Current = nb;
        return nb;
    }

    private void Build(Texture2D paper, AudioClip pencilClip, Action<bool> done)
    {
        onDone = done;
        pencil = pencilClip;
        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // блокнот -- слева
        float h = 900f, w = paper != null ? h * paper.width / paper.height : 700f;
        var page = NewRect("Page", transform);
        page.sizeDelta = new Vector2(w, h);
        page.anchoredPosition = new Vector2(-430f, -10f);
        page.localRotation = Quaternion.Euler(0f, 0f, -3f);
        var img = page.gameObject.AddComponent<RawImage>();
        img.texture = paper;
        img.color = paper != null ? Color.white : new Color(0.97f, 0.96f, 0.92f);
        img.raycastTarget = false;
        float Row(int k) => h * 0.5f - h * (0.105f + 0.0355f * k);
        float left = -w * 0.5f + w * 0.2f;
        lineWidth = w * 0.72f;                           // от полей (спираль) до правого края с отступом
        Fit(Label(page, font, "Наводчик пишет:", new Vector2(left, Row(1)), 42, Ink(0.45f), FontStyle.Italic));
        rows = new Text[Labels.Length];
        written = new string[Labels.Length];
        writeStart = new float[Labels.Length];
        for (int i = 0; i < Labels.Length; i++)
            rows[i] = Fit(Label(page, font, "", new Vector2(left, Row(4 + i * 3)), 50, Ink(1f), FontStyle.Normal));
        pencilIcon = NewRect("Pencil", page);
        pencilIcon.sizeDelta = new Vector2(150f, 18f);
        pencilIcon.pivot = new Vector2(0f, 0.5f);
        pencilIcon.localRotation = Quaternion.Euler(0f, 0f, 35f);
        var pi = pencilIcon.gameObject.AddComponent<Image>();
        pi.color = new Color(0.95f, 0.75f, 0.2f);
        pi.raycastTarget = false;
        var tip = NewRect("Tip", pencilIcon);
        tip.anchorMin = tip.anchorMax = new Vector2(0f, 0.5f);
        tip.sizeDelta = new Vector2(22f, 12f);
        tip.gameObject.AddComponent<Image>().color = new Color(0.25f, 0.2f, 0.18f);
        pencilIcon.gameObject.SetActive(false);

        // кольцо -- справа
        ringRoot = NewRect("Ring", transform);
        ringRoot.anchoredPosition = new Vector2(420f, 20f);
        ringRoot.sizeDelta = new Vector2(MaxRadiusPx * 2f + 40f, MaxRadiusPx * 2f + 40f);
        var back = ringRoot.gameObject.AddComponent<Image>();
        back.sprite = Disc();
        back.color = new Color(0f, 0f, 0f, 0.55f);
        back.raycastTarget = false;
        targetImg = Circle("Target", ringRoot, new Color(1f, 1f, 1f, 0.9f));
        growing = Circle("Growing", ringRoot, new Color(1f, 0.75f, 0.2f));
        centerDot = Circle("Center", ringRoot, new Color(1f, 1f, 1f, 0.6f));
        centerDot.rectTransform.sizeDelta = new Vector2(14f, 14f);
        centerDot.sprite = Disc();
        verdict = Label(ringRoot, font, "", new Vector2(0f, -MaxRadiusPx - 60f), 54, Color.white, FontStyle.Bold);
        verdict.alignment = TextAnchor.MiddleCenter;
        verdict.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        verdict.gameObject.AddComponent<Outline>().effectColor = Color.black;
        hint = Label(ringRoot, font, "ПРОБЕЛ -- когда кольцо ляжет на белый круг", new Vector2(0f, MaxRadiusPx + 52f), 34, Color.white, FontStyle.Bold);
        KeyText.Attach(hint);
        hint.alignment = TextAnchor.MiddleCenter;
        hint.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        hint.gameObject.AddComponent<Outline>().effectColor = Color.black;
        NextRing();
    }

    private static Color Ink(float a) => new Color(0.12f, 0.2f, 0.62f, a);

    private float lineWidth = 500f;

    // Строка блокнота не вылезает за край листа: ширина -- до правого поля, длинный текст уменьшается (best fit)
    private Text Fit(Text t)
    {
        t.rectTransform.sizeDelta = new Vector2(lineWidth, t.fontSize * 1.3f);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMaxSize = t.fontSize;
        t.resizeTextMinSize = Mathf.Max(14, t.fontSize / 2);
        return t;
    }

    // Строки блокнота (для проверок: умещаются ли в лист)
    public Text[] Rows => rows;
    public float LineWidth => lineWidth;

    private static RectTransform NewRect(string name, Transform parent)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        return r;
    }

    private static Image Circle(string name, RectTransform parent, Color c)
    {
        var img = NewRect(name, parent).gameObject.AddComponent<Image>();
        img.sprite = RingSprite();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private static Text Label(RectTransform parent, Font font, string s, Vector2 at, int size, Color c, FontStyle style)
    {
        var t = NewRect("Text", parent).gameObject.AddComponent<Text>();
        t.rectTransform.pivot = new Vector2(0f, 0.5f);
        t.rectTransform.anchoredPosition = at;
        t.rectTransform.sizeDelta = new Vector2(900f, size * 1.3f);
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = c;
        t.alignment = TextAnchor.MiddleLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.text = s;
        return t;
    }

    private static Sprite ringSprite, discSprite;

    // Кольцо (тонкая окружность) и круг -- рисуются один раз, сглаженные
    private static Sprite RingSprite() => ringSprite != null ? ringSprite : (ringSprite = MakeCircle(256, 0.9f, 1f));
    private static Sprite Disc() => discSprite != null ? discSprite : (discSprite = MakeCircle(128, 0f, 1f));

    private static Sprite MakeCircle(int size, float inner, float outer)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f, edge = 1.5f / size;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01((outer - r) / edge) * (inner <= 0f ? 1f : Mathf.Clamp01((r - inner) / edge));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private void NextRing()
    {
        float target = Mathf.Lerp(0.45f, 0.8f, (float)rnd.NextDouble());
        float duration = Mathf.Lerp(minTime, maxTime, (float)rnd.NextDouble()) * (1f - round * 0.07f);   // каждый следующий -- чуть быстрее
        ring = new TimingRing(target, tolerance, duration);
        ringStart = Time.time;
        waiting = false;
        // толщина белого круга = окно попадания: внешняя граница -- (цель + допуск), внутренняя -- (цель - допуск)
        targetImg.sprite = MakeBand(target, tolerance);
        targetImg.rectTransform.sizeDelta = new Vector2((target + tolerance) * MaxRadiusPx * 2f, (target + tolerance) * MaxRadiusPx * 2f);
        growing.color = new Color(1f, 0.75f, 0.2f);
        verdict.text = $"{Labels[round]}  ({round + 1}/{Labels.Length})";
        verdict.color = Color.white;
    }

    private static readonly Dictionary<int, Sprite> bands = new Dictionary<int, Sprite>();

    private static Sprite MakeBand(float target, float tolerance)
    {
        float inner = Mathf.Max(0f, (target - tolerance) / (target + tolerance));
        int key = Mathf.RoundToInt(inner * 1000f);
        if (bands.TryGetValue(key, out Sprite s) && s != null) return s;
        s = MakeCircle(256, inner, 1f);
        bands[key] = s;
        return s;
    }

    void Update()
    {
        if (finished) return;
        AnimateWriting();
        if (waiting)
        {
            if (Time.time >= waitUntil)
            {
                if (round >= Labels.Length) Finish();
                else NextRing();
            }
            return;
        }
        float t = RingTime;
        float r = ring.Radius(t);
        float px = Mathf.Max(4f, r * MaxRadiusPx * 2f);
        growing.rectTransform.sizeDelta = new Vector2(px, px);
        growing.color = ring.InWindow(t) ? new Color(0.5f, 1f, 0.4f) : new Color(1f, 0.75f, 0.2f);
        if (Input.GetKeyDown(KeyBindings.Map(KeyCode.Space))) Press();
        else if (ring.Expired(t)) Resolve(TimingRing.Result.Late);
    }

    // Нажал пробел (и для проверок)
    public void Press()
    {
        if (finished || waiting || ring == null) return;
        Resolve(ring.Judge(RingTime));
    }

    private void Resolve(TimingRing.Result res)
    {
        results.Add(res);
        bool hit = res == TimingRing.Result.Hit;
        verdict.text = hit ? "ТОЧНО!" : res == TimingRing.Result.Early ? "РАНО!" : "ПОЗДНО!";
        verdict.color = hit ? new Color(0.5f, 1f, 0.4f) : new Color(1f, 0.4f, 0.3f);
        growing.color = verdict.color;
        Write(round, hit);
        round++;
        waiting = true;
        waitUntil = Time.time + 0.7f;
    }

    // Наводчик пишет строку: верно -- ровные цифры и галочка; неверно -- кривые и зачёркнуто
    private void Write(int i, bool hit)
    {
        string value = i switch
        {
            0 => rnd.Next(18, 46) + "°",
            1 => rnd.Next(100, 360) + "°",
            _ => "№" + rnd.Next(2, 6),
        };
        written[i] = hit ? $"{Labels[i]}: {value} <color=#2a8a2a>v</color>" : $"{Labels[i]}: <color=#a03020>{Scramble(value)} xxx</color>";
        writeStart[i] = Time.time;
        if (pencil != null) source.PlayOneShot(pencil, 0.9f);
    }

    private string Scramble(string v)
    {
        char[] c = v.ToCharArray();
        for (int k = 0; k < c.Length; k++) if (char.IsDigit(c[k]) && rnd.Next(2) == 0) c[k] = "?7149"[rnd.Next(5)];
        return new string(c);
    }

    // Текст появляется по буквам -- карандаш бежит за строкой
    private void AnimateWriting()
    {
        int active = -1;
        for (int i = 0; i < rows.Length; i++)
        {
            if (written[i] == null) continue;
            string plain = written[i];
            float k = Mathf.Clamp01((Time.time - writeStart[i]) / 0.6f);
            rows[i].text = k >= 1f ? plain : Typed(plain, k);
            if (k < 1f) active = i;
        }
        pencilIcon.gameObject.SetActive(active >= 0);
        if (active >= 0)
        {
            Text r = rows[active];
            float x = Mathf.Min(Shown(r) + 6f, lineWidth);
            pencilIcon.anchoredPosition = r.rectTransform.anchoredPosition + new Vector2(x, -6f + Mathf.Sin(Time.time * 40f) * 4f);
        }
    }

    // Ширина текста строки на экране (с учётом уменьшения best fit)
    public static float Shown(Text t)
    {
        TextGenerator g = t.cachedTextGenerator;
        if (g == null || g.characterCount == 0) return 0f;
        float min = float.MaxValue, max = float.MinValue;
        foreach (UICharInfo c in g.characters)
        {
            if (c.charWidth <= 0f) continue;
            min = Mathf.Min(min, c.cursorPos.x);
            max = Mathf.Max(max, c.cursorPos.x + c.charWidth);
        }
        float scale = t.canvas != null ? t.canvas.scaleFactor : 1f;
        return max > min ? (max - min) / scale : 0f;
    }

    // Часть строки с разметкой <color> -- без разрыва тегов
    private static string Typed(string rich, float k)
    {
        int visible = 0;
        bool tag = false;
        foreach (char ch in rich) { if (ch == '<') tag = true; else if (ch == '>') tag = false; else if (!tag) visible++; }
        int show = Mathf.FloorToInt(visible * k), n = 0;
        var sb = new System.Text.StringBuilder();
        tag = false;
        foreach (char ch in rich)
        {
            if (ch == '<') tag = true;
            if (tag)
            {
                sb.Append(ch);
                if (ch == '>') tag = false;
                continue;
            }
            if (n >= show) continue;
            sb.Append(ch);
            n++;
        }
        return sb.ToString();
    }

    private void Finish()
    {
        finished = true;
        bool all = results.TrueForAll(r => r == TimingRing.Result.Hit);
        Action<bool> done = onDone;
        onDone = null;
        if (Current == this) Current = null;
        Destroy(gameObject, 0.4f);
        done?.Invoke(all);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
