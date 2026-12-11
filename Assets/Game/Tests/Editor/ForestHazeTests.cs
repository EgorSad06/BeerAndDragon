using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Синяя дымка уровня «Лес»: профиль перекрывает только дымку, в сцене Lvl1 стоит глобальный Volume с ним.
public class ForestHazeTests
{
    [Test]
    public void Profile_IsBlueHazeAndKeepsRetroLook()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ForestHazeTool.ProfilePath);
        Assert.IsNotNull(profile, ForestHazeTool.ProfilePath + " -- Tools > BeerAndDragon > Forest Blue Haze");
        Assert.IsTrue(profile.TryGet(out RetroColorVolume fog));
        Assert.IsTrue(fog.fogColor.overrideState);
        Color c = fog.fogColor.value;
        Assert.Greater(c.b, c.r + 0.2f, "дымка синяя");
        Assert.Greater(c.b, c.g);
        Assert.IsTrue(fog.fogMax.overrideState);
        Assert.Greater(fog.fogMax.value, 0f, "дымка включена");
        Assert.Less(fog.fogStart.value, fog.fogEnd.value);
        Assert.IsFalse(fog.colourLevels.overrideState, "уровни цвета -- из профиля по умолчанию");
        Assert.IsFalse(fog.dither.overrideState);
        Assert.IsFalse(fog.pixelResolution.overrideState);
    }

    [Test]
    public void ForestLevel_HasHazeVolume()
    {
        const string path = "Assets/Game/Scenes/Lvl1.unity";
        if (!System.IO.File.Exists(path)) Assert.Ignore("нет сцены уровня «Лес» (" + path + ")");
        string scene = System.IO.File.ReadAllText(path);
        StringAssert.Contains("m_Name: " + ForestHazeTool.ObjectName, scene);
        StringAssert.Contains("guid: " + AssetDatabase.AssetPathToGUID(ForestHazeTool.ProfilePath), scene, "Volume с профилем дымки");
    }
}
