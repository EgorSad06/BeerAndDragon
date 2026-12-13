using UnityEngine;
using UnityEngine.UI;

// Счётчик очков батареи (Lvl3_Bridge) справа снизу: значок снаряда и «N/10». Попадание -- +1, снаряд дёргается
// (качается и подпрыгивает); промах -- -1, цифры вспыхивают красным. Show -- создать/показать, Hide -- убрать.
public class ShotCounter : MonoBehaviour
{
    public static ShotCounter Instance { get; private set; }

    public int Value { get; private set; }
    public int Need { get; private set; }
    public bool Showing => root != null && root.gameObject.activeSelf;
    public bool Twitching => Time.time < twitchEnd;
    public string Label => label != null ? label.text : "";
    public RectTransform Icon => icon != null ? icon.rectTransform : null;

    private RectTransform root;
    private Image icon;
    private Text label;
    private float twitchEnd, flashEnd;
    private const float TwitchTime = 0.7f, FlashTime = 0.6f;
    private static readonly Color Normal = new Color(1f, 0.93f, 0.78f), Bad = new Color(1f, 0.3f, 0.22f), Good = new Color(0.65f, 1f, 0.5f);

    public static ShotCounter Show(Texture2D shell, int need)
    {
        if (Instance == null)
        {
            var go = new GameObject("ShotCounter");
            Instance = go.AddComponent<ShotCounter>();
            Instance.Build(shell);
        }
        Instance.Need = need;
        Instance.Set(0, false, true);
        Instance.root.gameObject.SetActive(true);
        return Instance;
    }

    public static void Hide()
    {
        if (Instance != null && Instance.root != null) Instance.root.gameObject.SetActive(false);
    }

    private void Build(Texture2D shell)
    {
        var canvasGo = new GameObject("ShotCounterCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;                                   // над HUD, под записью дрона
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        root = new GameObject("Counter", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvasGo.transform, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0f);
        root.anchoredPosition = new Vector2(-40f, 36f);
        root.sizeDelta = new Vector2(300f, 140f);

        icon = new GameObject("Shell", typeof(RectTransform)).AddComponent<Image>();
        icon.rectTransform.SetParent(root, false);
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        icon.rectTransform.pivot = new Vector2(0.5f, 0.1f);                 // качается вокруг донца
        icon.rectTransform.anchoredPosition = new Vector2(40f, -56f);
        icon.rectTransform.sizeDelta = new Vector2(44f, 124f);
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        if (shell != null)
        {
            shell.filterMode = FilterMode.Point;
            icon.sprite = Sprite.Create(shell, new Rect(0f, 0f, shell.width, shell.height), new Vector2(0.5f, 0.5f), 100f);
        }
        else icon.color = new Color(0.82f, 0.64f, 0.25f);

        label = new GameObject("Score", typeof(RectTransform)).AddComponent<Text>();
        label.rectTransform.SetParent(root, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        label.rectTransform.pivot = new Vector2(0f, 0.5f);
        label.rectTransform.anchoredPosition = new Vector2(84f, 0f);
        label.rectTransform.sizeDelta = new Vector2(220f, 100f);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 66;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        label.color = Normal;
        var o = label.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.9f);
        o.effectDistance = new Vector2(3f, -3f);
        label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(4f, -5f);
    }

    // Новое значение: good -- попадание (снаряд дёргается), иначе -- промах (красная вспышка)
    public void Set(int value, bool good, bool quiet = false)
    {
        Value = value;
        if (label != null) label.text = value + "/" + Need;
        if (quiet) { twitchEnd = flashEnd = 0f; return; }
        if (good) twitchEnd = Time.time + TwitchTime;
        flashEnd = Time.time + FlashTime;
        lastGood = good;
    }

    private bool lastGood;

    void LateUpdate()
    {
        if (!Showing) return;
        float tw = Mathf.Clamp01((twitchEnd - Time.time) / TwitchTime);
        if (icon != null)
        {
            float t = Time.time * 38f;
            icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t) * 18f * tw);
            icon.rectTransform.anchoredPosition = new Vector2(40f + Mathf.Sin(t * 1.3f) * 4f * tw, -56f + Mathf.Abs(Mathf.Sin(t * 0.5f)) * 16f * tw);
            icon.rectTransform.localScale = Vector3.one * (1f + 0.18f * tw);
        }
        if (label != null)
        {
            float fl = Mathf.Clamp01((flashEnd - Time.time) / FlashTime);
            label.color = Color.Lerp(Normal, lastGood ? Good : Bad, fl);
            label.rectTransform.localScale = Vector3.one * (1f + 0.12f * fl);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
