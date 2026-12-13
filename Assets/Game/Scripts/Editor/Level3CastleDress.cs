using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using G = GeneratedAssets;

// Lvl3, коридоры замка: всё «занято скелетами» -- мебель, ковры, канделябры, картины, и многое поломано.
//  - покои: книжные шкафы (корешки -- books.png, часть книг на полу, иной шкаф повален), столы со стульями на коврах
//    в тупиках (стулья опрокинуты), скамьи, канделябры (какие-то горят, какие-то лежат), картины (иные перекошены
//    или упали и стоят у стены), ободранные обои (wall_royal_torn);
//  - готика: скамьи вдоль стен, высокие канделябры, ковры, упавшие люстры, обломки колонн;
//  - руины: завалы камней, бочки и ящики (Kenney; часть на боку), упавшие балки;
//  - везде: кости и черепа, паутина в углах под потолком, трещины на стенах.
// Мебель у стен -- не глубже 0.9 м (посередине коридора -- дорожка, сбоку -- провод к рычагу), твёрдая мебель лежит
// в Geometry -- по ней строится карта путей скелетов. Стены, занятые факелом, картиной, знаменем или рычагом
// (BusyWalls), не трогаем. Раскладка -- от хеша клетки, при пересборке та же.
public static partial class Level3Tool
{
    static readonly HashSet<(Vector2Int cell, Vector2Int dir)> BusyWalls = new HashSet<(Vector2Int, Vector2Int)>();
    static readonly HashSet<(Vector2Int cell, Vector2Int dir)> TorchWalls = new HashSet<(Vector2Int, Vector2Int)>();   // факел высоко: мебели не мешает, рычагу -- да

    static int Hash(Vector2Int c, int salt) => Mathf.Abs((c.x * 73856093) ^ (c.y * 19349663) ^ (salt * 83492791)) % 1000;
    static Vector3 WallNormal(Vector2Int d) => new Vector3(d.x, 0f, -d.y);          // от центра клетки к стене

    static void DressRuins(Transform geo, Transform dress, Dictionary<Vector2Int, int> sec, List<Vector2Int> path)
    {
        var onPath = new HashSet<Vector2Int>(path);
        var furn = Group(geo, "Furniture");
        var deco = Group(dress, "Ruin");
        Material wood = Mat("CastleShelfWood", "wood_dark", new Color(0.42f, 0.28f, 0.18f));
        Material books = MatT("CastleBooks", CastleTex("books.png"), Color.white);
        Material stone = MatT("CastleRubble", CastleTex("castle_stone.png"), new Color(0.8f, 0.78f, 0.74f));
        Material bone = Mat("CastleBone", null, new Color(0.86f, 0.82f, 0.7f), 0.2f);
        Material iron = Mat("CastleIron", null, new Color(0.16f, 0.15f, 0.14f), 0.4f, 0.7f);
        Material beam = Mat("CastleBeam", "wood_timber", new Color(0.42f, 0.3f, 0.22f));
        Material web = G.CutoutMaterial("M_Lvl3_Cobweb", CastleTex("cobweb.png"), Color.white);
        Material crack = G.CutoutMaterial("M_Lvl3_Crack", CastleTex("crack.png"), Color.white);
        Material rugRed = G.CutoutMaterial("M_Lvl3_RugRed", CastleTex("rug_red.png"), Color.white);
        Material rugBlue = G.CutoutMaterial("M_Lvl3_RugBlue", CastleTex("rug_blue.png"), Color.white);
        Material frog = MatT("FrogWizard", CastleTex("frog_wizard.png"), Color.white, 0.2f);
        Material frame = Mat("CastleFrame", null, new Color(0.7f, 0.5f, 0.18f), 0.5f, 0.8f);
        GameObject bench = Pack("Gothic/Bench"), chair = Pack("Gothic/Chair"), table = Pack("Gothic/DinnerTable"),
                   candle = Pack("Gothic/CandleStick", false), barrel = Pack("Kenney/detail-barrel"), barrels = Pack("Kenney/barrels"),
                   crate = Pack("Kenney/detail-crate"), crateRopes = Pack("Kenney/detail-crate-ropes");
        int lit = 0;

        foreach (var kv in sec.OrderBy(k => k.Key.x).ThenBy(k => k.Key.y))
        {
            Vector2Int cell = kv.Key;
            Theme t = SectionTheme[kv.Value];
            Vector3 c = MazePoint(cell);
            bool deadEnd = MazeNeighbours(cell).Count == 1 && cell != MazeIn && cell != MazeOut;
            var walls = Dirs.Where(d => !MazeOpen(cell + d)).ToList();
            var free = walls.Where(d => !BusyWalls.Contains((cell, d))).ToList();

            // середина тупика: ковёр, стол и стулья (покои, готика) / упавшая люстра (готика) / завал (руины)
            if (deadEnd && !onPath.Contains(cell))
            {
                Vector2Int open = Dirs.First(d => MazeOpen(cell + d));
                Vector3 along = new Vector3(open.x, 0f, -open.y);
                if (t == Theme.Ruins) RubblePile(furn, deco, c + Vector3.Cross(Vector3.up, along) * 1.2f, 1.4f, stone, Hash(cell, 1));
                else
                {
                    Rug(deco, c, along, 2.8f, 4f, Hash(cell, 2) % 2 == 0 ? rugRed : rugBlue, Hash(cell, 3) % 20 - 10f);
                    DiningSet(furn, deco, c, along, table, chair, candle, Hash(cell, 4), ref lit, iron);
                }
            }
            else if (t == Theme.Gothic && !onPath.Contains(cell) && Hash(cell, 5) % 2 == 0)
                FallenChandelier(deco, c + new Vector3(-1f, 0f, -1f), iron, Hash(cell, 6));
            else if (t != Theme.Ruins && !onPath.Contains(cell) && Hash(cell, 7) % 3 == 0)
                Rug(deco, c, Vector3.forward, 2.6f, 3.6f, Hash(cell, 8) % 2 == 0 ? rugRed : rugBlue, Hash(cell, 9) % 30 - 15f);

            // вдоль свободных стен
            for (int i = 0; i < free.Count; i++)
            {
                Vector2Int d = free[i];
                Vector3 n = WallNormal(d), tan = Vector3.Cross(Vector3.up, n);
                Vector3 wallAt = c + n * (CellP * 0.5f);                     // середина стены на полу
                int h = Hash(cell, 10 + i);
                if (t == Theme.Royal)
                {
                    if (h % 10 < 4) Bookshelf(furn, deco, wallAt, n, wood, books, h);
                    else if (h % 10 < 6) WallBench(furn, bench, wallAt, n, h % 3 == 0);
                    else if (h % 10 < 8) Candelabra(deco, candle, wallAt - n * 0.5f + tan * 1.6f, h, ref lit, iron);
                    else FallenPainting(deco, wallAt, n, frog, frame, TorchWalls.Contains((cell, d)) ? 1 : h);
                }
                else if (t == Theme.Gothic)
                {
                    if (h % 10 < 4) WallBench(furn, bench, wallAt, n, h % 4 == 0);
                    else if (h % 10 < 7) Candelabra(deco, candle, wallAt - n * 0.55f + tan * (h % 2 == 0 ? 1.4f : -1.4f), h, ref lit, iron);
                    else if (h % 10 < 9) ColumnChunk(furn, wallAt - n * 0.7f, tan, stone, h);
                    else FallenPainting(deco, wallAt, n, frog, frame, TorchWalls.Contains((cell, d)) ? 1 : h);   // под факелом -- только упавшая
                }
                else
                {
                    if (h % 10 < 3) RubblePile(furn, deco, wallAt - n * 0.7f + tan * (h % 3 - 1), 0.9f, stone, h);
                    else if (h % 10 < 6) Crates(furn, wallAt - n * 0.6f, tan, barrel, barrels, crate, crateRopes, h);
                    else if (h % 10 < 8) LeaningBeam(deco, wallAt - n * 0.35f, tan, beam, h);
                }
                if (h % 4 == 1) WallQuad(deco, "Crack", wallAt + tan * ((h % 5) - 2) * 0.7f + Vector3.up * (1.2f + h % 3), n, 1.4f, crack, false);
            }
            // паутина под потолком в углах, кости на полу
            foreach (var d in walls)
            {
                int h = Hash(cell, 30 + d.x * 3 + d.y);
                if (h % 3 == 0) Cobweb(deco, c, d, h % 2 == 0 ? 1f : -1f, web, 1.3f + (h % 4) * 0.2f);
            }
            if (Hash(cell, 40) % 3 != 2) Bones(deco, c + new Vector3(Hash(cell, 41) % 5 - 2f, 0f, Hash(cell, 42) % 5 - 2f) * 0.6f, bone, Hash(cell, 43));
        }
        // меши паков не читаемые: MeshCollider на них ломает сборку карты путей при запуске (ошибка на каждый
        // предмет) -- заменить коробкой по границам меша
        foreach (var mc in furn.GetComponentsInChildren<MeshCollider>(true))
        {
            Mesh mesh = mc.sharedMesh;
            GameObject owner = mc.gameObject;
            Object.DestroyImmediate(mc);
            if (mesh == null) continue;
            var box = owner.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
        }
        SurfaceTextures.BoxUvAll(furn, 2.2f, books);
        SurfaceTextures.BoxUvAll(furn, 1f, wood, stone);
        SurfaceTextures.BoxUvAll(deco, 1f, stone, beam);
        Debug.Log($"[Lvl3] Замок: мебели {furn.childCount}, мелочей {deco.childCount}, горящих канделябров {lit}");
    }

    // ---- предметы ----

    // Модель нужной высоты, низ -- на полу, центр -- в pos, длинная сторона -- вдоль along (если задано)
    static GameObject PlaceProp(GameObject prefab, Transform parent, Vector3 pos, float height, Vector3 along, bool solid)
    {
        if (prefab == null) return null;
        var go = Prop(prefab, parent, Vector3.zero, height, 0f, solid);
        Bounds b = WorldBounds(go);
        Vector3 longAxis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
        if (along.sqrMagnitude > 0.01f)
            go.transform.rotation = Quaternion.LookRotation(along.normalized) * Quaternion.Inverse(Quaternion.LookRotation(longAxis));
        b = WorldBounds(go);
        go.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        return go;
    }

    // Придвинуть к стене: сторона к стене -- на gap от неё (n -- от центра клетки к стене, wallAt -- точка стены)
    static void ToWall(GameObject go, Vector3 wallAt, Vector3 n, float gap = 0.05f)
    {
        if (go == null) return;
        Bounds b = WorldBounds(go);
        float far = Vector3.Dot(b.center, n) + Mathf.Abs(b.extents.x * n.x) + Mathf.Abs(b.extents.z * n.z);
        go.transform.position += n * (Vector3.Dot(wallAt, n) - gap - far);
    }

    static void Bookshelf(Transform furn, Transform deco, Vector3 wallAt, Vector3 n, Material wood, Material books, int h)
    {
        Vector3 tan = Vector3.Cross(Vector3.up, n);
        float w = 2.2f, ht = 2.2f, dp = 0.5f;
        bool fallen = h % 7 == 0 && (n.x < -0.5f || n.z < -0.5f);      // валится только от стен без провода
        var g = Group(furn, fallen ? "Bookshelf_Fallen" : "Bookshelf");
        g.position = wallAt - n * (dp * 0.5f + 0.03f) + tan * ((h % 3) - 1) * 0.4f;
        g.rotation = Quaternion.LookRotation(-n);                          // лицом в коридор
        Block(g, "Books", new Vector3(0f, ht * 0.5f, 0.02f), new Vector3(w - 0.1f, ht - 0.1f, dp - 0.1f), books);
        Block(g, "SideL", new Vector3(-w * 0.5f, ht * 0.5f, 0f), new Vector3(0.08f, ht, dp), wood, false);
        Block(g, "SideR", new Vector3(w * 0.5f, ht * 0.5f, 0f), new Vector3(0.08f, ht, dp), wood, false);
        Block(g, "Top", new Vector3(0f, ht + 0.04f, 0f), new Vector3(w + 0.16f, 0.08f, dp + 0.06f), wood, false);
        Block(g, "Base", new Vector3(0f, 0.06f, 0.02f), new Vector3(w, 0.12f, dp), wood, false);
        if (fallen)
        {
            // повален лицом вниз: низ у стены, верх -- в коридор, задняя стенка смотрит в потолок
            g.position = wallAt - n * 0.1f + Vector3.up * (dp * 0.5f);
            g.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(90f, 0f, 0f);
        }
        // книги на полу
        var rnd = new System.Random(h);
        Color[] cols = { new Color(0.47f, 0.1f, 0.09f), new Color(0.12f, 0.24f, 0.43f), new Color(0.14f, 0.31f, 0.16f), new Color(0.43f, 0.31f, 0.12f) };
        for (int i = 0; i < 3 + h % 4; i++)
        {
            var bk = Block(deco, "Book", wallAt - n * (0.8f + (float)rnd.NextDouble() * 1.0f) + tan * ((float)rnd.NextDouble() * 2.4f - 1.2f) + Vector3.up * 0.03f,
                           new Vector3(0.18f, 0.05f, 0.25f), Mat("CastleBook" + (i % 4), null, cols[i % 4], 0.2f), false);
            bk.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, i % 3 == 0 ? 80f : 0f);
        }
    }

    static void WallBench(Transform furn, GameObject bench, Vector3 wallAt, Vector3 n, bool tipped)
    {
        Vector3 tan = Vector3.Cross(Vector3.up, n);
        var b = PlaceProp(bench, furn, wallAt - n * 0.5f, 0.85f, tan, true);
        if (b == null) return;
        if (tipped)                                                         // скамья на боку
        {
            b.transform.rotation = Quaternion.AngleAxis(90f, tan) * b.transform.rotation;
            Bounds bb = WorldBounds(b);
            b.transform.position += Vector3.up * (0f - bb.min.y);
        }
        ToWall(b, wallAt, n, 0.08f);
    }

    static void DiningSet(Transform furn, Transform deco, Vector3 c, Vector3 along, GameObject table, GameObject chair, GameObject candle, int h, ref int lit, Material iron)
    {
        var tb = PlaceProp(table, furn, c, 0.8f, along, true);
        if (tb == null) return;
        Bounds b = WorldBounds(tb);
        Vector3 side = Vector3.Cross(Vector3.up, along);
        float halfLen = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z))));
        float halfW = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
        int k = 0;
        foreach (float s in new[] { -1f, 1f })
            foreach (float a in new[] { -0.5f, 0.5f })
            {
                k++;
                Vector3 at = c + side * s * (halfW + 0.45f) + along * a * halfLen;
                var ch = PlaceProp(chair, furn, at, 1.0f, Vector3.zero, true);
                if (ch == null) continue;
                ch.transform.rotation = Quaternion.LookRotation(-side * s);   // лицом к столу
                if ((h + k) % 3 == 0)                                          // опрокинут
                {
                    ch.transform.rotation = Quaternion.AngleAxis(90f, along) * ch.transform.rotation;
                    ch.transform.position += side * s * 0.4f;
                }
                Bounds cb = WorldBounds(ch);
                ch.transform.position += Vector3.up * (0f - cb.min.y);
            }
        // канделябр на столе
        if (candle != null)
        {
            var cd = PlaceProp(candle, deco, c + Vector3.up * b.max.y, 0.6f, Vector3.zero, false);
            if (h % 2 == 0) LightCandle(cd, iron, ref lit);
            else cd.transform.rotation = Quaternion.Euler(0f, h % 360, 90f);     // опрокинут на столе
        }
    }

    static void Candelabra(Transform deco, GameObject candle, Vector3 at, int h, ref int lit, Material iron)
    {
        var cd = PlaceProp(candle, deco, at, 1.6f, Vector3.zero, false);
        if (cd == null) return;
        if (h % 3 == 0)                                                     // лежит на полу
        {
            cd.transform.rotation = Quaternion.Euler(0f, h % 360, 90f);
            Bounds b = WorldBounds(cd);
            cd.transform.position += Vector3.up * (0f - b.min.y);
        }
        else if (h % 3 == 1) LightCandle(cd, iron, ref lit);
    }

    // Горит: огоньки поверх и тёплый свет
    static void LightCandle(GameObject cd, Material iron, ref int lit)
    {
        if (cd == null) return;
        Material flame = Mat("CandleFlame", null, new Color(1f, 0.8f, 0.45f));
        flame.EnableKeyword("_EMISSION");
        flame.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.35f) * 3f);
        Bounds b = WorldBounds(cd);
        var f = Block(cd.transform.parent, "CandleFlame", new Vector3(b.center.x, b.max.y + 0.05f, b.center.z), new Vector3(0.06f, 0.12f, 0.06f), flame, false);
        f.transform.SetParent(cd.transform, true);
        var l = PointLight(cd.transform, "CandleLight", Vector3.zero, new Color(1f, 0.72f, 0.4f), 1.4f, 5f);
        l.transform.position = new Vector3(b.center.x, b.max.y + 0.2f, b.center.z);
        var fl = l.gameObject.AddComponent<CampfireFlicker>();
        fl.baseIntensity = 1.4f;
        fl.amount = 0.3f;
        fl.speed = 9f;
        lit++;
    }

    static void FallenPainting(Transform deco, Vector3 wallAt, Vector3 n, Material frog, Material frame, int h)
    {
        Vector3 tan = Vector3.Cross(Vector3.up, n);
        if (h % 2 == 0)
        {
            // перекошена на стене
            Painting(deco, wallAt - n * 0.06f + Vector3.up * 3.2f + tan * 0.6f, -n, 1.8f, frog, frame);
            Transform p = deco.GetChild(deco.childCount - 1);
            p.rotation = p.rotation * Quaternion.Euler(0f, 0f, (h % 2 == 0 ? 1f : -1f) * (8f + h % 10));
        }
        else
        {
            // упала: стоит у стены, наклонена
            Painting(deco, wallAt - n * 0.35f + Vector3.up * 0.9f + tan * -0.8f, -n, 1.7f, frog, frame);
            Transform p = deco.GetChild(deco.childCount - 1);
            p.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(-14f, 0f, 3f);
        }
    }

    static void Rug(Transform deco, Vector3 c, Vector3 along, float w, float len, Material m, float yawJitter)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Rug";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(deco, false);
        q.transform.position = c + Vector3.up * 0.012f;
        q.transform.rotation = Quaternion.LookRotation(along) * Quaternion.Euler(0f, yawJitter, 0f) * Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(w, len, 1f);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void FallenChandelier(Transform deco, Vector3 at, Material iron, int h)
    {
        Material wax = Mat("CandleWax", null, new Color(0.95f, 0.9f, 0.8f));
        var g = Group(deco, "FallenChandelier");
        g.position = at + Vector3.up * 0.25f;
        g.rotation = Quaternion.Euler(18f, h % 360, 9f);
        Cylinder(g, "Ring", Vector3.zero, new Vector3(1.8f, 0.05f, 1.8f), iron, false);
        Cylinder(g, "Hub", new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.3f), iron, false);
        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI * 2f / 7f;
            var p = new Vector3(Mathf.Cos(a) * 0.9f, 0.15f, Mathf.Sin(a) * 0.9f);
            var cdl = Cylinder(g, "Candle", p, new Vector3(0.08f, 0.15f, 0.08f), wax, false);
            if (i % 3 == 0) cdl.transform.localRotation = Quaternion.Euler(80f, i * 40f, 0f);   // выпали
        }
        var chain = Block(deco, "Chain", at + new Vector3(0.6f, 0.03f, 0.4f), new Vector3(0.06f, 0.06f, 2.2f), iron, false);
        chain.transform.rotation = Quaternion.Euler(0f, h % 180, 0f);
    }

    static void ColumnChunk(Transform furn, Vector3 at, Vector3 tan, Material stone, int h)
    {
        float len = 1.2f + (h % 5) * 0.2f;
        var cyl = Cylinder(furn, "ColumnChunk", at + Vector3.up * 0.5f, new Vector3(1f, len * 0.5f, 1f), stone, true);
        cyl.transform.rotation = Quaternion.LookRotation(tan) * Quaternion.Euler(90f, 0f, 0f);
    }

    // Колонна, обломанная на высоте: ствол короче, обломки у подножия
    static void BrokenColumn(Transform dress, Vector3 at, Material gold, Material stone, int h)
    {
        float top = 2.2f + (h % 4) * 0.6f;
        var g = Group(dress, "BrokenColumn");
        g.localPosition = at;
        Cylinder(g, "Shaft", new Vector3(0f, top * 0.5f, 0f), new Vector3(2.3f, top * 0.5f, 2.3f), stone, false);
        Block(g, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(2.7f, 0.5f, 2.7f), stone, false);
        Block(g, "Ring", new Vector3(0f, 1.4f, 0f), new Vector3(2.45f, 0.12f, 2.45f), gold, false);
        var shard = Block(g, "Shard", new Vector3(0.3f, top + 0.15f, 0.2f), new Vector3(1.4f, 0.5f, 1.1f), stone, false);
        shard.transform.localRotation = Quaternion.Euler(14f, h % 90, 8f);
    }

    static void RubblePile(Transform furn, Transform deco, Vector3 at, float size, Material stone, int h)
    {
        var rnd = new System.Random(h + 7);
        var g = Group(furn, "Rubble");
        g.position = at;
        Block(g, "Core", new Vector3(0f, size * 0.18f, 0f), new Vector3(size, size * 0.36f, size * 0.8f), stone);
        for (int i = 0; i < 6; i++)
        {
            float s = size * (0.25f + (float)rnd.NextDouble() * 0.35f);
            var r = Block(deco, "Stone", at + new Vector3(((float)rnd.NextDouble() - 0.5f) * size * 1.6f, s * 0.35f, ((float)rnd.NextDouble() - 0.5f) * size * 1.4f),
                          new Vector3(s, s * 0.7f, s * 0.9f), stone, false);
            r.transform.rotation = Quaternion.Euler((float)rnd.NextDouble() * 40f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 40f);
        }
    }

    static void Crates(Transform furn, Vector3 at, Vector3 tan, GameObject barrel, GameObject barrels, GameObject crate, GameObject crateRopes, int h)
    {
        var a = PlaceProp(h % 2 == 0 ? crate : crateRopes, furn, at - tan * 0.7f, 0.9f, tan, true);
        var b = PlaceProp(h % 3 == 0 ? barrels : barrel, furn, at + tan * 0.8f, 1.0f, tan, true);
        if (b != null && h % 4 == 1)                                       // бочка на боку
        {
            b.transform.rotation = Quaternion.AngleAxis(90f, tan) * b.transform.rotation;
            Bounds bb = WorldBounds(b);
            b.transform.position += Vector3.up * (0f - bb.min.y);
        }
        if (a != null && h % 5 == 2) a.transform.rotation = Quaternion.Euler(0f, 25f, 0f) * a.transform.rotation;
    }

    static void LeaningBeam(Transform deco, Vector3 at, Vector3 tan, Material beam, int h)
    {
        var b = Block(deco, "FallenBeam", at + Vector3.up * 1.7f, new Vector3(0.32f, 0.32f, 4.6f), beam, false);
        b.transform.rotation = Quaternion.LookRotation(tan) * Quaternion.Euler((h % 2 == 0 ? 1f : -1f) * 42f, 0f, 0f);
    }

    static void Bones(Transform deco, Vector3 at, Material bone, int h)
    {
        var rnd = new System.Random(h + 3);
        var g = Group(deco, "Bones");
        g.position = at;
        var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        skull.name = "Skull";
        Object.DestroyImmediate(skull.GetComponent<Collider>());
        skull.transform.SetParent(g, false);
        skull.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        skull.transform.localScale = new Vector3(0.2f, 0.18f, 0.24f);
        skull.transform.localRotation = Quaternion.Euler(0f, h % 360, 20f);
        skull.GetComponent<MeshRenderer>().sharedMaterial = bone;
        Block(g, "Jaw", new Vector3(0.02f, 0.03f, 0.08f), new Vector3(0.12f, 0.04f, 0.08f), bone, false);
        for (int i = 0; i < 4 + h % 4; i++)
        {
            var b = Cylinder(g, "Bone", new Vector3(((float)rnd.NextDouble() - 0.5f) * 1.2f, 0.03f, ((float)rnd.NextDouble() - 0.5f) * 1.2f),
                             new Vector3(0.05f, 0.16f + (float)rnd.NextDouble() * 0.1f, 0.05f), bone, false);
            b.transform.localRotation = Quaternion.Euler(90f, (float)rnd.NextDouble() * 360f, 0f);
        }
    }

    // Паутина в верхнем углу клетки на стене d, с края side (+1 / -1 по касательной)
    static void Cobweb(Transform deco, Vector3 c, Vector2Int d, float side, Material web, float size)
    {
        Vector3 n = WallNormal(d), tan = Vector3.Cross(Vector3.up, n);
        Vector3 corner = c + n * (CellP * 0.5f - 0.03f) + tan * side * (CellP * 0.5f) + Vector3.up * CastleH;
        var q = WallQuad(deco, "Cobweb", corner - tan * side * size * 0.5f - Vector3.up * size * 0.5f, n, size, web, false);
        // вершина паутины -- в левом верхнем углу картинки: угол справа -- отразить
        Vector3 right = q.transform.right;
        if (Vector3.Dot(right, tan * side) > 0f) q.transform.localScale = new Vector3(-size, size, 1f);
    }

    // Квадрат на стене: лицом в клетку (n -- к стене)
    static GameObject WallQuad(Transform parent, string name, Vector3 at, Vector3 n, float size, Material m, bool shadows)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.position = at - n * 0.02f;
        q.transform.rotation = Quaternion.LookRotation(n);
        q.transform.localScale = new Vector3(size, size, 1f);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return q;
    }
}
