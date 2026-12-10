using NUnit.Framework;

// Журнал квестов: добавление, статусы, порядок показа; книга заданий (QuestBook) -- задания по ходу сюжета.
public class QuestLogTests
{
    private QuestLog log;
    private int changes;

    [SetUp]
    public void SetUp()
    {
        GameFlags.Clear();
        QuestKeys.Clear();
        log = new QuestLog();
        changes = 0;
        log.Changed += () => changes++;
    }

    [Test]
    public void Add_StoresQuest_Active_ByDefault()
    {
        Quest q = log.Add("key", "Найти ключ", "Где-то в лесу");

        Assert.AreEqual(1, log.Count);
        Assert.AreSame(q, log.Find("key"));
        Assert.AreEqual(QuestStatus.Active, q.status);
        Assert.AreEqual("Найти ключ", q.title);
        Assert.AreEqual(1, changes);
    }

    [Test]
    public void Add_SameId_ReturnsExisting_WithoutChanges()
    {
        Quest a = log.Add("key", "Найти ключ", "А");
        log.SetStatus("key", QuestStatus.Completed);
        changes = 0;

        Quest b = log.Add("key", "Другое название", "Б");

        Assert.AreSame(a, b);
        Assert.AreEqual(1, log.Count);
        Assert.AreEqual("Найти ключ", b.title);
        Assert.AreEqual(QuestStatus.Completed, b.status, "повторное добавление не сбрасывает статус");
        Assert.AreEqual(0, changes);
    }

    [Test]
    public void Add_EmptyId_Throws()
    {
        Assert.Throws<System.ArgumentException>(() => log.Add("", "x", "y"));
        Assert.Throws<System.ArgumentException>(() => log.Add(null, "x", "y"));
    }

    [Test]
    public void Add_NullTexts_BecomeIdAndEmpty()
    {
        Quest q = log.Add("q", null, null);
        Assert.AreEqual("q", q.title);
        Assert.AreEqual("", q.description);
    }

    [Test]
    public void SetStatus_ChangesStatus_AndReportsChange()
    {
        log.Add("key", "Найти ключ", "");
        changes = 0;

        Assert.IsTrue(log.SetStatus("key", QuestStatus.Completed));
        Assert.AreEqual(QuestStatus.Completed, log.Find("key").status);
        Assert.AreEqual(1, changes);

        Assert.IsFalse(log.SetStatus("key", QuestStatus.Completed), "тот же статус -- не изменение");
        Assert.IsFalse(log.SetStatus("nope", QuestStatus.Failed));
        Assert.AreEqual(1, changes);
    }

    [Test]
    public void Remove_And_Clear()
    {
        log.Add("a", "A", "");
        log.Add("b", "B", "");

        Assert.IsTrue(log.Remove("a"));
        Assert.IsFalse(log.Remove("a"));
        Assert.IsFalse(log.Contains("a"));
        Assert.AreEqual(1, log.Count);

        log.Clear();
        Assert.AreEqual(0, log.Count);
    }

    [Test]
    public void Sorted_ActiveFirst_ThenCompleted_ThenFailed_KeepingOrder()
    {
        log.Add("done1", "D1", "", QuestStatus.Completed);
        log.Add("act1", "A1", "");
        log.Add("fail", "F", "", QuestStatus.Failed);
        log.Add("act2", "A2", "");
        log.Add("done2", "D2", "", QuestStatus.Completed);

        var ids = log.Sorted().ConvertAll(q => q.id);

        CollectionAssert.AreEqual(new[] { "act1", "act2", "done1", "done2", "fail" }, ids);
        Assert.AreEqual(2, log.CountWith(QuestStatus.Active));
        Assert.AreEqual(2, log.CountWith(QuestStatus.Completed));
        Assert.AreEqual(1, log.CountWith(QuestStatus.Failed));
    }

    [Test]
    public void Current_IsOneJournal()
    {
        Assert.IsNotNull(QuestLog.Current);
        Assert.AreSame(QuestLog.Current, QuestLog.Current);
    }

    // ---- Книга заданий: журнал ведётся по сюжету ----

    [TearDown]
    public void TearDown()
    {
        GameFlags.Clear();
        QuestKeys.Clear();
    }

    [Test]
    public void Book_IdsUnique_TextsFilled()
    {
        var ids = new System.Collections.Generic.HashSet<string>();
        foreach (QuestBook.Entry e in QuestBook.All)
        {
            Assert.IsTrue(ids.Add(e.id), "повтор id " + e.id);
            Assert.IsFalse(string.IsNullOrEmpty(e.title));
            Assert.IsNotNull(e.start, e.id);
            Assert.IsTrue(e.step != null || !string.IsNullOrEmpty(e.doneText), e.id);
        }
    }

    [Test]
    public void Book_NewGame_EmptyLog_AndRemovesStale()
    {
        GameFlags.Clear(); QuestKeys.Clear();
        log.Add("lvl2_cat", "старое", "");
        log.Add("mine", "Своё", "");
        QuestBook.Sync(log);
        Assert.IsNull(log.Find("lvl2_cat"), "не взятое задание книги убрано (новая игра)");
        Assert.IsNotNull(log.Find("mine"), "чужие задания не трогает");
    }

    [Test]
    public void Book_Forest_KeyThenExit()
    {
        GameFlags.Set(QuestBook.Visited("Lvl1"));
        var ch = QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, log.Find("lvl1_wake").status);
        Assert.AreEqual(QuestStatus.Active, log.Find("lvl1_key").status);
        Assert.AreEqual(2, ch.FindAll(c => c.kind == QuestBook.ChangeKind.Taken).Count, "ключ и выход -- новые; «очнуться» -- сразу выполнено, без сообщения");

        string before = log.Find("lvl1_exit").description;
        QuestKeys.Add("lvl1_exit");
        ch = QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, log.Find("lvl1_key").status);
        Assert.AreNotEqual(before, log.Find("lvl1_exit").description, "шаг выхода: ключ уже есть");
        Assert.IsTrue(ch.Exists(c => c.id == "lvl1_key" && c.kind == QuestBook.ChangeKind.Completed));
        Assert.IsTrue(ch.Exists(c => c.id == "lvl1_exit" && c.kind == QuestBook.ChangeKind.Updated));

        GameFlags.Set(QuestBook.Visited("Lvl2_Corridor"));
        QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, log.Find("lvl1_exit").status);
        Assert.AreEqual(0, QuestBook.Sync(log).Count, "ничего не поменялось -- ни одного сообщения");
    }

    [Test]
    public void Book_CatMusic_StepsFollowStory()
    {
        GameFlags.Set(QuestBook.Talked("Npc_Cat"));
        QuestBook.Sync(log);
        Quest q = log.Find("lvl2_cat");
        StringAssert.Contains("Тесерик", q.description);
        GameFlags.Set(QuestBook.Talked("Npc_Tesserik"));
        QuestBook.Sync(log);
        StringAssert.Contains("музыкальном центре", q.description);
        GameFlags.Set("lvl2_pig_reached");
        QuestBook.Sync(log);
        StringAssert.Contains("Победи", q.description);
        Assert.IsNull(log.Find("lvl2_train"));

        GameFlags.Set("lvl2_boss_defeated");
        QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, q.status);
        Quest back = log.Find("lvl2_train");
        StringAssert.Contains("касса", back.description);
        GameFlags.Set(QuestBook.TrainWaiting);
        QuestBook.Sync(log);
        StringAssert.Contains("Садись", back.description);
        GameFlags.Set(QuestBook.TrainBoarded);
        QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, back.status);
        Assert.AreEqual(QuestStatus.Active, log.Find("lvl2_door").status);
        Assert.AreEqual(LevelUiStyle.Default, log.Find("lvl2_door").level, "видно и в коридоре");
    }

    [Test]
    public void Book_Harlequin_FriendsPartyOrInsult()
    {
        GameFlags.Set("harlequin_asked");
        QuestBook.Sync(log);
        Quest f = log.Find("lvl2_harlequin_friends");
        Assert.AreEqual(QuestStatus.Active, f.status);
        StringAssert.Contains("йог", f.description);
        GameFlags.Set(QuestBook.Talked("Npc_YogaLemon") + ",yoga_mat_ready");
        QuestBook.Sync(log);
        StringAssert.Contains("коврик", f.description);
        GameFlags.Set("yoga_done");
        QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, f.status);
        Assert.AreEqual(QuestStatus.Active, log.Find("lvl2_harlequin_party").status);
        GameFlags.Set("harlequin_party_done");
        QuestBook.Sync(log);
        Assert.AreEqual(QuestStatus.Completed, log.Find("lvl2_harlequin_party").status);

        var other = new QuestLog();
        GameFlags.Clear();
        GameFlags.Set("harlequin_insulted");
        var ch = QuestBook.Sync(other);
        Assert.AreEqual(QuestStatus.Failed, other.Find("lvl2_harlequin_friends").status);
        Assert.IsNull(other.Find("lvl2_harlequin_party"));
        Assert.IsFalse(ch.Exists(c => c.kind == QuestBook.ChangeKind.Taken), "обругал сразу -- задание не «новое»");
    }

    [Test]
    public void Sorted_ByLevel_ShowsOwnAndCommonQuests()
    {
        log.Add("common", "Общий", "");
        GameFlags.Set(QuestBook.Visited("Lvl1") + "," + QuestBook.Visited("Lvl2"));
        QuestBook.Sync(log);

        var onCat = log.Sorted(LevelUiStyle.CatHead);

        Assert.IsTrue(onCat.Exists(q => q.id == "common"));
        Assert.IsTrue(onCat.Exists(q => q.id == "lvl2_cat"));
        Assert.IsFalse(onCat.Exists(q => q.level == LevelUiStyle.Forest), "квесты леса на Lvl2 не показываются");
        Assert.AreEqual(log.Count, log.Sorted().Count, "без уровня -- все");
        Assert.AreEqual(1, log.CountWith(QuestStatus.Completed, LevelUiStyle.Forest));
    }

    [Test]
    public void Put_ChangesOnlyWhenDifferent()
    {
        log.Put("a", "A", "x", QuestStatus.Active, LevelUiStyle.Default);
        int c0 = changes;
        Assert.IsFalse(log.Put("a", "A", "x", QuestStatus.Active, LevelUiStyle.Default));
        Assert.AreEqual(c0, changes);
        Assert.IsTrue(log.Put("a", "A", "y", QuestStatus.Active, LevelUiStyle.Default));
        Assert.AreEqual("y", log.Find("a").description);
    }

    [Test]
    public void Mark_DiffersByStatus()
    {
        Assert.AreNotEqual(InventoryPaper.Mark(QuestStatus.Active), InventoryPaper.Mark(QuestStatus.Completed));
        Assert.AreNotEqual(InventoryPaper.Mark(QuestStatus.Completed), InventoryPaper.Mark(QuestStatus.Failed));
    }
}
