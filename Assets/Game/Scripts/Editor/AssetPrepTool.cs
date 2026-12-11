using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using G = GeneratedAssets;

// Tools > BeerAndDragon > Prepare New Asset Packs
//   Готовит к работе паки, добавленные 20.11 (Assets/Game/Assets/...):
//   - текстуры: PS1-вид (без сглаживания), *_N -- карты нормалей, с прозрачностью -- alphaIsTransparency;
//   - модели: у материалов без текстуры ищется текстура в паке (по имени материала, по имени модели, по таблице
//     ниже), у листвы и травы с прозрачными пикселями -- вырез по альфе и обе стороны; материалы -- отдельными
//     ассетами в <пак>/Materials_URP (их можно править), модель ссылается на них через remap импортёра;
//   - масштаб: подземелье PSX_Dungeon в 0.2 (стена 20 -> 4 м, дверь 15 -> 3 м), кусты tree_pack в 0.3;
//     коллайдеры у подземелья и построек (у столбов -- в префабе, только у LOD0);
//   - небо: HDRI день/ночь -> кубмапы и материалы Skybox (Sky/M_Sky_Day, M_Sky_Night);
//   - столбы (Utility Infrastructure): .glb Unity не читает -- их FBX делает tools/blender/glb_to_fbx.py (Poles/FBX),
//     здесь из уровней детализации _lod_0.._lod_2 собираются префабы с LODGroup (Assets/Game/Prefabs/Poles).
// Можно запускать повторно.
public static class AssetPrepTool
{
    const string Root = "Assets/Game/Assets/";

    class Pack
    {
        public string dir;
        public float scale = 1f;
        public bool colliders;
        public Dictionary<string, string> names = new Dictionary<string, string>();   // материал -> текстура
        public System.Func<string, float> scaleFor;                                   // свой масштаб по имени модели
    }

    static readonly Pack[] Packs =
    {
        new Pack { dir = "tree_pack_1.1", scaleFor = f => f.StartsWith("bush") ? 0.3f : 1f },
        new Pack
        {
            dir = "PSX_Dungeon", scale = 0.2f, colliders = true,
            names = { ["n64"] = "dungeon_map", ["material"] = "dungeon_map", ["chain"] = "tex_chain_02",
                      ["cratesandbarrels"] = "cratesandbarrels_map", ["doorsmap"] = "doors_map" },
        },
        new Pack { dir = "PSX_Forest_Level_byStarkCrafts" },
        new Pack { dir = "PS1 Dark Fantasy Horror Game Assets (by Stark Crafts)", colliders = true, names = { ["skull"] = "ps1_skull_256x256" } },
        new Pack { dir = "Vegetation" },
        new Pack { dir = "Utility Infrastructure" },   // коллайдер -- только у LOD0 в префабе (PolePrefabs)
    };

    const string PolesDir = Root + "Utility Infrastructure/Utility Infrastructure/Electric Utilities/Poles";
    static readonly (string hdr, string mat)[] Skies =
    {
        (Root + "PSX_Daysky_HDRI/PSX_Daysky_HDRI/DAYSKY.hdr", "M_Sky_Day"),
        (Root + "PSX_Nightsky_HDRI/PSX_Nightsky_HDRI/PSX_NIGHTSKY.hdr", "M_Sky_Night"),
    };

    [MenuItem("Tools/BeerAndDragon/Prepare New Asset Packs")]
    public static void Prepare()
    {
        int textures = 0, materials = 0, models = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (Pack p in Packs)
                if (Directory.Exists(Root + p.dir)) textures += PrepareTextures(Root + p.dir);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        foreach (Pack p in Packs)
            if (Directory.Exists(Root + p.dir)) PrepareModels(p, ref materials, ref models);
        int skies = PrepareSkies();
        int lods = PolePrefabs();

        AssetDatabase.SaveAssets();
        Debug.Log($"[Packs] Готово: текстур {textures}, материалов {materials}, моделей {models}, небо {skies}, префабов столбов {lods}.");
    }

    // ---------------------------------------------------------------- текстуры

    static bool Skip(string path) => path.Contains("Unreal") || path.Contains("UE5") || path.Contains("Promo Materials");

    static int PrepareTextures(string dir)
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Skip(path) || !(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            string file = Path.GetFileNameWithoutExtension(path);
            bool normal = file.EndsWith("_N") || file.Contains("_N_");
            bool changed = false;
            if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; changed = true; }
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            if (!normal && ti.DoesSourceTextureHaveAlpha() && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (changed)
            {
                ti.SaveAndReimport();
                n++;
            }
        }
        return n;
    }

    // ---------------------------------------------------------------- модели и материалы

    static void PrepareModels(Pack pack, ref int materials, ref int models)
    {
        string dir = Root + pack.dir;
        Dictionary<string, string> textures = AssetDatabase.FindAssets("t:Texture2D", new[] { dir })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => !Skip(p))
            .GroupBy(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First());
        string matDir = dir + "/Materials_URP";

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Skip(path) || !(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            string model = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool reimport = false;

            float scale = pack.scaleFor != null ? pack.scaleFor(model) : pack.scale;
            if (!Mathf.Approximately(mi.globalScale, scale)) { mi.globalScale = scale; reimport = true; }
            if (pack.colliders && !mi.addCollider) { mi.addCollider = true; reimport = true; }

            // исходные материалы модели: встроенные + уже переназначенные
            var sources = new Dictionary<string, Material>();
            foreach (Material m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>()) sources[m.name] = m;
            foreach (var kv in mi.GetExternalObjectMap())
                if (kv.Key.type == typeof(Material) && kv.Value is Material ext) sources[kv.Key.name] = ext;

            foreach (var kv in sources)
            {
                Material src = kv.Value;
                Texture tex = BaseMap(src);
                string texPath = tex != null ? AssetDatabase.GetAssetPath(tex) : FindTexture(kv.Key, model, sources.Count, pack, textures);
                bool cutout = texPath != null && HasHoles(texPath);
                bool external = AssetDatabase.GetAssetPath(src) != path;
                if (external && AssetDatabase.GetAssetPath(src).StartsWith(matDir))
                {
                    Setup(src, tex as Texture2D, cutout);   // уже наш материал -- только обновить настройки, без переимпорта
                    EditorUtility.SetDirty(src);
                    continue;
                }
                if (tex != null && !cutout && !external) continue;   // и так в порядке
                if (texPath == null && !external) continue;          // текстуры нет -- оставляем цвет из модели

                G.EnsureFolder(matDir);
                string matPath = matDir + "/" + Safe(kv.Key) + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(src) { name = Safe(kv.Key) };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                Setup(mat, texPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null, cutout);
                EditorUtility.SetDirty(mat);
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), mat);
                reimport = true;
                materials++;
            }
            if (reimport)
            {
                mi.SaveAndReimport();
                models++;
            }
        }
    }

    static Texture BaseMap(Material m) => m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;

    // Текстура для материала без неё: таблица пака -> имя материала (и с _map) -> имя модели, если материал один
    static string FindTexture(string material, string model, int materialsInModel, Pack pack, Dictionary<string, string> textures)
    {
        string n = material.ToLowerInvariant();
        int dot = n.LastIndexOf('.');
        if (dot > 0 && int.TryParse(n.Substring(dot + 1), out _)) n = n.Substring(0, dot);   // tree02.001
        var candidates = new List<string>();
        if (pack.names.TryGetValue(n, out string mapped)) candidates.Add(mapped);
        candidates.Add(n);
        candidates.Add(n + "_map");
        if (n.EndsWith("map")) candidates.Add(n.Substring(0, n.Length - 3) + "_map");
        if (materialsInModel == 1) candidates.Add(model);
        foreach (string c in candidates)
            if (textures.TryGetValue(c, out string p)) return p;
        return null;
    }

    // Есть ли в текстуре заметные прозрачные места (листва, трава) -- тогда вырез по альфе
    static readonly Dictionary<string, bool> holes = new Dictionary<string, bool>();
    static bool HasHoles(string texPath)
    {
        if (holes.TryGetValue(texPath, out bool h)) return h;
        h = false;
        if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && ti.DoesSourceTextureHaveAlpha() && ti.textureType != TextureImporterType.NormalMap)
        {
            Texture2D t = ArtUpgradeTool.LoadReadable(texPath);
            if (t != null)
            {
                Color32[] px = t.GetPixels32();
                int clear = px.Count(c => c.a < 128);
                h = clear > px.Length * 0.02f;
                Object.DestroyImmediate(t);
            }
        }
        holes[texPath] = h;
        return h;
    }

    static void Setup(Material m, Texture2D tex, bool cutout)
    {
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);   // цвет уже в текстуре
        }
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.15f));   // PS1 -- матово
        if (cutout)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);   // листва видна с обеих сторон
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
    }

    static string Safe(string name) => string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    // ---------------------------------------------------------------- небо

    static int PrepareSkies()
    {
        int n = 0;
        G.EnsureFolder(Root + "Sky");
        foreach (var (hdr, matName) in Skies)
        {
            if (!(AssetImporter.GetAtPath(hdr) is TextureImporter ti)) continue;
            if (ti.textureShape != TextureImporterShape.TextureCube || ti.filterMode != FilterMode.Point)
            {
                ti.textureShape = TextureImporterShape.TextureCube;
                ti.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                ti.filterMode = FilterMode.Point;   // PSX: крупные пиксели и на небе
                ti.SaveAndReimport();
            }
            Cubemap cube = AssetDatabase.LoadAssetAtPath<Cubemap>(hdr);
            if (cube == null) continue;
            string path = Root + "Sky/" + matName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Cubemap"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_Tex", cube);
            mat.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(mat);
            n++;
        }
        return n;
    }

    // ---------------------------------------------------------------- столбы: LOD-префабы

    static int PolePrefabs()
    {
        string fbxDir = PolesDir + "/FBX";
        if (!Directory.Exists(fbxDir)) return 0;
        string outDir = G.PrefabsRoot + "/Poles";
        G.EnsureFolder(outDir);
        int n = 0;
        var files = Directory.GetFiles(fbxDir, "*.fbx").Select(f => f.Replace('\\', '/')).ToArray();
        foreach (var group in files.GroupBy(f => System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(f), "_lod_\\d+$", "")))
        {
            string[] levels = group.OrderBy(f => f).ToArray();
            GameObject root = new GameObject(group.Key);
            var lods = new List<LOD>();
            float[] heights = { 0.5f, 0.2f, 0.04f };
            for (int i = 0; i < levels.Length; i++)
            {
                GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(levels[i]);
                if (src == null) continue;
                GameObject lod = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                lod.name = levels.Length > 1 ? "LOD" + i : src.name;
                if (i == 0)
                    foreach (MeshFilter mf in lod.GetComponentsInChildren<MeshFilter>())
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                if (levels.Length > 1)
                    lods.Add(new LOD(heights[Mathf.Min(i, heights.Length - 1)], lod.GetComponentsInChildren<Renderer>()));
            }
            if (lods.Count > 1) root.AddComponent<LODGroup>().SetLODs(lods.ToArray());
            PrefabUtility.SaveAsPrefabAsset(root, outDir + "/" + group.Key + ".prefab");
            Object.DestroyImmediate(root);
            n++;
        }
        return n;
    }
}
