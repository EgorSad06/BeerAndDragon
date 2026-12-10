using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Кисть деревьев вперемешку (TreeScatter, окно Tree Mix Brush): смесь из отмеченных, расстояние между стволами,
// границы Terrain, стирание только отмеченных.
public class TreeScatterTests
{
    private GameObject go;
    private Terrain terrain;
    private TerrainData data;
    private GameObject[] protos;

    [SetUp]
    public void SetUp()
    {
        data = new TerrainData { heightmapResolution = 33 };
        data.size = new Vector3(100f, 10f, 100f);
        protos = Enumerable.Range(0, 4).Select(i => GameObject.CreatePrimitive(PrimitiveType.Cube)).ToArray();
        data.treePrototypes = protos.Select(p => new TreePrototype { prefab = p }).ToArray();
        go = Terrain.CreateTerrainGameObject(data);
        terrain = go.GetComponent<Terrain>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(go);
        foreach (GameObject p in protos) Object.DestroyImmediate(p);
        Object.DestroyImmediate(data);
    }

    private Vector2 World(TreeInstance t) => new Vector2(t.position.x * data.size.x, t.position.z * data.size.z);

    [Test]
    public void Paint_MixesOnlySelected_InsideBrush()
    {
        var selected = new List<int> { 1, 3 };
        int placed = TreeScatter.Paint(terrain, new Vector3(50f, 0f, 50f), 10f, selected, 5f, 1f, 90f, new Vector2(1f, 1f), true, new System.Random(1));
        Assert.Greater(placed, 5);
        Assert.AreEqual(placed, data.treeInstanceCount);
        Assert.IsTrue(data.treeInstances.All(t => selected.Contains(t.prototypeIndex)), "только отмеченные");
        Assert.IsTrue(data.treeInstances.Select(t => t.prototypeIndex).Distinct().Count() == 2, "смесь, а не одно дерево");
        Assert.IsTrue(data.treeInstances.All(t => (World(t) - new Vector2(50f, 50f)).magnitude <= 10.01f), "внутри круга");
    }

    [Test]
    public void Paint_KeepsSpacing_EvenOverSeveralDabs()
    {
        for (int i = 0; i < 4; i++)
            TreeScatter.Paint(terrain, new Vector3(50f, 0f, 50f), 12f, new List<int> { 0 }, 8f, 4f, 90f, Vector2.one, true, new System.Random(i));
        Vector2[] p = data.treeInstances.Select(World).ToArray();
        for (int a = 0; a < p.Length; a++)
            for (int b = a + 1; b < p.Length; b++)
                Assert.GreaterOrEqual((p[a] - p[b]).magnitude, 4f - 1e-3f, "стволы не ближе заданного расстояния");
    }

    [Test]
    public void Paint_NothingSelected_PlacesNothing()
    {
        Assert.AreEqual(0, TreeScatter.Paint(terrain, new Vector3(50f, 0f, 50f), 10f, new List<int>(), 5f, 1f, 90f, Vector2.one, true, new System.Random(1)));
    }

    [Test]
    public void Paint_AtEdge_StaysOnTerrain()
    {
        TreeScatter.Paint(terrain, new Vector3(0f, 0f, 0f), 10f, new List<int> { 0 }, 8f, 1f, 90f, Vector2.one, true, new System.Random(2));
        Assert.Greater(data.treeInstanceCount, 0);
        Assert.IsTrue(data.treeInstances.All(t => t.position.x >= 0f && t.position.z >= 0f));
    }

    [Test]
    public void Erase_RemovesOnlySelectedInsideBrush()
    {
        TreeScatter.Paint(terrain, new Vector3(30f, 0f, 30f), 8f, new List<int> { 0, 2 }, 6f, 1f, 90f, Vector2.one, true, new System.Random(3));
        TreeScatter.Paint(terrain, new Vector3(80f, 0f, 80f), 8f, new List<int> { 0 }, 6f, 1f, 90f, Vector2.one, true, new System.Random(4));
        int far = data.treeInstances.Count(t => World(t).x > 60f);
        int keptType2 = data.treeInstances.Count(t => t.prototypeIndex == 2);

        int removed = TreeScatter.Erase(terrain, new Vector3(30f, 0f, 30f), 9f, new List<int> { 0 });
        Assert.Greater(removed, 0);
        Assert.AreEqual(keptType2, data.treeInstances.Count(t => t.prototypeIndex == 2), "неотмеченные не стираются");
        Assert.AreEqual(far, data.treeInstances.Count(t => World(t).x > 60f), "за кругом не стираются");

        TreeScatter.Erase(terrain, new Vector3(30f, 0f, 30f), 9f, null);   // Ctrl+Shift -- все
        Assert.AreEqual(0, data.treeInstances.Count(t => World(t).x < 60f));
    }
}
