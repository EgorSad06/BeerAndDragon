using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// Картинки кнопок прямо в тексте подсказок (во всей игре): «[E] Поговорить», «E -- взять снаряд», «(Ctrl)»,
// «ПРОБЕЛ», «ЛКМ», «колесо мыши» и т.п. -- вместо букв рисуется бумажная клавиша (Resources/UI/Hud/Keys,
// tools/sprites/key_glyphs.py). KeyGlyphs режет строку на куски «текст / кнопка», KeyText -- на обычном Text: свой
// меш текста гасит и раскладывает куски сам (слова -- отдельные Text, кнопки -- Image), с переносом строк и
// выравниванием исходного Text. Текст без кнопок рисуется как обычно. Подключить: KeyText.Attach(text).
// Клавиши переназначаются (KeyBindings, страница CONTROLS): «E», «ПРОБЕЛ», «ЛКМ», «Ctrl»... в тексте -- это клавиши
// по умолчанию, рисуется та, что назначена сейчас (KeyBindings.Map). Где клавиши свои и не переназначаются (ритм Свинтуса
// на D F J K) -- KeyText.fixedKeys.
public static class KeyGlyphs
{
    public const string Folder = "UI/Hud/Keys/";

    public struct Part
    {
        public string text;      // кусок текста (если key == null)
        public string key;       // имя картинки кнопки
    }

    // как кнопка может быть написана -> имя картинки
    private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
    {
        { "e", "e" }, { "f", "f" }, { "q", "q" }, { "r", "r" }, { "t", "t" }, { "j", "j" }, { "v", "v" }, { "z", "z" }, { "x", "x" },
        { "d", "d" }, { "k", "k" }, { "w", "w" }, { "a", "a" }, { "s", "s" },
        { "tab", "tab" }, { "esc", "esc" }, { "shift", "shift" }, { "ctrl", "ctrl" }, { "enter", "enter" },
        { "space", "space" }, { "пробел", "space" }, { "лкм", "mouse_l" }, { "пкм", "mouse_r" },
        { "колесо мыши", "mouse_wheel" }, { "колесом мыши", "mouse_wheel" },
    };

    private const string Word = @"E|F|Q|R|T|J|V|Z|X|D|K|W|A|S|Tab|TAB|Esc|ESC|Shift|SHIFT|Ctrl|CTRL|Enter|Space|SPACE|Пробел|ПРОБЕЛ|пробел|ЛКМ|ПКМ|[Кк]олесо мыши|[Кк]олесом мыши";
    private static readonly Regex Token = new Regex(
        @"\[(?<k>" + Word + @")\]|\((?<k>" + Word + @")\)|(?<![\p{L}\p{N}_])(?<k>" + Word + @")(?![\p{L}\p{N}_])", RegexOptions.Compiled);
    private static readonly Regex LeadDash = new Regex(@"^\s*(--|—|–|-)\s*", RegexOptions.Compiled);

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // картинка -> клавиша по умолчанию (для подмены на назначенную)
    private static readonly Dictionary<string, KeyCode> Codes = new Dictionary<string, KeyCode>
    {
        { "e", KeyCode.E }, { "f", KeyCode.F }, { "q", KeyCode.Q }, { "r", KeyCode.R }, { "t", KeyCode.T }, { "j", KeyCode.J },
        { "v", KeyCode.V }, { "z", KeyCode.Z }, { "x", KeyCode.X }, { "d", KeyCode.D }, { "k", KeyCode.K }, { "w", KeyCode.W },
        { "a", KeyCode.A }, { "s", KeyCode.S }, { "tab", KeyCode.Tab }, { "shift", KeyCode.LeftShift }, { "ctrl", KeyCode.LeftControl },
        { "space", KeyCode.Space }, { "mouse_l", KeyCode.Mouse0 }, { "mouse_r", KeyCode.Mouse1 },
    };

    // Какая картинка у кнопки, написанной в тексте как glyph (клавиша по умолчанию), -- с учётом переназначения.
    // Картинки нет -- null, а text -- имя клавиши словами.
    public static string Current(string glyph, out string text)
    {
        text = null;
        if (!Codes.TryGetValue(glyph, out KeyCode def)) return glyph;
        KeyCode now = KeyBindings.Map(def);
        if (now == def) return glyph;
        string g = KeyBindings.Glyph(now);
        if (g != null && Sprite(g) != null) return g;
        text = "[" + KeyBindings.Name(now) + "]";
        return null;
    }

    public static bool HasKey(string s) => !string.IsNullOrEmpty(s) && Token.IsMatch(s);

    // Строка -> куски. Кнопка в начале строки с тире после неё («E -- взять снаряд», «[E] - взять») -- тире убирается.
    public static List<Part> Split(string s) => Split(s, true);

    // remap = false -- кнопки как написаны (без переназначения)
    public static List<Part> Split(string s, bool remap)
    {
        var parts = new List<Part>();
        if (string.IsNullOrEmpty(s)) return parts;
        int at = 0;
        foreach (Match m in Token.Matches(s))
        {
            if (!Names.TryGetValue(m.Groups["k"].Value.ToLowerInvariant(), out string key)) continue;
            if (m.Index > at) parts.Add(new Part { text = s.Substring(at, m.Index - at) });
            bool lineStart = m.Index == 0 || s.Substring(0, m.Index).TrimEnd(' ', '\t').EndsWith("\n") || s.Substring(0, m.Index).Trim().Length == 0;
            string word = null;
            if (remap) key = Current(key, out word);
            parts.Add(key != null ? new Part { key = key } : new Part { text = word });
            at = m.Index + m.Length;
            if (lineStart)
            {
                Match d = LeadDash.Match(s.Substring(at));
                if (d.Success && d.Length > 0 && d.Value.Trim().Length > 0)
                {
                    at += d.Length;
                    parts.Add(new Part { text = " " });
                }
            }
        }
        if (at < s.Length) parts.Add(new Part { text = s.Substring(at) });
        return parts;
    }

    public static Sprite Sprite(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (cache.TryGetValue(key, out Sprite sp) && sp != null) return sp;
        sp = Resources.Load<Sprite>(Folder + key);
        if (sp == null)
        {
            var tex = Resources.Load<Texture2D>(Folder + key);
            if (tex != null) sp = UnityEngine.Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        cache[key] = sp;
        return sp;
    }
}

[RequireComponent(typeof(Text))]
public class KeyText : BaseMeshEffect, ILayoutElement
{
    public float iconScale = 3.8f;            // высота кнопки -- в высотах строки
    public bool fixedKeys;                    // клавиши как написаны -- не подменять на назначенные (KeyBindings)

    public bool HasKeys { get; private set; }
    public int Icons { get; private set; }    // сколько кнопок сейчас нарисовано
    public string Plain { get; private set; } // что написано словами (без кнопок), для проверок

    private Text source;
    private string built;
    private Vector2 builtSize;
    private int builtFont;
    private readonly List<Text> runs = new List<Text>();
    private readonly List<Image> icons = new List<Image>();
    private bool building;
    private float height = -1f;               // сколько по высоте занимают строки с кнопками (для раскладок)

    // в раскладках (журнал заданий) высота -- с учётом кнопок, они выше строки
    public float minWidth => -1f;
    public float preferredWidth => -1f;
    public float flexibleWidth => -1f;
    public float minHeight => -1f;
    public float preferredHeight => HasKeys ? height : -1f;
    public float flexibleHeight => -1f;
    public int layoutPriority => HasKeys ? 2 : -1;
    public void CalculateLayoutInputHorizontal() { }
    public void CalculateLayoutInputVertical() { }

    public static KeyText Attach(Text t)
    {
        if (t == null) return null;
        var k = t.GetComponent<KeyText>();
        if (k == null) k = t.gameObject.AddComponent<KeyText>();
        return k;
    }

    private Text Source => source != null ? source : (source = GetComponent<Text>());

    // свой меш текста гасим, если в нём есть кнопки (рисуют дочерние куски)
    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || building) return;
        // гасим, если в тексте есть кнопки -- кроме случая, когда уже разложили и картинок не вышло (клавиша без картинки)
        if (KeyGlyphs.HasKey(Source.text) && !(built == Source.text && !HasKeys)) vh.Clear();
    }

    void LateUpdate()
    {
        Text t = Source;
        if (t == null) return;
        Rect r = t.rectTransform.rect;
        if (t.text != built || r.size != builtSize || t.fontSize != builtFont) Rebuild();
        if (!HasKeys) return;
        bool show = t.enabled;
        Color c = t.color;
        foreach (Text run in runs)
            if (run.gameObject.activeSelf)
            {
                run.enabled = show;
                run.color = c;
            }
        foreach (Image im in icons)
            if (im.gameObject.activeSelf)
            {
                im.enabled = show;
                im.color = new Color(1f, 1f, 1f, c.a);
            }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        KeyBindings.Changed += Rebound;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        KeyBindings.Changed -= Rebound;
        built = null;                         // включат -- разложим заново
    }

    // переназначили клавиши -- разложить заново
    private void Rebound()
    {
        built = null;
        if (Source != null) Source.SetVerticesDirty();
    }

    // Разложить куски: слова одной строки подряд -- один Text, кнопки -- Image; перенос по ширине, как у Text
    public void Rebuild()
    {
        Text t = Source;
        built = t.text;
        builtSize = t.rectTransform.rect.size;
        builtFont = t.fontSize;
        List<KeyGlyphs.Part> parts = KeyGlyphs.Split(built, !fixedKeys);
        // раскладываем сами, если есть картинки или клавиша подменилась словом (картинки у неё нет)
        bool any = parts.Exists(p => p.key != null) || string.Concat(parts.ConvertAll(p => p.text)) != built;
        Icons = 0;
        Plain = built;
        if (!any)
        {
            if (HasKeys) { HasKeys = false; t.SetVerticesDirty(); LayoutRebuilder.MarkLayoutForRebuild(t.rectTransform); }
            foreach (Text run in runs) run.gameObject.SetActive(false);
            foreach (Image im in icons) im.gameObject.SetActive(false);
            return;
        }
        if (!HasKeys) { HasKeys = true; t.SetVerticesDirty(); }

        int size = t.resizeTextForBestFit && t.cachedTextGenerator.fontSizeUsedForBestFit > 0 ? t.cachedTextGenerator.fontSizeUsedForBestFit : t.fontSize;
        TextGenerationSettings set = t.GetGenerationSettings(Vector2.zero);
        set.fontSize = size;                               // масштаб канваса -- в set.scaleFactor (как у Text.preferredWidth)
        set.resizeTextForBestFit = false;
        set.horizontalOverflow = HorizontalWrapMode.Overflow;
        set.verticalOverflow = VerticalWrapMode.Overflow;
        TextGenerator gen = t.cachedTextGeneratorForLayout;
        float ppu = Mathf.Max(0.0001f, t.pixelsPerUnit);
        float Width(string s) => gen.GetPreferredWidth(s, set) / ppu;
        float lineH = gen.GetPreferredHeight("Ag", set) / ppu;
        float iconH = lineH * iconScale, gap = lineH * 0.12f;

        // куски -> слова / кнопки / переносы
        var items = new List<(string word, string key, bool br, float w)>();
        var plain = new System.Text.StringBuilder();
        foreach (KeyGlyphs.Part p in parts)
        {
            if (p.key != null)
            {
                Sprite sp = KeyGlyphs.Sprite(p.key);
                float aspect = sp != null ? sp.rect.width / Mathf.Max(1f, sp.rect.height) : 1.3f;
                items.Add((null, p.key, false, iconH * aspect + gap * 2f));
                continue;
            }
            plain.Append(p.text);
            string[] lines = p.text.Split('\n');
            for (int li = 0; li < lines.Length; li++)
            {
                if (li > 0) items.Add((null, null, true, 0f));
                foreach (Match m in Regex.Matches(lines[li], @"\S+\s*|\s+"))
                    items.Add((m.Value, null, false, Width(m.Value)));
            }
        }
        Plain = plain.ToString();

        // перенос по строкам
        Rect rect = t.rectTransform.rect;
        float maxW = t.horizontalOverflow == HorizontalWrapMode.Wrap ? rect.width : float.MaxValue;
        var rows = new List<List<int>> { new List<int>() };
        float x = 0f;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].br) { rows.Add(new List<int>()); x = 0f; continue; }
            if (x + items[i].w > maxW + 0.5f && rows[rows.Count - 1].Count > 0)
            {
                rows.Add(new List<int>());
                x = 0f;
                if (items[i].key == null && items[i].word.Trim().Length == 0) continue;   // пробел в начале строки
            }
            rows[rows.Count - 1].Add(i);
            x += items[i].w;
        }
        var rowH = new List<float>();
        float total = 0f;
        foreach (List<int> row in rows)
        {
            bool hasIcon = row.Exists(i => items[i].key != null);
            float h = Mathf.Max(lineH * t.lineSpacing, hasIcon ? iconH * 1.02f : 0f);
            rowH.Add(h);
            total += h;
        }

        TextAnchor a = t.alignment;
        int col = (int)a % 3, line = (int)a / 3;                 // 0 -- лево/верх, 1 -- центр, 2 -- право/низ
        float y = line == 0 ? rect.yMax : line == 1 ? rect.center.y + total * 0.5f : rect.yMin + total;
        int runN = 0, iconN = 0;
        building = true;
        for (int ri = 0; ri < rows.Count; ri++)
        {
            List<int> row = rows[ri];
            float rowW = 0f;
            for (int k = 0; k < row.Count; k++) rowW += items[row[k]].w;
            if (row.Count > 0 && items[row[row.Count - 1]].key == null)
                rowW -= items[row[row.Count - 1]].w - Width(items[row[row.Count - 1]].word.TrimEnd());   // хвостовой пробел
            float cx = col == 0 ? rect.xMin : col == 1 ? rect.center.x - rowW * 0.5f : rect.xMax - rowW;
            float cy = y - rowH[ri] * 0.5f;
            var sb = new System.Text.StringBuilder();
            float runX = cx, runW = 0f;
            void Flush()
            {
                if (sb.Length == 0) return;
                PlaceRun(runN++, sb.ToString(), new Vector2(runX, cy), runW, lineH, size, rect);
                sb.Clear();
            }
            foreach (int i in row)
            {
                if (items[i].key != null)
                {
                    Flush();
                    PlaceIcon(iconN++, items[i].key, new Vector2(cx + gap, cy), items[i].w - gap * 2f, iconH, rect);
                    cx += items[i].w;
                    runX = cx;
                    runW = 0f;
                    continue;
                }
                if (sb.Length == 0) { runX = cx; runW = 0f; }
                sb.Append(items[i].word);
                cx += items[i].w;
                runW += items[i].w;
            }
            Flush();
            y -= rowH[ri];
        }
        building = false;
        for (int i = runN; i < runs.Count; i++) runs[i].gameObject.SetActive(false);
        for (int i = iconN; i < icons.Count; i++) icons[i].gameObject.SetActive(false);
        Icons = iconN;
        if (Mathf.Abs(total - height) > 0.5f)
        {
            height = total;
            LayoutRebuilder.MarkLayoutForRebuild(t.rectTransform);
        }
    }

    private void PlaceRun(int n, string s, Vector2 left, float w, float lineH, int size, Rect rect)
    {
        Text t = Source;
        if (n >= runs.Count)
        {
            var go = new GameObject("KeyRun", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var run = go.AddComponent<Text>();
            run.raycastTarget = false;
            foreach (Shadow fx in GetComponents<Shadow>())          // обводка и тень -- как у исходного текста
            {
                Shadow copy = fx is Outline ? go.AddComponent<Outline>() : go.AddComponent<Shadow>();
                copy.effectColor = fx.effectColor;
                copy.effectDistance = fx.effectDistance;
                copy.useGraphicAlpha = fx.useGraphicAlpha;
            }
            runs.Add(run);
        }
        Text r = runs[n];
        r.gameObject.SetActive(true);
        r.font = t.font;
        r.fontSize = size;
        r.fontStyle = t.fontStyle;
        r.supportRichText = t.supportRichText;
        r.material = t.material;
        r.color = t.color;
        r.alignment = TextAnchor.MiddleLeft;
        r.horizontalOverflow = HorizontalWrapMode.Overflow;
        r.verticalOverflow = VerticalWrapMode.Overflow;
        r.text = s;
        Place(r.rectTransform, left, new Vector2(w + 4f, lineH * 1.3f), rect);
    }

    private void PlaceIcon(int n, string key, Vector2 left, float w, float h, Rect rect)
    {
        if (n >= icons.Count)
        {
            var go = new GameObject("KeyIcon", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var im = go.AddComponent<Image>();
            im.raycastTarget = false;
            im.preserveAspect = true;
            icons.Add(im);
        }
        Image i = icons[n];
        i.gameObject.SetActive(true);
        i.gameObject.name = "KeyIcon_" + key;
        i.sprite = KeyGlyphs.Sprite(key);
        Place(i.rectTransform, left, new Vector2(w, h), rect);
    }

    // левый край по середине строки (в координатах прямоугольника исходного Text) -> якорь по центру родителя
    private static void Place(RectTransform rt, Vector2 left, Vector2 size, Rect parent)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = left - parent.center;
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;
    }
}
