using UnityEngine;

// Отладочные фигуры (невидимые стены, зоны событий и спавна, рельсы, радиусы атак): в редакторе видны как раньше,
// а во время игры -- только в окне Scene. В окне Game (плейтест с включённой кнопкой Gizmos) их нет.
public static class DebugGizmos
{
    public static bool Hidden
    {
        get
        {
#if UNITY_EDITOR
            return Application.isPlaying && UnityEditor.SceneView.currentDrawingSceneView == null;
#else
            return true;
#endif
        }
    }
}
