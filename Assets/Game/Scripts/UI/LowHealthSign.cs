using UnityEngine;
using UnityEngine.UI;

// Мало здоровья (не больше threshold от максимума) -- над портретом появляется знак «курить можно»
// (Resources/UI/LowHealth/smoking_sign.png, режет tools/sprites/low_health_sign.py): намёк, что пора покурить и
// подлечиться. Плавно проявляется и «дышит», пока здоровье низкое; вылечился или умер -- плавно гаснет.
// Ставит GameHUD.
public class LowHealthSign : MonoBehaviour
{
    public const string TexturePath = "UI/LowHealth/smoking_sign";

    [Range(0f, 1f)] public float threshold = 0.3f;
    public float fadeTime = 0.35f;
    public float pulse = 0.08f, pulseSpeed = 4f;

    public PlayerHealth health;
    public RawImage image;

    public bool Shown { get; private set; }
    public float Alpha { get; private set; }

    public static LowHealthSign Create(RectTransform canvas, PlayerHealth health, Vector2 center, float size)
    {
        var tex = Resources.Load<Texture2D>(TexturePath);
        var go = new GameObject("LowHealthSign", typeof(RectTransform), typeof(RawImage));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvas, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = center;
        rt.sizeDelta = Vector2.one * size;
        var sign = go.AddComponent<LowHealthSign>();
        sign.health = health;
        sign.image = go.GetComponent<RawImage>();
        sign.image.texture = tex;
        sign.image.raycastTarget = false;
        sign.Apply(0f, 0f);
        return sign;
    }

    public static bool IsLow(float hp, float max, float threshold) => max > 0f && hp > 0f && hp <= max * threshold;

    void Update()
    {
        Shown = health != null && !health.IsDead && IsLow(health.Health, health.maxHealth, threshold);
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime);
        Alpha = Mathf.MoveTowards(Alpha, Shown ? 1f : 0f, step);
        Apply(Alpha, Time.unscaledTime);
    }

    private void Apply(float a, float t)
    {
        if (image == null) return;
        image.enabled = a > 0.001f && image.texture != null;
        image.color = new Color(1f, 1f, 1f, a);
        float s = 1f + Mathf.Sin(t * pulseSpeed) * pulse * a;
        image.rectTransform.localScale = new Vector3(s, s, 1f) * Mathf.Lerp(0.7f, 1f, a);
    }
}
