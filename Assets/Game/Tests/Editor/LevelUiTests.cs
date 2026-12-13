using NUnit.Framework;
using UnityEngine;

// UI уровня: выбор темы по сцене, картинки темы на месте, бумажка помещается на экран,
// быстрый перенос предметов (Shift+клик) между хотбаром и рюкзаком.
public class LevelUiTests
{
    [TestCase("Lvl1", LevelUiStyle.Forest)]
    [TestCase("Lvl2", LevelUiStyle.CatHead)]
    [TestCase("Lvl3", LevelUiStyle.War)]
    [TestCase("SampleScene", LevelUiStyle.Default)]
    [TestCase("Lvl2_Corridor", LevelUiStyle.Default)]
    [TestCase("MainMenu", LevelUiStyle.Default)]
    [TestCase("", LevelUiStyle.Default)]
    [TestCase(null, LevelUiStyle.Default)]
    public void StyleForScene(string scene, LevelUiStyle expected)
    {
        Assert.AreEqual(expected, LevelUiTheme.StyleForScene(scene));
    }

    [Test]
    public void DefaultStyle_HasNoTheme_OldHudStays()
    {
        Assert.IsNull(LevelUiTheme.For(LevelUiStyle.Default));
        Assert.IsNull(LevelUiTheme.ForScene("SampleScene"));
    }

    [TestCase(LevelUiStyle.Forest)]
    [TestCase(LevelUiStyle.CatHead)]
    [TestCase(LevelUiStyle.War)]
    public void Theme_AllSpritesLoad(LevelUiStyle style)
    {
        LevelUiTheme t = LevelUiTheme.For(style);
        Assert.AreEqual(style, t.style);
        Assert.IsNotNull(t.Load(t.paperSprite), "бумажка");
        if (t.itemFrameSprite != null) Assert.IsNotNull(t.Load(t.itemFrameSprite), "рамка предмета");
        if (t.weaponFrame != null) Assert.IsNotNull(t.Load(t.weaponFrame), "рамка оружия");
        if (t.wheelCenter != null) Assert.IsNotNull(t.Load(t.wheelCenter), "середина колеса");
        if (t.wheelLine != null) Assert.IsNotNull(t.Load(t.wheelLine), "разделитель колеса");
        if (t.ammoIcon != null) Assert.IsNotNull(t.Load(t.ammoIcon), "значок патронов");
        if (t.ammoIconReload != null) Assert.IsNotNull(t.Load(t.ammoIconReload), "значок перезарядки");
        if (t.paperBackground != null) Assert.IsNotNull(t.Load(t.paperBackground), "фон бумажки");
        if (t.portraitFrame != null) Assert.IsNotNull(t.Load(t.portraitFrame), "рамка портрета");
        if (t.pauseButtons == PauseButtonStyle.Disc) Assert.IsNotNull(t.Load(t.pauseButtonSprite), "диск");
        if (t.pauseButtons == PauseButtonStyle.AmmoBox)
        {
            Assert.IsNotNull(t.Load(t.pauseButtonSprite), "ящик");
            Assert.IsNotNull(t.Load(t.pauseButtonHoverSprite), "открытый ящик");
        }
        Assert.IsFalse(string.IsNullOrEmpty(t.paperTitle));
    }

    // Lvl3: свой HUD целиком -- рамка оружия из черепов размером с лягушачью на Lvl2, окно внутри картинки
    [Test]
    public void War_HasOwnHud()
    {
        LevelUiTheme war = LevelUiTheme.For(LevelUiStyle.War);
        Sprite frame = war.Load(war.weaponFrame);
        Assert.IsNotNull(frame);
        RectInt w = war.weaponFrameWindowPx;
        Assert.That(w.xMin > 0 && w.yMin > 0 && w.xMax < frame.rect.width && w.yMax < frame.rect.height, "окно внутри рамки");
        Assert.AreEqual(frame.rect.width, frame.texture.width, "без подгонки к степени двойки");
        // лягушачья рамка: 430x425 x WeaponFrame.Scale, сама полоса -- 430x353 (лягушки торчат сверху и снизу)
        Vector2 size = frame.rect.size * war.weaponFrameScale;
        Assert.AreEqual(430f * WeaponFrame.Scale, size.x, 8f, "по ширине -- как рамка на Lvl2");
        Assert.That(size.y, Is.InRange(353f * WeaponFrame.Scale, 425f * WeaponFrame.Scale), "по высоте -- как рамка на Lvl2");
        Assert.IsNotNull(war.ammoIconReload);
        Assert.AreEqual(PauseButtonStyle.AmmoBox, war.pauseButtons, "пауза -- ящики с патронами");
    }

    [Test]
    public void CatHead_HasOwnPauseAndPortrait_ForestKeepsHands()
    {
        LevelUiTheme cat = LevelUiTheme.For(LevelUiStyle.CatHead);
        LevelUiTheme forest = LevelUiTheme.For(LevelUiStyle.Forest);
        Assert.AreEqual(PauseButtonStyle.Disc, cat.pauseButtons);
        Assert.AreEqual(PauseButtonStyle.Hands, forest.pauseButtons);
        Assert.IsNotNull(cat.portraitFrame);
        Assert.IsTrue(cat.paperSliced, "окно Win7 тянется по 9-slice");
        Vector4 b = cat.Load(cat.paperSprite).border;
        Assert.Greater(b.w, 40f, "заголовок окна не тянется");
        Assert.Greater(b.z, 150f, "кнопки окна не тянутся");
    }

    // Бумажка журнала (J) помещается на экран 1920x1080 справа, под рамкой оружия слева место остаётся.
    // Свиток смерти (Lvl3) -- шире (смерть вокруг свитка), место под задания на нём меньше.
    [TestCase(LevelUiStyle.Forest, 0.4f, 400f)]
    [TestCase(LevelUiStyle.CatHead, 0.4f, 400f)]
    [TestCase(LevelUiStyle.War, 0.47f, 330f)]
    public void Paper_FitsScreen(LevelUiStyle style, float maxWidth, float minContent)
    {
        LevelUiTheme t = LevelUiTheme.For(style);
        Assert.LessOrEqual(t.paperSize.y, 1080f - 2f * 50f, "по высоте");
        Assert.LessOrEqual(t.paperSize.x, 1920f * maxWidth, "по ширине -- справа, не на весь экран");
        float contentH = t.paperSize.y - t.contentInsets.y - t.contentInsets.w;
        Assert.Greater(contentH, minContent, "под задания есть место");
        Assert.Greater(t.paperSize.x - t.contentInsets.x - t.contentInsets.z, 330f, "и по ширине");
    }

    // ---- Shift+клик: Inventory.QuickMove ----

    private GameObject go;
    private Inventory inv;
    private ItemDefinition cigs, monster;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("QuickMoveTest");
        inv = go.AddComponent<Inventory>();
        inv.hotbarSize = 2;
        inv.backpackSize = 3;
        TestUtil.CallAwake(inv);
        cigs = TestUtil.MakeItem("Cigarettes", 5);
        monster = TestUtil.MakeItem("Monster", 3);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(cigs);
        Object.DestroyImmediate(monster);
    }

    [Test]
    public void QuickMove_FromHotbar_GoesToFirstFreeBackpackSlot()
    {
        inv.Slots[0].item = monster; inv.Slots[0].count = 2;
        inv.Slots[2].item = cigs; inv.Slots[2].count = 1;

        Assert.IsTrue(inv.QuickMove(0));

        Assert.IsTrue(inv.Slots[0].IsEmpty);
        Assert.AreSame(monster, inv.Slots[3].item);
        Assert.AreEqual(2, inv.Slots[3].count);
    }

    [Test]
    public void QuickMove_FromBackpack_GoesToHotbar()
    {
        inv.Slots[4].item = cigs; inv.Slots[4].count = 3;

        Assert.IsTrue(inv.QuickMove(4));

        Assert.AreSame(cigs, inv.Slots[0].item);
        Assert.AreEqual(3, inv.Slots[0].count);
        Assert.IsTrue(inv.Slots[4].IsEmpty);
    }

    [Test]
    public void QuickMove_TopsUpSameStack_RestToEmptySlot()
    {
        inv.Slots[0].item = cigs; inv.Slots[0].count = 4;
        inv.Slots[2].item = cigs; inv.Slots[2].count = 3;     // до полной не хватает 2

        Assert.IsTrue(inv.QuickMove(0));

        Assert.AreEqual(5, inv.Slots[2].count);
        Assert.AreSame(cigs, inv.Slots[3].item);
        Assert.AreEqual(2, inv.Slots[3].count);
        Assert.IsTrue(inv.Slots[0].IsEmpty);
    }

    [Test]
    public void QuickMove_PartialWhenOnlyStackRoom()
    {
        inv.Slots[0].item = cigs; inv.Slots[0].count = 4;
        inv.Slots[2].item = cigs; inv.Slots[2].count = 4;
        inv.Slots[3].item = monster; inv.Slots[3].count = 1;
        inv.Slots[4].item = monster; inv.Slots[4].count = 1;

        Assert.IsTrue(inv.QuickMove(0));

        Assert.AreEqual(5, inv.Slots[2].count);
        Assert.AreEqual(3, inv.Slots[0].count, "что не влезло -- осталось на месте");
    }

    [Test]
    public void QuickMove_NoRoom_ReturnsFalse_NothingChanges()
    {
        inv.Slots[0].item = cigs; inv.Slots[0].count = 1;
        for (int i = 2; i < 5; i++) { inv.Slots[i].item = monster; inv.Slots[i].count = 3; }

        Assert.IsFalse(inv.QuickMove(0));
        Assert.AreEqual(1, inv.Slots[0].count);
    }

    [Test]
    public void QuickMove_EmptyOrBadIndex_ReturnsFalse()
    {
        Assert.IsFalse(inv.QuickMove(0));
        Assert.IsFalse(inv.QuickMove(-1));
        Assert.IsFalse(inv.QuickMove(99));
    }

    [Test]
    public void QuickMove_RaisesChanged()
    {
        int changed = 0;
        inv.Changed += () => changed++;
        inv.Slots[1].item = monster; inv.Slots[1].count = 1;

        inv.QuickMove(1);

        Assert.AreEqual(1, changed);
    }
}
