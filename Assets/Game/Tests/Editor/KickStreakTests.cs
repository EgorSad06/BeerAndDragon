using NUnit.Framework;
using UnityEngine;

// Стрик подката: ступени (KickStreakTiers) и то, как бонусы доходят до игрока
// (PlayerStatusEffects -- скорость и урон, PlayerHealth -- входящий урон).
public class KickStreakTests
{
    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(2, 1)]
    [TestCase(3, 2)]
    [TestCase(5, 2)]
    [TestCase(6, 3)]
    [TestCase(8, 3)]
    [TestCase(9, 4)]
    [TestCase(40, 4)]
    public void LevelFor_Thresholds_1_3_6_9(int kicks, int level)
    {
        Assert.AreEqual(level, KickStreakTiers.LevelFor(kicks));
    }

    [Test]
    public void NoStreak_NoBonuses()
    {
        KickStreakTiers.Tier t = KickStreakTiers.For(0);
        Assert.AreEqual(1f, t.speed);
        Assert.AreEqual(1f, t.damageDealt);
        Assert.AreEqual(1f, t.damageTaken);
        Assert.AreEqual(0f, t.fovAdd);
        Assert.AreEqual(0f, t.lines);
    }

    [Test]
    public void Tiers_MatchDesign()
    {
        // 1 белый "kill"; 3 жёлтый "not bad"; 6 красный "amazing"; 9 синий "WHO ARE YOU?" -- урон +35%, защита 35%
        Assert.AreEqual(4, KickStreakTiers.All.Length);
        Assert.AreEqual("kill", KickStreakTiers.For(1).label);
        Assert.AreEqual("not bad", KickStreakTiers.For(3).label);
        Assert.AreEqual("amazing", KickStreakTiers.For(6).label);
        Assert.AreEqual("WHO ARE YOU?", KickStreakTiers.For(9).label);
        Assert.AreEqual(Color.white, KickStreakTiers.For(1).smoke);
        Assert.AreEqual(1f, KickStreakTiers.For(1).damageDealt);
        Assert.Greater(KickStreakTiers.For(3).speed, 1f);
        Assert.Greater(KickStreakTiers.For(3).damageDealt, 1f);
        Assert.AreEqual(1.25f, KickStreakTiers.For(6).damageDealt, 1e-4f);
        Assert.AreEqual(0.75f, KickStreakTiers.For(6).damageTaken, 1e-4f);
        Assert.AreEqual(1.35f, KickStreakTiers.For(9).damageDealt, 1e-4f);
        Assert.AreEqual(0.65f, KickStreakTiers.For(9).damageTaken, 1e-4f);
    }

    [Test]
    public void Tiers_NeverGetWorse()
    {
        for (int i = 1; i < KickStreakTiers.All.Length; i++)
        {
            KickStreakTiers.Tier a = KickStreakTiers.All[i - 1], b = KickStreakTiers.All[i];
            Assert.Greater(b.kicks, a.kicks);
            Assert.Greater(b.fovAdd, a.fovAdd, "обзор растёт");
            Assert.GreaterOrEqual(b.speed, a.speed);
            Assert.GreaterOrEqual(b.damageDealt, a.damageDealt);
            Assert.LessOrEqual(b.damageTaken, a.damageTaken);
            Assert.GreaterOrEqual(b.lines, a.lines);
        }
    }

    [Test]
    public void SmokeColors_DifferPerTier()
    {
        for (int i = 0; i < KickStreakTiers.All.Length; i++)
            for (int j = i + 1; j < KickStreakTiers.All.Length; j++)
                Assert.AreNotEqual(KickStreakTiers.All[i].smoke, KickStreakTiers.All[j].smoke);
    }

    [Test]
    public void PlayerHealth_IncomingMultiplier_ReducesDamage()
    {
        GameObject go = new GameObject("StreakHealth");
        try
        {
            PlayerHealth health = go.AddComponent<PlayerHealth>();
            health.maxHealth = 100f;
            TestUtil.CallAwake(health);
            health.incomingDamageMultiplier = KickStreakTiers.For(9).damageTaken;
            float reported = -1f;
            health.Damaged += a => reported = a;
            health.TakeDamage(20f);
            Assert.AreEqual(87f, health.Health, 1e-3f);
            Assert.AreEqual(13f, reported, 1e-3f, "Damaged сообщает урон после снижения");
        }
        finally
        {
            Object.DestroyImmediate(go);
            PlayerInputLock.Locked = false;
        }
    }

    [Test]
    public void StatusEffects_StreakSpeed_StacksWithEnergyDrink()
    {
        GameObject go = new GameObject("StreakStatus");
        try
        {
            go.AddComponent<Rigidbody>();
            KnightMovement movement = go.AddComponent<KnightMovement>();
            movement.walkSpeed = 5f;
            movement.sprintSpeed = 8f;
            movement.slideSpeed = 12f;
            movement.crouchSpeed = 2f;
            PlayerStatusEffects status = go.AddComponent<PlayerStatusEffects>();
            TestUtil.CallAwake(status);

            status.SetStreak(1.5f, 18f, 1.35f);
            Assert.AreEqual(7.5f, movement.walkSpeed, 1e-4f);
            Assert.AreEqual(18f, movement.slideSpeed, 1e-4f);
            Assert.AreEqual(1.35f, status.DamageMultiplier, 1e-4f);

            status.ApplySpeedBoost(2f, 5f);
            Assert.AreEqual(15f, movement.walkSpeed, 1e-4f, "энергетик и стрик перемножаются");

            status.SetStreak(1f, 0f, 1f);
            Assert.AreEqual(10f, movement.walkSpeed, 1e-4f, "стрик кончился -- остался только энергетик");
            Assert.AreEqual(1f, status.DamageMultiplier);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
