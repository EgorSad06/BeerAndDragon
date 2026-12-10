using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Tools > BeerAndDragon > Tree Mix Brush
//   Кисть деревьев вперемешку: стандартная Paint Trees у Terrain рисует только одним деревом за раз, а здесь
//   галочками отмечаешь сколько угодно деревьев и кустов (из кисти Terrain -- Add Tree Brush), и они ложатся
//   случайной смесью.
//   - "Рисовать" включён: ЛКМ (и протяжка) в окне сцены -- сажать, Shift+ЛКМ -- стирать отмеченные, Ctrl+Shift+ЛКМ --
//     стирать все; Alt+ЛКМ -- как обычно крутит камеру;
//   - плотность -- деревьев на 100 м² за мазок, между стволами не меньше "Расстояния", на крутых склонах не сажает;
//   - высота и ширина -- случайно в заданных пределах, поворот случайный;
//   - Ctrl+Z отменяет мазок. Выбор и настройки запоминаются.
public class TreeMixBrush : EditorWindow
{
    const string Pref = "BeerAndDragon.TreeMix.";

    Terrain terrain;
    bool painting;
    float radius = 8f;
    float density = 1.5f;          // деревьев на 100 м² за мазок
    float spacing = 4f;            // м между стволами
    float maxSlope = 35f;          // град
    Vector2 height = new Vector2(0.8f, 1.2f);
    bool sameWidth = true;         // ширина как высота (не тянуть дерево)
    HashSet<int> selected = new HashSet<int>();
    Vector2 scroll;
    Vector3 lastDab;
    bool stroke;
    readonly System.Random rnd = new System.Random();

    [MenuItem("Tools/BeerAndDragon/Tree Mix Brush")]
    public static void Open() => GetWindow<TreeMixBrush>("Tree Mix Brush");

    void OnEnable()
    {
        radius = EditorPrefs.GetFloat(Pref + "radius", radius);
        density = EditorPrefs.GetFloat(Pref + "density", density);
        spacing = EditorPrefs.GetFloat(Pref + "spacing", spacing);
        maxSlope = EditorPrefs.GetFloat(Pref + "slope", maxSlope);
        height = new Vector2(EditorPrefs.GetFloat(Pref + "hmin", height.x), EditorPrefs.GetFloat(Pref + "hmax", height.y));
        sameWidth = EditorPrefs.GetBool(Pref + "sameWidth", sameWidth);
        selected = new HashSet<int>(EditorPrefs.GetString(Pref + "selected", "").Split(',').Where(s => int.TryParse(s, out _)).Select(int.Parse));
        SceneView.duringSceneGui += OnSceneGUI;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        EditorPrefs.SetFloat(Pref + "radius", radius);
        EditorPrefs.SetFloat(Pref + "density", density);
        EditorPrefs.SetFloat(Pref + "spacing", spacing);
        EditorPrefs.SetFloat(Pref + "slope", maxSlope);
        EditorPrefs.SetFloat(Pref + "hmin", height.x);
        EditorPrefs.SetFloat(Pref + "hmax", height.y);
        EditorPrefs.SetBool(Pref + "sameWidth", sameWidth);
        EditorPrefs.SetString(Pref + "selected", string.Join(",", selected));
    }

    // ---------------------------------------------------------------- окно

    void OnGUI()
    {
        if (terrain == null) terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
        terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);
        if (terrain == null)
        {
            EditorGUILayout.HelpBox("В сцене нет Terrain. Сначала Tools > BeerAndDragon > Make Grass Ground.", MessageType.Info);
            return;
        }
        TreePrototype[] protos = terrain.terrainData.treePrototypes;
        if (protos.Length == 0)
        {
            EditorGUILayout.HelpBox("У Terrain нет деревьев в кисти. Tools > BeerAndDragon > Add Tree Brush.", MessageType.Info);
            return;
        }
        selected.RemoveWhere(i => i >= protos.Length);

        Color old = GUI.backgroundColor;
        GUI.backgroundColor = painting ? new Color(0.5f, 1f, 0.5f) : old;
        if (GUILayout.Button(painting ? "Рисую (ЛКМ -- сажать, Shift -- стирать)  [выключить]" : "Рисовать в окне сцены", GUILayout.Height(30)))
        {
            painting = !painting;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = old;

        radius = EditorGUILayout.Slider("Радиус кисти, м", radius, 1f, 40f);
        density = EditorGUILayout.Slider("Плотность (на 100 м²)", density, 0.1f, 8f);
        spacing = EditorGUILayout.Slider("Расстояние между, м", spacing, 0.5f, 15f);
        maxSlope = EditorGUILayout.Slider("Макс. уклон, °", maxSlope, 5f, 90f);
        EditorGUILayout.MinMaxSlider("Высота x" + height.x.ToString("0.00") + "..x" + height.y.ToString("0.00"), ref height.x, ref height.y, 0.3f, 2f);
        sameWidth = EditorGUILayout.Toggle("Ширина как высота", sameWidth);

        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Выбрано {selected.Count} из {protos.Length}", EditorStyles.boldLabel);
        if (GUILayout.Button("Все")) selected = new HashSet<int>(Enumerable.Range(0, protos.Length));
        if (GUILayout.Button("Деревья")) selected = new HashSet<int>(Enumerable.Range(0, protos.Length).Where(i => !IsBush(protos[i])));
        if (GUILayout.Button("Кусты")) selected = new HashSet<int>(Enumerable.Range(0, protos.Length).Where(i => IsBush(protos[i])));
        if (GUILayout.Button("Никого")) selected.Clear();
        EditorGUILayout.EndHorizontal();

        const float cell = 76f;
        int perRow = Mathf.Max(1, Mathf.FloorToInt((position.width - 20f) / (cell + 4f)));
        scroll = EditorGUILayout.BeginScrollView(scroll);
        bool loading = false;
        for (int i = 0; i < protos.Length; i += perRow)
        {
            EditorGUILayout.BeginHorizontal();
            for (int j = i; j < Mathf.Min(i + perRow, protos.Length); j++)
            {
                GameObject p = protos[j].prefab;
                Texture2D preview = p != null ? AssetPreview.GetAssetPreview(p) : null;
                if (preview == null && p != null && AssetPreview.IsLoadingAssetPreview(p.GetInstanceID())) loading = true;
                bool on = selected.Contains(j);
                GUI.backgroundColor = on ? new Color(0.45f, 0.85f, 1f) : old;
                var content = new GUIContent(preview, p != null ? p.name : "?");
                if (GUILayout.Button(content, GUILayout.Width(cell), GUILayout.Height(cell)))
                {
                    if (on) selected.Remove(j);
                    else selected.Add(j);
                }
                Rect r = GUILayoutUtility.GetLastRect();
                GUI.Label(new Rect(r.x + 2, r.yMax - 16, r.width - 4, 16), (on ? "✓ " : "") + (p != null ? p.name : "?"), EditorStyles.miniBoldLabel);
            }
            GUI.backgroundColor = old;
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        if (loading) Repaint();   // превью догружаются
    }

    static bool IsBush(TreePrototype p) => p.prefab != null && p.prefab.name.ToLowerInvariant().Contains("bush");

    // ---------------------------------------------------------------- рисование в сцене

    void OnSceneGUI(SceneView view)
    {
        if (!painting || terrain == null) return;
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);   // клики -- кисти, а не выделению

        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
        if (tc == null || !tc.Raycast(ray, out RaycastHit hit, 5000f)) return;

        bool erase = e.shift;
        Handles.color = erase ? new Color(1f, 0.35f, 0.3f, 0.9f) : new Color(0.4f, 1f, 0.4f, 0.9f);
        Handles.DrawWireDisc(hit.point, hit.normal, radius);
        Handles.color = new Color(Handles.color.r, Handles.color.g, Handles.color.b, 0.08f);
        Handles.DrawSolidDisc(hit.point, hit.normal, radius);
        if (e.type == EventType.MouseMove) view.Repaint();

        if (e.button != 0 || e.alt) return;
        if (e.type == EventType.MouseDown)
        {
            GUIUtility.hotControl = id;
            Undo.RegisterCompleteObjectUndo(terrain.terrainData, erase ? "Erase Trees" : "Paint Trees");
            stroke = true;
            Dab(hit.point, erase, e.control);
            lastDab = hit.point;
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && stroke && GUIUtility.hotControl == id)
        {
            if (Vector3.Distance(hit.point, lastDab) >= radius * 0.5f)   // новый мазок через полрадиуса
            {
                Dab(hit.point, erase, e.control);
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

    void Dab(Vector3 center, bool erase, bool all)
    {
        int changed = erase
            ? TreeScatter.Erase(terrain, center, radius, all ? null : selected)
            : TreeScatter.Paint(terrain, center, radius, selected.ToList(), density, spacing, maxSlope, height, sameWidth, rnd);
        if (changed > 0) EditorUtility.SetDirty(terrain.terrainData);
    }
}
