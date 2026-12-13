using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Сохранения: три слота (главное меню, PLAY -> SAVE I / II / III). Пустой слот -- новая игра в него; занятый --
// продолжить с сохранения. Пауза: QUICK SAVE / QUICK LOAD -- в выбранный слот (Slot).
// В файле (persistentDataPath/saves/slotN.json, JSON): сцена, где стоит игрок и куда смотрит, здоровье, предметы
// по слотам и патроны (InventorySnapshot), флаги сюжета (GameFlags), ключи (QuestKeys) и выбранное задание
// (QuestTracker); журнал заданий сам пересчитывается по флагам (QuestDirector).
// Сам сохраняет (автосохранение) при входе в новую сцену -- в точке появления, когда инвентарь уже разложен.
// На мосту и на крыше (сцены с роликами и погоней -- SceneStartOnly) загрузка ставит игрока в начало сцены, как
// при обычном входе (флаги -- те же: пройденное там не повторяется). В сне-обучении и в меню не сохраняет.
public static class SaveGame
{
    public const int SlotCount = 3;
    public const int Version = 1;
    public static readonly string[] NoSave = { "MainMenu", "Tutorial" };
    public static readonly string[] SceneStartOnly = { "Lvl3_Bridge", "Lvl3_Tower" };

    [Serializable]
    public class Data
    {
        public int version = Version;
        public string scene;
        public bool hasPosition;
        public Vector3 position;
        public float yaw;
        public float health = -1f;
        public List<SavedSlot> slots = new List<SavedSlot>();
        public List<SavedAmmo> ammo = new List<SavedAmmo>();
        public List<string> flags = new List<string>();
        public List<string> keys = new List<string>();
        public string trackedQuest;
        public string savedAt;
    }

    public static int Slot { get; set; } = -1;               // выбранный в меню; -1 -- игру начали не из меню
    public static string FolderOverride;                     // для тестов: свой каталог, не трогать настоящие сохранения
    public static string Folder => FolderOverride ?? Path.Combine(Application.persistentDataPath, "saves");
    public static int Saves { get; private set; }            // для проверок
    public static int Loads { get; private set; }
    public static string LastError { get; private set; }

    private static Data pending;                             // загружаем: что применить в сцене, когда она откроется
    private static string lastScene;                         // где уже было автосохранение (заново -- только в новой)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        Slot = -1;
        pending = null;
        lastScene = null;
        Saves = Loads = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static string PathOf(int slot) => Path.Combine(Folder, "slot" + (slot + 1) + ".json");
    public static bool Exists(int slot) => slot >= 0 && File.Exists(PathOf(slot));

    public static Data Peek(int slot)
    {
        if (!Exists(slot)) return null;
        try { return JsonUtility.FromJson<Data>(File.ReadAllText(PathOf(slot))); }
        catch (Exception e) { LastError = e.Message; return null; }
    }

    public static void Delete(int slot)
    {
        if (Exists(slot)) File.Delete(PathOf(slot));
    }

    // Новая игра: всё с нуля (флаги, ключи, задания, что несли с собой), сохранять -- в slot
    public static void NewGame(int slot)
    {
        ResetWorld();
        Slot = slot;
    }

    public static void ResetWorld()
    {
        GameFlags.Clear();
        QuestKeys.Clear();
        CheckpointState.Clear();
        SceneCarry.Clear();
        QuestTracker.Clear();
        pending = null;
        lastScene = null;
    }

    // Можно ли сохраниться сейчас; нет -- why (для подсказки в паузе)
    public static bool CanSave(out string why)
    {
        why = null;
        string scene = SceneManager.GetActiveScene().name;
        if (Array.IndexOf(NoSave, scene) >= 0) { why = "Here you can't save"; return false; }
        PlayerHealth p = UnityEngine.Object.FindFirstObjectByType<PlayerHealth>();
        if (p == null) { why = "Nothing to save"; return false; }
        if (p.IsDead) { why = "You are dead"; return false; }
        if (SceneTransition.Busy || LoadingScreen.Loading) { why = "Wait a moment"; return false; }
        return true;
    }

    public static Data Capture()
    {
        PlayerHealth p = UnityEngine.Object.FindFirstObjectByType<PlayerHealth>();
        if (p == null) return null;
        Transform root = p.transform.root;
        var d = new Data { scene = SceneManager.GetActiveScene().name, health = p.Health, savedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm") };
        var rb = root.GetComponent<Rigidbody>();
        d.position = rb != null ? rb.position : root.position;
        d.hasPosition = true;
        var pov = UnityEngine.Object.FindFirstObjectByType<CameraPOV>();
        d.yaw = pov != null ? pov.Yaw : root.eulerAngles.y;
        InventorySnapshot inv = InventorySnapshot.Capture(root.GetComponentInChildren<Inventory>());
        inv?.Write(d.slots, d.ammo);
        d.flags.AddRange(GameFlags.All);
        d.keys.AddRange(QuestKeys.All);
        d.trackedQuest = QuestTracker.Tracked;
        return d;
    }

    public static bool Save(int slot)
    {
        if (slot < 0) slot = 0;
        if (!CanSave(out string why)) { LastError = why; return false; }
        Data d = Capture();
        if (d == null) return false;
        if (!Write(slot, d)) return false;
        Slot = slot;
        lastScene = d.scene;
        return true;
    }

    public static bool Write(int slot, Data d)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path = PathOf(slot), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(d, true));     // сначала во временный: оборвалось -- старый цел
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            Saves++;
            GameLog.Info("Save", "Слот " + (slot + 1) + ": " + d.scene + " " + d.savedAt);
            return true;
        }
        catch (Exception e)
        {
            LastError = e.Message;
            Debug.LogWarning("[BeerAndDragon] Сохранение не записалось: " + e.Message);
            return false;
        }
    }

    // Загрузить слот: мир -- как в сохранении, сцена грузится заново (с экраном загрузки)
    public static bool Load(int slot)
    {
        Data d = Peek(slot);
        if (d == null || string.IsNullOrEmpty(d.scene)) { LastError = "Empty slot"; return false; }
        if (!Application.CanStreamedLevelBeLoaded(d.scene)) { LastError = "No scene " + d.scene; return false; }
        if (LoadingScreen.Loading) return false;
        Slot = slot;
        Time.timeScale = 1f;
        PlayerInputLock.Locked = false;
        PlayerInputLock.WeaponsBlocked = false;
        LoadingScreen.Load(d.scene);                       // снимет «с собой» текущего игрока -- ниже перезапишем
        Apply(d);
        return true;
    }

    // Мир из сохранения: флаги, ключи, задание сейчас; предметы, здоровье и место -- когда откроется сцена
    private static void Apply(Data d)
    {
        GameFlags.Clear();
        foreach (string f in d.flags) GameFlags.Set(f);
        QuestKeys.Clear();
        foreach (string k in d.keys) QuestKeys.Add(k);
        CheckpointState.Clear();
        QuestTracker.Track(d.trackedQuest);
        SceneCarry.Set(InventorySnapshot.Read(d.slots, d.ammo), d.health, d.scene);
        pending = d;
        lastScene = d.scene;                               // только что загрузились -- автосохранять тут нечего
        Loads++;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (Array.IndexOf(NoSave, scene.name) >= 0) { pending = null; return; }
        Data d = pending != null && pending.scene == scene.name ? pending : null;
        pending = null;
        bool autosave = d == null && Slot >= 0 && scene.name != lastScene;
        if (d == null && !autosave) return;
        CoroutineHost.Run(AfterLoad(scene.name, d));
    }

    // Через несколько кадров: сцена уже поставила игрока на старт, «с собой» разложено (SceneCarry)
    private static IEnumerator AfterLoad(string scene, Data d)
    {
        for (int i = 0; i < 4; i++) yield return null;
        if (SceneManager.GetActiveScene().name != scene) yield break;
        if (d != null)
        {
            if (d.hasPosition && Array.IndexOf(SceneStartOnly, scene) < 0) CastleRun.Move(d.position, d.yaw);
            yield break;
        }
        lastScene = scene;
        Data now = Capture();
        if (now != null && Slot >= 0) Write(Slot, now);
    }
}
