using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Диалоги: ход разговора по репликам и ответам, заглушка НПС в вышиванке, заморозка игры окном разговора.
public class DialogueTests
{
    private readonly List<Object> trash = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        if (DialogueBox.Instance != null) Object.DestroyImmediate(DialogueBox.Instance.gameObject);
        foreach (Object o in trash) if (o != null) Object.DestroyImmediate(o);
        trash.Clear();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        PlayerInputLock.Locked = false;
    }

    private Dialogue Stub()
    {
        var d = ScriptableObject.CreateInstance<Dialogue>();
        NpcSetupTool.FillStub(d);
        trash.Add(d);
        return d;
    }

    [Test]
    public void Runner_FollowsChoicesAndNext()
    {
        var r = new DialogueRunner(Stub());
        Assert.AreEqual("hello", r.Current.id, "начало -- первая реплика");
        Assert.IsTrue(r.HasChoices);
        r.Advance();
        Assert.AreEqual("hello", r.Current.id, "реплику с вариантами не пролистать");
        r.Choose(1);
        Assert.AreEqual("what", r.Current.id);
        r.Advance();
        Assert.AreEqual("what2", r.Current.id);
        r.Advance();
        Assert.AreEqual("more", r.Current.id, "после ответа -- снова выбор");
        r.Choose(5);
        Assert.AreEqual("more", r.Current.id, "несуществующий вариант не выбирается");
        Dialogue.Line ended = new Dialogue.Line();
        r.LineChanged += l => ended = l;
        r.Choose(3);
        Assert.AreEqual("bye", r.Current.id);
        r.Advance();
        Assert.IsTrue(r.Finished, "пустой next -- конец");
        Assert.IsNull(ended, "о конце сообщается событием с null");
    }

    [Test]
    public void Stub_AllLinksValidEveryLineReachableEndReachable()
    {
        Dialogue d = Stub();
        CollectionAssert.IsEmpty(d.BrokenLinks());
        var seen = new HashSet<string>();
        var stack = new Stack<string>();
        stack.Push(d.lines[0].id);
        bool canEnd = false;
        while (stack.Count > 0)
        {
            string id = stack.Pop();
            if (!seen.Add(id)) continue;
            Dialogue.Line l = d.Find(id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(l.text), id + ": есть текст");
            var next = new List<string>();
            if (l.choices.Count == 0) next.Add(l.next);
            foreach (Dialogue.Choice c in l.choices)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.text));
                next.Add(c.next);
            }
            foreach (string n in next)
                if (string.IsNullOrEmpty(n)) canEnd = true; else stack.Push(n);
        }
        Assert.AreEqual(d.lines.Count, seen.Count, "до каждой реплики можно дойти");
        Assert.IsTrue(canEnd, "разговор можно закончить");
        Assert.LessOrEqual(MaxChoices(d), 6, "вариантов не больше, чем строк в окне");
    }

    private static int MaxChoices(Dialogue d)
    {
        int m = 0;
        foreach (Dialogue.Line l in d.lines) m = Mathf.Max(m, l.choices.Count);
        return m;
    }

    [Test]
    public void Box_FreezesGameWhileOpenAndRestoresAfter()
    {
        DialogueBox box = DialogueBox.Get();
        Assert.AreSame(box, DialogueBox.Get(), "окно одно");
        box.Open(Stub(), null);
        Assert.IsTrue(DialogueBox.IsOpen);
        Assert.AreEqual(0f, Time.timeScale, "игра стоит");
        Assert.IsTrue(AudioListener.pause, "звуки игры на паузе");
        Assert.IsTrue(PlayerInputLock.Locked, "управление заблокировано");
        Assert.IsTrue(box.Typing, "реплика печатается");

        box.Choose(0);
        Assert.AreEqual("hello", box.Runner.Current.id, "пока печатается -- ответить нельзя");
        box.Next();
        Assert.IsFalse(box.Typing, "Space -- допечатать сразу");
        box.Choose(3);
        Assert.AreEqual("bye", box.Runner.Current.id);
        box.Next();
        box.Next();
        Assert.IsFalse(DialogueBox.IsOpen, "конец разговора закрывает окно");
        Assert.AreEqual(1f, Time.timeScale, "игра снова идёт");
        Assert.IsFalse(AudioListener.pause);
        Assert.IsFalse(PlayerInputLock.Locked);
    }

    [Test]
    public void Box_TextOnBlackTranslucentBacking()
    {
        DialogueBox box = DialogueBox.Get();
        box.Open(Stub(), null);
        var img = box.Backing.GetComponent<UnityEngine.UI.Image>();
        Assert.AreEqual(Color.black.r, img.color.r);
        Assert.AreEqual(0f, img.color.g);
        Assert.That(img.color.a, Is.InRange(0.45f, 0.8f), "чёрная, полупрозрачная");
        Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced, img.type, "скруглённые углы не растягиваются");
        Assert.IsNull(box.Stage.Focused, "без НПС -- взгляд не наводится");
        box.Close();
        Assert.AreEqual(0, box.MusicKept, "закрылось -- музыка как была");
    }

    [Test]
    public void Stub_TellsWhereKeyAndDoorAre()
    {
        Dialogue d = Stub();
        var r = new DialogueRunner(d);
        int ask = r.Current.choices.FindIndex(c => c.next == "key");
        Assert.GreaterOrEqual(ask, 0, "можно спросить про ключ");
        r.Choose(ask);
        Assert.AreEqual("key", r.Current.id);
        StringAssert.Contains("северо-восточн", r.Current.text, "ключ -- на северо-востоке");
        Assert.Greater(ForestLayout.KeySpot.x, 0f); Assert.Greater(ForestLayout.KeySpot.y, 0f);
        r.Advance();
        StringAssert.Contains("юго-восток", r.Current.text, "дверь -- на юго-востоке");
        Assert.Greater(ForestLayout.ExitSpot.x, 0f); Assert.Less(ForestLayout.ExitSpot.y, 0f);
        r.Advance();
        Assert.AreEqual("more", r.Current.id, "и обратно к выбору");
    }

    [Test]
    public void OldDialogue_GetsKeyLinesOnce()
    {
        Dialogue d = Stub();
        d.lines.RemoveAll(l => l.id == "key" || l.id == "key2");
        foreach (Dialogue.Line l in d.lines) l.choices.RemoveAll(c => c.next == "key");
        d.Find("hello").text = "Своя реплика";
        Assert.IsTrue(NpcSetupTool.EnsureKeyLines(d), "старый диалог дополняется");
        Assert.IsFalse(NpcSetupTool.EnsureKeyLines(d), "второй раз -- ничего");
        CollectionAssert.IsEmpty(d.BrokenLinks());
        Dialogue.Line hello = d.Find("hello");
        Assert.AreEqual("Своя реплика", hello.text, "свои правки не тронуты");
        Assert.AreEqual("key", hello.choices[hello.choices.Count - 2].next, "вопрос про ключ -- перед «Мне пора»");
        Assert.AreEqual("bye", hello.choices[hello.choices.Count - 1].next);
    }

    [Test]
    public void Scream_OneLineThenClosesItself()
    {
        DialogueBox box = DialogueBox.Get();
        box.OpenScream(null, "АААААА!", null);
        Assert.IsTrue(DialogueBox.IsOpen);
        Assert.IsTrue(box.Screaming);
        Assert.AreEqual(0f, Time.timeScale, "на время крика игра тоже стоит");
        Assert.AreEqual("АААААА!", box.Runner.Current.text);
        Assert.IsFalse(box.Runner.HasChoices, "отвечать нечего");
        box.Next();
        box.Next();
        Assert.IsFalse(DialogueBox.IsOpen);
        Assert.IsFalse(box.Screaming);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [Test]
    public void Npc_SwaysOnlyWhileTalking()
    {
        var go = new GameObject("Npc");
        trash.Add(go);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.transform.SetParent(go.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0.875f, 0f);
        quad.transform.localScale = new Vector3(0.9f, 1.75f, 1f);
        go.SetActive(false);
        var npc = go.AddComponent<DialogueNpc>();
        npc.sprite = quad.transform;
        go.SetActive(true);                       // Awake запоминает исходную позу картинки
        Assert.IsFalse(npc.Talking);
        npc.SetTalking(true);
        Assert.IsTrue(npc.Talking);
        npc.OnDialogueClosed();
        Assert.IsFalse(npc.Talking, "после разговора не качается");
    }
}
