using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Коридор с котом перед вторым уровнем: диалог кота (из «диалог.docx») переносит на Lvl2, кот -- перед невидимой стеной.
public class CorridorTests
{
    private Dialogue cat;

    [SetUp]
    public void SetUp()
    {
        cat = ScriptableObject.CreateInstance<Dialogue>();
        CorridorTool.FillCatDialogue(cat);
    }

    [TearDown]
    public void TearDown()
    {
        if (DialogueBox.Instance != null) Object.DestroyImmediate(DialogueBox.Instance.gameObject);
        Object.DestroyImmediate(cat);
        Time.timeScale = 1f;
        AudioListener.pause = false;
        PlayerInputLock.Locked = false;
    }

    [Test]
    public void CatDialogue_EveryBranchEndsOnLevel2()
    {
        CollectionAssert.IsEmpty(cat.BrokenLinks());
        var stack = new Stack<string>();
        var seen = new HashSet<string>();
        int exits = 0;
        stack.Push(cat.lines[0].id);
        while (stack.Count > 0)
        {
            string id = stack.Pop();
            if (!seen.Add(id)) continue;
            Dialogue.Line l = cat.Find(id);
            Assert.IsTrue(l.choices.Count > 0 || !string.IsNullOrEmpty(l.next), id + ": разговор не обрывается, не пустив дальше");
            if (l.choices.Count == 0) stack.Push(l.next);
            foreach (Dialogue.Choice c in l.choices)
            {
                if (string.IsNullOrEmpty(c.loadScene)) { stack.Push(c.next); continue; }
                Assert.AreEqual(LevelExitTool.Level2Name, c.loadScene, "кот пускает на второй уровень");
                exits++;
            }
        }
        Assert.AreEqual(cat.lines.Count, seen.Count, "все реплики достижимы");
        Assert.AreEqual(2, exits, "«Ладно, давай залезу» -- после 6 и после 7");
    }

    [Test]
    public void CatDialogue_MatchesTheDocument()
    {
        CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6", "7" }, cat.lines.ConvertAll(l => l.id));
        Assert.AreEqual("Кот", cat.speaker);
        Assert.AreEqual("Привет!", cat.Find("1").text);
        CollectionAssert.AreEqual(new[] { "2", "3" }, cat.Find("1").choices.ConvertAll(c => c.next));
        Assert.AreEqual(CorridorTool.PlayerName, cat.Find("4").speaker, "4 -- реплика игрока");
        foreach (string id in new[] { "1", "2", "3", "5", "6", "7" }) Assert.IsTrue(string.IsNullOrEmpty(cat.Find(id).speaker), id);
        StringAssert.Contains("GitHub", cat.Find("7").text);
        Assert.AreEqual(CorridorTool.DiveIn, cat.Find("6").choices[0].text);
    }

    [Test]
    public void Runner_ChoiceWithLoadScene_EndsTheTalk()
    {
        var r = new DialogueRunner(cat);
        r.Choose(1);                      // «Ты кто?»
        Assert.AreEqual("3", r.Current.id);
        r.Choose(0);                      // «А можно пройти к двери?»
        r.Advance();                      // 2 -> 4
        r.Advance();                      // 4 -> 5
        r.Choose(0);                      // «Куда залезть?»
        Assert.AreEqual("6", r.Current.id);
        r.Choose(0);                      // «Ладно, давай залезу» -- дальше реплик нет, сцену грузит окно
        Assert.IsTrue(r.Finished);
    }

    [Test]
    public void Box_DiveIn_ClosesAndRequestsLevel2_PlayerLineHasOwnName()
    {
        DialogueBox box = DialogueBox.Get();
        box.Open(cat, null);
        box.Next();                       // допечатать «Привет!»
        box.Choose(0);                    // «Привет, можно пройти?»
        Assert.AreEqual("2", box.Runner.Current.id);
        Assert.IsFalse(box.OtherSpeaker);
        box.Next(); box.Next();           // допечатать, дальше
        Assert.AreEqual("4", box.Runner.Current.id);
        Assert.IsTrue(box.OtherSpeaker, "реплику 4 говорит игрок");
        box.Next(); box.Next();
        Assert.AreEqual("5", box.Runner.Current.id);
        box.Next();
        box.Choose(1);                    // «А как она могла перестать там играть?»
        Assert.AreEqual("7", box.Runner.Current.id);
        box.Next();                       // допечатать
        box.Next();                       // единственный вариант -- «Ладно, давай залезу»
        Assert.IsFalse(DialogueBox.IsOpen, "окно закрылось");
        Assert.AreEqual(1f, Time.timeScale, "игра разморожена перед загрузкой");
        Assert.AreEqual(LevelExitTool.Level2Name, DialogueBox.LastLoadRequest);
    }

    [Test]
    public void Cutscene_LinkedToBothDiveInAnswers()
    {
        var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(CorridorTool.CatCutscenePath);
        // Редактор Unity под Linux (CI, game-ci) не импортирует H.264 .mp4 -- клипа там нет. Inconclusive Unity считает
        // провалом прогона (код выхода 2), поэтому тест пропускается явно.
        if (clip == null) Assert.Ignore("видео не импортировано (в CI под Linux редактор не читает H.264 .mp4)");
        Assert.AreEqual(2, CorridorTool.LinkCutscene(cat));
        Assert.AreEqual(clip, cat.Find("6").choices[0].cutscene);
        Assert.AreEqual(clip, cat.Find("7").choices[0].cutscene);
        Assert.AreEqual(0, CorridorTool.LinkCutscene(cat), "второй раз -- ничего не меняет");
    }

    [Test]
    public void Thanks_OneLineThatLetsThrough()
    {
        var t = ScriptableObject.CreateInstance<Dialogue>();
        try
        {
            CorridorTool.FillCatThanks(t);
            Assert.AreEqual(1, t.lines.Count);
            StringAssert.Contains("Проходи", t.lines[0].text);
            Assert.IsTrue(string.IsNullOrEmpty(t.lines[0].loadScene), "дальше -- через дверь, а не сразу");
        }
        finally { Object.DestroyImmediate(t); }
    }

    [Test]
    public void Layout_CatSitsBeforeTheInvisibleWall()
    {
        Assert.Less(CorridorTool.CatZ, CorridorTool.WallZ - 0.6f, "кот -- со стороны игрока, к нему можно подойти");
        Assert.Less(CorridorTool.WallZ, CorridorTool.Length - 0.5f, "стена -- перед дверью");
        Assert.Less(CorridorTool.WallZ - CorridorTool.CatZ, 1f, "стена -- сразу за котом, а не где-то перед дверью");
        Assert.Greater(CorridorTool.CatZ, 5f, "игрок появляется не вплотную к коту");
        Assert.AreEqual("Lvl2_Corridor", CorridorTool.SceneName);
    }

    // Пол не на слое Ground -- KnightMovement считает, что рыцарь в воздухе, и он почти не двигается
    [Test]
    public void Floors_AreOnTheGroundLayer()
    {
        int ground = LayerMask.NameToLayer(CorridorTool.GroundLayerName);
        Assert.GreaterOrEqual(ground, 0, "в проекте есть слой Ground");
        var go = new GameObject("floor");
        try
        {
            Assert.IsTrue(CorridorTool.MarkGround(go));
            Assert.AreEqual(ground, go.layer);
        }
        finally { Object.DestroyImmediate(go); }

        AssertGround(CorridorTool.ScenePath, "Floor");
        AssertGround(LevelExitTool.Level2Path, "Ground");
    }

    static void AssertGround(string path, string floorName)
    {
        if (!System.IO.File.Exists(path)) return;          // сцены ещё нет (в репозитории её может не быть)
        Scene s = SceneManager.GetSceneByPath(path);
        bool opened = !s.isLoaded;
        if (opened) s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            Transform floor = null;
            foreach (GameObject g in s.GetRootGameObjects())
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name == floorName && t.GetComponent<Collider>() != null) floor = t;
            Assert.IsNotNull(floor, path + ": нет пола " + floorName);
            Assert.AreEqual(LayerMask.NameToLayer(CorridorTool.GroundLayerName), floor.gameObject.layer, path + ": пол на слое Ground");
        }
        finally { if (opened) EditorSceneManager.CloseScene(s, true); }
    }
}
