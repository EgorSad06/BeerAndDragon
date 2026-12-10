using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Tools > BeerAndDragon > Texture Paint Brush
//   Кисть-текстура для Terrain: кладёшь в слот любую текстуру (дорожку, гравий, грязь) и рисуешь ей по земле в окне сцены.
//   - слой Terrain под текстуру создаётся сам (world/Terrain/Layers/TL_<имя>), "Размер плитки" -- сколько метров
//     занимает одно повторение текстуры; у текстуры включается повтор (иначе она растянется по всей земле);
//   - "Рисовать" включён: ЛКМ (и протяжка) -- красить, Shift+ЛКМ -- стереть эту текстуру; Alt+ЛКМ крутит камеру;
//   - сила -- насколько сильно один мазок закрашивает, жёсткость -- насколько резкий край;
//   - "Убирать траву" -- под кистью исчезают пучки травы (на дорожке трава не торчит);
//   - уже есть у Terrain слои -- их можно взять кнопками под слотом. Ctrl+Z отменяет мазок.
public class TexturePaintBrush : EditorWindow
{
    const string Pref = "BeerAndDragon.TexBrush.";
    const string LayerDir = "Assets/Game/Assets/world/Terrain/Layers";

    Terrain terrain;
    Texture2D texture;
    bool painting;
    float tile = 4f;
    float radius = 2.5f;
    float strength = 0.6f;
    float hardness = 0.5f;
    bool clearGrass = true;
    Vector3 lastDab;
    bool stroke;
    int strokeLayer = -1;

    [MenuItem("Tools/BeerAndDragon/Texture Paint Brush")]
    public static void Open() => GetWindow<TexturePaintBrush>("Texture Paint Brush");

    void OnEnable()
    {
        tile = EditorPrefs.GetFloat(Pref + "tile", tile);
        radius = EditorPrefs.GetFloat(Pref + "radius", radius);
        strength = EditorPrefs.GetFloat(Pref + "strength", strength);
        hardness = EditorPrefs.GetFloat(Pref + "hardness", hardness);
        clearGrass = EditorPrefs.GetBool(Pref + "clearGrass", clearGrass);
        string tex = EditorPrefs.GetString(Pref + "texture", "");
        if (tex.Length > 0) texture = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
        SceneView.duringSceneGui += OnSceneGUI;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        EditorPrefs.SetFloat(Pref + "tile", tile);
        EditorPrefs.SetFloat(Pref + "radius", radius);
        EditorPrefs.SetFloat(Pref + "strength", strength);
        EditorPrefs.SetFloat(Pref + "hardness", hardness);
        EditorPrefs.SetBool(Pref + "clearGrass", clearGrass);
        EditorPrefs.SetString(Pref + "texture", texture != null ? AssetDatabase.GetAssetPath(texture) : "");
    }

    void OnGUI()
    {
        if (terrain == null) terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
        terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);
        if (terrain == null)
        {
            EditorGUILayout.HelpBox("В сцене нет Terrain. Сначала Tools > BeerAndDragon > Make Grass Ground.", MessageType.Info);
            return;
        }

        EditorGUILayout.BeginHorizontal();
        texture = (Texture2D)EditorGUILayout.ObjectField(texture, typeof(Texture2D), false, GUILayout.Width(80), GUILayout.Height(80));
        EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField(texture != null ? texture.name : "Перетащи сюда текстуру (дорожку)", EditorStyles.boldLabel);
        TerrainLayer existing = FindLayer(texture);
        if (existing != null) tile = existing.tileSize.x;
        float newTile = EditorGUILayout.Slider("Размер плитки, м", tile, 0.5f, 30f);
        if (!Mathf.Approximately(newTile, tile))
        {
            tile = newTile;
            if (existing != null)
            {
                Undo.RecordObject(existing, "Tile Size");
                existing.tileSize = new Vector2(tile, tile);
                EditorUtility.SetDirty(existing);
            }
        }
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        // уже есть у Terrain -- быстрый выбор
        TerrainLayer[] layers = terrain.terrainData.terrainLayers;
        if (layers.Length > 0)
        {
            EditorGUILayout.LabelField("Слои этой земли:", EditorStyles.miniLabel);
            EditorGUILayout.BeginHorizontal();
            foreach (TerrainLayer l in layers.Where(l => l != null && l.diffuseTexture != null))
            {
                Color old = GUI.backgroundColor;
                if (l.diffuseTexture == texture) GUI.backgroundColor = new Color(0.45f, 0.85f, 1f);
                if (GUILayout.Button(new GUIContent(l.diffuseTexture, l.name), GUILayout.Width(44), GUILayout.Height(44))) texture = (Texture2D)l.diffuseTexture;
                GUI.backgroundColor = old;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space();
        Color bg = GUI.backgroundColor;
        GUI.backgroundColor = painting ? new Color(0.5f, 1f, 0.5f) : bg;
        GUI.enabled = texture != null;
        if (GUILayout.Button(painting ? "Рисую (ЛКМ -- красить, Shift -- стирать)  [выключить]" : "Рисовать в окне сцены", GUILayout.Height(30)))
        {
            painting = !painting;
            SceneView.RepaintAll();
        }
        GUI.enabled = true;
        GUI.backgroundColor = bg;
        if (texture == null) painting = false;

        radius = EditorGUILayout.Slider("Радиус кисти, м", radius, 0.3f, 25f);
        strength = EditorGUILayout.Slider("Сила", strength, 0.02f, 1f);
        hardness = EditorGUILayout.Slider("Жёсткость края", hardness, 0f, 1f);
        clearGrass = EditorGUILayout.Toggle("Убирать траву под кистью", clearGrass);
    }

    TerrainLayer FindLayer(Texture2D tex)
    {
        if (terrain == null || tex == null) return null;
        return terrain.terrainData.terrainLayers.FirstOrDefault(l => l != null && l.diffuseTexture == tex);
    }

    // Слой под текстуру: есть у Terrain -- его индекс, иначе создать (или взять готовый ассет) и добавить
    int EnsureLayer()
    {
        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = data.terrainLayers;
        for (int i = 0; i < layers.Length; i++)
            if (layers[i] != null && layers[i].diffuseTexture == texture) return i;

        string texPath = AssetDatabase.GetAssetPath(texture);
        if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Repeat)
        {
            ti.wrapMode = TextureWrapMode.Repeat;   // плиткой, а не одной картинкой на всю землю
            ti.SaveAndReimport();
        }
        GeneratedAssets.EnsureFolder(LayerDir);
        string path = LayerDir + "/TL_" + string.Concat(texture.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".terrainlayer";
        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null)
        {
            layer = new TerrainLayer { diffuseTexture = texture, tileSize = new Vector2(tile, tile), smoothness = 0f, metallic = 0f };
            AssetDatabase.CreateAsset(layer, path);
        }
        Undo.RegisterCompleteObjectUndo(data, "Add Terrain Layer");
        data.terrainLayers = layers.Concat(new[] { layer }).ToArray();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TexBrush] Слой {layer.name} добавлен к {terrain.name}");
        return data.terrainLayers.Length - 1;
    }

    void OnSceneGUI(SceneView view)
    {
        if (!painting || terrain == null || texture == null) return;
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);

        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
        if (tc == null || !tc.Raycast(ray, out RaycastHit hit, 5000f)) return;

        bool erase = e.shift;
        Handles.color = erase ? new Color(1f, 0.35f, 0.3f, 0.9f) : new Color(1f, 0.85f, 0.3f, 0.9f);
        Handles.DrawWireDisc(hit.point, hit.normal, radius);
        Handles.DrawWireDisc(hit.point, hit.normal, radius * hardness);
        if (e.type == EventType.MouseMove) view.Repaint();

        if (e.button != 0 || e.alt) return;
        if (e.type == EventType.MouseDown)
        {
            GUIUtility.hotControl = id;
            strokeLayer = EnsureLayer();
            TerrainData d = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(new Object[] { d }.Concat(d.alphamapTextures).ToArray(), erase ? "Erase Texture" : "Paint Texture");
            stroke = true;
            Dab(hit.point, erase);
            lastDab = hit.point;
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && stroke && GUIUtility.hotControl == id)
        {
            if (Vector3.Distance(hit.point, lastDab) >= radius * 0.25f)   // мазки внахлёст -- линия ровная
            {
                Dab(hit.point, erase);
                lastDab = hit.point;
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp && stroke)
        {
            stroke = false;
            GUIUtility.hotControl = 0;
            e.Use();
        }
    }

    void Dab(Vector3 center, bool erase)
    {
        TerrainData d = terrain.terrainData;
        int changed = TerrainPaint.Paint(d, terrain.transform.position, center, radius, strokeLayer, strength, hardness, erase);
        if (!erase && clearGrass) TerrainPaint.ClearDetails(d, terrain.transform.position, center, radius * Mathf.Lerp(0.6f, 1f, hardness));
        if (changed > 0) EditorUtility.SetDirty(d);
    }
}
