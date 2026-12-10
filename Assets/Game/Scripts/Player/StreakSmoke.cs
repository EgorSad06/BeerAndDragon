using UnityEngine;

// Дым стрика подката (KickStreak) в аниме-стиле: плотные клубы с тёмным контуром и тенью "под cel-shading"
// плюс закрученные цветные штрихи-ленты. Цвет -- ступени стрика (KickStreakTiers).
//  - от первого лица: мелкие клубы и тонкие штрихи из-под носка ноги в кадре, быстро уносятся назад-вниз-вбок
//    (система в координатах камеры; немного -- чтобы не загораживать обзор, количество -- fpPuffRate / fpSwirlRate);
//  - от третьего лица: то же самое у ног рыцаря, в мире -- шлейф остаётся позади;
//  - на каждом сбитом -- взрыв клубов и штрихов там, где стоял скелет; на новой ступени -- вдвое больше.
// Текстуры рисуются кодом, материал -- копия сигаретного дыма (ItemUser.smokeMaterial), чтобы шейдер точно был в сборке.
public class StreakSmoke : MonoBehaviour
{
    [Header("Сколько дыма из-под ноги (в секунду: на 1-й ступени .. на последней)")]
    public Vector2 fpPuffRate = new Vector2(8f, 16f);       // от первого лица -- не загораживать обзор
    public Vector2 fpSwirlRate = new Vector2(3f, 6f);
    public Vector2 worldPuffRate = new Vector2(14f, 26f);   // от третьего лица
    public Vector2 worldSwirlRate = new Vector2(5f, 10f);

    private KickStreak streak;
    private KnightMovement movement;
    private PlayerSlide slide;
    private Transform cam;

    private ParticleSystem fpPuffs, fpSwirls, worldPuffs, worldSwirls, burstPuffs, burstSwirls;
    private Material puffMat, swirlMat;
    private Texture2D puffTex, swirlTex;

    public static StreakSmoke Create(KickStreak streak)
    {
        StreakSmoke s = new GameObject("StreakSmoke").AddComponent<StreakSmoke>();
        s.Init(streak);
        return s;
    }

    private void Init(KickStreak owner)
    {
        streak = owner;
        movement = owner.GetComponent<KnightMovement>();
        slide = owner.GetComponent<PlayerSlide>();
        CameraPOV look = owner.GetComponentInChildren<CameraPOV>();
        cam = look != null ? look.transform : null;

        ItemUser items = owner.GetComponent<ItemUser>();
        Material template = items != null ? items.smokeMaterial : null;
        puffTex = MakePuffSheet(128);
        swirlTex = MakeSwirlTexture();
        puffMat = MakeMaterial(template, puffTex);
        swirlMat = MakeMaterial(template, swirlTex);

        // от первого лица -- в координатах камеры
        Transform fpRoot = new GameObject("FirstPerson").transform;
        fpRoot.SetParent(cam != null ? cam : transform, false);
        fpPuffs = Puffs(fpRoot, true);
        fpSwirls = Swirls(fpRoot, true);
        // от третьего лица -- в мире
        worldPuffs = Puffs(transform, false);
        worldSwirls = Swirls(transform, false);
        // взрывы на сбитых -- в мире, вручную через Emit
        burstPuffs = BurstPuffs(transform);
        burstSwirls = BurstSwirls(transform);
    }

    void OnDestroy()
    {
        if (fpPuffs != null) Destroy(fpPuffs.transform.parent.gameObject);
        Destroy(puffMat); Destroy(swirlMat); Destroy(puffTex); Destroy(swirlTex);
    }

    void LateUpdate()
    {
        if (streak == null) { Destroy(gameObject); return; }   // игрока не стало (смена сцены)

        bool riding = streak.Riding;
        bool fp = slide != null && slide.FootVisible;
        Color c = streak.Tier.smoke;
        float strength = streak.Tier.lines;   // 0.4..1 -- ступень

        if (fp) fpPuffs.transform.parent.position = slide.FootWorld;
        Vector3 forward = movement.orientation != null ? movement.orientation.forward : streak.transform.forward;
        worldPuffs.transform.position = streak.transform.position + Vector3.down * (movement.playerHeight * 0.5f - 0.2f) + forward * 0.4f;
        worldSwirls.transform.position = worldPuffs.transform.position;

        float k = Mathf.InverseLerp(KickStreakTiers.All[0].lines, 1f, strength);
        Set(fpPuffs, riding && fp, c, Mathf.Lerp(fpPuffRate.x, fpPuffRate.y, k));
        Set(fpSwirls, riding && fp, c, Mathf.Lerp(fpSwirlRate.x, fpSwirlRate.y, k));
        Set(worldPuffs, riding && !fp, c, Mathf.Lerp(worldPuffRate.x, worldPuffRate.y, k));
        Set(worldSwirls, riding && !fp, c, Mathf.Lerp(worldSwirlRate.x, worldSwirlRate.y, k));
    }

    private static void Set(ParticleSystem ps, bool on, Color c, float rate)
    {
        var e = ps.emission;
        e.enabled = on;
        if (!on) return;
        e.rateOverTime = rate;
        var main = ps.main;
        main.startColor = c;
    }

    // Взрыв клубов и штрихов на сбитом скелете
    public void Burst(Vector3 point, Color color, bool levelUp)
    {
        var p = new ParticleSystem.EmitParams { position = point, startColor = color, applyShapeToPosition = true };
        burstPuffs.Emit(p, levelUp ? 30 : 16);
        burstSwirls.Emit(p, levelUp ? 18 : 9);
    }

    // ---------------------------------------------------------------- системы

    private ParticleSystem NewSystem(string name, Transform parent, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 400;
        var e = ps.emission;
        e.enabled = false;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    // Клубы: выскакивают, раздуваются и схлопываются (как в аниме), а не тают
    private ParticleSystem Puffs(Transform parent, bool firstPerson)
    {
        ParticleSystem ps = NewSystem(firstPerson ? "FPPuffs" : "Puffs", parent, puffMat);
        var main = ps.main;
        main.startLifetime = firstPerson ? new ParticleSystem.MinMaxCurve(0.2f, 0.4f) : new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = 0f;
        main.startSize = firstPerson ? new ParticleSystem.MinMaxCurve(0.04f, 0.09f) : new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.simulationSpace = firstPerson ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = firstPerson ? 0.03f : 0.15f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        if (firstPerson)
        {
            // камера смотрит по +Z, нога справа: назад, вправо-наружу и чуть вверх
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.4f, 0.1f);
            vel.z = new ParticleSystem.MinMaxCurve(-3.5f, -2.0f);
        }
        else
        {
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            vel.y = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
        }

        PuffLook(ps);
        ps.Play();
        return ps;
    }

    // Штрихи: невидимые частицы с лентами-следами, шум закручивает их в завитки
    private ParticleSystem Swirls(Transform parent, bool firstPerson)
    {
        ParticleSystem ps = NewSystem(firstPerson ? "FPSwirls" : "Swirls", parent, puffMat);
        var main = ps.main;
        main.startLifetime = firstPerson ? new ParticleSystem.MinMaxCurve(0.2f, 0.35f) : new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startSpeed = 0f;
        main.startSize = 0f;
        main.simulationSpace = firstPerson ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = firstPerson ? 0.05f : 0.2f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        if (firstPerson)
        {
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0.2f, 1.6f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(-3.5f, -1.5f);
        }
        else
        {
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            vel.y = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        }

        SwirlLook(ps, firstPerson ? 0.015f : 0.1f, firstPerson ? 1f : 3f);
        ps.Play();
        return ps;
    }

    private ParticleSystem BurstPuffs(Transform parent)
    {
        ParticleSystem ps = NewSystem("BurstPuffs", parent, puffMat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.15f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        var limit = ps.limitVelocityOverLifetime;   // разлетаются рывком и сразу тормозят
        limit.enabled = true;
        limit.limit = 0.6f;
        limit.dampen = 0.2f;

        PuffLook(ps);
        ps.Play();
        return ps;
    }

    private ParticleSystem BurstSwirls(Transform parent)
    {
        ParticleSystem ps = NewSystem("BurstSwirls", parent, puffMat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
        main.startSize = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 1.5f;
        limit.dampen = 0.12f;

        SwirlLook(ps, 0.14f, 4f);
        ps.Play();
        return ps;
    }

    private void PuffLook(ParticleSystem ps)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve pop = new AnimationCurve(
            new Keyframe(0f, 0.3f), new Keyframe(0.18f, 1f), new Keyframe(0.7f, 1.15f), new Keyframe(1f, 0f));
        size.size = new ParticleSystem.MinMaxCurve(1f, pop);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var col = ps.colorOverLifetime;   // плотные до конца, тают только в самом хвосте
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var sheet = ps.textureSheetAnimation;   // 4 разных клуба в одной текстуре 2x2, у каждой частицы свой
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
    }

    private void SwirlLook(ParticleSystem ps, float width, float noise)
    {
        var trails = ps.trails;
        trails.enabled = true;
        trails.mode = ParticleSystemTrailMode.PerParticle;
        trails.ratio = 1f;
        trails.lifetime = new ParticleSystem.MinMaxCurve(0.7f);
        trails.minVertexDistance = 0.02f;
        trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
        trails.dieWithParticles = true;
        trails.sizeAffectsWidth = false;
        trails.inheritParticleColor = true;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(width, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        trails.colorOverTrail = fade;

        var n = ps.noise;
        n.enabled = true;
        n.strength = noise;
        n.frequency = 1.4f;
        n.scrollSpeed = 1.2f;
        n.damping = true;
        n.quality = ParticleSystemNoiseQuality.Medium;

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.trailMaterial = swirlMat;
    }

    // ---------------------------------------------------------------- текстуры

    private static Material MakeMaterial(Material template, Texture2D tex)
    {
        Material m;
        if (template != null) m = new Material(template);
        else
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) return null;
            m = new Material(s);
            ItemUser.SetupTransparent(m);
        }
        m.name = "StreakSmoke_" + tex.name;
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        return m;
    }

    // 2x2 разных клуба: объединение нескольких кругов, толстый тёмный контур, тень снизу-справа.
    // Белая заливка красится цветом частицы, контур остаётся тёмным -- как обводка в аниме.
    private static Texture2D MakePuffSheet(int cell)
    {
        int size = cell * 2;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "CelPuffs", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        Color32[] px = new Color32[size * size];
        System.Random rnd = new System.Random(7);
        for (int frame = 0; frame < 4; frame++)
        {
            int count = 4 + rnd.Next(3);
            Vector3[] circles = new Vector3[count];   // x, y, радиус в долях клетки
            for (int i = 0; i < count; i++)
            {
                float r = 0.13f + (float)rnd.NextDouble() * 0.1f;
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0);
                float d = i == 0 ? 0f : 0.08f + (float)rnd.NextDouble() * 0.14f;
                circles[i] = new Vector3(0.5f + Mathf.Cos(a) * d, 0.5f + Mathf.Sin(a) * d, r);
            }
            int ox = (frame % 2) * cell, oy = (frame / 2) * cell;
            float px1 = 1f / cell;
            const float ink = 0.045f;
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / cell, (y + 0.5f) / cell);
                    float d = Sdf(circles, p);
                    float alpha = Mathf.Clamp01(0.5f - d / (1.5f * px1));
                    // заливка: тень там, где шаг вниз-вправо уже выходит за край клуба
                    float fill = Sdf(circles, p + new Vector2(0.06f, -0.06f)) > -ink * 0.5f ? 0.68f : 1f;
                    // тёмный контур шириной ink, с мягким переходом к заливке
                    float edge = Mathf.Clamp01((-ink - d) / (1.5f * px1));
                    float v = Mathf.Lerp(0.06f, fill, edge);
                    byte b = (byte)(v * 255f);
                    px[(oy + y) * size + ox + x] = new Color32(b, b, b, (byte)(alpha * 255f));
                }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static float Sdf(Vector3[] circles, Vector2 p)
    {
        float d = float.MaxValue;
        foreach (Vector3 c in circles)
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(c.x, c.y)) - c.z);
        return d;
    }

    // Лента штриха: по краям тёмная обводка, в середине яркая заливка (красится цветом частицы)
    private static Texture2D MakeSwirlTexture()
    {
        const int w = 32, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "CelSwirl", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f;   // 0 -- центр ленты, 1 -- край
            float alpha = Mathf.Clamp01((1f - v) * 8f);
            float shade = v > 0.72f ? 0.06f : 1f;
            for (int x = 0; x < w; x++)
            {
                byte b = (byte)(shade * 255f);
                px[y * w + x] = new Color32(b, b, b, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
