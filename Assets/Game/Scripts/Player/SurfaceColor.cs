using System.Collections.Generic;
using UnityEngine;

// Цвет поверхности в точке попадания луча -- для пыли от удара о землю (PlayerSlam).
//  - цвет материала (_BaseColor / _Color), умноженный на цвет текстуры (_BaseMap / mainTexture);
//  - текстура читаемая и луч попал в MeshCollider -- берём пиксель под точкой (с тайлингом материала);
//    иначе -- средний цвет текстуры (уменьшаем её на GPU до 8x8 и усредняем, результат кешируется);
//  - у меша несколько материалов -- выбираем тот, на чей треугольник попали.
// Не получилось (нет рендерера, нет графики в headless) -- fallback.
public static class SurfaceColor
{
    private static readonly Dictionary<Texture, Color> averages = new Dictionary<Texture, Color>();

    public static Color Sample(RaycastHit hit, Color fallback)
    {
        if (hit.collider == null) return fallback;
        Renderer r = hit.collider.GetComponent<Renderer>();
        if (r == null) r = hit.collider.GetComponentInParent<Renderer>();
        if (r == null) return fallback;
        Material m = MaterialAt(r, hit);
        if (m == null) return fallback;
        Color c = Tint(m) * TextureColor(m, hit);
        c.a = 1f;
        return c;
    }

    // Цвет материала без текстуры
    public static Color Tint(Material m)
    {
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }

    // Пыль из цвета поверхности: светлее и чуть серее -- на тёмном полу её тоже видно
    public static Color Dust(Color surface)
    {
        Color c = Color.Lerp(surface, new Color(0.86f, 0.83f, 0.78f), 0.3f);
        c.a = 1f;
        return c;
    }

    private static Material MaterialAt(Renderer r, RaycastHit hit)
    {
        Material[] mats = r.sharedMaterials;
        if (mats == null || mats.Length == 0) return null;
        if (mats.Length > 1 && hit.collider is MeshCollider mc && mc.sharedMesh != null && hit.triangleIndex >= 0)
        {
            Mesh mesh = mc.sharedMesh;
            int index = hit.triangleIndex * 3;
            for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
            {
                UnityEngine.Rendering.SubMeshDescriptor sub = mesh.GetSubMesh(i);
                if (index >= sub.indexStart && index < sub.indexStart + sub.indexCount) return mats[i];
            }
        }
        return mats[0];
    }

    private static Color TextureColor(Material m, RaycastHit hit)
    {
        string prop = m.HasProperty("_BaseMap") ? "_BaseMap" : (m.HasProperty("_MainTex") ? "_MainTex" : null);
        if (prop == null) return Color.white;
        Texture tex = m.GetTexture(prop);
        if (tex == null) return Color.white;

        if (tex is Texture2D t2 && t2.isReadable && hit.collider is MeshCollider)
        {
            Vector2 uv = Vector2.Scale(hit.textureCoord, m.GetTextureScale(prop)) + m.GetTextureOffset(prop);
            return t2.GetPixelBilinear(uv.x, uv.y);
        }
        return Average(tex);
    }

    private static Color Average(Texture tex)
    {
        if (averages.TryGetValue(tex, out Color cached)) return cached;
        Color result = Color.white;
        RenderTexture rt = null;
        RenderTexture prev = RenderTexture.active;
        Texture2D read = null;
        try
        {
            const int n = 8;
            rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            read = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            read.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            read.Apply();
            Color sum = Color.black;
            foreach (Color p in read.GetPixels()) sum += p;
            result = sum / (n * n);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) result = result.gamma;   // как цвета материалов
        }
        catch (System.Exception)
        {
            result = Color.white;   // нет графики (headless) -- только цвет материала
        }
        finally
        {
            RenderTexture.active = prev;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
            if (read != null) Object.Destroy(read);
        }
        result.a = 1f;
        averages[tex] = result;
        return result;
    }
}
