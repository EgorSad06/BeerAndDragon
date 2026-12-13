using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Телеграфная лента (Lvl3_Bridge): после удачного выстрела справа из щели аппарата выползает бумажная лента с
// донесением («ПОПАДАНИЕ ТЧК НАКРЫТО ВРАГОВ 47 ТЧК»), пока стучит морзянка -- случайные printTime секунд из записи;
// спустя hold секунд лента втягивается обратно. Print -- напечатать (предыдущая лента сразу убирается).
public class TelegraphTape : MonoBehaviour
{
    public static TelegraphTape Instance { get; private set; }

    public const float TapeLength = 1000f, TapeHeight = 60f;
    public bool Showing => root != null && root.gameObject.activeSelf;
    public float Extended { get; private set; }                // 0 -- в аппарате, 1 -- вытянута целиком
    public string Message => text != null ? text.text : "";
    public bool Sounding => audioSource != null && audioSource.isPlaying;
    public float SoundStart { get; private set; }             // с какой секунды записи стучит морзянка
    public AudioClip Clip => audioSource != null ? audioSource.clip : null;

    private RectTransform root, tape;
    private Text text;
    private AudioSource audioSource;
    private Coroutine running;

    public static TelegraphTape Print(string message, Texture2D paper, AudioClip morse, float printTime = 2f, float hold = 2f)
    {
        if (Instance == null)
        {
            var go = new GameObject("TelegraphTape");
            Instance = go.AddComponent<TelegraphTape>();
            Instance.Build(paper);
        }
        Instance.Run(message, morse, printTime, hold);
        return Instance;
    }

    public static void Hide()
    {
        if (Instance == null) return;
        if (Instance.running != null) Instance.StopCoroutine(Instance.running);
        Instance.running = null;
        Instance.audioSource.Stop();
        Instance.Extended = 0f;
        if (Instance.root != null) Instance.root.gameObject.SetActive(false);
    }

    private void Build(Texture2D paper)
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;

        var canvasGo = new GameObject("TelegraphCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 125;                                  // над записью дрона (120), под блокнотом (300)
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        root = new GameObject("Telegraph", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvasGo.transform, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0.5f);
        root.anchoredPosition = new Vector2(0f, 40f);               // под записью дрона
        root.sizeDelta = new Vector2(TapeLength + 90f, 120f);

        // щель, из которой идёт лента: окно с бумагой внутри (маска) -- и сама лента
        var window = new GameObject("TapeWindow", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        window.SetParent(root, false);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(1f, 0.5f);
        window.anchoredPosition = new Vector2(-70f, 0f);
        window.sizeDelta = new Vector2(TapeLength, TapeHeight + 16f);

        var shadow = new GameObject("TapeShadow", typeof(RectTransform)).AddComponent<Image>();
        tape = new GameObject("Tape", typeof(RectTransform)).GetComponent<RectTransform>();
        tape.SetParent(window, false);
        tape.anchorMin = tape.anchorMax = tape.pivot = new Vector2(1f, 0.5f);
        tape.sizeDelta = new Vector2(TapeLength, TapeHeight);
        shadow.rectTransform.SetParent(tape, false);
        shadow.rectTransform.anchorMin = Vector2.zero;
        shadow.rectTransform.anchorMax = Vector2.one;
        shadow.rectTransform.offsetMin = new Vector2(6f, -7f);
        shadow.rectTransform.offsetMax = new Vector2(6f, -7f);
        shadow.color = new Color(0f, 0f, 0f, 0.45f);
        shadow.raycastTarget = false;
        var paperImg = new GameObject("Paper", typeof(RectTransform)).AddComponent<RawImage>();
        paperImg.rectTransform.SetParent(tape, false);
        paperImg.rectTransform.anchorMin = Vector2.zero;
        paperImg.rectTransform.anchorMax = Vector2.one;
        paperImg.rectTransform.offsetMin = paperImg.rectTransform.offsetMax = Vector2.zero;
        paperImg.texture = paper;
        paperImg.color = paper != null ? Color.white : new Color(0.93f, 0.92f, 0.86f);
        paperImg.raycastTarget = false;

        text = new GameObject("Message", typeof(RectTransform)).AddComponent<Text>();
        text.rectTransform.SetParent(tape, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(34f, 0f);
        text.rectTransform.offsetMax = new Vector2(-20f, 0f);
        text.font = TypewriterFont();
        text.fontSize = 30;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.color = new Color(0.05f, 0.05f, 0.09f);
        text.raycastTarget = false;

        // аппарат: тёмный железный корпус у края экрана, латунная щель
        var body = new GameObject("Printer", typeof(RectTransform)).AddComponent<Image>();
        body.rectTransform.SetParent(root, false);
        body.rectTransform.anchorMin = body.rectTransform.anchorMax = body.rectTransform.pivot = new Vector2(1f, 0.5f);
        body.rectTransform.anchoredPosition = Vector2.zero;
        body.rectTransform.sizeDelta = new Vector2(84f, 120f);
        body.color = new Color(0.13f, 0.12f, 0.11f);
        body.raycastTarget = false;
        body.gameObject.AddComponent<Outline>().effectColor = new Color(0.45f, 0.34f, 0.16f);
        var slot = new GameObject("Slot", typeof(RectTransform)).AddComponent<Image>();
        slot.rectTransform.SetParent(body.rectTransform, false);
        slot.rectTransform.anchorMin = slot.rectTransform.anchorMax = slot.rectTransform.pivot = new Vector2(0f, 0.5f);
        slot.rectTransform.anchoredPosition = new Vector2(-4f, 0f);
        slot.rectTransform.sizeDelta = new Vector2(16f, TapeHeight + 14f);
        slot.color = new Color(0.62f, 0.47f, 0.2f);
        slot.raycastTarget = false;
        root.gameObject.SetActive(false);
    }

    private static Font TypewriterFont()
    {
        Font os = Font.CreateDynamicFontFromOSFont(new[] { "Courier New", "Lucida Console", "Consolas", "Liberation Mono", "DejaVu Sans Mono" }, 28);
        return os != null ? os : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void Run(string message, AudioClip morse, float printTime, float hold)
    {
        if (running != null) StopCoroutine(running);
        text.text = message;
        root.gameObject.SetActive(true);
        running = StartCoroutine(Play(morse, printTime, hold));
    }

    private IEnumerator Play(AudioClip morse, float printTime, float hold)
    {
        // морзянка: случайный кусок записи длиной printTime
        audioSource.Stop();
        audioSource.volume = 0.8f;
        if (morse != null)
        {
            SoundStart = morse.length > printTime ? Random.Range(0f, morse.length - printTime) : 0f;
            audioSource.clip = morse;
            audioSource.time = SoundStart;
            audioSource.Play();
        }
        // выползает рывками (как печатает аппарат)
        for (float t = 0f; t < printTime; t += Time.deltaTime)
        {
            float k = t / printTime;
            Extended = Mathf.Floor(k * 40f) / 40f + Mathf.Repeat(t * 40f / printTime, 1f) * 0.25f / 40f;
            Place();
            if (t > printTime - 0.12f) audioSource.volume = Mathf.Max(0f, 0.8f * (printTime - t) / 0.12f);   // без щелчка
            yield return null;
        }
        audioSource.Stop();
        Extended = 1f;
        Place();
        yield return new WaitForSeconds(hold);
        // втягивается обратно -- быстро, с ускорением
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = t / 0.45f;
            Extended = 1f - k * k;
            Place();
            yield return null;
        }
        Extended = 0f;
        root.gameObject.SetActive(false);
        running = null;
    }

    private void Place()
    {
        if (tape != null) tape.anchoredPosition = new Vector2(TapeLength * (1f - Extended), 0f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
