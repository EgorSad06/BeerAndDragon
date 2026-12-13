using NUnit.Framework;
using UnityEngine;

public class PlayerHealthTests
{
    private GameObject go;
    private PlayerHealth health;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("HealthTest");
        health = go.AddComponent<PlayerHealth>();
        health.maxHealth = 100f;
        TestUtil.CallAwake(health);
        now = 10f;
        PlayerHealth.Clock = () => now;
    }

    private float now;

    [TearDown]
    public void TearDown()
    {
        PlayerHealth.Clock = () => Time.time;
        Object.DestroyImmediate(go);
        PlayerInputLock.Locked = false; // смерть блокирует ввод -- возвращаем как было
    }

    [Test]
    public void StartsWithMaxHealth()
    {
        Assert.AreEqual(100f, health.Health);
        Assert.IsFalse(health.IsDead);
        Assert.IsFalse(health.CanHeal);
    }

    [Test]
    public void TakeDamage_ReducesHealth()
    {
        health.TakeDamage(30f);
        Assert.AreEqual(70f, health.Health, 0.001f);
        Assert.IsTrue(health.CanHeal);
    }

    [Test]
    public void TakeDamage_NegativeOrZero_Ignored()
    {
        health.TakeDamage(-50f);
        health.TakeDamage(0f);
        Assert.AreEqual(100f, health.Health);
    }

    [Test]
    public void Heal_IsClampedToMax()
    {
        health.TakeDamage(10f);
        health.Heal(500f);
        Assert.AreEqual(100f, health.Health);
    }

    [Test]
    public void LethalDamage_KillsAndClampsToZero()
    {
        int damagedEvents = 0, diedEvents = 0;
        health.Damaged += _ => damagedEvents++;
        health.Died += () => diedEvents++;

        health.TakeDamage(250f);

        Assert.AreEqual(0f, health.Health);
        Assert.IsTrue(health.IsDead);
        Assert.AreEqual(1, damagedEvents);
        Assert.AreEqual(1, diedEvents);
    }

    [Test]
    public void Volley_WithinWindow_CountsAsOneHit()
    {
        int events = 0;
        health.Damaged += _ => events++;
        health.TakeDamage(12f);           // три стрелы: 0, 0.1, 0.29 с
        now += 0.1f;
        health.TakeDamage(12f);
        now += 0.19f;
        health.TakeDamage(12f);
        Assert.AreEqual(88f, health.Health, 0.001f, "залп -- как одна стрела");
        Assert.AreEqual(1, events);
    }

    [Test]
    public void AfterWindow_NextHitCountsAgain()
    {
        health.TakeDamage(12f);
        now += 0.31f;
        health.TakeDamage(12f);
        Assert.AreEqual(76f, health.Health, 0.001f);
    }

    [Test]
    public void StrongerHitInWindow_AddsOnlyDifference()
    {
        float last = 0f;
        health.Damaged += a => last = a;
        health.TakeDamage(12f);
        now += 0.05f;
        health.TakeDamage(30f);           // удар мечом сразу за стрелой -- итого как самое сильное
        Assert.AreEqual(70f, health.Health, 0.001f);
        Assert.AreEqual(18f, last, 0.001f);
        now += 0.05f;
        health.TakeDamage(500f);          // смертельное -- всё равно смерть
        Assert.IsTrue(health.IsDead);
    }

    [Test]
    public void DeadPlayer_IgnoresDamageAndHealing()
    {
        health.TakeDamage(200f);
        health.TakeDamage(10f);
        health.Heal(50f);

        Assert.AreEqual(0f, health.Health);
        Assert.IsFalse(health.CanHeal);
    }
}
