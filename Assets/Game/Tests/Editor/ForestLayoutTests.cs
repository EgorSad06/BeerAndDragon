using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Раскладка уровня «Лес» по эскизу: геометрия контуров, данные эскиза, разброс деревьев.
public class ForestLayoutTests
{
    static readonly Vector2[] Square = { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(0, 10) };

    [Test]
    public void Geometry_InsideDistanceArea()
    {
        Assert.IsTrue(ForestLayout.Inside(Square, new Vector2(5, 5)));
        Assert.IsFalse(ForestLayout.Inside(Square, new Vector2(12, 5)));
        Assert.AreEqual(5f, ForestLayout.EdgeDistance(Square, new Vector2(5, 5)), 1e-4f, "в центре -- до края 5 м");
        Assert.AreEqual(-2f, ForestLayout.EdgeDistance(Square, new Vector2(12, 5)), 1e-4f, "снаружи -- минус");
        Assert.AreEqual(100f, ForestLayout.Area(Square), 1e-3f);
        Assert.AreEqual(0f, ForestLayout.FloorWeight(-2f), "снаружи лесной земли нет");
        Assert.Greater(ForestLayout.FloorWeight(5f), ForestLayout.FloorWeight(1f), "к середине леса -- гуще");
    }

    [Test]
    public void Sketch_ForestsAndFurriesFitTheLevel()
    {
        Assert.AreEqual(7, ForestLayout.Forests.Length, "семь лесов на эскизе");
        Assert.AreEqual(7, ForestLayout.FurrySpots.Length, "семь кружков фурри");
        foreach (ForestLayout.Forest f in ForestLayout.Forests)
        {
            Assert.GreaterOrEqual(f.Points.Length, 3, f.Name);
            Assert.Greater(ForestLayout.Area(f.Points), 150f, f.Name + ": лес, а не точка");
            foreach (Vector2 p in f.Points)
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), ForestLayout.Half + 2f, f.Name + ": в пределах площадки");
        }
        foreach (Vector2 s in ForestLayout.FurrySpots)
            Assert.IsNull(ForestLayout.ForestAt(s), $"фурри {s} -- на поляне, а не в чаще");
        Assert.IsNull(ForestLayout.ForestAt(ForestLayout.Spawn), "спавн не в лесу");
        Assert.Less(ForestLayout.Spawn.x, 0f, "спавн -- слева");
        Assert.Greater(ForestLayout.Spawn.y, 0f, "и сверху");
    }

    [Test]
    public void Scatter_StaysInsideAndKeepsSpacing()
    {
        var taken = new List<Vector2> { new Vector2(5, 5) };
        List<Vector2> pts = ForestLayout.Scatter(Square, 2f, 0.8f, new System.Random(1), taken);
        Assert.Greater(pts.Count, 5);
        foreach (Vector2 p in pts)
        {
            Assert.IsTrue(ForestLayout.Inside(Square, p));
            Assert.GreaterOrEqual((p - new Vector2(5, 5)).magnitude, 2f - 1e-4f, "уже посаженное дерево не задето");
        }
        for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
                Assert.GreaterOrEqual((pts[i] - pts[j]).magnitude, 2f - 1e-4f);
        List<Vector2> edge = ForestLayout.Scatter(Square, 1f, 0.5f, new System.Random(2), new List<Vector2>(), null, 1.5f);
        foreach (Vector2 p in edge) Assert.LessOrEqual(ForestLayout.EdgeDistance(Square, p), 1.5f + 1e-4f, "кусты -- у края");
    }
}
