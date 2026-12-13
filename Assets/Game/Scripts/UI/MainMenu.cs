using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Главное меню (сцена MainMenu). Всё строится из кода -- в сцене нужны только камера и объект с этим компонентом.
//  - главная страница: PLAY / SETTINGS / CREDITS / EXIT;
//  - PLAY -- три слота сохранений (рамка с крестом, SaveGame): занятый -- продолжить (место и время сохранения на
//    карточке, справа -- ERASE: стереть, второй клик -- подтвердить); пустой -- новая игра в этот слот:
//    вступительная кат-сцена (Resources/UI/Intro/IntroCutscene, CutscenePlayer), пока она идёт -- в фоне грузится
//    сон-обучение (tutorialScene; нет в сборке -- сразу gameScene);
//  - SETTINGS -- свой фон с шестерёнкой: громкость, мышь, FOV, тряска камеры, полный экран, CONTROLS -- чувствительность мыши и клавиши (MenuSettingsPage, GameSettings, KeyBindings);
//  - CREDITS -- пусто; назад -- BACK или Esc;
//  - кнопки -- рамка с руками, надписи шрифтом Pirata One (в нём только латиница, поэтому по-английски);
//  - при наведении карточка «левитирует», как карточки в Steam: приподнимается над своей тенью, покачивается
//    и наклоняется в перспективе к курсору (MenuButtonHover + MenuCardTilt).
// Картинки и шрифт -- Resources/UI/Menu.
public class MainMenu : MonoBehaviour
{
    public string gameScene = "SampleScene";
    [Tooltip("Сон-обучение перед первым уровнем (нет в сборке -- сразу gameScene)")]
    public string tutorialScene = "Tutorial";
    [Tooltip("Вступление новой игры; пусто -- Resources/UI/Intro/IntroCutscene")]
    public Cutscene introCutscene;
    public bool introOnNewGame = true;

    [Header("Вид")]
    public Color textColor = new Color(0.12f, 0.1f, 0.1f);      // тёмная на светло-серой рамке
    public Color hoverColor = new Color(0.55f, 0.08f, 0.1f);
    public Color slotTextColor = new Color(0.12f, 0.1f, 0.1f);
    public Color slotHoverColor = new Color(0.55f, 0.08f, 0.1f);
    public float buttonScale = 0.82f;                            // рамка с руками 462x220 -> на экране
    public float slotScale = 0.92f;                              // рамка с крестом 480x260
    public float pageFadeTime = 0.18f;

    public const string Folder = "UI/Menu/";
    public const string IntroPath = "UI/Intro/IntroCutscene";
    private const float ColumnX = -500f;                        // левая половина фона пустая -- кнопки там

    private enum Page { Main, Play, Settings, Credits }

    private Font font;
    private RectTransform root;
    private Image background, settingsBackground;
    private readonly Dictionary<Page, CanvasGroup> pages = new Dictionary<Page, CanvasGroup>();
    private Page current = Page.Main;
    private float settingsBlend;
    private AsyncOperation loading;

    void Start()
    {
        Time.timeScale = 1f;
        PlayerInputLock.Locked = false;
        PlayerInputLock.WeaponsBlocked = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        font = Resources.Load<Font>(Folder + "PirataOne-Regular");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);

        BuildCanvas();
        background = BuildBackground("Background", "MenuBackground");
        settingsBackground = BuildBackground("SettingsBackground", "MenuSettingsBackground");
        settingsBackground.color = new Color(1f, 1f, 1f, 0f);

        CanvasGroup main = NewPage(Page.Main);
        string[] labels = { "PLAY", "SETTINGS", "CREDITS", "EXIT" };
        UnityEngine.Events.UnityAction[] actions = { () => Open(Page.Play), () => Open(Page.Settings), () => Open(Page.Credits), Quit };
        for (int i = 0; i < labels.Length; i++)
            HandsButton(main.transform, labels[i], new Vector2(ColumnX, 300f - i * 200f), actions[i]);

        CanvasGroup play = NewPage(Page.Play);
        string[] numerals = { "I", "II", "III" };
        for (int i = 0; i < 3; i++)
            SaveSlot(play.transform, i, numerals[i], new Vector2(ColumnX, 330f - i * 260f));
        HandsButton(play.transform, "BACK", new Vector2(ColumnX, -420f), () => Open(Page.Main), 0.8f);

        CanvasGroup settings = NewPage(Page.Settings);
        MenuSettingsPage.Build(settings.transform, font, Resources.Load<Sprite>(Folder + "FrameHands"), new Vector2(-390f, 50f), textColor, slotHoverColor);
        HandsButton(settings.transform, "BACK", new Vector2(-390f, -430f), () => Open(Page.Main), 0.8f);
        HandsButton(NewPage(Page.Credits).transform, "BACK", new Vector2(ColumnX, -380f), () => Open(Page.Main));

        foreach (var p in pages) SetPage(p.Value, p.Key == current ? 1f : 0f);
    }

    void Update()
    {
        if (CutscenePlayer.IsPlaying || loading != null) return;   // Esc -- пропуск кат-сцены, не меню
        if (Input.GetKeyDown(KeyCode.Escape) && current != Page.Main && !MenuSettingsPage.HandleEscape()) Open(Page.Main);

        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, pageFadeTime);
        foreach (var p in pages)
            SetPage(p.Value, Mathf.MoveTowards(p.Value.alpha, p.Key == current ? 1f : 0f, step));
        settingsBlend = Mathf.MoveTowards(settingsBlend, current == Page.Settings ? 1f : 0f, step);
        settingsBackground.color = new Color(1f, 1f, 1f, settingsBlend);
    }

    private void Open(Page page)
    {
        if (page != current) MenuSettingsPage.CloseAll();      // в следующий раз настройки -- со страницы SETTINGS
        current = page;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private static void SetPage(CanvasGroup g, float alpha)
    {
        g.alpha = alpha;
        g.interactable = g.blocksRaycasts = alpha >= 0.99f;
        g.gameObject.SetActive(alpha > 0f);
    }

    // Занятый слот -- продолжить с сохранения; пустой -- новая игра: вступление (если есть), потом сон-обучение
    private void StartGame(int slot)
    {
        if (CutscenePlayer.IsPlaying || loading != null || LoadingScreen.Loading) return;
        if (SaveGame.Exists(slot))
        {
            GameLog.Info("Menu", "Слот " + (slot + 1) + " -> продолжить");
            if (SaveGame.Load(slot)) return;
            GameLog.Info("Menu", "Сохранение не читается (" + SaveGame.LastError + ") -- новая игра");
        }
        SaveGame.NewGame(slot);
        string first = !string.IsNullOrEmpty(tutorialScene) && Application.CanStreamedLevelBeLoaded(tutorialScene) ? tutorialScene : gameScene;
        GameLog.Info("Menu", "Слот " + (slot + 1) + " -> новая игра: " + first);
        Cutscene intro = introCutscene != null ? introCutscene : Resources.Load<Cutscene>(IntroPath);
        if (!introOnNewGame || intro == null || intro.slides.Count == 0)
        {
            LoadingScreen.Load(first);
            return;
        }
        loading = SceneManager.LoadSceneAsync(first);
        if (loading != null) loading.allowSceneActivation = false;   // уровень грузится, пока идёт кат-сцена
        CutscenePlayer.Play(intro, () =>
        {
            LoadingScreen.CoverNextLoad();
            if (loading != null) loading.allowSceneActivation = true;
            else SceneManager.LoadScene(first);
        }, false);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------- Build ----------------

    private void BuildCanvas()
    {
        GameObject go = new GameObject("MenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;
    }

    // Фон 1920x1080 закрывает экран целиком при любом соотношении сторон (лишнее обрезается по краям)
    private Image BuildBackground(string name, string sprite)
    {
        Image img = NewImage(name, root, Resources.Load<Sprite>(Folder + sprite));
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1920f, 1080f);
        AspectRatioFitter fit = img.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 16f / 9f;
        return img;
    }

    private CanvasGroup NewPage(Page page)
    {
        RectTransform rt = NewRect(page.ToString(), root);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1920f, 1080f);
        CanvasGroup g = rt.gameObject.AddComponent<CanvasGroup>();
        pages[page] = g;
        return g;
    }

    private void HandsButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick, float scale = 1f)
    {
        HandsCard(parent, font, label, pos, buttonScale * scale, textColor, hoverColor, onClick);
    }

    // Кнопка в рамке с руками (k -- масштаб картинки 462x220): надпись -- в прямоугольнике между ладонями,
    // чуть ниже середины. Ей же пользуется пауза в игре (PauseMenu).
    public static Button HandsCard(Transform parent, Font font, string label, Vector2 pos, float k, Color textColor, Color hoverColor,
        UnityEngine.Events.UnityAction onClick)
    {
        Image shadow = Card(parent, label, "FrameHands", pos, new Vector2(462f, 220f) * k, out Image frame);
        Text t = NewText("Label", frame.rectTransform, font, Mathf.RoundToInt(96 * k), textColor);
        t.text = label;
        Place(t.rectTransform, new Vector2(0f, -14f * k), new Vector2(330f, 150f) * k);
        return AddButton(shadow, frame, t, textColor, hoverColor, onClick);
    }

    // Слот сохранения в рамке с крестом: надпись -- в сером прямоугольнике справа от креста
    private void SaveSlot(Transform parent, int index, string numeral, Vector2 pos)
    {
        float k = slotScale;
        Image shadow = Card(parent, "Slot" + (index + 1), "FrameCross", pos, new Vector2(480f, 260f) * k, out Image frame);
        Text t = NewText("Label", frame.rectTransform, font, Mathf.RoundToInt(78 * k), slotTextColor);
        t.text = "SAVE " + numeral;
        Place(t.rectTransform, new Vector2(42f, 32f) * k, new Vector2(340f, 90f) * k);
        Text state = NewText("State", frame.rectTransform, font, Mathf.RoundToInt(36 * k), new Color(slotTextColor.r, slotTextColor.g, slotTextColor.b, 0.6f));
        Place(state.rectTransform, new Vector2(42f, -40f) * k, new Vector2(340f, 60f) * k);
        AddButton(shadow, frame, t, slotTextColor, slotHoverColor, () => StartGame(index));

        // стереть сохранение: первый клик -- «SURE?», второй -- стёрто
        Text erase = NewText("Erase", parent, font, Mathf.RoundToInt(40 * k), new Color(0.92f, 0.88f, 0.84f, 0.85f));
        Place(erase.rectTransform, pos + new Vector2(330f, 0f) * k, new Vector2(150f, 70f) * k);
        erase.raycastTarget = true;
        bool armed = false;
        void Refresh()
        {
            SaveGame.Data d = SaveGame.Peek(index);
            state.text = d == null ? "empty" : SceneTitle(d.scene) + "  " + ShortDate(d.savedAt);
            erase.gameObject.SetActive(d != null);
            erase.text = armed ? "SURE?" : "ERASE";
        }
        Button eb = erase.gameObject.AddComponent<Button>();
        eb.transition = Selectable.Transition.None;
        eb.navigation = new Navigation { mode = Navigation.Mode.None };
        eb.onClick.AddListener(() =>
        {
            if (armed) SaveGame.Delete(index);
            armed = !armed && SaveGame.Exists(index);
            Refresh();
        });
        Refresh();
    }

    // Название сцены на карточке слота (шрифт меню -- только латиница)
    public static string SceneTitle(string scene)
    {
        switch (scene)
        {
            case "SampleScene": case "Lvl1": return "Forest";
            case "Lvl2_Corridor": return "Corridor";
            case "Lvl2": return "Cat Town";
            case "Lvl2_Boombox": return "Boombox";
            case "Lvl3": return "War Camp";
            case "Lvl3_Bridge": return "Bridge";
            case "Lvl3_Tower": return "Tower";
            default: return scene;
        }
    }

    private static string ShortDate(string savedAt) => string.IsNullOrEmpty(savedAt) || savedAt.Length < 16 ? savedAt : savedAt.Substring(0, 5) + " " + savedAt.Substring(11);

    // Карточка: снизу тень (та же картинка, чёрная; она же ловит мышь и стоит на месте), над ней -- сама рамка,
    // которая при наведении поднимается
    private static Image Card(Transform parent, string name, string sprite, Vector2 pos, Vector2 size, out Image frame)
    {
        Sprite s = Resources.Load<Sprite>(Folder + sprite);
        Image shadow = NewImage(name, parent, s);
        shadow.color = new Color(0f, 0f, 0f, 0f);
        Place(shadow.rectTransform, pos, size);
        frame = NewImage("Frame", shadow.rectTransform, s);
        Place(frame.rectTransform, Vector2.zero, size);
        return shadow;
    }

    private static Button AddButton(Image shadow, Image frame, Text label, Color normal, Color hover, UnityEngine.Events.UnityAction onClick)
    {
        shadow.raycastTarget = true;
        Button b = shadow.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(onClick);
        MenuButtonHover h = shadow.gameObject.AddComponent<MenuButtonHover>();
        h.card = frame.rectTransform;
        h.shadow = shadow;
        h.label = label;
        h.normal = normal;
        h.hover = hover;
        return b;
    }

    // ---------------- UI helpers ----------------

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        Image img = NewRect(name, parent).gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private static Text NewText(string name, Transform parent, Font font, int size, Color color)
    {
        Text t = NewRect(name, parent).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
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
}
