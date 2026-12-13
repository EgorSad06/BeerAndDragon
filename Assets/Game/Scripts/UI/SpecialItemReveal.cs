using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Получение особого предмета (скейт от Арлекино, грамота, ...): весь интерфейс прячется, игра замирает, предмет
// крутится в 3D на весь экран, за ним -- аура крутого предмета (лучи, свечение, искры), снизу -- что это такое.
// Звучит «вау» (Resources/SpecialItem/wow). Чтобы забрать -- кликнуть по предмету мышью.
//
// Сцена показа -- отдельная «сцена» далеко под уровнем (Stage) со своей камерой поверх основной.
// Show(...) можно звать когда угодно: показ ждёт, пока закроется разговор / пауза / мини-игра; несколько -- по очереди.
public class SpecialItemReveal : MonoBehaviour
{
    public static readonly Vector3 Stage = new Vector3(0f, -5000f, 0f);
    public const int SortingOrder = 400;             // поверх диалогов (250), HUD (100) и паузы (300)
    public const string SoundPath = "SpecialItem/wow";
    public const float ItemSize = 1.75f;              // самая длинная сторона предмета на экране, м
    public const float CameraDistance = 5.2f;

    public static string HintText = "Нажми на предмет, чтобы забрать";
    public static string HeaderText = "ОСОБЫЙ ПРЕДМЕТ";

    class Request
    {
        public GameObject model;
        public Texture card;
        public string title, description;
        public Color aura;
        public Action onAccept;
    }

    static readonly Queue<Request> queue = new Queue<Request>();
    static SpecialItemReveal runner;

    public static SpecialItemReveal Current { get; private set; }   // идёт показ
    public static bool IsOpen => Current != null;
    public static int Pending => queue.Count;

    // что сейчас на экране (для проверок)
    public string Title { get; private set; }
    public bool Hover { get; private set; }
    public bool Accepted { get; private set; }
    public Transform Item => pivot;
    public Camera StageCamera => cam;

    private Request req;
    private Transform root, pivot, rays1, rays2, glow;
    private readonly List<Transform> sparks = new List<Transform>();
    private Camera cam;
    private Canvas canvas;
    private Text header, title, desc, hint;
    private Image flash;
    private AudioSource audioSrc;
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private float t, accT, spin, hoverK, savedTimeScale = 1f;
    private bool wasLocked, cursorVisible;
    private CursorLockMode cursorLock;
    private Vector3 itemScale;
    private float tilt = 14f;

    // ---------------- запросы ----------------

    // Предмет -- 3D-модель (копируются только её сетки и материалы, скрипты не оживают)
    public static void Show(GameObject model, string title, string description, Action onAccept, Color? aura = null) =>
        Enqueue(new Request { model = model, title = title, description = description, onAccept = onAccept, aura = aura ?? DefaultAura });

    // Предмет -- картинка (грамота): толстая карточка с картинкой с двух сторон
    public static void ShowCard(Texture picture, string title, string description, Action onAccept, Color? aura = null) =>
        Enqueue(new Request { card = picture, title = title, description = description, onAccept = onAccept, aura = aura ?? DefaultAura });

    public static readonly Color DefaultAura = new Color(1f, 0.78f, 0.25f);

    static void Enqueue(Request r)
    {
        queue.Enqueue(r);
        if (runner == null) runner = new GameObject("SpecialItemReveal").AddComponent<SpecialItemReveal>();
    }

    // Можно начинать показ: ничего другого на экране не идёт
    public static bool CanStart()
    {
        if (DialogueBox.IsOpen || PauseMenu.IsPaused || YogaMiniGame.Current != null) return false;
        if (HarlequinParty.Current != null && HarlequinParty.Current.Running) return false;
        PlayerHealth p = PlayerReach.Player;
        return p == null || !p.IsDead;
    }

    void OnDestroy()
    {
        if (Current == this) { Restore(); Current = null; }
        if (runner == this) runner = null;
    }

    void Update()
    {
        if (Current != this)
        {
            if (queue.Count == 0) { Destroy(gameObject); return; }
            if (CanStart()) Open(queue.Dequeue());
            return;
        }
        Tick(Time.unscaledDeltaTime);
    }

    // ---------------- показ ----------------

    private void Open(Request r)
    {
        req = r;
        Current = this;
        Title = r.title;
        Accepted = false;
        t = 0f; accT = 0f; spin = 0f; hoverK = 0f;
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        wasLocked = PlayerInputLock.Locked;
        PlayerInputLock.Locked = true;
        cursorLock = Cursor.lockState; cursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        hiddenCanvases.Clear();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas && c.enabled) { c.enabled = false; hiddenCanvases.Add(c); }   // весь UI, включая экран смерти

        BuildStage(r);
        BuildUi(r);
        AudioClip wow = Resources.Load<AudioClip>(SoundPath);
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 0f;
        audioSrc.ignoreListenerPause = true;
        if (wow != null) audioSrc.PlayOneShot(wow);
    }

    private void Tick(float dt)
    {
        t += dt;
        float appear = Mathf.Clamp01(t / 0.45f);
        float pop = appear < 1f ? EaseOutBack(appear) : 1f;

        Hover = !Accepted && t > 0.3f && PointerOnItem(Input.mousePosition);
        hoverK = Mathf.MoveTowards(hoverK, Hover ? 1f : 0f, dt * 6f);
        spin += dt * Mathf.Lerp(55f, 140f, hoverK);
        float bob = Mathf.Sin(t * 1.6f) * 0.08f;
        pivot.localPosition = Vector3.up * bob;
        pivot.localRotation = Quaternion.Euler(tilt + Mathf.Sin(t * 1.1f) * 5f, 0f, 0f) * Quaternion.Euler(0f, spin, 0f);

        float accept = Accepted ? Mathf.Clamp01(accT / 0.5f) : 0f;
        float s = pop * (1f + 0.08f * hoverK) * (1f + accept * 0.5f) * (1f - Mathf.Pow(accept, 3f));
        pivot.localScale = itemScale * Mathf.Max(0.0001f, s);

        float auraK = pop * (1f + 0.35f * hoverK) * (1f - accept);
        rays1.localRotation = Quaternion.Euler(0f, 0f, t * 18f);
        rays2.localRotation = Quaternion.Euler(0f, 0f, -t * 11f + 7f);
        rays1.localScale = Vector3.one * 7.5f * auraK;
        rays2.localScale = Vector3.one * 6.2f * auraK * (1f + 0.06f * Mathf.Sin(t * 3f));
        glow.localScale = Vector3.one * 4.6f * auraK * (1f + 0.08f * Mathf.Sin(t * 2.2f));
        for (int i = 0; i < sparks.Count; i++)
        {
            float a = i * 2.39996f + t * (0.4f + (i % 5) * 0.12f) * (i % 2 == 0 ? 1f : -1f);
            float r = 1.6f + (i % 7) * 0.22f + Mathf.Sin(t * 0.9f + i) * 0.15f;
            sparks[i].localPosition = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f, (i % 3 - 1) * 0.6f);
            float tw = Mathf.Max(0f, Mathf.Sin(t * (3f + i % 4) + i * 1.7f));
            sparks[i].localScale = Vector3.one * (0.12f + 0.22f * tw) * auraK;
            sparks[i].localRotation = Quaternion.Euler(0f, 0f, t * 90f + i * 40f);
        }

        float uiA = Mathf.Clamp01((t - 0.25f) / 0.4f) * (1f - accept);
        SetAlpha(header, uiA); SetAlpha(title, uiA); SetAlpha(desc, uiA);
        SetAlpha(hint, uiA * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 2.5f))) * (Hover ? 1.2f : 1f));
        title.transform.localScale = Vector3.one * (appear < 1f ? 0.6f + 0.4f * EaseOutBack(appear) : 1f);
        flash.color = new Color(1f, 1f, 1f, Mathf.Max(0.6f * (1f - Mathf.Clamp01(t / 0.35f)), Accepted ? 0.8f * Mathf.Sin(accept * Mathf.PI) : 0f));

        if (!Accepted && Hover && Input.GetMouseButtonDown(0)) Accept();
        if (Accepted)
        {
            accT += dt;
            if (accT >= 0.5f) Close();
        }
    }

    // Забрать предмет (клик по нему; для проверок -- напрямую)
    public void Accept()
    {
        if (Current != this || Accepted) return;
        Accepted = true;
        accT = 0f;
        if (audioSrc != null) audioSrc.PlayOneShot(Ding(), 0.7f);
    }

    private void Close()
    {
        Action done = req != null ? req.onAccept : null;
        Restore();
        Current = null;
        req = null;
        try { done?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
    }

    private void Restore()
    {
        if (root != null) Destroy(root.gameObject);
        if (canvas != null) Destroy(canvas.gameObject);
        if (audioSrc != null) Destroy(audioSrc, 2f);
        root = null; canvas = null; sparks.Clear();
        foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
        hiddenCanvases.Clear();
        Time.timeScale = savedTimeScale;
        PlayerInputLock.Locked = wasLocked;
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }

    // ---------------- 3D ----------------

    private void BuildStage(Request r)
    {
        root = new GameObject("SpecialItemStage").transform;
        root.position = Stage;

        cam = new GameObject("StageCamera").AddComponent<Camera>();
        cam.transform.SetParent(root, false);
        cam.transform.localPosition = new Vector3(0f, -0.3f, -CameraDistance);   // предмет -- чуть выше центра, под ним надписи
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.035f, 0.02f, 0.06f);
        Camera main = Camera.main != null ? Camera.main : FurryEnemy.ViewCamera();
        cam.depth = (main != null ? main.depth : 0f) + 50f;
        var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.volumeLayerMask = 0;

        Color aura = r.aura;
        Quad(root, "Backdrop", new Vector3(0f, 0f, 6f), 16f, GlowTexture(), new Color(aura.r * 0.25f, aura.g * 0.15f, aura.b * 0.35f + 0.08f, 1f));
        glow = Quad(root, "Glow", new Vector3(0f, 0f, 1.6f), 1f, GlowTexture(), new Color(aura.r, aura.g, aura.b, 0.9f));
        rays1 = Quad(root, "Rays", new Vector3(0f, 0f, 2f), 1f, RaysTexture(), new Color(aura.r, aura.g, aura.b, 0.55f));
        rays2 = Quad(root, "Rays2", new Vector3(0f, 0f, 1.9f), 1f, RaysTexture(), new Color(1f, 1f, 1f, 0.3f));
        sparks.Clear();
        for (int i = 0; i < 26; i++)
            sparks.Add(Quad(root, "Spark", Vector3.zero, 1f, SparkTexture(), Color.Lerp(aura, Color.white, 0.6f)));

        // свет только для показа (точечный, далеко от уровня)
        AddLight(new Vector3(2.2f, 2.4f, -3f), new Color(1f, 0.93f, 0.82f), 6f, 14f);
        AddLight(new Vector3(-2.8f, 0.2f, -2f), new Color(0.55f, 0.65f, 1f), 3f, 12f);
        AddLight(new Vector3(0f, 1.2f, 2.2f), aura, 5f, 8f);

        pivot = new GameObject("Item").transform;
        pivot.SetParent(root, false);
        Transform visual = r.card != null ? Card(r.card) : Visual(r.model);
        visual.SetParent(pivot, false);
        Bounds b = LocalBounds(pivot);
        float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        visual.localPosition -= b.center;
        itemScale = Vector3.one * (size > 1e-4f ? ItemSize / size : 1f);
        tilt = FlatTilt(b.size);
        pivot.localScale = Vector3.one * 0.0001f;
    }

    private void AddLight(Vector3 at, Color c, float intensity, float range)
    {
        var l = new GameObject("StageLight").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.transform.localPosition = at;
        l.type = LightType.Point;
        l.color = c; l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None;
    }

    // Копия внешнего вида: только сетки и материалы (Awake/Start скриптов модели не вызываются)
    public static Transform Visual(GameObject src)
    {
        var copy = new GameObject("Visual").transform;
        if (src == null) return copy;
        Matrix4x4 toRoot = src.transform.worldToLocalMatrix;
        foreach (MeshFilter mf in src.GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mf.sharedMesh == null) continue;
            AddPart(copy, mf.name, mf.sharedMesh, mr.sharedMaterials, toRoot * mf.transform.localToWorldMatrix);
        }
        foreach (SkinnedMeshRenderer sr in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (sr.sharedMesh != null) AddPart(copy, sr.name, sr.sharedMesh, sr.sharedMaterials, toRoot * sr.transform.localToWorldMatrix);
        return copy;
    }

    static void AddPart(Transform parent, string name, Mesh mesh, Material[] mats, Matrix4x4 m)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = m.GetColumn(3);
        go.transform.localRotation = m.rotation;
        go.transform.localScale = m.lossyScale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Карточка с картинкой: лицо и оборот, тонкий торец
    private static Transform Card(Texture tex)
    {
        var card = new GameObject("Card").transform;
        float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
        Vector3 size = new Vector3(aspect, 1f, 1f);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var face = new Material(lit);
        face.SetTexture("_BaseMap", tex);
        face.SetFloat("_Smoothness", 0.25f);
        foreach (float side in new[] { -1f, 1f })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = side < 0f ? "Front" : "Back";
            q.transform.SetParent(card, false);
            q.transform.localPosition = new Vector3(0f, 0f, side * 0.012f);
            q.transform.localRotation = side < 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            q.transform.localScale = size;
            q.GetComponent<MeshRenderer>().sharedMaterial = face;
        }
        var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(edge.GetComponent<Collider>());
        edge.name = "Edge";
        edge.transform.SetParent(card, false);
        edge.transform.localScale = new Vector3(aspect * 0.995f, 0.995f, 0.022f);
        var paper = new Material(lit);
        paper.SetColor("_BaseColor", new Color(0.93f, 0.86f, 0.66f));
        edge.GetComponent<MeshRenderer>().sharedMaterial = paper;
        return card;
    }

    // Плоский лежачий предмет (скейт) наклоняем к камере сильнее -- иначе он виден ребром
    public static float FlatTilt(Vector3 size)
    {
        float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        return size.y < longest * 0.3f ? 40f : 14f;
    }

    static Bounds LocalBounds(Transform pivot)
    {
        bool any = false;
        Bounds b = new Bounds();
        Matrix4x4 inv = pivot.worldToLocalMatrix;
        foreach (MeshFilter mf in pivot.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = inv * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    // Курсор над предметом: луч камеры показа проходит через шар вокруг предмета
    public bool PointerOnItem(Vector2 screen)
    {
        if (cam == null || pivot == null) return false;
        Ray ray = cam.ScreenPointToRay(screen);
        return RayHitsSphere(ray, pivot.position, ItemSize * 0.55f);
    }

    public static bool RayHitsSphere(Ray ray, Vector3 center, float radius)
    {
        Vector3 oc = center - ray.origin;
        float along = Vector3.Dot(oc, ray.direction.normalized);
        if (along < 0f) return false;
        return (oc - ray.direction.normalized * along).sqrMagnitude <= radius * radius;
    }

    // Где предмет на экране (для проверок -- туда «кликнуть»)
    public Vector2 ItemScreenPoint() => cam != null && pivot != null ? (Vector2)cam.WorldToScreenPoint(pivot.position) : Vector2.zero;

    // ---------------- UI ----------------

    private void BuildUi(Request r)
    {
        var go = new GameObject("SpecialItemUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color gold = Color.Lerp(r.aura, new Color(1f, 0.9f, 0.5f), 0.5f);

        header = Label(go.transform, "Header", HeaderText, font, 34, gold, new Vector2(0.5f, 1f), new Vector2(0f, -70f), 1200f);
        title = Label(go.transform, "Title", r.title, font, 72, gold, new Vector2(0.5f, 0f), new Vector2(0f, 215f), 1600f);
        title.fontStyle = FontStyle.Bold;
        desc = Label(go.transform, "Description", r.description, font, 32, new Color(0.95f, 0.93f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 135f), 1300f);
        hint = Label(go.transform, "Hint", HintText, font, 28, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 60f), 1200f);
        KeyText.Attach(desc);
        KeyText.Attach(hint);

        var f = new GameObject("Flash", typeof(RectTransform), typeof(Image));
        f.transform.SetParent(go.transform, false);
        var fr = (RectTransform)f.transform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
        flash = f.GetComponent<Image>();
        flash.raycastTarget = false;
        flash.color = new Color(1f, 1f, 1f, 0.6f);
    }

    static Text Label(Transform parent, string name, string text, Font font, int size, Color c, Vector2 anchor, Vector2 pos, float width)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, size * 2.6f);
        var t = go.GetComponent<Text>();
        t.font = font; t.fontSize = size; t.text = text; t.color = new Color(c.r, c.g, c.b, 0f);
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        var o = go.GetComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.85f);
        o.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    static void SetAlpha(Graphic g, float a)
    {
        if (g == null) return;
        Color c = g.color;
        c.a = Mathf.Clamp01(a);
        g.color = c;
    }

    public static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // ---------------- аура: картинки и материалы ----------------

    static Texture2D rays, glowTex, spark;
    static Material auraTemplate;

    static Transform Quad(Transform parent, string name, Vector3 pos, float size, Texture tex, Color tint)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = name;
        q.transform.SetParent(parent, false);
        q.transform.localPosition = pos;
        q.transform.localScale = Vector3.one * size;
        var r = q.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var m = new Material(AuraTemplate());
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        r.sharedMaterial = m;
        return q.transform;
    }

    // Прозрачный аддитивный неосвещаемый материал (шаблон -- Resources/SpecialItem/RevealGlow, иначе собирается сам)
    static Material AuraTemplate()
    {
        if (auraTemplate != null) return auraTemplate;
        auraTemplate = Resources.Load<Material>("SpecialItem/RevealGlow");
        if (auraTemplate == null) auraTemplate = MakeAdditive(Shader.Find("Universal Render Pipeline/Unlit"));
        return auraTemplate;
    }

    public static Material MakeAdditive(Shader unlit)
    {
        var m = new Material(unlit);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    // Лучи: 18 клиньев, мягко гаснущих к краю
    public static Texture2D RaysTexture()
    {
        if (rays != null) return rays;
        const int n = 256;
        rays = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RevealRays" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                float wedge = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a * 9f)), 6f);
                float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
                byte v = (byte)(255f * Mathf.Clamp01(wedge * fade * 1.4f));
                px[y * n + x] = new Color32(255, 255, 255, v);
            }
        rays.SetPixels32(px);
        rays.Apply();
        return rays;
    }

    public static Texture2D GlowTexture()
    {
        if (glowTex != null) return glowTex;
        const int n = 128;
        glowTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RevealGlow" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f)));
            }
        glowTex.SetPixels32(px);
        glowTex.Apply();
        return glowTex;
    }

    // Искра: четырёхлучевая звёздочка
    public static Texture2D SparkTexture()
    {
        if (spark != null) return spark;
        const int n = 64;
        spark = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RevealSpark" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / n * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / n * 2f - 1f);
                float star = Mathf.Clamp01(1f - dx * dy * 40f - Mathf.Max(dx, dy) * 0.9f);
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 3f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(star + core)));
            }
        spark.SetPixels32(px);
        spark.Apply();
        return spark;
    }

    // Короткий «дзынь» при получении
    static AudioClip ding;
    static AudioClip Ding()
    {
        if (ding != null) return ding;
        const int rate = 22050;
        int len = Mathf.RoundToInt(rate * 0.5f);
        var d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Exp(-t * 7f);
            d[i] = env * 0.35f * (Mathf.Sin(2f * Mathf.PI * 1318.5f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1975.5f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2637f * t));
        }
        ding = AudioClip.Create("RevealDing", len, 1, rate, false);
        ding.SetData(d, 0);
        return ding;
    }
}
