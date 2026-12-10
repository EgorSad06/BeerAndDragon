using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// НПС в вышиванке на уровне «Лес» (Tools/BeerAndDragon/Build Dialogue NPC):
//  - картинка npc/Vyshyvanka/npc_vyshyvanka.png (фон вырезан, низ растворяется) -> материал URP Unlit с вырезкой
//    по альфе -> префаб Prefabs/NPC/Npc_Vyshyvanka: DialogueNpc + капсула (сквозь НПС не пройти) + квадрат Sprite;
//  - диалог Assets/Dialogues/Npc_Vyshyvanka (если его ещё нет -- создаётся с репликами-заглушками; уже
//    существующий не перезаписывается, правь реплики в инспекторе);
//  - голоса: файл Sounds/Dialogue/Npc_Vyshyvanka/<id реплики>.wav (.ogg/.mp3) подставляется в реплику сам
//    при каждом запуске, без файла НПС бормочет заглушкой;
//  - в открытой сцене с Terrain (Lvl1) ставит НПС в синий кружок эскиза (ForestLayout.NpcSpot), группа «NPCs».
public static class NpcSetupTool
{
    public const string Dir = "Assets/Game/Assets/npc/Vyshyvanka/";
    public const string TexPath = Dir + "npc_vyshyvanka.png";
    public const string MatPath = Dir + "npc_vyshyvanka.mat";
    public const string DialoguePath = "Assets/Game/Assets/Dialogues/Npc_Vyshyvanka.asset";
    public const string VoiceRoot = "Assets/Game/Assets/Sounds/Dialogue/";
    public const string PrefabPath = GeneratedAssets.PrefabsRoot + "/NPC/Npc_Vyshyvanka.prefab";
    public const string GroupName = "NPCs";
    public const float Height = 1.75f;
    static readonly string[] VoiceExt = { ".wav", ".ogg", ".mp3" };

    [MenuItem("Tools/BeerAndDragon/Build Dialogue NPC")]
    public static void BuildAndPlace()
    {
        GameObject prefab = BuildPrefab();
        if (prefab == null) return;
        if (Object.FindFirstObjectByType<Terrain>() != null) Place(prefab);
        else Debug.Log($"[BeerAndDragon] Префаб НПС: {PrefabPath}. На уровень он встаёт в сцене с Terrain (Lvl1).");
    }

    public static GameObject BuildPrefab() =>
        BuildSpriteNpc("Npc_Vyshyvanka", TexPath, MatPath, Height, 0.3f, EnsureDialogue(), PrefabPath);

    // НПС-картинка: материал из картинки (URP Unlit, вырезка по альфе), квадрат Sprite высотой height (низ -- на земле),
    // капсула радиуса radius (сквозь НПС не пройти), DialogueNpc с диалогом. Возвращает префаб (или null без картинки).
    public static GameObject BuildSpriteNpc(string name, string texPath, string matPath, float height, float radius,
                                            Dialogue dialogue, string prefabPath)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            Debug.LogError("[BeerAndDragon] Нет картинки НПС: " + texPath);
            return null;
        }
        SetupTexture(texPath);
        Material mat = BuildMaterial(tex, matPath);

        var root = new GameObject(name);
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.radius = radius;
        capsule.height = Mathf.Max(height * 0.97f, radius * 2f);
        capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sprite";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        quad.transform.localScale = new Vector3(height * tex.width / tex.height, height, 1f);
        quad.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;

        var npc = root.AddComponent<DialogueNpc>();
        npc.dialogue = dialogue;
        npc.sprite = quad.transform;

        GeneratedAssets.EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Поставить НПС на уровень (заменяет того, что уже стоит в группе)
    public static GameObject Place(GameObject prefab)
    {
        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        UnityEngine.SceneManagement.Scene scene = terrain.gameObject.scene;
        GameObject group = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == GroupName) group = r;
        if (group == null)
        {
            group = new GameObject(GroupName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(group, scene);
            Undo.RegisterCreatedObjectUndo(group, "НПС");
        }
        Transform old = group.transform.Find(prefab.name);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
        Vector2 p = ForestLayout.NpcSpot;
        var pos = new Vector3(p.x, 0f, p.y);
        pos.y = terrain.transform.position.y + terrain.SampleHeight(pos);
        go.transform.position = pos;
        ForestLayoutTool.ClearGrass(terrain, pos, 1.2f);
        EditorUtility.SetDirty(terrain.terrainData);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[BeerAndDragon] НПС в вышиванке: {pos} (группа «{GroupName}»), диалог {DialoguePath}. Сохрани сцену (Ctrl+S).");
        return go;
    }

    public static void SetupTexture(string texPath)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
        if (imp == null) return;
        bool dirty = !imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp || imp.mipmapEnabled;
        if (!dirty) return;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = false;          // вырезка по альфе на мипах «съедает» тонкие пряди
        imp.SaveAndReimport();
    }

    public static Material BuildMaterial(Texture2D tex, string matPath)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.shader = shader;
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f, 1f));
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Диалог: есть -- только подставить голоса, нет -- создать с заглушками
    public static Dialogue EnsureDialogue()
    {
        var d = AssetDatabase.LoadAssetAtPath<Dialogue>(DialoguePath);
        if (d == null)
        {
            d = ScriptableObject.CreateInstance<Dialogue>();
            FillStub(d);
            GeneratedAssets.EnsureFolder(Path.GetDirectoryName(DialoguePath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(d, DialoguePath);
        }
        EnsureKeyLines(d);
        LinkVoices(d);
        EditorUtility.SetDirty(d);
        AssetDatabase.SaveAssets();
        return d;
    }

    // Реплики-заглушки: знакомство с выбором из трёх ответов, два ответа возвращают к выбору
    public static void FillStub(Dialogue d)
    {
        d.speaker = "Девушка в вышиванке";
        d.lines = new List<Dialogue.Line>
        {
            Line("hello", "О... путник. Сюда редко кто доходит живым.", null,
                 ("Кто ты?", "who"), ("Что здесь происходит?", "what"), (KeyQuestion, "key"), ("Мне пора.", "bye")),
            Line("who", "Просто живу здесь. Собираю травы, пока фурри не видят.", "more"),
            Line("what", "Лес кишит фурри. Говорят, где-то лежит ключ от выхода...", "what2"),
            Line("what2", "Иди по тропинкам и держись фонарей. В чащу не суйся.", "more"),
            Line("more", "Что-нибудь ещё?", null,
                 ("Кто ты?", "who"), ("Что здесь происходит?", "what"), (KeyQuestion, "key"), ("Нет, пойду.", "bye")),
            Line("bye", "Береги себя.", ""),
        };
        d.lines.InsertRange(d.lines.Count - 1, KeyLines());
    }

    const string KeyQuestion = "Где ключ от выхода?";

    // Где ключ и дверь (ForestLayout.KeySpot -- северо-восточный угол, ExitSpot -- юго-восточный)
    static List<Dialogue.Line> KeyLines() => new List<Dialogue.Line>
    {
        Line("key", "Ключ? Видела, как что-то блестит в северо-восточном углу леса. Там, где фурри стаями бегают.", "key2"),
        Line("key2", "Иди по тропинке мимо них до самого угла. А дверь наружу — на юго-востоке, в конце тропы вдоль южной опушки.", "more"),
    };

    // Диалог, созданный до ключа и двери: добавить реплики про них и вопрос в выбор (остальное не трогаем)
    public static bool EnsureKeyLines(Dialogue d)
    {
        if (d.Find("key") != null) return false;
        d.lines.AddRange(KeyLines());
        foreach (string id in new[] { "hello", "more" })
        {
            Dialogue.Line l = d.Find(id);
            if (l == null) continue;
            var c = new Dialogue.Choice { text = KeyQuestion, next = "key" };
            if (l.choices.Count > 0) l.choices.Insert(l.choices.Count - 1, c); else l.choices.Add(c);
        }
        return true;
    }

    public static Dialogue.Line Line(string id, string text, string next, params (string text, string next)[] choices)
    {
        var l = new Dialogue.Line { id = id, text = text, next = next ?? "" };
        foreach (var c in choices) l.choices.Add(new Dialogue.Choice { text = c.text, next = c.next });
        return l;
    }

    // Диалог по пути: нет -- создать через fill (заглушки), есть -- не трогать; голоса подставить
    public static Dialogue EnsureDialogue(string path, System.Action<Dialogue> fill)
    {
        var d = AssetDatabase.LoadAssetAtPath<Dialogue>(path);
        if (d == null)
        {
            d = ScriptableObject.CreateInstance<Dialogue>();
            fill(d);
            GeneratedAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateAsset(d, path);
        }
        LinkVoices(d);
        EditorUtility.SetDirty(d);
        AssetDatabase.SaveAssets();
        return d;
    }

    // Голоса реплик из Sounds/Dialogue/<имя диалога>/<id>.(wav|ogg|mp3); возвращает, сколько подставлено
    public static int LinkVoices(Dialogue d)
    {
        string name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(d));
        if (string.IsNullOrEmpty(name)) name = Path.GetFileNameWithoutExtension(DialoguePath);
        int n = 0;
        foreach (Dialogue.Line l in d.lines)
        {
            if (l.voice != null) continue;
            foreach (string ext in VoiceExt)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceRoot + name + "/" + l.id + ext);
                if (clip == null) continue;
                l.voice = clip;
                n++;
                break;
            }
        }
        return n;
    }
}
