using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Фурри: расчёты погони и удара (FurryTactics), зона появления, собранный префаб, картинки и звуки.
public class FurryTests
{
    [Test]
    public void Reach_OnlyCloseAndAtSameHeight()
    {
        Assert.IsTrue(FurryTactics.InReach(Vector3.zero, new Vector3(1.2f, 0.5f, 1f), 1.7f));
        Assert.IsFalse(FurryTactics.InReach(Vector3.zero, new Vector3(2f, 0f, 0.5f), 1.7f), "далеко");
        Assert.IsFalse(FurryTactics.InReach(Vector3.zero, new Vector3(0.5f, 3f, 0f), 1.7f), "игрок высоко -- не достать");
    }

    [Test]
    public void Chase_RunsStraightAlongGround_OrSidestepsWhenBlocked()
    {
        Vector3 d = FurryTactics.ChaseDirection(Vector3.zero, new Vector3(0f, 5f, 10f));
        Assert.AreEqual(0f, d.y, 1e-5f, "бегает по земле");
        Assert.AreEqual(1f, d.magnitude, 1e-5f);
        Assert.AreEqual(1f, d.z, 1e-5f);
        Vector3 side = FurryTactics.ChaseDirection(Vector3.zero, new Vector3(0f, 0f, 10f), 90f);
        Assert.AreEqual(1f, side.x, 1e-4f, "обход сбоку");
        Assert.AreEqual(Vector3.zero, FurryTactics.ChaseDirection(Vector3.one, Vector3.one));
        Assert.IsTrue(FurryTactics.Stuck(0.01f, 0.1f));
        Assert.IsFalse(FurryTactics.Stuck(0.09f, 0.1f));
        Assert.IsFalse(FurryTactics.Stuck(0f, 0f), "стоит на месте -- не застрял");
    }

    [Test]
    public void RunPose_StillWhenStanding()
    {
        FurryTactics.RunPose(1.3f, 0f, out float hop, out float roll, out float squash);
        Assert.AreEqual(0f, hop);
        Assert.AreEqual(0f, roll);
        Assert.AreEqual(1f, squash);
        FurryTactics.RunPose(Mathf.PI / 2f, 1f, out hop, out roll, out _);
        Assert.Greater(hop, 0.05f, "на бегу подпрыгивает");
        Assert.Greater(Mathf.Abs(roll), 1f, "и покачивается");
    }

    [Test]
    public void Zone_SpawnsCountOnce()
    {
        var prefab = new GameObject("FurryStub");
        var zoneGo = new GameObject("Zone");
        try
        {
            var zone = zoneGo.AddComponent<FurrySpawnZone>();
            zone.furryPrefab = prefab;
            zone.count = 5;
            zone.radius = 6f;
            zone.seed = 42;
            zone.Spawn();
            zone.Spawn();
            Assert.AreEqual(5, zone.Spawned.Count, "появляются один раз");
            foreach (GameObject f in zone.Spawned)
            {
                Vector3 d = f.transform.position - zoneGo.transform.position;
                d.y = 0f;
                Assert.LessOrEqual(d.magnitude, 6f + 1e-3f, "внутри круга");
            }
            foreach (GameObject f in zone.Spawned) Object.DestroyImmediate(f);
        }
        finally
        {
            Object.DestroyImmediate(zoneGo);
            Object.DestroyImmediate(prefab);
        }
    }

    [Test]
    public void Prefab_IsSpriteEnemyWithSoundsAndAllSkins()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FurrySetupTool.PrefabPath);
        Assert.IsNotNull(prefab, FurrySetupTool.PrefabPath + " -- Tools > BeerAndDragon > Build Furry Enemy");
        var furry = prefab.GetComponent<FurryEnemy>();
        Assert.IsNotNull(furry);
        Assert.IsNotNull(prefab.GetComponent<CharacterController>(), "коллайдер, по которому бьёт оружие");
        var health = prefab.GetComponent<Damageable>();
        Assert.IsNotNull(health);
        Assert.IsFalse(health.destroyOnDeath, "умирает сам: крик и падение");
        Assert.IsNotNull(furry.sprite);
        Assert.IsNull(furry.sprite.GetComponent<Collider>(), "у картинки нет своего коллайдера");
        Assert.IsNotNull(furry.nya, "НЯЯ");
        Assert.IsNotNull(furry.deathScream, "крик Вильгельма");
        Assert.AreEqual(8, furry.skins.Length, "все 8 картинок");
        foreach (Material m in furry.skins)
        {
            var tex = m.mainTexture as Texture2D;
            Assert.IsNotNull(tex, m.name);
            Assert.AreEqual(FilterMode.Point, tex.filterMode, "пиксели без размытия");
            Assert.AreEqual(1f, m.GetFloat("_AlphaClip"), "фон вырезан по альфе");
        }
        Assert.Less(furry.deathScream.length, 2f, "один крик, а не вся запись");
        Assert.Less(furry.nya.length, 1.2f);
    }

    [Test]
    public void ForestLevel_HasFurryZones()
    {
        const string path = "Assets/Game/Scenes/Lvl1.unity";
        if (!System.IO.File.Exists(path)) Assert.Ignore("нет сцены уровня «Лес» (" + path + ")");
        string scene = System.IO.File.ReadAllText(path);
        string guid = AssetDatabase.AssetPathToGUID("Assets/Game/Scripts/Enemies/FurrySpawnZone.cs");
        int zones = 0, at = 0;
        while ((at = scene.IndexOf("guid: " + guid, at + 1)) >= 0) zones++;
        Assert.AreEqual(FurrySetupTool.LevelZones.Length, zones, "зоны фурри на уровне «Лес»");
    }
}
