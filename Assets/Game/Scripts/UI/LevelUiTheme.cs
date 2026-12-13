using UnityEngine;

// У каждого уровня свой UI. Набор (рамки, фон бумажки инвентаря, кнопки паузы, цвета) выбирается по имени сцены:
//  - Lvl1 «Лес»: бумажка с синим орнаментом, предметы в рамках из костей, пауза -- рамки с руками (как в меню);
//  - Lvl2 «В голове у кота»: окно Win7 на голографической фольге, рамки с лягушками, портрет в розовой рамке
//    с котёнком, пауза -- кнопки-диски;
//  - Lvl3 «Война» (пока заглушка): журнал -- свиток в руках у смерти, рамка оружия из черепов, в колесе предметов
//    граната вместо диска и линии цвета хаки, портрет рыцаря -- в рамке из пулемётной ленты, патроны -- ящик
//    (при перезарядке -- открытый, с лентой),
//    пауза -- ящики с патронами, надпись справа, навёл -- ящик открывается;
//  - остальные сцены (SampleScene, Lvl2_Corridor, ...) -- темы нет (null): прежний HUD с кожаной сумкой.
// Картинки -- Resources/UI/Levels/<уровень>/, из макетов их режет tools/sprites/level_ui.py (Lvl3 -- lvl3_ui.py).
// Размеры -- в пикселях канваса 1920x1080 (как весь HUD).
public enum LevelUiStyle { Default, Forest, CatHead, War }

public enum PauseButtonStyle { Hands, Disc, AmmoBox }

public class LevelUiTheme
{
    public const string Root = "UI/Levels/";

    public LevelUiStyle style;
    public string folder;

    // --- Бумажка журнала заданий (J) ---
    public string paperTitle;
    public string paperSprite;              // рамка бумажки (у леса -- вся бумажка целиком)
    public bool paperSliced;                // тянуть по 9-slice (границы -- в .meta), иначе как есть
    public string paperBackground;          // фон под рамкой (у кота -- фольга), null -- без фона
    public Vector4 backgroundInsets;        // фон от краёв бумажки: left, bottom, right, top
    public Vector2 paperSize;
    public Vector4 contentInsets;           // содержимое (вкладки, ячейки, квесты) от краёв бумажки
    public bool hasCloseButton;             // крестик в заголовке окна закрывает инвентарь
    public Vector2 closeButtonCenter;       // от правого верхнего угла бумажки
    public Vector2 closeButtonSize;

    // --- Ячейки ---
    public int columns = 4;
    public float slotSize = 84f;
    public float slotSpacing = 10f;
    public string itemFrameSprite;
    public float itemFrameOutset = 6f;      // рамка чуть больше ячейки
    public float iconInset = 14f;

    // --- Цвета ---
    public Color ink = new Color(0.12f, 0.1f, 0.1f);
    public Color inkFaded = new Color(0.12f, 0.1f, 0.1f, 0.55f);
    public Color accent = new Color(0.85f, 0.62f, 0.2f, 0.95f);   // выбранное оружие
    public Color picked = new Color(0.3f, 0.65f, 0.95f, 0.95f);   // первый клик при обмене
    public Color slotBack = new Color(0f, 0f, 0f, 0.08f);
    public Color contentBack = Color.clear;                        // подложка под текст (на пёстрой фольге)
    public Color hotbarBack = new Color(0f, 0f, 0f, 0.35f);
    public Color hotbarKey = new Color(1f, 0.95f, 0.85f, 0.9f);

    // --- Портрет ---
    public string portraitFrame;            // null -- обычная рамка рыцаря
    public Rect portraitWindowPx;           // окно в картинке рамки, от левого нижнего угла
    public float portraitScale = 0.7f;

    // --- HUD (null -- общий из Resources/UI/Hud: рамка с лягушками, диск, фиолетовые линии, значок из GameHUD) ---
    public string weaponFrame;              // рамка оружия слева сверху
    public RectInt weaponFrameWindowPx;     // окно в ней, от левого верхнего угла
    public float weaponFrameScale = 0.72f;
    public string wheelCenter;              // середина колеса предметов (Tab) вместо диска
    public string wheelLine;                // разделители колеса вместо линий (картинка лёжа, тянется от центра)
    public Color wheelLineColor = Color.clear;   // цвет линий-разделителей (прозрачный -- обычный фиолетовый)
    public string ammoIcon, ammoIconReload; // значок патронов; при перезарядке -- второй

    // --- Пауза (Esc) ---
    public PauseButtonStyle pauseButtons = PauseButtonStyle.Hands;
    public string pauseButtonSprite;
    public string pauseButtonHoverSprite;   // AmmoBox: ящик открыт, пока курсор на кнопке
    public Color pauseText = new Color(0.12f, 0.1f, 0.1f);
    public Color pauseHover = new Color(0.55f, 0.08f, 0.1f);

    public Sprite Load(string name) => string.IsNullOrEmpty(name) ? null : Resources.Load<Sprite>(folder + name);

    // ---------------- Выбор по сцене ----------------

    public static LevelUiStyle StyleForScene(string sceneName)
    {
        switch (sceneName)
        {
            case "Lvl1": return LevelUiStyle.Forest;
            case "Lvl2": return LevelUiStyle.CatHead;
            case "Lvl2_Boombox": return LevelUiStyle.CatHead;   // музыкальный центр -- тоже в голове у кота
            case "Lvl3": return LevelUiStyle.War;
            case "Lvl3_Bridge": return LevelUiStyle.War;          // мост к башне -- тот же третий уровень
            case "Lvl3_Tower": return LevelUiStyle.War;           // крыша башни, финальный босс
            default: return LevelUiStyle.Default;
        }
    }

    public static LevelUiTheme For(LevelUiStyle style)
    {
        switch (style)
        {
            case LevelUiStyle.Forest: return Forest();
            case LevelUiStyle.CatHead: return CatHead();
            case LevelUiStyle.War: return War();
            default: return null;
        }
    }

    public static LevelUiTheme ForScene(string sceneName) => For(StyleForScene(sceneName));

    // ---------------- Наборы ----------------

    // Бумажка 666x1024 (вся картинка), пергамент внутри орнамента -- 16% по бокам и 10% сверху и снизу
    private static LevelUiTheme Forest()
    {
        Vector2 size = new Vector2(624f, 960f);
        return new LevelUiTheme
        {
            style = LevelUiStyle.Forest,
            folder = Root + "Lvl1/",
            paperTitle = "Котомка",
            paperSprite = "Paper",
            paperSize = size,
            contentInsets = new Vector4(size.x * 0.161f + 8f, size.y * 0.104f + 6f, size.x * 0.161f + 8f, size.y * 0.104f + 6f),
            columns = 4,
            slotSize = 80f,
            slotSpacing = 8f,
            itemFrameSprite = "ItemFrame",
            itemFrameOutset = 8f,
            iconInset = 16f,
            ink = new Color(0.13f, 0.16f, 0.32f),
            inkFaded = new Color(0.13f, 0.16f, 0.32f, 0.5f),
            accent = new Color(0.8f, 0.6f, 0.15f, 0.95f),
            slotBack = new Color(0.16f, 0.22f, 0.45f, 0.08f),
            hotbarBack = new Color(0.06f, 0.08f, 0.2f, 0.45f),
            pauseButtons = PauseButtonStyle.Hands,
        };
    }

    // Окно Win7 644x687 по 9-slice (заголовок 66, кнопки окна справа -- 236), под ним фольга
    private static LevelUiTheme CatHead()
    {
        return new LevelUiTheme
        {
            style = LevelUiStyle.CatHead,
            folder = Root + "Lvl2/",
            paperTitle = "Инвентарь.exe",
            paperSprite = "PaperFrame",
            paperSliced = true,
            paperBackground = "PaperBackground",
            backgroundInsets = new Vector4(18f, 18f, 18f, 62f),
            paperSize = new Vector2(620f, 940f),
            contentInsets = new Vector4(40f, 36f, 40f, 84f),
            hasCloseButton = true,
            closeButtonCenter = new Vector2(-67f, -22f),
            closeButtonSize = new Vector2(100f, 42f),
            columns = 5,
            slotSize = 92f,
            slotSpacing = 14f,
            itemFrameSprite = "ItemFrame",
            itemFrameOutset = 10f,
            iconInset = 16f,
            ink = new Color(0.16f, 0.1f, 0.3f),
            inkFaded = new Color(0.16f, 0.1f, 0.3f, 0.75f),
            contentBack = new Color(1f, 1f, 1f, 0.5f),
            accent = new Color(1f, 0.35f, 0.75f, 0.95f),
            picked = new Color(0.25f, 0.85f, 0.95f, 0.95f),
            slotBack = new Color(1f, 1f, 1f, 0.3f),
            hotbarBack = new Color(0.3f, 0.1f, 0.35f, 0.4f),
            portraitFrame = "PortraitFrame",
            portraitWindowPx = new Rect(47f, 49f, 390f, 380f),
            portraitScale = 0.8f,
            pauseButtons = PauseButtonStyle.Disc,
            pauseButtonSprite = "Disc",
            pauseText = Color.white,
            pauseHover = new Color(1f, 0.55f, 0.9f),
        };
    }

    // Смерть со свитком 647x731 (вся картинка), задания -- на свитке (x 160..455, y 335..595 от левого верхнего угла).
    // Рамка из черепов 512x449 (на череп ниже квадрата), окно -- 75..438 x 70..375; размером -- как рамка с лягушками
    // на Lvl2 (430x425 x 0.72: та же ширина 310, по высоте почти та же); рамка портрета из ленты 584x594 (печатает lvl3_ui.py).
    private static LevelUiTheme War()
    {
        const float k = 1.33f;                  // по высоте -- не больше 980 (Paper_FitsScreen)
        Color ink = new Color(0.11f, 0.07f, 0.05f);
        return new LevelUiTheme
        {
            style = LevelUiStyle.War,
            folder = Root + "Lvl3/",
            paperTitle = "Свиток",
            paperSprite = "Paper",
            paperSize = new Vector2(647f, 731f) * k,
            contentInsets = new Vector4(160f * k, (731f - 595f) * k, (647f - 455f) * k, 335f * k),
            ink = ink,
            inkFaded = new Color(ink.r, ink.g, ink.b, 0.55f),
            accent = new Color(0.6f, 0.1f, 0.07f, 0.95f),
            hotbarBack = new Color(0.1f, 0.12f, 0.06f, 0.45f),
            weaponFrame = "WeaponFrame",
            weaponFrameWindowPx = new RectInt(75, 70, 364, 306),  // печатает lvl3_ui.py
            weaponFrameScale = 0.605f,
            wheelCenter = "WheelCenter",
            wheelLineColor = new Color(0.78f, 0.7f, 0.42f, 0.9f),
            portraitFrame = "PortraitFrame",
            portraitWindowPx = new Rect(78f, 78f, 428f, 438f),   // печатает lvl3_ui.py
            portraitScale = 0.6f,
            ammoIcon = "AmmoBox",
            ammoIconReload = "AmmoBoxOpen",
            pauseButtons = PauseButtonStyle.AmmoBox,
            pauseButtonSprite = "AmmoBox",
            pauseButtonHoverSprite = "AmmoBoxOpen",
            pauseText = new Color(0.93f, 0.82f, 0.3f),             // жёлтая трафаретная краска, как на ящике
            pauseHover = new Color(1f, 0.97f, 0.85f),
        };
    }
}
