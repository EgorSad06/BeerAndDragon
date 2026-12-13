using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using G = GeneratedAssets;

// Lvl3_Tower: финальный бой -- Вендиго, вертолёт, Джавелин (WendigoFight). Модели -- tools/blender/lvl3_boss_models.py
// (Wendigo.fbx -- лицом к +Z, ноги в нуле, рост 1; Apache.fbx -- носом к +Z, длина 1; Javelin.fbx -- Launcher + Missile,
// трубой вдоль Z, длина 1; TetoPear.fbx -- груша, высота 1), картинки -- Boss/Textures/<имя материала>.png,
// огонь -- Boss/Fx (tools/sprites/lvl3_boss_fx.py). Звуки -- tools/audio/tower_boss_sfx.py.
//  - Вендиго (рост 6.5 м) стоит в ритуальном круге, в правой руке -- Тето-груша; анимации Wendigo.fbx (Idle, Fly, Cast,
//    Slam, Roar) -- Legacy (Animation); диалог встречи -- Npc_Lvl3_Wendigo (правится в инспекторе);
//  - принцесса Тето (1.6 м, TetoPrincess.fbx -- tools/blender/lvl3_princess.py; анимации Idle, Scared, Cheer) -- в центре
//    крыши, спрятана: в финале в неё превращается Тето-груша; говорить -- DialogueNpc, диалог Npc_Lvl3_Teto («Ты меня спас!», потом -- катсцена TetoPrincess.Ending);
//  - вертолёт (16 м) -- рядом, спрятан до второй фазы; лопасти (MainRotor, TailRotor) крутятся, поверх -- лёгкий диск
//    «размытия»; под носом -- пулемёт;
//  - префабы: ракета вертолёта (ракета Джавелина), Джавелин в руки / на экран особого предмета.
public static partial class Level3Tool
{
    const string BossModelDir = "Assets/Game/Assets/Lvl3/Boss/";
    const string BossTexDir = BossModelDir + "Textures/";
    const string BossMatDir = BossModelDir + "Materials/";
    const string BossPrefabDir = "Assets/Game/Prefabs/Lvl3/";
    const string TowerBossSounds = "Assets/Game/Assets/Sounds/TowerBoss/";
    public const string WendigoDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Lvl3_Wendigo.asset";
    public const string TetoDialoguePath = "Assets/Game/Assets/Dialogues/Npc_Lvl3_Teto.asset";
    public const string JavelinPrefabPath = BossPrefabDir + "Javelin.prefab";
    public const string HeliRocketPrefabPath = BossPrefabDir + "HeliRocket.prefab";
    const string Lvl2BossMats = "Assets/Game/Assets/Lvl2/Boombox/Maze/";        // взрыв и лимон -- из боя со Свинтусом

    public const float WendigoHeight = 6.5f, HeliLength = 16f, PearSize = 1.25f, PrincessHeight = 1.6f;
    const string BossFxDir = BossModelDir + "Fx/";
    const string WendigoHeadBone = "Bone.005", WendigoHandBone = "Bone.024";   // кости из Criaturas.fbx (W3.001)
    const float PearYaw = 0f;                                                  // груша лицом к игроку -- доворот

    static void BuildBoss(Transform root, Transform spawn)
    {
        G.EnsureFolder(BossMatDir.TrimEnd('/'));
        G.EnsureFolder(BossPrefabDir.TrimEnd('/'));
        var boss = Group(root, "Boss");

        // ---- Вендиго
        LegacyImport(BossModelDir + "Wendigo.fbx", "Idle", "Fly");
        var w = new GameObject("Wendigo");
        w.transform.SetParent(boss, false);
        w.transform.position = spawn.position;
        w.transform.rotation = Quaternion.Euler(0f, -90f, 0f);                     // лицом к лестнице (запад)
        GameObject wm = BossModel("Wendigo", w.transform, WendigoHeight);
        var col = w.AddComponent<CapsuleCollider>();
        col.height = WendigoHeight;
        col.radius = 1.7f;
        col.center = new Vector3(0f, WendigoHeight * 0.5f, 0.4f);
        var glow = PointLight(w.transform, "MouthGlow", new Vector3(0f, WendigoHeight * 0.78f, WendigoHeight * 0.42f), new Color(1f, 0.45f, 0.12f), 0f, 12f);
        var wb = w.AddComponent<WendigoBoss>();
        wb.model = wm.transform;
        wb.head = Deep(wm.transform, WendigoHeadBone);
        wb.height = WendigoHeight;
        wb.maxHealth = 4200f;                                                       // втрое больше: с АК в руках
        wb.pear = Pear(w.transform, Deep(wm.transform, WendigoHandBone));
        wb.glow = glow;
        wb.roar = Sfx("wendigo_roar");
        wb.fireCast = Sfx("fireball_cast");
        wb.iceCast = Sfx("ice_cast");

        // ---- вертолёт
        var h = new GameObject("AttackHelicopter");
        h.transform.SetParent(boss, false);
        h.transform.position = new Vector3(0f, 60f, 260f);
        GameObject hm = BossModel("Apache", h.transform, HeliLength);
        foreach (Collider c in hm.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var hb = h.AddComponent<BoxCollider>();                                     // по нему стреляют -- не мешает ракетам (owner)
        hb.size = new Vector3(3.2f, 3.6f, HeliLength * 0.95f);
        hb.center = new Vector3(0f, 0f, 0f);
        Material blur = FxMat(BossMatDir + "RotorBlur.mat", RotorTexture(), new Color(0.12f, 0.12f, 0.12f, 0.22f), false);
        Transform rotor = Deep(hm.transform, "MainRotor"), tail = Deep(hm.transform, "TailRotor");
        if (rotor == null || tail == null) Debug.LogError("[BeerAndDragon] В Apache.fbx нет MainRotor / TailRotor (tools/blender/lvl3_boss_models.py)");
        if (rotor != null) Blur(rotor, h.transform, blur, false);
        if (tail != null) Blur(tail, h.transform, blur, true);
        var heli = h.AddComponent<AttackHelicopter>();
        heli.body = hm.transform;
        heli.rotor = rotor;
        heli.tailRotor = tail;
        heli.gun = Point(h.transform, "Gun", new Vector3(0f, -0.085f, 0.3f) * HeliLength);
        heli.tracer = FxMat(BossMatDir + "Tracer.mat", null, Color.white, true);
        heli.gunShot = AssetDatabase.LoadAssetAtPath<AudioClip>(AkSounds + "ak_fire.wav");
        heli.pylons = new[]
        {
            Point(h.transform, "PylonL", new Vector3(-0.115f, -0.1f, 0.16f) * HeliLength),
            Point(h.transform, "PylonR", new Vector3(0.115f, -0.1f, 0.16f) * HeliLength),
        };
        heli.seat = Point(h.transform, "Seat", new Vector3(0f, 0.02f, 0.13f) * HeliLength);
        heli.deck = Point(h.transform, "Deck", new Vector3(0.15f, -0.07f, 0.12f) * HeliLength);
        heli.smoke = HeliSmoke(h.transform);
        heli.rotorLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(TowerBossSounds + "helicopter_loop.wav") ?? Sfx("rotor_loop");   // звук вертолёта (петля без шва)
        heli.launch = Sfx("rocket_launch");

        // ---- бой
        var fight = new GameObject("WendigoFight").AddComponent<WendigoFight>();
        fight.transform.SetParent(boss, false);
        fight.transform.position = spawn.position;
        fight.boss = wb;
        fight.heli = heli;
        fight.greeting = WendigoDialogue();
        fight.princess = Princess(boss, spawn.position);
        fight.roofRadius = RoofR - 2f;
        Texture2D soft = AssetDatabase.LoadAssetAtPath<Texture2D>(FxTex);
        fight.fireCore = GlowMat(BossMatDir + "FireCore.mat", new Color(1f, 0.78f, 0.35f));
        fight.fireTrail = FxMat(BossMatDir + "FireTrail.mat", soft, Color.white, true);
        fight.smoke = SmokeMaterial();
        fight.ice = IceMaterial();
        fight.warn = FxMat(BossMatDir + "WarnRing.mat", WarnTexture(), new Color(1f, 0.2f, 0.1f, 1f), true);
        fight.fireSkin = GlowMat(BossMatDir + "FireSkin.mat", new Color(1.6f, 1.25f, 1f), FxImport("fireball.png", TextureWrapMode.Repeat));
        fight.fireSheet = FlameMat(BossMatDir + "FireSheet.mat", FxImport("fire_sheet.png", TextureWrapMode.Clamp));
        fight.fireWall = FlameMat(BossMatDir + "FireWall.mat", FxImport("fire_wall.png", TextureWrapMode.Repeat));
        fight.ammoPickup = AssetDatabase.LoadAssetAtPath<GameObject>(G.PrefabsDir + "/" + RifleAmmoPickup + ".prefab");
        fight.cigPickup = AssetDatabase.LoadAssetAtPath<GameObject>(G.PrefabsDir + "/Pickup_Cigarettes.prefab");
        if (fight.ammoPickup == null || fight.cigPickup == null) Debug.LogError("[BeerAndDragon] Нет Pickup_RifleAmmo / Pickup_Cigarettes");
        fight.rocketModel = RocketPrefab();
        fight.iceHit = Sfx("ice_shatter");
        fight.timeStop = Sfx("time_stop");
        fight.swordHit = Sfx("sword_hit");
        fight.whoosh = Sfx("fireball_cast");
        fight.javelinModel = JavelinPrefab();
        fight.javelinLaunch = Sfx("javelin_launch");
        fight.lemonPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Level2Tool.YogaLemonTex);
        fight.lemonMaterial = AssetDatabase.LoadAssetAtPath<Material>(Lvl2BossMats + "Boss_Lemon.mat");
        fight.explosionMaterial = AssetDatabase.LoadAssetAtPath<Material>(Lvl2BossMats + "Boss_Explosion.mat");
        if (fight.lemonMaterial == null) Debug.LogWarning("[BeerAndDragon] Нет Boss_Lemon.mat -- лимон соберётся в игре (BossFx.Cutout)");
        if (fight.explosionMaterial == null) Debug.LogError("[BeerAndDragon] Нет Boss_Explosion.mat (собери арену Свинтуса)");
    }

    // Модель с анимациями (Wendigo.fbx, TetoPrincess.fbx): Legacy (компонент Animation), клипы по коротким именам
    // («Rig|Idle» -> «Idle»), loops -- по кругу
    static void LegacyImport(string path, params string[] loops)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;
        bool dirty = imp.animationType != ModelImporterAnimationType.Legacy || !imp.importAnimation || imp.clipAnimations.Length == 0;
        if (!dirty) return;
        imp.animationType = ModelImporterAnimationType.Legacy;
        imp.importAnimation = true;
        ModelImporterClipAnimation[] clips = imp.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.name = c.name.Substring(c.name.LastIndexOf('|') + 1);
            bool loop = System.Array.IndexOf(loops, c.name) >= 0;
            c.loopTime = loop;
            c.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();
    }

    // Принцесса Тето (до финала спрятана). Корень -- DialogueNpc (поворачивает к игроку: «вперёд» -- от камеры, поэтому модель
    // развёрнута на 180) и TetoPrincess; Body -- то, что DialogueNpc покачивает (ось качания -- у ног)
    static TetoPrincess Princess(Transform parent, Vector3 at)
    {
        LegacyImport(BossModelDir + "TetoPrincess.fbx", "Idle", "Scared", "Cheer");
        var root = new GameObject("PrincessTeto");
        root.transform.SetParent(parent, false);
        root.transform.position = at;
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        body.localPosition = Vector3.up * 0.5f;
        GameObject m = BossModel("TetoPrincess", body, PrincessHeight);
        m.transform.localPosition = Vector3.down * 0.5f;
        m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
        var npc = root.AddComponent<DialogueNpc>();
        npc.dialogue = TetoDialogue();
        npc.sprite = body;
        npc.requiredFlag = TowerRoof.BossDownFlag;
        npc.lockedPrompt = "";
        npc.voicePitch = 1.55f;
        npc.swayAngle = 3f;
        npc.lookAt = FaceBone(m.transform);

        var tp = root.AddComponent<TetoPrincess>();
        tp.model = m.transform;
        tp.appearSound = Sfx("time_stop");
        return tp;
    }

    // Найти потомка по имени (кости лежат глубоко)
    static Transform Deep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            Transform f = Deep(c, name);
            if (f != null) return f;
        }
        return null;
    }

    // Тето-груша в правой руке Вендиго: у кисти (дальше по пальцам), лицом к игроку; держится за кость кисти
    static Transform Pear(Transform wendigo, Transform hand)
    {
        if (hand == null) { Debug.LogWarning("[BeerAndDragon] Нет кости " + WendigoHandBone + " -- груша не в руке"); return null; }
        GameObject pear = BossModel("TetoPear", wendigo, PearSize);
        Vector3 along = hand.childCount > 0 ? (hand.GetChild(0).position - hand.position) : -wendigo.up;
        if (along.sqrMagnitude < 1e-4f) along = -wendigo.up;
        Bounds b = new Bounds(pear.transform.position, Vector3.zero);
        foreach (Renderer r in pear.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        Vector3 centerOff = b.center - pear.transform.position;
        Vector3 at = hand.position + along.normalized * (along.magnitude + PearSize * 0.25f) + wendigo.forward * PearSize * 0.3f;
        pear.transform.rotation = wendigo.rotation * Quaternion.Euler(0f, PearYaw, 0f);
        pear.transform.position = at - (pear.transform.rotation * Quaternion.Inverse(wendigo.rotation)) * centerOff;
        pear.transform.SetParent(hand, true);
        foreach (Renderer r in pear.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
        return pear.transform;
    }

    // Лёгкий диск «размытия» на лопастях: по центру втулки, в плоскости вращения, крутится вместе с ними
    static void Blur(Transform rotor, Transform heli, Material m, bool side)
    {
        Bounds b = new Bounds(rotor.position, Vector3.zero);
        foreach (Renderer r in rotor.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        Vector3 local = heli.InverseTransformVector(b.size);
        float size = side ? Mathf.Max(Mathf.Abs(local.y), Mathf.Abs(local.z)) : Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z));
        Transform d = Disc(heli, rotor.name + "Blur", heli.InverseTransformPoint(rotor.position), size, m, side);
        d.SetParent(rotor, true);
    }

    static Texture2D FxImport(string file, TextureWrapMode wrap)
    {
        string path = BossFxDir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogError("[BeerAndDragon] Нет " + path + " (tools/sprites/lvl3_boss_fx.py)"); return null; }
        if (!imp.alphaIsTransparency || imp.wrapMode != wrap)
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = wrap;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Пламя (кадры, стена огня): URP Unlit, прозрачный, сложение -- у него работает Tiling/Offset (_BaseMap_ST),
    // а у шейдеров частиц -- нет
    static Material FlameMat(string path, Texture2D tex)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    static AudioClip Sfx(string name)
    {
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>(TowerBossSounds + name + ".wav");
        if (c == null) Debug.LogWarning("[BeerAndDragon] Нет звука " + name + " (tools/audio/tower_boss_sfx.py)");
        return c;
    }

    // Модель из Boss/<name>.fbx: материалы -- по именам из Boss/Textures, размер -- по длине (Z) / росту (Y)
    static GameObject BossModel(string name, Transform parent, float size)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(BossModelDir + name + ".fbx");
        if (src == null) { Debug.LogError("[BeerAndDragon] Нет модели " + name + " (tools/blender/lvl3_boss_models.py)"); return new GameObject(name); }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        go.name = name + "Model";
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size;
        BossMaterials(go);
        return go;
    }

    static void BossMaterials(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
                if (ms[i] != null) ms[i] = BossMat(ms[i].name);
            r.sharedMaterials = ms;
        }
    }

    static Material BossMat(string name)
    {
        string tex = BossTexDir + name + ".png";
        var t = File.Exists(tex) ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null;
        if (name.StartsWith("TetoPrincess")) return AnimeMat(name, t);
        bool glass = name.Contains("Glass") || name.Contains("lens");
        Color tint = glass ? new Color(0.35f, 0.45f, 0.5f, 0.55f) : Color.white;
        Material m = SurfaceTextures.Lit(BossMatDir + name + ".mat", t, tint, glass ? 0.92f : name.StartsWith("Javelin") || name.StartsWith("Apache") ? 0.35f : 0.1f);
        m.SetFloat("_Metallic", name.StartsWith("Apache") ? 0.25f : 0f);
        if (glass)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Transform Point(Transform parent, string name, Vector3 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        return t;
    }

    // Диск-«размытие» винта: родитель крутится (несущий -- вокруг Y, хвостовой -- вокруг X), диск -- в плоскости вращения
    static Transform Disc(Transform parent, string name, Vector3 at, float size, Material m, bool side)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = at;
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name + "Blur";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(pivot, false);
        q.transform.localRotation = side ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(size, size, 1f);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return pivot;
    }

    static ParticleSystem HeliSmoke(Transform parent)
    {
        var go = new GameObject("DamageSmoke");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.06f, -0.08f) * HeliLength;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.11f, 0.1f, 0.85f), new Color(0.3f, 0.28f, 0.26f, 0.7f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.8f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = SmokeMaterial();
        pr.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    // Ракета вертолёта: ракета Джавелина, носом к +Z, длина WendigoFight.RocketLength (3 м -- по ней бегут)
    static GameObject RocketPrefab()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(BossModelDir + "Javelin.fbx");
        if (src == null) return null;
        var root = new GameObject("HeliRocket");
        var inst = (GameObject)Object.Instantiate(src);
        Transform missile = inst.transform.Find("Missile");
        if (missile == null) { Object.DestroyImmediate(inst); Object.DestroyImmediate(root); return null; }
        missile.SetParent(root.transform, false);
        Object.DestroyImmediate(inst);
        var r = missile.GetComponent<Renderer>();
        // ракета в модели чуть наклонена (~12°): ось -- от центра хвоста к центру носа; повернуть её вдоль +Z
        // и поставить на ось, иначе ракета летит боком, а огонь из сопла торчит мимо
        Mesh mesh = missile.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] v = System.Array.ConvertAll(mesh.vertices, p => missile.TransformPoint(p));
        float zMin = float.MaxValue, zMax = float.MinValue;
        foreach (Vector3 p in v) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); }
        Vector3 tail = EndCentre(v, zMin, zMax, true), nose = EndCentre(v, zMin, zMax, false);
        Quaternion fix = Quaternion.FromToRotation(nose - tail, Vector3.forward);
        missile.rotation = fix * missile.rotation;
        missile.position = fix * missile.position;
        tail = fix * tail;
        nose = fix * nose;
        const float len = WendigoFight.RocketLength;
        float k = len / Mathf.Max(0.01f, (nose - tail).magnitude);
        missile.localScale *= k;
        missile.position = missile.position * k - ((tail + nose) * 0.5f) * k;     // середина оси -- в начале координат
        var nozzle = new GameObject("Nozzle").transform;                          // сопло: отсюда огонь
        nozzle.SetParent(root.transform, false);
        nozzle.localPosition = new Vector3(0f, 0f, -len * 0.5f);
        r.shadowCastingMode = ShadowCastingMode.Off;
        BossMaterials(root);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, HeliRocketPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Центр торца ракеты (вершины в крайних 4% длины): tail -- задний (меньший z)
    static Vector3 EndCentre(Vector3[] v, float zMin, float zMax, bool tail)
    {
        float edge = (zMax - zMin) * 0.04f;
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (Vector3 p in v)
            if (tail ? p.z < zMin + edge : p.z > zMax - edge) { sum += p; n++; }
        return n > 0 ? sum / n : new Vector3(0f, 0f, tail ? zMin : zMax);
    }

    // Джавелин в руки: труба вдоль +Z; ракета (Missile) -- внутри трубы, при пуске прячется
    static GameObject JavelinPrefab()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(BossModelDir + "Javelin.fbx");
        if (src == null) return null;
        var root = new GameObject("Javelin");
        var inst = (GameObject)Object.Instantiate(src);
        inst.name = "Model";
        inst.transform.SetParent(root.transform, false);
        inst.transform.localScale = Vector3.one * 0.95f;
        Transform missile = inst.transform.Find("Missile");
        if (missile != null)
        {
            missile.name = "Missile";
            missile.SetParent(root.transform, true);
            missile.gameObject.SetActive(false);                    // в модели она лежит рядом с трубой -- в руках не видна
        }
        BossMaterials(root);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, JavelinPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Аниме-модель (Тето): без света, как в исходнике (KHR_materials_unlit), с двух сторон; чуть темнее -- на крыше сумрак
    static Material AnimeMat(string name, Texture2D t)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        string path = BossMatDir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", t);
        m.SetColor("_BaseColor", new Color(0.9f, 0.88f, 0.9f));
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Opaque");
        m.renderQueue = (int)RenderQueue.Geometry;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Тето: одна реплика, после неё -- катсцена финала (TetoPrincess.Ending). Старую заглушку из трёх реплик -- заменить
    const string TetoLine = "Ты меня спас!";
    static Dialogue TetoDialogue()
    {
        System.Action<Dialogue> fill = d =>
        {
            d.speaker = "Тето";
            d.lines.Add(NpcSetupTool.Line("start", TetoLine, ""));
            d.lines[0].setFlag = TetoPrincess.SavedFlag;
        };
        Dialogue dlg = NpcSetupTool.EnsureDialogue(TetoDialoguePath, fill);
        if (dlg.lines.Count != 1 || dlg.lines[0].text != TetoLine || dlg.lines[0].setFlag != TetoPrincess.SavedFlag)
        {
            dlg.lines.Clear();
            fill(dlg);
            EditorUtility.SetDirty(dlg);
            AssetDatabase.SaveAssets();
        }
        return dlg;
    }

    // Лицо Тето: кость скелета ближе всех к центру глаз (TetoPrincess_Eyes) -- камера в разговоре смотрит на неё
    static Transform FaceBone(Transform model)
    {
        Renderer eyes = null;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) if (r.name.EndsWith("_Eyes")) eyes = r;
        var smr = eyes as SkinnedMeshRenderer;
        if (smr == null || smr.bones.Length == 0)
        {
            Debug.LogWarning("[BeerAndDragon] У Тето нет TetoPrincess_Eyes -- камера в разговоре смотрит на верх модели");
            return null;
        }
        // габариты скинов у этой модели врут (верх -- на сотни метров), поэтому -- по самим вершинам глаз в позе
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        Vector3 c = Vector3.zero;
        foreach (Vector3 v in baked.vertices) c += v;
        c = smr.transform.TransformPoint(c / Mathf.Max(1, baked.vertexCount));
        Object.DestroyImmediate(baked);
        var face = new GameObject("FaceLook").transform;                         // точка между глаз -- на кости головы
        Transform best = null;
        foreach (Transform b in smr.bones)
            if (b != null && (best == null || (b.position - c).sqrMagnitude < (best.position - c).sqrMagnitude)) best = b;
        face.SetParent(best != null ? best : model, false);
        face.position = c;
        return face;
    }

    // Диалог встречи с Вендиго. Старая версия начиналась с «(заглушка) » -- надпись убрать (остальное -- как было, правки в инспекторе не трогаем)
    static Dialogue WendigoDialogue()
    {
        Dialogue dlg = NpcSetupTool.EnsureDialogue(WendigoDialoguePath, WendigoFill);
        bool changed = false;
        foreach (Dialogue.Line l in dlg.lines)
            if (l.text != null && l.text.StartsWith("(заглушка)")) { l.text = l.text.Substring("(заглушка)".Length).TrimStart(); changed = true; }
        if (changed) { EditorUtility.SetDirty(dlg); AssetDatabase.SaveAssets(); }
        return dlg;
    }

    static void WendigoFill(Dialogue d)
    {
        d.speaker = "Вендиго";
        d.lines.Add(NpcSetupTool.Line("start", "Ты всё-таки дошёл, рыцарь... Принцесса Тето -- моя. Крыша станет твоей могилой!", "answer"));
        d.lines.Add(NpcSetupTool.Line("answer", "Отдай Тето, чудище!", "end"));
        d.lines[1].speaker = "Ты";
        d.lines.Add(NpcSetupTool.Line("end", "ХА-ХА-ХА! Попробуй отними!", ""));
    }

    // ---------------------------------------------------------------- материалы и картинки эффектов

    static Material FxMat(string path, Texture2D tex, Color c, bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Ярко светящееся (без света и тумана): сердцевина огня
    static Material GlowMat(string path, Color c, Texture2D tex = null)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 0f);
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Opaque");
        m.renderQueue = (int)RenderQueue.Geometry;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material IceMaterial()
    {
        Material m = SurfaceTextures.Lit(BossMatDir + "Ice.mat", null, new Color(0.7f, 0.9f, 1f), 0.95f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.25f, 0.55f, 0.9f) * 1.5f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D RotorTexture() => FxTexture(TowerDir + "rotor_blur.png", 256, (u, v) =>
    {
        float d = Mathf.Sqrt(u * u + v * v);
        if (d > 1f) return Color.clear;
        float ang = Mathf.Atan2(v, u);
        float blades = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2f)), 6f);               // 4 лопасти -- смазанные полосы
        float a = (0.18f + blades * 0.45f) * Mathf.SmoothStep(0f, 1f, (1f - d) / 0.08f) * (d < 0.08f ? 2f : 1f);
        return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
    });

    static Texture2D WarnTexture() => FxTexture(TowerDir + "warn_ring.png", 128, (u, v) =>
    {
        float d = Mathf.Sqrt(u * u + v * v);
        float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.09f);
        float fill = d < 0.88f ? 0.25f : 0f;
        return new Color(1f, 1f, 1f, Mathf.Max(ring, fill));
    });

    // Картинка эффекта (u, v от -1 до 1): нарисовать один раз и сохранить PNG
    static Texture2D FxTexture(string path, int size, System.Func<float, float, Color> f)
    {
        if (!File.Exists(path))
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, f((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
