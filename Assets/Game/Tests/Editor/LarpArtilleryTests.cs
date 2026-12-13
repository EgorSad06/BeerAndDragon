using NUnit.Framework;
using UnityEngine;

// Мини-игра «батарея ларперов» (Lvl3_Bridge): кольцо-тайминг наводки, шанс поскользнуться в луже, тряска камеры
public class LarpArtilleryTests
{
    [Test]
    public void Ring_GrowsToEdgeOverDuration()
    {
        var r = new TimingRing(0.6f, 0.05f, 2f);
        Assert.AreEqual(0f, r.Radius(0f), 1e-5f);
        Assert.AreEqual(0.5f, r.Radius(1f), 1e-5f);
        Assert.AreEqual(1f, r.Radius(5f), 1e-5f);
    }

    [Test]
    public void Ring_JudgesEarlyHitLate()
    {
        var r = new TimingRing(0.6f, 0.05f, 1f);              // цель -- на 0.6 с, окно 0.55..0.65
        Assert.AreEqual(TimingRing.Result.Early, r.Judge(0.3f));
        Assert.AreEqual(TimingRing.Result.Early, r.Judge(0.54f));
        Assert.AreEqual(TimingRing.Result.Hit, r.Judge(0.56f));
        Assert.AreEqual(TimingRing.Result.Hit, r.Judge(0.6f));
        Assert.AreEqual(TimingRing.Result.Hit, r.Judge(0.64f));
        Assert.AreEqual(TimingRing.Result.Late, r.Judge(0.7f));
        Assert.IsTrue(r.InWindow(0.6f));
        Assert.IsFalse(r.InWindow(0.4f));
    }

    [Test]
    public void Ring_ExpiresOnlyAfterWindow()
    {
        var r = new TimingRing(0.5f, 0.1f, 1f);
        Assert.IsFalse(r.Expired(0.55f));
        Assert.IsFalse(r.Expired(0.59f));
        Assert.IsTrue(r.Expired(0.61f));
    }

    [Test]
    public void Slip_StandingNever_RunningLikely()
    {
        Assert.AreEqual(0f, LarpArtillery.SlipChance(0f, 4f, 7f, 0.3f, 0.9f));
        Assert.AreEqual(0.3f, LarpArtillery.SlipChance(4f, 4f, 7f, 0.3f, 0.9f), 1e-5f);
        Assert.Less(LarpArtillery.SlipChance(2f, 4f, 7f, 0.3f, 0.9f), 0.3f);
        Assert.AreEqual(0.9f, LarpArtillery.SlipChance(7f, 4f, 7f, 0.3f, 0.9f), 1e-5f);
        Assert.AreEqual(0.9f, LarpArtillery.SlipChance(12f, 4f, 7f, 0.3f, 0.9f), 1e-5f);
    }

    [Test]
    public void Shake_ZeroWithoutTrauma_StrongerWithMore()
    {
        var (rot0, pos0) = CameraBob.ShakeOffset(0f, 1.23f, 6f, 0.1f);
        Assert.AreEqual(Vector3.zero, rot0);
        Assert.AreEqual(Vector3.zero, pos0);
        float weak = 0f, strong = 0f;
        for (int i = 0; i < 200; i++)
        {
            weak += CameraBob.ShakeOffset(0.3f, i * 0.037f, 6f, 0.1f).rot.magnitude;
            strong += CameraBob.ShakeOffset(1f, i * 0.037f, 6f, 0.1f).rot.magnitude;
        }
        Assert.Greater(strong, weak * 5f, "сила -- в квадрате от встряски");
        for (int i = 0; i < 200; i++)
            Assert.LessOrEqual(CameraBob.ShakeOffset(1f, i * 0.05f, 6f, 0.1f).rot.magnitude, 6f * 1.6f);
    }

    [Test]
    public void Score_HitPlusOne_MissMinusOne_NotBelowZero()
    {
        Assert.AreEqual(1, LarpArtillery.NextScore(0, true));
        Assert.AreEqual(6, LarpArtillery.NextScore(5, true));
        Assert.AreEqual(4, LarpArtillery.NextScore(5, false));
        Assert.AreEqual(0, LarpArtillery.NextScore(0, false));
    }

    [Test]
    public void Telegram_AlwaysMoreThan35Covered()
    {
        for (int i = 0; i <= 100; i++)
        {
            int n = LarpArtillery.ReportedKills(i % 7, i / 100f);
            Assert.Greater(n, 35);
            Assert.Less(n, 64);
        }
        Assert.AreEqual(70, LarpArtillery.ReportedKills(70, 0.5f), "убило больше -- так и пишут");
        StringAssert.Contains("НАКРЫТО ВРАГОВ 47", LarpArtillery.Telegram(47));
    }
}
