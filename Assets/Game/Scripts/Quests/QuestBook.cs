using System;
using System.Collections.Generic;
using UnityEngine;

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
        public Func<Vector3?> target;        // куда вести мишуру (QuestGuide) в текущей сцене; null -- цель не здесь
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
            target = () => !T("Npc_Vyshyvanka") ? Where.First(Where.Npc("Npc_Vyshyvanka"), Where.Key("lvl1_exit")) : Where.Key("lvl1_exit"),
            start = () => V("Lvl1"), done = () => Key("lvl1_exit"),
            step = () => T("Npc_Vyshyvanka")
                ? "Девушка в вышиванке рассказала про золотой ключ. Он где-то в лесу -- ищи, где блестит."
                : "Где-то в лесу лежит золотой ключ. Девушка в вышиванке, похоже, знает где.",
            doneText = "Золотой ключ у тебя.",
        },
        new Entry
        {
            id = "lvl1_exit", title = "Выбраться из леса", level = LevelUiStyle.Forest,
            target = () => Where.Find<ExitDoor>(),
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
            target = () => Where.First(!T("Npc_Tesserik") ? Where.Npc("Npc_Tesserik") : null, Where.Find<PigBoss>(), Where.Entrance("Lvl2_Boombox"), Where.Entrance("Lvl2")),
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
            target = () => Where.First(Where.Booth(), Where.Find<BossExitDoor>(), Where.Entrance("Lvl2")),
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
            target = () => Where.First(Where.Find<ExitDoor>(), Where.Entrance("Lvl3")),
            start = () => F(TrainBoarded), done = () => V("Lvl3"),
            step = () => "Кот отошёл в сторону -- дверь в конце коридора открыта.",
            doneText = "Дверь пройдена.",
        },
        new Entry
        {
            id = "lvl2_harlequin_friends", title = "Позвать друзей Арлекино", level = LevelUiStyle.CatHead,
            target = () => !F(YogaReady) ? Where.Npc("Npc_YogaLemon") : Where.First(Where.Find<YogaClass>(), Where.Npc("Npc_YogaLemon")),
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
            target = () => Where.Npc("Npc_Harlequin"),
            start = () => F(YogaDone) && !F(Insulted), done = () => F(PartyDone),
            step = () => "Друзья в сборе. Арлекино ждёт у своего дома на холме.",
            doneText = "Отгуляли у Арлекино. В награду -- скейт: T -- вызвать.",
        },

        // ---------------- Третий уровень (Lvl3, пока заглушка): задание -- чтобы на свитке (журнал на J) что-то было
        new Entry
        {
            id = "lvl3_gate", title = "Штурм замка", level = LevelUiStyle.War,
            target = () => !F("lvl3_plan") ? Where.Npc("Npc_Lvl3_Astolfo") : Where.First(Where.Find<CastleLever>(l => !l.Pulled), Where.Npc("Npc_Lvl3_Astolfo")),
            start = () => V("Lvl3"), done = () => V(BridgeRun.SceneName),
            doneText = "Замок пройден -- за последней дверью мост к башне.",
            step = () => F("lvl3_castle")
                ? "Коридоры замка: в каждой секции найди рычаг -- к нему от решётки ведёт жёлтый провод. У каждой двери -- сохранение. Патроны к АК, «Монстр» и сигареты лежат по закоулкам."
                : F("lvl3_ak")
                ? "Астольфо дала АК-47: колесо мыши -- сменить оружие, ЛКМ -- огонь, ПКМ -- прицел, V -- одиночные / очередь. Ворота замка открыты -- вперёд, в коридоры."
                : F("lvl3_plan")
                ? "План ясен: собраться в лагере и идти в замок. Принцесса Тето -- в башне за мостом, у Вендиго; мост за тобой взорвут."
                : "У входа в лагерь артиллеристов ждёт Астольфо -- он расскажет план штурма замка.",
        },
        new Entry
        {
            id = "lvl3_bridge", title = "Мост к башне", level = LevelUiStyle.War,
            target = () => Where.Find<BridgePhone>(p => !p.Answered),
            start = () => V(BridgeRun.SceneName), done = () => F(BridgeRun.WonFlag),
            step = () => F(BridgeRun.CallFlag)
                ? "Ты -- ларпер у пушки. Снаряд из ящика (слева) -- E -- к пушке -- E (по лужам не беги, смотри на тени: с неба падают гильзы -- выронишь снаряд). Наводка: ПРОБЕЛ, когда кольцо ляжет на белый круг, три раза. Все точно -- попадание (+1), мимо -- минус очко. Набери 5."
                : F(BridgeRun.RevealFlag)
                ? "За тобой из замка гонится армия скелетов! Беги по мосту к телефону у башни (Ctrl -- бежать) и сними трубку: E."
                : "Перейди мост к башне. Он очень высокий -- не смотри вниз.",
            doneText = "Батарея ларперов взорвала мост вместе с армией скелетов. Путь в башню свободен -- там финальный босс.",
        },
        new Entry
        {
            id = "lvl3_tower", title = "Крыша башни", level = LevelUiStyle.War,
            target = () => GameFlags.Has(WendigoFight.Phase2Flag) ? Where.Find<AttackHelicopter>() : Where.Find<WendigoBoss>(),
            start = () => V(TowerRoof.SceneName), done = () => F(TowerRoof.BossDownFlag),
            step = () => GameFlags.Has(WendigoFight.Phase3Flag)
                ? "Вертолёт дымит и бьёт всем сразу! Наведи на него Джавелин (ПКМ), держи в рамке, пока не загорится «ОГОНЬ», -- ЛКМ. Три попадания."
                : GameFlags.Has(WendigoFight.Phase2Flag)
                ? "Вендиго удрал в вертолёт! Запрыгивай на его ракеты (E), на ракете жми E, когда кольцо ляжет на белый круг, -- и по ним до вертолёта, руби мечом. Три удара."
                : "Ты на крыше башни Вендиго. Где-то здесь он держит принцессу Тето -- подойди к нему и будь готов к бою.",
            doneText = "Вендиго повержен.",
        },
        new Entry
        {
            id = "lvl3_princess", title = "Спаси принцессу", level = LevelUiStyle.War,
            target = () => Where.Find<TetoPrincess>(),
            start = () => F(TowerRoof.BossDownFlag), done = () => F(TetoPrincess.SavedFlag),
            step = () => "Вендиго повержен, Тето-груша стала принцессой Тето -- поговори с ней в центре крыши.",
            doneText = "Принцесса Тето спасена!",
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

// Где цели заданий в текущей сцене (для мишуры QuestGuide): ближайший к игроку подходящий объект; нет -- null
public static class Where
{
    public static Vector3? First(params Vector3?[] options)
    {
        foreach (Vector3? o in options) if (o.HasValue) return o;
        return null;
    }

    public static Vector3? Find<T>(Func<T, bool> ok = null) where T : Component
    {
        Vector3 from = Player();
        Vector3? best = null;
        float bestD = float.MaxValue;
        foreach (T c in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (c == null || !c.gameObject.activeInHierarchy || (ok != null && !ok(c))) continue;
            float d = (c.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c.transform.position; }
        }
        return best;
    }

    public static Vector3? Npc(string dialogue) => Find<DialogueNpc>(n => n.dialogue != null && n.dialogue.name == dialogue);
    public static Vector3? Key(string id) => Find<KeyPickup>(k => k.keyId == id);
    public static Vector3? Entrance(string scene) => Find<SceneEntrance>(e => e.targetScene == scene);

    // касса; поезд ждёт -- дверь вагона
    public static Vector3? Booth()
    {
        TicketBooth b = UnityEngine.Object.FindFirstObjectByType<TicketBooth>();
        if (b == null) return null;
        return b.TrainWaiting && b.door != null ? b.door.position : b.transform.position;
    }

    private static Vector3 Player()
    {
        PlayerHealth p = PlayerReach.Player;
        return p != null ? p.transform.position : Vector3.zero;
    }
}
