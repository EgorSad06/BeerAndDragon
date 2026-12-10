using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Ключ и дверь на другой уровень; отладочные фигуры в редакторе.
public class LevelExitTests
{
    private GameObject key, door;

    [TearDown]
    public void TearDown()
    {
        if (key != null) Object.DestroyImmediate(key);
        if (door != null) Object.DestroyImmediate(door);
        QuestKeys.Clear();
        PlayerInputLock.Locked = false;
    }

    [Test]
    public void Key_CollectedOnceAndOpensTheDoor()
    {
        door = new GameObject("Door");
        var d = door.AddComponent<ExitDoor>();
        d.keyId = "test_key";
        d.Use();
        Assert.IsFalse(d.Opening, "без ключа заперто");

        key = new GameObject("Key", typeof(SphereCollider));
        var k = key.AddComponent<KeyPickup>();
        k.keyId = "test_key";
        k.Collect();
        Assert.IsTrue(QuestKeys.Has("test_key"));
        Assert.IsFalse(key.activeSelf, "подобранный ключ пропадает");

        d.Use();
        Assert.IsTrue(d.Opening, "с ключом -- открывается");
        Assert.IsTrue(PlayerInputLock.Locked, "пока открывается -- управление стоит");
    }

    [Test]
    public void Prefabs_KeyIsTriggerDoorLeafSitsInTheArch()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Assets/PSX_Dungeon/PSX_Dungeon/Models/Door_02.fbx") == null)
            Assert.Ignore("нет пака PSX_Dungeon");
        GameObject keyPrefab = LevelExitTool.BuildKeyPrefab();
        GameObject doorPrefab = LevelExitTool.BuildDoorPrefab();
        Assert.IsTrue(keyPrefab.GetComponent<SphereCollider>().isTrigger, "ключ -- триггер, сквозь него проходят");
        Assert.IsNotNull(keyPrefab.GetComponent<KeyPickup>().visual);
        var exit = doorPrefab.GetComponent<ExitDoor>();
        Assert.AreEqual(keyPrefab.GetComponent<KeyPickup>().keyId, exit.keyId, "ключ подходит к двери");
        Assert.AreEqual(CorridorTool.SceneName, exit.targetScene, "дверь ведёт в коридор с котом");

        door = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab);
        Bounds frame = door.transform.Find("Frame").GetComponent<Renderer>().bounds;
        Bounds leaf = door.GetComponentInChildren<ExitDoor>().hinge.GetComponentInChildren<Renderer>().bounds;
        Assert.AreEqual(frame.center.x, leaf.center.x, 0.05f, "створка -- посередине арки");
        Assert.AreEqual(frame.center.z, leaf.center.z, 0.05f, "и в её плоскости");
        Assert.AreEqual(0f, leaf.min.y, 0.05f, "стоит на земле");
        Assert.Less(leaf.size.x, frame.size.x, "уже арки");
    }

    [Test]
    public void KeyAndExit_OnClearingsAtTheEndsOfPaths()
    {
        foreach (Vector2 p in new[] { ForestLayout.KeySpot, ForestLayout.ExitSpot })
        {
            Assert.IsTrue(ForestLayout.FarFromForests(p, 8f), $"{p}: на поляне");
            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), ForestLayout.Half - 6f, $"{p}: не на склоне холмов");
            float best = float.MaxValue;
            foreach (Vector2[] path in ForestLayout.Paths) best = Mathf.Min(best, ForestLayout.PathDistance(path, p));
            Assert.LessOrEqual(best, 4f, $"{p}: к нему ведёт тропинка");
        }
        Assert.Greater((ForestLayout.KeySpot - ForestLayout.ExitSpot).magnitude, 100f, "ключ и дверь -- в разных концах");
        Assert.AreEqual("Lvl2", LevelExitTool.Level2Name);
    }

    [Test]
    public void DebugGizmos_VisibleInEditorOutsidePlayMode()
    {
        Assert.IsFalse(DebugGizmos.Hidden, "в редакторе без игры стены и зоны видны как раньше");
    }

    // Значки Unity (лампочки света и т. п.) в окне Game на время игры прячутся -- API окна Game на месте
    [Test]
    public void PlayModeGizmos_GameViewSwitchIsAvailable()
    {
        Assert.IsTrue(PlayModeGizmos.Supported, "у окна Game есть drawGizmos (иначе значки света видны в игре)");
    }
}
