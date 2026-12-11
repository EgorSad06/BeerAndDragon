using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class PigBossTests
{
    static List<PigRhythm.Note> Notes(params (float t, int lane)[] n)
    {
        var list = new List<PigRhythm.Note>();
        foreach (var (t, lane) in n) list.Add(new PigRhythm.Note(t, lane));
        return list;
    }

    [Test]
    public void Judge_Windows()
    {
        Assert.AreEqual(PigRhythm.Grade.Perfect, PigRhythm.Judge(0.03f));
        Assert.AreEqual(PigRhythm.Grade.Great, PigRhythm.Judge(-0.08f));
        Assert.AreEqual(PigRhythm.Grade.Good, PigRhythm.Judge(0.14f));
        Assert.AreEqual(PigRhythm.Grade.None, PigRhythm.Judge(0.2f));
        Assert.Greater(PigRhythm.Power(PigRhythm.Grade.Perfect), PigRhythm.Power(PigRhythm.Grade.Great));
        Assert.Greater(PigRhythm.Power(PigRhythm.Grade.Great), PigRhythm.Power(PigRhythm.Grade.Good));
    }

    [Test]
    public void Press_RightLaneHits_WrongLaneOrEarlyDoesNothing()
    {
        var r = new PigRhythm(Notes((1f, 0), (1.5f, 2), (2f, 3)));
        Assert.AreEqual(PigRhythm.Grade.None, r.Press(1, 1f, out _), "не та дорожка");
        Assert.AreEqual(PigRhythm.Grade.None, r.Press(0, 0.5f, out _), "слишком рано");
        Assert.AreEqual(PigRhythm.Grade.Perfect, r.Press(0, 1.02f, out int i));
        Assert.AreEqual(0, i);
        Assert.AreEqual(PigRhythm.Grade.None, r.Press(0, 1.03f, out _), "нота уже сыграна");
        Assert.AreEqual(1, r.Combo);
        Assert.AreEqual(PigRhythm.Grade.Great, r.Press(2, 1.58f, out _));
        Assert.AreEqual(2, r.Combo);
        Assert.Greater(r.Score, 0);
    }

    [Test]
    public void Tick_MissedNotesBreakCombo()
    {
        var r = new PigRhythm(Notes((1f, 0), (1.2f, 1), (3f, 2)));
        r.Press(0, 1f, out _);
        Assert.AreEqual(0, r.Tick(1.3f), "окно второй ещё не кончилось");
        Assert.AreEqual(1, r.Tick(1.4f));
        Assert.AreEqual(0, r.Combo);
        Assert.AreEqual(PigRhythm.Grade.Miss, r.Last);
        Assert.AreEqual(1, r.Remaining);
        Assert.AreEqual(1, r.Tick(5f));
        Assert.IsTrue(r.Finished);
        Assert.AreEqual(1, r.Hits);
        Assert.AreEqual(2, r.Misses);
    }

    // Синтетическая песня: «бочка» каждые 0.5 с (120 BPM) и тихий шум -- ноты на долях
    [Test]
    public void Detect_FindsTheBeat()
    {
        const int rate = 22050;
        float len = 20f;
        var mono = new float[(int)(rate * len)];
        var rng = new System.Random(1);
        for (int i = 0; i < mono.Length; i++) mono[i] = (float)(rng.NextDouble() - 0.5) * 0.02f;
        for (float t = 0.25f; t < len; t += 0.5f)
        {
            int s = (int)(t * rate);
            for (int k = 0; k < rate / 8 && s + k < mono.Length; k++)
                mono[s + k] += Mathf.Sin(2f * Mathf.PI * 60f * k / rate) * Mathf.Exp(-k / (rate * 0.03f)) * 0.9f;
        }
        float[] env = PigRhythm.Onsets(mono, rate, out float ft);
        Assert.AreEqual(0.5f, PigRhythm.BeatPeriod(env, ft), 0.03f, "120 ударов в минуту");
        PigRhythm.Grid(env, ft, out float period, out float phase);
        Assert.AreEqual(0.5f, period, 0.002f, "точный период");
        Assert.AreEqual(0.25f, Mathf.Repeat(phase, 0.5f), 0.04f, "доли -- где удары");
        List<PigRhythm.Note> notes = PigRhythm.Detect(mono, rate);
        Assert.Greater(notes.Count, 25, "ноты на большинстве долей");
        int onBeat = 0;
        foreach (PigRhythm.Note n in notes)
        {
            float ph = Mathf.Repeat(n.time - 0.25f, 0.5f);
            if (Mathf.Min(ph, 0.5f - ph) < 0.06f) onBeat++;
            Assert.GreaterOrEqual(n.time, 1.5f, "первые полторы секунды -- без нот");
            Assert.That(n.lane, Is.InRange(0, 3));
        }
        Assert.Greater(onBeat, notes.Count * 0.85f, "ноты -- в долю");
        var lanes = new HashSet<int>();
        foreach (PigRhythm.Note n in notes) lanes.Add(n.lane);
        Assert.AreEqual(4, lanes.Count, "все четыре дорожки в деле");
    }

    [Test]
    public void Routes_InsideTheArena_PastColumns()
    {
        foreach (Vector3[] route in BoomboxLevelTool.LocalRoutes())
        {
            Assert.AreEqual(BoomboxLevelTool.Hub, route[0], "маршрут начинается у узла");
            Assert.AreEqual(BoomboxLevelTool.Hub, route[route.Length - 1], "и кончается там же");
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 p = route[i];
                Assert.Less(Mathf.Abs(p.x), BoomboxLevelTool.ArenaHalfWidth - 1f);
                Assert.That(p.z, Is.InRange(1f, BoomboxLevelTool.ArenaDepth - 1f));
                if (p.y > 0.5f)
                {
                    Assert.Greater(Mathf.Abs(p.x) > BoomboxLevelTool.VoidHalfWidth ? 1 : (p.z < BoomboxLevelTool.VoidZ0 || p.z > BoomboxLevelTool.VoidZ1 ? 1 : 0), 0,
                                   "наверху -- только по галерее, не над атриумом");
                    Assert.AreEqual(0f, Mathf.Repeat(p.y, BoomboxLevelTool.TierHeight), 0.01f, "на уровне яруса");
                }
                if (i == 0) continue;
                Vector3 a = route[i - 1];
                if (Mathf.Abs(a.y - p.y) > 0.5f) continue;              // прыжок -- над парапетом
                foreach (Vector2 c in BoomboxLevelTool.Columns())
                    Assert.Greater(DistToSegment(c, new Vector2(a.x, a.z), new Vector2(p.x, p.z)), 1.2f, $"не через колонну {c}");
            }
        }
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    [Test]
    public void Arena_BeyondTheDoor_NotOverTheMaze()
    {
        Vector3 o = BoomboxLevelTool.ArenaOrigin;
        Vector3 door = BoomboxLevelTool.Center(BoomboxLevelTool.Exit);
        Assert.AreEqual(BoomboxLevelTool.Cell * 0.5f, Vector3.Distance(o, door), 0.01f, "вход в арену -- у края клетки выхода");
        // лабиринт целиком позади входа в арену
        Vector3 f = BoomboxLevelTool.ArenaForward;
        for (int j = 0; j < 17; j++)
            for (int i = 0; i < 17; i++)
                Assert.LessOrEqual(Vector3.Dot(BoomboxLevelTool.Center(new Vector2Int(j, i)) - o, f), -BoomboxLevelTool.Cell * 0.5f + 0.01f);
    }

    [Test]
    public void Assets_SpritesSongRpg()
    {
        foreach (string f in new[] { "svintus_boss.png", "explosion_sheet.png", "crosshair.png", "shyrdak.png", "books.png", "marble_floor.png", "skylight.png" })
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(BoomboxLevelTool.BossDir + f), f);
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(BoomboxLevelTool.SongPath), "песня босса");
        var rpg = AssetDatabase.LoadAssetAtPath<GameObject>(BoomboxLevelTool.RpgDir + "rpg7.fbx");
        Assert.IsNotNull(rpg, "РПГ-7 из .max");
        Assert.IsNotNull(rpg.transform.Find("Launcher"));
        Assert.IsNotNull(rpg.transform.Find("Rocket"));
        Bounds b = new Bounds();
        foreach (MeshFilter mf in rpg.GetComponentsInChildren<MeshFilter>()) b.Encapsulate(mf.sharedMesh.bounds);
        Assert.That(b.size.z, Is.InRange(1.1f, 1.6f), "длина с гранатой -- около метра с лишним, вдоль Z");
    }
}
