using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

// Lvl2, класс йоги: друзья Арлекино держат позы (YogaFriend.Evaluate), на E показывают надпись вместо разговора,
// откликается ближайший; раскладка класса в отмеченном углу уровня, Лимон -- вне досягаемости друзей.
public class YogaClassTests
{
    readonly List<GameObject> made = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject g in made) Object.DestroyImmediate(g);
        made.Clear();
        ScreenCaption c = Object.FindFirstObjectByType<ScreenCaption>();
        if (c != null) Object.DestroyImmediate(c.gameObject);
    }

    YogaFriend Friend(string name, Vector3 at)
    {
        var go = new GameObject(name);
        made.Add(go);
        go.transform.position = at;
        return go.AddComponent<YogaFriend>();
    }

    [Test]
    public void Poses_Headstand_Levitate_SideBend_Twist_Reach()
    {
        for (float t = 0f; t < 20f; t += 0.37f)
        {
            YogaFriend.Evaluate(YogaFriend.Pose.Headstand, t, 0f, out float a, out bool flip, out Vector2 k, out float lift);
            Assert.IsTrue(flip, "на голове -- вверх ногами");
            Assert.LessOrEqual(Mathf.Abs(a), 2.5f + 1e-4f, "чуть шатается");
            Assert.AreEqual(0f, lift);

            YogaFriend.Evaluate(YogaFriend.Pose.Levitate, t, 1f, out a, out flip, out k, out lift);
            Assert.IsFalse(flip);
            Assert.That(lift, Is.InRange(0.22f, 0.48f), "парит над ковриком");

            YogaFriend.Evaluate(YogaFriend.Pose.SideBend, t, 0f, out a, out flip, out k, out lift);
            Assert.LessOrEqual(Mathf.Abs(a), 16f + 1e-4f);

            YogaFriend.Evaluate(YogaFriend.Pose.Twist, t, 0f, out a, out flip, out k, out lift);
            Assert.That(k.x, Is.InRange(0.58f, 1.03f), "скручивается -- уже, но не в ниточку");

            YogaFriend.Evaluate(YogaFriend.Pose.Reach, t, 0f, out a, out flip, out k, out lift);
            Assert.That(k.y, Is.InRange(0.97f, 1.15f), "тянется вверх");
            Assert.LessOrEqual(k.x, 1f + 1e-4f);
        }
        YogaFriend.Evaluate(YogaFriend.Pose.SideBend, 9f / 4f, 0f, out float right, out _, out _, out _);
        YogaFriend.Evaluate(YogaFriend.Pose.SideBend, 9f * 3f / 4f, 0f, out float left, out _, out _, out _);
        Assert.AreEqual(16f, right, 1e-3f, "наклон в одну сторону");
        Assert.AreEqual(-16f, left, 1e-3f, "и в другую");
    }

    [Test]
    public void Breathing_IsTheSameForTheWholeClass()
    {
        for (float t = 0f; t < 12f; t += 0.5f)
        {
            YogaFriend.Evaluate(YogaFriend.Pose.Breathe, t, 0f, out _, out _, out Vector2 a, out _);
            YogaFriend.Evaluate(YogaFriend.Pose.Breathe, t, 7.7f, out _, out _, out Vector2 b, out _);
            Assert.AreEqual(a, b, "дышат в такт, phase не сдвигает дыхание");
            Assert.That(a.y, Is.InRange(0.96f, 1.04f));
        }
        YogaFriend.Evaluate(YogaFriend.Pose.Breathe, YogaFriend.BreathPeriod * 0.25f, 0f, out _, out _, out Vector2 inhale, out _);
        YogaFriend.Evaluate(YogaFriend.Pose.Breathe, YogaFriend.BreathPeriod * 0.75f, 0f, out _, out _, out Vector2 exhale, out _);
        Assert.Greater(inhale.y, exhale.y, "вдох -- выше, выдох -- ниже");
    }

    [Test]
    public void Nearest_ReachableFriendAnswers()
    {
        YogaFriend near = Friend("near", new Vector3(1f, 0f, 0f));
        YogaFriend far = Friend("far", new Vector3(0f, 5f, 2f));        // высота не в счёт, только по земле
        YogaFriend busy = Friend("busy", new Vector3(0.5f, 0f, 0f));
        var all = new List<YogaFriend> { far, near, busy, null };
        Assert.AreSame(near, YogaFriend.Nearest(all, Vector3.zero, f => f != busy), "ближайший из достижимых");
        Assert.AreSame(busy, YogaFriend.Nearest(all, Vector3.zero, f => true));
        Assert.AreSame(far, YogaFriend.Nearest(all, new Vector3(0f, 0f, 3f), f => true));
        Assert.IsNull(YogaFriend.Nearest(all, Vector3.zero, f => false), "никого рядом -- никто не откликается");
    }

    [Test]
    public void Talk_ShowsTheCaption_NotADialogue()
    {
        YogaFriend f = Friend("friend", Vector3.zero);
        Assert.AreEqual("Невозможно отвлечь от глубокой йоги", YogaFriend.BusyText);
        Assert.AreEqual(YogaFriend.BusyText, f.busyText);
        f.Talk();
        Assert.AreEqual(1, f.Refusals);
        Assert.IsFalse(DialogueBox.IsOpen, "разговор не открывается");
        ScreenCaption c = Object.FindFirstObjectByType<ScreenCaption>();
        Assert.IsNotNull(c, "надпись на экране");
        Assert.AreEqual(YogaFriend.BusyText, c.GetComponentInChildren<Text>().text);
        Assert.IsNull(f.GetComponent<DialogueNpc>());
    }

    [Test]
    public void Layout_InTheMarkedCorner_LemonInFront_OutOfFriendsReach()
    {
        Rect corner = Rect.MinMaxRect(-72f, -74f, -44f, -44f);          // угол (-X, -Z) уменьшенной площадки, по скриншоту Scene
        float friendReach = Friend("probe", Vector3.zero).talkDistance;
        var names = new HashSet<string>();
        float nearestToLemon = float.MaxValue;
        Vector3 lemon = Level2Tool.YogaLemonSpot;
        var spots = new List<Vector3>();
        for (int r = 0; r < Level2Tool.YogaRows.Length; r++)
            for (int i = 0; i < Level2Tool.YogaRows[r].Length; i++)
            {
                Level2Tool.YogaSeat s = Level2Tool.YogaRows[r][i];
                Assert.IsTrue(names.Add(s.name), "каждый друг -- один раз: " + s.name);
                Vector3 p = Level2Tool.YogaSeatSpot(r, i, Level2Tool.YogaRows[r].Length);
                Assert.IsTrue(corner.Contains(new Vector2(p.x, p.z)), s.name + " -- в отмеченном месте: " + p);
                Assert.Greater(p.z, lemon.z, "Лимон -- перед классом (со стороны -Z)");
                foreach (Vector3 q in spots) Assert.GreaterOrEqual(Vector3.Distance(p, q), 2.5f, "между ковриками можно пройти");
                spots.Add(p);
                nearestToLemon = Mathf.Min(nearestToLemon, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(lemon.x, lemon.z)));
            }
        Assert.GreaterOrEqual(names.Count, 15, "друзей много -- целый класс");
        Assert.IsTrue(corner.Contains(new Vector2(lemon.x, lemon.z)), "Лимон -- там же");
        Assert.Greater(nearestToLemon, friendReach + Level2Tool.YogaLemonTalk,
            "там, где можно заговорить с Лимоном, друзья не откликаются (и наоборот)");
        Rect inner = Level2Tool.Area;
        inner.min += Vector2.one * Level2Tool.EdgeFade;
        inner.max -= Vector2.one * Level2Tool.EdgeFade;
        Assert.IsTrue(inner.Contains(new Vector2(lemon.x, lemon.z - 2f)), "не в краевом тумане");
    }
}
