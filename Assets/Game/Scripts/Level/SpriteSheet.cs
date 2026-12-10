using UnityEngine;

// Покадровая анимация спрайта из листа: кадры columns x rows (слева направо, сверху вниз), frames кадров по кругу
// с частотой fps. Кадр выбирается сдвигом и масштабом текстуры (_BaseMap_ST) через MaterialPropertyBlock --
// материал общий, не копируется. Время -- реальное (в паузе и в разговоре анимация идёт); в редакторе -- кадр 0.
[ExecuteAlways]
[RequireComponent(typeof(Renderer))]
public class SpriteSheet : MonoBehaviour
{
    public int columns = 6;
    public int rows = 4;
    public int frames = 24;
    public float fps = 10f;

    private static readonly int StId = Shader.PropertyToID("_BaseMap_ST");
    private MaterialPropertyBlock block;
    private Renderer rend;
    private int shown = -1;

    public int Frame { get; private set; }

    // Сдвиг и масштаб текстуры для кадра f: (scaleX, scaleY, offsetX, offsetY)
    public static Vector4 FrameST(int f, int columns, int rows)
    {
        int c = f % columns, r = f / columns;
        float sx = 1f / columns, sy = 1f / rows;
        return new Vector4(sx, sy, c * sx, 1f - (r + 1) * sy);
    }

    public static int FrameAt(float time, float fps, int frames) =>
        frames <= 0 ? 0 : (int)Mathf.Repeat(Mathf.Floor(time * fps), frames);

    void OnEnable() => Show(0);

    void Update() => Show(Application.isPlaying ? FrameAt(Time.unscaledTime, fps, frames) : 0);

    public void Show(int f)
    {
        Frame = f;
        if (f == shown) return;
        if (rend == null) rend = GetComponent<Renderer>();
        if (block == null) block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetVector(StId, FrameST(f, Mathf.Max(1, columns), Mathf.Max(1, rows)));
        rend.SetPropertyBlock(block);
        shown = f;
    }
}
