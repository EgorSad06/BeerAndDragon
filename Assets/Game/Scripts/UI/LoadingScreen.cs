using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Экран загрузки уровня: вместо чёрного экрана (пока сцена грузится и в ней первый раз собираются шейдеры) --
// чёрный фон, по центру крутится кольцо загрузки, внутри кольца пляшет жёлтый человечек. Обе анимации -- кадры
// гифок автора листами в Resources/UI/Loading (tools/sprites/loading_sprites.py), листаются по реальному времени.
//  - Load(scene) -- показать экран, загрузить сцену, дождаться, пока кадры пойдут ровно (шейдеры собраны), убрать;
//    так грузят меню (новая игра), «Ещё раз» / «В меню» после смерти, «В меню» из паузы, двери уровней;
//  - CoverNextLoad -- сцену грузит кто-то другой (меню после вступления): экран сразу, убрать -- когда загрузится;
//  - Show / Hide / Settle -- по частям: SceneTransition (спираль) показывает экран, когда кадр ушёл в темноту,
//    и убирает, когда новая сцена готова, -- поверх экран раскручивается из воронки.
// Экран живёт между сценами (DontDestroyOnLoad), рисуется поверх всего (порядок 600).
public class LoadingScreen : MonoBehaviour
{
    public const string RingPath = "UI/Loading/loading_ring", ManPath = "UI/Loading/loading_man";
    public const int RingCols = 6, RingRows = 3, RingFrames = 18, ManCols = 8, ManRows = 6, ManFrames = 48;
    public const float RingFrameTime = 0.1f, ManFrameTime = 0.04f;
    public const float RingSize = 260f, ManInRing = 0.4f;     // кольцо (в пикселях при 1080 по высоте), человечек -- доля кольца
    public const float SettleFrame = 0.05f, SettleMax = 8f, MinShown = 0.5f;

    public static LoadingScreen Instance { get; private set; }
    public static bool Visible => Instance != null && Instance.group != null && Instance.group.alpha > 0.001f;
    public static bool Loading { get; private set; }

    public RawImage Ring { get; private set; }
    public RawImage Man { get; private set; }

    private CanvasGroup group;
    private float target, fadeTime = 0.25f, shownAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        Loading = false;
    }

    static LoadingScreen Get()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        DontDestroyOnLoad(go);
        var s = go.AddComponent<LoadingScreen>();
        s.Build();
        Instance = s;
        return s;
    }

    private void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;                         // над переходом (500), диалогом, паузой
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        var black = new GameObject("Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(transform, false);
        black.color = Color.black;
        black.raycastTarget = false;
        var br = black.rectTransform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = br.offsetMax = Vector2.zero;

        Ring = Frame("Ring", Resources.Load<Texture2D>(RingPath), RingSize);
        Man = Frame("Man", Resources.Load<Texture2D>(ManPath), RingSize * ManInRing);
        Animate();
    }

    private RawImage Frame(string name, Texture2D tex, float size)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
        img.transform.SetParent(transform, false);
        img.texture = tex;
        img.raycastTarget = false;
        var r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(size, size);
        r.anchoredPosition = Vector2.zero;
        if (tex == null) Debug.LogWarning("[BeerAndDragon] Нет картинки экрана загрузки: Resources/" + name);
        return img;
    }

    // Текущие кадры гифок (по реальному времени: игра может стоять)
    public static int RingFrame(float time) => Mathf.FloorToInt(time / RingFrameTime) % RingFrames;
    public static int ManFrame(float time) => Mathf.FloorToInt(time / ManFrameTime) % ManFrames;

    static Rect Cell(int frame, int cols, int rows) =>
        new Rect((frame % cols) / (float)cols, 1f - (frame / cols + 1) / (float)rows, 1f / cols, 1f / rows);

    private void Animate()
    {
        float t = Time.unscaledTime;
        if (Ring != null) Ring.uvRect = Cell(RingFrame(t), RingCols, RingRows);
        if (Man != null) Man.uvRect = Cell(ManFrame(t), ManCols, ManRows);
    }

    void Update()
    {
        Animate();
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
        group.blocksRaycasts = group.alpha > 0.5f;
    }

    // Показать (fade -- за сколько секунд проявится; 0 -- сразу)
    public static void Show(float fade = 0.2f)
    {
        LoadingScreen s = Get();
        if (s.target < 1f) s.shownAt = Time.unscaledTime;
        s.target = 1f;
        s.fadeTime = fade;
        if (fade <= 0f) s.group.alpha = 1f;
        s.Animate();
    }

    public static void Hide(float fade = 0.3f)
    {
        if (Instance == null) return;
        Instance.target = 0f;
        Instance.fadeTime = fade;
        if (fade <= 0f) Instance.group.alpha = 0f;
    }

    // Подождать, пока новая сцена «разогреется»: несколько кадров подряд быстрее SettleFrame (первые кадры собирают
    // шейдеры и грузят текстуры -- это и есть «пустой экран»), но не дольше SettleMax; экран -- не меньше MinShown
    public static IEnumerator Settle()
    {
        float start = Time.unscaledTime;
        int smooth = 0;
        while (Time.unscaledTime - start < SettleMax)
        {
            yield return null;
            smooth = Time.unscaledDeltaTime < SettleFrame ? smooth + 1 : 0;
            bool shownLongEnough = Instance == null || Time.unscaledTime - Instance.shownAt >= MinShown;
            if (smooth >= 6 && shownLongEnough) break;
        }
    }

    // Сцену уже грузит кто-то другой (меню после вступления): показать экран сейчас, убрать, когда она загрузится и разогреется
    public static void CoverNextLoad()
    {
        LoadingScreen s = Get();
        Show(0f);
        SceneManager.sceneLoaded -= s.OnCoveredLoad;
        SceneManager.sceneLoaded += s.OnCoveredLoad;
    }

    private void OnCoveredLoad(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnCoveredLoad;
        StartCoroutine(SettleAndHide());
    }

    private IEnumerator SettleAndHide()
    {
        yield return Settle();
        Hide();
    }

    // Загрузить сцену за экраном загрузки
    public static void Load(string scene)
    {
        if (Loading) return;
        SceneCarry.Capture(scene);                                   // предметы, патроны и здоровье -- с собой
        LoadingScreen s = Get();
        s.StartCoroutine(s.Run(scene));
    }

    private IEnumerator Run(string scene)
    {
        Loading = true;
        Show(0.15f);
        yield return null;                                 // экран успел нарисоваться, прежде чем поток займёт загрузка
        yield return null;
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op != null)
            while (!op.isDone) yield return null;
        yield return Settle();
        Hide();
        Loading = false;
    }
}
