using System;
using System.Collections.Generic;
using UnityEngine;

// Назначение клавиш (страница CONTROLS в настройках). Хранится в PlayerPrefs (bd.keys.<действие>), грузится до первой сцены.
// Каждое действие -- со своей клавишей по умолчанию (все разные). Скрипты по-прежнему держат в полях клавиши по
// умолчанию (useKey = E, jumpKey = Space...) и спрашивают Input через Map: Map(E) -- клавиша, назначенная сейчас на то
// действие, у которого E по умолчанию; клавиши не из таблицы (Esc, Z/X в йоге, F11) не меняются. Подсказки-картинки
// (KeyGlyphs) так же подменяют «E», «ПРОБЕЛ», «ЛКМ» на назначенные клавиши -- что написано, то и работает.
// Esc не назначается (он -- пауза и отмена). Назначил клавишу, занятую другим действием, -- они меняются местами.
public static class KeyBindings
{
    public enum Act
    {
        Forward, Back, Left, Right, Jump, Sprint, Slide, Interact,
        Attack, Aim, Reload, Pump, View, Journal, ItemWheel, Skate,
    }

    public struct Info
    {
        public Act act;
        public string label;       // на странице CONTROLS
        public KeyCode key;        // по умолчанию
    }

    public static readonly Info[] All =
    {
        new Info { act = Act.Forward, label = "FORWARD", key = KeyCode.W },
        new Info { act = Act.Back, label = "BACK", key = KeyCode.S },
        new Info { act = Act.Left, label = "LEFT", key = KeyCode.A },
        new Info { act = Act.Right, label = "RIGHT", key = KeyCode.D },
        new Info { act = Act.Jump, label = "JUMP / OK", key = KeyCode.Space },
        new Info { act = Act.Sprint, label = "SPRINT", key = KeyCode.LeftControl },
        new Info { act = Act.Slide, label = "SLIDE", key = KeyCode.LeftShift },
        new Info { act = Act.Interact, label = "INTERACT", key = KeyCode.E },
        new Info { act = Act.Attack, label = "ATTACK", key = KeyCode.Mouse0 },
        new Info { act = Act.Aim, label = "AIM", key = KeyCode.Mouse1 },
        new Info { act = Act.Reload, label = "RELOAD", key = KeyCode.R },
        new Info { act = Act.Pump, label = "PUMP", key = KeyCode.Q },
        new Info { act = Act.View, label = "VIEW / MODE", key = KeyCode.V },
        new Info { act = Act.Journal, label = "JOURNAL", key = KeyCode.J },
        new Info { act = Act.ItemWheel, label = "ITEM WHEEL", key = KeyCode.Tab },
        new Info { act = Act.Skate, label = "SKATE", key = KeyCode.T },
    };

    private const string Prefix = "bd.keys.";
    private static readonly Dictionary<Act, KeyCode> current = new Dictionary<Act, KeyCode>();
    private static readonly Dictionary<KeyCode, Act> byDefault = new Dictionary<KeyCode, Act>();

    public static event Action Changed;

    static KeyBindings()
    {
        foreach (Info i in All) byDefault[i.key] = i.act;
        foreach (Info i in All) current[i.act] = i.key;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init() => Load();

    public static void Load()
    {
        foreach (Info i in All)
        {
            int v = PlayerPrefs.GetInt(Prefix + i.act, (int)i.key);
            current[i.act] = Bindable((KeyCode)v) ? (KeyCode)v : i.key;
        }
        FixDuplicates();
    }

    public static KeyCode Key(Act a) => current.TryGetValue(a, out KeyCode k) ? k : Default(a);

    public static KeyCode Default(Act a)
    {
        foreach (Info i in All) if (i.act == a) return i.key;
        return KeyCode.None;
    }

    public static Info Of(Act a)
    {
        foreach (Info i in All) if (i.act == a) return i;
        return default;
    }

    // Клавиша по умолчанию -> назначенная сейчас (для полей useKey = E и т.п.); чужие клавиши -- как есть
    public static KeyCode Map(KeyCode k) => byDefault.TryGetValue(k, out Act a) ? Key(a) : k;

    // Чья клавиша по умолчанию -- такое действие (для подсказок)
    public static bool ActOfDefault(KeyCode k, out Act a) => byDefault.TryGetValue(k, out a);

    public static bool Down(Act a) => Input.GetKeyDown(Key(a));
    public static bool Held(Act a) => Input.GetKey(Key(a));
    public static bool Up(Act a) => Input.GetKeyUp(Key(a));

    // Оси ходьбы по назначенным клавишам (стрелки -- всегда тоже)
    public static float Horizontal() =>
        (Held(Act.Right) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Held(Act.Left) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
    public static float Vertical() =>
        (Held(Act.Forward) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Held(Act.Back) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);

    // Назначить: занятая другим действием клавиша меняется с ним местами. Ответ -- кому досталась старая клавиша (или null).
    public static Act? Rebind(Act a, KeyCode k)
    {
        if (!Bindable(k)) return null;
        KeyCode old = Key(a);
        Act? swapped = null;
        foreach (Info i in All)
            if (i.act != a && Key(i.act) == k) { current[i.act] = old; swapped = i.act; }
        current[a] = k;
        Save();
        return swapped;
    }

    public static void ResetToDefaults()
    {
        foreach (Info i in All) current[i.act] = i.key;
        Save();
    }

    public static bool IsDefault()
    {
        foreach (Info i in All) if (Key(i.act) != i.key) return false;
        return true;
    }

    // Что можно назначить: клавиатура и кнопки мыши; Esc и «нет» -- нельзя
    public static bool Bindable(KeyCode k) =>
        k != KeyCode.None && k != KeyCode.Escape && (k < KeyCode.JoystickButton0 || k > KeyCode.Joystick8Button19);

    // Клавиши, которые ждёт страница CONTROLS при назначении (по порядку -- первая нажатая)
    public static IEnumerable<KeyCode> Candidates()
    {
        for (KeyCode k = KeyCode.A; k <= KeyCode.Z; k++) yield return k;
        for (KeyCode k = KeyCode.Alpha0; k <= KeyCode.Alpha9; k++) yield return k;
        for (KeyCode k = KeyCode.F1; k <= KeyCode.F12; k++) yield return k;
        for (KeyCode k = KeyCode.Keypad0; k <= KeyCode.Keypad9; k++) yield return k;
        KeyCode[] more =
        {
            KeyCode.Space, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Tab, KeyCode.Backspace, KeyCode.Delete, KeyCode.Insert,
            KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown, KeyCode.CapsLock,
            KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Minus, KeyCode.Equals, KeyCode.Comma, KeyCode.Period, KeyCode.Slash, KeyCode.Semicolon, KeyCode.Quote,
            KeyCode.LeftBracket, KeyCode.RightBracket, KeyCode.Backslash, KeyCode.BackQuote,
            KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Mouse2, KeyCode.Mouse3, KeyCode.Mouse4,
        };
        foreach (KeyCode k in more) yield return k;
    }

    // Картинка клавиши в Resources/UI/Hud/Keys (tools/sprites/key_glyphs.py) или null -- тогда пишется текстом (Name)
    public static string Glyph(KeyCode k)
    {
        if (k >= KeyCode.A && k <= KeyCode.Z) return ((char)('a' + (k - KeyCode.A))).ToString();
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return "n" + (k - KeyCode.Alpha0);
        if (k >= KeyCode.F1 && k <= KeyCode.F12) return "f" + (k - KeyCode.F1 + 1);
        switch (k)
        {
            case KeyCode.Space: return "space";
            case KeyCode.Return: case KeyCode.KeypadEnter: return "enter";
            case KeyCode.Escape: return "esc";
            case KeyCode.Tab: return "tab";
            case KeyCode.LeftShift: case KeyCode.RightShift: return "shift";
            case KeyCode.LeftControl: case KeyCode.RightControl: return "ctrl";
            case KeyCode.LeftAlt: case KeyCode.RightAlt: return "alt";
            case KeyCode.Backspace: return "backspace";
            case KeyCode.CapsLock: return "caps";
            case KeyCode.UpArrow: return "arrowup";
            case KeyCode.DownArrow: return "arrowdown";
            case KeyCode.LeftArrow: return "arrowleft";
            case KeyCode.RightArrow: return "arrowright";
            case KeyCode.Minus: return "minus";
            case KeyCode.Equals: return "plus";
            case KeyCode.Mouse0: return "mouse_l";
            case KeyCode.Mouse1: return "mouse_r";
            case KeyCode.Mouse2: return "mouse_m";
        }
        return null;
    }

    // Короткое имя клавиши текстом (если картинки нет)
    public static string Name(KeyCode k)
    {
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString();
        if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "Num" + (int)(k - KeyCode.Keypad0);
        switch (k)
        {
            case KeyCode.Mouse0: return "LMB";
            case KeyCode.Mouse1: return "RMB";
            case KeyCode.Mouse2: return "MMB";
            case KeyCode.Mouse3: return "Mouse4";
            case KeyCode.Mouse4: return "Mouse5";
            case KeyCode.LeftControl: case KeyCode.RightControl: return "Ctrl";
            case KeyCode.LeftShift: case KeyCode.RightShift: return "Shift";
            case KeyCode.LeftAlt: case KeyCode.RightAlt: return "Alt";
            case KeyCode.Return: return "Enter";
            case KeyCode.PageUp: return "PgUp";
            case KeyCode.PageDown: return "PgDn";
            case KeyCode.BackQuote: return "`";
            case KeyCode.Comma: return ",";
            case KeyCode.Period: return ".";
            case KeyCode.Slash: return "/";
            case KeyCode.Backslash: return "\\";
            case KeyCode.Semicolon: return ";";
            case KeyCode.Quote: return "'";
            case KeyCode.LeftBracket: return "[";
            case KeyCode.RightBracket: return "]";
        }
        return k.ToString();
    }

    // После загрузки двух одинаковых быть не может (испорченные PlayerPrefs): второй -- его клавиша по умолчанию
    private static void FixDuplicates()
    {
        var used = new HashSet<KeyCode>();
        foreach (Info i in All)
        {
            if (!used.Add(current[i.act])) current[i.act] = i.key;
        }
        used.Clear();
        foreach (Info i in All)
            if (!used.Add(current[i.act]))
            {
                foreach (Info j in All) current[j.act] = j.key;    // совсем запутано -- всё по умолчанию
                return;
            }
    }

    private static void Save()
    {
        foreach (Info i in All) PlayerPrefs.SetInt(Prefix + i.act, (int)current[i.act]);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
