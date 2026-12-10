using NUnit.Framework;
using UnityEngine;

// Виски (PlayerStatusEffects.ApplyDrunk): урон выше на время, "кураж" камеры нарастает и спадает, стакается со стриком.
public class WhiskeyTests
{
    private GameObject go;
    private PlayerStatusEffects status;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("Drinker");
        status = go.AddComponent<PlayerStatusEffects>();
        TestUtil.CallAwake(status);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Drink_RaisesDamage_UntilItWearsOff()
    {
        Assert.AreEqual(1f, status.DamageMultiplier);
        status.ApplyDrunk(1.5f, 12f);
        Assert.AreEqual(1.5f, status.DamageMultiplier, 1e-4f);
        status.TickDrunk(11.9f);
        Assert.AreEqual(1.5f, status.DamageMultiplier, 1e-4f);
        status.TickDrunk(0.2f);
        Assert.AreEqual(1f, status.DamageMultiplier, 1e-4f, "время вышло -- урон обычный");
    }

    [Test]
    public void Drunkenness_FadesIn_ThenOut()
    {
        status.ApplyDrunk(1.5f, 5f);
        Assert.AreEqual(0f, status.Drunkenness, "сразу после глотка ещё трезв");
        status.TickDrunk(status.drunkFadeIn * 0.5f);
        Assert.AreEqual(0.5f, status.Drunkenness, 1e-3f);
        status.TickDrunk(status.drunkFadeIn);
        Assert.AreEqual(1f, status.Drunkenness, 1e-4f);
        status.TickDrunk(10f);                                  // эффект кончился в этом шаге
        status.TickDrunk(status.drunkFadeOut * 0.5f);
        Assert.AreEqual(0.5f, status.Drunkenness, 1e-3f, "отпускает постепенно");
        status.TickDrunk(status.drunkFadeOut);
        Assert.AreEqual(0f, status.Drunkenness);
    }

    [Test]
    public void SecondBottle_AddsTime_CappedByMax()
    {
        status.ApplyDrunk(1.5f, 12f);
        status.ApplyDrunk(1.5f, 12f);
        Assert.AreEqual(24f, status.DrunkRemaining, 1e-4f);
        status.ApplyDrunk(1.5f, 100f);
        Assert.AreEqual(status.maxBoostTime, status.DrunkRemaining, 1e-4f);
    }

    [Test]
    public void Whiskey_StacksWithKickStreak()
    {
        status.SetStreak(1f, 0f, 1.35f);
        status.ApplyDrunk(1.5f, 12f);
        Assert.AreEqual(1.35f * 1.5f, status.DamageMultiplier, 1e-4f);
    }
}
