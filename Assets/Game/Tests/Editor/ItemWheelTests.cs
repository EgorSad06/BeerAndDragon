using NUnit.Framework;
using UnityEngine;

// Колесо предметов на Tab (ItemWheel): сектор по направлению мыши и предметы из инвентаря для него
public class ItemWheelTests
{
    private GameObject go;
    private Inventory inv;
    private PlayerStatusEffects effects;
    private ItemDefinition cigs, energy, whiskey, sword;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("WheelTest");
        effects = go.AddComponent<PlayerStatusEffects>();
        inv = go.AddComponent<Inventory>();
        inv.hotbarSize = 3;
        inv.backpackSize = 3;
        TestUtil.CallAwake(inv);
        cigs = TestUtil.MakeItem("Cigarettes", 5);
        cigs.effect = ItemDefinition.ConsumableEffect.Heal;
        energy = TestUtil.MakeItem("Energy", 3);
        energy.effect = ItemDefinition.ConsumableEffect.SpeedBoost;
        whiskey = TestUtil.MakeItem("Whiskey", 3);
        whiskey.effect = ItemDefinition.ConsumableEffect.DamageBoost;
        sword = TestUtil.MakeItem("Sword", 1, ItemDefinition.ItemKind.Weapon);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(go);
        foreach (var d in new[] { cigs, energy, whiskey, sword }) Object.DestroyImmediate(d);
    }

    [Test]
    public void Sector_DeadZone_NoSelection()
    {
        Assert.AreEqual(-1, ItemWheel.Sector(Vector2.zero, 0.3f));
        Assert.AreEqual(-1, ItemWheel.Sector(new Vector2(0.1f, 0.2f), 0.3f));
    }

    [TestCase(-1f, 1f, 0)]     // влево-вверх -- энергетик
    [TestCase(-1f, 0f, 0)]
    [TestCase(0f, -1f, 1)]     // вниз -- сигареты
    [TestCase(-0.5f, -1f, 1)]
    [TestCase(1f, 1f, 2)]      // вправо-вверх -- виски
    [TestCase(1f, -0.2f, 2)]
    public void Sector_ByDirection(float x, float y, int expected)
    {
        Assert.AreEqual(expected, ItemWheel.Sector(new Vector2(x, y), 0.3f));
    }

    [Test]
    public void Sector_BordersMatchSketch()
    {
        // прямо вверх -- граница энергетик|виски, по часовой -- виски
        Assert.AreEqual(2, ItemWheel.Sector(new Vector2(0.01f, 1f), 0.3f));
        Assert.AreEqual(0, ItemWheel.Sector(new Vector2(-0.01f, 1f), 0.3f));
    }

    [Test]
    public void Entries_ThreeItems_InSketchOrder()
    {
        Assert.AreEqual(3, ItemWheel.Entries.Length);
        Assert.AreEqual(ItemDefinition.ConsumableEffect.SpeedBoost, ItemWheel.Entries[0].effect);
        Assert.AreEqual(ItemDefinition.ConsumableEffect.Heal, ItemWheel.Entries[1].effect);
        Assert.AreEqual(ItemDefinition.ConsumableEffect.DamageBoost, ItemWheel.Entries[2].effect);
        for (int i = 0; i < 3; i++)
            Assert.AreEqual(i, ItemWheel.Sector(new Vector2(Mathf.Cos(ItemWheel.Entries[i].angle * Mathf.Deg2Rad),
                Mathf.Sin(ItemWheel.Entries[i].angle * Mathf.Deg2Rad)), 0.3f), "центр сектора -- в своём секторе");
    }

    [Test]
    public void FindConsumable_AndCountOf_AcrossSlots()
    {
        inv.Add(sword, 1, silent: true);
        inv.Add(cigs, 7, silent: true);           // 5 + 2 в двух ячейках
        inv.Add(whiskey, 1, silent: true);
        Assert.AreSame(cigs, inv.FindConsumable(ItemDefinition.ConsumableEffect.Heal));
        Assert.AreSame(whiskey, inv.FindConsumable(ItemDefinition.ConsumableEffect.DamageBoost));
        Assert.IsNull(inv.FindConsumable(ItemDefinition.ConsumableEffect.SpeedBoost));
        Assert.AreEqual(7, inv.CountOf(cigs));
        Assert.AreEqual(0, inv.CountOf(energy));
        Assert.AreEqual(0, inv.CountOf(null));
    }

    [Test]
    public void UseItem_TakesOne_FromAnySlot()
    {
        TestUtil.CallAwake(effects);
        inv.effects = effects;
        inv.Add(sword, 1, silent: true);
        inv.Add(energy, 2, silent: true);
        Assert.IsTrue(inv.UseItem(energy));
        Assert.AreEqual(1, inv.CountOf(energy));
        Assert.IsTrue(inv.UseItem(energy));
        Assert.AreEqual(0, inv.CountOf(energy));
        Assert.IsFalse(inv.UseItem(energy), "кончились");
        Assert.IsFalse(inv.UseItem(null));
    }

    [Test]
    public void Weapons_ListsWeaponsInSlotOrder()
    {
        inv.Add(cigs, 1, silent: true);
        inv.Add(sword, 1, silent: true);
        var w = inv.Weapons();
        Assert.AreEqual(1, w.Count);
        Assert.AreSame(sword, w[0]);
    }

    [Test]
    public void JournalKey_IsJ()
    {
        Assert.AreEqual(KeyCode.J, inv.journalKey);
    }
}
