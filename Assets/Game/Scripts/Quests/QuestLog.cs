using System;
using System.Collections.Generic;

// Журнал заданий: модель и показ во вкладке «Квесты» бумажки инвентаря (InventoryPaper, Tab).
// Сюжетные задания ведёт QuestDirector по книге заданий (QuestBook): берёт их, меняет текст шага и статус по флагам
// сюжета (GameFlags), ключам (QuestKeys) и пройденным сценам. Руками можно добавить своё (Add / SetStatus).
// Журнал один на всю игру (QuestLog.Current), переживает смену сцен; новая игра -- пустой.
// У квеста есть уровень (level): бумажка уровня показывает его квесты и общие (level = Default).
public enum QuestStatus { Active, Completed, Failed }

[Serializable]
public class Quest
{
    public string id;
    public string title;
    public string description;
    public QuestStatus status;
    public LevelUiStyle level;          // Default -- общий, виден на всех уровнях

    public Quest(string id, string title, string description, QuestStatus status = QuestStatus.Active,
        LevelUiStyle level = LevelUiStyle.Default)
    {
        this.level = level;
        this.id = id;
        this.title = title;
        this.description = description;
        this.status = status;
    }
}

public class QuestLog
{
    private readonly List<Quest> quests = new List<Quest>();

    public IReadOnlyList<Quest> Quests => quests;
    public int Count => quests.Count;
    public event Action Changed;

    private static QuestLog current;
    public static QuestLog Current => current ?? (current = new QuestLog());

    // Новая игра -- журнал пустой (на случай выключенного Domain Reload)
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCurrent() => current = null;

    // Добавить квест. Квест с таким id уже есть -- его и возвращаем, ничего не меняя.
    public Quest Add(string id, string title, string description, QuestStatus status = QuestStatus.Active,
        LevelUiStyle level = LevelUiStyle.Default)
    {
        if (string.IsNullOrEmpty(id)) throw new ArgumentException("У квеста должен быть id", nameof(id));
        Quest existing = Find(id);
        if (existing != null) return existing;
        Quest q = new Quest(id, title ?? id, description ?? "", status, level);
        quests.Add(q);
        Changed?.Invoke();
        return q;
    }

    public Quest Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (Quest q in quests)
            if (q.id == id) return q;
        return null;
    }

    public bool Contains(string id) => Find(id) != null;

    // false -- такого квеста нет или статус уже такой
    public bool SetStatus(string id, QuestStatus status)
    {
        Quest q = Find(id);
        if (q == null || q.status == status) return false;
        q.status = status;
        Changed?.Invoke();
        return true;
    }

    // Привести квест к виду (добавить, если нет; поменять название, текст, статус). Changed -- только если что-то поменялось.
    public bool Put(string id, string title, string description, QuestStatus status, LevelUiStyle level)
    {
        Quest q = Find(id);
        if (q == null)
        {
            Add(id, title, description, status, level);
            return true;
        }
        if (q.title == title && q.description == description && q.status == status && q.level == level) return false;
        q.title = title;
        q.description = description;
        q.status = status;
        q.level = level;
        Changed?.Invoke();
        return true;
    }

    public bool Remove(string id)
    {
        Quest q = Find(id);
        if (q == null) return false;
        quests.Remove(q);
        Changed?.Invoke();
        return true;
    }

    public void Clear()
    {
        if (quests.Count == 0) return;
        quests.Clear();
        Changed?.Invoke();
    }

    // Квест виден на уровне: свой или общий. Без уровня (null) -- видны все.
    public static bool VisibleOn(Quest q, LevelUiStyle? level) =>
        level == null || q.level == LevelUiStyle.Default || q.level == level.Value;

    public int CountWith(QuestStatus status, LevelUiStyle? level = null)
    {
        int n = 0;
        foreach (Quest q in quests)
            if (q.status == status && VisibleOn(q, level)) n++;
        return n;
    }

    // Для показа: сначала активные, потом выполненные, потом проваленные; внутри -- в порядке добавления
    public List<Quest> Sorted(LevelUiStyle? level = null)
    {
        List<Quest> list = new List<Quest>(quests.Count);
        foreach (QuestStatus s in new[] { QuestStatus.Active, QuestStatus.Completed, QuestStatus.Failed })
            foreach (Quest q in quests)
                if (q.status == s && VisibleOn(q, level)) list.Add(q);
        return list;
    }
}
