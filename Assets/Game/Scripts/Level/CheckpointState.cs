using UnityEngine;
using UnityEngine.SceneManagement;

// Что было у игрока на последнем сохранении (у двери секции замка, CastleSection): предметы по слотам и патроны
// каждого оружия (InventorySnapshot). Умер -- сцена перезапускается, CastleRun ставит игрока к двери и возвращает
// всё это (Restore), а не стартовый набор сцены. Живёт, пока идёт игра (статика); возвращается, только пока стоит
// флаг сохранения (новая игра флаги чистит -- снимок тогда не применяется).
public static class CheckpointState
{
    private static string scene, flag;
    private static InventorySnapshot snapshot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart() => Clear();

    public static bool HasSave => snapshot != null;

    public static void Clear()
    {
        scene = flag = null;
        snapshot = null;
    }

    // Запомнить инвентарь и патроны; checkpointFlag -- флаг этого сохранения
    public static void Save(Inventory inv, string checkpointFlag)
    {
        InventorySnapshot s = InventorySnapshot.Capture(inv);
        if (s == null) return;
        snapshot = s;
        scene = SceneManager.GetActiveScene().name;
        flag = checkpointFlag;
    }

    // Вернуть сохранённое (та же сцена, флаг сохранения стоит). true -- вернули.
    public static bool Restore(Inventory inv)
    {
        if (inv == null || snapshot == null || scene != SceneManager.GetActiveScene().name || !GameFlags.Has(flag)) return false;
        snapshot.Apply(inv);
        return true;
    }
}
