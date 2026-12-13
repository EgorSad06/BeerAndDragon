using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Снимок того, что у игрока с собой: предметы по слотам и патроны каждого оружия (в магазине и в запасе).
// Capture -- снять, Apply -- разложить обратно (оружие, которое уже есть в руках, но которого нет в снимке, остаётся).
// Им пользуются сохранение у двери (CheckpointState) и переход между сценами (SceneCarry).
public sealed class InventorySnapshot
{
    private struct Slot { public ItemDefinition item; public int count; }
    private struct Rounds { public int magazine, reserve; }

    private readonly List<Slot> slots = new List<Slot>();
    private readonly Dictionary<string, Rounds> ammo = new Dictionary<string, Rounds>();

    public static InventorySnapshot Capture(Inventory inv)
    {
        if (inv == null || inv.Slots == null) return null;
        var s = new InventorySnapshot();
        foreach (InventorySlot slot in inv.Slots)
            s.slots.Add(new Slot { item = slot.IsEmpty ? null : slot.item, count = slot.IsEmpty ? 0 : slot.count });
        foreach (Weapon w in inv.transform.root.GetComponentsInChildren<Weapon>(true))
            s.ammo[Key(w)] = new Rounds { magazine = w.CurrentAmmo, reserve = w.ReserveAmmo };
        return s;
    }

    public int CountOf(ItemDefinition item)
    {
        int n = 0;
        foreach (Slot s in slots) if (s.item == item) n += s.count;
        return n;
    }

    public void Apply(Inventory inv)
    {
        if (inv == null) return;
        var items = new List<(ItemDefinition, int)>();
        foreach (Slot s in slots) items.Add((s.item, s.count));
        inv.RestoreSlots(items);
        foreach (Weapon w in inv.transform.root.GetComponentsInChildren<Weapon>(true))
            if (ammo.TryGetValue(Key(w), out Rounds r)) w.SetAmmo(r.magazine, r.reserve);
    }

    private static string Key(Weapon w) => w.name.Replace("(Clone)", "").Trim();

    // ---- в файл сохранения (SaveGame): предметы -- по имени ассета (ItemCatalog), патроны -- по имени оружия
    public void Write(List<SavedSlot> outSlots, List<SavedAmmo> outAmmo)
    {
        foreach (Slot s in slots) outSlots.Add(new SavedSlot { item = s.item != null ? s.item.name : "", count = s.count });
        foreach (var kv in ammo) outAmmo.Add(new SavedAmmo { weapon = kv.Key, magazine = kv.Value.magazine, reserve = kv.Value.reserve });
    }

    public static InventorySnapshot Read(List<SavedSlot> inSlots, List<SavedAmmo> inAmmo)
    {
        var s = new InventorySnapshot();
        if (inSlots != null)
            foreach (SavedSlot slot in inSlots)
            {
                ItemDefinition item = string.IsNullOrEmpty(slot.item) ? null : ItemCatalog.Find(slot.item);
                s.slots.Add(new Slot { item = item, count = item != null ? slot.count : 0 });
            }
        if (inAmmo != null)
            foreach (SavedAmmo a in inAmmo)
                if (!string.IsNullOrEmpty(a.weapon)) s.ammo[a.weapon] = new Rounds { magazine = a.magazine, reserve = a.reserve };
        return s;
    }
}

[System.Serializable] public class SavedSlot { public string item; public int count; }
[System.Serializable] public class SavedAmmo { public string weapon; public int magazine, reserve; }

// Что взять с собой в следующую сцену: предметы, патроны и здоровье (сами по себе между сценами они не переходят --
// в каждой сцене свой игрок). Снимок снимается сам перед любым переходом (SceneTransition.Load, LoadingScreen.Load:
// Capture) и сам раскладывается в новой сцене кадром позже (когда инвентарь уже выдал стартовый набор, Inventory.Start).
// Сцены, которые выдают своё оружие (мост, крыша -- WeaponGift), зовут Restore сами в нужный момент: за одну загрузку
// снимок раскладывается один раз, кто первый. Здоровье -- как было при уходе; умер и сцена грузится заново -- предметы
// те же, что были на входе, а здоровье полное (иначе можно застрять с 5 HP). Сохранение у двери замка (CheckpointState)
// важнее снимка входа. Новая игра / загрузка сохранения -- Clear / Set (SaveGame). Сон-обучение с собой ничего не даёт
// (DontCarry).
public static class SceneCarry
{
    private static string toScene;
    private static InventorySnapshot snapshot;
    private static float health = -1f;
    private static int arrivals;              // сколько раз этот снимок уже раскладывали (0 -- ещё не пришли)
    private static bool appliedThisLoad;

    public static bool DontCarry;             // переход без снимка (из сна-обучения); сбрасывается при загрузке сцены
    public static int Applied { get; private set; }     // для проверок: сколько раз разложили
    public static float LastHealth => health;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        Clear();
        Applied = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static void Clear()
    {
        toScene = null;
        snapshot = null;
        health = -1f;
        arrivals = 0;
        DontCarry = false;
    }

    public static bool HasFor(string scene) => snapshot != null && toScene == scene;

    public static void Save(Inventory inv, string scene)
    {
        InventorySnapshot s = InventorySnapshot.Capture(inv);
        if (s == null) return;
        snapshot = s;
        PlayerHealth hp = inv.transform.root.GetComponentInChildren<PlayerHealth>();
        health = hp != null && !hp.IsDead ? hp.Health : -1f;
        toScene = scene;
        arrivals = 0;
    }

    // Готовый снимок (загрузка сохранения): что разложить в сцене scene
    public static void Set(InventorySnapshot s, float hp, string scene)
    {
        snapshot = s;
        health = hp;
        toScene = scene;
        arrivals = 0;
    }

    // Перед переходом в scene: снять с игрока текущей сцены. Та же сцена заново (смерть) -- остаётся снимок входа;
    // игрока нет или он мёртв -- не трогаем
    public static void Capture(string scene)
    {
        if (string.IsNullOrEmpty(scene)) return;
        if (DontCarry) { Clear(); DontCarry = true; return; }
        if (scene == SceneManager.GetActiveScene().name) return;
        PlayerHealth p = Object.FindFirstObjectByType<PlayerHealth>();
        if (p == null || p.IsDead) return;
        Inventory inv = p.transform.root.GetComponentInChildren<Inventory>();
        if (inv != null) Save(inv, scene);
    }

    public static bool Restore(Inventory inv, string scene)
    {
        if (!HasFor(scene) || inv == null || appliedThisLoad) return false;
        appliedThisLoad = true;
        snapshot.Apply(inv);
        PlayerHealth hp = inv.transform.root.GetComponentInChildren<PlayerHealth>();
        if (hp != null && arrivals == 0 && health > 0f) hp.SetHealth(health);
        arrivals++;
        Applied++;
        return true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        appliedThisLoad = false;
        DontCarry = false;
        if (!HasFor(scene.name)) return;
        CoroutineHost.Run(ApplyLater(scene.name));
    }

    // кадром позже: инвентарь уже выдал стартовый набор; сохранение у двери (замок) -- важнее снимка входа
    private static System.Collections.IEnumerator ApplyLater(string scene)
    {
        yield return null;
        if (SceneManager.GetActiveScene().name != scene) yield break;
        PlayerHealth p = Object.FindFirstObjectByType<PlayerHealth>();
        Inventory inv = p != null ? p.transform.root.GetComponentInChildren<Inventory>() : null;
        if (inv == null) yield break;
        if (CheckpointState.Restore(inv)) { appliedThisLoad = true; arrivals++; yield break; }
        Restore(inv, scene);
    }
}
