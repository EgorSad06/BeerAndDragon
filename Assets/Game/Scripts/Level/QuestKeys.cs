using System;
using System.Collections.Generic;

// Подобранные ключи (по id, например «lvl1_exit»). Живут, пока идёт игра; попадают в сохранение (SaveGame).
// Changed -- добавили ключ (журнал заданий, QuestDirector, пересчитывает задания).
public static class QuestKeys
{
    private static readonly HashSet<string> keys = new HashSet<string>();

    public static event Action<string> Changed;

    public static bool Has(string id) => !string.IsNullOrEmpty(id) && keys.Contains(id);

    public static void Add(string id)
    {
        if (!string.IsNullOrEmpty(id) && keys.Add(id)) Changed?.Invoke(id);
    }

    public static IEnumerable<string> All => keys;

    public static void Clear()
    {
        if (keys.Count == 0) return;
        keys.Clear();
        Changed?.Invoke(null);
    }

    // Новая игра -- без ключей (на случай выключенного Domain Reload)
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { keys.Clear(); Changed = null; }
}
