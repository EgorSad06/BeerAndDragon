using UnityEngine;
using UnityEngine.UI;

// Журнал заданий на J: справа выезжает «бумажка» уровня (рамка и цвета -- из LevelUiTheme, у уровней без темы --
// лесная), на ней только задания (QuestLog, по сюжету их ведёт QuestDirector): активные сверху, выполненные и
// проваленные -- бледнее. Клик по активному заданию -- выбрать его (QuestTracker): к цели поведёт жёлтая мишура
// (QuestGuide), выбранное -- со стрелкой «»» и ярче; ещё клик -- снять. Инвентаря и хотбара больше нет: расходники -- в колесе на Tab (ItemWheel), оружие --
// в рамке слева сверху (WeaponFrame). Открыт журнал -- камера и оружие стоят, курсор виден (Inventory.SetOpen).
// У окна Win7 (Lvl2) крестик в заголовке закрывает журнал. Строит GameHUD.
public class InventoryPaper : MonoBehaviour
{
    private const float OpenTime = 0.3f, CloseTime = 0.18f, Margin = 36f;

    private Inventory inventory;
    private LevelUiTheme theme;
    private QuestLog quests;
    private LevelUiStyle level;
    private Font font;

    private RectTransform canvas, paper, questList;
    private Image dim;
    private Text questSummary;
    private float animTime = -10f;
    private bool shown;

    public RectTransform Paper => paper;
    public bool Visible => paper != null && paper.gameObject.activeSelf;
    public RectTransform QuestList => questList;

    // level -- чьи задания показывать (уровня и общие); Default -- только общие
    public static InventoryPaper Create(RectTransform canvas, Inventory inventory, LevelUiTheme theme, Font font, QuestLog quests,
        LevelUiStyle level)
    {
        InventoryPaper p = canvas.gameObject.AddComponent<InventoryPaper>();
        p.canvas = canvas;
        p.inventory = inventory;
        p.theme = theme;
        p.font = font;
        p.quests = quests;
        p.level = level;
        p.Build();
        if (inventory != null) inventory.OpenChanged += p.OnOpenChanged;
        if (quests != null) quests.Changed += p.RefreshQuests;
        QuestTracker.Changed += p.RefreshQuests;
        p.RefreshQuests();
        return p;
    }

    void OnDestroy()
    {
        if (inventory != null) inventory.OpenChanged -= OnOpenChanged;
        if (quests != null) quests.Changed -= RefreshQuests;
        QuestTracker.Changed -= RefreshQuests;
    }

    void Update() => Animate();

    // ---------------- Build ----------------

    private void Build()
    {
        dim = NewImage("PaperDim", canvas, new Color(0f, 0f, 0f, 0f));
        Stretch(dim.rectTransform);
        dim.gameObject.SetActive(false);
        BuildPaper();
        paper.gameObject.SetActive(false);
    }

    private void BuildPaper()
    {
        paper = NewRect("Paper", canvas);
        paper.anchorMin = paper.anchorMax = new Vector2(1f, 0.5f);
        paper.pivot = new Vector2(1f, 0.5f);
        paper.sizeDelta = theme.paperSize;
        paper.anchoredPosition = HiddenPos;

        // Фон (фольга) -- под рамкой, во внутренней части окна
        Sprite bgSprite = theme.Load(theme.paperBackground);
        if (bgSprite != null)
        {
            Image bg = NewImage("Background", paper, Color.white);
            bg.sprite = bgSprite;
            Inset(bg.rectTransform, theme.backgroundInsets);
            bg.raycastTarget = true;
        }

        Image frame = NewImage("Frame", paper, Color.white);
        frame.sprite = theme.Load(theme.paperSprite);
        if (frame.sprite == null) frame.color = new Color(0.93f, 0.9f, 0.8f);
        frame.type = theme.paperSliced ? Image.Type.Sliced : Image.Type.Simple;
        frame.raycastTarget = bgSprite == null;           // клики по бумажке не уходят дальше
        Stretch(frame.rectTransform);

        if (theme.hasCloseButton)
        {
            Text title = NewText("WindowTitle", paper, 20, TextAnchor.MiddleLeft, Color.black, false);
            title.text = theme.paperTitle;
            RectTransform tr = title.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f);
            tr.pivot = new Vector2(0f, 0.5f);
            tr.anchoredPosition = new Vector2(48f, -26f);
            tr.sizeDelta = new Vector2(300f, 30f);

            Image close = NewImage("Close", paper, new Color(1f, 1f, 1f, 0f));
            close.raycastTarget = true;
            RectTransform cr = close.rectTransform;
            cr.anchorMin = cr.anchorMax = Vector2.one;
            cr.pivot = new Vector2(0.5f, 0.5f);
            cr.anchoredPosition = theme.closeButtonCenter;
            cr.sizeDelta = theme.closeButtonSize;
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => inventory?.SetOpen(false));
        }

        if (theme.contentBack.a > 0f)
        {
            Image back = NewImage("ContentBack", paper, theme.contentBack);
            back.sprite = UISprites.Leather(Color.white, new Color(1f, 1f, 1f, 0f), 14, 4, 64);
            back.type = Image.Type.Sliced;
            Inset(back.rectTransform, theme.contentInsets - new Vector4(14f, 12f, 14f, 6f));
        }

        RectTransform content = NewRect("Content", paper);
        Inset(content, theme.contentInsets);

        // Заголовок
        const float headH = 50f;
        Text head = NewText("Title", content, 28, TextAnchor.MiddleCenter, theme.ink, false);
        head.text = "ЗАДАНИЯ";
        head.fontStyle = FontStyle.Bold;
        Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -headH * 0.5f), new Vector2(0f, headH));
        Image rule = NewImage("Rule", content, theme.inkFaded);
        Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -headH - 1f), new Vector2(0f, 2f));

        RectTransform pages = NewRect("Pages", content);
        Stretch(pages);
        pages.offsetMax = new Vector2(0f, -headH - 14f);

        // ---- Квесты ----
        RectTransform qp = NewRect("Quests", pages);
        Stretch(qp);

        questSummary = NewText("Summary", qp, 17, TextAnchor.MiddleLeft, theme.inkFaded, false);
        Place(questSummary.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -14f), new Vector2(0f, 28f));

        questList = NewRect("List", qp);
        questList.anchorMin = new Vector2(0f, 1f);
        questList.anchorMax = new Vector2(1f, 1f);
        questList.pivot = new Vector2(0.5f, 1f);
        questList.anchoredPosition = new Vector2(0f, -40f);
        questList.sizeDelta = new Vector2(0f, 0f);
        VerticalLayoutGroup layout = questList.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.spacing = 4f;
        questList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Text hint = NewText("Hint", qp, 15, TextAnchor.LowerCenter, theme.inkFaded, false);
        hint.text = "J -- закрыть";
        KeyText.Attach(hint).iconScale = 2.2f;
        Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(0f, 24f));

    }

    // ---------------- Show ----------------

    private Vector2 ShownPos => new Vector2(-Margin, -10f);
    private Vector2 HiddenPos => new Vector2(theme.paperSize.x + 80f, -10f);

    private void OnOpenChanged(bool open)
    {
        shown = open;
        animTime = Time.unscaledTime;
        if (open)
        {
            paper.gameObject.SetActive(true);
            dim.gameObject.SetActive(true);
            RefreshQuests();
        }
    }

    // Бумажка выезжает справа с пружинкой и чуть повёрнутой, уезжает -- быстрее
    private void Animate()
    {
        if (paper == null || !paper.gameObject.activeSelf) return;
        float t = Mathf.Clamp01((Time.unscaledTime - animTime) / (shown ? OpenTime : CloseTime));
        float k;
        if (shown)
        {
            const float c1 = 1.4f, c3 = c1 + 1f;
            k = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);   // easeOutBack
        }
        else k = 1f - t * t;
        paper.anchoredPosition = Vector2.LerpUnclamped(HiddenPos, ShownPos, k);
        paper.localRotation = Quaternion.Euler(0f, 0f, (1f - Mathf.Clamp01(k)) * -6f);
        dim.color = new Color(0f, 0f, 0f, 0.35f * Mathf.Clamp01(k));

        if (!shown && t >= 1f)
        {
            paper.gameObject.SetActive(false);
            dim.gameObject.SetActive(false);
        }
    }

    public void RefreshQuests()
    {
        if (questList == null) return;
        for (int i = questList.childCount - 1; i >= 0; i--)
            Destroy(questList.GetChild(i).gameObject);
        var visible = quests != null ? quests.Sorted(level) : null;
        if (visible == null || visible.Count == 0)
        {
            questSummary.text = "Пока никаких дел.";
            return;
        }

        questSummary.text = $"Активные: {quests.CountWith(QuestStatus.Active, level)}    выполнено: {quests.CountWith(QuestStatus.Completed, level)}" +
                            "    клик -- путь";
        foreach (Quest q in visible)
        {
            bool active = q.status == QuestStatus.Active;
            Color c = active ? theme.ink : theme.inkFaded;
            Text title = NewText("Quest_" + q.id, questList, 23, TextAnchor.UpperLeft, c, false);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.fontStyle = FontStyle.Bold;
            bool tracked = QuestTracker.IsTracked(q.id);
            title.text = (tracked ? "» " : Mark(q.status) + "  ") + q.title;
            if (tracked) title.color = new Color(0.78f, 0.52f, 0.02f);
            // клик по активному заданию -- мишура к его цели (QuestGuide), ещё клик -- убрать
            if (active && QuestBook.Find(q.id) != null)
            {
                title.raycastTarget = true;
                Button b = title.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                string id = q.id;
                b.onClick.AddListener(() => QuestTracker.Toggle(id));
            }
            // описание -- с отступом под названием (отступ держит своя группа, чтобы перенос строк шёл ровно)
            RectTransform descBox = NewRect("DescBox_" + q.id, questList);
            VerticalLayoutGroup pad = descBox.gameObject.AddComponent<VerticalLayoutGroup>();
            pad.padding = new RectOffset(26, 0, 0, 10);
            pad.childControlWidth = pad.childControlHeight = true;
            pad.childForceExpandWidth = true;
            pad.childForceExpandHeight = false;
            Text desc = NewText("Desc_" + q.id, descBox, 18, TextAnchor.UpperLeft, c, false);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            desc.text = q.description;
            KeyText.Attach(desc).iconScale = 2.2f;                 // кнопки в тексте задания -- картинками (мельче: лист не резиновый)
        }
    }

    public static string Mark(QuestStatus status)
    {
        switch (status)
        {
            case QuestStatus.Completed: return "√";
            case QuestStatus.Failed: return "×";
            default: return "•";
        }
    }

    // ---------------- UI helpers ----------------

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        Image img = NewRect(name, parent).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text NewText(string name, Transform parent, int size, TextAnchor align, Color color, bool outline)
    {
        Text t = NewRect(name, parent).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (outline) t.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        return t;
    }

    private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    // insets: left, bottom, right, top
    private static void Inset(RectTransform rt, Vector4 insets)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(insets.x, insets.y);
        rt.offsetMax = new Vector2(-insets.z, -insets.w);
    }
}
