using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Второй уровень: скейт-парк, мини-лесок и дорожки (места -- по скриншоту Scene, на котором автор обвёл зоны):
//  - скейт-парк -- между вокзалом и классом йоги (красный круг): бетонная площадка, две закруглённые рампы
//    (квотерпайпы, своя сетка) с металлическим краем для грайнда, фанбокс с горками, перила, бордюр, кикер,
//    неоновая вывеска «СКЕЙТ-ПАРК» и фонари; всё на слое Ground -- кататься на скейте, который подарил Арлекино;
//  - мини-лесок -- за рельсами, к востоку от вокзала (зелёный овал): деревья и кусты tree_pack вперемешку;
//  - дорожки с фонарями: от тропинки к дому вдоль перрона до его начала, оттуда -- через рельсы (переезд)
//    к колонке-зданию и через скейт-парк к классу йоги и Лимону.
// Пересобрать только это -- задача lvl2park / Level2Tool.ApplyParkOnly.
public static partial class Level2Tool
{
    public const string SkateRoot = "Skate Park", ForestRoot = "Mini Forest", PathsRoot = "Lvl2 Paths";
    public static readonly Vector3 SkateCenter = new Vector3(-27f, 0f, -34f);
    public static readonly Vector2 SkateSize = new Vector2(26f, 24f);             // X x Z
    public const float PipeRadius = 2.4f, PipeAngle = 80f, PipeDeck = 1.5f, PipeWidth = 12f;
    public static readonly Rect ForestRect = Rect.MinMaxRect(12f, -12f, 25f, 38f);  // X / Z
    public const float PathWidth = 2.4f, LampEvery = 10f;

    public static Rect SkateRect => new Rect(SkateCenter.x - SkateSize.x * 0.5f, SkateCenter.z - SkateSize.y * 0.5f, SkateSize.x, SkateSize.y);
    public static float PipeHeight => PipeRadius * (1f - Mathf.Cos(PipeAngle * Mathf.Deg2Rad));
    public static float PipeDepth => PipeRadius * Mathf.Sin(PipeAngle * Mathf.Deg2Rad) + PipeDeck;

    // Начало перрона: низ схода RampStart
    public static Vector2 RampStartFoot => new Vector2((PlatformX0 + PlatformX1) * 0.5f, PlatformZ0 - 3.5f);
    // Куб «Вход» в колонку стоит у её фасада (лицом к рельсам) -- дорожка подходит к нему
    public static Vector2 BoomboxDoor => new Vector2(BoomboxSpot.x - BoomboxSize.z * 0.5f - 2f, BoomboxSpot.z + 0.9f);

    // Дорожки (X/Z), каждая -- ломаная. Первая начинается на тропинке к дому, остальные -- на других дорожках
    public static Vector2[][] Paths
    {
        get
        {
            Vector2 hub = new Vector2(PlatformX0 - 3f, PlatformZ0 - 8f);              // у начала перрона, с запада
            Vector2 foot = RampStartFoot;
            Rect park = SkateRect;
            float east = float.MinValue;                                             // восточный край класса йоги
            for (int r = 0; r < YogaRows.Length; r++)
                for (int i = 0; i < YogaRows[r].Length; i++)
                    east = Mathf.Max(east, YogaSeatSpot(r, i, YogaRows[r].Length).x);
            Vector3 lemon = YogaLemonSpot;
            return new[]
            {
                // вдоль перрона: от тропинки к дому до начала перрона и к низу его схода
                new[] { new Vector2(PlatformX0 - 3f, PathZ), hub, new Vector2(foot.x, hub.y), foot },
                // к колонке: через рельсы (переезд) к её входу
                new[] { new Vector2(foot.x, hub.y), BoomboxDoor },
                // к скейт-парку: в его восточный край
                new[] { hub, new Vector2(park.xMax, SkateCenter.z + 4f) },
                // из западного края парка -- к классу йоги, вдоль него к Лимону
                new[] { new Vector2(park.xMin, SkateCenter.z - 6f), new Vector2(east + 4f, YogaCenter.z + 9f),
                        new Vector2(east + 4f, lemon.z - 1f), new Vector2(lemon.x + 4f, lemon.z - 1f) },
            };
        }
    }

    public static void ApplyParkOnly()
    {
        CorridorTool.EditSavedScene(LevelExitTool.Level2Path, s =>
        {
            Scene was = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(s);
            try
            {
                foreach (string name in new[] { SkateRoot, ForestRoot, PathsRoot })
                {
                    Transform old = FindRoot(s, name);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }
                tiles.Clear();
                BuildParkAndPaths();
                EditorSceneManager.MarkSceneDirty(s);
            }
            finally { if (was.IsValid() && was != s) SceneManager.SetActiveScene(was); }
        });
        Debug.Log("[BeerAndDragon] Второй уровень: скейт-парк, лесок и дорожки -- " + LevelExitTool.Level2Path);
    }

    static void BuildParkAndPaths()
    {
        BuildPaths(new GameObject(PathsRoot).transform);
        BuildSkatePark(new GameObject(SkateRoot).transform);
        BuildMiniForest(new GameObject(ForestRoot).transform);
    }

    // ---------------------------------------------------------------- дорожки

    static void BuildPaths(Transform root)
    {
        Material path = Sbs("Path", "dirt_path", new Color(0.6f, 0.56f, 0.56f), 0f, 2f);
        Material planks = Sbs("CrossingPlanks", "wood_planks", new Color(0.75f, 0.7f, 0.65f), 0.05f, 1.5f);
        var lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampPrefab);
        int n = 0, lamp = 0;
        foreach (Vector2[] line in Paths)
        {
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                PathSegment(root, "Path_" + n++, a, b, path);
                if (lampPrefab != null) LampsAlong(root, lampPrefab, a, b, ref lamp);
                if (CrossesTracks(a, b, out float z)) LevelCrossing(root, a, b, z, planks);
            }
        }
    }

    static GameObject PathSegment(Transform root, string name, Vector2 a, Vector2 b, Material m)
    {
        Vector2 d = b - a;
        float len = d.magnitude + PathWidth;                         // с нахлёстом на стыках
        Vector2 mid = (a + b) * 0.5f;
        var go = Block(root, name, new Vector3(mid.x, 0.02f, mid.y), new Vector3(PathWidth, 0.04f, len), m);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
        CorridorTool.MarkGround(go);
        return go;
    }

    static void LampsAlong(Transform root, GameObject prefab, Vector2 a, Vector2 b, ref int index)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 4f) return;
        Vector2 f = d / len, side = new Vector2(f.y, -f.x);
        for (float s = 3f; s < len - 2f; s += LampEvery, index++)
        {
            float sign = index % 2 == 0 ? 1f : -1f;
            Vector2 p = a + f * s + side * 1.8f * sign;
            if (Mathf.Abs(p.x - TrackX) < 3f || OnPath(p, PathWidth * 0.5f + 0.5f)) continue;   // не на рельсах и не на дорожке
            var lamp = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            lamp.name = "PathLamp";
            lamp.transform.localPosition = new Vector3(p.x, 0f, p.y);
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(-side.x * sign, 0f, -side.y * sign));   // к дорожке
        }
    }

    // Лежит ли точка на какой-нибудь дорожке (ближе margin к её оси)
    public static bool OnPath(Vector2 p, float margin)
    {
        foreach (Vector2[] line in Paths)
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], ab = line[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                if (Vector2.Distance(p, a + ab * t) < margin) return true;
            }
        return false;
    }

    // Пересекает ли отрезок рельсы (X = TrackX); z -- где
    public static bool CrossesTracks(Vector2 a, Vector2 b, out float z)
    {
        z = 0f;
        if ((a.x - TrackX) * (b.x - TrackX) > 0f || Mathf.Approximately(a.x, b.x)) return false;
        z = Mathf.Lerp(a.y, b.y, (TrackX - a.x) / (b.x - a.x));
        return true;
    }

    // Переезд: дощатый настил вровень с рельсами и пологие сходы к нему с обеих сторон
    static void LevelCrossing(Transform root, Vector2 a, Vector2 b, float z, Material planks)
    {
        const float top = 0.36f, deck = 4.2f, slope = 1.6f;
        Vector3 dir = new Vector3(b.x - a.x, 0f, b.y - a.y).normalized;
        Vector3 c = new Vector3(TrackX, 0f, z);
        var t = Group(root, "LevelCrossing", c);
        t.localRotation = Quaternion.LookRotation(dir);
        var d = Block(t, "Deck", new Vector3(0f, top - 0.05f, 0f), new Vector3(PathWidth + 0.6f, 0.1f, deck), planks);
        CorridorTool.MarkGround(d);
        foreach (float s in new[] { -1f, 1f })
        {
            float angle = Mathf.Atan2(top, slope) * Mathf.Rad2Deg;
            var r = Block(t, "Slope", new Vector3(0f, top * 0.5f - 0.05f, s * (deck * 0.5f + slope * 0.5f)),
                new Vector3(PathWidth + 0.6f, 0.1f, Mathf.Sqrt(slope * slope + top * top)), planks);
            r.transform.localRotation = Quaternion.Euler(s * angle, 0f, 0f);
            CorridorTool.MarkGround(r);
        }
    }

    // ---------------------------------------------------------------- скейт-парк

    static void BuildSkatePark(Transform root)
    {
        root.localPosition = SkateCenter;
        Material pad = Sbs("SkatePad", "concrete", new Color(0.82f, 0.82f, 0.86f), 0.1f, 2.5f);
        Material pipe = Sbs("SkatePipe", "concrete", new Color(0.9f, 0.88f, 0.92f), 0.15f, 2.5f);
        Material wood = Sbs("SkateWood", "wood_planks", new Color(0.85f, 0.7f, 0.55f), 0.1f, 1.5f);
        Material metal = Sbs("SkateMetal", "metal_grey", new Color(0.9f, 0.9f, 0.95f), 0.7f, 1f);
        Material neon = NeonMaterial();
        float hx = SkateSize.x * 0.5f, hz = SkateSize.y * 0.5f;

        CorridorTool.MarkGround(Block(root, "Pad", new Vector3(0f, 0.025f, 0f), new Vector3(SkateSize.x, 0.05f, SkateSize.y), pad));

        // две рампы друг напротив друга (на север и на юг), между ними -- фанбокс, перила и бордюр
        QuarterPipe(root, "QuarterPipe_N", new Vector3(0f, 0.05f, hz - PipeDepth), Vector3.forward, pipe, metal);
        QuarterPipe(root, "QuarterPipe_S", new Vector3(0f, 0.05f, -hz + PipeDepth), Vector3.back, pipe, metal);

        // фанбокс с горками с двух сторон, края -- для грайнда
        const float boxW = 3f, boxH = 0.7f, boxL = 5f;
        Vector3 box = new Vector3(6f, 0.05f, 0f);
        GameObject fun = Block(root, "Funbox", box + Vector3.up * boxH * 0.5f, new Vector3(boxW, boxH, boxL), pad);
        AddGrind(fun, new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f));
        AddGrind(fun, new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, 0.5f));
        SkateRamp(root, "FunboxRampIn", box - Vector3.forward * (boxL * 0.5f + 2.2f), Vector3.forward, 2.2f, boxH, boxW, wood);
        SkateRamp(root, "FunboxRampOut", box + Vector3.forward * (boxL * 0.5f + 2.2f), Vector3.back, 2.2f, boxH, boxW, wood);

        GrindBar(root, new Vector3(-5f, 0.05f, -4f), new Vector3(-5f, 0.05f, 4f), 0.55f, metal);
        GameObject ledge = Block(root, "Ledge", new Vector3(-9.5f, 0.05f + 0.22f, 0f), new Vector3(0.8f, 0.45f, 9f), pad);
        AddGrind(ledge, new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f));
        SkateRamp(root, "Kicker", new Vector3(hx - 3.5f, 0.05f, -7f), Vector3.left, 2.5f, 0.8f, 2.5f, wood);

        // вывеска над северной рампой и свет
        Transform sign = Group(root, "Sign", new Vector3(0f, PipeHeight + 2.3f, hz - 0.3f));
        Material board = Mat("SkateSignBoard", new Color(0.06f, 0.04f, 0.09f), 0.2f);
        Block(sign, "Board", new Vector3(0f, 0f, 0.12f), new Vector3(8.8f, 1.7f, 0.12f), board, false);
        Label(sign, "Text", "СКЕЙТ-ПАРК", new Vector3(0f, 0f, -0.02f), 0.15f, new Color(1f, 0.6f, 0.9f));
        Label(sign, "TextBack", "СКЕЙТ-ПАРК", new Vector3(0f, 0f, 0.26f), 0.15f, new Color(1f, 0.6f, 0.9f)).transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (float y in new[] { -0.85f, 0.85f })
            Block(sign, "Tube", new Vector3(0f, y, 0.02f), new Vector3(8.9f, 0.07f, 0.07f), neon, false);
        foreach (float x in new[] { -4.45f, 4.45f })
            Block(sign, "Tube", new Vector3(x, 0f, 0.02f), new Vector3(0.07f, 1.77f, 0.07f), neon, false);
        foreach (float x in new[] { -3.6f, 3.6f })
            Cyl(root, "SignPost", new Vector3(x, (PipeHeight + 2.3f) * 0.5f, hz - 0.25f), new Vector3(0.12f, (PipeHeight + 2.3f) * 0.5f, 0.12f), metal, false);
        var glow = new GameObject("SignGlow").AddComponent<Light>();
        glow.transform.SetParent(root, false);
        glow.transform.localPosition = new Vector3(0f, PipeHeight + 1.6f, hz - 2.5f);
        glow.type = LightType.Point; glow.color = new Color(1f, 0.35f, 0.8f); glow.range = 14f; glow.intensity = 3f;

        var lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampPrefab);
        if (lampPrefab != null)
            foreach (Vector2 c in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, root);
                lamp.name = "ParkLamp";
                lamp.transform.localPosition = new Vector3(c.x * (hx + 1f), 0f, c.y * (hz - PipeDepth - 1f));
                lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(-c.x, 0f, 0f));
            }

        foreach (Transform t in root.GetComponentsInChildren<Transform>())
            if (t.GetComponent<Collider>() != null) CorridorTool.MarkGround(t.gameObject);
    }

    static Material NeonMaterial()
    {
        Material m = Mat("SkateNeon", new Color(1f, 0.35f, 0.8f), 0.5f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.8f) * 3f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Квотерпайп: подножие -- at, поднимается в сторону dir; металлический край сверху -- для грайнда
    static void QuarterPipe(Transform root, string name, Vector3 at, Vector3 dir, Material surface, Material metal)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        go.transform.SetParent(root, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.LookRotation(dir);
        float tile = tiles.TryGetValue(surface, out float tl) ? tl : 2.5f;
        Mesh mesh = QuarterPipeMesh(PipeRadius, PipeAngle, PipeDeck, PipeWidth, 14, tile);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshCollider>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = surface;
        float edge = PipeRadius * Mathf.Sin(PipeAngle * Mathf.Deg2Rad);
        var coping = Cyl(go.transform, "Coping", new Vector3(0f, PipeHeight, edge), new Vector3(0.1f, PipeWidth * 0.5f, 0.1f), metal, true);
        coping.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        AddGrind(coping, new Vector3(0f, -1f, 0f), new Vector3(0f, 1f, 0f));
    }

    // Сетка квотерпайпа: дуга радиуса radius от земли до angle градусов, сверху площадка deck, сзади стенка.
    // Ширина -- по X, поднимается по +Z; UV -- в метрах / tile
    public static Mesh QuarterPipeMesh(float radius, float angle, float deck, float width, int segments, float tile)
    {
        var prof = new List<Vector2>();                     // (z, y)
        for (int i = 0; i <= segments; i++)
        {
            float a = angle * Mathf.Deg2Rad * i / segments;
            prof.Add(new Vector2(radius * Mathf.Sin(a), radius * (1f - Mathf.Cos(a))));
        }
        Vector2 top = prof[prof.Count - 1];
        float back = top.x + deck, h = top.y;
        prof.Add(new Vector2(back, h));
        float hw = width * 0.5f;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();

        // катальная поверхность (дуга и площадка): нормали -- вверх и к катающемуся
        float arc = 0f;
        for (int i = 0; i < prof.Count; i++)
        {
            if (i > 0) arc += Vector2.Distance(prof[i - 1], prof[i]);
            v.Add(new Vector3(-hw, prof[i].y, prof[i].x)); uv.Add(new Vector2(-hw / tile, arc / tile));
            v.Add(new Vector3(hw, prof[i].y, prof[i].x)); uv.Add(new Vector2(hw / tile, arc / tile));
        }
        for (int i = 0; i + 1 < prof.Count; i++)
        {
            int a = i * 2;
            Quad(v, tri, a, a + 1, a + 3, a + 2, new Vector3(0f, 1f, -1f));
        }
        // боковины: веер из нижнего заднего угла
        foreach (float sx in new[] { -1f, 1f })
        {
            int corner = v.Count;
            v.Add(new Vector3(sx * hw, 0f, back)); uv.Add(new Vector2(back / tile, 0f));
            int first = v.Count;
            foreach (Vector2 p in prof) { v.Add(new Vector3(sx * hw, p.y, p.x)); uv.Add(new Vector2(p.x / tile, p.y / tile)); }
            for (int i = 0; i + 1 < prof.Count; i++)
                Tri(v, tri, corner, first + i, first + i + 1, new Vector3(sx, 0f, 0f));
        }
        // задняя стенка
        int b0 = v.Count;
        v.Add(new Vector3(-hw, 0f, back)); v.Add(new Vector3(hw, 0f, back)); v.Add(new Vector3(hw, h, back)); v.Add(new Vector3(-hw, h, back));
        uv.Add(new Vector2(-hw / tile, 0f)); uv.Add(new Vector2(hw / tile, 0f)); uv.Add(new Vector2(hw / tile, h / tile)); uv.Add(new Vector2(-hw / tile, h / tile));
        Quad(v, tri, b0, b0 + 1, b0 + 2, b0 + 3, Vector3.forward);

        var mesh = new Mesh { name = "QuarterPipe" };
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Треугольник лицом к want (порядок вершин -- по часовой, если смотреть с лица)
    static void Tri(List<Vector3> v, List<int> tri, int a, int b, int c, Vector3 want)
    {
        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), want) < 0f) { int t = b; b = c; c = t; }
        tri.Add(a); tri.Add(b); tri.Add(c);
    }

    static void Quad(List<Vector3> v, List<int> tri, int a, int b, int c, int d, Vector3 want)
    {
        Tri(v, tri, a, b, c, want);
        Tri(v, tri, a, c, d, want);
    }

    // Наклонная доска (кикер, горка к фанбоксу): нижний край -- at, поднимается на height вдоль dir
    static void SkateRamp(Transform root, string name, Vector3 at, Vector3 dir, float length, float height, float width, Material m)
    {
        const float thick = 0.2f;
        float angle = Mathf.Atan2(height, length) * Mathf.Rad2Deg;
        float hyp = Mathf.Sqrt(length * length + height * height);
        Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(-angle, 0f, 0f);
        Vector3 topCenter = at + dir * (length * 0.5f) + Vector3.up * (height * 0.5f);
        var slab = Block(root, name, topCenter - rot * Vector3.up * (thick * 0.5f), new Vector3(width, thick, hyp), m);
        slab.transform.localRotation = rot;
        var support = Block(root, name + "_Support", at + dir * (length - 0.15f) + Vector3.up * (height * 0.5f - 0.05f),
            new Vector3(width, height - 0.1f, 0.3f), m);
        support.transform.localRotation = Quaternion.LookRotation(dir);
    }

    static void GrindBar(Transform root, Vector3 a, Vector3 b, float height, Material metal)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        var rail = Group(root, "GrindRail", (a + b) * 0.5f);
        rail.localRotation = Quaternion.LookRotation(d);
        GameObject bar = Block(rail, "Bar", Vector3.up * height, new Vector3(0.08f, 0.08f, len), metal);
        AddGrind(bar, new Vector3(0f, 0.5f, -0.5f), new Vector3(0f, 0.5f, 0.5f));
        int posts = Mathf.Max(2, Mathf.CeilToInt(len / 4f) + 1);
        for (int i = 0; i < posts; i++)
        {
            float z = ((float)i / (posts - 1) - 0.5f) * (len - 0.3f);
            Block(rail, "Post", new Vector3(0f, height * 0.5f, z), new Vector3(0.06f, height, 0.06f), metal, false);
        }
    }

    static void AddGrind(GameObject go, Vector3 localStart, Vector3 localEnd)
    {
        GrindRail g = go.AddComponent<GrindRail>();
        g.localStart = localStart;
        g.localEnd = localEnd;
    }

    // ---------------------------------------------------------------- мини-лесок

    public const string TreePrefabDir = "Assets/Game/Prefabs/Trees/";

    // Места деревьев (x, z, 0 -- дерево / 1 -- куст): случайно, но всегда одинаково, не ближе spacing друг к другу
    public static List<Vector3> ForestSpots(int seed = 7)
    {
        var rng = new System.Random(seed);
        var spots = new List<Vector3>();
        Rect r = ForestRect;
        for (int tries = 0; tries < 4000 && spots.Count < 70; tries++)
        {
            float x = r.xMin + 0.8f + (float)rng.NextDouble() * (r.width - 1.6f);
            float z = r.yMin + 0.8f + (float)rng.NextDouble() * (r.height - 1.6f);
            bool bush = spots.Count % 3 == 2;                 // каждое третье -- куст
            bool free = true;
            foreach (Vector3 s in spots)
                if (Vector2.Distance(new Vector2(s.x, s.y), new Vector2(x, z)) < (bush || s.z > 0.5f ? 1.6f : 3.2f)) { free = false; break; }
            if (free) spots.Add(new Vector3(x, z, bush ? 1f : 0f));
        }
        return spots;
    }

    static void BuildMiniForest(Transform root)
    {
        var trees = new List<GameObject>();
        var bushes = new List<GameObject>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { TreePrefabDir.TrimEnd('/') }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            (System.IO.Path.GetFileName(p).StartsWith("bush") ? bushes : trees).Add(go);
        }
        if (trees.Count == 0)
        {
            Debug.LogWarning("[BeerAndDragon] Lvl2: нет префабов деревьев в " + TreePrefabDir + " -- сначала Tools > BeerAndDragon > Add Tree Brush.");
            return;
        }
        trees.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        bushes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var rng = new System.Random(11);
        foreach (Vector3 s in ForestSpots())
        {
            bool bush = s.z > 0.5f && bushes.Count > 0;
            List<GameObject> pool = bush ? bushes : trees;
            var t = (GameObject)PrefabUtility.InstantiatePrefab(pool[rng.Next(pool.Count)], root);
            t.transform.localPosition = new Vector3(s.x, 0f, s.y);
            t.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            t.transform.localScale = Vector3.one * (bush ? 1f : 0.8f + (float)rng.NextDouble() * 0.4f);
        }
    }
}
