using System.Collections.Generic;
using UnityEngine;

// Раскладка уровня «Лес» (Lvl1) по эскизу: где леса и где фурри. Только данные и геометрия, без сцены
// (проверяют тесты ForestLayoutTests); ставит всё ForestLayoutTool.
// Эскиз -- квадрат ровной площадки внутри кольца холмов, ±80 м от центра; верх эскиза -- +Z (север), право -- +X.
// Спавн игрока на эскизе -- левый верхний угол, (-72, 69): там уже стоят рыцарь и StartZone.
public static class ForestLayout
{
    public const float Half = 80f;                        // площадка эскиза, м от центра
    public static readonly Vector2 Spawn = new Vector2(-72f, 69f);
    public const float SpawnClear = 9f;                   // вокруг спавна деревья не сажаем

    public readonly struct Forest
    {
        public readonly string Name;
        public readonly Vector2[] Points;                 // контур по эскизу (мировые X, Z)
        public Forest(string name, params Vector2[] points) { Name = name; Points = points; }
    }

    static Vector2 V(float x, float z) => new Vector2(x, z);

    // Зелёные контуры «ЛЕС» с эскиза
    public static readonly Forest[] Forests =
    {
        new Forest("North", V(-36, 81), V(-35, 68), V(-29, 59), V(-19, 55), V(-5, 54), V(2, 58), V(7, 68), V(14, 79)),
        new Forest("NorthWest", V(-76, 58), V(-73, 64), V(-61, 66), V(-46, 65), V(-41, 56), V(-43, 40), V(-52, 37), V(-64, 37), V(-73, 43), V(-76, 51)),
        new Forest("WestGrove", V(-66, 29), V(-59, 37), V(-46, 38), V(-37, 35), V(-34, 17), V(-45, 11), V(-57, 11), V(-64, 20)),
        new Forest("WestEdge", V(-80, 13), V(-64, 13), V(-55, 10), V(-56, -3), V(-64, -14), V(-75, -22), V(-80, -22)),
        new Forest("SouthWestStrip", V(-78, -24), V(-67, -17), V(-59, -25), V(-52, -39), V(-39, -50), V(-41, -58), V(-50, -58), V(-59, -47), V(-66, -36), V(-75, -28)),
        new Forest("Middle", V(-7, 50), V(5, 51), V(8, 40), V(6, 18), V(5, 0), V(-1, -14), V(-15, -11), V(-15, 0), V(-10, 15), V(-7, 29), V(-8, 44)),
        new Forest("East", V(2, -52), V(5, -32), V(15, -14), V(28, 6), V(42, 20), V(58, 31), V(64, 24), V(67, 4), V(60, -18), V(51, -39), V(42, -56), V(33, -62), V(17, -63), V(5, -58)),
    };

    // Красные кружки «фурри» с эскиза (центры зон, мировые X, Z)
    public static readonly Vector2[] FurrySpots =
    {
        V(55, 68), V(67, 58), V(39, 52), V(-27, 37), V(-39, 0), V(-27, 1), V(-72, -56),
    };

    // ---------------------------------------------------------------- геометрия

    // Точка внутри многоугольника (чётность пересечений)
    public static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[i], b = poly[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }

    // Расстояние до контура со знаком: внутри -- плюс, снаружи -- минус
    public static float EdgeDistance(Vector2[] poly, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], ab = poly[i] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            best = Mathf.Min(best, (a + ab * t - p).magnitude);
        }
        return Inside(poly, p) ? best : -best;
    }

    // Площадь (м²), формула шнурования
    public static float Area(Vector2[] poly)
    {
        float s = 0f;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            s += poly[j].x * poly[i].y - poly[i].x * poly[j].y;
        return Mathf.Abs(s) * 0.5f;
    }

    public static Rect Bounds(Vector2[] poly)
    {
        Vector2 mn = poly[0], mx = poly[0];
        foreach (Vector2 p in poly)
        {
            mn = Vector2.Min(mn, p);
            mx = Vector2.Max(mx, p);
        }
        return Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
    }

    // В каком лесу точка (null -- ни в каком)
    public static string ForestAt(Vector2 p)
    {
        foreach (Forest f in Forests)
            if (Inside(f.Points, p)) return f.Name;
        return null;
    }

    // Доля лесной земли (0..1) на расстоянии d от края леса: снаружи 0, у края плавно, глубже edge м -- full
    public static float FloorWeight(float d, float edge = 4f, float full = 0.85f)
    {
        float t = Mathf.Clamp01((d + 1f) / (edge + 1f));
        return t * t * (3f - 2f * t) * full;
    }

    // Случайные точки в многоугольнике не ближе spacing друг к другу и к taken (сетка для быстрого поиска).
    // keep -- дополнительное условие на точку (склон, спавн); edgeBand > 0 -- только у края, не глубже edgeBand м.
    public static List<Vector2> Scatter(Vector2[] poly, float spacing, float fill, System.Random rng,
                                        List<Vector2> taken, System.Func<Vector2, bool> keep = null, float edgeBand = 0f)
    {
        var result = new List<Vector2>();
        Rect r = Bounds(poly);
        var grid = new Dictionary<Vector2Int, List<Vector2>>();
        Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / spacing), Mathf.FloorToInt(p.y / spacing));
        void Add(Vector2 p)
        {
            Vector2Int c = Cell(p);
            if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<Vector2>();
            l.Add(p);
        }
        foreach (Vector2 p in taken)
            if (p.x > r.xMin - spacing && p.x < r.xMax + spacing && p.y > r.yMin - spacing && p.y < r.yMax + spacing) Add(p);

        int want = Mathf.CeilToInt(Area(poly) / (spacing * spacing) * fill);
        for (int attempt = 0; attempt < want * 12 && result.Count < want; attempt++)
        {
            var p = new Vector2(Mathf.Lerp(r.xMin, r.xMax, (float)rng.NextDouble()), Mathf.Lerp(r.yMin, r.yMax, (float)rng.NextDouble()));
            float d = EdgeDistance(poly, p);
            if (d < 0.3f || (edgeBand > 0f && d > edgeBand)) continue;
            if (keep != null && !keep(p)) continue;
            Vector2Int c = Cell(p);
            bool near = false;
            for (int dx = -1; dx <= 1 && !near; dx++)
                for (int dz = -1; dz <= 1 && !near; dz++)
                    if (grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out var l))
                        foreach (Vector2 q in l)
                            if ((q - p).sqrMagnitude < spacing * spacing) { near = true; break; }
            if (near) continue;
            Add(p);
            result.Add(p);
            taken.Add(p);
        }
        return result;
    }
}
