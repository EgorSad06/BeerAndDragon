using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ведёт журнал заданий по книге (QuestBook): ставится сам при запуске игры, живёт между сценами.
//  - зашёл в сцену -- флаг visited_<сцена>;
//  - поменялись флаги сюжета или ключи -- в конце кадра журнал пересчитывается (QuestBook.Sync);
//  - новое / обновлённое / выполненное / проваленное задание -- сообщение в углу экрана (HudMessages); в первый раз
//    -- с подсказкой, что журнал на J.
public class QuestDirector : MonoBehaviour
{
    public const string TabHint = "   J -- задания";                 // J -- картинкой кнопки (KeyText)

    public static QuestDirector Instance { get; private set; }

    private static bool dirty = true, hinted;
    private readonly List<string> pending = new List<string>();

    public int Syncs { get; private set; }
    public IReadOnlyList<string> Pending => pending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        dirty = true;
        hinted = false;
        GameFlags.Changed += _ => dirty = true;
        QuestKeys.Changed += _ => dirty = true;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (Instance != null) return;
        var go = new GameObject("Quest Director");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<QuestDirector>();
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || s.name == "MainMenu") return;
        GameFlags.Set(QuestBook.Visited(s.name));
        dirty = true;
    }

    // Пересчитать сейчас (HUD строит бумажку инвентаря -- журнал уже должен быть свежим)
    public static void SyncNow()
    {
        dirty = false;
        List<QuestBook.Change> changes = QuestBook.Sync(QuestLog.Current);
        if (Instance == null) return;
        Instance.Syncs++;
        foreach (QuestBook.Change c in changes) Instance.pending.Add(QuestBook.Message(c));
    }

    void LateUpdate()
    {
        if (dirty) SyncNow();
        if (pending.Count == 0 || HudShown() == false) return;
        foreach (string m in pending)
        {
            HudMessages.Post(hinted ? m : m + TabHint);
            hinted = true;
        }
        pending.Clear();
    }

    // Сообщения показывает HUD уровня -- в меню и во время загрузки их копим
    private static bool HudShown() => !LoadingScreen.Visible && Object.FindFirstObjectByType<GameHUD>() != null;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
