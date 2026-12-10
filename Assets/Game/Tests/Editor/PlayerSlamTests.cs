using NUnit.Framework;
using UnityEngine;

// Удар с неба (PlayerSlam): урон и радиус от высоты, ослабление к краю; цвет пыли от поверхности (SurfaceColor).
public class PlayerSlamTests
{
    [Test]
    public void Damage_GrowsWithHeight_AndIsCapped()
    {
        Assert.AreEqual(15f, PlayerSlam.Damage(0f, 15f, 10f, 160f), 1e-4f);
        Assert.AreEqual(65f, PlayerSlam.Damage(5f, 15f, 10f, 160f), 1e-4f);
        Assert.Greater(PlayerSlam.Damage(10f, 15f, 10f, 160f), PlayerSlam.Damage(5f, 15f, 10f, 160f));
        Assert.AreEqual(160f, PlayerSlam.Damage(100f, 15f, 10f, 160f), 1e-4f);
        Assert.AreEqual(15f, PlayerSlam.Damage(-3f, 15f, 10f, 160f), 1e-4f, "отрицательная высота -- как с нуля");
    }

    [Test]
    public void Radius_GrowsWithHeight_WithinLimits()
    {
        Assert.AreEqual(2f, PlayerSlam.Radius(0f, 2f, 0.25f, 6f), 1e-4f);
        Assert.AreEqual(4.5f, PlayerSlam.Radius(10f, 2f, 0.25f, 6f), 1e-4f);
        Assert.AreEqual(6f, PlayerSlam.Radius(50f, 2f, 0.25f, 6f), 1e-4f);
    }

    [Test]
    public void Falloff_FullInCenter_WeakerAtEdge_ZeroOutside()
    {
        Assert.AreEqual(1f, PlayerSlam.Falloff(0f, 4f, 0.4f), 1e-4f);
        Assert.AreEqual(0.7f, PlayerSlam.Falloff(2f, 4f, 0.4f), 1e-4f);
        Assert.AreEqual(0.4f, PlayerSlam.Falloff(4f, 4f, 0.4f), 1e-4f);
        Assert.AreEqual(0f, PlayerSlam.Falloff(4.01f, 4f, 0.4f));
    }

    [Test]
    public void SurfaceColor_UsesMaterialColor()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader);
        try
        {
            Color red = new Color(0.8f, 0.1f, 0.1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", red);
            if (m.HasProperty("_Color")) m.SetColor("_Color", red);
            Color tint = SurfaceColor.Tint(m);
            Assert.AreEqual(red.r, tint.r, 1e-3f);
            Assert.AreEqual(red.g, tint.g, 1e-3f);
        }
        finally
        {
            Object.DestroyImmediate(m);
        }
    }

    [Test]
    public void SurfaceColor_Sample_NoCollider_ReturnsFallback()
    {
        Assert.AreEqual(Color.gray, SurfaceColor.Sample(new RaycastHit(), Color.gray));
    }

    [Test]
    public void Dust_KeepsSurfaceHue_ButLighter()
    {
        Color dark = new Color(0.1f, 0.3f, 0.1f);   // тёмная трава
        Color dust = SurfaceColor.Dust(dark);
        Assert.Greater(dust.grayscale, dark.grayscale, "пыль светлее поверхности");
        Assert.Greater(dust.g, dust.r, "оттенок поверхности сохраняется");
        Assert.AreEqual(1f, dust.a);
    }
}
