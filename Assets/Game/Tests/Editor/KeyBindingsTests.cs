using NUnit.Framework;
using UnityEngine;

public class KeyBindingsTests
{
    [SetUp] public void Clean() => KeyBindings.ResetToDefaults();
    [TearDown] public void Restore() => KeyBindings.ResetToDefaults();

    [Test]
    public void Defaults_AreUnique_AndMapToThemselves()
    {
        var seen = new System.Collections.Generic.HashSet<KeyCode>();
        foreach (KeyBindings.Info i in KeyBindings.All)
        {
            Assert.IsTrue(seen.Add(i.key), "клавиша по умолчанию повторяется: " + i.key);
            Assert.AreEqual(i.key, KeyBindings.Key(i.act));
            Assert.AreEqual(i.key, KeyBindings.Map(i.key));
        }
        Assert.IsTrue(KeyBindings.IsDefault());
    }

    [Test]
    public void Rebind_MapsDefaultKeyToNewOne_OthersUntouched()
    {
        KeyBindings.Rebind(KeyBindings.Act.Interact, KeyCode.F);
        Assert.AreEqual(KeyCode.F, KeyBindings.Map(KeyCode.E), "поле useKey = E -- теперь F");
        Assert.AreEqual(KeyCode.Escape, KeyBindings.Map(KeyCode.Escape));
        Assert.AreEqual(KeyCode.Z, KeyBindings.Map(KeyCode.Z), "клавиши не из таблицы -- как есть");
        Assert.IsFalse(KeyBindings.IsDefault());
    }

    [Test]
    public void Rebind_TakenKey_Swaps()
    {
        KeyBindings.Act? swapped = KeyBindings.Rebind(KeyBindings.Act.Interact, KeyCode.Space);
        Assert.AreEqual(KeyBindings.Act.Jump, swapped);
        Assert.AreEqual(KeyCode.Space, KeyBindings.Key(KeyBindings.Act.Interact));
        Assert.AreEqual(KeyCode.E, KeyBindings.Key(KeyBindings.Act.Jump), "прыжок получил старую клавишу");
    }

    [Test]
    public void Escape_AndNone_CannotBeBound()
    {
        Assert.IsNull(KeyBindings.Rebind(KeyBindings.Act.Jump, KeyCode.Escape));
        Assert.AreEqual(KeyCode.Space, KeyBindings.Key(KeyBindings.Act.Jump));
        Assert.IsFalse(KeyBindings.Bindable(KeyCode.None));
        Assert.IsTrue(KeyBindings.Bindable(KeyCode.Mouse3));
    }

    [Test]
    public void Load_RestoresSaved()
    {
        KeyBindings.Rebind(KeyBindings.Act.Sprint, KeyCode.LeftAlt);
        KeyBindings.Load();
        Assert.AreEqual(KeyCode.LeftAlt, KeyBindings.Key(KeyBindings.Act.Sprint));
    }

    [Test]
    public void Glyphs_ExistForEveryCandidateThatNamesOne()
    {
        foreach (KeyCode k in KeyBindings.Candidates())
        {
            string g = KeyBindings.Glyph(k);
            Assert.IsFalse(string.IsNullOrEmpty(KeyBindings.Name(k)), "имя клавиши " + k);
            if (g != null) Assert.IsNotNull(KeyGlyphs.Sprite(g), "нет картинки " + g + " для " + k);
        }
    }

    [Test]
    public void Prompts_ShowBoundKey()
    {
        KeyBindings.Rebind(KeyBindings.Act.Interact, KeyCode.G);
        var parts = KeyGlyphs.Split("E -- взять снаряд");
        Assert.AreEqual("g", parts[0].key, "в подсказке -- назначенная клавиша");
        var fixedParts = KeyGlyphs.Split("D  F  J  K", false);
        Assert.AreEqual("d", fixedParts[0].key, "свои клавиши -- как написаны");

        KeyBindings.Rebind(KeyBindings.Act.Interact, KeyCode.Delete);    // картинки нет -- словами
        parts = KeyGlyphs.Split("[E] Поговорить");
        Assert.IsNull(parts[0].key);
        Assert.AreEqual("[Delete]", parts[0].text);
    }
}
