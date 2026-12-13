using UnityEngine;
using UnityEngine.UI;

// Запись с FPV-дрона в правом верхнем углу (мини-игра Lvl3_Bridge): отдельная камера летит над мостом, смотрит на
// армию скелетов и пишет в RenderTexture; поверх -- REC с мигающей точкой, время, рамка, полосы помех.
// Show(target, from) -- дрон заходит издалека (сбоку, ниже и дальше), за approach секунд выходит на точку from
// относительно цели и дальше облетает её по дуге (orbitSpeed), кренясь в повороте, как FPV; Hide() -- выключить
// (камера тоже выключается -- не тратит кадр).
public class DroneFeed : MonoBehaviour
{
    public static DroneFeed Instance { get; private set; }

    public bool Showing => root != null && root.gameObject.activeSelf;
    public Camera Cam => cam;
    public float approach = 1.9f;           // за сколько секунд дрон долетает до точки зависания
    public float orbitSpeed = 13f;          // облёт цели, градусов в секунду
    public float Roll { get; private set; }  // текущий крен (для проверки)
    public RenderTexture Texture => rt;

    private Camera cam;
    private RenderTexture rt;
    private RectTransform root;
    private Text rec, info;
    private Image dot;
    private RawImage noise;
    private Vector3 target, offset;
    private float shownAt, shake, orbitSign = 1f;
    private Vector3 lastPos;
    private bool placed;
    private Texture2D noiseTex;

    public static DroneFeed Create()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("DroneFeed");
        var feed = go.AddComponent<DroneFeed>();
        feed.Build();
        Instance = feed;
        return feed;
    }

    private void Build()
    {
        rt = new RenderTexture(480, 270, 24) { name = "DroneFeedRT", filterMode = FilterMode.Point };
        var camGo = new GameObject("DroneCam");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.targetTexture = rt;
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 600f;
        cam.enabled = false;

        var canvasGo = new GameObject("DroneFeedCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;                       // над HUD, под блокнотом
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        root = new GameObject("Feed", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvasGo.transform, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 1f);
        root.anchoredPosition = new Vector2(-24f, -24f);
        root.sizeDelta = new Vector2(576f, 324f);
        var frame = root.gameObject.AddComponent<Image>();
        frame.color = new Color(0.05f, 0.05f, 0.05f, 0.95f);
        frame.raycastTarget = false;

        var view = new GameObject("View", typeof(RectTransform)).AddComponent<RawImage>();
        view.rectTransform.SetParent(root, false);
        Stretch(view.rectTransform, 6f);
        view.texture = rt;
        view.color = new Color(0.92f, 1f, 0.92f);        // зеленоватый оттенок дешёвой камеры
        view.raycastTarget = false;

        noiseTex = new Texture2D(64, 36, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        noise = new GameObject("Noise", typeof(RectTransform)).AddComponent<RawImage>();
        noise.rectTransform.SetParent(root, false);
        Stretch(noise.rectTransform, 6f);
        noise.texture = noiseTex;
        noise.raycastTarget = false;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        dot = new GameObject("RecDot", typeof(RectTransform)).AddComponent<Image>();
        dot.rectTransform.SetParent(root, false);
        dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 1f);
        dot.rectTransform.anchoredPosition = new Vector2(30f, -28f);
        dot.rectTransform.sizeDelta = new Vector2(16f, 16f);
        dot.color = new Color(1f, 0.1f, 0.08f);
        dot.raycastTarget = false;
        rec = NewText(font, "REC", new Vector2(44f, -28f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), 26);
        info = NewText(font, "", new Vector2(-14f, 22f), TextAnchor.MiddleRight, new Vector2(1f, 0f), 20);
        NewText(font, "FPV  CH-3", new Vector2(-14f, -28f), TextAnchor.MiddleRight, new Vector2(1f, 1f), 22);

        // перекрестие по центру
        foreach (var size in new[] { new Vector2(40f, 2f), new Vector2(2f, 40f) })
        {
            var c = new GameObject("Cross", typeof(RectTransform)).AddComponent<Image>();
            c.rectTransform.SetParent(root, false);
            c.rectTransform.sizeDelta = size;
            c.color = new Color(1f, 1f, 1f, 0.6f);
            c.raycastTarget = false;
        }
        root.gameObject.SetActive(false);
    }

    private Text NewText(Font font, string s, Vector2 at, TextAnchor align, Vector2 anchor, int size)
    {
        var t = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
        t.rectTransform.SetParent(root, false);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = anchor;
        t.rectTransform.anchoredPosition = at;
        t.rectTransform.sizeDelta = new Vector2(400f, 32f);
        t.font = font;
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = align;
        t.raycastTarget = false;
        t.text = s;
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.8f);
        return t;
    }

    private static void Stretch(RectTransform r, float inset)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
    }

    // Висит над точкой: сзади-сбоку и выше, смотрит на неё
    public void Show(Vector3 lookAt, Vector3 from)
    {
        target = lookAt;
        offset = from;
        shownAt = Time.time;
        orbitSign = Random.value < 0.5f ? -1f : 1f;
        placed = false;
        Roll = 0f;
        cam.enabled = true;
        root.gameObject.SetActive(true);
        Place();
    }

    public void Hide()
    {
        if (cam != null) cam.enabled = false;
        if (root != null) root.gameObject.SetActive(false);
    }

    // Трясёт картинку (взрыв рядом с дроном)
    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    void LateUpdate()
    {
        if (!Showing) return;
        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 2f);
        Place();
        float t = Time.time - shownAt;
        dot.enabled = Mathf.Repeat(Time.time, 1f) < 0.6f;
        info.text = $"00:{Mathf.FloorToInt(t):00}:{Mathf.FloorToInt(t * 30f) % 30:00}   ALT {cam.transform.position.y - target.y:0}m";
        rec.text = "REC";
        // помехи: редкие светлые точки и полоса, сильнее при тряске
        float level = 0.04f + shake * 0.4f;
        var px = new Color32[noiseTex.width * noiseTex.height];
        int band = Random.Range(0, noiseTex.height);
        for (int y = 0; y < noiseTex.height; y++)
            for (int x = 0; x < noiseTex.width; x++)
            {
                bool on = Random.value < level || (y == band && Random.value < 0.5f);
                byte v = (byte)Random.Range(150, 255);
                px[y * noiseTex.width + x] = on ? new Color32(v, v, v, 90) : new Color32(0, 0, 0, 0);
            }
        noiseTex.SetPixels32(px);
        noiseTex.Apply(false);
    }

    // Где дрон сейчас: заход издалека -> точка from -> облёт по дуге; крен -- от бокового движения
    private void Place()
    {
        float t = Time.time - shownAt;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.1f, approach)));
        Vector3 side = Vector3.Cross(Vector3.up, offset).normalized * orbitSign;
        Vector3 far = offset * 1.8f + side * 10f;                        // заходит сбоку и издалека,
        far.y = offset.y * 0.55f;                                         // низко над пропастью
        Vector3 rel = Vector3.Lerp(far, offset, k);
        rel = Quaternion.Euler(0f, (t - approach) * orbitSpeed * orbitSign, 0f) * rel;    // облетает цель
        Vector3 drift = new Vector3(Mathf.Sin(t * 0.7f) * 0.8f, Mathf.Sin(t * 1.3f) * 0.4f, Mathf.Cos(t * 0.5f) * 0.8f);
        Vector3 pos = target + rel + drift + Random.insideUnitSphere * shake * 0.6f;
        float dt = Mathf.Max(Time.deltaTime, 0.001f);
        Vector3 look = target - pos;
        if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, look).normalized;
        float lateral = placed ? Vector3.Dot(pos - lastPos, right) / dt : 0f;
        Roll = Mathf.Lerp(Roll, Mathf.Clamp(-lateral * 1.6f, -28f, 28f), 1f - Mathf.Exp(-dt * 5f));
        lastPos = pos;
        placed = true;
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(0f, 0f, Roll + Mathf.Sin(t * 0.9f) * 2.5f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (rt != null) rt.Release();
    }
}
