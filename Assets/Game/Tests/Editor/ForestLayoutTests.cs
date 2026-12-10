using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        Assert.AreEqual(7, ForestLayout.SketchForests, "семь лесов на эскизе");
        Assert.Greater(ForestLayout.Forests.Length, ForestLayout.SketchForests, "и ещё леса в пустотах");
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
    public void Loot_HealAndEnergyNextToEveryFurrySpot()
    {
        CollectionAssert.AreEqual(new[] { "Pickup_Cigarettes", "Pickup_Monster" }, ForestLayout.LootPrefabs);
        foreach (Vector2 s in ForestLayout.FurrySpots)
        {
            List<Vector2> pts = ForestLayout.LootSpots(s, 2);
            Assert.AreEqual(2, pts.Count, $"у зоны {s} -- хилка и энергетик");
            foreach (Vector2 p in pts)
            {
                Assert.AreEqual(ForestLayout.LootRadius, (p - s).magnitude, 1e-3f, "рядом с кружком фурри");
                Assert.IsNull(ForestLayout.ForestAt(p), "на поляне, а не в чаще");
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), ForestLayout.Half, "на площадке");
            }
            Assert.GreaterOrEqual((pts[0] - pts[1]).magnitude, 3f, "не в одной куче");
        }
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

    [Test]
    public void Paths_RunOverClearingsToEveryFurrySpot()
    {
        foreach (Vector2[] path in ForestLayout.Paths)
            foreach (Vector2 p in ForestLayout.Sample(path, 0.5f))
            {
                Assert.IsTrue(ForestLayout.FarFromForests(p, ForestLayout.PathClearance), $"тропа {p} -- не в лесу и не впритык к нему");
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), ForestLayout.Half - 2f, "на площадке");
            }
        foreach (Vector2 s in ForestLayout.FurrySpots)
            Assert.LessOrEqual(ForestLayout.Paths.Min(path => ForestLayout.PathDistance(path, s)), 6f, $"к зоне фурри {s} ведёт тропа");
        Assert.LessOrEqual(ForestLayout.PathDistance(ForestLayout.Paths[0], ForestLayout.Spawn), ForestLayout.SpawnClear, "первая тропа -- от спавна");
    }

    [Test]
    public void Lamps_AlongPathsOnClearings()
    {
        var lamps = ForestLayout.LampSpots();
        Assert.GreaterOrEqual(lamps.Count, 12, "фонарей хватает на все тропы");
        foreach (var (pos, face) in lamps)
        {
            Assert.IsTrue(ForestLayout.FarFromForests(pos, 1.5f), $"фонарь {pos} -- на поляне");
            float d = ForestLayout.Paths.Min(path => ForestLayout.PathDistance(path, pos));
            Assert.LessOrEqual(d, ForestLayout.LampOffset + 0.05f, "у тропы");
            Assert.Greater(d, ForestLayout.PathHalfWidth, "но не на ней");
            Assert.AreEqual(1f, face.magnitude, 1e-3f);
            Vector2 ahead = pos + face * ForestLayout.LampOffset;
            Assert.Less(ForestLayout.Paths.Min(path => ForestLayout.PathDistance(path, ahead)), d, "плафон -- к тропе");
        }
        for (int i = 0; i < lamps.Count; i++)
            for (int j = i + 1; j < lamps.Count; j++)
                Assert.GreaterOrEqual((lamps[i].pos - lamps[j].pos).magnitude, ForestLayout.LampStep * 0.5f, "не кучей");
    }

    [Test]
    public void Walls_FollowEveryForestEdgeAndBlockTheWay()
    {
        // в безымянной сцене раннера -- прямо в ней; в настоящей (открытый уровень) -- в отдельной, чтобы не тронуть его стены
        Scene active = SceneManager.GetActiveScene();
        bool own = !string.IsNullOrEmpty(active.path);
        Scene scene = own ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive) : active;
        GameObject go = null;
        try
        {
            SceneManager.SetActiveScene(scene);
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(200f, 40f, 200f) };
            go = Terrain.CreateTerrainGameObject(data);
            go.transform.position = new Vector3(-100f, -8f, -100f);
            var terrain = go.GetComponent<Terrain>();

            int n = ForestEdgeTool.BuildWalls(terrain);
            Assert.AreEqual(ForestLayout.Forests.Sum(f => f.Points.Length), n, "по стене на каждый край леса");
            Assert.AreEqual(n, ForestEdgeTool.BuildWalls(terrain), "повторный запуск пересоздаёт, а не удваивает");
            GameObject group = scene.GetRootGameObjects().Single(r => r.name == ForestEdgeTool.WallsGroup);
            Assert.AreEqual(n, group.GetComponentsInChildren<InvisibleWall>().Length);

            // луч с поляны в середину каждого края упирается в стену
            Physics.SyncTransforms();
            foreach (ForestLayout.Forest f in ForestLayout.Forests)
                for (int i = 0; i < f.Points.Length; i++)
                {
                    Vector2 a = f.Points[i], b = f.Points[(i + 1) % f.Points.Length], mid = (a + b) * 0.5f;
                    Vector2 inward = new Vector2(-(b - a).y, (b - a).x).normalized;
                    if (!ForestLayout.Inside(f.Points, mid + inward * 0.5f)) inward = -inward;
                    Vector2 from = mid - inward * 3f;
                    var origin = new Vector3(from.x, -8f + 1f, from.y);
                    Assert.IsTrue(Physics.Raycast(origin, new Vector3(inward.x, 0f, inward.y), out RaycastHit hit, 4f, 1 << 2,
                                                  QueryTriggerInteraction.Ignore), $"{f.Name}: край {i} закрыт стеной");
                    Assert.IsNotNull(hit.collider.GetComponent<InvisibleWall>());
                }
            Object.DestroyImmediate(data);
        }
        finally
        {
            if (own)
            {
                SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scene, true);
            }
            else
            {
                Object.DestroyImmediate(go);
                foreach (GameObject r in scene.GetRootGameObjects())
                    if (r.name == ForestEdgeTool.WallsGroup) Object.DestroyImmediate(r);
            }
        }
    }

    [Test]
    public void Npc_StandsOnClearingAtTheEndOfAPath()
    {
        Vector2 n = ForestLayout.NpcSpot;
        Assert.IsTrue(ForestLayout.FarFromForests(n, 5f), "НПС -- на поляне");
        Assert.Less(n.y, -50f, "внизу карты, как на эскизе");
        Assert.LessOrEqual(ForestLayout.Paths.Min(p => ForestLayout.PathDistance(p, n)), 4f, "к нему ведёт тропинка");
        foreach (Vector2 f in ForestLayout.FurrySpots) Assert.Greater((f - n).magnitude, 25f, "не у зоны фурри");
    }
}
