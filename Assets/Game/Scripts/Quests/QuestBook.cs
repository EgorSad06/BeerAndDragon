using System;
using System.Collections.Generic;

// Книга сюжетных заданий: какие задания есть, когда берутся, какой сейчас шаг, когда выполнены или провалены.
// Всё считается по состоянию игры -- флагам сюжета (GameFlags), ключам (QuestKeys), с кем уже говорили (talked_<диалог>,
// ставит DialogueBox) и где уже были (visited_<сцена>, ставит QuestDirector). Журнал (QuestLog) приводит в соответствие
// Sync: взятые задания добавляет, у остальных меняет текст шага и статус; задания книги, которые ещё не взяты
// (новая игра), из журнала убирает. Новое задание -- дописать строку в All.
public static class QuestBook
{
    public const string TalkedPrefix = "talked_", VisitedPrefix = "visited_";
    public const string TrainWaiting = "lvl2_train_waiting", TrainBoarded = "lvl2_train_boarded";   // TicketBooth

    public static string Talked(string dialogueName) => TalkedPrefix + dialogueName;
    public static string Visited(string scene) => VisitedPrefix + scene;

    public class Entry
    {
        public string id, title;
        public LevelUiStyle level;
        public Func<bool> start, done, failed;
        public Func<string> step;            // текст, пока задание идёт
        public string doneText, failedText;

        public QuestStatus Status => failed != null && failed() ? QuestStatus.Failed
                                   : done != null && done() ? QuestStatus.Completed : QuestStatus.Active;

        public string Text(QuestStatus s) =>
            s == QuestStatus.Completed && !string.IsNullOrEmpty(doneText) ? doneText
          : s == QuestStatus.Failed && !string.IsNullOrEmpty(failedText) ? failedText
          : step != null ? step() : "";
    }

    static bool F(string flag) => GameFlags.Has(flag);
    static bool T(string dialogue) => GameFlags.Has(Talked(dialogue));
    static bool V(string scene) => GameFlags.Has(Visited(scene));
    static bool Key(string id) => QuestKeys.Has(id);

    const string Asked = "harlequin_asked", Insulted = "harlequin_insulted", YogaReady = "yoga_mat_ready", YogaDone = "yoga_done",
                 PartyDone = "harlequin_party_done", PigReached = "lvl2_pig_reached", PigDefeated = "lvl2_boss_defeated";

    public static readonly Entry[] All =
    {
        // ---------------- Лес (Lvl1)
        new Entry
        {
            id = "lvl1_wake", title = "Очнуться в лесу", level = LevelUiStyle.Forest,
            start = () => V("Lvl1"), done = () => true,
            doneText = "Голова гудит, вокруг деревья. Ну хоть живой.",
        },
        new Entry
        {
            id = "lvl1_key", title = "Найти ключ", level = LevelUiStyle.Forest,
            start = () => V("Lvl1"), done = () => Key("lvl1_exit"),
            step = () => T("Npc_Vyshyvanka")
                ? "Девушка в вышиванке рассказала про золотой ключ. Он где-то в лесу -- ищи, где блестит."
                : "Где-то в лесу лежит золотой ключ. Девушка в вышиванке, похоже, знает где.",
            doneText = "Золотой ключ у тебя.",
        },
        new Entry
        {
            id = "lvl1_exit", title = "Выбраться из леса", level = LevelUiStyle.Forest,
            start = () => V("Lvl1"), done = () => V("Lvl2_Corridor"),
            step = () => Key("lvl1_exit")
                ? "Ключ есть. Каменная арка с дверью -- на юго-востоке."
                : "Каменная арка с дверью на юго-востоке. Без ключа не открыть.",
            doneText = "Дверь в арке открылась -- за ней коридор с котом.",
        },

        // ---------------- В голове у кота (Lvl2, музыкальный центр)
        new Entry
        {
            id = "lvl2_cat", title = "Починить музыку в голове кота", level = LevelUiStyle.CatHead,
            start = () => T("Npc_Cat") || V("Lvl2"), done = () => F(PigDefeated),
            step = () => !T("Npc_Tesserik")
                ? "У кота в голове сломалась музыка. Расспроси местных -- на перроне вокзала стоит Тесерик."
                : !F(PigReached)
                    ? "Музыку сломал Мистер Есений Свинтус. Он засел в музыкальном центре -- здании-колонке за вокзалом. Найди вход и пробирайся внутрь."
                    : "Свинтус -- на арене в сердце музыкального центра. Победи его!",
            doneText = "Свинтус повержен, музыка снова играет. Над городом -- день.",
        },
        new Entry
        {
            id = "lvl2_train", title = "Вернуться к коту", level = LevelUiStyle.CatHead,
            start = () => F(PigDefeated), done = () => F(TrainBoarded),
            step = () => F(TrainWaiting)
                ? "Поезд «ОТСЮДА ТУДА» ждёт у перрона. Садись в вагон -- дверь светится."
                : T("Npc_Jolygolf")
                    ? "Кассир Jolygolf знает, как уехать отсюда к коту. Договорись с ним."
                    : "На вокзале открылась касса. Поговори с кассиром.",
            doneText = "Поезд довёз до коридора с котом.",
        },
        new Entry
        {
            id = "lvl2_door", title = "Дальше, за кота", level = LevelUiStyle.Default,
            start = () => F(TrainBoarded), done = () => V("Lvl3"),
            step = () => "Кот отошёл в сторону -- дверь в конце коридора открыта.",
            doneText = "Дверь пройдена.",
        },
        new Entry
        {
            id = "lvl2_harlequin_friends", title = "Позвать друзей Арлекино", level = LevelUiStyle.CatHead,
            start = () => F(Asked) || F(Insulted), failed = () => F(Insulted), done = () => F(YogaDone),
            step = () => !T("Npc_YogaLemon")
                ? "Без друзей вечеринки не будет. Арлекино показал, где они: на занятии йогой. Позови их."
                : !F(YogaReady)
                    ? "Друзья в глубокой медитации, отвлекать нельзя. Мастер Григорий Лепс-Линов зовёт на занятие -- так время пролетит быстрее."
                    : "Встань на светящийся коврик у мастера и пройди занятие йогой.",
            doneText = "Занятие окончено -- друзья Арлекино свободны.",
            failedText = "Арлекино обиделся: на вечеринку не пригласил. Зато вручил грамоту «Почётный идиот».",
        },
        new Entry
        {
            id = "lvl2_harlequin_party", title = "Вечеринка у Арлекино", level = LevelUiStyle.CatHead,
            start = () => F(YogaDone) && !F(Insulted), done = () => F(PartyDone),
            step = () => "Друзья в сборе. Арлекино ждёт у своего дома на холме.",
            doneText = "Отгуляли у Арлекино. В награду -- скейт: T -- вызвать.",
        },
    };

    public static Entry Find(string id)
    {
        foreach (Entry e in All)
            if (e.id == id) return e;
        return null;
    }

    public enum ChangeKind { Taken, Updated, Completed, Failed }

    public struct Change
    {
        public ChangeKind kind;
        public string id, title;
    }

    // Привести журнал к состоянию игры; что поменялось -- для сообщений на экране
    public static List<Change> Sync(QuestLog log)
    {
        var changes = new List<Change>();
        foreach (Entry e in All)
        {
            Quest was = log.Find(e.id);
            if (e.start == null || !e.start())
            {
                if (was != null) log.Remove(e.id);
                continue;
            }
            QuestStatus s = e.Status;
            QuestStatus? old = was?.status;
            string oldText = was?.description;
            string text = e.Text(s);
            if (!log.Put(e.id, e.title, text, s, e.level)) continue;
            if (old == null)
            {
                if (s == QuestStatus.Active) changes.Add(new Change { kind = ChangeKind.Taken, id = e.id, title = e.title });
            }
            else if (old != s)
                changes.Add(new Change { kind = s == QuestStatus.Completed ? ChangeKind.Completed : s == QuestStatus.Failed ? ChangeKind.Failed : ChangeKind.Taken, id = e.id, title = e.title });
            else if (s == QuestStatus.Active && oldText != text)
                changes.Add(new Change { kind = ChangeKind.Updated, id = e.id, title = e.title });
        }
        return changes;
    }

    public static string Message(Change c)
    {
        switch (c.kind)
        {
            case ChangeKind.Taken: return "Новое задание: " + c.title;
            case ChangeKind.Updated: return "Задание обновлено: " + c.title;
            case ChangeKind.Completed: return "Задание выполнено: " + c.title;
            default: return "Задание провалено: " + c.title;
        }
    }
}
