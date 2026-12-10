using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using G = GeneratedAssets;

// Tools > BeerAndDragon > Make Grass Ground
//   Земля с травой для открытой сцены (делалось для Lvl1): Terrain 200 x 200 м с центром в (0, 0, 0).
//   - рельеф: ровная площадка в центре (уровень земли y = 0, радиус flatRadius), дальше холмы, по краям вал --
//     уровень замкнут; дальше лепи кистями Terrain (Raise / Smooth / Paint Texture);
//   - слои (ApplyLook): короткая лесная трава, дикая трава и клевер вперемешку, лесная земля пятнами и на крутых
//     склонах -- реалистичные 128 px текстуры Stark Crafts (PSX_Forest_Level); нет пака -- свои запасные;
//   - пучки травы (detail, качаются на ветру): фото-пучки из Vegetation (Grass_P_01 зелёные, Grass_P сухие, реже),
//     гуще местами, нет на земле и склонах;
//   - объект на слое Ground -- по нему рыцарь ходит и прыгает (KnightMovement.whatIsGround);
//   - всё PS1-вида: текстуры без сглаживания. Ассеты -- Assets/Game/Assets/world/Terrain;
//   - в кисть Paint Trees сразу добавляются деревья и кусты tree_pack (TreeBrushTool).
// Повторный запуск пересоздаёт объект "Ground" и его ассеты (свои правки кистью будут потеряны).
// Tools > BeerAndDragon > Refresh Grass Look -- только внешний вид (слои, пучки, слой Ground) у Terrain в открытой сцене:
//   рельеф и посаженные деревья остаются, покраска текстурами и пучки пересчитываются.
public static class GroundSetupTool
{
    const string Dir = "Assets/Game/Assets/world/Terrain";
    const string SourceGrass = "Assets/REEBOO/RetroPsxFxLite/Demo/Textures/T_Grass.png";
    const float Size = 200f;          // м по X и Z
    const float Height = 40f;         // м -- предел высоты Terrain
    const float Base = 8f;            // м -- уровень площадки от низа Terrain (ниже -- можно копать ямы)
    const float FlatRadius = 35f;     // м -- ровно
    const int HeightRes = 257;
    const int SplatRes = 256;
    const int DetailRes = 512;
    const string ForestTex = "Assets/Game/Assets/PSX_Forest_Level_byStarkCrafts/PSX_Forest_Level_byStarkCrafts/PSX_ForestGround_Tex/";
    const string VegetationTex = "Assets/Game/Assets/Vegetation/Vegetation/Textures/";

    [MenuItem("Tools/BeerAndDragon/Make Grass Ground")]
    public static void Make()
    {
        G.EnsureFolder("Assets/Game/Assets/world");
        G.EnsureFolder(Dir);

        string dataPath = Dir + "/Ground_" + ActiveSceneName() + ".asset";
        AssetDatabase.DeleteAsset(dataPath);
        TerrainData data = new TerrainData
        {
            heightmapResolution = HeightRes,
            alphamapResolution = SplatRes,
            baseMapResolution = 256,
        };
        data.size = new Vector3(Size, Height, Size);
        AssetDatabase.CreateAsset(data, dataPath);
        data.SetHeights(0, 0, Heights());
        ApplyLook(data);
        EditorUtility.SetDirty(data);
        TreeBrushTool.Apply(data);   // деревья tree_pack -- сразу в кисть Paint Trees
        AssetDatabase.SaveAssets();

        GameObject old = GameObject.Find("Ground");
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject go = Terrain.CreateTerrainGameObject(data);
        go.name = "Ground";
        Undo.RegisterCreatedObjectUndo(go, "Make Grass Ground");
        go.transform.position = new Vector3(-Size * 0.5f, -Base, -Size * 0.5f);
        Terrain terrain = go.GetComponent<Terrain>();
        terrain.detailObjectDistance = 70f;
        terrain.detailObjectDensity = 1f;
        terrain.heightmapPixelError = 4f;
        terrain.drawInstanced = true;
        SetGroundLayer(go);

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[Ground] Земля с травой: Terrain {Size}x{Size} м, площадка y = 0 в радиусе {FlatRadius} м, ассеты в {Dir}. Сохрани сцену (Ctrl+S).");
    }

    static string ActiveSceneName() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

    [MenuItem("Tools/BeerAndDragon/Refresh Grass Look")]
    public static void RefreshLook()
    {
        Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        if (terrains.Length == 0)
        {
            Debug.LogWarning("[Ground] В открытой сцене нет Terrain -- сначала Make Grass Ground.");
            return;
        }
        foreach (Terrain t in terrains)
        {
            Undo.RegisterCompleteObjectUndo(t.terrainData, "Refresh Grass Look");
            ApplyLook(t.terrainData);
            SetGroundLayer(t.gameObject);
            EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Ground] Трава обновлена у {terrains.Length} Terrain: лесная трава, клевер, земля, фото-пучки; слой Ground. Сохрани сцену (Ctrl+S).");
    }

    // Рыцарь считает землёй только слой Ground
    static void SetGroundLayer(GameObject go)
    {
        int ground = LayerMask.NameToLayer("Ground");
        if (ground >= 0 && go.layer != ground)
        {
            Undo.RecordObject(go, "Ground Layer");
            go.layer = ground;
        }
    }

    // Внешний вид: слои текстур, их раскраска по шуму и склонам, пучки травы. Рельеф и деревья не трогает.
    public static void ApplyLook(TerrainData data)
    {
        G.EnsureFolder("Assets/Game/Assets/world");
        G.EnsureFolder(Dir);
        Texture2D shortGrass = PackTexture(ForestTex + "PSX_Seamless_ShortForestGrass_128px.png", false) ?? CopyGrass();
        Texture2D wildGrass = PackTexture(ForestTex + "PSX_Seamless_WildForestGrass_128px.png", false) ?? shortGrass;
        Texture2D clover = PackTexture(ForestTex + "PSX_Seamless_WildForestClover_128px.png", false) ?? shortGrass;
        Texture2D earth = PackTexture(ForestTex + "PSX_Seamless_ForestEarthGround_128px.png", false) ?? SaveTexture(MakeDirt(64), "Dirt_Ground.png", false);
        Texture2D tuft = PackTexture(VegetationTex + "Grass_P_01.png", true) ?? SaveTexture(MakeTuft(64), "Grass_Tuft.png", true);
        Texture2D dryTuft = PackTexture(VegetationTex + "Grass_P.png", true);

        data.terrainLayers = new[]
        {
            Layer("TL_Grass", shortGrass, 3f),
            Layer("TL_GrassWild", wildGrass, 3.5f),
            Layer("TL_Clover", clover, 2.5f),
            Layer("TL_Dirt", earth, 3f),
        };
        data.alphamapResolution = SplatRes;
        data.SetAlphamaps(0, 0, Splats(data));

        var protos = new System.Collections.Generic.List<DetailPrototype>
        {
            new DetailPrototype
            {
                prototypeTexture = tuft,
                renderMode = DetailRenderMode.GrassBillboard,
                usePrototypeMesh = false,
                minWidth = 0.6f, maxWidth = 1.0f,
                minHeight = 0.45f, maxHeight = 0.85f,
                noiseSpread = 0.35f,
                healthyColor = new Color(0.95f, 1f, 0.9f),   // текстура уже зелёная -- почти без подкраски
                dryColor = new Color(0.85f, 0.82f, 0.6f),
            },
        };
        if (dryTuft != null)
            protos.Add(new DetailPrototype
            {
                prototypeTexture = dryTuft,
                renderMode = DetailRenderMode.GrassBillboard,
                usePrototypeMesh = false,
                minWidth = 0.45f, maxWidth = 0.75f,
                minHeight = 0.7f, maxHeight = 1.2f,
                noiseSpread = 0.4f,
                healthyColor = new Color(0.9f, 0.95f, 0.8f),
                dryColor = new Color(1f, 0.92f, 0.75f),
            });
        data.detailPrototypes = protos.ToArray();
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);   // значения слоя -- число пучков в клетке
        data.SetDetailResolution(DetailRes, 32);
        data.SetDetailLayer(0, 0, 0, Details(data, 0));
        if (dryTuft != null) data.SetDetailLayer(0, 0, 1, Details(data, 1));
        data.wavingGrassAmount = 0.3f;
        data.wavingGrassSpeed = 0.35f;
        data.wavingGrassStrength = 0.35f;
        data.wavingGrassTint = new Color(0.9f, 0.95f, 0.85f);
        EditorUtility.SetDirty(data);
    }

    // Текстура из пака: PS1-вид, у пучков -- прозрачность и края без повтора. Нет файла -- null
    static Texture2D PackTexture(string path, bool alpha)
    {
        if (!File.Exists(path)) return null;
        Settings(path, alpha);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------------------------------------------------------------- рельеф

    // Высота в метрах над низом Terrain для точки (x, z) относительно центра
    public static float HeightAt(float x, float z)
    {
        float d = Mathf.Sqrt(x * x + z * z);
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        float bumps = Mathf.PerlinNoise(x * 0.15f + 31f, z * 0.15f + 17f) * 0.25f;                   // мелкие кочки везде, кроме центра
        float hills = Mathf.PerlinNoise(x * 0.022f + 5f, z * 0.022f + 9f) * 6f
                    + Mathf.PerlinNoise(x * 0.06f + 40f, z * 0.06f + 3f) * 1.5f;
        float rim = Mathf.PerlinNoise(x * 0.04f + 70f, z * 0.04f + 70f) * 8f + 10f;
        float outside = Smooth(FlatRadius, FlatRadius + 25f, d);
        float h = Base + (bumps + hills) * outside + rim * Smooth(Size * 0.5f - 22f, Size * 0.5f - 3f, edge);
        return Mathf.Clamp(h, 0f, Height);
    }

    static float Smooth(float a, float b, float v)
    {
        float t = Mathf.Clamp01((v - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    static float[,] Heights()
    {
        float[,] h = new float[HeightRes, HeightRes];
        for (int y = 0; y < HeightRes; y++)
            for (int x = 0; x < HeightRes; x++)
            {
                float wx = x / (HeightRes - 1f) * Size - Size * 0.5f;
                float wz = y / (HeightRes - 1f) * Size - Size * 0.5f;
                h[y, x] = HeightAt(wx, wz) / Height;   // [z, x]
            }
        return h;
    }

    // ---------------------------------------------------------------- покраска

    // Доля земли (0..1): пятна по шуму и крутые склоны
    static float DirtAt(TerrainData data, float u, float v)
    {
        float wx = u * data.size.x - data.size.x * 0.5f, wz = v * data.size.z - data.size.z * 0.5f;
        float patches = Smooth(0.62f, 0.72f, Mathf.PerlinNoise(wx * 0.05f + 100f, wz * 0.05f + 100f));
        float slope = Smooth(28f, 38f, data.GetSteepness(u, v));
        return Mathf.Max(patches, slope);
    }

    // Веса слоёв в точке: земля -- поверх всего, на остальном клевер пятнами, дикая трава волнами, остальное -- короткая
    public static Vector4 LayerWeights(float dirt, float wildNoise, float cloverNoise)
    {
        float rest = 1f - Mathf.Clamp01(dirt);
        float c = Smooth(0.66f, 0.78f, cloverNoise) * 0.9f * rest;
        float w = Smooth(0.42f, 0.66f, wildNoise) * 0.85f * (rest - c);
        return new Vector4(rest - c - w, w, c, 1f - rest);   // короткая, дикая, клевер, земля
    }

    static float[,,] Splats(TerrainData data)
    {
        int res = data.alphamapResolution;
        float[,,] a = new float[res, res, 4];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float u = x / (res - 1f), v = y / (res - 1f);
                float wx = u * data.size.x, wz = v * data.size.z;
                Vector4 k = LayerWeights(DirtAt(data, u, v),
                    Mathf.PerlinNoise(wx * 0.035f + 300f, wz * 0.035f + 300f),
                    Mathf.PerlinNoise(wx * 0.09f + 500f, wz * 0.09f + 500f));
                a[y, x, 0] = k.x;
                a[y, x, 1] = k.y;
                a[y, x, 2] = k.z;
                a[y, x, 3] = k.w;
            }
        return a;
    }

    // layer 0 -- зелёные пучки (густо местами), 1 -- сухие (редко, кучками)
    static int[,] Details(TerrainData data, int layer)
    {
        int[,] d = new int[DetailRes, DetailRes];
        for (int y = 0; y < DetailRes; y++)
            for (int x = 0; x < DetailRes; x++)
            {
                float u = (x + 0.5f) / DetailRes, v = (y + 0.5f) / DetailRes;
                if (DirtAt(data, u, v) > 0.3f) continue;
                float wx = u * data.size.x, wz = v * data.size.z;
                if (layer == 0)
                {
                    float n = Mathf.PerlinNoise(wx * 0.08f + 7f, wz * 0.08f + 13f);   // где гуще, где реже
                    d[y, x] = Mathf.RoundToInt(Mathf.Lerp(0f, 3f, Smooth(0.25f, 0.75f, n)));   // клетка ~0.4 м
                }
                else
                {
                    float n = Mathf.PerlinNoise(wx * 0.12f + 70f, wz * 0.12f + 90f);
                    d[y, x] = n > 0.72f && ((x * 7 + y * 13) % 3 == 0) ? 1 : 0;
                }
            }
        return d;
    }

    // ---------------------------------------------------------------- текстуры и слои

    static TerrainLayer Layer(string name, Texture2D tex, float tile)
    {
        string path = Dir + "/" + name + ".terrainlayer";
        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, path);
        }
        layer.diffuseTexture = tex;
        layer.tileSize = new Vector2(tile, tile);
        layer.smoothness = 0f;
        layer.metallic = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    static Texture2D CopyGrass()
    {
        string dst = Dir + "/Grass_Ground.png";
        if (!File.Exists(dst))
        {
            if (File.Exists(SourceGrass)) AssetDatabase.CopyAsset(SourceGrass, dst);
            else SaveTexture(MakeGrass(64), "Grass_Ground.png", false);   // нет REEBOO Demo -- рисуем сами
        }
        Settings(dst, false);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
    }

    static Texture2D SaveTexture(Texture2D tex, string file, bool alpha)
    {
        string path = Dir + "/" + file;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        Settings(path, alpha);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // PS1: без сглаживания и сжатия; пучки травы -- с прозрачностью, по краям не повторяются
    static void Settings(string path, bool alpha)
    {
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti == null) return;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.alphaIsTransparency = alpha;
        ti.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.SaveAndReimport();
    }

    // Земля: бурый шум с камешками, бесшовно (шум по тору)
    static Texture2D MakeDirt(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        System.Random rnd = new System.Random(3);
        Color a = new Color(0.36f, 0.26f, 0.17f), b = new Color(0.47f, 0.35f, 0.22f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = TileNoise(x, y, size, 4f) * 0.7f + TileNoise(x, y, size, 12f) * 0.3f;
                Color c = Color.Lerp(a, b, n) * (0.9f + (float)rnd.NextDouble() * 0.2f);
                if (rnd.NextDouble() < 0.025) c = new Color(0.55f, 0.52f, 0.48f);   // камешек
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    // Запасная трава, если нет текстуры REEBOO
    static Texture2D MakeGrass(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        System.Random rnd = new System.Random(5);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = TileNoise(x, y, size, 5f);
                Color c = Color.Lerp(new Color(0.25f, 0.5f, 0.15f), new Color(0.42f, 0.66f, 0.22f), n) * (0.88f + (float)rnd.NextDouble() * 0.24f);
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    // Пучок травы: десяток травинок от низа, к кончикам светлее; фон прозрачный
    static Texture2D MakeTuft(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0.3f, 0.5f, 0.2f, 0f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) t.SetPixel(x, y, clear);
        System.Random rnd = new System.Random(11);
        for (int blade = 0; blade < 14; blade++)
        {
            float x0 = size * (0.15f + (float)rnd.NextDouble() * 0.7f);
            float lean = ((float)rnd.NextDouble() - 0.5f) * size * 0.5f;
            int h = (int)(size * (0.45f + (float)rnd.NextDouble() * 0.5f));
            float w = 2.2f + (float)rnd.NextDouble() * 1.5f;
            for (int y = 0; y < h; y++)
            {
                float k = y / (float)h;
                float cx = x0 + lean * k * k;
                float half = w * (1f - k) * 0.5f + 0.5f;
                Color c = Color.Lerp(new Color(0.2f, 0.42f, 0.12f), new Color(0.6f, 0.82f, 0.32f), k);
                for (int x = Mathf.FloorToInt(cx - half); x <= Mathf.CeilToInt(cx + half); x++)
                    if (x >= 0 && x < size) t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    // Бесшовный шум: случайные значения в узлах сетки cells x cells, замкнутой по краям, плавно между узлами
    static float TileNoise(int x, int y, int size, float cells)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(cells));
        float fx = x / (float)size * n, fy = y / (float)size * n;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0, ty = fy - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float Node(int i, int j)
        {
            i = ((i % n) + n) % n;
            j = ((j % n) + n) % n;
            uint h = (uint)(i * 73856093 ^ j * 19349663 ^ n * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }
        float a = Mathf.Lerp(Node(x0, y0), Node(x0 + 1, y0), tx);
        float b = Mathf.Lerp(Node(x0, y0 + 1), Node(x0 + 1, y0 + 1), tx);
        return Mathf.Lerp(a, b, ty);
    }
}
