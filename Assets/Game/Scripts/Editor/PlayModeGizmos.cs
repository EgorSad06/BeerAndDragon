using System.Reflection;
using UnityEditor;
using UnityEngine;

// Во время игры в окне Game не рисуются никакие гизмо и значки: ни наши (невидимые стены, зоны -- см. DebugGizmos),
// ни встроенные значки Unity (лампочки источников света, камеры, звук). Кнопка Gizmos в окне Game на время игры
// выключается, после игры возвращается как была. В окне Scene всё видно как обычно.
// Нужны гизмо в игре -- Tools > BeerAndDragon > Gizmos In Play Mode (галочка, запоминается).
[InitializeOnLoad]
public static class PlayModeGizmos
{
    const string PrefKey = "BeerAndDragon.GizmosInPlayMode";
    const string MenuPath = "Tools/BeerAndDragon/Gizmos In Play Mode";
    const string SavedKey = "BeerAndDragon.GameViewGizmosBeforePlay";

    static readonly System.Type GameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
    static readonly PropertyInfo DrawGizmos = GameViewType?.GetProperty("drawGizmos", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    public static bool Supported => DrawGizmos != null && DrawGizmos.CanRead && DrawGizmos.CanWrite;

    static PlayModeGizmos()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode && !EditorPrefs.GetBool(PrefKey, false))
        {
            bool wasOn = false;
            foreach (EditorWindow w in GameViews())
            {
                wasOn |= (bool)DrawGizmos.GetValue(w);
                SetGizmos(w, false);
            }
            SessionState.SetBool(SavedKey, wasOn);                     // были включены -- вернуть после игры
        }
        else if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(SavedKey, false))
        {
            foreach (EditorWindow w in GameViews()) SetGizmos(w, true);
            SessionState.SetBool(SavedKey, false);
        }
    }

    public static EditorWindow[] GameViews()
    {
        if (!Supported) return new EditorWindow[0];
        Object[] found = Resources.FindObjectsOfTypeAll(GameViewType);
        var list = new EditorWindow[found.Length];
        for (int i = 0; i < found.Length; i++) list[i] = (EditorWindow)found[i];
        return list;
    }

    public static void SetGizmos(EditorWindow gameView, bool on)
    {
        if (!Supported || gameView == null) return;
        DrawGizmos.SetValue(gameView, on);
        gameView.Repaint();
    }

    [MenuItem(MenuPath)]
    static void Toggle() => EditorPrefs.SetBool(PrefKey, !EditorPrefs.GetBool(PrefKey, false));

    [MenuItem(MenuPath, true)]
    static bool ToggleCheck()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, false));
        return true;
    }
}
