using NUnit.Framework;
using UnityEngine;

// Lvl2: скейт-парк, мини-лесок и дорожки (Level2ToolPark.cs) -- в обведённых на скриншоте местах, внутри площадки,
// ничего не задевают; дорожки связаны с тропинкой к дому и доходят до колонки, парка, класса йоги и Лимона.
public class Lvl2ParkTests
{
    static Rect Inner()
    {
        Rect a = Level2Tool.Area;
        a.min += Vector2.one * (Level2Tool.EdgeFade + 2f);
        a.max -= Vector2.one * (Level2Tool.EdgeFade + 2f);
        return a;
    }

    static bool Inside(Rect outer, Rect r) => outer.Contains(r.min) && outer.Contains(r.max);

    static Rect YogaRect()
    {
        Vector3 first = Level2Tool.YogaSeatSpot(0, 0, Level2Tool.YogaRows[0].Length);
        Rect r = new Rect(first.x, first.z, 0f, 0f);                      // коврики друзей
        for (int row = 0; row < Level2Tool.YogaRows.Length; row++)
            for (int i = 0; i < Level2Tool.YogaRows[row].Length; i++)
            {
                Vector3 p = Level2Tool.YogaSeatSpot(row, i, Level2Tool.YogaRows[row].Length);
                r.xMin = Mathf.Min(r.xMin, p.x); r.xMax = Mathf.Max(r.xMax, p.x);
                r.yMin = Mathf.Min(r.yMin, p.z); r.yMax = Mathf.Max(r.yMax, p.z);
            }
        return r;
    }

    [Test]
    public void SkatePark_InTheRedCircle_BetweenStationAndYoga()
    {
        Rect p = Level2Tool.SkateRect;
        Assert.IsTrue(Inside(Inner(), p), "внутри площадки, у края не туманит");
        Assert.IsTrue(p.Contains(new Vector2(-27f, -34f)), "в обведённом месте");
        Rect yoga = YogaRect();
        Assert.Greater(p.xMin - yoga.xMax, 3f, "класс йоги не задевает");
        Vector2 hill = new Vector2(Level2Tool.HillCenter.x, Level2Tool.HillCenter.z);
        Assert.Greater(hill.y - Level2Tool.HillRadius - p.yMax, 10f, "до холма далеко");
        Assert.Less(p.xMax, Level2Tool.PlatformX0 - 4f, "вокзал и рельсы -- в стороне");
        Assert.Greater(Level2Tool.SkateSize.y, 2f * Level2Tool.PipeDepth + 12f, "между рампами есть где разогнаться");
        Assert.IsTrue(Level2Tool.PipeWidth < Level2Tool.SkateSize.x - 8f, "рампы не перекрывают въезды по бокам");
    }

    [Test]
    public void Forest_InTheGreenOval_BehindTheTracks()
    {
        Rect f = Level2Tool.ForestRect;
        Assert.IsTrue(Inside(Inner(), f), "внутри площадки");
        Assert.Greater(f.xMin, Level2Tool.TrackX + 5f, "рельсы свободны");
        Assert.Less(f.yMax, Level2Tool.FireZ - 4f, "камин свободен");
        Assert.Greater(f.yMin, Level2Tool.BoomboxSpot.z + Level2Tool.BoomboxSize.x * 0.5f + 10f, "колонка свободна");
        var spots = Level2Tool.ForestSpots();
        Assert.GreaterOrEqual(spots.Count, 40, "густо");
        int bushes = 0;
        for (int i = 0; i < spots.Count; i++)
        {
            Assert.IsTrue(f.Contains(new Vector2(spots[i].x, spots[i].y)));
            if (spots[i].z > 0.5f) bushes++;
            for (int j = 0; j < i; j++)
                Assert.GreaterOrEqual(Vector2.Distance(new Vector2(spots[i].x, spots[i].y), new Vector2(spots[j].x, spots[j].y)), 1.6f - 1e-3f);
        }
        Assert.Greater(bushes, 5, "и кусты вперемешку");
        Assert.AreEqual(spots, Level2Tool.ForestSpots(), "раскладка всегда одна и та же");
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    static float DistToPaths(Vector2 p, int except)
    {
        float best = float.MaxValue;
        Vector2[][] paths = Level2Tool.Paths;
        for (int k = 0; k < paths.Length; k++)
        {
            if (k == except) continue;
            for (int i = 0; i + 1 < paths[k].Length; i++) best = Mathf.Min(best, DistToSegment(p, paths[k][i], paths[k][i + 1]));
        }
        return best;
    }

    [Test]
    public void Paths_StartOnTheHousePath_AndReachEveryPlace()
    {
        Vector2[][] paths = Level2Tool.Paths;
        Vector2 houseA = new Vector2(Level2Tool.PlatformX0 - 3f, Level2Tool.PathZ), houseB = new Vector2(Level2Tool.HillCenter.x + Level2Tool.HillRadius - 1f, Level2Tool.PathZ);
        Assert.Less(DistToSegment(paths[0][0], houseA, houseB), 0.01f, "первая -- от тропинки к дому");
        Assert.Less(Vector2.Distance(paths[0][paths[0].Length - 1], Level2Tool.RampStartFoot), 0.01f, "и к сходу с перрона");
        Rect parkEdge = Level2Tool.SkateRect;
        for (int k = 1; k < paths.Length; k++)
        {
            Vector2 s0 = paths[k][0];
            bool onPark = Mathf.Abs(s0.x - parkEdge.xMin) < 0.01f && s0.y > parkEdge.yMin && s0.y < parkEdge.yMax;
            Assert.IsTrue(onPark || DistToPaths(s0, k) < 0.01f, "дорожка " + k + " начинается на другой (или у парка)");
        }

        Vector2 door = new Vector2(Level2Tool.BoomboxSpot.x - Level2Tool.BoomboxSize.z * 0.5f, Level2Tool.BoomboxSpot.z);
        Assert.Less(DistToPaths(door, -1), 3.5f, "к колонке (вход -- у её фасада)");
        Rect park = Level2Tool.SkateRect;
        int touch = 0;
        foreach (Vector2[] line in paths)
            foreach (Vector2 p in line)
                if (Mathf.Abs(p.x - park.xMin) < 0.01f || Mathf.Abs(p.x - park.xMax) < 0.01f) touch++;
        Assert.GreaterOrEqual(touch, 2, "в парк и из парка -- с двух сторон");
        Vector3 lemon = Level2Tool.YogaLemonSpot;
        Vector2[] yoga = paths[paths.Length - 1];
        Assert.Less(Vector2.Distance(yoga[yoga.Length - 1], new Vector2(lemon.x, lemon.z)), 5f, "к Лимону");
    }

    [Test]
    public void Paths_DoNotRunThroughThings()
    {
        Rect yoga = YogaRect();
        Vector2 hill = new Vector2(Level2Tool.HillCenter.x, Level2Tool.HillCenter.z);
        Rect platform = Rect.MinMaxRect(Level2Tool.PlatformX0, Level2Tool.PlatformZ0, Level2Tool.PlatformX1, Level2Tool.PlatformZ1);
        Rect inner = Inner();
        foreach (Vector2[] line in Level2Tool.Paths)
            for (int i = 0; i + 1 < line.Length; i++)
                for (float t = 0f; t <= 1f; t += 0.02f)
                {
                    Vector2 p = Vector2.Lerp(line[i], line[i + 1], t);
                    Assert.IsTrue(inner.Contains(p), "внутри площадки " + p);
                    Assert.IsFalse(Rect.MinMaxRect(yoga.xMin - 2f, yoga.yMin - 2f, yoga.xMax + 2f, yoga.yMax + 2f).Contains(p), "мимо ковриков " + p);
                    Assert.Greater(Vector2.Distance(p, new Vector2(Level2Tool.PlayerMatSpot.x, Level2Tool.PlayerMatSpot.z)), 4f, "мимо коврика игрока " + p);
                    Assert.Greater(Vector2.Distance(p, hill), Level2Tool.HillRadius, "не по холму " + p);
                    Assert.IsFalse(Rect.MinMaxRect(platform.xMin + 0.5f, platform.yMin, platform.xMax, platform.yMax).Contains(p), "не по перрону " + p);
                    Assert.IsFalse(Level2Tool.ForestRect.Contains(p), "не через лесок " + p);
                }
    }

    [Test]
    public void OnlyTheBoomboxPath_CrossesTheTracks()
    {
        Vector2[][] paths = Level2Tool.Paths;
        int crossings = 0;
        foreach (Vector2[] line in paths)
            for (int i = 0; i + 1 < line.Length; i++)
                if (Level2Tool.CrossesTracks(line[i], line[i + 1], out float z))
                {
                    crossings++;
                    Assert.Less(z, Level2Tool.PlatformZ0, "переезд -- южнее перрона");
                }
        Assert.AreEqual(1, crossings, "один переезд");
        Assert.IsFalse(Level2Tool.CrossesTracks(new Vector2(0f, 0f), new Vector2(1f, 5f), out _));
        Assert.IsTrue(Level2Tool.OnPath(Level2Tool.RampStartFoot, 0.1f));
        Assert.IsFalse(Level2Tool.OnPath(new Vector2(Level2Tool.SkateCenter.x, Level2Tool.SkateCenter.z), 1f), "середина парка -- не дорожка");
    }

    [Test]
    public void QuarterPipe_RisesSmoothly_FacesTheRider()
    {
        Mesh m = Level2Tool.QuarterPipeMesh(2.4f, 80f, 1.5f, 12f, 14, 2.5f);
        try
        {
            Bounds b = m.bounds;
            Assert.AreEqual(Level2Tool.PipeHeight, b.max.y, 1e-3f, "высота");
            Assert.AreEqual(0f, b.min.y, 1e-3f, "с земли");
            Assert.AreEqual(Level2Tool.PipeDepth, b.max.z, 1e-3f, "глубина с площадкой");
            Assert.AreEqual(12f, b.size.x, 1e-3f);
            Assert.AreEqual(1.98f, Level2Tool.PipeHeight, 0.02f, "почти 2 м");
            // с катальной стороны (сверху и спереди) луч попадает в лицевую сторону дуги
            Vector3[] v = m.vertices, n = m.normals;
            int[] t = m.triangles;
            int up = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], c = v[t[i + 1]], d = v[t[i + 2]];
                Vector3 face = Vector3.Cross(c - a, d - a).normalized;
                Vector3 mid = (a + c + d) / 3f;
                bool surface = Mathf.Abs(Mathf.Abs(mid.x) - 6f) > 1e-3f && mid.z < Level2Tool.PipeDepth - 1e-3f;
                if (surface)
                {
                    Assert.Greater(face.y, -1e-3f, "дуга смотрит вверх");
                    Assert.Less(face.z, 1e-3f, "и к катающемуся");
                    up++;
                }
            }
            Assert.Greater(up, 20, "дуга из многих граней");
            for (int i = 0; i < v.Length; i++)
                if (Mathf.Abs(Mathf.Abs(v[i].x) - 6f) < 1e-3f && Mathf.Abs(n[i].x) > 0.5f)
                    Assert.AreEqual(Mathf.Sign(v[i].x), Mathf.Sign(n[i].x), "боковины -- наружу");
        }
        finally { Object.DestroyImmediate(m); }
    }
}
