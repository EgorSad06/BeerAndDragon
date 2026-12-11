using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Инвентарь уровня с темой (LevelUiTheme): на Tab справа выезжает «бумажка» уровня. Строит GameHUD вместо кожаной сумки.
//  - хотбар сверху экрана (1..9) -- в рамках предметов уровня, виден всегда;
//  - на бумажке две вкладки: ВЕЩИ (рюкзак) и КВЕСТЫ (журнал QuestLog, пока заглушка);
//  - предметы перетаскиваются мышью между любыми ячейками (и хотбаром): на чужой предмет -- обмен, на такой же -- в стопку;
//    клик по двум ячейкам -- тоже обмен; Shift+клик -- быстро в рюкзак / в хотбар; ПКМ -- использовать;
//  - под ячейками -- название и описание предмета под курсором;
//  - у окна Win7 (Lvl2) крестик в заголовке закрывает инвентарь.
public class InventoryPaper : MonoBehaviour, IInventorySlotHost
{
    public enum Tab { Items, Quests }

    private const float OpenTime = 0.3f, CloseTime = 0.18f, Margin = 36f, HotbarTop = 22f;

    private Inventory inventory;
    private LevelUiTheme theme;
    private QuestLog quests;
    private Font font;

    private RectTransform canvas, paper, questList;
    private Image dim, dragGhost;
    private GameObject itemsPage, questsPage;
    private Text tabItems, tabQuests, itemName, itemDescription, questSummary;
    private Image tabItemsLine, tabQuestsLine;
    private InventorySlotView[] slotViews;
    private float animTime = -10f;
    private bool shown;
    private int pickedSlot = -1;
    private int dragFrom = -1;

    public Tab CurrentTab { get; private set; } = Tab.Items;
    public RectTransform Paper => paper;
    public bool Visible => paper != null && paper.gameObject.activeSelf;

    public static InventoryPaper Create(RectTransform canvas, Inventory inventory, LevelUiTheme theme, Font font, QuestLog quests)
    {
        InventoryPaper p = canvas.gameObject.AddComponent<InventoryPaper>();
        p.canvas = canvas;
        p.inventory = inventory;
        p.theme = theme;
        p.font = font;
        p.quests = quests;
        p.Build();
        if (inventory != null)
        {
            inventory.Changed += p.RefreshSlots;
            inventory.OpenChanged += p.OnOpenChanged;
        }
        if (quests != null) quests.Changed += p.RefreshQuests;
        p.RefreshSlots();
        p.RefreshQuests();
        return p;
    }

    void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.Changed -= RefreshSlots;
            inventory.OpenChanged -= OnOpenChanged;
        }
        if (quests != null) quests.Changed -= RefreshQuests;
    }

    void Update() => Animate();

    public void ShowTab(Tab tab)
    {
        CurrentTab = tab;
        itemsPage.SetActive(tab == Tab.Items);
        questsPage.SetActive(tab == Tab.Quests);
        SetTabLook(tabItems, tabItemsLine, tab == Tab.Items);
        SetTabLook(tabQuests, tabQuestsLine, tab == Tab.Quests);
        pickedSlot = -1;
        ShowItemInfo(-1);
        RefreshSlots();
    }

    // ---------------- Build ----------------

    private void Build()
    {
        dim = NewImage("PaperDim", canvas, new Color(0f, 0f, 0f, 0f));
        Stretch(dim.rectTransform);
        dim.gameObject.SetActive(false);

        int hotbar = inventory != null ? inventory.HotbarSize : 0;
        int total = inventory != null ? inventory.Slots.Length : 0;
        slotViews = new InventorySlotView[total];

        BuildHotbar(hotbar);
        BuildPaper(hotbar, total);

        dragGhost = NewImage("DragGhost", canvas, new Color(1f, 1f, 1f, 0.85f));
        dragGhost.preserveAspect = true;
        dragGhost.rectTransform.sizeDelta = Vector2.one * theme.slotSize;
        dragGhost.gameObject.SetActive(false);

        ShowTab(Tab.Items);
        paper.gameObject.SetActive(false);
    }

    private void BuildHotbar(int hotbar)
    {
        if (hotbar <= 0) return;
        float step = theme.slotSize + theme.slotSpacing;
        float width = hotbar * step - theme.slotSpacing;

        RectTransform bar = NewRect("Hotbar", canvas);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = new Vector2(0f, -HotbarTop);
        bar.sizeDelta = new Vector2(width, theme.slotSize);

        Image back = NewImage("Back", bar, theme.hotbarBack);
        back.sprite = UISprites.Leather(Color.white, new Color(1f, 1f, 1f, 0.35f), 14, 5);
        back.type = Image.Type.Sliced;
        Stretch(back.rectTransform, -12f);

        for (int i = 0; i < hotbar; i++)
        {
            Vector2 pos = new Vector2(-width * 0.5f + i * step + theme.slotSize * 0.5f, -theme.slotSize * 0.5f);
            slotViews[i] = BuildSlot(bar, i, pos, (i + 1).ToString());
        }
    }

    private void BuildPaper(int hotbar, int total)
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

        // Вкладки
        const float tabH = 50f;
        tabItems = TabButton(content, "ВЕЩИ", 0f, out tabItemsLine, () => ShowTab(Tab.Items));
        tabQuests = TabButton(content, "КВЕСТЫ", 0.5f, out tabQuestsLine, () => ShowTab(Tab.Quests));
        Image rule = NewImage("Rule", content, theme.inkFaded);
        Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -tabH - 1f), new Vector2(0f, 2f));

        RectTransform pages = NewRect("Pages", content);
        Stretch(pages);
        pages.offsetMax = new Vector2(0f, -tabH - 14f);

        // ---- Вещи ----
        itemsPage = NewRect("Items", pages).gameObject;
        RectTransform items = (RectTransform)itemsPage.transform;
        Stretch(items);

        int cols = Mathf.Max(1, theme.columns);
        float step = theme.slotSize + theme.slotSpacing;
        float gridW = cols * step - theme.slotSpacing;
        int rows = Mathf.CeilToInt((total - hotbar) / (float)cols);
        for (int i = hotbar; i < total; i++)
        {
            int col = (i - hotbar) % cols, row = (i - hotbar) / cols;
            Vector2 pos = new Vector2(-gridW * 0.5f + col * step + theme.slotSize * 0.5f,
                                      -theme.itemFrameOutset - row * step - theme.slotSize * 0.5f);
            slotViews[i] = BuildSlot(items, i, pos, null);
        }
        float gridBottom = theme.itemFrameOutset * 2f + rows * step;

        itemName = NewText("ItemName", items, 26, TextAnchor.UpperLeft, theme.ink, false);
        itemName.fontStyle = FontStyle.Bold;
        itemName.horizontalOverflow = HorizontalWrapMode.Wrap;
        Place(itemName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -gridBottom - 22f), new Vector2(0f, 34f));
        itemDescription = NewText("ItemDescription", items, 19, TextAnchor.UpperLeft, theme.ink, false);
        itemDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
        itemDescription.lineSpacing = 0.95f;
        Place(itemDescription.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -gridBottom - 88f), new Vector2(0f, 90f));

        Text hint = NewText("Hint", items, 15, TextAnchor.LowerCenter, theme.inkFaded, false);
        hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        hint.text = "Перетащи предмет в другую ячейку или в хотбар.\nShift+клик -- быстро переложить.  ПКМ -- использовать.";
        Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 26f), new Vector2(0f, 52f));

        // ---- Квесты ----
        questsPage = NewRect("Quests", pages).gameObject;
        RectTransform qp = (RectTransform)questsPage.transform;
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

        Text stub = NewText("StubNote", qp, 15, TextAnchor.LowerCenter, theme.inkFaded, false);
        stub.text = "Журнал квестов пока заглушка";
        Place(stub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(0f, 24f));

    }

    private Text TabButton(RectTransform content, string label, float x, out Image underline, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = NewRect("Tab_" + label, content);
        rt.anchorMin = new Vector2(x, 1f);
        rt.anchorMax = new Vector2(x + 0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 50f);

        Image hit = rt.gameObject.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);
        Button b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(onClick);

        Text t = NewText("Label", rt, 26, TextAnchor.MiddleCenter, theme.ink, false);
        t.text = label;
        t.fontStyle = FontStyle.Bold;
        Stretch(t.rectTransform);

        underline = NewImage("Underline", rt, theme.accent);
        Place(underline.rectTransform, new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 3f), new Vector2(0f, 4f));
        return t;
    }

    private void SetTabLook(Text label, Image underline, bool active)
    {
        label.color = active ? theme.ink : theme.inkFaded;
        underline.enabled = active;
    }

    // Ячейка: подложка, подсветка (выбранное оружие / первый клик), иконка, рамка уровня, количество
    private InventorySlotView BuildSlot(RectTransform parent, int index, Vector2 pos, string key)
    {
        Image bg = NewImage("Slot" + index, parent, theme.slotBack);
        bg.sprite = UISprites.Leather(Color.white, new Color(1f, 1f, 1f, 0f), 12, 4, 64);
        bg.type = Image.Type.Sliced;
        bg.raycastTarget = true;
        RectTransform rt = bg.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = Vector2.one * theme.slotSize;

        Image highlight = NewImage("Highlight", rt, Color.clear);
        highlight.sprite = UISprites.Frame(5, 14);
        highlight.type = Image.Type.Sliced;
        Stretch(highlight.rectTransform, 2f);

        Image icon = NewImage("Icon", rt, Color.white);
        icon.preserveAspect = true;
        Stretch(icon.rectTransform, theme.iconInset);

        Image frame = NewImage("Frame", rt, Color.white);
        frame.sprite = theme.Load(theme.itemFrameSprite);
        frame.enabled = frame.sprite != null;
        Stretch(frame.rectTransform, -theme.itemFrameOutset);

        Text count = NewText("Count", rt, 20, TextAnchor.LowerRight, Color.white, true);
        Stretch(count.rectTransform, theme.iconInset * 0.6f);

        if (key != null)
        {
            Text keyText = NewText("Key", rt, 16, TextAnchor.UpperLeft, theme.hotbarKey, true);
            keyText.text = key;
            Stretch(keyText.rectTransform, theme.iconInset * 0.6f);
        }

        InventorySlotView view = bg.gameObject.AddComponent<InventorySlotView>();
        view.Init(this, index, icon, count, highlight);
        return view;
    }

    // ---------------- Show ----------------

    private Vector2 ShownPos => new Vector2(-Margin, -10f);
    private Vector2 HiddenPos => new Vector2(theme.paperSize.x + 80f, -10f);

    private void OnOpenChanged(bool open)
    {
        shown = open;
        animTime = Time.unscaledTime;
        pickedSlot = -1;
        dragFrom = -1;
        dragGhost.gameObject.SetActive(false);
        if (open)
        {
            paper.gameObject.SetActive(true);
            dim.gameObject.SetActive(true);
            RefreshQuests();
        }
        ShowItemInfo(-1);
        RefreshSlots();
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

    public void RefreshSlots()
    {
        if (slotViews == null || inventory == null) return;
        for (int i = 0; i < slotViews.Length; i++)
        {
            if (slotViews[i] == null) continue;
            InventorySlot s = inventory.Slots[i];
            Color hl = i == pickedSlot ? theme.picked
                     : i == inventory.SelectedHotbar ? theme.accent
                     : Color.clear;
            slotViews[i].Show(s.IsEmpty ? null : s.item.icon, s.IsEmpty || s.count <= 1 ? "" : s.count.ToString(), hl,
                s.IsEmpty ? "" : s.item.displayName);
        }
    }

    public void RefreshQuests()
    {
        if (questList == null) return;
        for (int i = questList.childCount - 1; i >= 0; i--)
            Destroy(questList.GetChild(i).gameObject);
        var visible = quests != null ? quests.Sorted(theme.style) : null;
        if (visible == null || visible.Count == 0)
        {
            questSummary.text = "Пока никаких дел.";
            return;
        }

        questSummary.text = $"Активные: {quests.CountWith(QuestStatus.Active, theme.style)}    выполнено: {quests.CountWith(QuestStatus.Completed, theme.style)}";
        foreach (Quest q in visible)
        {
            bool active = q.status == QuestStatus.Active;
            Color c = active ? theme.ink : theme.inkFaded;
            Text title = NewText("Quest_" + q.id, questList, 23, TextAnchor.UpperLeft, c, false);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.fontStyle = FontStyle.Bold;
            title.text = Mark(q.status) + "  " + q.title;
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

    private void ShowItemInfo(int index)
    {
        if (itemName == null) return;
        InventorySlot s = index >= 0 && inventory != null ? inventory.Slots[index] : null;
        if (s == null || s.IsEmpty)
        {
            itemName.text = "";
            itemDescription.text = "";
            return;
        }
        itemName.text = s.item.displayName;
        itemDescription.text = s.item.description;
    }

    // ---------------- IInventorySlotHost ----------------

    public void SlotClicked(int index, PointerEventData.InputButton button)
    {
        if (inventory == null || !inventory.IsOpen) return;

        if (button == PointerEventData.InputButton.Right)
        {
            inventory.Use(index);
            return;
        }
        if (button != PointerEventData.InputButton.Left) return;

        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            pickedSlot = -1;
            inventory.QuickMove(index);
        }
        else if (pickedSlot < 0)
        {
            if (!inventory.Slots[index].IsEmpty) pickedSlot = index;
        }
        else
        {
            int from = pickedSlot;
            pickedSlot = -1;
            inventory.Swap(from, index);
        }
        RefreshSlots();
    }

    public void SlotBeginDrag(int index, PointerEventData e)
    {
        if (inventory == null || !inventory.IsOpen || inventory.Slots[index].IsEmpty) return;
        dragFrom = index;
        pickedSlot = -1;
        dragGhost.sprite = inventory.Slots[index].item.icon;
        dragGhost.gameObject.SetActive(dragGhost.sprite != null);
        dragGhost.transform.SetAsLastSibling();
        dragGhost.rectTransform.position = e.position;
        RefreshSlots();
    }

    public void SlotDrag(PointerEventData e)
    {
        if (dragFrom >= 0) dragGhost.rectTransform.position = e.position;
    }

    public void SlotDrop(int index)
    {
        if (dragFrom < 0) return;
        int from = dragFrom;
        dragFrom = -1;
        inventory.Swap(from, index);
    }

    public void SlotEndDrag()
    {
        dragFrom = -1;
        dragGhost.gameObject.SetActive(false);
    }

    public void SlotHover(int index, bool enter)
    {
        if (inventory == null || !inventory.IsOpen) return;
        ShowItemInfo(enter ? index : -1);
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
