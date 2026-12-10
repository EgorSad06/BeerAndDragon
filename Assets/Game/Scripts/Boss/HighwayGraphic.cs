using UnityEngine;
using UnityEngine.UI;

// Дорожка ритм-боя в перспективе: трапеция (внизу шире). Под ней -- чёрная подложка-градиент: вверху почти прозрачная,
// к линии удара темнеет почти до черноты (взрывы и Свинтус за ней не мешают видеть ноты), по краям -- мягкая тень.
// Каждая дорожка -- своя полоса (через одну чуть светлее), между ними -- светящиеся направляющие, по краям -- неон,
// у линии удара -- светлая полоса. Низ RectTransform -- ближний край, верх -- дальний (pivot снизу по центру).
public class HighwayGraphic : MaskableGraphic
{
    public float bottomWidth = 760f, topWidth = 280f;
    public float judgeY = 80f;
    public int lanes = 4;
    public Color fill = new Color(0f, 0f, 0.02f, 0.97f);         // у линии удара; к середине -- fillMid, вверху -- fillTop
    public Color fillMid = new Color(0f, 0f, 0.02f, 0.82f);      // (цвет считается в линейном пространстве: 0.8 на глаз --
    public Color fillTop = new Color(0f, 0f, 0.02f, 0.3f);       //  только наполовину темнее, поэтому альфа такая большая)
    public float midAt = 0.55f;
    public float shadow = 90f;                                    // мягкая тень по бокам, px
    public Color edge = new Color(1f, 0.25f, 0.85f, 0.95f);
    public Color divider = new Color(0.35f, 0.9f, 1f, 0.75f);
    public Color judge = new Color(1f, 1f, 1f, 0.9f);

    public float WidthAt(float y)
    {
        float h = rectTransform.rect.height;
        return Mathf.Lerp(bottomWidth, topWidth, h > 0f ? y / h : 0f);
    }

    public float LaneX(int lane, float y) => (lane - (lanes - 1) * 0.5f) * WidthAt(y) / lanes;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float h = rectTransform.rect.height;
        Color clear = new Color(0f, 0f, 0f, 0f);
        // тень по бокам (шире дорожки, к краю -- в ноль)
        foreach (float s in new[] { -1f, 1f })
        {
            float bi = s * bottomWidth * 0.5f, ti = s * topWidth * 0.5f;
            Color sb = new Color(0f, 0f, 0f, fill.a * 0.6f), st = new Color(0f, 0f, 0f, fillTop.a * 0.5f);
            QuadH(vh, bi, bi + s * shadow, 0f, ti, ti + s * shadow * 0.5f, h, sb, clear, st, clear);
        }
        // подложка: от низа до линии удара -- самая тёмная, выше -- светлеет к дальнему краю
        Quad(vh, -bottomWidth * 0.5f, bottomWidth * 0.5f, 0f, -WidthAt(judgeY) * 0.5f, WidthAt(judgeY) * 0.5f, judgeY, fill, fill);
        float ym = Mathf.Lerp(judgeY, h, midAt);
        Quad(vh, -WidthAt(judgeY) * 0.5f, WidthAt(judgeY) * 0.5f, judgeY, -WidthAt(ym) * 0.5f, WidthAt(ym) * 0.5f, ym, fill, fillMid);
        Quad(vh, -WidthAt(ym) * 0.5f, WidthAt(ym) * 0.5f, ym, -topWidth * 0.5f, topWidth * 0.5f, h, fillMid, fillTop);
        // полосы дорожек: через одну чуть светлее
        for (int i = 0; i < lanes; i += 2)
        {
            float a0 = i / (float)lanes - 0.5f, a1 = (i + 1) / (float)lanes - 0.5f;
            Color lb = new Color(1f, 1f, 1f, 0.045f), lt = new Color(1f, 1f, 1f, 0.01f);
            Quad(vh, a0 * bottomWidth, a1 * bottomWidth, 0f, a0 * topWidth, a1 * topWidth, h, lb, lt);
        }
        // края
        Line(vh, -bottomWidth * 0.5f, 0f, -topWidth * 0.5f, h, 6f, edge);
        Line(vh, bottomWidth * 0.5f, 0f, topWidth * 0.5f, h, 6f, edge);
        for (int i = 1; i < lanes; i++)
        {
            float k = i / (float)lanes - 0.5f;
            Line(vh, k * bottomWidth, 0f, k * topWidth, h, 3.5f, divider);
        }
        // линия удара
        float wj = WidthAt(judgeY) * 0.5f;
        Quad(vh, -wj, wj, judgeY - 3f, -wj, wj, judgeY + 3f, judge, judge);
        Quad(vh, -wj, wj, judgeY + 3f, -wj, wj, judgeY + 22f, new Color(judge.r, judge.g, judge.b, 0.25f), new Color(judge.r, judge.g, judge.b, 0f));
    }

    static void Quad(VertexHelper vh, float bl, float br, float yb, float tl, float tr, float yt, Color cb, Color ct)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(bl, yb), cb, Vector2.zero);
        vh.AddVert(new Vector3(br, yb), cb, Vector2.zero);
        vh.AddVert(new Vector3(tr, yt), ct, Vector2.zero);
        vh.AddVert(new Vector3(tl, yt), ct, Vector2.zero);
        vh.AddTriangle(i, i + 2, i + 1);
        vh.AddTriangle(i, i + 3, i + 2);
    }

    // Четырёхугольник с цветом в каждом углу: низ-левый, низ-правый, верх-левый, верх-правый
    static void QuadH(VertexHelper vh, float bl, float br, float yb, float tl, float tr, float yt, Color cbl, Color cbr, Color ctl, Color ctr)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(bl, yb), cbl, Vector2.zero);
        vh.AddVert(new Vector3(br, yb), cbr, Vector2.zero);
        vh.AddVert(new Vector3(tr, yt), ctr, Vector2.zero);
        vh.AddVert(new Vector3(tl, yt), ctl, Vector2.zero);
        vh.AddTriangle(i, i + 2, i + 1);
        vh.AddTriangle(i, i + 3, i + 2);
    }

    static void Line(VertexHelper vh, float x0, float y0, float x1, float y1, float w, Color c)
    {
        Color top = new Color(c.r, c.g, c.b, c.a * 0.3f);
        Quad(vh, x0 - w * 0.5f, x0 + w * 0.5f, y0, x1 - w * 0.25f, x1 + w * 0.25f, y1, c, top);
    }
}
