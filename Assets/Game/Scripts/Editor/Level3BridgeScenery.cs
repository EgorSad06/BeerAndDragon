using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using G = GeneratedAssets;

// Декорации сцены «Мост» (Lvl3_Bridge), по присланным картинкам: замок и башня стоят в тумане и уходят стенами и
// башнями «бесконечно» вниз, в дымку пропасти (дна нет); площадки у ворот замка и у башни -- каменные балконы с
// балюстрадой на ступенчатых консолях; мост -- каменный, на круглых арках из клинчатых камней с надарочными стенками,
// с карнизом и парапетом; опоры с волнорезами и поясами уходят вниз; на камне -- плющ, лишайник, мох, из опор и из
// стены замка растут деревья (tree_pack). Туман -- облака-частицы вокруг замка, башни и под мостом.
// Всё, что в deck, рушится в конце (BridgeCollapse), опоры (piers) остаются.
public static partial class Level3Tool
{
    const float AbyssBottom = -260f;                               // ниже -- только туман
    static readonly float[] PierX = { 20f, 60f, 100f, 140f, 180f };
    const float PierHalf = 3.5f;

    // ---------------------------------------------------------------- мост

    static void BuildBridgeSpan(Transform deck, Transform piers, Material stone, Material moss, Material iron)
    {
        float hw = BridgeHalf;
        // настил по 10 м: плита, под ней -- тело, карниз-пояс, парапет со столбиками и плитой-покрытием
        for (int i = 0; i < BridgeLen / 10f; i++)
        {
            float x = 5f + i * 10f;
            Block(deck, "DeckSlab", new Vector3(x, -0.6f, 0f), new Vector3(10f, 1.2f, hw * 2f), i % 3 == 1 ? moss : stone);
            Block(deck, "Under", new Vector3(x, -2.4f, 0f), new Vector3(10f, 2.4f, hw * 2f - 0.8f), stone, false);
            Block(deck, "Cornice", new Vector3(x, -1.35f, 0f), new Vector3(10f, 0.5f, hw * 2f + 1.6f), stone, false);
            Block(deck, "CorniceDrip", new Vector3(x, -1.75f, 0f), new Vector3(10f, 0.3f, hw * 2f + 1.2f), moss, false);
            foreach (float side in new[] { -1f, 1f })
            {
                bool broken = i % 7 == 4 && side > 0f;                             // в одном месте парапет обвалился (но не дыра)
                float ph = broken ? 0.7f : 1.1f;
                Block(deck, "Parapet", new Vector3(x, ph * 0.5f, side * (hw + 0.25f)), new Vector3(10f, ph, 0.5f), i % 4 == 2 ? moss : stone);
                if (!broken) Block(deck, "Coping", new Vector3(x, ph + 0.08f, side * (hw + 0.25f)), new Vector3(10f, 0.16f, 0.72f), stone, false);
                Block(deck, "Rail", new Vector3(x, 1.5f, side * (hw + 0.25f)), new Vector3(10f, 2f, 0.5f), null, true, false);   // невидимо выше -- не перепрыгнуть
                Block(deck, "ParapetPost", new Vector3(x - 4.7f, 0.7f, side * (hw + 0.25f)), new Vector3(0.6f, 1.4f, 0.78f), stone, false);
            }
        }
        // арки: между опорами и от крайних опор к балконам
        var spans = new List<Vector2> { new Vector2(0f, PierX[0] - PierHalf) };
        for (int i = 0; i + 1 < PierX.Length; i++) spans.Add(new Vector2(PierX[i] + PierHalf, PierX[i + 1] - PierHalf));
        spans.Add(new Vector2(PierX[PierX.Length - 1] + PierHalf, BridgeLen));
        foreach (Vector2 s in spans) Arch(deck, s.x, s.y, stone, moss);
        // опоры: до самого низа, с волнорезами с боков, пояса, импосты под пятами арок
        foreach (float x in PierX)
        {
            float h = -2f - AbyssBottom;
            Block(piers, "Pier", new Vector3(x, AbyssBottom + h * 0.5f, 0f), new Vector3(PierHalf * 2f, h, 10f), stone);
            foreach (float side in new[] { -1f, 1f })
            {
                var nose = Block(piers, "PierNose", new Vector3(x, AbyssBottom + (h - 4f) * 0.5f, side * 5f), new Vector3(4.95f, h - 4f, 4.95f), moss, false);
                nose.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                Block(piers, "PierNoseCap", new Vector3(x, -5f, side * 5f), new Vector3(3.2f, 1.6f, 3.2f), stone, false).transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }
            float spring = -5.4f - (PierX[1] - PierX[0] - PierHalf * 2f) * 0.5f;
            Block(piers, "PierImpost", new Vector3(x, spring - 0.4f, 0f), new Vector3(PierHalf * 2f + 0.8f, 0.8f, 10.8f), stone, false);
            for (float y = spring - 14f; y > -110f; y -= 22f)
                Block(piers, "PierBand", new Vector3(x, y, 0f), new Vector3(PierHalf * 2f + 0.6f, 1f, 10.6f), moss, false);
        }
        // фонари с огнём вдоль парапета
        for (float x = 10f; x < BridgeLen; x += 30f)
            foreach (float side in new[] { -1f, 1f })
            {
                Block(deck, "LampPost", new Vector3(x, 1.9f, side * (hw + 0.25f)), new Vector3(0.25f, 2.6f, 0.25f), iron, false);
                Block(deck, "LampCage", new Vector3(x, 3.35f, side * (hw + 0.25f)), new Vector3(0.45f, 0.5f, 0.45f), iron, false);
                if (side > 0f) PointLight(deck, "LampLight", new Vector3(x, 3.3f, side * (hw - 0.3f)), new Color(1f, 0.62f, 0.3f), 2.2f, 9f);
            }
    }

    // Полукруглая арка между a и b: кольцо клинчатых камней (замковый -- крупнее), над ним -- надарочные стенки до настила
    static void Arch(Transform deck, float a, float b, Material stone, Material moss)
    {
        float L = b - a, c = (a + b) * 0.5f, R = L * 0.5f, T = 1.7f;
        float crown = -5.4f, spring = crown - R;                           // замок арки -- под настилом
        float rm = R + T * 0.5f;
        int n = Mathf.Max(9, Mathf.RoundToInt(Mathf.PI * rm / 1.5f));
        float seg = Mathf.PI * rm / n * 1.04f;
        for (int j = 0; j < n; j++)
        {
            float t = Mathf.PI * (j + 0.5f) / n;
            bool key = j == n / 2;
            var v = Block(deck, key ? "Keystone" : "Voussoir", new Vector3(c + Mathf.Cos(t) * rm, spring + Mathf.Sin(t) * rm, 0f),
                          new Vector3(seg * (key ? 1.15f : 1f), T * (key ? 1.25f : 1f), BridgeHalf * 2f - (key ? 0.2f : 0.5f)), j % 5 == 2 ? moss : stone, false);
            v.transform.localRotation = Quaternion.Euler(0f, 0f, t * Mathf.Rad2Deg + 90f);
        }
        // надарочные стенки: столбики по 1.5 м от кольца до тела настила
        for (float x = a + 0.75f; x < b; x += 1.5f)
        {
            float dx = x - c;
            float ext = spring + Mathf.Sqrt(Mathf.Max(0f, (R + T) * (R + T) - dx * dx)) - 0.5f;
            float top = -3.4f, h = top - ext;
            if (h < 0.2f) continue;
            Block(deck, "Spandrel", new Vector3(x, (top + ext) * 0.5f, 0f), new Vector3(1.52f, h, BridgeHalf * 2f - 0.9f), Mathf.Abs(dx) > R * 0.7f ? moss : stone, false);
        }
    }

    // ---------------------------------------------------------------- башни и балконы

    // Под башней -- те же «бочонки» Tower_Mid до самого низа
    static void TowerDown(Transform parent, Vector3 basePos, float k, int levels)
    {
        Tower(parent, basePos, k, levels);
        GameObject mid = Pack("Castle/Tower_Mid");
        var t = Group(parent, "TowerRoots");
        t.localPosition = basePos;
        for (float y = -2f * k; y > AbyssBottom - 2f * k; y -= 2f * k) Piece(mid, t, new Vector3(0f, y, 0f), k, false, solid: false);
    }

    // Балкон: плита (верх -- на 0), снизу ступенчатые консоли к стене, по краю -- балюстрада (столбики, перила, тумбы)
    // и невидимая стена; в середине внешнего края -- проход на мост (|z| < BridgeHalf). wallAtMin -- стена со стороны x0.
    static void Balcony(Transform parent, string name, float x0, float x1, float hz, bool wallAtMin, Material stone, Material floor)
    {
        var g = Group(parent, name);
        Block(g, "BalconyFloor", new Vector3((x0 + x1) * 0.5f, -0.6f, 0f), new Vector3(x1 - x0, 1.2f, hz * 2f), floor);
        Block(g, "BalconyEdge", new Vector3((x0 + x1) * 0.5f, -1.35f, 0f), new Vector3(x1 - x0, 0.5f, hz * 2f + 0.8f), stone, false);
        float len = x1 - x0;
        for (int i = 1; i <= 9; i++)                                           // консоли: каждая ниже -- короче и уже
        {
            float f = 1f - i / 10.5f, d = len * f;
            float xa = wallAtMin ? x0 : x1 - d, xb = wallAtMin ? x0 + d : x1;
            Block(g, "BalconyBase", new Vector3((xa + xb) * 0.5f, -1.6f - (i - 0.5f) * 1.5f, 0f), new Vector3(d, 1.5f, hz * 2f * (1f - i * 0.055f)), stone, false);
        }
        float edge = wallAtMin ? x1 : x0;
        // балюстрада: по бокам (z = +-hz) и по внешнему краю (кроме прохода на мост)
        foreach (float side in new[] { -1f, 1f })
        {
            Rail(g, new Vector3(x0, 0f, side * hz), new Vector3(x1, 0f, side * hz), stone);
            Rail(g, new Vector3(edge, 0f, side * hz), new Vector3(edge, 0f, side * (BridgeHalf + 0.5f)), stone);
        }
    }

    // Балюстрада от a до b: цоколь, балясины через 0.55 м, перила, тумбы через ~5 м; невидимая стена выше роста
    static void Rail(Transform g, Vector3 a, Vector3 b, Material stone)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.3f) return;
        Vector3 dir = d / len, mid = (a + b) * 0.5f;
        Quaternion rot = Quaternion.LookRotation(dir);
        GameObject Piece3(string n, Vector3 at, Vector3 size, bool solid = false, bool visible = true)
        {
            var go = Block(g, n, at, size, stone, solid, visible);
            go.transform.localRotation = rot;
            return go;
        }
        Piece3("RailPlinth", mid + Vector3.up * 0.14f, new Vector3(0.5f, 0.28f, len));
        Piece3("RailTop", mid + Vector3.up * 1.02f, new Vector3(0.56f, 0.18f, len + 0.2f));
        Piece3("RailWall", mid + Vector3.up * 1.6f, new Vector3(0.5f, 3.2f, len), true, false);
        int posts = Mathf.Max(1, Mathf.RoundToInt(len / 5f));
        for (int i = 0; i <= posts; i++) Piece3("RailPost", a + d * (i / (float)posts) + Vector3.up * 0.6f, new Vector3(0.5f, 1.2f, 0.5f));
        int n = Mathf.FloorToInt(len / 0.55f);
        for (int i = 1; i < n; i++)
        {
            Vector3 p = a + dir * (i * 0.55f);
            Piece3("Baluster", p + Vector3.up * 0.6f, new Vector3(0.15f, 0.72f, 0.15f));
        }
    }

    // ---------------------------------------------------------------- туман

    // Радиус главной башни (по первому «бочонку») -- до её стены тянется балкон и по ней вьётся плющ
    static float TowerRadius(Transform towerGroup)
    {
        Transform t = towerGroup.childCount > 0 ? towerGroup.GetChild(0) : null;
        if (t == null || t.childCount == 0) return 18f;
        return Mathf.Max(4f, WorldBounds(t.GetChild(0).gameObject).size.x * 0.5f);
    }

    // Туман клубами: вокруг замка и башни, под мостом и по бокам от него, внизу -- море облаков.
    // Над настилом и у ворот (где армия и кат-сцена) -- чисто, чтобы не мешал игре.
    static void Fog(Transform world)
    {
        var f = Group(world, "Fog");
        FogBank(f, "FogCastleBelow", new Vector3(-36f, -26f, 0f), new Vector3(60f, 34f, 150f), new Vector2(22f, 40f), 0.55f, 80);
        FogBank(f, "FogCastleL", new Vector3(-44f, 10f, 56f), new Vector3(46f, 34f, 22f), new Vector2(18f, 32f), 0.45f, 32);
        FogBank(f, "FogCastleR", new Vector3(-44f, 10f, -56f), new Vector3(46f, 34f, 22f), new Vector2(18f, 32f), 0.45f, 32);
        FogBank(f, "FogCastleHigh", new Vector3(-70f, 40f, 0f), new Vector3(50f, 26f, 120f), new Vector2(24f, 40f), 0.4f, 36);
        FogBank(f, "FogUnderBridge", new Vector3(BridgeLen * 0.5f, -36f, 0f), new Vector3(BridgeLen + 40f, 34f, 120f), new Vector2(28f, 48f), 0.5f, 120);
        FogBank(f, "FogBridgeL", new Vector3(BridgeLen * 0.5f, -4f, 40f), new Vector3(BridgeLen + 40f, 14f, 30f), new Vector2(16f, 30f), 0.38f, 70);
        FogBank(f, "FogBridgeR", new Vector3(BridgeLen * 0.5f, -4f, -40f), new Vector3(BridgeLen + 40f, 14f, 30f), new Vector2(16f, 30f), 0.38f, 70);
        FogBank(f, "FogTowerBelow", new Vector3(TowerAt.x + 4f, -24f, 0f), new Vector3(70f, 40f, 120f), new Vector2(24f, 42f), 0.55f, 70);
        FogBank(f, "FogTowerHigh", new Vector3(TowerAt.x + 20f, 34f, 0f), new Vector3(60f, 40f, 110f), new Vector2(24f, 42f), 0.4f, 40);
        FogBank(f, "CloudSea", new Vector3(BridgeLen * 0.5f, -125f, 0f), new Vector3(BridgeLen + 500f, 30f, 500f), new Vector2(60f, 90f), 0.7f, 160);
    }


    // Облака тумана: большие мягкие клубы в коробке size, медленно плывут по ветру, уже стоят при загрузке (prewarm)
    static void FogBank(Transform parent, string name, Vector3 center, Vector3 size, Vector2 puff, float alpha, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(36f, 54f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(puff.x, puff.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.66f, 0.64f, 0.67f, alpha), new Color(0.84f, 0.82f, 0.84f, alpha));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        var em = ps.emission;
        em.rateOverTime = max / 42f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);                       // ветер вдоль пропасти
        vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var rotl = ps.rotationOverLifetime;
        rotl.enabled = true;
        rotl.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = SmokeMaterial();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.maxParticleSize = 1.2f;                                                 // вблизи не закрывает весь экран
        ps.Play();
    }

    // ---------------------------------------------------------------- зелень

    static Mesh GreenQuad(string file, bool top)
    {
        string path = BridgeDir + file;
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m != null) return m;
        m = new Mesh { name = file };
        float y0 = top ? -1f : 0f, y1 = top ? 0f : 1f;                              // плющ висит от верха, мох стоит на низе
        m.vertices = new[] { new Vector3(-0.5f, y0, 0f), new Vector3(0.5f, y0, 0f), new Vector3(-0.5f, y1, 0f), new Vector3(0.5f, y1, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static GameObject Green(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Vector3 normal, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.LookRotation(-normal, Vector3.up);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    // Плющ, лишайник, мох и деревья: на мосту (deck -- падают вместе с ним), на опорах, стене замка и башне
    static void Greenery(Transform deck, Transform piers, Transform castle, Transform tower, Vector3 towerAt, float towerR)
    {
        Texture2D ivyTex = BridgeTexture("ivy_curtain.png", false), lichenTex = BridgeTexture("lichen.png", false), mossTex = BridgeTexture("moss_clump.png", false);
        if (ivyTex == null || lichenTex == null || mossTex == null) return;
        Material ivy = G.CutoutMaterial("M_Lvl3_Ivy", ivyTex, new Color(0.8f, 0.86f, 0.78f));
        Material lichen = G.CutoutMaterial("M_Lvl3_Lichen", lichenTex, new Color(0.85f, 0.85f, 0.8f));
        Material moss = G.CutoutMaterial("M_Lvl3_MossClump", mossTex, new Color(0.8f, 0.86f, 0.76f));
        Mesh hang = GreenQuad("green_hang.asset", true), stand = GreenQuad("green_stand.asset", false);
        var rnd = new System.Random(31);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        float hw = BridgeHalf;

        // мост: плющ свисает с парапета (до карниза) и из-под карниза по аркам, лишайник на парапете, мох на покрытии
        for (int i = 0; i < 34; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f, x = R(3f, BridgeLen - 3f);
            if (i % 3 == 0)
                Green(deck, "Ivy", hang, ivy, new Vector3(x, 1.15f, side * (hw + 0.53f)), new Vector3(0f, 0f, side), new Vector2(R(1.4f, 2.6f), R(1.2f, 2.2f)));
            else
                Green(deck, "Ivy", hang, ivy, new Vector3(x, -1.95f, side * (hw - 0.05f)), new Vector3(0f, 0f, side), new Vector2(R(2f, 4.5f), R(5f, 13f)));
        }
        for (int i = 0; i < 40; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            Green(deck, "Lichen", hang, lichen, new Vector3(R(2f, BridgeLen - 2f), R(0.6f, 1.05f), side * (hw + 0.515f)), new Vector3(0f, 0f, side), Vector2.one * R(0.4f, 0.8f));
        }
        for (int i = 0; i < 26; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f, x = R(2f, BridgeLen - 2f), w = R(0.7f, 1.6f);
            bool broken = side > 0f && Mathf.FloorToInt(x / 10f) % 7 == 4;     // там парапет ниже
            var at = new Vector3(x, broken ? 0.7f : 1.26f, side * (hw + 0.25f));
            Green(deck, "Moss", stand, moss, at, Vector3.forward, new Vector2(w, w * 0.35f));
            Green(deck, "Moss", stand, moss, at, Vector3.right, new Vector2(w * 0.5f, w * 0.3f));
        }
        // опоры: плети и лишайник на гранях волнорезов (их видно с моста), ниже импостов
        foreach (float x in PierX)
            foreach (float side in new[] { -1f, 1f })
                foreach (float face in new[] { -1f, 1f })
                {
                    var n = new Vector3(face, 0f, side).normalized;
                    Vector3 c = new Vector3(x, 0f, side * 5f) + new Vector3(face * 1.75f, 0f, side * 1.75f) + n * 0.03f;
                    if (rnd.NextDouble() < 0.7)
                        Green(piers, "PierIvy", hang, ivy, c + Vector3.up * R(-9f, -6.5f), n, new Vector2(R(2.2f, 3.6f), R(10f, 24f)));
                    Green(piers, "PierLichen", hang, lichen, c + Vector3.up * R(-40f, -10f) + n * 0.01f, n, Vector2.one * R(1.4f, 2.8f));
                }
        // стена замка: завесы плюща с зубцов и лишайник
        float cx = CastleGate.x + 0.03f;
        foreach (float z in new[] { -38f, -27f, -19f, 21f, 30f, 41f })
            Green(castle, "WallIvy", hang, ivy, new Vector3(cx, 18f, z), Vector3.right, new Vector2(R(4f, 7f), R(10f, 20f)));
        foreach (float z in new[] { -30f, -22f, 18f, 26f, 36f })
            Green(castle, "FoundationIvy", hang, ivy, new Vector3(cx, -2f, z), Vector3.right, new Vector2(R(4f, 8f), R(16f, 34f)));
        foreach (float z in new[] { -33f, -26f, -21f, -18f, 19f, 23f, 28f, 33f })
            Green(castle, "WallLichen", hang, lichen, new Vector3(cx + 0.01f, R(3f, 16f), z), Vector3.right, Vector2.one * R(1.2f, 2.6f));
        // башня: плющ по кругу со стороны моста
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Deg2Rad * (180f + (i % 2 == 0 ? 1f : -1f) * R(25f, 70f));      // мимо ворот
            var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Green(tower, "TowerIvy", hang, ivy, towerAt + n * (towerR + 0.1f) + Vector3.up * R(6f, 26f), n, new Vector2(R(4f, 7f), R(10f, 22f)));
        }
        // деревья: растут из опор вбок и из стены замка, кусты на балконах
        Tree(piers, "tree07", new Vector3(PierX[1], -8.5f, 8.3f), 9f, 40f, 0f);
        Tree(piers, "tree12", new Vector3(PierX[3], -8f, -8.3f), 7.5f, -38f, 0f);
        Tree(piers, "tree03", new Vector3(PierX[2] + PierHalf + 0.3f, -26f, 2f), 8f, 0f, -42f);
        Tree(castle, "tree05", new Vector3(CastleGate.x + 0.5f, -9f, 24f), 10f, 0f, -35f);
        Tree(castle, "tree09", new Vector3(-4f, 0f, 11.5f), 6.5f, 0f, 0f);
        Tree(castle, "bush03", new Vector3(-30f, 0f, -11.8f), 1.4f, 0f, 0f);
        Tree(tower, "bush05", new Vector3(BridgeLen + 2.5f, 0f, -10.6f), 1.3f, 0f, 0f);
        Tree(tower, "bush01", new Vector3(BridgeLen + 14f, 0f, 10.6f), 1.5f, 0f, 0f);
    }

    // Дерево из tree_pack: leanX -- наклон к +Z (из боковой грани), leanZ -- к +X (из стены к мосту), без коллайдеров
    static void Tree(Transform parent, string prefab, Vector3 at, float height, float leanX, float leanZ)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(Level2Tool.TreePrefabDir + prefab + ".prefab");
        if (p == null) return;
        GameObject t = Prop(p, parent, at, height, (at.x * 37f) % 360f, false);
        t.transform.localRotation = Quaternion.Euler(leanX, 0f, leanZ) * t.transform.localRotation;
    }
}
