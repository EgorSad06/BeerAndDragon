using UnityEngine;
using UnityEngine.UI;

// Радужная надпись: каждая буква своего цвета, радуга бежит по буквам и буквы чуть покачиваются волной.
// Вешать на объект с Text (до Outline/Shadow -- обводка останется своего цвета). Время -- реальное (работает и на паузе).
[RequireComponent(typeof(Text))]
public class RainbowText : BaseMeshEffect
{
    public float speed = 0.35f;            // оборотов радуги в секунду
    public float spread = 0.11f;           // сдвиг цвета между соседними буквами
    [Range(0f, 1f)] public float saturation = 0.85f;
    public float wave = 0.08f;             // высота волны, доля размера шрифта
    public float waveSpeed = 4f;

    void Update()
    {
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        var text = graphic as Text;
        float size = text != null ? Mathf.Max(text.fontSize, text.cachedTextGenerator.fontSizeUsedForBestFit) : 40f;
        float t = Application.isPlaying ? Time.unscaledTime : 0f;
        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            int letter = i / 4;
            vh.PopulateUIVertex(ref v, i);
            Color c = Color.HSVToRGB(Mathf.Repeat(t * speed - letter * spread, 1f), saturation, 1f);
            c.a = v.color.a / 255f;
            v.color = c;
            v.position.y += Mathf.Sin(t * waveSpeed + letter * 0.7f) * wave * size;
            vh.SetUIVertex(v, i);
        }
    }
}
