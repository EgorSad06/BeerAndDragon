using UnityEngine;

// Покраска Terrain текстурой кистью (окно Texture Paint Brush) -- без окна и мыши, её проверяют тесты TerrainPaintTests.
public static class TerrainPaint
{
    // Сила кисти на расстоянии dist (0 -- центр, 1 -- край): до hardness -- полная, дальше плавно до нуля
    public static float Falloff(float dist, float hardness)
    {
        if (dist >= 1f) return 0f;
        if (dist <= hardness) return 1f;
        float t = (dist - hardness) / Mathf.Max(0.0001f, 1f - hardness);
        return 1f - t * t * (3f - 2f * t);
    }

    // Закрасить слой layer в круге (мировые координаты) силой strength; erase -- наоборот, стереть его.
    // Остальные слои меняются пропорционально, сумма весов в каждой точке остаётся 1. Возвращает число изменённых точек.
    public static int Paint(TerrainData data, Vector3 terrainPos, Vector3 center, float radius, int layer,
                            float strength, float hardness, bool erase)
    {
        int res = data.alphamapResolution;
        int layers = data.alphamapLayers;
        if (layer < 0 || layer >= layers || radius <= 0f) return 0;
        float cx = (center.x - terrainPos.x) / data.size.x * (res - 1);
        float cz = (center.z - terrainPos.z) / data.size.z * (res - 1);
        float rx = radius / data.size.x * (res - 1), rz = radius / data.size.z * (res - 1);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cx - rx), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(cx + rx), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(cz - rz), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt(cz + rz), 0, res - 1);
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        if (w <= 0 || h <= 0 || cx + rx < 0 || cz + rz < 0 || cx - rx > res - 1 || cz - rz > res - 1) return 0;

        float[,,] m = data.GetAlphamaps(x0, z0, w, h);
        int changed = 0;
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float dx = (x0 + i - cx) / rx, dz = (z0 + j - cz) / rz;
                float k = Falloff(Mathf.Sqrt(dx * dx + dz * dz), hardness) * Mathf.Clamp01(strength);
                if (k <= 0f) continue;
                float cur = m[j, i, layer];
                float next = Mathf.Lerp(cur, erase ? 0f : 1f, k);
                if (Mathf.Approximately(next, cur)) continue;

                float others = 1f - cur;
                if (others > 0.0001f)
                {
                    float scale = (1f - next) / others;     // остальные -- пропорционально
                    for (int l = 0; l < layers; l++)
                        if (l != layer) m[j, i, l] *= scale;
                }
                else
                {
                    int fallback = layer == 0 ? 1 : 0;       // стирали единственный слой -- место занимает соседний
                    if (fallback < layers) m[j, i, fallback] = 1f - next;
                }
                m[j, i, layer] = next;
                changed++;
            }
        if (changed > 0) data.SetAlphamaps(x0, z0, m);
        return changed;
    }

    // Убрать пучки травы (detail) в круге -- под дорожкой трава не торчит. Возвращает число очищенных клеток
    public static int ClearDetails(TerrainData data, Vector3 terrainPos, Vector3 center, float radius)
    {
        int res = data.detailResolution;
        if (res <= 0 || data.detailPrototypes.Length == 0) return 0;
        float cx = (center.x - terrainPos.x) / data.size.x * res, cz = (center.z - terrainPos.z) / data.size.z * res;
        float rx = radius / data.size.x * res, rz = radius / data.size.z * res;
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cx - rx), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(cx + rx), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(cz - rz), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt(cz + rz), 0, res - 1);
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        if (w <= 0 || h <= 0) return 0;
        int cleared = 0;
        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            int[,] d = data.GetDetailLayer(x0, z0, w, h, layer);
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float dx = (x0 + i + 0.5f - cx) / rx, dz = (z0 + j + 0.5f - cz) / rz;
                    if (dx * dx + dz * dz > 1f || d[j, i] == 0) continue;
                    d[j, i] = 0;
                    cleared++;
                }
            data.SetDetailLayer(x0, z0, layer, d);
        }
        return cleared;
    }
}
