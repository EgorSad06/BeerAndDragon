using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Рамка оружия слева сверху (лягушки, Resources/UI/Hud/weapon_frame -- режет tools/sprites/hud_wheel.py; у уровня
// со своей рамкой -- LevelUiTheme.weaponFrame, например черепа на Lvl3): в окне
// рамки -- 3D-модель оружия в руках (меч, двустволка), медленно покачивается. Оружие стоит на «карусели»: колесо
// мыши сменило оружие -- карусель плавно поворачивается, старое уезжает вбок, новое выезжает. Подписи нет.
// Рамка -- с тонкой полосой: hud_wheel.py собирает её заново из чистых кусков полосы и ставит лягушек сверху.
// Модели -- копии мешей оружия игрока (без скриптов) далеко под уровнем на слое Portrait, своя камера рисует их
// в RenderTexture (как портрет рыцаря). На скейте оружие убрано -- окно темнеет. Строит GameHUD.
public class WeaponFrame : MonoBehaviour
{
    public const string FrameSprite = "UI/Hud/weapon_frame";
    // окно рамки в пикселях картинки 430x425 (от левого верхнего угла) -- печатает hud_wheel.py
    public static readonly RectInt WindowPx = new RectInt(43, 93, 344, 267);
    public const float Scale = 0.72f;
    public const float CarouselRadius = 1.1f, CamDistance = 2.9f, ModelSize = 1.3f;

    public Inventory inventory;
    public WeaponSwitcher weapons;

    public RectTransform Root { get; private set; }
    public RawImage View { get; private set; }
    public float Angle => angle;
    public float TargetAngle => targetAngle;
    public IReadOnlyList<string> Shown => names;

    private Transform rig, carousel;
    private Camera cam;
    private RenderTexture rt;
    private readonly List<string> names = new List<string>();
    private readonly List<Transform> models = new List<Transform>();
    private readonly List<Object> owned = new List<Object>();
    private float angle, targetAngle, angleVel;
    private string current;
    private int layer;
    private RectInt window = WindowPx;

    public static WeaponFrame Create(RectTransform canvas, Inventory inventory, WeaponSwitcher weapons, Font font, LevelUiTheme theme = null)
    {
        Texture2D tex = Resources.Load<Texture2D>(FrameSprite);
        RectInt window = WindowPx;
        float scale = Scale;
        Sprite own = theme != null ? theme.Load(theme.weaponFrame) : null;
        if (own != null)
        {
            tex = own.texture;
            window = theme.weaponFrameWindowPx;
            scale = theme.weaponFrameScale;
        }
        Vector2 size = tex != null ? new Vector2(tex.width, tex.height) * scale : new Vector2(368f, 334f);

        var go = new GameObject("WeaponFrame", typeof(RectTransform));
        var root = (RectTransform)go.transform;
        root.SetParent(canvas, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = new Vector2(18f, -14f);
        root.sizeDelta = size;

        var f = go.AddComponent<WeaponFrame>();
        f.Root = root;
        f.inventory = inventory;
        f.weapons = weapons;
        f.window = window;

        // окно: картинка с камеры (под рамкой, с небольшим заходом под край)
        var view = new GameObject("View", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        view.transform.SetParent(root, false);
        view.raycastTarget = false;
        RectTransform vr = view.rectTransform;
        vr.anchorMin = vr.anchorMax = vr.pivot = new Vector2(0f, 1f);
        vr.anchoredPosition = new Vector2(window.x - 4f, -(window.y - 4f)) * scale;
        vr.sizeDelta = new Vector2(window.width + 8f, window.height + 8f) * scale;
        f.View = view;

        var frame = new GameObject("Frame", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        frame.transform.SetParent(root, false);
        frame.texture = tex;
        frame.raycastTarget = false;
        frame.rectTransform.anchorMin = Vector2.zero; frame.rectTransform.anchorMax = Vector2.one;
        frame.rectTransform.offsetMin = frame.rectTransform.offsetMax = Vector2.zero;

        f.BuildStage();
        if (inventory != null) inventory.Changed += f.Rebuild;
        f.Rebuild();
        return f;
    }

    void OnDestroy()
    {
        if (inventory != null) inventory.Changed -= Rebuild;
        if (rig != null) Destroy(rig.gameObject);
        foreach (Object o in owned) if (o != null) Destroy(o);
    }

    // ---------------- сцена для камеры ----------------

    private void BuildStage()
    {
        layer = LayerMask.NameToLayer(PlayerPortrait.LayerName);
        if (layer < 0) layer = 0;
        int mask = 1 << layer;
        if (layer != 0)
        {
            // остальным камерам и свету слой не нужен; камеру и свет портрета (видят только этот слой) не трогаем
            foreach (Camera other in Camera.allCameras) if (other.cullingMask != mask) other.cullingMask &= ~mask;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.cullingMask != mask) l.cullingMask &= ~mask;
        }

        rig = new GameObject("WeaponFrameRig").transform;
        rig.position = new Vector3(0f, -2000f, 0f);

        int rtH = Mathf.RoundToInt(320f * (window.height + 8f) / Mathf.Max(1f, window.width + 8f));   // по форме окна
        rt = new RenderTexture(320, rtH, 16) { filterMode = FilterMode.Point, name = "WeaponFrameRT" };
        owned.Add(rt);
        cam = new GameObject("WeaponFrameCamera").AddComponent<Camera>();
        cam.transform.SetParent(rig, false);
        cam.transform.localPosition = new Vector3(0f, 0f, -CamDistance);
        cam.cullingMask = mask;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.14f, 0.08f, 0.2f);
        cam.fieldOfView = 24f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = CamDistance + CarouselRadius * 1.6f;
        cam.targetTexture = rt;
        View.texture = rt;

        // задник между передним оружием и задним: дымка PS1 (RetroColor) пустой фон красит как небо
        GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(back.GetComponent<Collider>());
        back.name = "Backdrop";
        back.layer = layer;
        back.transform.SetParent(rig, false);
        back.transform.localPosition = new Vector3(0f, 0f, CarouselRadius * 0.55f);
        back.transform.localScale = new Vector3(4f, 3f, 1f);
        Material bm = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        bm.SetColor("_BaseColor", new Color(0.16f, 0.09f, 0.22f));
        owned.Add(bm);
        var br = back.GetComponent<Renderer>();
        br.sharedMaterial = bm;
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // свой свет -- точечный, до портрета (в 1000 м) не достаёт
        AddLight("Key", new Vector3(-1.2f, 1.3f, -2.2f), new Color(1f, 0.9f, 0.75f), 10f);
        AddLight("Rim", new Vector3(1.6f, 0.4f, 0.4f), new Color(0.55f, 0.6f, 1f), 4f);
        AddLight("Fill", new Vector3(0.6f, -1f, -2f), new Color(0.9f, 0.7f, 1f), 4f);

        carousel = new GameObject("Carousel").transform;
        carousel.SetParent(rig, false);
        carousel.localPosition = new Vector3(0f, 0f, CarouselRadius);   // переднее место -- в нуле рига
    }

    private void AddLight(string name, Vector3 pos, Color color, float intensity)
    {
        Light l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(rig, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.range = 6f;
        l.color = color;
        l.intensity = intensity;
        l.cullingMask = 1 << layer;
        l.shadows = LightShadows.None;
    }

    // Список оружия поменялся (подобрали новое) -- пересобрать модели на карусели
    public void Rebuild()
    {
        if (inventory == null || weapons == null || carousel == null) return;
        List<ItemDefinition> defs = inventory.Weapons();
        var want = new List<string>();
        foreach (ItemDefinition d in defs) if (weapons.transform.Find(d.weaponObjectName) != null) want.Add(d.weaponObjectName);
        if (want.Count == names.Count && want.TrueForAll(names.Contains)) return;

        foreach (Transform m in models) if (m != null) Destroy(m.gameObject);
        models.Clear(); names.Clear();
        foreach (ItemDefinition d in defs)
        {
            Transform src = weapons.transform.Find(d.weaponObjectName);
            if (src == null) continue;
            names.Add(d.weaponObjectName);
            models.Add(BuildModel(src));
        }
        for (int i = 0; i < models.Count; i++)
        {
            float a = Slot(i);
            Transform holder = models[i];
            holder.SetParent(carousel, false);
            holder.localPosition = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, -Mathf.Cos(a * Mathf.Deg2Rad)) * CarouselRadius;
            holder.localRotation = Quaternion.Euler(0f, -a, 0f);   // на переднем месте -- лицом к камере
        }
        current = null;          // встать на текущее без анимации
        Update();
        angle = targetAngle;
        angleVel = 0f;
    }

    private float Slot(int i) => models.Count > 0 ? i * 360f / Mathf.Max(1, names.Count) : 0f;

    // Копия мешей оружия: в центре, самая длинная сторона -- вдоль экрана, по диагонали, размер ModelSize
    private Transform BuildModel(Transform src)
    {
        var holder = new GameObject("Weapon_" + src.name).transform;
        holder.gameObject.layer = layer;
        var tilt = new GameObject("Tilt").transform;
        tilt.SetParent(holder, false);
        tilt.gameObject.layer = layer;
        var model = new GameObject("Model").transform;
        model.SetParent(tilt, false);
        model.gameObject.layer = layer;

        Matrix4x4 toRoot = src.worldToLocalMatrix;
        Bounds b = default; bool any = false;
        foreach (Renderer r in src.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
            else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
            {
                mesh = new Mesh { name = smr.sharedMesh.name + "_Frame" };
                smr.BakeMesh(mesh);
                owned.Add(mesh);
            }
            if (mesh == null || !r.enabled) continue;
            Matrix4x4 m = toRoot * r.transform.localToWorldMatrix;
            var part = new GameObject(r.name).transform;
            part.SetParent(model, false);
            part.gameObject.layer = layer;
            part.localPosition = m.GetColumn(3);
            part.localRotation = m.rotation;
            part.localScale = m.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var pr = part.gameObject.AddComponent<MeshRenderer>();
            pr.sharedMaterials = r.sharedMaterials;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            Bounds mb = mesh.bounds;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        if (!any) return holder;

        // длинная ось -- вправо, потом наклон по диагонали
        Vector3 s = b.size;
        Vector3 axis = s.x >= s.y && s.x >= s.z ? Vector3.right : s.y >= s.z ? Vector3.up : Vector3.forward;
        float k = ModelSize / Mathf.Max(0.0001f, Mathf.Max(s.x, s.y, s.z));
        Quaternion lay = Quaternion.FromToRotation(axis, Vector3.right);
        model.localRotation = lay;
        model.localScale = Vector3.one * k;
        model.localPosition = -(lay * (b.center * k));
        tilt.localRotation = Quaternion.Euler(0f, 0f, 28f);
        return holder;
    }

    // ---------------- каждый кадр ----------------

    void Update()
    {
        if (carousel == null) return;
        string now = weapons != null ? weapons.CurrentName : null;
        if (now != current)
        {
            current = now;
            int i = names.IndexOf(now);
            if (i >= 0)
            {
                // ближайший поворот до нужного места (без лишнего круга)
                float want = Slot(i);
                targetAngle = angle + Mathf.DeltaAngle(angle, want);
            }
        }
        angle = Mathf.SmoothDamp(angle, targetAngle, ref angleVel, 0.22f, Mathf.Infinity, Time.unscaledDeltaTime);
        carousel.localRotation = Quaternion.Euler(0f, angle, 0f);

        float t = Time.unscaledTime;
        for (int i = 0; i < models.Count; i++)
        {
            Transform tilt = models[i].childCount > 0 ? models[i].GetChild(0) : null;
            if (tilt == null) continue;
            tilt.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f + i) * 8f, Mathf.Sin(t * 0.6f + i) * 22f, 28f + Mathf.Sin(t * 0.7f) * 3f);
            tilt.localPosition = new Vector3(0f, Mathf.Sin(t * 1.3f + i) * 0.03f, 0f);
        }
        bool armed = now != null && names.Contains(now);
        View.color = Color.Lerp(View.color, armed ? Color.white : new Color(0.4f, 0.4f, 0.45f), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f));
    }
}
