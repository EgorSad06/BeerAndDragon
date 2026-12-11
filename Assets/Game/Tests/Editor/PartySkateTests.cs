using NUnit.Framework;
using UnityEngine;

// Lvl2, вечеринка у Арлекино (HarlequinParty) и вызов скейта из тучки (SkateSummoner, SkateCloud):
// пропуск зажатым пробелом, камера по кругу на всех гостей, рыцарь меняет движения, комната -- под землёй внутри уровня.
public class PartySkateTests
{
    [Test]
    public void Skip_FillsWhileHeld_DrainsFasterWhenReleased()
    {
        float h = 0f;
        for (int i = 0; i < 10; i++) h = HarlequinParty.HoldStep(h, true, 0.1f, 2f);
        Assert.AreEqual(1f, h, 1e-4f, "секунду держал -- половина");
        for (int i = 0; i < 30; i++) h = HarlequinParty.HoldStep(h, true, 0.1f, 2f);
        Assert.AreEqual(2f, h, 1e-4f, "дальше полного не копится");
        h = HarlequinParty.HoldStep(h, false, 0.5f, 2f);
        Assert.AreEqual(1f, h, 1e-4f, "отпустил -- сходит вдвое быстрее");
        h = HarlequinParty.HoldStep(h, false, 5f, 2f);
        Assert.AreEqual(0f, h, "и не уходит в минус");
    }

    [Test]
    public void Camera_VisitsEveryone_InTurn()
    {
        Assert.AreEqual(0, HarlequinParty.FocusIndex(0f, 2.6f, 5));
        Assert.AreEqual(0, HarlequinParty.FocusIndex(2.5f, 2.6f, 5));
        Assert.AreEqual(1, HarlequinParty.FocusIndex(2.7f, 2.6f, 5));
        Assert.AreEqual(4, HarlequinParty.FocusIndex(2.6f * 4.5f, 2.6f, 5));
        Assert.AreEqual(0, HarlequinParty.FocusIndex(2.6f * 5.5f, 2.6f, 5), "по кругу");
        Assert.AreEqual(0, HarlequinParty.FocusIndex(3f, 2.6f, 0), "без гостей -- не падает");
        Assert.AreEqual(0, HarlequinParty.FocusIndex(-1f, 2.6f, 5));
    }

    [Test]
    public void Camera_KnightInFront_GuestBehindHim()
    {
        Vector3 c = new Vector3(10f, -60f, 5f), orbit = c + new Vector3(2.3f, 2.1f, 0f);
        Assert.AreEqual(orbit, HarlequinParty.GuestView(c, c, orbit, 1f, 0.45f), "рыцарь в центре -- с орбиты");
        Assert.AreEqual(c + Vector3.up * 1.1f, HarlequinParty.LookPoint(c, c), "и смотрим на него");
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f;
            Vector3 g = c + new Vector3(Mathf.Sin(a) * 3.4f, 0f, Mathf.Cos(a) * 2.7f);
            Vector3 v = HarlequinParty.GuestView(c, g, orbit, i, 0.45f);
            Vector3 fromC = new Vector3(v.x - c.x, 0f, v.z - c.z), toG = new Vector3(g.x - c.x, 0f, g.z - c.z);
            Assert.IsTrue(fromC.magnitude > 1.5f && fromC.magnitude < 2.4f, "внутри кольца гостей, не в рыцаре: " + fromC.magnitude);
            Assert.Less(Vector3.Dot(fromC.normalized, toG.normalized), -0.8f, "с другой стороны от гостя: рыцарь между ними");
            Assert.IsTrue(v.y - c.y > 1.3f && v.y - c.y < 2.2f, "примерно на уровне глаз");
            Vector3 look = HarlequinParty.LookPoint(c, g) - v, toKnight = c + Vector3.up - v;
            Assert.Greater(Vector3.Dot(look.normalized, toKnight.normalized), 0.9f, "рыцарь в кадре");
        }
    }

    [Test]
    public void Camera_SwitchesSides_AroundTheKnight_NotThroughHim()
    {
        Vector3 c = new Vector3(3f, -60f, 1f), from = c + new Vector3(2f, 1.6f, 0f), to = c + new Vector3(-2f, 1.6f, 0.01f);
        Vector3 p = from;
        for (int i = 0; i < 200; i++)
        {
            p = HarlequinParty.ArcStep(c, p, to, 0.05f);
            Assert.Greater(new Vector2(p.x - c.x, p.z - c.z).magnitude, 1.9f, "облетает по кругу");
        }
        Assert.Less(Vector3.Distance(p, to), 0.05f, "и прилетает");
        Assert.Less(Vector3.Distance(to, HarlequinParty.ArcStep(c, from, to, 1f)), 1e-3f);
    }

    [Test]
    public void Knight_ClockFollowsTheSong()
    {
        var go = new GameObject("party");
        try
        {
            var p = go.AddComponent<HarlequinParty>();
            Assert.AreEqual(128f, p.Bpm, "без трека -- темп заглушки");
            Assert.AreEqual(8f * 60f / 128f, p.FocusEvery, 1e-4f, "камера переводит взгляд раз в два такта");
            p.music = AudioClip.Create("song", 44100, 1, 44100, false);
            Assert.AreEqual(p.musicBpm, p.Bpm, "с треком -- его темп");
            Object.DestroyImmediate(p.music);
        }
        finally { Object.DestroyImmediate(go); }
        Assert.AreEqual(165f, Level2Tool.PartyMusicBpm, "«Toc toc» -- 165 BPM");
        Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(Level2Tool.PartyMusic), "трек в проекте");
    }

    [Test]
    public void PlaceholderBeat_IsALoopOfTwoBars()
    {
        AudioClip c = HarlequinParty.PlaceholderBeat();   // общий на всех, не удаляем
        Assert.IsNotNull(c);
        Assert.AreEqual(2f * 4f * 60f / 128f, c.length, 0.02f, "два такта на 128 BPM");
        Assert.AreSame(c, HarlequinParty.PlaceholderBeat(), "собирается один раз");
    }

    [Test]
    public void Knight_ChangesMovesEveryTwoBars_AllThirteen_NoRepeats()
    {
        const float bpm = 165f, bars2 = 60f / bpm * KnightAnimator.DanceMoveBeats;
        Assert.AreEqual(13, KnightAnimator.DanceMoveCount);
        Assert.AreEqual(KnightAnimator.DanceMove(0f, bpm), KnightAnimator.DanceMove(bars2 * 0.95f, bpm), "два такта -- одно движение");
        Assert.AreEqual(0, KnightAnimator.DanceMove(-1f, bpm), "до первой доли -- как в начале");
        int prev = -1;
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < KnightAnimator.DanceMoveCount * 4; i++)
        {
            int m = KnightAnimator.DanceMove(bars2 * (i + 0.5f), bpm);
            Assert.IsTrue(m >= 0 && m < KnightAnimator.DanceMoveCount);
            Assert.AreNotEqual(prev, m, "подряд одно и то же не танцует (" + i + ")");
            if (i < KnightAnimator.DanceMoveCount) seen.Add(m);
            prev = m;
        }
        Assert.AreEqual(KnightAnimator.DanceMoveCount, seen.Count, "за круг -- все движения");
        Assert.AreNotEqual(KnightAnimator.DanceMove(bars2 * 0.5f, bpm), KnightAnimator.DanceMove(bars2 * (KnightAnimator.DanceMoveCount + 0.5f), bpm),
            "следующий круг начинается с другого");
    }

    [Test]
    public void Guests_HopToTheBeat_WithinTheirHeight()
    {
        float max = 0f;
        for (float t = 0f; t < 4f; t += 0.01f)
        {
            float y = PartyDancer.Hop(t, 128f, 0.25f);
            Assert.IsTrue(y >= 0f && y <= 0.25f + 1e-4f);
            max = Mathf.Max(max, y);
        }
        Assert.Greater(max, 0.24f, "подпрыгивают в полную высоту");
        Assert.AreEqual(0f, PartyDancer.Hop(0f, 128f, 0.25f), 1e-4f, "на долю -- на земле");
    }

    [Test]
    public void Skate_LandsInFrontAndToTheRight()
    {
        Vector3 p = new Vector3(5f, 1f, -3f);
        Vector3 at = SkateSummoner.SpawnPoint(p, new Vector3(0f, -0.8f, 1f), 1.8f, 0.9f);
        Assert.AreEqual(1f, at.y, 1e-4f, "взгляд вниз не роняет точку под землю");
        Assert.AreEqual(5.9f, at.x, 1e-4f, "правее");
        Assert.AreEqual(-1.2f, at.z, 1e-4f, "впереди");
        Vector3 up = SkateSummoner.SpawnPoint(p, Vector3.up, 1.8f, 0f);
        Assert.AreEqual(p + Vector3.forward * 1.8f, up, "смотрит строго вверх -- всё равно куда-то вперёд");
    }

    [Test]
    public void Cloud_PuffsUp_Holds_ThenVanishes()
    {
        const float grow = 0.25f, hold = 0.7f, shrink = 0.4f;
        Assert.AreEqual(0f, SkateCloud.Scale(0f, grow, hold, shrink), 1e-4f);
        Assert.Greater(SkateCloud.Scale(grow, grow, hold, shrink), 1f, "раздулась с перебором");
        Assert.AreEqual(1f, SkateCloud.Scale(grow + hold * 0.9f, grow, hold, shrink), 1e-3f, "висит");
        Assert.AreEqual(0.5f, SkateCloud.Scale(grow + hold + shrink * 0.5f, grow, hold, shrink), 1e-3f);
        Assert.AreEqual(0f, SkateCloud.Scale(grow + hold + shrink + 1f, grow, hold, shrink), "растаяла");
        Assert.GreaterOrEqual(SkateCloud.Layout.Length, 5, "тучка из нескольких клубков");
    }

    [Test]
    public void SkateLocked_UntilTheParty()
    {
        GameFlags.Clear();
        try
        {
            Assert.IsFalse(SkateSummoner.Unlocked);
            GameFlags.Set(SkateSummoner.UnlockFlag);
            Assert.IsTrue(SkateSummoner.Unlocked);
        }
        finally { GameFlags.Clear(); }
    }

    [Test]
    public void Room_IsUnderTheHill_InsideTheArea_GuestsInside()
    {
        Vector3 o = Level2Tool.RoomOrigin;
        Rect a = Level2Tool.Area;
        Assert.Less(o.y + Level2Tool.RoomH, -20f, "глубоко под землёй -- снаружи не видно");
        Assert.IsTrue(a.Contains(new Vector2(o.x - Level2Tool.RoomW * 0.5f, o.z - Level2Tool.RoomD * 0.5f))
                      && a.Contains(new Vector2(o.x + Level2Tool.RoomW * 0.5f, o.z + Level2Tool.RoomD * 0.5f)),
            "внутри площадки: краевой туман не возвращает игрока");
        int count = Level2Tool.PartyGuests.Length + 1;
        for (int i = 0; i < count; i++)
        {
            Vector3 g = Level2Tool.GuestSpot(i, count) - o;
            Assert.Less(Mathf.Abs(g.x), Level2Tool.RoomW * 0.5f - 1f, "гость " + i + " в комнате");
            Assert.Less(Mathf.Abs(g.z), Level2Tool.RoomD * 0.5f - 1f, "гость " + i + " в комнате");
            Assert.Greater(new Vector2(g.x, g.z).magnitude, 2f, "и не толпится на рыцаре в центре");
        }
        Assert.Greater(Level2Tool.GuestSpot(0, count).z, o.z, "Арлекино -- у задней стены");
    }
}
