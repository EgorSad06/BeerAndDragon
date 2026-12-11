using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Текстуры поверхностей из паков Screaming Brain Studios (CC0, Assets/Game/Assets/Textures/SBS, лицензия рядом)
// и развёртка «по коробке» для блоков из кубов: текстура ложится в метрах (tile метров на повтор) на каждую грань,
// не растягиваясь по вытянутым стенам и плитам.
public static class SurfaceTextures
{
    public const string Dir = "Assets/Game/Assets/Textures/SBS/";

    // Текстура пака по имени (concrete, wood_planks, ...): повтор, пиксельная фильтрация (PS1), с мипами
    public static Texture2D Get(string name) => Load(Dir + name + ".png");

    public static Texture2D Load(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        if (imp.wrapMode != TextureWrapMode.Repeat || imp.filterMode != FilterMode.Point || !imp.mipmapEnabled)
        {
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 0;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Материал URP Lit с текстурой (tint -- подкраска). Масштаб на материале 1: размер повтора задаёт развёртка.
    public static Material Lit(string path, Texture2D tex, Color tint, float smooth)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.SetTextureScale("_BaseMap", Vector2.one);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static readonly Dictionary<Vector4, Mesh> cache = new Dictionary<Vector4, Mesh>();

    // Куб go (стандартный примитив) получает свою сетку с развёрткой по граням: tile метров на повтор текстуры
    public static void BoxUv(GameObject go, float tile)
    {
        var mf = go.GetComponent<MeshFilter>();
        if (mf == null) return;
        Vector3 s = go.transform.lossyScale;
        var key = new Vector4(Round(s.x), Round(s.y), Round(s.z), tile);
        if (!cache.TryGetValue(key, out Mesh mesh) || mesh == null)
        {
            mesh = BoxMesh(new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)), tile);
            cache[key] = mesh;
        }
        mf.sharedMesh = mesh;
    }

    // Все кубы-потомки root с одним из материалов mats -- развёртка по коробке
    public static void BoxUvAll(Transform root, float tile, params Material[] mats)
    {
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (System.Array.IndexOf(mats, r.sharedMaterial) < 0) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.sharedMesh.name != "Cube" && !mf.sharedMesh.name.StartsWith("BoxUv")) continue;
            BoxUv(r.gameObject, tile);
        }
    }

    static float Round(float v) => Mathf.Round(v * 1000f) / 1000f;

    // Единичный куб (-0.5..0.5) с UV в метрах: size -- реальные размеры (масштаб объекта)
    public static Mesh BoxMesh(Vector3 size, float tile)
    {
        var verts = new List<Vector3>(24);
        var norms = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        var tris = new List<int>(36);
        Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 nr in n)
        {
            // оси грани: u -- горизонталь, v -- вверх (для пола/потолка -- по Z)
            Vector3 v = Mathf.Abs(nr.y) > 0.5f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(v, nr);
            int b = verts.Count;
            for (int i = 0; i < 4; i++)
            {
                float su = (i == 1 || i == 2) ? 0.5f : -0.5f, sv = i >= 2 ? 0.5f : -0.5f;
                Vector3 p = nr * 0.5f + u * su + v * sv;
                verts.Add(p);
                norms.Add(nr);
                float mu = Vector3.Scale(u, size).magnitude, mv = Vector3.Scale(v, size).magnitude;
                uvs.Add(new Vector2((su + 0.5f) * mu / tile, (sv + 0.5f) * mv / tile));
            }
            tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
        }
        var mesh = new Mesh { name = $"BoxUv {size.x:0.##}x{size.y:0.##}x{size.z:0.##}" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        // треугольники должны смотреть наружу (нормаль грани Unity -- cross(b - a, c - a)): иначе развернуть
        Vector3 fn = Vector3.Cross(verts[2] - verts[0], verts[1] - verts[0]);
        if (Vector3.Dot(fn, norms[0]) < 0f)
            for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}
