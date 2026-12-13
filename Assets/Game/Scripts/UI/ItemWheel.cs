using UnityEngine;
using UnityEngine.UI;

// Колесо предметов на Tab: держишь Tab -- посреди экрана диск (не крутится; в лесу его и лучей нет), три сектора: слева сверху энергетик,
// справа сверху виски, снизу сигареты (картинки -- Resources/UI/Hud, режет tools/sprites/hud_wheel.py). Кольцо-уроборос
// вокруг -- только на Lvl1 (лес); у уровня с темой середина и разделители свои (Lvl3: граната, линии хаки). Курсор не показывается: мышь в момент нажатия -- «ноль», куда её повёл, тот сектор
// и выбран: предмет заметно крупнее, в лучах и дёргается, когда его выбрали. Количество -- сбоку, подписей нет.
// Отпустил Tab -- выбранный предмет применяется (Inventory.UseItem); не повёл мышь или Esc -- ничего.
// Пока колесо открыто, камера и оружие стоят (сами смотрят ItemWheel.IsOpen), ходить можно. Предмета нет -- он серый, «x0».
// Строит GameHUD.
public class ItemWheel : MonoBehaviour
{
    public const string Res = "UI/Hud/";

    // Сектора по часовой от «двенадцати»: граница сверху (90°), слева снизу (210°), справа снизу (330°)
    public struct Entry
    {
        public ItemDefinition.ConsumableEffect effect;
        public string label, sprite;
        public float angle;          // центр сектора, градусы (0 -- вправо, против часовой)
    }

    public static readonly Entry[] Entries =
    {
        new Entry { effect = ItemDefinition.ConsumableEffect.SpeedBoost, label = "Ред Булл", sprite = "wheel_redbull", angle = 150f },
        new Entry { effect = ItemDefinition.ConsumableEffect.Heal, label = "Сигареты", sprite = "wheel_cigarettes", angle = 270f },
        new Entry { effect = ItemDefinition.ConsumableEffect.DamageBoost, label = "Виски", sprite = "wheel_whiskey", angle = 30f },
    };
    public static readonly float[] Borders = { 90f, 210f, 330f };

    public KeyCode key = KeyCode.Tab;
    public float mouseGain = 0.25f;      // сколько «радиусов» даёт единица сырого Mouse X/Y
    public float deadZone = 0.3f;
    public float radius = 186f, ringSize = 720f, discSize = 205f, itemHeight = 112f;   // дырка кольца -- ~0.38 его ширины
    public float selectedScale = 1.75f;
    public bool showRing;                // уроборос -- для Lvl1
    private LevelUiTheme theme;

    public static bool IsOpen { get; private set; }
    public Vector2 Pointer { get; set; }
    public int Selected => Sector(Pointer, deadZone);
    [System.NonSerialized] public bool forceHeld;   // тесты: Tab как будто зажат
    public Inventory inventory;
    public PlayerHealth health;

    private RectTransform root, disc;
    private CanvasGroup group;
    private Image dim;
    private Image[] icons;
    private Text[] counts;
    private RawImage rays;
    private float openTime;
    private int lastSel = -1;
    private float selTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() => IsOpen = false;

    // Сектор по направлению мыши; -1 -- мышь почти не сдвинули
    public static int Sector(Vector2 v, float dead)
    {
        if (v.magnitude < dead) return -1;
        float a = Mathf.Repeat(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 360f);
        if (a >= Borders[0] && a < Borders[1]) return 0;
        if (a >= Borders[1] && a < Borders[2]) return 1;
        return 2;
    }

    public static ItemWheel Create(RectTransform canvas, Inventory inventory, PlayerHealth health, Font font, LevelUiTheme theme)
    {
        var go = new GameObject("ItemWheel", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        var w = go.AddComponent<ItemWheel>();
        w.inventory = inventory;
        w.health = health;
        w.theme = theme;
        w.showRing = theme != null && theme.style == LevelUiStyle.Forest;
        w.Build(canvas, font);
        return w;
    }

    private void Build(RectTransform canvas, Font font)
    {
        // компонент живёт на всегда включённом объекте во весь экран, показываются его дети (затемнение и колесо)
        var holder = (RectTransform)transform;
        holder.anchorMin = Vector2.zero; holder.anchorMax = Vector2.one;
        holder.offsetMin = holder.offsetMax = Vector2.zero;
        dim = NewImage("WheelDim", holder, new Color(0.05f, 0.02f, 0.1f, 0.5f));
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;

        root = (RectTransform)NewImage("Wheel", holder, Color.clear).transform;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = Vector2.one * ringSize;
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;

        if (showRing) Sprite(NewImage("Ring", root, Color.white), "wheel_ring", Vector2.zero, Vector2.one * ringSize);

        // разделители, как на эскизе: фиолетовые лучи от диска наружу (у темы -- своя картинка, толщина -- по её форме);
        // в лесу (уроборос) -- ни лучей, ни диска: только змея и предметы
        Sprite lineSprite = theme != null ? theme.Load(theme.wheelLine) : null;
        foreach (float a in showRing ? new float[0] : Borders)
        {
            Color lineColor = theme != null && theme.wheelLineColor.a > 0f ? theme.wheelLineColor : new Color(0.38f, 0.25f, 0.75f, 0.95f);
            Image line = NewImage("Line", root, lineSprite != null ? Color.white : lineColor);
            RectTransform lr = line.rectTransform;
            lr.pivot = new Vector2(0f, 0.5f);
            lr.anchoredPosition = Vector2.zero;
            float len = ringSize * 0.5f - 18f;
            lr.sizeDelta = new Vector2(len, 9f);
            if (lineSprite != null)
            {
                line.sprite = lineSprite;
                len = ringSize * 0.42f;
                lr.sizeDelta = new Vector2(len, len * lineSprite.rect.height / lineSprite.rect.width);
            }
            lr.localRotation = Quaternion.Euler(0f, 0f, a);
        }

        rays = new GameObject("Rays", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        rays.transform.SetParent(root, false);
        rays.texture = PickupGlow.RaysTexture();
        rays.raycastTarget = false;
        rays.rectTransform.sizeDelta = Vector2.one * itemHeight * 2.6f;

        if (!showRing)
        {
            disc = (RectTransform)NewImage("Disc", root, Color.white).transform;
            Sprite(disc.GetComponent<Image>(), "wheel_disc", Vector2.zero, Vector2.one * discSize);
            Sprite center = theme != null ? theme.Load(theme.wheelCenter) : null;
            if (center != null)
            {
                disc.GetComponent<Image>().sprite = center;
                disc.sizeDelta = Vector2.one * discSize * 1.05f;
            }
        }

        icons = new Image[Entries.Length];
        counts = new Text[Entries.Length];
        for (int i = 0; i < Entries.Length; i++)
        {
            Vector2 c = Dir(Entries[i].angle) * radius;
            icons[i] = NewImage("Item_" + Entries[i].sprite, root, Color.white);
            Sprite(icons[i], Entries[i].sprite, c, new Vector2(itemHeight, itemHeight));
            icons[i].preserveAspect = true;
            // количество -- справа внизу от картинки (по её настоящей ширине)
            Sprite sp = icons[i].sprite;
            float half = sp != null ? itemHeight * sp.rect.width / sp.rect.height * 0.5f : itemHeight * 0.3f;
            counts[i] = NewText("Count", icons[i].rectTransform, font, 26, TextAnchor.MiddleLeft);
            RectTransform cr = counts[i].rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.pivot = new Vector2(0f, 0.5f);
            cr.anchoredPosition = new Vector2(half + 4f, -itemHeight * 0.32f);
            cr.sizeDelta = new Vector2(70f, 34f);
        }


        SetVisible(false);
    }

    void Update()
    {
        if (!IsOpen)
        {
            if (Input.GetKeyDown(KeyBindings.Map(key)) && CanOpen()) Open();
            return;
        }
        bool dead = health != null && health.IsDead;
        if (dead || PauseMenu.IsPaused || DialogueBox.IsOpen || Input.GetKeyDown(KeyCode.Escape)) { Release(false); return; }

        Pointer = Vector2.ClampMagnitude(Pointer + new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * mouseGain, 1f);
        if (!forceHeld && !Input.GetKey(KeyBindings.Map(key))) { Release(true); return; }
        Refresh();
    }

    private bool CanOpen()
    {
        if (inventory == null || inventory.IsOpen || inventory.IsBusy) return false;
        if (health != null && health.IsDead) return false;
        return !PlayerInputLock.Locked && !PauseMenu.IsPaused && !DialogueBox.IsOpen && !SpecialItemReveal.IsOpen;
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        Pointer = Vector2.zero;
        openTime = Time.unscaledTime;
        SetVisible(true);
        Refresh();
    }

    // apply -- применить выбранное (отпустили Tab); false -- просто закрыть. Возвращает, применили ли что-то
    public bool Release(bool apply)
    {
        if (!IsOpen) return false;
        int sel = Selected;
        IsOpen = false;
        SetVisible(false);
        if (!apply || sel < 0 || inventory == null) return false;
        ItemDefinition item = inventory.FindConsumable(Entries[sel].effect);
        if (item == null)
        {
            HudMessages.Post($"{Entries[sel].label}: нету");
            return false;
        }
        return inventory.UseItem(item);
    }

    public int Count(int i)
    {
        ItemDefinition item = inventory != null ? inventory.FindConsumable(Entries[i].effect) : null;
        return item != null ? inventory.CountOf(item) : 0;
    }

    private void Refresh()
    {
        int sel = Selected;
        float t = Time.unscaledTime;
        float k = Mathf.Clamp01((t - openTime) / 0.12f);
        group.alpha = k;
        dim.color = new Color(0.05f, 0.02f, 0.1f, 0.5f * k);
        root.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - k) * (1f - k));
        if (sel != lastSel) { lastSel = sel; selTime = t; }   // выбрали -- предмет дёргается
        float jt = t - selTime, jerk = Mathf.Exp(-jt * 9f);

        for (int i = 0; i < Entries.Length; i++)
        {
            int n = Count(i);
            bool on = i == sel;
            icons[i].color = n > 0 ? (on || sel < 0 ? Color.white : new Color(0.75f, 0.75f, 0.8f, 0.85f)) : new Color(0.55f, 0.55f, 0.6f, 0.75f);
            float target = on ? selectedScale : 1f;
            float s = Mathf.Lerp(icons[i].rectTransform.localScale.x, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f));
            RectTransform ir = icons[i].rectTransform;
            ir.localScale = new Vector3(s, s, 1f);
            Vector2 home = Dir(Entries[i].angle) * radius;
            if (on)
            {
                // рывок при выборе (затухает) и чуть заметная дрожь, пока выбран
                float rot = Mathf.Sin(jt * 55f) * 16f * jerk + Mathf.Sin(t * 13f) * 1.5f;
                Vector2 shake = new Vector2(Mathf.Sin(jt * 70f), Mathf.Cos(jt * 63f)) * 7f * jerk;
                ir.localRotation = Quaternion.Euler(0f, 0f, rot);
                ir.anchoredPosition = home + shake;
            }
            else
            {
                ir.localRotation = Quaternion.identity;
                ir.anchoredPosition = home;
            }
            counts[i].text = "x" + n;
            counts[i].color = n > 0 ? Color.white : new Color(1f, 0.55f, 0.5f);
        }

        rays.enabled = sel >= 0;
        if (sel >= 0)
        {
            rays.rectTransform.anchoredPosition = Dir(Entries[sel].angle) * radius;
            rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 25f);
            rays.color = Count(sel) > 0 ? new Color(1f, 0.97f, 0.88f, 0.9f) : new Color(1f, 0.5f, 0.45f, 0.5f);
        }
    }

    private void SetVisible(bool on)
    {
        root.gameObject.SetActive(on);
        dim.gameObject.SetActive(on);
        if (on) { group.alpha = 0f; dim.color = Color.clear; }
    }

    void OnDisable()
    {
        IsOpen = false;
    }

    // ---------------- helpers ----------------

    private static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

    private static void Sprite(Image img, string name, Vector2 pos, Vector2 size)
    {
        img.sprite = Resources.Load<Sprite>(Res + name);   // спрайты без подгонки к степени двойки (PortraitTextureImporter)
        img.preserveAspect = true;
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Text NewText(string name, Transform parent, Font font, int size, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        go.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
        return t;
    }
}
