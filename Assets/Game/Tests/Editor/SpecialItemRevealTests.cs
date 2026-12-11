using NUnit.Framework;
using UnityEngine;

public class SpecialItemRevealTests
{
    [Test]
    public void Click_CountsOnlyOnTheItem()
    {
        var ray = new Ray(Vector3.zero, Vector3.forward);
        Assert.IsTrue(SpecialItemReveal.RayHitsSphere(ray, new Vector3(0.3f, 0f, 5f), 1f), "луч рядом с центром -- попал");
        Assert.IsFalse(SpecialItemReveal.RayHitsSphere(ray, new Vector3(2f, 0f, 5f), 1f), "мимо");
        Assert.IsFalse(SpecialItemReveal.RayHitsSphere(ray, new Vector3(0f, 0f, -5f), 1f), "за спиной не считается");
    }

    [Test]
    public void Pop_StartsAtZero_EndsAtOne_Overshoots()
    {
        Assert.AreEqual(0f, SpecialItemReveal.EaseOutBack(0f), 1e-4f);
        Assert.AreEqual(1f, SpecialItemReveal.EaseOutBack(1f), 1e-4f);
        Assert.Greater(SpecialItemReveal.EaseOutBack(0.7f), 1f, "чуть больше нормы -- «выпрыгивает»");
    }

    [Test]
    public void Aura_Textures_RaysHaveGaps_GlowFadesOut()
    {
        Texture2D rays = SpecialItemReveal.RaysTexture();
        float center = rays.GetPixel(rays.width / 2 + 40, rays.height / 2).a;   // по лучу (угол 0)
        float gap = rays.GetPixelBilinear(0.5f + 0.16f * Mathf.Cos(Mathf.PI / 18f), 0.5f + 0.16f * Mathf.Sin(Mathf.PI / 18f)).a;
        Assert.Greater(center, 0.3f, "луч светится");
        Assert.Less(gap, 0.05f, "между лучами -- темно");
        Texture2D glow = SpecialItemReveal.GlowTexture();
        Assert.Greater(glow.GetPixel(glow.width / 2, glow.height / 2).a, 0.9f);
        Assert.AreEqual(0f, glow.GetPixel(0, 0).a, 1e-3f, "угол прозрачный -- без квадратной рамки");
        Texture2D spark = SpecialItemReveal.SparkTexture();
        Assert.Greater(spark.GetPixel(spark.width / 2, spark.height / 2).a, 0.9f);
    }

    [Test]
    public void Visual_CopiesOnlyMeshes_NoScripts()
    {
        var src = GameObject.CreatePrimitive(PrimitiveType.Cube);
        src.transform.position = new Vector3(10f, 0f, 0f);
        var child = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        child.transform.SetParent(src.transform, false);
        child.transform.localPosition = new Vector3(0f, 2f, 0f);
        src.AddComponent<Rigidbody>();
        Transform copy = SpecialItemReveal.Visual(src);
        try
        {
            Assert.AreEqual(2, copy.GetComponentsInChildren<MeshRenderer>().Length);
            Assert.AreEqual(0, copy.GetComponentsInChildren<Collider>().Length, "без коллайдеров");
            Assert.AreEqual(0, copy.GetComponentsInChildren<Rigidbody>().Length, "без физики и скриптов");
            Vector3 c = copy.GetChild(1).localPosition;
            Assert.AreEqual(2f, c.y, 1e-4f, "детали на своих местах относительно корня модели");
            Assert.AreEqual(0f, c.x, 1e-4f, "позиция модели в мире не переносится");
        }
        finally
        {
            Object.DestroyImmediate(copy.gameObject);
            Object.DestroyImmediate(src);
        }
    }

    [Test]
    public void FlatItem_TiltsTowardTheCamera()
    {
        Assert.Greater(SpecialItemReveal.FlatTilt(new Vector3(0.25f, 0.1f, 0.8f)), 30f, "скейт -- деку видно");
        Assert.Less(SpecialItemReveal.FlatTilt(new Vector3(0.1f, 0.25f, 0.1f)), 20f, "банка стоит почти прямо");
    }

    [Test]
    public void SoundIsInResources()
    {
        Assert.IsNotNull(Resources.Load<AudioClip>(SpecialItemReveal.SoundPath), "звук «вау» -- Resources/" + SpecialItemReveal.SoundPath);
    }

    [Test]
    public void TestItem_InSampleScene_IsASpecialPickup()
    {
        GameObject go = SpecialItemTestTool.Build();
        try
        {
            var p = go.GetComponent<SpecialItemPickup>();
            Assert.IsNotNull(p);
            Assert.IsNotNull(p.item, "есть что положить в инвентарь");
            Assert.IsNotNull(p.model, "есть что показать в 3D");
            Assert.AreEqual("Золотой Монстр", p.Title);
            Assert.IsTrue(go.GetComponent<Collider>().isTrigger);
        }
        finally { Object.DestroyImmediate(go); }
    }
}
