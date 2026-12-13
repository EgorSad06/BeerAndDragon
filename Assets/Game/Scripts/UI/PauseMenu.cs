using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Пауза в игре (Esc). Строит GameHUD, своя канва поверх HUD (экран смерти -- ещё выше).
//  - экран темнеет, время стоит (timeScale 0), звук на паузе, курсор свободен, управление заблокировано;
//  - столбик рамок с руками, как в главном меню: QUICK SAVE / QUICK LOAD (SaveGame: в слот, выбранный в главном меню), SETTINGS, MAIN MENU,
//    BACK -- вернуться в игру;
//  - SETTINGS -- та же страница, что в главном меню (MenuSettingsPage, в ней CONTROLS -- мышь и клавиши); Esc или BACK -- обратно к списку;
//  - Esc на списке -- продолжить игру. Пока открыт рюкзак или игрок мёртв, Esc паузу не открывает.
// У уровня с темой (LevelUiTheme.pauseButtons = Disc, Lvl2) кнопки -- крутящиеся диски (DiscButton), фон -- фиолетовый,
// страница настроек -- в окне Win7 на фольге; на Lvl3 (AmmoBox) -- столбик ящиков с патронами, надпись справа,
// навёл -- ящик открывается (AmmoBoxButton), настройки -- в рамке с руками; на Lvl1 и в остальных сценах -- рамки с руками.
[DefaultExecutionOrder(-50)]   // раньше Inventory: Esc при открытом рюкзаке закрывает рюкзак, а не открывает паузу
public class PauseMenu : MonoBehaviour
{
    public string menuScene = "MainMenu";
    [Range(0f, 1f)] public float darkness = 0.65f;
    public float fadeTime = 0.15f;
    public float buttonScale = 0.72f;
    public Color textColor = new Color(0.12f, 0.1f, 0.1f);
    public Color hoverColor = new Color(0.55f, 0.08f, 0.1f);

    public static bool IsPaused { get; private set; }

    private PlayerHealth health;
    private LevelUiTheme theme;
    private Color darkTint = Color.black;
    private Inventory inventory;
    private KnightMovement movement;
    private Font font;
    private GameObject content;
    private Image dark;
    private CanvasGroup list, settings;
    private Text note;
    private float noteTime = -10f;
    private float shown;                 // 0..1 -- насколько видна пауза
    private bool inSettings;
    private bool wasLocked, movementWasEnabled;

    public static PauseMenu Create(Transform parent, PlayerHealth health, Inventory inventory, LevelUiTheme theme = null)
    {
        GameObject go = new GameObject("PauseMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        PauseMenu p = go.AddComponent<PauseMenu>();
        p.health = health;
        p.inventory = inventory;
        p.theme = theme;
        p.movement = health != null ? health.GetComponent<KnightMovement>() : FindFirstObjectByType<KnightMovement>();
        p.Build();
        return p;
    }

    void OnDestroy()
    {
        if (IsPaused) Unfreeze();
        IsPaused = false;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && !(IsPaused && inSettings && MenuSettingsPage.HandleEscape()))   // ждали клавишу / CONTROLS -- назад туда
        {
            if (!IsPaused) { if (CanPause()) Pause(); }
            else if (inSettings) ShowSettings(false);
            else Resume();
        }

        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime);
        shown = Mathf.MoveTowards(shown, IsPaused ? 1f : 0f, step);
        if (content.activeSelf != shown > 0f) content.SetActive(shown > 0f);
        dark.color = new Color(darkTint.r, darkTint.g, darkTint.b, darkness * shown);
        SetGroup(list, IsPaused && !inSettings ? Mathf.MoveTowards(list.alpha, 1f, step) : Mathf.MoveTowards(list.alpha, 0f, step));
        SetGroup(settings, IsPaused && inSettings ? Mathf.MoveTowards(settings.alpha, 1f, step) : Mathf.MoveTowards(settings.alpha, 0f, step));

        float na = Mathf.Clamp01(2f - (Time.unscaledTime - noteTime));
        note.color = new Color(0.92f, 0.9f, 0.88f, na);
    }

    private bool CanPause() => (health == null || !health.IsDead) && (inventory == null || !inventory.IsOpen) && !DialogueBox.IsOpen && !SpecialItemReveal.IsOpen && !ItemWheel.IsOpen;

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        inSettings = false;
        MenuSettingsPage.CloseAll();
        wasLocked = PlayerInputLock.Locked;
        PlayerInputLock.Locked = true;
        if (movement != null)
        {
            movementWasEnabled = movement.enabled;
            movement.enabled = false;            // иначе прыжок/подкат, нажатые на паузе, сработают после неё
        }
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Unfreeze();
        PlayerInputLock.Locked = wasLocked;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void Unfreeze()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (movement != null && movementWasEnabled) movement.enabled = true;
    }

    // Быстрое сохранение -- в слот, выбранный в главном меню (игру начали не из меню -- в первый)
    private void QuickSave()
    {
        int slot = SaveGame.Slot < 0 ? 0 : SaveGame.Slot;
        ShowNote(SaveGame.Save(slot) ? "Saved to slot " + (slot + 1) : SaveGame.LastError ?? "Can't save here");
    }

    private void QuickLoad()
    {
        int slot = SaveGame.Slot < 0 ? 0 : SaveGame.Slot;
        if (!SaveGame.Exists(slot)) { ShowNote("Slot " + (slot + 1) + " is empty"); return; }
        IsPaused = false;
        Unfreeze();
        if (!SaveGame.Load(slot)) ShowNote(SaveGame.LastError ?? "Can't load");
    }

    private void GoToMenu()
    {
        IsPaused = false;
        Unfreeze();
        PlayerInputLock.Locked = false;
        PlayerInputLock.WeaponsBlocked = false;
        LoadingScreen.Load(menuScene);
    }

    private void ShowSettings(bool on)
    {
        MenuSettingsPage.CloseAll();
        inSettings = on;
        noteTime = -10f;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    // Сохранений пока нет
    private void ShowNote(string text)
    {
        note.text = text;
        noteTime = Time.unscaledTime;
    }

    private static void SetGroup(CanvasGroup g, float alpha)
    {
        g.alpha = alpha;
        g.interactable = g.blocksRaycasts = alpha >= 0.99f;
        if (g.gameObject.activeSelf != alpha > 0f) g.gameObject.SetActive(alpha > 0f);
    }

    // ---------------- Build ----------------

    private void Build()
    {
        font = Resources.Load<Font>(MainMenu.Folder + "PirataOne-Regular");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;                        // над HUD (100), под экраном смерти (500)
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        content = NewRect("Content", transform).gameObject;
        Stretch((RectTransform)content.transform);

        dark = NewRect("Dark", content.transform).gameObject.AddComponent<Image>();
        dark.color = Color.clear;
        dark.raycastTarget = true;                        // клики мимо рамок не уходят в игру
        Stretch(dark.rectTransform);

        bool discs = theme != null && theme.pauseButtons == PauseButtonStyle.Disc;
        list = NewGroup("List");
        settings = NewGroup("Settings");
        bool boxes = theme != null && theme.pauseButtons == PauseButtonStyle.AmmoBox;
        if (discs) BuildDiscs();
        else if (boxes) BuildAmmoBoxes();
        else BuildHands();

        note = NewRect("Note", content.transform).gameObject.AddComponent<Text>();
        note.font = font;
        note.fontSize = 40;
        note.alignment = TextAnchor.MiddleCenter;
        note.horizontalOverflow = HorizontalWrapMode.Overflow;
        note.raycastTarget = false;
        note.color = Color.clear;
        RectTransform nr = note.rectTransform;
        nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(0.5f, 0.5f);
        nr.anchoredPosition = new Vector2(discs ? 420f : boxes ? 520f : 0f, discs || boxes ? 0f : -460f);
        nr.sizeDelta = new Vector2(900f, 60f);

        SetGroup(list, 0f);
        SetGroup(settings, 0f);
        content.SetActive(false);
    }

    // Рамки с руками, как в главном меню (Lvl1 и сцены без темы)
    private void BuildHands()
    {
        MainMenu.HandsCard(list.transform, font, "QUICK SAVE", new Vector2(0f, 320f), buttonScale, textColor, hoverColor, QuickSave);
        MainMenu.HandsCard(list.transform, font, "QUICK LOAD", new Vector2(0f, 160f), buttonScale, textColor, hoverColor, QuickLoad);
        MainMenu.HandsCard(list.transform, font, "SETTINGS", new Vector2(0f, 0f), buttonScale, textColor, hoverColor, () => ShowSettings(true));
        MainMenu.HandsCard(list.transform, font, "MAIN MENU", new Vector2(0f, -160f), buttonScale, textColor, hoverColor, GoToMenu);
        MainMenu.HandsCard(list.transform, font, "BACK", new Vector2(0f, -320f), buttonScale, textColor, hoverColor, Resume);

        MenuSettingsPage.Build(settings.transform, font, Resources.Load<Sprite>(MainMenu.Folder + "FrameHands"), new Vector2(0f, 50f), textColor, hoverColor);
        MainMenu.HandsCard(settings.transform, font, "BACK", new Vector2(0f, -430f), 0.66f, textColor, hoverColor, () => ShowSettings(false));
    }

    // Диски (Lvl2): столбик змейкой, настройки -- в окне Win7 на фольге, как бумажка инвентаря
    private void BuildDiscs()
    {
        darkTint = new Color(0.14f, 0.03f, 0.2f);
        Sprite disc = theme.Load(theme.pauseButtonSprite);
        Color text = theme.pauseText, hover = theme.pauseHover;
        string[] labels = { "QUICK SAVE", "QUICK LOAD", "SETTINGS", "MAIN MENU", "BACK" };
        UnityEngine.Events.UnityAction[] actions =
        {
            QuickSave, QuickLoad,
            () => ShowSettings(true), GoToMenu, Resume,
        };
        for (int i = 0; i < labels.Length; i++)
            DiscButton.Create(list.transform, disc, font, labels[i], new Vector2(i % 2 == 0 ? -40f : 40f, 380f - i * 190f), 180f, text, hover, actions[i]);

        const float k = 1.2f;                                   // MenuSettingsPage: pixelsPerUnitMultiplier панели
        Vector2 pos = new Vector2(0f, 50f), size = new Vector2(680f, 680f);
        Vector4 inset = theme.backgroundInsets / k;
        Image foil = NewRect("Foil", settings.transform).gameObject.AddComponent<Image>();
        foil.sprite = theme.Load(theme.paperBackground);
        foil.raycastTarget = false;
        RectTransform fr = foil.rectTransform;
        fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(0.5f, 0.5f);
        fr.anchoredPosition = pos + new Vector2((inset.x - inset.z) * 0.5f, (inset.y - inset.w) * 0.5f);
        fr.sizeDelta = size - new Vector2(inset.x + inset.z, inset.y + inset.w);
        MenuSettingsPage.Build(settings.transform, font, theme.Load(theme.paperSprite), pos, textColor, hoverColor).SetBackdrop(fr);
        DiscButton.Create(settings.transform, disc, font, "BACK", new Vector2(0f, -420f), 150f, text, hover, () => ShowSettings(false));
    }

    // Ящики с патронами (Lvl3): столбик слева от центра, надписи справа; настройки -- рамка с руками, как на Lvl1
    private void BuildAmmoBoxes()
    {
        darkTint = new Color(0.06f, 0.07f, 0.03f);
        Sprite closed = theme.Load(theme.pauseButtonSprite), open = theme.Load(theme.pauseButtonHoverSprite);
        Color text = theme.pauseText, hover = theme.pauseHover;
        string[] labels = { "QUICK SAVE", "QUICK LOAD", "SETTINGS", "MAIN MENU", "BACK" };
        UnityEngine.Events.UnityAction[] actions =
        {
            QuickSave, QuickLoad,
            () => ShowSettings(true), GoToMenu, Resume,
        };
        for (int i = 0; i < labels.Length; i++)
            AmmoBoxButton.Create(list.transform, closed, open, font, labels[i], new Vector2(-330f, 360f - i * 180f), 150f, text, hover, actions[i]);

        MenuSettingsPage.Build(settings.transform, font, Resources.Load<Sprite>(MainMenu.Folder + "FrameHands"), new Vector2(0f, 50f), textColor, hoverColor);
        AmmoBoxButton.Create(settings.transform, closed, open, font, "BACK", new Vector2(-150f, -430f), 120f, text, hover, () => ShowSettings(false));
    }

    private CanvasGroup NewGroup(string name)
    {
        RectTransform rt = NewRect(name, content.transform);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1920f, 1080f);
        return rt.gameObject.AddComponent<CanvasGroup>();
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
