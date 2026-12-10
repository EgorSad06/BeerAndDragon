using NUnit.Framework;
using UnityEngine;

// Удар в голову (PlayerSlam): поиск головы и неуязвимость игрока.
public class HeadCrushTests
{
    [Test]
    public void HeadOf_PrefersMixamoHeadTop()
    {
        GameObject root = new GameObject("Skeleton");
        try
        {
            Transform hips = new GameObject("mixamorig:Hips").transform;
            hips.SetParent(root.transform);
            Transform head = new GameObject("mixamorig:Head").transform;
            head.SetParent(hips);
            Transform top = new GameObject("mixamorig:HeadTop_End").transform;
            top.SetParent(head);
            Assert.AreSame(top, PlayerSlam.HeadOf(root.transform));
            Assert.AreEqual(0.03f, PlayerSlam.TopOffset(top).y, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void HeadOf_FallsBackToHeadBone_ThenRoot()
    {
        GameObject root = new GameObject("Skeleton");
        try
        {
            Assert.AreSame(root.transform, PlayerSlam.HeadOf(root.transform), "головы нет -- сам объект");
            Transform head = new GameObject("Bip01 Head").transform;
            head.SetParent(root.transform);
            Assert.AreSame(head, PlayerSlam.HeadOf(root.transform));
            Assert.Greater(PlayerSlam.TopOffset(head).y, 0.1f, "от кости Head до макушки ещё череп");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void PlayerHealth_Invulnerable_IgnoresDamage()
    {
        GameObject go = new GameObject("Crusher");
        try
        {
            PlayerHealth health = go.AddComponent<PlayerHealth>();
            health.maxHealth = 100f;
            TestUtil.CallAwake(health);
            health.invulnerable = true;
            health.TakeDamage(500f);
            Assert.AreEqual(100f, health.Health);
            Assert.IsFalse(health.IsDead);
            health.invulnerable = false;
            health.TakeDamage(30f);
            Assert.AreEqual(70f, health.Health, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(go);
            PlayerInputLock.Locked = false;
        }
    }
}
