using System.Collections.Generic;
using UnityEngine;

// Взрыв-картинка (кадры из Assets/Game/Assets/Lvl3/Bridge/explosion_atlas.png, сетка 6x3, 17 кадров): спрайт всегда
// лицом к камере, проигрывается раз и исчезает. С ним -- вспышка света. Им же -- дульное пламя и дым пушек (tint).
public class ExplosionFx : MonoBehaviour
{
    public const int Columns = 6, Rows = 3, FrameCount = 17;

    private static readonly Dictionary<Texture2D, Sprite[]> cache = new Dictionary<Texture2D, Sprite[]>();

    private Sprite[] frames;
    private SpriteRenderer sr;
    private Light flash;
    private float fps, start, lightRange;
    private Camera facing;

    public static Sprite[] Frames(Texture2D atlas)
    {
        if (atlas == null) return null;
        if (cache.TryGetValue(atlas, out Sprite[] f) && f != null && f.Length > 0 && f[0] != null) return f;
        float w = atlas.width / (float)Columns, h = atlas.height / (float)Rows;
        f = new Sprite[FrameCount];
        for (int i = 0; i < FrameCount; i++)
        {
            int c = i % Columns, r = i / Columns;
            var rect = new Rect(c * w, atlas.height - (r + 1) * h, w, h);       // ряды -- сверху вниз
            f[i] = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.35f), h);   // высота кадра -- 1 м
            f[i].name = "explosion_" + i;
        }
        cache[atlas] = f;
        return f;
    }

    // size -- высота в метрах; camera -- к кому повёрнут (null -- основная камера); light -- 0, без вспышки
    public static ExplosionFx Spawn(Texture2D atlas, Vector3 at, float size, float framesPerSecond, Color tint, Camera camera = null, float light = 1f, int startFrame = 0)
    {
        Sprite[] f = Frames(atlas);
        if (f == null) return null;
        var go = new GameObject("ExplosionFx");
        go.transform.position = at;
        go.transform.localScale = Vector3.one * size;
        var fx = go.AddComponent<ExplosionFx>();
        fx.frames = f;
        fx.fps = framesPerSecond;
        fx.start = Time.time - startFrame / framesPerSecond;
        fx.facing = camera;
        fx.sr = go.AddComponent<SpriteRenderer>();
        fx.sr.sprite = f[Mathf.Clamp(startFrame, 0, f.Length - 1)];
        fx.sr.color = tint;
        fx.sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (light > 0f)
        {
            fx.flash = go.AddComponent<Light>();
            fx.flash.type = LightType.Point;
            fx.flash.color = new Color(1f, 0.7f, 0.35f);
            fx.lightRange = size * 3f * light;
            fx.flash.range = fx.lightRange;
            fx.flash.intensity = 6f * light;
        }
        fx.Face();
        return fx;
    }

    public int Frame => Mathf.FloorToInt((Time.time - start) * fps);

    void LateUpdate()
    {
        int i = Frame;
        if (i >= frames.Length)
        {
            Destroy(gameObject);
            return;
        }
        sr.sprite = frames[Mathf.Max(0, i)];
        if (flash != null)
        {
            float k = Mathf.Clamp01(1f - i / 7f);
            flash.intensity = 6f * k;
            flash.range = lightRange * (0.5f + 0.5f * k);
        }
        Face();
    }

    private void Face()
    {
        Camera c = facing != null ? facing : FurryEnemy.ViewCamera();
        if (c == null) return;
        Vector3 d = transform.position - c.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d.normalized);
    }
}
