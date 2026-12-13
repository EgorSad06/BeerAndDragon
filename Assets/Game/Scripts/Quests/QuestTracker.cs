using System;

// Какое задание выбрано в журнале (клик по названию): к его цели ведёт жёлтая мишура (QuestGuide). Одно на всю игру,
// попадает в сохранение (SaveGame); выполнено или провалено -- выбор снимается сам (QuestGuide).
public static class QuestTracker
{
    public static string Tracked { get; private set; }
    public static event Action Changed;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart() { Tracked = null; Changed = null; }

    public static bool IsTracked(string id) => !string.IsNullOrEmpty(id) && Tracked == id;

    public static void Track(string id)
    {
        if (Tracked == id) return;
        Tracked = string.IsNullOrEmpty(id) ? null : id;
        Changed?.Invoke();
    }

    // клик по уже выбранному -- снять выбор
    public static void Toggle(string id) => Track(IsTracked(id) ? null : id);

    public static void Clear() => Track(null);
}
