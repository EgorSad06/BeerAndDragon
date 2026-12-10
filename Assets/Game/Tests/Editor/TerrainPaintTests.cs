using NUnit.Framework;
using UnityEngine;

// Кисть-текстура (TerrainPaint, окно Texture Paint Brush) и веса слоёв травы (GroundSetupTool.LayerWeights).
public class TerrainPaintTests
{
    private TerrainData data;
    private TerrainLayer[] layers;

    [SetUp]
    public void SetUp()
    {
        data = new TerrainData { heightmapResolution = 33, alphamapResolution = 64 };
        data.size = new Vector3(64f, 10f, 64f);
        layers = new[] { new TerrainLayer(), new TerrainLayer(), new TerrainLayer() };
        data.terrainLayers = layers;   // всё -- слой 0
        var dummy = new Texture2D(4, 4);
        data.detailPrototypes = new[] { new DetailPrototype { prototypeTexture = dummy, renderMode = DetailRenderMode.GrassBillboard } };
        data.SetDetailResolution(64, 16);
        int[,] full = new int[64, 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) full[y, x] = 2;
        data.SetDetailLayer(0, 0, 0, full);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(data);
        foreach (var l in layers) Object.DestroyImmediate(l);
    }

    private float W(int x, int z, int layer) => data.GetAlphamaps(x, z, 1, 1)[0, 0, layer];

    [Test]
    public void Falloff_FullInside_ZeroAtEdge()
    {
        Assert.AreEqual(1f, TerrainPaint.Falloff(0f, 0.5f));
        Assert.AreEqual(1f, TerrainPaint.Falloff(0.5f, 0.5f));
        Assert.AreEqual(0.5f, TerrainPaint.Falloff(0.75f, 0.5f), 1e-4f);
        Assert.AreEqual(0f, TerrainPaint.Falloff(1f, 0.5f));
    }

    [Test]
    public void Paint_FullStrength_CenterBecomesLayer_SumStaysOne()
    {
        int changed = TerrainPaint.Paint(data, Vector3.zero, new Vector3(32f, 0f, 32f), 6f, 2, 1f, 0.5f, false);
        Assert.Greater(changed, 0);
        Assert.AreEqual(1f, W(32, 32, 2), 1e-3f);
        Assert.AreEqual(0f, W(32, 32, 0), 1e-3f);
        float[,,] m = data.GetAlphamaps(0, 0, 64, 64);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                Assert.AreEqual(1f, m[y, x, 0] + m[y, x, 1] + m[y, x, 2], 1e-3f, $"сумма весов в ({x},{y})");
        Assert.AreEqual(1f, W(5, 5, 0), 1e-4f, "за кругом не тронуто");
    }

    [Test]
    public void Paint_Partial_ThenErase_GivesGroundBack()
    {
        TerrainPaint.Paint(data, Vector3.zero, new Vector3(32f, 0f, 32f), 6f, 1, 0.5f, 1f, false);
        Assert.AreEqual(0.5f, W(32, 32, 1), 1.5f / 255f, "полсилы -- наполовину (веса хранятся в 8 битах)");
        TerrainPaint.Paint(data, Vector3.zero, new Vector3(32f, 0f, 32f), 6f, 1, 1f, 1f, true);
        Assert.AreEqual(0f, W(32, 32, 1), 1e-3f);
        Assert.AreEqual(1f, W(32, 32, 0), 1e-3f, "стёрли -- вернулась трава");
    }

    [Test]
    public void Paint_OutsideTerrain_DoesNothing()
    {
        Assert.AreEqual(0, TerrainPaint.Paint(data, Vector3.zero, new Vector3(500f, 0f, 500f), 5f, 1, 1f, 1f, false));
    }

    [Test]
    public void ClearDetails_RemovesGrassOnlyUnderBrush()
    {
        int cleared = TerrainPaint.ClearDetails(data, Vector3.zero, new Vector3(32f, 0f, 32f), 4f);
        Assert.Greater(cleared, 0);
        Assert.AreEqual(0, data.GetDetailLayer(32, 32, 1, 1, 0)[0, 0], "под кистью травы нет");
        Assert.AreEqual(2, data.GetDetailLayer(5, 5, 1, 1, 0)[0, 0], "дальше трава осталась");
    }

    [Test]
    public void GrassLayerWeights_AlwaysSumToOne_DirtWins()
    {
        for (float dirt = 0f; dirt <= 1f; dirt += 0.25f)
            for (float a = 0f; a <= 1f; a += 0.2f)
                for (float b = 0f; b <= 1f; b += 0.2f)
                {
                    Vector4 k = GroundSetupTool.LayerWeights(dirt, a, b);
                    Assert.AreEqual(1f, k.x + k.y + k.z + k.w, 1e-4f);
                    Assert.GreaterOrEqual(Mathf.Min(k.x, Mathf.Min(k.y, Mathf.Min(k.z, k.w))), -1e-5f);
                }
        Assert.AreEqual(1f, GroundSetupTool.LayerWeights(1f, 0.9f, 0.9f).w, 1e-4f, "где земля -- только земля");
    }
}
