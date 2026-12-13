using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using G = GeneratedAssets;

// Сцена «Мост» (Lvl3_Bridge) -- в неё попадаешь из конца лабиринта замка (CastleRun.nextScene).
//  - очень высокий и длинный каменный мост над пропастью (настил на y = 0, дно -- в дымке на 140 м ниже), опоры,
//    парапеты по краям (не упасть), фонари; на том конце -- большая башня с воротами (вход -- на крышу, Lvl3_Tower);
//  - у начала моста на столике -- красный телефон (BridgePhone), по нему звонит Астольфо (диалог Npc_Lvl3_BridgeCall);
//  - армия скелетов (SkeletonArmy) выбегает из ворот башни, когда игрок дошёл до середины пути (BridgeRun);
//  - далеко в стороне (за дымкой) -- поле батареи ларперов для мини-игры (LarpArtillery): по схеме игрока --
//    пушка сверху по центру, ящик со снарядами слева снизу; по бокам -- ещё четыре пушки с расчётами (LarpGun).
// Картинки -- tools/sprites/lvl3_bridge_tex.py, звуки -- tools/audio/bridge_sfx.py, песня -- Resources/Music.
public static partial class Level3Tool
{
    public const string BridgeScenePath = "Assets/Game/Scenes/Lvl3_Bridge.unity";
    public const string BridgeCallPath = "Assets/Game/Assets/Dialogues/Npc_Lvl3_BridgeCall.asset";
    const string BridgeDir = Dir + "Bridge/";
    const string BridgeSounds = "Assets/Game/Assets/Sounds/Bridge/";
    const string BridgeSong = "Assets/Game/Resources/Music/bosanska_artiljerija.mp3";
    const string BridgeProfilePath = "Assets/Game/Settings/Lvl3BridgeProfile.asset";

    const float BridgeLen = 200f, BridgeHalf = 3.5f;
    static readonly Vector3 BridgeSpawn = new Vector3(-26f, 0f, 0f);         // только что вышел из ворот замка
    static readonly Vector3 CastleGate = new Vector3(-34f, 0f, 0f);         // ворота замка (фасад -- лицом к мосту, +X)
    static readonly Vector3 TowerAt = new Vector3(236f, 0f, 0f);
    static readonly Vector3 TowerGate = new Vector3(214f, 0f, 0f);
    static readonly Vector3 PhoneAt = new Vector3(205f, 0f, 4.2f);          // на том конце моста, у башни
    static readonly Vector3 Field = new Vector3(100f, 0f, -900f);   // батарея -- далеко к югу от моста: стволы (+Z) смотрят ровно на мост

    [MenuItem("Tools/BeerAndDragon/Level 3 Bridge")]
    public static void BridgeMenu()
    {
        if (File.Exists(BridgeScenePath) &&
            !EditorUtility.DisplayDialog("Мост", "Пересобрать сцену " + BridgeScenePath + " заново?", "Пересобрать", "Нет")) return;
        CreateBridge();
    }

    public static void CreateBridge()
    {
        Scene was = SceneManager.GetActiveScene();
        bool additive = !string.IsNullOrEmpty(was.path) || was.isDirty || was.rootCount > 0;
        if (additive && was.path == BridgeScenePath) additive = false;
        Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(s);
        G.EnsureFolder(Dir.TrimEnd('/'));
        G.EnsureFolder(MatDir.TrimEnd('/'));
        packCache.Clear();
        var root = new GameObject("Lvl3_Bridge").transform;
        BridgeLight(root);
        BuildBridgeRun(root);
        PlayerToSceneTool.AddPlayer();
        PlaceBridgePlayer();
        EditorSceneManager.SaveScene(s, BridgeScenePath);
        if (additive)
        {
            if (was.IsValid()) SceneManager.SetActiveScene(was);
            EditorSceneManager.CloseScene(s, true);
        }
        LevelExitTool.AddToBuildSettings(BridgeScenePath);
        Debug.Log("[BeerAndDragon] Мост: " + BridgeScenePath);
    }

    static void PlaceBridgePlayer()
    {
        var knight = Object.FindFirstObjectByType<KnightMovement>();
        if (knight == null) return;
        Transform root = knight.transform;
        while (root.parent != null) root = root.parent;
        float lift = Mathf.Max(root.position.y, 1.1f);
        root.position = new Vector3(BridgeSpawn.x, lift, BridgeSpawn.z);
        root.rotation = Quaternion.Euler(0f, 90f, 0f);
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data != null && cam.targetTexture == null && cam.name == "PlayerCam") data.renderPostProcessing = true;
        }
        var hold = GameObject.Find("CameraHold");
        if (hold != null) hold.transform.position = new Vector3(BridgeSpawn.x, hold.transform.position.y, BridgeSpawn.z);
    }

    static readonly Color FogTint = new Color(0.64f, 0.64f, 0.67f);           // светлый серый туман, как на присланных картинках

    // Пасмурный вечер, густой светлый туман: замок, башня и опоры уходят вниз и растворяются -- пропасть без дна
    static void BridgeLight(Transform root)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(28f, 60f, 0f);
        sun.color = new Color(1f, 0.82f, 0.66f);
        sun.intensity = 1.05f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.44f, 0.44f, 0.5f);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        RenderSettings.fog = false;
        var vol = new GameObject("Bridge Volume").AddComponent<Volume>();
        vol.transform.SetParent(root, false);
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = BridgeProfile();
    }

    static VolumeProfile BridgeProfile() => FogProfile(BridgeProfilePath, FogTint, 0.86f, 28f, 250f, 0.86f);   // небо -- почти сплошь туман

    // Профиль с дымкой (RetroColorVolume) и цветокоррекцией третьего уровня (LUT)
    static VolumeProfile FogProfile(string path, Color tint, float max, float start, float end, float sky)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
        }
        if (!p.TryGet(out RetroColorVolume fog))
        {
            fog = p.Add<RetroColorVolume>(false);
            fog.name = nameof(RetroColorVolume);
            fog.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(fog, p);
        }
        fog.fogMax.Override(max);
        fog.fogColor.Override(tint);
        fog.fogStart.Override(start);
        fog.fogEnd.Override(end);
        fog.skyFog.Override(sky);                                           // лес на скайбоксе не просвечивает
        EditorUtility.SetDirty(fog);
        Texture2D lut = LutTexture();
        if (lut != null)
        {
            if (!p.TryGet(out UnityEngine.Rendering.Universal.ColorLookup look))
            {
                look = p.Add<UnityEngine.Rendering.Universal.ColorLookup>(false);
                look.name = "ColorLookup";
                look.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(look, p);
            }
            look.texture.Override(lut);
            look.contribution.Override(0.35f);
            EditorUtility.SetDirty(look);
        }
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    static void BuildBridgeRun(Transform root)
    {
        Material stone = MatT("BridgeStone", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Castle/castle_stone.png"), new Color(0.82f, 0.8f, 0.78f));
        Material moss = MatT("BridgeStoneMoss", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Castle/castle_stone_moss.png"), new Color(0.8f, 0.8f, 0.78f));
        Material rock = Mat("BridgeRock", "stone_dark", new Color(0.62f, 0.6f, 0.6f));
        Material dirt = Mat("BridgeDirt", "dirt_dark", new Color(0.7f, 0.66f, 0.6f));
        Material wood = Mat("Wood", "wood_planks", new Color(0.72f, 0.6f, 0.48f));
        Material iron = Mat("CastleIron", null, new Color(0.16f, 0.15f, 0.14f), 0.4f, 0.7f);
        Material abyss = G.Material("M_Lvl3_Abyss", G.Unlit, FogTint, null);              // облака внизу -- цвета дымки

        var world = Group(root, "Bridge");
        // ---- скал нет: замок и башня стоят в тумане и уходят вниз, в облака; внизу -- «море облаков» цвета дымки
        Block(world, "CloudFloor", new Vector3(BridgeLen * 0.5f, -150f, 0f), new Vector3(8000f, 1f, 8000f), abyss, false);   // край -- у самого горизонта

        // ---- мост: настил, карниз, парапет с покрытием; полукруглые арки из клинчатых камней на опорах до самого низа
        var deck = Group(world, "Deck");
        var piers = Group(world, "Piers");
        BuildBridgeSpan(deck, piers, stone, moss, iron);
        foreach (float x in new[] { -2f, BridgeLen + 2f })                         // устои у балконов -- на них опираются крайние арки
            Block(piers, "Abutment", new Vector3(x, (AbyssBottom - 1.2f) * 0.5f, 0f), new Vector3(4f, -AbyssBottom - 1.2f, 10f), stone);

        // ---- башня на том конце и ворота; под башнями -- такие же «бочонки» до самого низа
        var tower = Group(world, "TowerEnd");
        TowerDown(tower, TowerAt, 17f, 2);                                         // главная -- толстая, ~70 м
        TowerDown(tower, TowerAt + new Vector3(6f, 0f, 22f), 9f, 3);               // по бокам -- потоньше и пониже
        TowerDown(tower, TowerAt + new Vector3(6f, 0f, -22f), 9f, 3);
        float towerR = TowerRadius(tower);
        // балкон у башни: от моста до стены башни (заходит под неё -- без щелей по краям)
        Balcony(tower, "TowerBalcony", BridgeLen, TowerAt.x - towerR + 6f, 12f, false, stone, moss);
        GameObject gate = Pack("Castle/Gate_2x4");
        if (gate != null) Piece(gate, tower, TowerGate + new Vector3(2f, 0f, 0f), 3.4f, true).name = "TowerGate";
        Block(tower, "GateDark", TowerGate + new Vector3(3.5f, 3f, 0f), new Vector3(0.4f, 6f, 5.5f), G.Material("M_Lvl3_Dark", G.Unlit, new Color(0.03f, 0.02f, 0.02f), null), false);
        Block(tower, "GateStop", TowerGate + new Vector3(4.2f, 3f, 0f), new Vector3(0.6f, 6f, 8f), null, true, false);
        PointLight(tower, "GateTorchL", TowerGate + new Vector3(-0.5f, 4f, 4.2f), new Color(1f, 0.55f, 0.25f), 3f, 12f);
        PointLight(tower, "GateTorchR", TowerGate + new Vector3(-0.5f, 4f, -4.2f), new Color(1f, 0.55f, 0.25f), 3f, 12f);

        // ---- начало моста: столбы у въезда; позади -- фасад замка с воротами, откуда вышел игрок (и выбежит армия)
        var start = Group(world, "BridgeStart");
        BuildCastleExit(world, stone, moss, dirt);
        BridgePhone phone = BuildPhone(tower, wood);
        foreach (float x in new[] { 0f, BridgeLen })                               // столбы-пилоны у въезда на мост с обеих сторон
            foreach (float side in new[] { -1f, 1f })
            {
                Block(start, "Post", new Vector3(x, 2.2f, side * (BridgeHalf + 0.45f)), new Vector3(1.1f, 4.4f, 1.1f), stone);
                Block(start, "PostCap", new Vector3(x, 4.55f, side * (BridgeHalf + 0.45f)), new Vector3(1.4f, 0.3f, 1.4f), stone, false);
            }
        Prop(Pack("Kenney/barrels"), start, new Vector3(-8f, 0f, -6f), 1.2f, 30f);
        Prop(Pack("Kenney/detail-crate"), start, new Vector3(-9.5f, 0f, -4.5f), 0.9f, 10f);
        Greenery(deck, piers, world.Find("CastleExit"), tower, TowerAt, towerR);
        Fog(world);
        SurfaceTextures.BoxUvAll(world, 2f, stone, moss, rock, dirt, wood);

        // ---- сценарий моста
        var run = new GameObject("BridgeRun").AddComponent<BridgeRun>();
        run.transform.SetParent(root, false);
        run.start = BridgeSpawn + Vector3.up * 1.1f;
        run.startYaw = 90f;
        run.revealTrigger = new Bounds(new Vector3(BridgeLen * 0.5f, 1.5f, 0f), new Vector3(6f, 6f, 12f));
        run.chaseStart = new Vector3(BridgeLen * 0.5f - 4f, 1.1f, 0f);
        run.castleGate = CastleGate;
        run.revealCam = CastleGate + new Vector3(20f, 4.2f, 9f);
        run.afterCall = PhoneAt + new Vector3(2.5f, 1.1f, -2.6f);
        run.afterCallYaw = 270f;                                                  // лицом к мосту -- смотреть, как рухнет
        run.towerDoor = new Bounds(TowerGate + new Vector3(1.5f, 1.5f, 0f), new Vector3(4f, 5f, 7f));
        var wallGo = new GameObject("EdgeWall");                                  // после взрыва -- не шагнуть в пропасть
        wallGo.transform.SetParent(run.transform, false);
        wallGo.transform.position = new Vector3(BridgeLen - 0.8f, 2.5f, 0f);
        var wall = wallGo.AddComponent<BoxCollider>();
        wall.size = new Vector3(1f, 5f, BridgeHalf * 2f + 2f);
        wall.enabled = false;
        run.wall = wall;
        run.phone = phone;
        run.call = NpcSetupTool.EnsureDialogue(BridgeCallPath, FillBridgeCall);
        run.horn = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "war_horn.wav");
        run.explosion = BridgeTexture("explosion_atlas.png", true);
        run.akPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AkPrefabPath) ?? AkPrefab();
        run.akItem = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AkItemPath) ?? AkItem();
        run.bossScene = TowerRoof.SceneName;                                      // ворота башни -- на крышу, к боссу

        var army = new GameObject("SkeletonArmy").AddComponent<SkeletonArmy>();
        army.transform.SetParent(root, false);
        army.prefabs = new[]
        {
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/SkeletonCreep.prefab"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/SkeletonShield.prefab"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/SkeletonCreep.prefab"),
        };
        army.gate = CastleGate + new Vector3(1.5f, 0f, 0f);
        army.facing = 1f;                                                        // бегут и стоят лицом к башне
        army.frontX = 150f;
        army.rearSpawn = 8f;                                                     // подкрепление -- из-за спин строя
        army.deckY = 0f;
        army.halfWidth = BridgeHalf - 0.6f;
        run.army = army;

        // гора скелетов у ворот замка и орда-спрайты за настоящей армией в погоне
        run.heap = Crowd(root, "GateHeap", CastleGate + new Vector3(1.5f, 0f, -10f), CastleGate + new Vector3(19f, 0f, 10f), 240);
        if (run.heap != null) run.heap.heap = 7f;
        run.horde = Crowd(root, "Horde", new Vector3(-run.hordeLength, 0f, -army.halfWidth), new Vector3(-1f, 0f, army.halfWidth), 130);

        // обрушение: всё, что в настиле (арки, парапеты, фонари, плющ); опоры (Piers) остаются стоять
        run.collapse = run.gameObject.AddComponent<BridgeCollapse>();
        var parts = new List<Transform>();
        foreach (Transform t in deck) parts.Add(t);
        run.collapse.pieces = parts.ToArray();

        run.battery = BuildLarpField(root, army);
    }

    // Красный телефон -- спрайт с присланного фото (phone_sprite.png, tools/sprites/lvl3_bridge_tex.py) на столике у
    // башни; рядом красный огонёк -- видно с моста
    static BridgePhone BuildPhone(Transform parent, Material wood)
    {
        var table = Group(parent, "PhoneTable");
        table.localPosition = PhoneAt;
        Block(table, "Top", new Vector3(0f, 0.9f, 0f), new Vector3(1.1f, 0.08f, 0.8f), wood);
        foreach (var l in new[] { new Vector2(-0.45f, -0.32f), new Vector2(0.45f, -0.32f), new Vector2(-0.45f, 0.32f), new Vector2(0.45f, 0.32f) })
            Block(table, "Leg", new Vector3(l.x, 0.43f, l.y), new Vector3(0.08f, 0.86f, 0.08f), wood, false);
        var phoneGo = new GameObject("RedPhone");
        phoneGo.transform.SetParent(table, false);
        phoneGo.transform.localPosition = new Vector3(0f, 0.94f, 0f);
        var phone = phoneGo.AddComponent<BridgePhone>();
        Texture2D tex = BridgeTexture("phone_sprite.png", false);
        if (tex != null)
        {
            float h = 0.5f, w = h * tex.width / tex.height;
            var quad = new Mesh { name = "PhoneQuad" };                          // точка опоры -- снизу
            quad.vertices = new[] { new Vector3(-w * 0.5f, 0f, 0f), new Vector3(w * 0.5f, 0f, 0f), new Vector3(-w * 0.5f, h, 0f), new Vector3(w * 0.5f, h, 0f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.RecalculateNormals();
            quad.RecalculateBounds();
            string meshPath = BridgeDir + "phone_quad.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(quad, meshPath);
            var sprite = new GameObject("PhoneSprite");
            sprite.transform.SetParent(phoneGo.transform, false);
            sprite.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = sprite.AddComponent<MeshRenderer>();
            r.sharedMaterial = G.CutoutMaterial("M_Lvl3_PhoneSprite", tex, Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            phone.sprite = sprite.transform;
        }
        PointLight(table, "PhoneGlow", new Vector3(0f, 1.6f, 0f), new Color(1f, 0.25f, 0.2f), 2.5f, 6f);
        var col = phoneGo.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.2f, 0f);
        col.size = new Vector3(0.6f, 0.4f, 0.4f);
        phone.reach = 2.6f;
        phone.ring = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "phone_ring.wav");
        phone.pickup = AssetDatabase.LoadAssetAtPath<AudioClip>(BridgeSounds + "phone_pickup.wav");
        return phone;
    }

    // Фасад замка позади начала моста: стена с зубцами, две башни, ворота (тёмный проход, внутрь не пройти)
    static void BuildCastleExit(Transform world, Material stone, Material moss, Material dirt)
    {
        var c = Group(world, "CastleExit");
        float x = CastleGate.x, depth = 5f, H = 18f, open = 3.6f, openH = 7.5f;
        Material dark = G.Material("M_Lvl3_Dark", G.Unlit, new Color(0.03f, 0.02f, 0.02f), null);
        Material banner = Mat("Banner", "fabric", new Color(0.6f, 0.12f, 0.1f));
        foreach (float side in new[] { -1f, 1f })
        {
            float z0 = open, z1 = 46f;
            Block(c, "CastleWall", new Vector3(x - depth * 0.5f, H * 0.5f, side * (z0 + z1) * 0.5f), new Vector3(depth, H, z1 - z0), side > 0f ? stone : moss);
            Block(c, "GateJamb", new Vector3(x + 0.2f, openH * 0.5f, side * (open + 0.5f)), new Vector3(1.2f, openH, 1f), stone);
            Block(c, "Banner", new Vector3(x + 0.06f, 11f, side * 15f), new Vector3(0.08f, 7f, 3f), banner, false);
        }
        Block(c, "GateLintel", new Vector3(x + 0.2f, openH + 0.6f, 0f), new Vector3(1.4f, 1.2f, open * 2f + 2f), stone);
        Block(c, "OverGate", new Vector3(x - depth * 0.5f, (H + openH) * 0.5f, 0f), new Vector3(depth, H - openH, open * 2f), stone);
        Block(c, "GatePassage", new Vector3(x - depth * 0.5f, -0.2f, 0f), new Vector3(depth, 0.4f, open * 2f), dirt);
        Block(c, "GateDark", new Vector3(x - depth + 0.3f, openH * 0.5f, 0f), new Vector3(0.3f, openH, open * 2f), dark, false);
        Block(c, "GateStop", new Vector3(x - 1.2f, 3f, 0f), new Vector3(0.6f, 6f, open * 2f + 1f), null, true, false);
        for (float z = -45f; z <= 45f; z += 3f)                                    // зубцы
            if (Mathf.Abs(z) > 1f) Block(c, "Merlon", new Vector3(x - 0.7f, H + 1f, z), new Vector3(1.4f, 2f, 1.6f), stone, false);
        TowerDown(c, new Vector3(x - 1.5f, 0f, open + 6.5f), 5.5f, 3);
        TowerDown(c, new Vector3(x - 1.5f, 0f, -open - 6.5f), 5.5f, 3);
        TowerDown(c, new Vector3(x - 3f, 0f, 40f), 4.5f, 3);
        TowerDown(c, new Vector3(x - 3f, 0f, -40f), 4.5f, 3);
        // стена не стоит на земле -- уходит в пропасть, с контрфорсами и поясами
        Block(c, "Foundation", new Vector3(x - 4f, AbyssBottom * 0.5f, 0f), new Vector3(8f, -AbyssBottom, 92f), stone, false);
        for (float z = -42f; z <= 42f; z += 12f)
            Block(c, "Buttress", new Vector3(x + 0.9f, (AbyssBottom - 2f) * 0.5f, z + 6f), new Vector3(1.8f, -AbyssBottom - 2f, 2.6f), moss, false);
        for (float y = -16f; y > -120f; y -= 18f)
            Block(c, "FoundationBand", new Vector3(x + 0.3f, y, 0f), new Vector3(0.8f, 0.9f, 92.4f), stone, false);
        // за фасадом -- донжон и башни-шпили, тоже без низа; в тумане -- силуэт, как на картинке
        var keep = Group(c, "Keep");
        Block(keep, "KeepBody", new Vector3(x - 24f, (AbyssBottom + 30f) * 0.5f, 0f), new Vector3(26f, 30f - AbyssBottom, 44f), stone, false);
        Block(keep, "KeepWing", new Vector3(x - 14f, (AbyssBottom + 22f) * 0.5f, 0f), new Vector3(16f, 22f - AbyssBottom, 80f), moss, false);
        Tower(keep, new Vector3(x - 22f, 30f, 14f), 6f, 3);
        Tower(keep, new Vector3(x - 26f, 30f, -12f), 7.5f, 3);
        TowerDown(keep, new Vector3(x - 40f, 0f, 30f), 6f, 6);
        TowerDown(keep, new Vector3(x - 44f, 0f, -34f), 5f, 7);
        TowerDown(keep, new Vector3(x - 52f, 0f, 2f), 8f, 5);
        // балкон перед воротами: тут начинаем, сюда же высыпает армия
        Balcony(c, "GateBalcony", x, 0f, 13f, true, stone, moss);
        foreach (float side in new[] { -1f, 1f })
        {
            var l = PointLight(c, "GateTorch", new Vector3(x + 0.9f, 4.6f, side * (open + 1.4f)), new Color(1f, 0.58f, 0.25f), 3f, 12f);
            l.gameObject.AddComponent<CampfireFlicker>().baseIntensity = 3f;
            Flames(l.transform, 0.12f, 0.35f, 14f);
        }
        SurfaceTextures.BoxUvAll(c, 2f, stone, moss, dirt, banner);
    }

    static Texture2D BridgeTexture(string file, bool point)
    {
        string path = BridgeDir + file;
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp == null)
        {
            Debug.LogWarning("[Lvl3] Нет картинки " + path + " (python -I tools/sprites/lvl3_bridge_tex.py)");
            return null;
        }
        FilterMode filter = point ? FilterMode.Point : FilterMode.Bilinear;
        if (!imp.alphaIsTransparency || imp.mipmapEnabled || imp.npotScale != TextureImporterNPOTScale.None || imp.filterMode != filter ||
            imp.textureCompression != TextureImporterCompression.Uncompressed || imp.wrapMode != TextureWrapMode.Clamp)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.filterMode = filter;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void FillBridgeCall(Dialogue d)
    {
        d.speaker = "Астольфо";
        d.lines = new List<Dialogue.Line>
        {
            NpcSetupTool.Line("1", "Алло?! Господин рыцарь, это Астольфо! Мы видим вас с холма ~~~\n\nЗа вами из замка гонится целая армия скелетов!", null,
                ("Я заметил...", "2"), ("Астольфо?! Откуда здесь телефон?", "3")),
            NpcSetupTool.Line("2", "Не геройствуйте, господин! Они встали -- ждут остальных. У нас есть минута.", "4"),
            NpcSetupTool.Line("3", "Ларперы протянули провод ещё вчера ^-^ Но сейчас не до этого!", "4"),
            NpcSetupTool.Line("4", "Помните, я говорила про артиллерию? Сейчас будем стрелять по мосту!", null,
                ("А мост выдержит?", "5"), ("А по мне не попадёте?", "6")),
            NpcSetupTool.Line("5", "Мост... Мост придётся взорвать вместе с ними. Вы же уже на том конце? ^-^", "7"),
            NpcSetupTool.Line("6", "Если считать наводку правильно -- не попадём!", "7"),
            NpcSetupTool.Line("7", "Только у нас не хватает людей у пушки... Наденьте каску -- побудете ларпером!\n\nНосите снаряды и считайте наводку: каждое попадание -- очко, промах -- минус очко. Наберите 5!", null,
                ("Есть, командир!", null)),
        };
    }
}
