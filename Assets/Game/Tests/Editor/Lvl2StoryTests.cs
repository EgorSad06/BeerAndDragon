using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Сюжет Lvl2 из «диалог.docx»: флаги и условия реплик, Арлекино (обида -- грамота и пинок, вечеринка -- вход в дом),
// Григорий Лепс-Линов (коврик, занятие йогой).
public class Lvl2StoryTests
{
    [SetUp] public void SetUp() => GameFlags.Clear();
    [TearDown] public void TearDown() => GameFlags.Clear();

    [Test]
    public void Flags_ConditionWithAndAndNot()
    {
        Assert.IsTrue(GameFlags.Check(""), "пустое условие -- всегда да");
        Assert.IsFalse(GameFlags.Check("a"));
        Assert.IsTrue(GameFlags.Set("a, b"));
        Assert.IsFalse(GameFlags.Set("a"), "уже стоял");
        Assert.IsTrue(GameFlags.Check("a,b"));
        Assert.IsFalse(GameFlags.Check("a,!b"));
        Assert.IsTrue(GameFlags.Check("a, !c"));
        GameFlags.Unset("b");
        Assert.IsTrue(GameFlags.Check("a,!b"));
    }

    [Test]
    public void Runner_StartsAtTheFirstMatchingCondition_AndSetsFlagsOnShow()
    {
        var d = ScriptableObject.CreateInstance<Dialogue>();
        try
        {
            d.lines.Add(new Dialogue.Line { id = "angry", text = "!", condition = "mad" });
            d.lines.Add(new Dialogue.Line { id = "1", text = "hi", next = "2" });
            d.lines.Add(new Dialogue.Line { id = "2", text = "bye", setFlag = "met" });
            var r = new DialogueRunner(d);
            Assert.AreEqual("1", r.Current.id, "условие не выполнено -- первая без условия");
            Assert.IsFalse(GameFlags.Has("met"));
            r.Advance();
            Assert.IsTrue(GameFlags.Has("met"), "реплика показана -- флаг поставлен");
            GameFlags.Set("mad");
            Assert.AreEqual("angry", new DialogueRunner(d).Current.id);
        }
        finally { Object.DestroyImmediate(d); }
    }

    // Все реплики достижимы из начала и из реплик с условием; разговор можно закончить
    static void AssertWellFormed(Dialogue d)
    {
        Assert.IsEmpty(d.BrokenLinks(), "все переходы ведут к репликам");
        var seen = new HashSet<string>();
        var todo = new Stack<string>();
        foreach (Dialogue.Line l in d.lines)
            if (!string.IsNullOrEmpty(l.condition)) todo.Push(l.id);
        GameFlags.Clear();
        todo.Push(d.StartLine().id);
        bool canEnd = false;
        while (todo.Count > 0)
        {
            Dialogue.Line l = d.Find(todo.Pop());
            if (l == null || !seen.Add(l.id)) continue;
            Assert.IsFalse(string.IsNullOrWhiteSpace(l.text), l.id + ": есть текст");
            if (l.choices.Count == 0)
            {
                if (string.IsNullOrEmpty(l.next)) canEnd = true; else todo.Push(l.next);
            }
            foreach (Dialogue.Choice c in l.choices) todo.Push(c.next);
        }
        Assert.AreEqual(d.lines.Count, seen.Count, "все реплики достижимы");
        Assert.IsTrue(canEnd);
    }

    static string Choice(Dialogue d, string id, string startsWith)
    {
        foreach (Dialogue.Choice c in d.Find(id).choices)
            if (c.text.StartsWith(startsWith)) return c.next;
        Assert.Fail(id + ": нет ответа «" + startsWith + "»");
        return null;
    }

    [Test]
    public void Harlequin_FromTheDocument_InsultGivesTheCertificate_FriendsOpenTheParty()
    {
        var d = ScriptableObject.CreateInstance<Dialogue>();
        try
        {
            Level2Tool.FillHarlequinDialogue(d);
            Assert.AreEqual("Арлекино", d.speaker);
            AssertWellFormed(d);
            Assert.AreEqual("1", d.StartLine().id, "первая встреча -- приглашение на вечеринку");
            Assert.AreEqual("4", Choice(d, "2", "Ну и где они"), "«где они?» -- «они вон там»");
            Assert.AreEqual("3", Choice(d, "2", "А они нам точно нужны"), "«точно нужны?» -- «на что ты намекаешь»");
            Assert.AreEqual("7", Choice(d, "5", "«МАТЬ МОЮ"), "ответная грубость -- «НА БУМАГУ»");
            Assert.AreEqual("end", Choice(d, "1", "Откажусь"));
            Assert.AreEqual(Level2Tool.YogaShotId, d.Find("4").cameraShot, "камера -- на друзей на йоге");
            Assert.AreEqual(HarlequinMood.Asked, d.Find("4").setFlag);
            Assert.AreEqual(HarlequinMood.Insulted, d.Find("7").setFlag, "«НА БУМАГУ» -- обиделся");

            GameFlags.Set(HarlequinMood.Asked);
            Assert.AreEqual("4", d.StartLine().id, "уже согласился -- сразу «они вон там»");
            GameFlags.Set(HarlequinMood.FriendsFree);
            Assert.AreEqual("party", d.StartLine().id, "друзья освободились -- «Заходи скорее»");
            Assert.AreEqual(HarlequinMood.Party, d.Find("party").setFlag);
            GameFlags.Set(HarlequinMood.Insulted);
            Assert.AreEqual("yell", d.StartLine().id, "обиделся -- орёт, даже если друзья свободны");
            StringAssert.Contains("ПШЁЛ ОТСЮДА", d.Find("yell").text);
        }
        finally { Object.DestroyImmediate(d); }
    }

    [Test]
    public void YogaMaster_FromTheDocument_MatThenWaitThenGoodbye()
    {
        var d = ScriptableObject.CreateInstance<Dialogue>();
        try
        {
            Level2Tool.FillYogaLemonDialogue(d);
            Assert.AreEqual("Григорий Лепс-Линов", d.speaker);
            AssertWellFormed(d);
            Assert.AreEqual("1", d.StartLine().id);
            Assert.AreEqual("3", Choice(d, "2", "Звучит"));
            Assert.AreEqual("4", Choice(d, "2", "Спасибо за предложение"), "про кентов Арлекино -- «они в медитации»");
            Assert.AreEqual("end", Choice(d, "2", "Я подумаю"));
            Assert.AreEqual("3", Choice(d, "6", "Ну давай"));
            Dialogue.Line l3 = d.Find("3");
            Assert.AreEqual(Level2Tool.YogaMatShotId, l3.cameraShot, "камера -- на пустой коврик");
            Assert.AreEqual(YogaClass.MatReady, l3.setFlag, "коврик становится активным");
            Assert.IsTrue(string.IsNullOrEmpty(l3.next) && l3.choices.Count == 0, "после 3-й разговор кончается");
            GameFlags.Set(YogaClass.MatReady);
            Assert.AreEqual("Жду тебя на коврике.", d.StartLine().text);
            GameFlags.Set(YogaClass.Done);
            Assert.AreEqual("done", d.StartLine().id, "занятие прошло -- прощается");
        }
        finally { Object.DestroyImmediate(d); }
    }

    [Test]
    public void Harlequin_KicksOnTheSixthTry_AwayFromTheHouse()
    {
        Assert.IsFalse(HarlequinMood.ShouldKick(5, 5), "5 раз -- только орёт");
        Assert.IsTrue(HarlequinMood.ShouldKick(6, 5), "больше 5 -- пинок");
        Vector3 house = new Vector3(-55f, 2f, 22f), player = new Vector3(-50f, 2f, 22f);
        Vector3 t = HarlequinMood.KickTarget(house, player, 9f);
        Assert.AreEqual(9f, Vector3.Distance(player, t), 1e-4f);
        Assert.Greater(Vector3.Distance(house, t), Vector3.Distance(house, player), "от дома, не к нему");
        Assert.AreEqual(player.y, t.y, 1e-4f, "по горизонтали");
        Assert.AreNotEqual(HarlequinMood.PartyColor(1f, 0, 0.35f), HarlequinMood.PartyColor(1f, 1, 0.35f), "окна разного цвета");
    }

    [Test]
    public void YogaGivesTenHealth()
    {
        var go = new GameObject("player");
        try
        {
            var hp = go.AddComponent<PlayerHealth>();
            hp.Heal(70f);   // в EditMode Awake не зовётся -- здоровье с нуля
            Assert.AreEqual(110f, YogaClass.AddHealth(hp, 10f));
            Assert.AreEqual(110f, hp.maxHealth);
            Assert.AreEqual(80f, hp.Health, 1e-4f, "и подлечил на 10");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void Harlequin_Talks_UntilInsulted_ThenFiveYells_ThenAKick()
    {
        var go = new GameObject("harlequin");
        try
        {
            var npc = go.AddComponent<DialogueNpc>();
            var mood = go.AddComponent<HarlequinMood>();
            Assert.IsFalse(mood.OnTalk(npc), "не обижен -- обычный разговор");
            GameFlags.Set(HarlequinMood.Insulted);
            for (int i = 1; i <= mood.kickAfter; i++)
                Assert.IsFalse(mood.OnTalk(npc), i + "-я попытка -- окно с «ПШЁЛ ОТСЮДА»");
            Assert.AreEqual(mood.kickAfter, mood.Attempts);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void HouseEntrance_OpensAfterYoga_NotForTheInsulter()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            var e = go.AddComponent<SceneEntrance>();
            Assert.IsTrue(e.Open, "без условия -- открыт всегда");
            e.requiredFlag = Level2Tool.HouseDoorCondition;
            Assert.IsFalse(e.Open, "до занятия йогой -- закрыт");
            GameFlags.Set(YogaClass.Done);
            Assert.IsTrue(e.Open, "после йоги -- дверь появилась");
            GameFlags.Set(HarlequinMood.Insulted);
            Assert.IsFalse(e.Open, "обидел Арлекино -- не пустит");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void PlayerMat_AwayFromTheClass_FreeOfFriends_InsideTheArea()
    {
        Vector3 m = Level2Tool.PlayerMatSpot, lemon = Level2Tool.YogaLemonSpot;
        Assert.AreEqual(0f, m.y, 1e-4f, "на земле");
        float d = Vector2.Distance(new Vector2(m.x, m.z), new Vector2(lemon.x, lemon.z));
        Assert.IsTrue(d > 6f && d < 12f, "в стороне от мастера, но недалеко (" + d + ")");
        // от мастера к коврику -- прочь от класса: камера мини-игры (между мастером и ковриком) не видит класс за рыцарем
        Vector3 away = m - lemon, toClass = Level2Tool.YogaCenter - lemon;
        Assert.Less(Vector3.Dot(new Vector3(away.x, 0f, away.z).normalized, new Vector3(toClass.x, 0f, toClass.z).normalized), -0.3f);
        Rect a = Level2Tool.Area;
        Assert.Greater(Mathf.Min(m.x - a.xMin, m.z - a.yMin), Level2Tool.EdgeFade + 3f, "у края не туманит");
        for (int r = 0; r < Level2Tool.YogaRows.Length; r++)
            for (int i = 0; i < Level2Tool.YogaRows[r].Length; i++)
            {
                Vector3 seat = Level2Tool.YogaSeatSpot(r, i, Level2Tool.YogaRows[r].Length);
                Assert.Greater(Mathf.Abs(seat.z - m.z), 2f, "не на чужом коврике");
            }
        Assert.IsTrue(Level2Tool.Area.Contains(new Vector2(m.x, m.z)));

        var go = new GameObject("yoga");
        var mat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            mat.transform.position = m;
            mat.transform.localScale = new Vector3(0.95f, 0.03f, 1.9f);
            var y = go.AddComponent<YogaClass>();
            y.mat = mat.transform;
            Assert.IsTrue(y.OnMat(m + new Vector3(0.2f, 0.9f, 0.5f)), "стоит на коврике");
            Assert.IsFalse(y.OnMat(m + new Vector3(1.5f, 0.9f, 0f)), "рядом -- не на коврике");
            Assert.IsFalse(y.MatActive, "пока мастер не позвал -- коврик не горит");
            GameFlags.Set(YogaClass.MatReady);
            Assert.IsTrue(y.MatActive);
            GameFlags.Set(YogaClass.Done);
            Assert.IsFalse(y.MatActive, "занятие прошло -- гаснет");
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(mat); }
    }
}
