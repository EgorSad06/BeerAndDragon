using UnityEngine;
using UnityEngine.UI;

// Временный текст на экране -- по зонам-активаторам (EventZone.TextRequested): плавно появляется под центром экрана,
// держится заданное время и тает. Новый текст сменяет старый.
// Шрифт меню (Pirata One) -- для латиницы; в нём нет русских букв, поэтому русский текст -- встроенным жирным шрифтом.
// Свой Canvas (над полосками скорости и надписью удара, под HUD); появляется сам при первом тексте.
// Ширина -- не шире экрана минус поля по бокам (слева снизу -- портрет HUD, текст под ним не прячется);
// длинный текст переносится, а если и так не влез -- шрифт уменьшается.
public class ScreenCaption : MonoBehaviour
{
    public float fadeIn = 0.25f;
    public float fadeOut = 0.6f;
    public const float SideMargin = 450f;      // по бокам (в единицах 1920x1080): слева -- портрет рыцаря
    public const float MaxWidth = 1040f;

    private static ScreenCaption instance;
    private Text label;
    private Font menuFont, cyrillicFont;
    private float shownAt = -100f, hold;
    private Color color;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        EventZone.TextRequested -= Show;
        EventZone.TextRequested += Show;
    }

    public static void Show(string text, float seconds, Color color)
    {
        if (instance == null) instance = Create();   // после смены сцены -- заново
        instance.Display(text, seconds, color);
    }

    public static bool HasCyrillic(string s)
    {
        foreach (char c in s)
            if (c >= 'Ѐ' && c <= 'ӿ') return true;
        return false;
    }

    private static ScreenCaption Create()
    {
        GameObject go = new GameObject("ScreenCaption", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        ScreenCaption c = go.AddComponent<ScreenCaption>();
        c.menuFont = Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular");
        c.cyrillicFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        c.label = SpeedLines.NewText("Caption", go.transform, c.menuFont != null ? c.menuFont : c.cyrillicFont, 64);
        KeyText.Attach(c.label);
        RectTransform r = c.label.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(0f, -190f);
        r.sizeDelta = new Vector2(1500f, 300f);
        c.label.horizontalOverflow = HorizontalWrapMode.Wrap;   // длинный текст -- в несколько строк
        c.label.verticalOverflow = VerticalWrapMode.Truncate;
        c.label.resizeTextForBestFit = true;                      // не влез в три строки -- мельче
        c.label.resizeTextMinSize = 28;
        return c;
    }

    private void Display(string text, float seconds, Color c)
    {
        bool ru = HasCyrillic(text) || menuFont == null;
        label.font = ru ? cyrillicFont : menuFont;
        label.fontStyle = ru ? FontStyle.Bold : FontStyle.Normal;
        label.fontSize = ru ? 52 : 64;
        label.resizeTextMaxSize = label.fontSize;
        float canvasWidth = ((RectTransform)transform).rect.width;
        if (canvasWidth < 1f) canvasWidth = 1920f;
        label.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(canvasWidth - 2f * SideMargin, 640f, MaxWidth), 240f);
        label.text = text;
        color = c;
        hold = Mathf.Max(0.1f, seconds);
        shownAt = Time.time;
    }

    void Update()
    {
        float t = Time.time - shownAt;
        float a = t < fadeIn ? t / fadeIn : t < fadeIn + hold ? 1f : 1f - (t - fadeIn - hold) / fadeOut;
        Color c = color;
        c.a = Mathf.Clamp01(a);
        label.color = c;
        label.rectTransform.anchoredPosition = new Vector2(0f, -190f + (1f - Mathf.Clamp01(t / fadeIn)) * -20f);   // чуть всплывает
    }
}
