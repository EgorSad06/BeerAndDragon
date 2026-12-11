using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Музыкальный центр изнутри -- ретро-офис 70-х (оранжевое, коричневое, жёлтое, дерево), в который только что пришёл
// хаос: под потолком диски-лампы (часть мигает, часть умерла, одна-две упали), у стен столы с ЭЛТ-терминалами,
// кресла, шкафы, шкафчики, цветы в кадках, стеклянные окна (целые, треснувшие, выбитые -- осколки на полу),
// таблички со стрелками, по полу разлетелись бумаги. Мебель стоит только у стен -- середина коридора свободна.
//  - стрелки на полу ведут от входа к двери;
//  - от двери к кнопке тянется провод (по полу вдоль стены, вверх -- к табло двери и к кнопке);
//  - за дверью -- арена Свинтуса (BoomboxBossArena.cs).
// Раскладка детерминирована (OfficeSeed): пересборка даёт тот же офис.
public static partial class BoomboxLevelTool
{
    public const int OfficeSeed = 1977;
    public const string TexDir = Dir + "Textures/";       // tools/sprites/office_textures.py
    public const float WireOffset = 1.55f;                // провод -- в стольких метрах от оси коридора (у стены)

    static readonly string[] SignTexts =
    {
        "БАР →", "← ЛИФТ", "ЛУНА →", "← ТЕРМЫ", "ОТДЕЛ ЦЕНЗУРЫ →", "НЕ ШУМЕТЬ", "ТИШИНА В ЭФИРЕ",
        "← БУХГАЛТЕРИЯ", "СДАЙТЕ ТЕЛЕФОНЫ", "ЭФИР ●", "← ПРОСЛУШКА", "КАДРЫ →",
    };

    // ---------------------------------------------------------------- пути и провод

    // Путь по клеткам from -> to (включая обе)
    public static List<Vector2Int> PathCells(Vector2Int from, Vector2Int to)
    {
        Dictionary<Vector2Int, int> d = Distances(to);
        var path = new List<Vector2Int>();
        if (!d.ContainsKey(from)) return path;
        Vector2Int c = from;
        path.Add(c);
        while (c != to)
        {
            foreach (Vector2Int s in Steps)
            {
                Vector2Int n = c + s;
                if (d.TryGetValue(n, out int dn) && dn == d[c] - 1) { c = n; break; }
            }
            path.Add(c);
        }
        return path;
    }

    static Vector3 RightOf(Vector2Int a, Vector2Int b)
    {
        Vector3 d = Dir3(b - a);
        return Vector3.Cross(Vector3.up, d);
    }

    // Ломаная провода по полу: от двери к кнопке, сдвинута вправо от хода на WireOffset, на поворотах -- углом
    public static List<Vector3> WirePoints()
    {
        List<Vector2Int> p = PathCells(Exit, ButtonCell);
        var pts = new List<Vector3>();
        for (int k = 0; k < p.Count; k++)
        {
            Vector3 n;
            if (k == 0) n = RightOf(p[0], p[1]);
            else if (k == p.Count - 1) n = RightOf(p[k - 1], p[k]);
            else
            {
                Vector3 a = RightOf(p[k - 1], p[k]), b = RightOf(p[k], p[k + 1]);
                n = Vector3.Dot(a, b) > 0.5f ? a : a + b;
            }
            pts.Add(Center(p[k]) + n * WireOffset);
        }
        return pts;
    }

    // Стороны клеток, вдоль которых идёт провод (там мебель не ставим)
    static Dictionary<Vector2Int, HashSet<Vector2Int>> WireSides()
    {
        var map = new Dictionary<Vector2Int, HashSet<Vector2Int>>();
        List<Vector2Int> p = PathCells(Exit, ButtonCell);
        for (int k = 0; k + 1 < p.Count; k++)
        {
            Vector3 r = RightOf(p[k], p[k + 1]);
            var side = new Vector2Int(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.z));
            foreach (Vector2Int c in new[] { p[k], p[k + 1] })
            {
                if (!map.TryGetValue(c, out var set)) map[c] = set = new HashSet<Vector2Int>();
                set.Add(side);
            }
        }
        return map;
    }

    // Клетки со стрелками: развилки и повороты на пути вход -> дверь (и каждая 6-я клетка), стрелка -- к следующей
    public static List<(Vector2Int cell, Vector2Int dir)> ArrowCells()
    {
        List<Vector2Int> p = PathCells(Entrance, Exit);
        var list = new List<(Vector2Int, Vector2Int)>();
        for (int k = 1; k + 1 < p.Count; k++)
        {
            Vector2Int dirIn = p[k] - p[k - 1], dirOut = p[k + 1] - p[k];
            bool fork = OpenNeighbours(p[k]) >= 3, turn = dirIn != dirOut;
            if (fork || turn || k % 6 == 0) list.Add((p[k], dirOut));
        }
        return list;
    }

    // ---------------------------------------------------------------- материалы

    static Material Tex(string name, string file, Color tint, float smooth)
    {
        Texture2D t = SurfaceTextures.Load(TexDir + file);
        return SurfaceTextures.Lit(Dir + name + ".mat", t, tint, smooth);
    }

    static Material Glow(string name, Color c, float power) => Mat(name, c, 0.2f, c * power);

    static Material Glass(string name, Texture2D crack, Color tint)
    {
        string path = Dir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetTexture("_BaseMap", crack);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", 0.95f);
        EditorUtility.SetDirty(m);
        return m;
    }

    class Kit
    {
        public Material orange, orangeDark, brown, wood, beige, metal, chrome, black, paper, green, screen, screenDead,
                        disc, discDead, glass, glassCracked, plantPot, plantLeaf, signBoard, red, yellow, cream, gold,
                        wire;
    }

    static Kit MakeKit()
    {
        var k = new Kit();
        k.orange = Mat("Office_Orange", new Color(0.95f, 0.42f, 0.1f), 0.45f);
        k.orangeDark = Mat("Office_OrangeDark", new Color(0.7f, 0.25f, 0.08f), 0.3f);
        k.brown = Mat("Office_Brown", new Color(0.32f, 0.17f, 0.09f), 0.3f);
        k.wood = Sbs("Office_Wood", "wood_panel", new Color(0.85f, 0.55f, 0.32f), 0.25f);
        k.beige = Mat("Office_Beige", new Color(0.82f, 0.76f, 0.62f), 0.3f);
        k.metal = Mat("Office_Metal", new Color(0.55f, 0.53f, 0.5f), 0.5f);
        k.chrome = Mat("Office_Chrome", new Color(0.8f, 0.8f, 0.82f), 0.85f);
        k.black = Mat("Office_Black", new Color(0.05f, 0.045f, 0.05f), 0.4f);
        k.paper = Mat("Office_Paper", new Color(0.92f, 0.9f, 0.84f), 0.1f);
        k.green = Mat("Office_Olive", new Color(0.52f, 0.5f, 0.2f), 0.2f);
        k.screen = Glow("Office_Screen", new Color(0.25f, 1f, 0.45f), 1.6f);
        k.screenDead = Mat("Office_ScreenDead", new Color(0.04f, 0.06f, 0.05f), 0.9f);
        k.disc = Glow("Office_Disc", new Color(1f, 0.93f, 0.8f), 1.8f);
        k.discDead = Mat("Office_DiscDead", new Color(0.55f, 0.52f, 0.48f), 0.3f);
        Texture2D crack = SurfaceTextures.Load(TexDir + "glass_crack.png");
        var imp = AssetImporter.GetAtPath(TexDir + "glass_crack.png") as TextureImporter;
        if (imp != null && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
        k.glass = Glass("Office_Glass", null, new Color(0.55f, 0.75f, 0.8f, 0.22f));
        k.glassCracked = Glass("Office_GlassCracked", crack, new Color(0.7f, 0.85f, 0.9f, 0.45f));
        k.plantPot = Mat("Office_Pot", new Color(0.55f, 0.28f, 0.12f), 0.2f);
        k.plantLeaf = Mat("Office_Leaf", new Color(0.18f, 0.42f, 0.12f), 0.2f);
        k.signBoard = Mat("Office_Sign", new Color(0.08f, 0.07f, 0.06f), 0.3f);
        k.red = Mat("Office_Red", new Color(0.75f, 0.1f, 0.06f), 0.35f);
        k.yellow = Mat("Office_Yellow", new Color(0.95f, 0.7f, 0.12f), 0.35f);
        k.cream = Mat("Office_Cream", new Color(0.9f, 0.86f, 0.76f), 0.3f);
        k.gold = Mat("Office_Gold", new Color(0.85f, 0.65f, 0.25f), 0.8f);
        k.wire = WireMaterial();
        return k;
    }

    // Провод от кнопки к тумблеру двери: ярко-жёлтый и чуть светится -- в полутёмном лабиринте заметен издалека
    public static readonly Color WireColor = new Color(1f, 0.82f, 0.08f);

    public static Material WireMaterial() => Mat("Office_Wire", WireColor, 0.5f, WireColor * 0.6f);

    // Задача mazewire: только перекрасить провод (материал), лабиринт не пересобирать
    public static void ApplyWireColorOnly()
    {
        WireMaterial();
        AssetDatabase.SaveAssets();
        Debug.Log("[BeerAndDragon] Лабиринт музыкального центра: провод кнопка -> тумблер двери теперь жёлтый");
    }

    // ---------------------------------------------------------------- сборка

    static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 size, Material m, Quaternion rot = default)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot == default ? Quaternion.identity : rot;
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static GameObject Cube(Transform p, string n, Vector3 pos, Vector3 size, Material m, Quaternion rot = default) => Part(p, PrimitiveType.Cube, n, pos, size, m, rot);
    static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 size, Material m, Quaternion rot = default) => Part(p, PrimitiveType.Cylinder, n, pos, size, m, rot);

    // Предмет мебели: группа у стены, ноль -- на полу у стены, +Z -- в коридор
    static Transform Piece(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 collider)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = rot;
        if (collider != Vector3.zero)
        {
            var bc = t.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, collider.y * 0.5f, 0f);
            bc.size = collider;
        }
        return t;
    }

    public static GameObject BuildOffice(Transform root, MazeButton button, ButtonDoor door)
    {
        Kit k = MakeKit();
        var office = new GameObject("Office").transform;
        office.SetParent(root, false);
        var rng = new System.Random(OfficeSeed);

        CeilingLamps(office, k, rng);
        Arrows(office, k);
        Wire(office, k, button, door);
        Furniture(office, k, rng);
        EntryHall(office, k);

        foreach (Transform t in office.GetComponentsInChildren<Transform>(true))
            if (t.GetComponent<MonoBehaviour>() == null && t.GetComponent<Light>() == null)
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        return office.gameObject;
    }

    // Диски-лампы под потолком (2 x 2 на клетку), свет -- в каждой второй клетке; часть мигает, часть умерла
    static void CeilingLamps(Transform office, Kit k, System.Random rng)
    {
        var lamps = new GameObject("Ceiling Lamps").transform;
        lamps.SetParent(office, false);
        Dictionary<Vector2Int, int> d = Distances(Entrance);
        int n = 0;
        foreach (var kv in Sorted(d))
        {
            Vector2Int c = kv.Key;
            Vector3 cc = Center(c);
            double roll = rng.NextDouble();
            bool dead = roll < 0.07 && c != ButtonCell, dying = !dead && roll < 0.13, flicker = !dead && !dying && roll < 0.27;
            var cell = new GameObject($"Lamps_{c.x}_{c.y}").transform;
            cell.SetParent(lamps, false);
            var shades = new List<Renderer>();
            for (int a = 0; a < 4; a++)
            {
                Vector3 off = new Vector3((a % 2 == 0 ? -1f : 1f) * 0.95f, 0f, (a < 2 ? -1f : 1f) * 0.95f);
                if (c == Exit)                                   // в клетке выхода -- две лампы за дверью, не в стене над ней
                {
                    if (a >= 2) continue;
                    Vector3 o = -Dir3(OpenSide(Exit));
                    off = Vector3.Cross(Vector3.up, o) * (a == 0 ? -0.95f : 0.95f) + o * 0.5f;
                }
                bool fallen = dead && a == 0;
                Vector3 pos = fallen ? cc + off * 0.6f + Vector3.up * 0.06f : cc + off + Vector3.up * (WallHeight - 0.08f);
                Quaternion rot = fallen ? Quaternion.Euler(78f, rng.Next(0, 360), 0f) : Quaternion.identity;
                GameObject disc = Cyl(cell, "Disc", pos, new Vector3(1.25f, 0.04f, 1.25f), dead ? k.discDead : k.disc, rot);
                Cyl(disc.transform, "Bulb", new Vector3(0f, -1.2f, 0f), new Vector3(0.14f, 2f, 0.14f), dead ? k.discDead : k.cream);
                if (!dead) shades.Add(disc.GetComponent<Renderer>());
            }
            if (dead) continue;
            if (kv.Value % 2 != 0 && !flicker && !dying && OpenNeighbours(c) != 1) continue;
            Light l = Lamp(cell, cc + Vector3.up * (WallHeight - 0.6f), new Color(1f, 0.78f, 0.5f), 2.2f, Cell * 2f);
            if (flicker || dying)
            {
                var f = cell.gameObject.AddComponent<FlickerLamp>();
                f.mode = dying ? FlickerLamp.Mode.Dying : FlickerLamp.Mode.Flicker;
                f.lamp = l;
                f.shades = shades.ToArray();
                f.emission = new Color(1f, 0.93f, 0.8f) * 1.8f;
                f.seed = 1000 + n;
            }
            n++;
        }
    }

    // Жёлтые стрелки на полу: на развилках и поворотах пути к двери
    static void Arrows(Transform office, Kit k)
    {
        var arrows = new GameObject("Arrows To Door").transform;
        arrows.SetParent(office, false);
        Material paint = Glow("Office_ArrowPaint", new Color(1f, 0.75f, 0.1f), 0.6f);
        foreach (var (cell, dir) in ArrowCells())
        {
            var a = new GameObject("Arrow").transform;
            a.SetParent(arrows, false);
            a.localPosition = Center(cell) + Vector3.up * 0.015f;
            a.localRotation = Quaternion.LookRotation(Dir3(dir), Vector3.up);
            Cube(a, "Shaft", new Vector3(0f, 0f, -0.35f), new Vector3(0.32f, 0.02f, 1f), paint);
            Cube(a, "HeadL", new Vector3(-0.22f, 0f, 0.32f), new Vector3(0.28f, 0.02f, 0.75f), paint, Quaternion.Euler(0f, 45f, 0f));
            Cube(a, "HeadR", new Vector3(0.22f, 0f, 0.32f), new Vector3(0.28f, 0.02f, 0.75f), paint, Quaternion.Euler(0f, -45f, 0f));
        }
        // над дверью -- табличка «ВЫХОД»
        Vector3 doorPos = Center(Exit) - (-Dir3(OpenSide(Exit))) * (Cell * 0.5f - 0.3f);
        var sign = new GameObject("ExitSign").transform;
        sign.SetParent(arrows, false);
        sign.localPosition = doorPos + Vector3.up * 3.55f + Dir3(OpenSide(Exit)) * 0.25f;
        sign.localRotation = Quaternion.LookRotation(Dir3(OpenSide(Exit)), Vector3.up);   // лицом в лабиринт
        Cube(sign, "Board", Vector3.zero, new Vector3(1.4f, 0.45f, 0.06f), k.signBoard);
        Level2Tool.Label(sign, "Text", "ВЫХОД", new Vector3(0f, 0f, -0.04f), 0.045f, new Color(0.35f, 1f, 0.45f))
            .transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
    }

    // Провод от двери к кнопке
    static void Wire(Transform office, Kit k, MazeButton button, ButtonDoor door)
    {
        var wire = new GameObject("Wire Door-Button").transform;
        wire.SetParent(office, false);
        List<Vector3> pts = WirePoints();
        const float y = 0.04f;
        for (int i = 0; i + 1 < pts.Count; i++) Segment(wire, k.wire, pts[i] + Vector3.up * y, pts[i + 1] + Vector3.up * y);

        // к кнопке: от последней точки -- к стене под кнопкой и вверх
        Vector3 bWall = button.transform.position - button.transform.forward * 0.02f;
        Vector3 bFoot = new Vector3(bWall.x, y, bWall.z) + button.transform.forward * 0.05f;
        Segment(wire, k.wire, pts[pts.Count - 1] + Vector3.up * y, bFoot);
        Segment(wire, k.wire, bFoot, new Vector3(bFoot.x, button.transform.position.y - 0.35f, bFoot.z));

        // к двери: к табло на стене справа от проёма и вверх
        Vector3 panel = door.statusLamp != null ? door.statusLamp.transform.position : door.transform.position + Vector3.up * 1.4f;
        Vector3 pFoot = new Vector3(panel.x, y, panel.z) + door.transform.forward * 0.05f;
        Segment(wire, k.wire, pts[0] + Vector3.up * y, pFoot);
        Segment(wire, k.wire, pFoot, new Vector3(pFoot.x, panel.y - 0.2f, pFoot.z));

        // скобы на полу каждые ~2 м
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1];
            int clips = Mathf.FloorToInt(Vector3.Distance(a, b) / 2f);
            for (int c = 1; c <= clips; c++)
            {
                Vector3 p = Vector3.Lerp(a, b, c / (clips + 1f)) + Vector3.up * y;
                Cube(wire, "Clip", p, new Vector3(0.12f, 0.03f, 0.12f), k.black, Quaternion.LookRotation(b - a));
            }
        }
    }

    static void Segment(Transform parent, Material m, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-4f) return;
        Cyl(parent, "Cable", (a + b) * 0.5f, new Vector3(0.05f, d.magnitude * 0.5f + 0.025f, 0.05f), m, Quaternion.FromToRotation(Vector3.up, d.normalized));
    }

    // ---------------------------------------------------------------- мебель

    static void Furniture(Transform office, Kit k, System.Random rng)
    {
        var furn = new GameObject("Furniture").transform;
        furn.SetParent(office, false);
        var debris = new GameObject("Debris").transform;
        debris.SetParent(office, false);
        Dictionary<Vector2Int, HashSet<Vector2Int>> wireSides = WireSides();
        Dictionary<Vector2Int, int> d = Distances(Entrance);
        int sign = 0;
        foreach (var kv in Sorted(d))
        {
            Vector2Int c = kv.Key;
            if (c == Entrance || c == Exit || kv.Value < 2) continue;
            bool deadEnd = OpenNeighbours(c) == 1;
            Vector2Int openSide = deadEnd ? OpenSide(c) : Vector2Int.zero;
            foreach (Vector2Int s in Steps)
            {
                if (Open(c + s)) continue;                                   // не стена
                if (wireSides.TryGetValue(c, out var ws) && ws.Contains(s)) continue;   // вдоль стены идёт провод
                if (c == ButtonCell) continue;                               // у кнопки -- пусто
                bool back = deadEnd && s == -openSide;                       // торец тупика: там лежит добыча
                Vector3 n = Dir3(s);
                Vector3 t = Vector3.Cross(Vector3.up, n);
                float lateral = (float)(rng.NextDouble() * 1.4 - 0.7);
                Vector3 wall = Center(c) + n * (Cell * 0.5f);
                Quaternion face = Quaternion.LookRotation(-n, Vector3.up);
                double roll = rng.NextDouble();
                if (back)
                {
                    if (roll < 0.5) Poster(furn, k, wall - n * 0.03f + Vector3.up * 1.9f + t * lateral, face, rng);
                    continue;
                }
                if (roll < 0.26) Desk(furn, debris, k, wall, n, t * lateral, face, rng);
                else if (roll < 0.38) Cabinets(furn, debris, k, wall, n, t * lateral, face, rng);
                else if (roll < 0.47) Lockers(furn, k, wall, n, t * (lateral * 0.5f), face, rng);
                else if (roll < 0.55) Plant(furn, debris, k, wall, n, t * lateral, face, rng);
                else if (roll < 0.62) BenchTable(furn, k, wall, n, t * lateral, face, rng);
                else if (roll < 0.74) Window(furn, debris, k, wall, n, t * lateral, face, rng);
                else if (roll < 0.84) SignPlate(furn, k, wall - n * 0.03f + Vector3.up * 2.4f + t * lateral, face, SignTexts[sign++ % SignTexts.Length]);
            }
            // бумаги, а кое-где -- упавшая плитка потолка
            if (rng.NextDouble() < 0.55) Papers(debris, k, Center(c), rng, rng.Next(4, 12));
            if (rng.NextDouble() < 0.1)
                Cube(debris, "CeilingTile", Center(c) + new Vector3((float)rng.NextDouble() - 0.5f, 0.06f, (float)rng.NextDouble() - 0.5f),
                     new Vector3(1f, 0.05f, 1f), k.brown, Quaternion.Euler(rng.Next(-12, 12), rng.Next(0, 360), rng.Next(-12, 12)));
        }
    }

    static Vector3 Floor(Vector3 wall, Vector3 n, float depth) => new Vector3(wall.x, 0f, wall.z) - n * (depth * 0.5f + 0.02f);

    static float RandSign(System.Random rng) => rng.NextDouble() < 0.5 ? -1f : 1f;

    // Стол с терминалом и кресло; иногда стол сдвинут и повёрнут, кресло опрокинуто, терминал разбит
    static void Desk(Transform furn, Transform debris, Kit k, Vector3 wall, Vector3 n, Vector3 lat, Quaternion face, System.Random rng)
    {
        bool chaos = rng.NextDouble() < 0.35;
        Vector3 pos = Floor(wall, n, 0.8f) + lat - (chaos ? n * 0.25f : Vector3.zero);
        Quaternion rot = face * Quaternion.Euler(0f, chaos ? rng.Next(-25, 25) : 0, 0f);
        Transform desk = Piece(furn, "Desk", pos, rot, new Vector3(1.7f, 0.78f, 0.8f));
        Cube(desk, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(1.7f, 0.05f, 0.8f), k.orange);
        Cube(desk, "Drawers", new Vector3(0.55f, 0.38f, 0f), new Vector3(0.5f, 0.72f, 0.72f), k.beige);
        for (int i = 0; i < 3; i++) Cube(desk, "Handle", new Vector3(0.55f, 0.15f + i * 0.22f, 0.37f), new Vector3(0.18f, 0.025f, 0.02f), k.chrome);
        foreach (float x in new[] { -0.78f })
            foreach (float z in new[] { -0.33f, 0.33f })
                Cyl(desk, "Leg", new Vector3(x, 0.37f, z), new Vector3(0.05f, 0.37f, 0.05f), k.chrome);
        // терминал
        bool broken = chaos && rng.NextDouble() < 0.6;
        Transform pc = new GameObject("Terminal").transform;
        pc.SetParent(desk, false);
        pc.localPosition = new Vector3(-0.2f, 0.79f, -0.1f);
        pc.localRotation = Quaternion.Euler(0f, rng.Next(-10, 10), broken && rng.NextDouble() < 0.4 ? 90f : 0f);
        Cube(pc, "Keyboard", new Vector3(0f, 0.04f, 0.18f), new Vector3(0.6f, 0.07f, 0.25f), k.beige, Quaternion.Euler(-8f, 0f, 0f));
        Cube(pc, "Case", new Vector3(0f, 0.25f, -0.08f), new Vector3(0.48f, 0.4f, 0.4f), k.beige);
        Cube(pc, "Screen", new Vector3(0f, 0.27f, 0.125f), new Vector3(0.34f, 0.24f, 0.02f), broken ? k.screenDead : k.screen);
        // кресло
        bool tipped = chaos && rng.NextDouble() < 0.6;
        Vector3 cp = new Vector3((float)(rng.NextDouble() - 0.5) * 0.6f, 0f, tipped ? 1.1f : 0.8f);
        Transform chair = Piece(desk, "Chair", cp, Quaternion.Euler(tipped ? 0f : 0f, 180f + rng.Next(-30, 30), 0f), Vector3.zero);
        Transform body = new GameObject("Body").transform;
        body.SetParent(chair, false);
        if (tipped) { body.localPosition = new Vector3(0f, 0.28f, 0f); body.localRotation = Quaternion.Euler(-85f, 0f, 0f); }
        Cube(body, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.12f, 0.55f), k.orangeDark);
        Cube(body, "Back", new Vector3(0f, 0.8f, -0.26f), new Vector3(0.55f, 0.6f, 0.1f), k.orangeDark);
        Cyl(body, "Stem", new Vector3(0f, 0.22f, 0f), new Vector3(0.06f, 0.2f, 0.06f), k.chrome);
        Cube(body, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.6f, 0.04f, 0.08f), k.chrome);
        Cube(body, "Base2", new Vector3(0f, 0.03f, 0f), new Vector3(0.08f, 0.04f, 0.6f), k.chrome);
        if (broken) Shards(debris, k, desk.position + desk.forward * 0.5f, rng, 5);
    }

    // Два шкафа-картотеки; у одного выдвинут ящик, иногда один повален
    static void Cabinets(Transform furn, Transform debris, Kit k, Vector3 wall, Vector3 n, Vector3 lat, Quaternion face, System.Random rng)
    {
        for (int i = 0; i < 2; i++)
        {
            bool fallen = i == 1 && rng.NextDouble() < 0.3;
            Vector3 pos = Floor(wall, n, 0.6f) + lat + Vector3.Cross(Vector3.up, n) * (i * 0.55f - 0.27f);
            Quaternion rot = face;
            if (fallen) { pos -= n * 0.8f; pos.y = 0.27f; rot = face * Quaternion.Euler(-90f, rng.Next(-20, 20), 0f); }
            Transform cab = Piece(furn, "Cabinet", pos, rot, fallen ? Vector3.zero : new Vector3(0.52f, 1.35f, 0.6f));
            Cube(cab, "Body", new Vector3(0f, 0.67f, 0f), new Vector3(0.52f, 1.35f, 0.6f), i == 0 ? k.green : k.metal);
            for (int dr = 0; dr < 4; dr++)
            {
                bool open = dr == 1 && rng.NextDouble() < 0.5;
                float y = 0.2f + dr * 0.32f;
                Cube(cab, "Drawer", new Vector3(0f, y, 0.31f + (open ? 0.25f : 0f)), new Vector3(0.46f, 0.28f, open ? 0.5f : 0.02f), i == 0 ? k.green : k.metal);
                Cube(cab, "Handle", new Vector3(0f, y + 0.05f, 0.33f + (open ? 0.5f : 0f)), new Vector3(0.14f, 0.025f, 0.02f), k.chrome);
            }
        }
        if (rng.NextDouble() < 0.6) Papers(debris, k, Floor(wall, n, 0.6f) + lat - n * 1f, rng, 6);
    }

    // Оранжевые шкафчики с номерами (как в раздевалке)
    static void Lockers(Transform furn, Kit k, Vector3 wall, Vector3 n, Vector3 lat, Quaternion face, System.Random rng)
    {
        Transform row = Piece(furn, "Lockers", Floor(wall, n, 0.5f) + lat, face, new Vector3(1.8f, 2f, 0.5f));
        int num = rng.Next(10, 40);
        for (int i = 0; i < 3; i++)
        {
            float x = -0.6f + i * 0.6f;
            bool open = rng.NextDouble() < 0.3;
            Cube(row, "Box", new Vector3(x, 1f, 0f), new Vector3(0.58f, 2f, 0.5f), k.orangeDark);
            Transform hinge = new GameObject("Hinge").transform;
            hinge.SetParent(row, false);
            hinge.localPosition = new Vector3(x - 0.28f, 0f, 0.26f);
            hinge.localRotation = Quaternion.Euler(0f, open ? -rng.Next(40, 110) : 0f, 0f);
            Cube(hinge, "Door", new Vector3(0.28f, 1f, 0f), new Vector3(0.55f, 1.9f, 0.03f), k.orange);
            Level2Tool.Label(hinge, "Num", (num + i * 2).ToString(), new Vector3(0.28f, 1.6f, 0.02f), 0.03f, new Color(1f, 0.85f, 0.55f))
                .transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
    }

    // Цветок в кадке; иногда повален и земля рассыпана
    static void Plant(Transform furn, Transform debris, Kit k, Vector3 wall, Vector3 n, Vector3 lat, Quaternion face, System.Random rng)
    {
        bool fallen = rng.NextDouble() < 0.35;
        Vector3 pos = Floor(wall, n, 0.5f) + lat;
        Quaternion rot = fallen ? face * Quaternion.Euler(-80f, rng.Next(0, 360), 0f) : face;
        if (fallen) pos += Vector3.up * 0.25f - n * 0.3f;
        Transform p = Piece(furn, "Plant", pos, rot, Vector3.zero);
        Cyl(p, "Pot", new Vector3(0f, 0.25f, 0f), new Vector3(0.45f, 0.25f, 0.45f), k.plantPot);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            Part(p, PrimitiveType.Sphere, "Leaf", new Vector3(Mathf.Cos(a) * 0.15f, 0.75f + i * 0.08f, Mathf.Sin(a) * 0.15f), new Vector3(0.35f, 0.5f, 0.35f), k.plantLeaf);
        }
        if (fallen)
            for (int i = 0; i < 4; i++)
                Cube(debris, "Dirt", pos - n * (0.3f + i * 0.15f) + Vector3.up * -0.22f + Vector3.Cross(Vector3.up, n) * ((float)rng.NextDouble() - 0.5f) * 0.5f,
                     new Vector3(0.3f, 0.03f, 0.25f), k.brown, Quaternion.Euler(0f, rng.Next(0, 360), 0f));
    }

    // Угловатый оранжевый столик-скамья на ножках-шпильках
    static void BenchTable(Transform furn, Kit k, Vector3 wall, Vector3 n, Vector3 lat, Quaternion face, System.Random rng)
    {
        bool knocked = rng.NextDouble() < 0.3;
        Vector3 pos = Floor(wall, n, 0.8f) + lat - n * 0.1f;
        Transform b = Piece(furn, "BenchTable", pos, face * Quaternion.Euler(0f, knocked ? rng.Next(20, 60) : 0f, knocked ? 12f : 0f), new Vector3(1.4f, 0.45f, 0.7f));
        Cube(b, "Top", new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.08f, 0.7f), k.orange);
        Cube(b, "Pad", new Vector3(-0.32f, 0.5f, 0f), new Vector3(0.55f, 0.03f, 0.5f), k.brown);
        Cube(b, "Pad2", new Vector3(0.32f, 0.5f, 0f), new Vector3(0.55f, 0.03f, 0.5f), k.brown);
        foreach (float x in new[] { -0.6f, 0.6f })
            foreach (float z in new[] { -0.28f, 0.28f })
                Cyl(b, "Leg", new Vector3(x, 0.21f, z), new Vector3(0.03f, 0.21f, 0.03f), k.black, Quaternion.Euler(z * 20f, 0f, -x * 12f));
    }

    // Окно в стене: рама и стекло -- целое, треснувшее или выбитое (тогда осколки на полу)
    static void Window(Transform furn, Transform debris, Kit k, Vector3 wall, Vector3 n, Vector3 lat, Quaternion face, System.Random rng)
    {
        double r = rng.NextDouble();
        int state = r < 0.35 ? 0 : r < 0.7 ? 1 : 2;   // 0 целое, 1 треснуло, 2 выбито
        Transform w = Piece(furn, "Window", new Vector3(wall.x, 0f, wall.z) - n * 0.03f + lat * 0.5f, face, Vector3.zero);
        const float width = 2.2f, h0 = 0.9f, h1 = 2.6f;
        Cube(w, "Back", new Vector3(0f, (h0 + h1) * 0.5f, 0.008f), new Vector3(width, h1 - h0, 0.01f), k.black);
        Cube(w, "Sill", new Vector3(0f, h0, 0.06f), new Vector3(width + 0.2f, 0.06f, 0.14f), k.brown);
        Cube(w, "FrameTop", new Vector3(0f, h1, 0.05f), new Vector3(width + 0.1f, 0.08f, 0.08f), k.brown);
        Cube(w, "FrameL", new Vector3(-width * 0.5f, (h0 + h1) * 0.5f, 0.05f), new Vector3(0.08f, h1 - h0, 0.08f), k.brown);
        Cube(w, "FrameR", new Vector3(width * 0.5f, (h0 + h1) * 0.5f, 0.05f), new Vector3(0.08f, h1 - h0, 0.08f), k.brown);
        Cube(w, "FrameMid", new Vector3(0f, (h0 + h1) * 0.5f, 0.05f), new Vector3(0.06f, h1 - h0, 0.07f), k.brown);
        // за стеклом -- тёплый свет «соседнего кабинета»
        Cube(w, "Room", new Vector3(0f, (h0 + h1) * 0.5f, 0.018f), new Vector3(width - 0.1f, h1 - h0 - 0.1f, 0.004f), Glow("Office_WindowRoom", new Color(0.55f, 0.32f, 0.12f), 0.5f));
        for (int pane = 0; pane < 2; pane++)
        {
            float x = (pane == 0 ? -1f : 1f) * width * 0.25f;
            if (state == 2 && pane == 0)
            {
                // выбито: зубья стекла по краю рамы
                for (int i = 0; i < 4; i++)
                    Part(w, PrimitiveType.Quad, "Jag", new Vector3(x - 0.4f + i * 0.27f, h0 + 0.12f, 0.03f), new Vector3(0.18f, 0.3f, 1f), k.glass, Quaternion.Euler(0f, 0f, rng.Next(-30, 30)));
                Shards(debris, k, new Vector3(wall.x, 0f, wall.z) - n * 0.7f + lat * 0.5f + Vector3.Cross(Vector3.up, n) * x, rng, 14);
                continue;
            }
            Material g = state == 1 && pane == 1 ? k.glassCracked : k.glass;
            Part(w, PrimitiveType.Quad, "Glass", new Vector3(x, (h0 + h1) * 0.5f, 0.03f), new Vector3(width * 0.5f - 0.08f, h1 - h0 - 0.08f, 1f), g);
        }
    }

    static void Shards(Transform debris, Kit k, Vector3 at, System.Random rng, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = at + new Vector3((float)(rng.NextDouble() - 0.5) * 1.4f, 0.012f, (float)(rng.NextDouble() - 0.5) * 1.1f);
            float s = 0.06f + (float)rng.NextDouble() * 0.16f;
            Part(debris, PrimitiveType.Quad, "Shard", p, new Vector3(s, s * (0.5f + (float)rng.NextDouble()), 1f), k.glassCracked,
                 Quaternion.Euler(90f, rng.Next(0, 360), 0f));
        }
    }

    static void Papers(Transform debris, Kit k, Vector3 at, System.Random rng, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = new Vector3(at.x, 0.008f + i * 0.001f, at.z) + new Vector3((float)(rng.NextDouble() - 0.5) * 2.6f, 0f, (float)(rng.NextDouble() - 0.5) * 2.6f);
            Part(debris, PrimitiveType.Quad, "Paper", p, new Vector3(0.21f, 0.29f, 1f), k.paper, Quaternion.Euler(90f, rng.Next(0, 360), 0f));
        }
    }

    // Табличка со стрелкой: чёрная доска, белые буквы
    static void SignPlate(Transform furn, Kit k, Vector3 pos, Quaternion face, string text)
    {
        var s = new GameObject("Sign").transform;
        s.SetParent(furn, false);
        s.localPosition = pos;
        s.localRotation = face * Quaternion.Euler(0f, 0f, text.GetHashCode() % 3 == 0 ? 8f : 0f);   // кое-какие перекосило
        float w = Mathf.Max(0.8f, text.Length * 0.12f + 0.2f);
        Cube(s, "Board", Vector3.zero, new Vector3(w, 0.32f, 0.04f), k.signBoard);
        Level2Tool.Label(s, "Text", text, new Vector3(0f, 0f, 0.03f), 0.028f, new Color(0.95f, 0.92f, 0.85f))
            .transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
    }

    // Плакат с кругами 70-х
    static void Poster(Transform furn, Kit k, Vector3 pos, Quaternion face, System.Random rng)
    {
        Material art = Tex("Office_Wallpaper", "wallpaper.png", Color.white, 0.1f);
        var p = new GameObject("Poster").transform;
        p.SetParent(furn, false);
        p.localPosition = pos;
        p.localRotation = face * Quaternion.Euler(0f, 0f, rng.Next(-6, 6));
        Cube(p, "Frame", new Vector3(0f, 0f, 0.01f), new Vector3(1.0f, 1.3f, 0.03f), k.gold);
        Part(p, PrimitiveType.Quad, "Art", new Vector3(0f, 0f, 0.03f), new Vector3(0.9f, 1.2f, 1f), art, Quaternion.Euler(0f, 180f, 0f));
    }

    // ---------------------------------------------------------------- тамбур

    static void EntryHall(Transform office, Kit k)
    {
        var hall = new GameObject("Entry Hall Decor").transform;
        hall.SetParent(office, false);
        Vector3 ent = Center(Entrance);
        // супер-графика «05» на задней стене и полосы на полу к лабиринту
        Material sg = Tex("Office_Supergraphic", "supergraphic.png", Color.white, 0.2f);
        Part(hall, PrimitiveType.Quad, "Supergraphic", new Vector3(ent.x, 2.2f, -4.98f), new Vector3(3.9f, 1.95f, 1f), sg, Quaternion.Euler(0f, 180f, 0f));
        Material[] stripe = { k.red, k.orange, k.yellow };
        for (int i = 0; i < 3; i++)
            Cube(hall, "Stripe", new Vector3(ent.x - 0.45f + i * 0.45f, 0.006f, -0.5f), new Vector3(0.4f, 0.01f, 8.8f), stripe[i]);
        // шкафчики и столики по бокам
        Lockers(hall, k, new Vector3(ent.x - 2f, 0f, -2.6f), Vector3.left, Vector3.zero, Quaternion.LookRotation(Vector3.right), new System.Random(5));
        BenchTable(hall, k, new Vector3(ent.x + 2f, 0f, -2.2f), Vector3.right, Vector3.zero, Quaternion.LookRotation(Vector3.left), new System.Random(9));
        SignPlate(hall, k, new Vector3(ent.x + 1.97f, 2.5f, 1.2f), Quaternion.LookRotation(Vector3.left), "МУЗЫКАЛЬНЫЙ ЦЕНТР");
        // и сразу видно: тут что-то случилось
        var rng = new System.Random(21);
        Papers(hall, k, new Vector3(ent.x, 0f, 1f), rng, 10);
    }
}
