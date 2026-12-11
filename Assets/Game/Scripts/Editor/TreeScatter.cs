using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Сама раскладка деревьев -- без окна и мыши (её проверяют тесты TreeScatterTests)
public static class TreeScatter
{
    // Посадить случайную смесь из prototypes в круге: сколько -- по плотности, не ближе spacing к любому дереву,
    // не на склонах круче maxSlope. Возвращает, сколько посажено.
    public static int Paint(Terrain terrain, Vector3 center, float radius, IList<int> prototypes, float densityPer100,
                            float spacing, float maxSlope, Vector2 heightRange, bool sameWidth, System.Random rnd)
    {
        if (prototypes == null || prototypes.Count == 0) return 0;
        TerrainData d = terrain.terrainData;
        Vector3 origin = terrain.transform.position;
        Vector3 size = d.size;

        // стволы рядом -- для проверки расстояния (в метрах, по горизонтали)
        var near = new List<Vector2>();
        float reach = radius + spacing;
        foreach (TreeInstance t in d.treeInstances)
        {
            Vector2 p = new Vector2(origin.x + t.position.x * size.x, origin.z + t.position.z * size.z);
            if ((p - new Vector2(center.x, center.z)).sqrMagnitude <= reach * reach) near.Add(p);
        }

        int want = Mathf.Max(1, Mathf.RoundToInt(Mathf.PI * radius * radius / 100f * densityPer100));
        int placed = 0;
        for (int attempt = 0; attempt < want * 6 && placed < want; attempt++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = Mathf.Sqrt((float)rnd.NextDouble()) * radius;   // равномерно по площади круга
            Vector2 w = new Vector2(center.x + Mathf.Cos(a) * r, center.z + Mathf.Sin(a) * r);
            float u = (w.x - origin.x) / size.x, v = (w.y - origin.z) / size.z;
            if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
            if (d.GetSteepness(u, v) > maxSlope) continue;
            if (near.Any(p => (p - w).sqrMagnitude < spacing * spacing)) continue;

            float h = Mathf.Lerp(heightRange.x, heightRange.y, (float)rnd.NextDouble());
            terrain.AddTreeInstance(new TreeInstance
            {
                prototypeIndex = prototypes[rnd.Next(prototypes.Count)],
                position = new Vector3(u, d.GetInterpolatedHeight(u, v) / size.y, v),
                heightScale = h,
                widthScale = sameWidth ? h : Mathf.Lerp(heightRange.x, heightRange.y, (float)rnd.NextDouble()),
                rotation = (float)rnd.NextDouble() * Mathf.PI * 2f,
                color = Color.white,
                lightmapColor = Color.white,
            });
            near.Add(w);
            placed++;
        }
        if (placed > 0) terrain.Flush();
        return placed;
    }

    // Убрать деревья в круге: только из prototypes (null -- любые). Возвращает, сколько убрано.
    public static int Erase(Terrain terrain, Vector3 center, float radius, ICollection<int> prototypes)
    {
        TerrainData d = terrain.terrainData;
        Vector3 origin = terrain.transform.position;
        TreeInstance[] all = d.treeInstances;
        var keep = new List<TreeInstance>(all.Length);
        foreach (TreeInstance t in all)
        {
            float x = origin.x + t.position.x * d.size.x, z = origin.z + t.position.z * d.size.z;
            bool inside = (x - center.x) * (x - center.x) + (z - center.z) * (z - center.z) <= radius * radius;
            if (inside && (prototypes == null || prototypes.Contains(t.prototypeIndex))) continue;
            keep.Add(t);
        }
        int removed = all.Length - keep.Count;
        if (removed > 0)
        {
            d.SetTreeInstances(keep.ToArray(), true);
            terrain.Flush();
        }
        return removed;
    }
}
