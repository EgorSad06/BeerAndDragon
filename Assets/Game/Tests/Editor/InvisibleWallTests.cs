using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Невидимая стена: держит физикой, а выстрел проходит насквозь и попадает в то, что за ней.
public class InvisibleWallTests
{
    private GameObject wall, target, gun;

    [SetUp]
    public void SetUp()
    {
        wall = new GameObject("Wall", typeof(BoxCollider));
        wall.AddComponent<InvisibleWall>();
        wall.transform.position = new Vector3(0f, 0f, 5f);
        wall.transform.localScale = new Vector3(10f, 10f, 0.5f);

        target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.position = new Vector3(0f, 0f, 10f);

        gun = new GameObject("Gun");
        gun.AddComponent<Weapon>();
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(wall);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(gun);
    }

    [Test]
    public void Wall_IsRecognised_AndOnIgnoreRaycastLayer()
    {
        GameObject fresh = new GameObject("Fresh", typeof(BoxCollider));
        try
        {
            InvisibleWall w = fresh.AddComponent<InvisibleWall>();
            typeof(InvisibleWall).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(w, null);
            Assert.AreEqual(InvisibleWall.Layer, fresh.layer);
            Assert.AreEqual(0.5f, fresh.GetComponent<BoxCollider>().center.y, 1e-4f, "ноль -- внизу стены");
            Assert.IsTrue(InvisibleWall.Is(fresh.GetComponent<Collider>()));
            Assert.IsFalse(InvisibleWall.Is(target.GetComponent<Collider>()));
        }
        finally
        {
            Object.DestroyImmediate(fresh);
        }
    }

    [Test]
    public void Shot_PassesThroughWall_HitsTargetBehind()
    {
        MethodInfo ray = typeof(Weapon).GetMethod("RaycastIgnoringOwner", BindingFlags.Instance | BindingFlags.NonPublic);
        object[] args = { Vector3.zero, Vector3.forward, null };
        bool hit = (bool)ray.Invoke(gun.GetComponent<Weapon>(), args);
        Assert.IsTrue(hit);
        Assert.AreEqual(target.transform, ((RaycastHit)args[2]).transform, "попали в куб за стеной, а не в стену");
    }

    [Test]
    public void Physics_StillBlocksBodies()
    {
        // обычный (не оружейный) запрос по всем слоям видит стену -- значит, и тела в неё упрутся
        Assert.IsTrue(Physics.CheckBox(new Vector3(0f, 0f, 5f), Vector3.one * 0.2f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore));
        Assert.IsFalse(wall.GetComponent<Collider>().isTrigger);
    }
}
