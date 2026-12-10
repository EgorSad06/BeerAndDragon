using UnityEngine;
using UnityEngine.UI;

// Туман у края уровня: площадка -- прямоугольник area (X/Z), по краям -- невидимые стены.
//  - игрок подходит к краю ближе fadeDistance -- запоминается, откуда он начал подходить (entry), с двух сторон
//    экрана наползают клубы тумана (EdgeFog.png), экран мутнеет -- чем ближе к стене, тем сильнее;
//  - упёрся в стену (ближе touchDistance) -- туман за coverTime закрывает экран целиком;
//  - экран закрыт -- игрок переносится на teleportBack метров вглубь уровня от точки entry (по нормали к краю,
//    на землю), туман рассеивается за clearTime;
//  - отошёл от края сам -- туман уходит.
public class EdgeFog : MonoBehaviour
{
    public Rect area = new Rect(-50f, -50f, 100f, 100f);      // x/y прямоугольника -- мировые X/Z
    public float fadeDistance = 7f;
    public float touchDistance = 1.6f;
    public float teleportBack = 10f;
    public float coverTime = 1.1f;
    public float clearTime = 1.4f;
    [Range(0f, 1f)] public float approachCover = 0.7f;      // сколько тумана, пока игрок только подходит
    public Color fogColor = new Color(0.59f, 0.56f, 0.7f, 1f);
    public LayerMask groundMask = 1 << 6;

    public float Cover { get; private set; }                 // 0 -- чисто, 1 -- экран закрыт
    public bool Approaching { get; private set; }
    public Vector3 Entry { get; private set; }
    public Vector2 EntryInward { get; private set; }
    public int Teleports { get; private set; }

    private bool clearing;
    private Transform player;
    private Rigidbody body;
    private float nextLook;
    private RawImage left, right, veil;
    private Canvas overlay;

    // Расстояние от точки (X/Z) до ближайшего края прямоугольника и направление от этого края внутрь
    public static float DistanceToEdge(Rect r, Vector2 p, out Vector2 inward)
    {
        float dl = p.x - r.xMin, dr = r.xMax - p.x, db = p.y - r.yMin, dt = r.yMax - p.y;
        float d = dl; inward = Vector2.right;
        if (dr < d) { d = dr; inward = Vector2.left; }
        if (db < d) { d = db; inward = Vector2.up; }
        if (dt < d) { d = dt; inward = Vector2.down; }
        return d;
    }

    // Куда перенести: от точки, где игрок начал подходить к краю, ещё на back метров внутрь (и не за пределы площадки)
    public static Vector2 TeleportTarget(Rect r, Vector2 entry, Vector2 inward, float back)
    {
        Vector2 t = entry + inward * back;
        t.x = Mathf.Clamp(t.x, r.xMin + 1f, r.xMax - 1f);
        t.y = Mathf.Clamp(t.y, r.yMin + 1f, r.yMax - 1f);
        return t;
    }

    // Шаг: игрок в точке pos. Вернёт true, если пора переносить (target -- куда, по X/Z; высоту даст земля)
    public bool Tick(Vector3 pos, float dt, out Vector2 target)
    {
        target = default;
        var p = new Vector2(pos.x, pos.z);
        float d = DistanceToEdge(area, p, out Vector2 inward);
        if (clearing)
        {
            Cover = Mathf.MoveTowards(Cover, 0f, dt / Mathf.Max(0.01f, clearTime));
            if (Cover <= 0f) clearing = false;
            return false;
        }
        if (d < fadeDistance)
        {
            if (!Approaching)
            {
                Approaching = true;
                Entry = pos;
                EntryInward = inward;
            }
            float want = d <= touchDistance ? 1f
                : approachCover * Mathf.Clamp01(1f - (d - touchDistance) / Mathf.Max(0.01f, fadeDistance - touchDistance));
            float speed = want >= 1f ? 1f / Mathf.Max(0.01f, coverTime) : 1.5f;
            Cover = Mathf.MoveTowards(Cover, want, dt * speed);
            if (Cover >= 1f)
            {
                target = TeleportTarget(area, new Vector2(Entry.x, Entry.z), EntryInward, teleportBack);
                Approaching = false;
                clearing = true;
                Teleports++;
                return true;
            }
            return false;
        }
        Approaching = false;
        Cover = Mathf.MoveTowards(Cover, 0f, dt / Mathf.Max(0.01f, clearTime));
        return false;
    }

    void Update()
    {
        Transform p = FindPlayer();
        if (p == null) return;
        if (Tick(p.position, Time.deltaTime, out Vector2 t)) MovePlayer(p, t);
        Draw();
    }

    private void MovePlayer(Transform p, Vector2 t)
    {
        float y = p.position.y;
        if (Physics.Raycast(new Vector3(t.x, 60f, t.y), Vector3.down, out RaycastHit hit, 200f, groundMask, QueryTriggerInteraction.Ignore))
            y = hit.point.y + (p.position.y - GroundBelow(p.position));
        var pos = new Vector3(t.x, y, t.y);
        if (body != null)
        {
            body.position = pos;
            body.linearVelocity = Vector3.zero;
        }
        p.position = pos;
        Physics.SyncTransforms();
    }

    // Высота земли под игроком сейчас (чтобы перенести на ту же высоту над землёй)
    private float GroundBelow(Vector3 pos)
    {
        if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 20f, groundMask, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return pos.y - 0.86f;
    }

    private Transform FindPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        if (Time.unscaledTime < nextLook) return null;
        nextLook = Time.unscaledTime + 1f;
        PlayerHealth hp = FindFirstObjectByType<PlayerHealth>();
        player = hp != null ? hp.transform : null;
        body = hp != null ? hp.GetComponent<Rigidbody>() : null;
        return player;
    }

    // ---------------------------------------------------------------- картинка тумана на экране

    private void Draw()
    {
        if (veil == null || overlay == null)
        {
            if (Cover <= 0f) return;
            Build();
        }
        bool on = Cover > 0.001f;
        // своя ссылка на холст: Graphic.canvas у выключенного холста -- null (Unity ищет только включённые)
        overlay.enabled = on;
        if (!on) return;
        float c = Cover;
        float width = Mathf.Lerp(0f, 0.75f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c * 1.15f)));
        left.rectTransform.anchorMax = new Vector2(width, 1f);
        right.rectTransform.anchorMin = new Vector2(1f - width, 0f);
        float drift = Time.unscaledTime * 0.03f;
        left.uvRect = new Rect(0f, drift, 1f, 1f);
        right.uvRect = new Rect(1f, -drift * 0.8f, -1f, 1f);           // зеркально
        var a = new Color(1f, 1f, 1f, Mathf.Clamp01(c * 1.6f));
        left.color = a;
        right.color = a;
        Color v = fogColor;
        v.a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 0.35f) / 0.65f));  // под конец -- сплошная пелена
        veil.color = v;
    }

    private void Build()
    {
        var go = new GameObject("EdgeFog Overlay", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        overlay = canvas;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;                                   // под диалогами и переходами
        var tex = Resources.Load<Texture2D>("UI/Fog/EdgeFog");
        veil = Layer(go.transform, "Veil", null, Vector2.zero, Vector2.one);
        left = Layer(go.transform, "Left", tex, Vector2.zero, new Vector2(0f, 1f));
        right = Layer(go.transform, "Right", tex, new Vector2(1f, 0f), Vector2.one);
    }

    private static RawImage Layer(Transform parent, string name, Texture tex, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }
}
