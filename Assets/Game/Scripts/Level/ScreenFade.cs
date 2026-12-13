using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Затемнение внутри сцены (перенос игрока в замок): экран темнеет, в темноте -- onBlack, потом светлеет.
// Время -- реальное. Одно на сцену, создаётся само.
public class ScreenFade : MonoBehaviour
{
    public static bool Busy { get; private set; }
    public static float Alpha => instance != null ? instance.black.color.a : 0f;
    private static ScreenFade instance;
    private Image black;

    public static void Run(Action onBlack, float fadeOut = 0.45f, float hold = 0.25f, float fadeIn = 0.6f)
    {
        if (instance == null)
        {
            var go = new GameObject("ScreenFade", typeof(RectTransform), typeof(Canvas));
            instance = go.AddComponent<ScreenFade>();
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 480;                  // над HUD и диалогом, под сменой сцены (500)
            instance.black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            instance.black.transform.SetParent(go.transform, false);
            instance.black.raycastTarget = false;
            RectTransform r = instance.black.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            instance.black.color = new Color(0f, 0f, 0f, 0f);
        }
        instance.StartCoroutine(instance.Play(onBlack, fadeOut, hold, fadeIn));
    }

    private IEnumerator Play(Action onBlack, float fadeOut, float hold, float fadeIn)
    {
        Busy = true;
        for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime) { Set(t / fadeOut); yield return null; }
        Set(1f);
        onBlack?.Invoke();
        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime) { Set(1f - t / fadeIn); yield return null; }
        Set(0f);
        Busy = false;
    }

    private void Set(float a) => black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));

    void OnDestroy()
    {
        if (instance == this) { instance = null; Busy = false; }
    }
}
