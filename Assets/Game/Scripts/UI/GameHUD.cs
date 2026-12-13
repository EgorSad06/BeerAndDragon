using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Весь HUD строится из кода при старте -- в сцене нужен только объект с этим компонентом.
//  - слева сверху -- большая рамка с 3D-моделью оружия в руках (WeaponFrame), колесо мыши листает оружие;
//  - Tab (держать) -- колесо предметов (ItemWheel): мышью к энергетику / виски / сигаретам, отпустил -- применил;
//  - J -- журнал заданий (InventoryPaper, бумажка уровня справа);
//  - портрет рыцаря слева снизу (PlayerPortrait: живая 3D-голова в рамке) -- он же показывает здоровье;
//  - справа от портрета -- таймер энергетика (пиксельная полоска из Pixel UI pack, если спрайты назначены);
//  - патроны справа снизу (в магазине / в запасе);
//  - прицел, всплывающие сообщения, красная вспышка при уроне;
//  - пауза на Esc -- отдельный PauseMenu, экран смерти -- отдельный DeathScreen (свои канвы поверх HUD).
// У уровней с темой (LevelUiTheme: Lvl1, Lvl2) -- своя бумажка журнала, рамка портрета и пауза; у остальных журнал --
// на лесной бумажке. Тема выбирается по имени сцены (или вручную: uiFromScene = false).
public class GameHUD : MonoBehaviour
{
    [Header("Refs (найдутся сами)")]
    public Inventory inventory;
    public PlayerHealth health;
    public PlayerStatusEffects effects;
    public WeaponSwitcher weaponSwitcher;

    [Header("UI уровня")]
    [Tooltip("Тема по имени сцены (Lvl1 -- лес, Lvl2 -- голова кота, остальные -- обычный HUD)")]
    public bool uiFromScene = true;
    public LevelUiStyle uiStyle = LevelUiStyle.Default;

    public LevelUiTheme Theme { get; private set; }
    public InventoryPaper Paper { get; private set; }
    public ItemWheel Wheel { get; private set; }
    public WeaponFrame Weapons { get; private set; }
    public PlayerPortrait Portrait => portrait;

    // Рамка оружия слева сверху: спрятать / показать (мини-игра Lvl3_Bridge -- там пусто)
    public void ShowWeaponFrame(bool on)
    {
        if (Weapons != null) Weapons.gameObject.SetActive(on);
    }
    public LowHealthSign LowSign { get; private set; }

    [Header("Look")]
    public Sprite ammoIcon;
    public Color boostColor = new Color(0.45f, 0.95f, 0.2f);

    [Header("Pixel UI (назначает Tools > BeerAndDragon > Apply New Art)")]
    public Sprite smallFrame;
    public Sprite smallEmpty, boostFill, specialFill; // полоски 34x5, внутри рамки со сдвигом (4, 3)
    public int pixelScale = 7;                    // во сколько раз увеличиваем пиксели

    public bool HasPixelBars => smallFrame != null && smallEmpty != null && boostFill != null;

    private Font font;
    private RectTransform root;
    private PlayerPortrait portrait;
    private float hudLeft = 32f;                  // левый край таймера энергетика -- справа от портрета

    private GameObject boostRoot;
    private RectTransform boostFillRect;
    private Image boostFillImage;
    private Text boostText;

    private GameObject ammoRoot;
    private Text ammoMagText, ammoReserveText, reloadText;
    private Transform lastWeaponTransform;
    private Weapon currentWeapon;
    private int lastMag = -1, lastReserve = -1;
    private Image ammoIconImage;
    private Sprite ammoIconIdle, ammoIconReload;   // у темы (Lvl3): ящик, при перезарядке -- открытый с лентой
    public Image AmmoIcon => ammoIconImage;

    private RectTransform messagesRoot;
    private readonly List<(Text text, float time)> messages = new List<(Text, float)>();
    private const float MessageLifetime = 2.5f;

    private Image damageFlash;

    void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Start()
    {
        if (inventory == null) inventory = FindFirstObjectByType<Inventory>();
        if (health == null) health = FindFirstObjectByType<PlayerHealth>();
        if (effects == null) effects = FindFirstObjectByType<PlayerStatusEffects>();
        if (weaponSwitcher == null) weaponSwitcher = FindFirstObjectByType<WeaponSwitcher>(FindObjectsInactive.Include);

        Theme = LevelUiTheme.For(uiFromScene ? LevelUiTheme.StyleForScene(gameObject.scene.name) : uiStyle);

        EnsureEventSystem();
        BuildCanvas();
        BuildCrosshair();
        BuildDamageFlash();
        portrait = PlayerPortrait.Create(root, health, Theme);
        hudLeft = portrait.RightEdge + 16f;
        LowSign = LowHealthSign.Create(root, health, new Vector2(portrait.CenterX, portrait.TopEdge + 74f), 130f);   // мало HP -- «курить можно»
        if (HasPixelBars) BuildPixelBoost();
        else BuildBoost();
        BuildAmmo();
        BuildMessages();
        if (inventory != null)
        {
            QuestDirector.SyncNow();                         // журнал заданий -- по сюжету (QuestBook)
            LevelUiStyle level = Theme != null ? Theme.style : LevelUiStyle.Default;
            Paper = InventoryPaper.Create(root, inventory, Theme ?? LevelUiTheme.For(LevelUiStyle.Forest), font, QuestLog.Current, level);
            Weapons = WeaponFrame.Create(root, inventory, weaponSwitcher, font, Theme);   // у Lvl3 -- черепа
            Wheel = ItemWheel.Create(root, inventory, health, font, Theme);   // уроборос -- только в лесу (Lvl1)
        }
        PauseMenu.Create(transform, health, inventory, Theme);
        DeathScreen.Create(transform, health);

        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }
        HudMessages.Posted += ShowMessage;
    }

    void OnDestroy()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }
        HudMessages.Posted -= ShowMessage;
    }

    void Update()
    {
        UpdateBoost();
        UpdateAmmo();
        UpdateMessages();
        if (crosshair != null) crosshair.alpha = 1f - RifleControls.AimAmount;   // прицелился автоматом -- перекрестие не нужно

        if (damageFlash != null && damageFlash.color.a > 0f)
        {
            Color c = damageFlash.color;
            c.a = Mathf.MoveTowards(c.a, 0f, Time.deltaTime * 1.2f);
            damageFlash.color = c;
        }
    }

    // ---------------- Build ----------------

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        es.transform.SetParent(transform, false);
    }

    private void BuildCanvas()
    {
        GameObject go = new GameObject("HUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;
    }

    private CanvasGroup crosshair;

    private void BuildCrosshair()
    {
        RectTransform ch = NewRect("Crosshair", root);
        crosshair = ch.gameObject.AddComponent<CanvasGroup>();
        Place(ch, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        const float gap = 6f, len = 10f, thick = 2f;
        Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        foreach (Vector2 d in dirs)
        {
            Image line = NewImage("Tick", ch, Color.white);
            Vector2 size = d.x != 0 ? new Vector2(len, thick) : new Vector2(thick, len);
            Place(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), d * (gap + len * 0.5f), size);
            line.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
        }
    }

    private void BuildDamageFlash()
    {
        damageFlash = NewImage("DamageFlash", root, new Color(0.8f, 0f, 0f, 0f));
        Stretch(damageFlash.rectTransform);
    }

    // Энергетик -- полоска внизу справа от портрета, видна, пока действует (здоровье показывает сам портрет)
    private void BuildBoost()
    {
        const float w = 420f;
        boostRoot = NewRect("Boost", root).gameObject;
        RectTransform b = (RectTransform)boostRoot.transform;
        Place(b, Vector2.zero, Vector2.zero, new Vector2(hudLeft + w * 0.5f, 50f), new Vector2(w, 10f));
        Image bFrame = NewImage("Frame", b, new Color(0f, 0f, 0f, 0.7f));
        Stretch(bFrame.rectTransform, -2f);
        boostFillRect = NewImage("Fill", b, boostColor).rectTransform;
        FillRect(boostFillRect, 1f);
        boostText = NewText("Text", b, 18, TextAnchor.LowerLeft, boostColor);
        Place(boostText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, 16f), new Vector2(300f, 24f));
        boostRoot.SetActive(false);
    }

    // Энергетик из Pixel UI pack: рамка 42x11, полоска 34x5 со сдвигом (4, 3). Пиксели увеличены в pixelScale раз.
    private void BuildPixelBoost()
    {
        float ks = pixelScale * 0.8f;
        Vector2 smallSize = new Vector2(42f, 11f) * ks;
        boostRoot = NewRect("Boost", root).gameObject;
        RectTransform b = (RectTransform)boostRoot.transform;
        Place(b, Vector2.zero, Vector2.zero, new Vector2(hudLeft, 36f) + smallSize * 0.5f, smallSize);
        PixelImage("Frame", b, smallFrame, Vector2.zero, smallSize);
        Vector2 sPos = new Vector2(4f, 3f) * ks, sSize = new Vector2(34f, 5f) * ks;
        PixelImage("Empty", b, smallEmpty, sPos, sSize);
        boostFillImage = FilledImage(PixelImage("Fill", b, boostFill, sPos, sSize));
        boostText = NewText("Text", b, 18, TextAnchor.LowerLeft, boostColor);
        Place(boostText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, 14f), new Vector2(300f, 24f));
        boostRoot.SetActive(false);
    }

    private Image PixelImage(string name, RectTransform parent, Sprite sprite, Vector2 bottomLeft, Vector2 size)
    {
        Image img = NewImage(name, parent, Color.white);
        img.sprite = sprite;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = bottomLeft;
        rt.sizeDelta = size;
        return img;
    }

    private static Image FilledImage(Image img)
    {
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        return img;
    }

    private void BuildAmmo()
    {
        ammoRoot = NewRect("Ammo", root).gameObject;
        RectTransform a = (RectTransform)ammoRoot.transform;
        Place(a, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-190f, 70f), new Vector2(320f, 90f));

        ammoIconIdle = ammoIcon;
        Sprite own = Theme != null ? Theme.Load(Theme.ammoIcon) : null;
        if (own != null)
        {
            ammoIconIdle = own;
            ammoIconReload = Theme.Load(Theme.ammoIconReload);
        }
        if (ammoIconIdle != null)
        {
            Image icon = NewImage("Icon", a, Color.white);
            icon.sprite = ammoIconIdle;
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(own != null ? 30f : 40f, 0f),
                own != null ? new Vector2(96f, 84f) : new Vector2(70f, 80f));
            ammoIconImage = icon;
        }

        ammoMagText = NewText("Mag", a, 72, TextAnchor.MiddleRight, Color.white);
        Place(ammoMagText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(100f, 90f));
        ammoReserveText = NewText("Reserve", a, 36, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.7f));
        Place(ammoReserveText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(260f, -8f), new Vector2(120f, 60f));

        reloadText = NewText("Reload", a, 22, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.3f));
        reloadText.text = "ПЕРЕЗАРЯДКА...";
        Place(reloadText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(300f, 30f));
        reloadText.gameObject.SetActive(false);

        ammoRoot.SetActive(false);
    }

    private void BuildMessages()
    {
        messagesRoot = NewRect("Messages", root);
        Place(messagesRoot, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(232f, 0f), new Vector2(400f, 300f));
    }

    // ---------------- Update ----------------

    private void UpdateBoost()
    {
        if (boostRoot == null) return;
        bool active = effects != null && effects.SpeedBoostRemaining > 0f;
        if (boostRoot.activeSelf != active) boostRoot.SetActive(active);
        if (!active) return;
        float v = effects.SpeedBoostRemaining / Mathf.Max(0.01f, effects.SpeedBoostTotal);
        if (boostFillImage != null) boostFillImage.fillAmount = v;
        else FillRect(boostFillRect, v);
        boostText.text = $"ЭНЕРГЕТИК  x{effects.SpeedMultiplier:0.#}  {effects.SpeedBoostRemaining:0.0}с";
    }

    private void UpdateAmmo()
    {
        if (ammoRoot == null) return;

        Transform w = weaponSwitcher != null ? weaponSwitcher.CurrentWeapon : null;
        if (w != lastWeaponTransform)
        {
            lastWeaponTransform = w;
            currentWeapon = w != null ? w.GetComponent<Weapon>() : null;
            lastMag = lastReserve = -1;
        }

        bool show = currentWeapon != null;
        if (ammoRoot.activeSelf != show) ammoRoot.SetActive(show);
        if (!show) return;

        int mag = currentWeapon.CurrentAmmo;
        int reserve = currentWeapon.InfiniteReserve ? -2 : currentWeapon.ReserveAmmo;
        if (mag != lastMag || reserve != lastReserve)
        {
            lastMag = mag;
            lastReserve = reserve;
            ammoMagText.text = mag.ToString();
            ammoMagText.color = mag == 0 ? new Color(1f, 0.3f, 0.25f) : Color.white;
            ammoReserveText.text = reserve == -2 ? "/ ∞" : "/ " + reserve;
            ammoReserveText.color = reserve == 0 ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.85f, 0.7f);
        }
        reloadText.gameObject.SetActive(currentWeapon.IsReloading);
        if (ammoIconImage != null && ammoIconReload != null)
            ammoIconImage.sprite = currentWeapon.IsReloading ? ammoIconReload : ammoIconIdle;
    }

    private void UpdateMessages()
    {
        for (int i = messages.Count - 1; i >= 0; i--)
        {
            (Text text, float time) = messages[i];
            float age = Time.time - time;
            if (age > MessageLifetime)
            {
                Destroy(text.gameObject);
                messages.RemoveAt(i);
                continue;
            }
            Color c = text.color;
            c.a = Mathf.Clamp01((MessageLifetime - age) / 0.5f);
            text.color = c;
        }
        for (int i = 0; i < messages.Count; i++)
            messages[i].text.rectTransform.anchoredPosition = new Vector2(0f, -i * 30f);
    }

    // ---------------- Events ----------------

    private void ShowMessage(string msg)
    {
        if (messagesRoot == null) return;
        Text t = NewText("Msg", messagesRoot, 24, TextAnchor.MiddleLeft, new Color(1f, 0.95f, 0.8f));
        t.text = msg;
        KeyText.Attach(t);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(400f, 30f);
        messages.Insert(0, (t, Time.time));
        while (messages.Count > 6)
        {
            Destroy(messages[messages.Count - 1].text.gameObject);
            messages.RemoveAt(messages.Count - 1);
        }
    }

    private void OnDamaged(float amount)
    {
        if (damageFlash == null) return;
        Color c = damageFlash.color;
        c.a = Mathf.Clamp(c.a + 0.15f + amount * 0.01f, 0f, 0.45f);
        damageFlash.color = c;
    }

    private void OnDied()
    {
        if (inventory != null) inventory.SetOpen(false);
        PlayerInputLock.Locked = true;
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
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text NewText(string name, Transform parent, int size, TextAnchor align, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        rt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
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

    // Полоска, заполненная слева на долю v (без спрайтов, через якоря)
    private static void FillRect(RectTransform rt, float v)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
