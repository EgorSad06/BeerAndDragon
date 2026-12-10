using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BoomboxMazeTests
{
    [Test]
    public void Maze_IsTheSketch_17x17_EntranceLeft_ExitRight()
    {
        Assert.AreEqual(17, BoomboxLevelTool.Maze.Length);
        foreach (string r in BoomboxLevelTool.Maze) Assert.AreEqual(17, r.Length);
        Assert.AreEqual(new Vector2Int(1, 0), BoomboxLevelTool.Entrance, "вход -- слева вверху картинки");
        Assert.AreEqual(new Vector2Int(15, 16), BoomboxLevelTool.Exit, "выход -- справа внизу");
        Assert.AreEqual(Vector3.zero, BoomboxLevelTool.Center(BoomboxLevelTool.Entrance) - new Vector3(0f, 0f, 6f), "вход -- прямо перед точкой появления");
    }

    [Test]
    public void Maze_EverythingReachable_ExitAndButtonFar()
    {
        var d = BoomboxLevelTool.Distances(BoomboxLevelTool.Entrance);
        int open = 0;
        foreach (string r in BoomboxLevelTool.Maze) foreach (char ch in r) if (ch == '.') open++;
        Assert.AreEqual(open, d.Count, "в лабиринте нет отрезанных кусков");
        Assert.IsTrue(d.ContainsKey(BoomboxLevelTool.Exit));
        Vector2Int b = BoomboxLevelTool.ButtonCell;
        Assert.AreEqual(1, BoomboxLevelTool.OpenNeighbours(b), "кнопка -- в тупике");
        Assert.Greater(d[b], d[BoomboxLevelTool.Exit], "до кнопки дальше, чем до двери -- придётся побегать");
    }

    [Test]
    public void Censors_AlongTheWay_NotOnTheButton()
    {
        List<Vector2Int> z = BoomboxLevelTool.ZoneCells();
        Assert.AreEqual(BoomboxLevelTool.ZoneSteps.Length, z.Count);
        var d = BoomboxLevelTool.Distances(BoomboxLevelTool.Entrance);
        foreach (Vector2Int c in z)
        {
            Assert.IsTrue(BoomboxLevelTool.Open(c));
            Assert.AreNotEqual(BoomboxLevelTool.ButtonCell, c);
            Assert.GreaterOrEqual(d[c], 5, "не у самого входа");
        }
    }

    [Test]
    public void Loot_LotsOfEverything_InsideCorridors()
    {
        var count = new Dictionary<string, int>();
        foreach (var (prefab, pos) in BoomboxLevelTool.Loot())
        {
            count[prefab] = count.TryGetValue(prefab, out int n) ? n + 1 : 1;
            Vector2Int c = new Vector2Int(Mathf.RoundToInt((pos.x - BoomboxLevelTool.Origin.x) / BoomboxLevelTool.Cell),
                                          Mathf.RoundToInt((pos.z - BoomboxLevelTool.Origin.z) / BoomboxLevelTool.Cell));
            Assert.IsTrue(BoomboxLevelTool.Open(c), prefab + " в стене: " + pos);
        }
        Assert.GreaterOrEqual(count["Pickup_Ammo"], 8, "патронов");
        Assert.GreaterOrEqual(count["Pickup_Whiskey"], 4, "виски");
        Assert.GreaterOrEqual(count["Pickup_Monster"], 5, "энергосов");
        Assert.GreaterOrEqual(count["Pickup_Cigarettes"], 5, "сигарет");
    }

    [Test]
    public void Nav_FollowsCorridors_NotThroughWalls()
    {
        var go = new GameObject("nav");
        try
        {
            var nav = go.AddComponent<MazeNav>();
            nav.rows = BoomboxLevelTool.Maze;
            nav.cell = BoomboxLevelTool.Cell;
            nav.origin = BoomboxLevelTool.Origin;
            // из верхнего коридора вниз, в соседний ход
            List<Vector2Int> p = nav.Path(new Vector2Int(1, 2), new Vector2Int(3, 1));
            Assert.Greater(p.Count, 0);
            Vector2Int prev = new Vector2Int(1, 2);
            foreach (Vector2Int c in p)
            {
                Assert.IsTrue(nav.Open(c), "путь только по проходам");
                Assert.AreEqual(1, Mathf.Abs(c.x - prev.x) + Mathf.Abs(c.y - prev.y), "по соседним клеткам");
                prev = c;
            }
            Vector3 a = nav.Center(new Vector2Int(1, 2)), b = nav.Center(new Vector2Int(3, 1));
            Vector3 w = nav.Waypoint(a, b, out int cells);
            Assert.AreEqual(p.Count, cells);
            Assert.AreEqual(nav.Center(p[0]).x, w.x, 1e-3f);
            Assert.AreEqual(nav.Center(p[0]).z, w.z, 1e-3f);
            nav.Waypoint(a, nav.Center(new Vector2Int(0, 0)), out int none);
            Assert.AreEqual(int.MaxValue, none, "в стену не идёт");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void Censor_HasItsPictureAndSounds()
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(BoomboxLevelTool.CensorTex));
        foreach (string f in new[] { "censor_death.mp3", "censor_attack.mp3", "call_tsar.mp3" })
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(BoomboxLevelTool.SoundDir + f), f);
    }
}
