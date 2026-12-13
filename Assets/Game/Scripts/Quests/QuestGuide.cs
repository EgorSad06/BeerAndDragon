using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Подсказка, куда идти: полупрозрачная жёлтая мишура от игрока к цели выбранного задания (QuestTracker; выбрать --
// клик по заданию в журнале, J). Цель в этой сцене даёт книга заданий (QuestBook.Entry.target, Where). Путь -- по
// NavMesh, если он есть в сцене (обходит стены), иначе напрямую; точки ложатся на землю (луч вниз), первые полметра
// у ног не рисуются, дальше maxLength не тянется. Пересчёт -- несколько раз в секунду.
// Вид (Look) -- варианты на выбор:
//  - Ribbon  -- плоская лента мишуры на земле, бахрома бежит к цели;
//  - Garland -- гирлянда: две скрученные нити мишуры на уровне пояса, провисают между невидимыми крючками;
//  - Pompoms -- помпоны мишуры, плывущие к цели над землёй на тонкой нитке.
// Сверху экрана -- название задания (цели здесь нет -- «цель в другом месте»). Выполнено или провалено -- выбор
// снимается. В разговоре и в кат-сценах мишуры нет. Ставится сам при запуске игры, живёт между сценами.
public class QuestGuide : MonoBehaviour
{
    public enum Look { Ribbon, Garland, Pompoms }

    public static Look Style = Look.Pompoms;      // какой вариант показывать (выбран автором -- помпоны)
    public static QuestGuide Instance { get; private set; }

    public float maxLength = 70f;
    public float skipNear = 0.6f;
    public float refresh = 0.25f;
    public Color tint = new Color(1.35f, 1.08f, 0.32f, 0.72f);

    public bool Visible { get; private set; }
    public Vector3? Target { get; private set; }
    public float PathLength { get; private set; }
    public bool OnNavMesh { get; private set; }
    public IReadOnlyList<Vector3> Points => ground;

    private readonly List<Vector3> ground = new List<Vector3>();
    private readonly List<Vector3> buf = new List<Vector3>();
    private readonly RaycastHit[] hits = new RaycastHit[12];
    private NavMeshPath nav;
    private float nextPath, nextFind;
    private Transform player;
    private LineRenderer ribbon, strandA, strandB, thread;
    private readonly List<Transform> poms = new List<Transform>();
    private Material ribbonMat, fluffMat, pomMat;
    private Text label;
    private Look built = (Look)(-1);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (Instance != null) return;
        var go = new GameObject("QuestGuide");
        DontDestroyOnLoad(go);
        go.AddComponent<QuestGuide>();
    }

    void Awake()
    {
        Instance = this;
        nav = new NavMeshPath();
        SceneManager.sceneLoaded += OnSceneLoaded;
        BuildLabel();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        player = null;
        nextPath = nextFind = 0f;
        ground.Clear();
    }

    // Пересчитать путь сейчас (а не через refresh) -- для проверок
    public void ForceRefresh() => nextPath = 0f;

    void LateUpdate()
    {
        QuestBook.Entry e = Current();
        if (player == null && e != null && Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 0.5f;
            KnightMovement k = FindFirstObjectByType<KnightMovement>();
            player = k != null ? k.transform : null;
        }
        bool hide = e == null || player == null || DialogueBox.IsOpen || CutscenePlayer.IsPlaying || SceneTransition.Busy;
        if (!hide && Time.unscaledTime >= nextPath)
        {
            nextPath = Time.unscaledTime + refresh;
            Target = e.target != null ? e.target() : null;
            BuildPath();
        }
        bool draw = !hide && Target.HasValue && ground.Count >= 2;
        Visible = draw;
        if (built != Style) Rebuild();
        if (draw) Draw();
        SetActive(draw);
        label.enabled = e != null && player != null && !DialogueBox.IsOpen && !CutscenePlayer.IsPlaying;
        if (label.enabled) label.text = "» " + e.title + (Target.HasValue ? "" : "   (цель -- в другом месте)");
    }

    // Выбранное задание, если оно взято и ещё идёт; выполнено или провалено -- выбор снимаем
    private static QuestBook.Entry Current()
    {
        string id = QuestTracker.Tracked;
        if (string.IsNullOrEmpty(id)) return null;
        QuestBook.Entry e = QuestBook.Find(id);
        if (e == null || e.start == null || !e.start()) return null;
        if (e.Status != QuestStatus.Active) { QuestTracker.Clear(); return null; }
        return e;
    }

    // ---------------------------------------------------------------- путь
    private void BuildPath()
    {
        ground.Clear();
        PathLength = 0f;
        if (!Target.HasValue || player == null) return;
        Vector3 from = player.position, to = Target.Value;
        buf.Clear();
        OnNavMesh = false;
        if (NavMesh.SamplePosition(from, out NavMeshHit a, 3f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(to, out NavMeshHit b, 6f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, nav) &&
            nav.status != NavMeshPathStatus.PathInvalid && nav.corners.Length >= 2)
        {
            OnNavMesh = true;
            buf.Add(from);
            for (int i = 1; i < nav.corners.Length; i++) buf.Add(nav.corners[i]);
            if (nav.status == NavMeshPathStatus.PathPartial) buf.Add(to);
        }
        else
        {
            buf.Add(from);
            buf.Add(to);
        }

        // по ломаной -- точки каждые step, с земли
        const float step = 0.5f;
        float walked = 0f, next = skipNear;
        for (int i = 1; i < buf.Count && walked < maxLength; i++)
        {
            Vector3 p0 = buf[i - 1], p1 = buf[i];
            float len = Vector3.Distance(p0, p1);
            while (next <= walked + len && next <= maxLength)
            {
                Vector3 p = Vector3.Lerp(p0, p1, (next - walked) / Mathf.Max(0.001f, len));
                ground.Add(Snap(p));
                next += step;
            }
            walked += len;
        }
        if (walked <= maxLength) ground.Add(Snap(buf[buf.Count - 1]));
        PathLength = Mathf.Min(walked, maxLength);
    }

    // на землю: ближайшее сверху вниз, кроме самого игрока и триггеров
    private Vector3 Snap(Vector3 p)
    {
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 2.5f, Vector3.down, hits, 8f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 at = p;
        for (int i = 0; i < n; i++)
        {
            if (player != null && hits[i].collider.transform.IsChildOf(player.root)) continue;
            if (hits[i].distance < best) { best = hits[i].distance; at = hits[i].point; }
        }
        return at;
    }

    // ---------------------------------------------------------------- рисование
    private void Draw()
    {
        float t = Time.time;
        float shimmer = 0.85f + 0.15f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 2.1f);
        Color c = new Color(tint.r * shimmer, tint.g * shimmer, tint.b * shimmer, tint.a);
        switch (Style)
        {
            case Look.Ribbon:
                SetLine(ribbon, ground, 0.05f);
                ribbonMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, c.a * 0.8f));   // плашмя на земле -- прозрачнее
                ribbonMat.SetTextureOffset("_BaseMap", new Vector2(-t * 0.9f, 0f));
                break;
            case Look.Garland:
                Garland(strandA, 0f, t);
                Garland(strandB, Mathf.PI, t);
                fluffMat.SetColor("_BaseColor", c);
                fluffMat.SetTextureOffset("_BaseMap", new Vector2(-t * 0.35f, 0f));
                break;
            default:
                SetLine(thread, ground, 0.32f);
                fluffMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, c.a * 0.45f));
                fluffMat.SetTextureOffset("_BaseMap", new Vector2(-t * 0.6f, 0f));
                pomMat.SetColor("_BaseColor", c);
                Pompoms(t);
                break;
        }
    }

    private void SetLine(LineRenderer lr, List<Vector3> pts, float lift)
    {
        lr.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i] + Vector3.up * lift);
    }

    // нить гирлянды: на высоте пояса, провисает между «крючками» через hook метров, скручена вокруг второй нити
    private void Garland(LineRenderer lr, float phase, float t)
    {
        const float dense = 0.12f, hook = 2.6f, height = 0.85f, sag = 0.22f, radius = 0.06f, twist = 0.55f;
        buf.Clear();
        float s = 0f;
        for (int i = 1; i < ground.Count; i++)
        {
            Vector3 a = ground[i - 1], b = ground[i];
            float len = Vector3.Distance(a, b);
            Vector3 dir = len > 0.001f ? (b - a) / len : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            for (float d = 0f; d < len; d += dense)
            {
                float u = s + d;
                Vector3 p = Vector3.Lerp(a, b, d / Mathf.Max(0.001f, len));
                float hang = -sag * Mathf.Sin(Mathf.PI * Mathf.Repeat(u / hook, 1f));
                float sway = 0.04f * Mathf.Sin(t * 1.7f + u * 0.8f);
                float ang = u / twist * Mathf.PI * 2f + phase + t * 2f;
                p += Vector3.up * (height + hang + sway) + (side * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang)) * radius;
                buf.Add(p);
            }
            s += len;
        }
        if (buf.Count < 2) { buf.Clear(); buf.Add(ground[0] + Vector3.up * height); buf.Add(ground[ground.Count - 1] + Vector3.up * height); }
        lr.positionCount = buf.Count;
        for (int i = 0; i < buf.Count; i++) lr.SetPosition(i, buf[i]);
    }

    // помпоны: каждые gap метров, плывут к цели, качаются и чуть пульсируют, всегда лицом к камере
    private void Pompoms(float t)
    {
        const float gap = 1.6f, speed = 1.8f, height = 0.32f;
        Camera cam = Camera.main;
        float offset = Mathf.Repeat(t * speed, gap);
        int used = 0;
        float total = 0f;
        var cum = new List<float>(ground.Count) { 0f };
        for (int i = 1; i < ground.Count; i++) { total += Vector3.Distance(ground[i - 1], ground[i]); cum.Add(total); }
        int seg = 1;
        for (float d = offset; d <= total && used < 48; d += gap)
        {
            while (seg < cum.Count - 1 && cum[seg] < d) seg++;
            float k = Mathf.InverseLerp(cum[seg - 1], cum[seg], d);
            Vector3 p = Vector3.Lerp(ground[seg - 1], ground[seg], k);
            if (used >= poms.Count) poms.Add(NewQuad("Pompom", pomMat));
            Transform q = poms[used++];
            q.gameObject.SetActive(true);
            float fade = Mathf.Clamp01(d / 1.2f) * Mathf.Clamp01((total - d) / 0.8f + 0.3f);
            float size = 0.5f * (0.9f + 0.1f * Mathf.Sin(t * 6f + d)) * Mathf.Max(0.2f, fade);
            q.position = p + Vector3.up * (height + 0.06f * Mathf.Sin(t * 3f + d * 1.3f));
            q.localScale = Vector3.one * size;
            if (cam != null) q.rotation = Quaternion.LookRotation(q.position - cam.transform.position) * Quaternion.Euler(0f, 0f, t * 40f + d * 30f);
        }
        for (int i = used; i < poms.Count; i++) poms[i].gameObject.SetActive(false);
    }

    private void SetActive(bool on)
    {
        if (ribbon != null) ribbon.enabled = on && Style == Look.Ribbon;
        if (strandA != null) strandA.enabled = strandB.enabled = on && Style == Look.Garland;
        if (thread != null) thread.enabled = on && Style == Look.Pompoms;
        if (!on || Style != Look.Pompoms)
            foreach (Transform q in poms) if (q.gameObject.activeSelf) q.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- сборка
    private void Rebuild()
    {
        built = Style;
        if (ribbonMat == null)
        {
            ribbonMat = Mat(Tinsel(256, 64, 800, 0.5f, 9), new Vector2(1f, 1f));
            fluffMat = Mat(Tinsel(256, 64, 1800, 1f, 21), Vector2.one);
            pomMat = Mat(Pompom(128, 33), Vector2.one);
        }
        if (ribbon == null)
        {
            ribbon = NewLine("Ribbon", ribbonMat, 0.5f, LineAlignment.TransformZ);
            ribbon.transform.rotation = Quaternion.Euler(90f, 0f, 0f);         // плашмя на земле
            ribbon.textureScale = new Vector2(0.9f, 1f);
            strandA = NewLine("GarlandA", fluffMat, 0.2f, LineAlignment.View);
            strandB = NewLine("GarlandB", fluffMat, 0.2f, LineAlignment.View);
            strandA.textureScale = strandB.textureScale = new Vector2(2.2f, 1f);
            thread = NewLine("Thread", fluffMat, 0.07f, LineAlignment.View);
            thread.textureScale = new Vector2(3f, 1f);
        }
    }

    private LineRenderer NewLine(string name, Material m, float width, LineAlignment align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = m;
        lr.useWorldSpace = true;
        lr.alignment = align;
        lr.textureMode = LineTextureMode.Tile;
        lr.widthMultiplier = width;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(1f, 0.92f), new GradientAlphaKey(0.6f, 1f) });
        lr.colorGradient = g;
        lr.enabled = false;
        return lr;
    }

    private Transform NewQuad(string name, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    private static Material Mat(Texture2D tex, Vector2 scale)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        var m = new Material(s) { name = "QuestTinsel" };
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetTextureScale("_BaseMap", scale);
        ItemUser.SetupTransparent(m);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);                  // ленту видно с обеих сторон
        return m;
    }

    // Мишура полосой: по u -- вдоль (повторяется), по v -- поперёк; от середины (нитка) в обе стороны торчат
    // блестящие ниточки разной длины и наклона; fluff -- насколько пышная (длиннее ниточки, гуще)
    public static Texture2D Tinsel(int w, int h, int strands, float fluff, int seed)
    {
        var px = new Color[w * h];
        var rnd = new System.Random(seed);
        float mid = (h - 1) * 0.5f;
        for (int i = 0; i < strands; i++)
        {
            float x0 = (float)rnd.NextDouble() * w;
            int sideSign = rnd.Next(2) == 0 ? -1 : 1;
            float len = mid * (0.35f + 0.65f * (float)rnd.NextDouble()) * Mathf.Lerp(0.75f, 1f, fluff);
            float tilt = ((float)rnd.NextDouble() - 0.5f) * 1.4f;
            Color c = Gold(rnd);
            for (float d = 0f; d < len; d += 0.5f)
            {
                int y = Mathf.RoundToInt(mid + sideSign * d);
                if (y < 0 || y >= h) break;
                int x = ((Mathf.RoundToInt(x0 + tilt * d) % w) + w) % w;
                float a = c.a * (1f - 0.55f * d / len);
                Blend(px, x + y * w, c, a);
            }
        }
        for (int x = 0; x < w; x++)                                         // нитка посередине
            for (int dy = -1; dy <= 1; dy++)
                Blend(px, x + Mathf.RoundToInt(mid + dy) * w, new Color(1f, 0.78f, 0.2f, 1f), dy == 0 ? 0.95f : 0.6f);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Tinsel", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // Помпон: ниточки мишуры лучами от центра
    public static Texture2D Pompom(int size, int seed)
    {
        var px = new Color[size * size];
        var rnd = new System.Random(seed);
        float c0 = (size - 1) * 0.5f;
        for (int i = 0; i < 700; i++)
        {
            float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float len = c0 * (0.55f + 0.45f * (float)rnd.NextDouble());
            float bend = ((float)rnd.NextDouble() - 0.5f) * 0.4f;
            Color c = Gold(rnd);
            for (float d = 0f; d < len; d += 0.5f)
            {
                float a2 = ang + bend * d / len;
                int x = Mathf.RoundToInt(c0 + Mathf.Cos(a2) * d), y = Mathf.RoundToInt(c0 + Mathf.Sin(a2) * d);
                if (x < 0 || y < 0 || x >= size || y >= size) break;
                Blend(px, x + y * size, c, c.a * (1f - 0.6f * d / len));
            }
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "TinselPompom", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // золото разных оттенков, иногда -- белый блик
    private static Color Gold(System.Random rnd)
    {
        double r = rnd.NextDouble();
        if (r < 0.08) return new Color(1f, 1f, 0.9f, 1f);
        float k = 0.65f + 0.45f * (float)rnd.NextDouble();
        return new Color(Mathf.Min(1f, 1f * k), Mathf.Min(1f, 0.8f * k), 0.12f * k + 0.05f, 0.9f);
    }

    private static void Blend(Color[] px, int i, Color c, float a)
    {
        Color was = px[i];
        float outA = a + was.a * (1f - a);
        if (outA <= 0f) return;
        px[i] = new Color((c.r * a + was.r * was.a * (1f - a)) / outA, (c.g * a + was.g * was.a * (1f - a)) / outA,
                          (c.b * a + was.b * was.a * (1f - a)) / outA, outA);
    }

    // ---------------------------------------------------------------- название задания сверху
    private void BuildLabel()
    {
        var go = new GameObject("QuestGuideHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var t = new GameObject("Tracked", typeof(RectTransform)).AddComponent<Text>();
        t.transform.SetParent(go.transform, false);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 26;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.UpperCenter;
        t.color = new Color(1f, 0.86f, 0.3f, 0.95f);
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.7f);
        sh.effectDistance = new Vector2(2f, -2f);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -18f);
        rt.sizeDelta = new Vector2(1200f, 40f);
        label = t;
        label.enabled = false;
    }
}
