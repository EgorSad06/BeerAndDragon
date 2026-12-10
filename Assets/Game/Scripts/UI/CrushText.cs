using UnityEngine;
using UnityEngine.UI;

// Надпись "SHATTERED!" посреди экрана, когда игрок раздавил врагу голову (PlayerSlam.HeadCrushed):
// выпрыгивает крупно с наклоном, сжимается до нормального размера, держится и тает.
// Шрифт меню (Pirata One, в нём только латиница -- поэтому по-английски), обводка и тень -- как у надписей стрика.
// Свой Canvas над полосками скорости (50) и под HUD (100); появляется сам при первом ударе в голову.
public class CrushText : MonoBehaviour
{
    public string message = "SHATTERED!";
    public Color color = new Color(1f, 0.93f, 0.8f);
    public float hold = 0.6f;          // сек на полной яркости
    public float fade = 0.4f;          // сек на исчезновение

    private static CrushText instance;
    private Text label;
    private RectTransform rect;
    private float shownAt = -100f;
    private float tilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        PlayerSlam.HeadCrushed -= OnHeadCrushed;
        PlayerSlam.HeadCrushed += OnHeadCrushed;
    }

    private static void OnHeadCrushed(PlayerSlam slam)
    {
        if (instance == null) instance = Create();   // после смены сцены -- заново
        instance.Show();
    }

    private static CrushText Create()
    {
        GameObject go = new GameObject("CrushText", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        CrushText c = go.AddComponent<CrushText>();
        Font font = Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular");   // тот же, что в меню и у стрика
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        c.label = SpeedLines.NewText("CrushLabel", go.transform, font, 150);
        c.rect = c.label.rectTransform;
        c.rect.anchorMin = c.rect.anchorMax = new Vector2(0.5f, 0.5f);
        c.rect.anchoredPosition = new Vector2(0f, 170f);
        c.rect.sizeDelta = new Vector2(1600f, 220f);
        return c;
    }

    public void Show()
    {
        shownAt = Time.time;
        tilt = Random.Range(-7f, 7f);
        label.text = message;
    }

    void Update()
    {
        float t = Time.time - shownAt;
        float alpha = t < hold ? 1f : Mathf.Clamp01(1f - (t - hold) / fade);
        Color c = color;
        c.a = alpha;
        label.color = c;
        if (alpha <= 0f) return;
        // выпрыгивает вдвое крупнее и за 0.15 с садится на место
        float pop = Mathf.Clamp01(t / 0.15f);
        rect.localScale = Vector3.one * Mathf.Lerp(2f, 1f, 1f - (1f - pop) * (1f - pop));
        rect.localRotation = Quaternion.Euler(0f, 0f, tilt * (1f - pop * 0.6f));
    }
}
