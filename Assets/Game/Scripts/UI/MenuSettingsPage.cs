using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Страница SETTINGS главного меню и паузы: строки «название -- ползунок -- значение» на большой рамке с руками
// (та же картинка, что у кнопок, растянута по 9-slice -- руки в углах не тянутся).
// Значения сразу пишутся в GameSettings (PlayerPrefs) и действуют в игре. Строят MainMenu и PauseMenu.
// CONTROLS -- вторая панель на том же месте: чувствительность и инверсия мыши и клавиши всех действий (KeyBindings):
// щёлкнул по клавише -- «...», нажал новую (или кнопку мыши) -- назначена; занятая другим действием -- меняются
// местами; Esc -- отмена (меню спрашивают HandleEscape, прежде чем закрыться). RESET KEYS -- всё по умолчанию.
public class MenuSettingsPage : MonoBehaviour
{
    private Font font;
    private Color textColor, hoverColor;
    private Action refresh;
    private bool fullscreen;

    private GameObject settingsPanel, controlsPanel;
    private KeyBindings.Act? capturing;              // ждём новую клавишу для этого действия
    private int captureFrom;                         // с какого кадра ловить (щелчок, открывший ожидание, -- не в счёт)
    private float captureEndedAt = -10f;
    private Text note;
    private RectTransform backdrop;                  // подложка темы под панелью (фольга на Lvl2) -- шире вместе с CONTROLS
    private Vector2 backdropSize;
    private const float ControlsWidth = 1000f, SettingsWidth = 680f;
    private static readonly List<MenuSettingsPage> pages = new List<MenuSettingsPage>();

    public bool ControlsOpen => controlsPanel != null && controlsPanel.activeSelf;
    public KeyBindings.Act? Capturing => capturing;

    private static readonly Color Track = new Color(0.2f, 0.17f, 0.17f, 0.55f);
    private static readonly Color Fill = new Color(0.5f, 0.07f, 0.1f);
    private static readonly Color Handle = new Color(0.12f, 0.1f, 0.1f);

    private const float LabelX = -300f, SliderX = 95f, SliderW = 200f, ValueX = 270f;

    public static MenuSettingsPage Build(Transform page, Font font, Sprite panelSprite, Vector2 pos, Color textColor, Color hoverColor)
    {
        MenuSettingsPage p = page.gameObject.AddComponent<MenuSettingsPage>();
        p.font = font;
        p.textColor = textColor;
        p.hoverColor = hoverColor;
        p.BuildPanel(page, panelSprite, pos);
        p.refresh?.Invoke();
        return p;
    }

    void Awake() => pages.Add(this);
    void OnDestroy() => pages.Remove(this);

    void OnEnable()
    {
        fullscreen = Screen.fullScreen;
        refresh?.Invoke();
    }

    // Esc в меню: сначала отменяет ожидание клавиши, потом закрывает CONTROLS. true -- Esc съеден, меню ничего не делает.
    public static bool HandleEscape()
    {
        foreach (MenuSettingsPage p in pages)
        {
            if (p == null || !p.isActiveAndEnabled) continue;
            if (p.capturing != null) { p.StopCapture(); return true; }
            if (p.ControlsOpen) { p.ShowControls(false); return true; }
        }
        return false;
    }

    // Ушли со страницы настроек (меню закрыли / открыли другую страницу) -- в следующий раз снова SETTINGS
    public static void CloseAll()
    {
        foreach (MenuSettingsPage p in pages)
            if (p != null) { p.StopCapture(); p.ShowControls(false); }
    }

    // Подложка темы (своя картинка под панелью): CONTROLS шире -- подложка тоже
    public void SetBackdrop(RectTransform bg)
    {
        backdrop = bg;
        backdropSize = bg != null ? bg.sizeDelta : Vector2.zero;
        if (bg != null && ControlsOpen) bg.sizeDelta = backdropSize + new Vector2(ControlsWidth - SettingsWidth, 0f);
    }

    public void ShowControls(bool on)
    {
        if (settingsPanel == null || controlsPanel == null) return;
        if (!on) StopCapture();
        controlsPanel.SetActive(on);
        settingsPanel.SetActive(!on);
        if (backdrop != null) backdrop.sizeDelta = backdropSize + new Vector2(on ? ControlsWidth - SettingsWidth : 0f, 0f);
        if (note != null) note.text = Hint;
        refresh?.Invoke();
    }

    // Назначить клавишу (как будто её нажали в ожидании) -- для страницы и проверок
    public void StartCapture(KeyBindings.Act a)
    {
        if (Time.unscaledTime - captureEndedAt < 0.35f) return;   // отпустили кнопку мыши, назначив её, -- это не новый щелчок
        capturing = a;
        captureFrom = Time.frameCount + 1;
        if (note != null) note.text = "PRESS A KEY FOR " + KeyBindings.Of(a).label + "   (ESC -- CANCEL)";
        refresh?.Invoke();
    }

    public void Assign(KeyCode k)
    {
        if (capturing == null) return;
        KeyBindings.Act a = capturing.Value;
        KeyBindings.Act? swapped = KeyBindings.Rebind(a, k);
        capturing = null;
        captureEndedAt = Time.unscaledTime;
        if (note != null)
            note.text = swapped != null ? KeyBindings.Of(swapped.Value).label + " NOW ON " + KeyBindings.Name(KeyBindings.Key(swapped.Value)).ToUpperInvariant() : Hint;
        refresh?.Invoke();
    }

    private void StopCapture()
    {
        if (capturing == null) return;
        capturing = null;
        captureEndedAt = Time.unscaledTime;
        if (note != null) note.text = Hint;
        refresh?.Invoke();
    }

    private const string Hint = "CLICK A KEY, THEN PRESS A NEW ONE";

    void Update()
    {
        if (capturing == null || Time.frameCount < captureFrom) return;
        foreach (KeyCode k in KeyBindings.Candidates())
            if (Input.GetKeyDown(k)) { Assign(k); return; }
    }

    private void BuildPanel(Transform page, Sprite panelSprite, Vector2 pos)
    {
        RectTransform r = Panel(page, panelSprite, pos, "SETTINGS");
        settingsPanel = r.gameObject;

        float y = 180f;
        const float step = 62f;
        SliderRow(r, "MASTER VOLUME", y, 0f, 1f, false, () => GameSettings.MasterVolume, GameSettings.SetMasterVolume, v => Mathf.RoundToInt(v * 100f) + "%");
        y -= step;
        SliderRow(r, "MOUSE SENSITIVITY", y, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, false,
            () => GameSettings.MouseSensitivity, GameSettings.SetMouseSensitivity, v => "x" + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        y -= step;
        ToggleRow(r, "INVERT MOUSE Y", y, () => GameSettings.InvertY, () => GameSettings.SetInvertY(!GameSettings.InvertY));
        y -= step;
        SliderRow(r, "FIELD OF VIEW", y, GameSettings.MinFov, GameSettings.MaxFov, true,
            () => GameSettings.FieldOfView, GameSettings.SetFieldOfView, v => Mathf.RoundToInt(v).ToString());
        y -= step;
        SliderRow(r, "CAMERA SHAKE", y, 0f, 1f, false, () => GameSettings.CameraKick, GameSettings.SetCameraKick, v => Mathf.RoundToInt(v * 100f) + "%");
        y -= step;
        ToggleRow(r, "FULLSCREEN", y, () => fullscreen, () =>
        {
            fullscreen = !fullscreen;
            Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        });
        y -= step + 8f;

        Text controls = NewText("Controls", r, 40, TextAnchor.MiddleCenter);
        controls.text = "CONTROLS  >";
        Place(controls.rectTransform, new Vector2(0f, y), new Vector2(420f, 56f));
        TextButton(controls, () => ShowControls(true));
        y -= step;

        Text reset = NewText("Reset", r, 38, TextAnchor.MiddleCenter);
        reset.text = "RESET TO DEFAULTS";
        Place(reset.rectTransform, new Vector2(0f, y), new Vector2(420f, 56f));
        TextButton(reset, () => { GameSettings.ResetToDefaults(); refresh?.Invoke(); });

        BuildControls(page, panelSprite, pos);
        controlsPanel.SetActive(false);
    }

    private RectTransform Panel(Transform page, Sprite panelSprite, Vector2 pos, string caption, float width = SettingsWidth)
    {
        Image panel = NewGraphic<Image>(caption == "SETTINGS" ? "Panel" : "ControlsPanel", page);
        panel.sprite = panelSprite;
        panel.type = Image.Type.Sliced;
        panel.pixelsPerUnitMultiplier = 1.2f;                // руки в углах -- того же размера, что на кнопках
        Place(panel.rectTransform, pos, new Vector2(width, 680f));
        RectTransform r = panel.rectTransform;
        Text title = NewText("Title", r, 54, TextAnchor.MiddleCenter);
        title.text = caption;
        Place(title.rectTransform, new Vector2(0f, 262f), new Vector2(400f, 70f));
        return r;
    }

    // ---------------- CONTROLS ----------------

    private void BuildControls(Transform page, Sprite panelSprite, Vector2 pos)
    {
        RectTransform r = Panel(page, panelSprite, pos, "CONTROLS", ControlsWidth);      // шире: клавиши -- в три столбца
        controlsPanel = r.gameObject;
        SliderRow(r, "MOUSE SENSITIVITY", 195f, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, false,
            () => GameSettings.MouseSensitivity, GameSettings.SetMouseSensitivity, v => "x" + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        ToggleRow(r, "INVERT MOUSE Y", 138f, () => GameSettings.InvertY, () => GameSettings.SetInvertY(!GameSettings.InvertY));

        const int rows = 6;
        for (int i = 0; i < KeyBindings.All.Length; i++)
        {
            int col = i / rows, row = i % rows;
            KeyRow(r, KeyBindings.All[i].act, -450f + col * 315f, 78f - row * 50f);
        }

        note = NewText("Note", r, 24, TextAnchor.MiddleCenter);
        note.text = Hint;
        Place(note.rectTransform, new Vector2(0f, -220f), new Vector2(800f, 30f));

        Text reset = NewText("ResetKeys", r, 36, TextAnchor.MiddleCenter);
        reset.text = "RESET KEYS";
        Place(reset.rectTransform, new Vector2(-140f, -264f), new Vector2(260f, 50f));
        TextButton(reset, () => { StopCapture(); KeyBindings.ResetToDefaults(); refresh?.Invoke(); });

        Text back = NewText("Back", r, 36, TextAnchor.MiddleCenter);
        back.text = "BACK";
        Place(back.rectTransform, new Vector2(170f, -264f), new Vector2(200f, 50f));
        TextButton(back, () => ShowControls(false));
    }

    // Строка действия: название и клавиша-картинка в рамке (щёлкнуть -- назначить новую)
    private void KeyRow(RectTransform panel, KeyBindings.Act act, float x, float y)
    {
        Text label = NewText("Key_" + act, panel, 32, TextAnchor.MiddleLeft);
        label.text = KeyBindings.Of(act).label;
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        label.rectTransform.pivot = new Vector2(0f, 0.5f);
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(200f, 44f);

        // клавиша: картинка (сама похожа на кнопку) или имя в рамке, если картинки нет; ловит щелчок по всей ячейке
        Image box = NewGraphic<Image>("Bind_" + act, panel);
        box.sprite = UISprites.Frame(3, 6);
        box.type = Image.Type.Sliced;
        box.raycastTarget = true;
        Place(box.rectTransform, new Vector2(x + 250f, y), new Vector2(92f, 44f));
        Image glyph = NewGraphic<Image>("Glyph", box.rectTransform);
        glyph.preserveAspect = true;
        Place(glyph.rectTransform, Vector2.zero, new Vector2(96f, 58f));
        Text word = NewText("Word", box.rectTransform, 26, TextAnchor.MiddleCenter);
        Stretch(word.rectTransform);
        Button b = box.gameObject.AddComponent<Button>();
        b.targetGraphic = box;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock c = b.colors;
        c.normalColor = c.selectedColor = Color.white;
        c.highlightedColor = hoverColor;
        c.pressedColor = hoverColor * 0.7f;
        c.fadeDuration = 0.08f;
        b.colors = c;
        b.onClick.AddListener(() => StartCapture(act));

        refresh += () =>
        {
            bool wait = capturing == act;
            KeyCode k = KeyBindings.Key(act);
            string g = KeyBindings.Glyph(k);
            Sprite sp = wait || g == null ? null : KeyGlyphs.Sprite(g);
            glyph.sprite = sp;
            glyph.enabled = sp != null;
            word.text = wait ? "..." : sp != null ? "" : KeyBindings.Name(k).ToUpperInvariant();
            word.color = wait ? hoverColor : Color.white;
            box.color = sp != null ? new Color(1f, 1f, 1f, 0f) : textColor;   // картинка -- без рамки (рамка остаётся мишенью для мыши)
            b.targetGraphic = sp != null ? (Graphic)glyph : box;              // подсветка при наведении -- на картинке
        };
    }

    // ---------------- строки ----------------

    private void SliderRow(RectTransform panel, string label, float y, float min, float max, bool whole,
        Func<float> get, Action<float> set, Func<float, string> format)
    {
        Label(panel, label, y);
        Text value = NewText("Value", panel, 38, TextAnchor.MiddleRight);
        Place(value.rectTransform, new Vector2(ValueX, y), new Vector2(90f, 50f));

        RectTransform root = NewRect(label, panel);
        Place(root, new Vector2(SliderX, y), new Vector2(SliderW, 40f));
        Image hit = NewGraphic<Image>("Hit", root);          // ловит мышь по всей высоте строки, а не только по тонкой полоске
        hit.color = Color.clear;
        hit.raycastTarget = true;
        Stretch(hit.rectTransform);

        Image track = NewGraphic<Image>("Track", root);
        track.color = Track;
        Place(track.rectTransform, Vector2.zero, new Vector2(SliderW, 6f));

        RectTransform fillArea = NewRect("FillArea", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 6f);
        Image fill = NewGraphic<Image>("Fill", fillArea);
        fill.color = Fill;
        Stretch(fill.rectTransform);

        // Slider тянет ручку на всю высоту области -- область высотой с ручку, иначе ромбик вытягивается
        RectTransform handleArea = NewRect("HandleArea", root);
        handleArea.anchorMin = new Vector2(0f, 0.5f);
        handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.sizeDelta = new Vector2(0f, 18f);
        Image handle = NewGraphic<Image>("Handle", handleArea);
        handle.color = Color.white;
        handle.rectTransform.sizeDelta = new Vector2(18f, 0f);
        handle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);   // ромбик

        Slider s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.wholeNumbers = whole;
        s.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock c = s.colors;
        c.normalColor = c.selectedColor = Handle;
        c.highlightedColor = hoverColor;
        c.pressedColor = hoverColor * 0.8f;
        c.fadeDuration = 0.08f;
        s.colors = c;
        s.onValueChanged.AddListener(v => { set(v); value.text = format(get()); });

        refresh += () =>
        {
            s.SetValueWithoutNotify(get());
            value.text = format(get());
        };
    }

    private void ToggleRow(RectTransform panel, string label, float y, Func<bool> get, Action toggle)
    {
        Label(panel, label, y);
        Image box = NewGraphic<Image>(label, panel);
        box.sprite = UISprites.Frame(3, 6);
        box.type = Image.Type.Sliced;
        box.color = textColor;
        Place(box.rectTransform, new Vector2(ValueX - 45f, y), new Vector2(110f, 48f));
        Text t = NewText("State", box.rectTransform, 36, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
        TextButton(t, () => { toggle(); t.text = get() ? "ON" : "OFF"; });
        refresh += () => t.text = get() ? "ON" : "OFF";
    }

    private void Label(RectTransform panel, string label, float y)
    {
        Text t = NewText("Label", panel, 40, TextAnchor.MiddleLeft);
        t.text = label;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        t.rectTransform.pivot = new Vector2(0f, 0.5f);
        t.rectTransform.anchoredPosition = new Vector2(LabelX, y);
        t.rectTransform.sizeDelta = new Vector2(320f, 50f);
    }

    // Надпись-кнопка: белый текст, цвет задаёт подсветка кнопки
    private void TextButton(Text t, UnityEngine.Events.UnityAction onClick)
    {
        t.color = Color.white;
        t.raycastTarget = true;
        Button b = t.gameObject.AddComponent<Button>();
        b.targetGraphic = t;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock c = b.colors;
        c.normalColor = c.selectedColor = textColor;
        c.highlightedColor = hoverColor;
        c.pressedColor = hoverColor * 0.7f;
        c.fadeDuration = 0.08f;
        b.colors = c;
        b.onClick.AddListener(onClick);
    }

    // ---------------- UI helpers ----------------

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static T NewGraphic<T>(string name, Transform parent) where T : Graphic
    {
        T g = NewRect(name, parent).gameObject.AddComponent<T>();
        g.raycastTarget = false;
        return g;
    }

    private Text NewText(string name, Transform parent, int size, TextAnchor align)
    {
        Text t = NewGraphic<Text>(name, parent);
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = textColor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
