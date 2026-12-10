using System;
using System.Collections.Generic;

// Флаги сюжета («Арлекино обиделся», «друзья Арлекино освободились», ...): одни на всю игру, переживают смену сцен,
// новая игра -- пустые. Ставят их реплики диалогов (Dialogue.Line.setFlag) и события уровня; по ним выбирается,
// с какой реплики НПС начинает разговор (Dialogue.Line.condition), и меняется уровень (HarlequinMood, YogaClass, SceneEntrance).
// Условие -- флаги через запятую, все должны стоять; «!флаг» -- флага быть не должно. Пустое условие -- всегда да.
public static class GameFlags
{
    private static readonly HashSet<string> flags = new HashSet<string>();

    // Поставили или сняли флаг (имя флага)
    public static event Action<string> Changed;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart() { flags.Clear(); Changed = null; }

    public static bool Has(string flag) => !string.IsNullOrEmpty(flag) && flags.Contains(flag.Trim());

    // Поставить флаги (можно несколько через запятую); false -- все уже стояли
    public static bool Set(string list)
    {
        bool any = false;
        foreach (string f in Split(list))
            if (flags.Add(f)) { any = true; Changed?.Invoke(f); }
        return any;
    }

    public static bool Unset(string flag)
    {
        if (string.IsNullOrEmpty(flag) || !flags.Remove(flag.Trim())) return false;
        Changed?.Invoke(flag.Trim());
        return true;
    }

    // Новая игра
    public static void Clear()
    {
        var was = new List<string>(flags);
        flags.Clear();
        foreach (string f in was) Changed?.Invoke(f);
    }

    public static IEnumerable<string> All => flags;

    // Условие «a,b,!c»: a и b стоят, c -- нет
    public static bool Check(string condition)
    {
        foreach (string part in Split(condition))
        {
            bool not = part.StartsWith("!");
            string f = not ? part.Substring(1).Trim() : part;
            if (f.Length == 0) continue;
            if (flags.Contains(f) == not) return false;
        }
        return true;
    }

    private static IEnumerable<string> Split(string list)
    {
        if (string.IsNullOrEmpty(list)) yield break;
        foreach (string p in list.Split(','))
        {
            string t = p.Trim();
            if (t.Length > 0) yield return t;
        }
    }
}
