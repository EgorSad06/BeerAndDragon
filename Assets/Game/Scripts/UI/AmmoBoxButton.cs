using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Кнопка-ящик с патронами (пауза на Lvl3 «Война»): слева ящик, справа надпись. Навёл курсор -- ящик открывается
// (картинка с пулемётной лентой) и подпрыгивает, надпись светлеет и чуть отъезжает вправо; увёл -- ящик закрыт.
// Мышь ловит вся строка (ящик + надпись). Время -- unscaled: на паузе timeScale 0.
public class AmmoBoxButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image box;
    public Sprite closed, open;
    public Text label;
    public Color normal, hover;
    public float boxWidth = 150f;
    public float openWidthK = 1.12f;     // в открытом ящик левее и уже (лента торчит вправо) -- рисуем чуть шире

    public bool IsOpen => over;

    private bool over;
    private float k, openedAt = -10f, labelX;

    public void OnPointerEnter(PointerEventData e) => SetOver(true);
    public void OnPointerExit(PointerEventData e) => SetOver(false);

    void OnDisable()
    {
        SetOver(false);
        k = 0f;
        Apply();
    }

    public void SetOver(bool value)
    {
        if (value && !over) openedAt = Time.unscaledTime;
        over = value;
        ShowSprite(over && open != null ? open : closed, over && open != null ? openWidthK : 1f);
    }

    void Update()
    {
        k = Mathf.MoveTowards(k, over ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        Apply();
    }

    private void Apply()
    {
        if (box == null) return;
        float t = Time.unscaledTime - openedAt;
        float bounce = over ? Mathf.Sin(Mathf.Clamp01(t / 0.22f) * Mathf.PI) * 0.12f : 0f;   // крышка откинулась -- подскок
        float s = 1f + 0.05f * k + bounce;
        box.rectTransform.localScale = new Vector3(s, s, 1f);
        box.rectTransform.localRotation = Quaternion.Euler(0f, 0f, over ? Mathf.Sin(t * 40f) * 4f * Mathf.Exp(-t * 8f) : 0f);
        if (label != null)
        {
            label.color = Color.Lerp(normal, hover, k);
            label.rectTransform.anchoredPosition = new Vector2(labelX + 14f * k, 0f);
        }
    }

    private void ShowSprite(Sprite sprite, float widthK)
    {
        if (box == null || sprite == null) return;
        box.sprite = sprite;
        float w = boxWidth * widthK;
        box.rectTransform.sizeDelta = new Vector2(w, w * sprite.rect.height / sprite.rect.width);
    }

    // Строка: прозрачная подложка (ловит мышь, Button) -> ящик (низ на линии строки) + надпись справа.
    // pos -- левый край строки, по центру высоты.
    public static AmmoBoxButton Create(Transform parent, Sprite closed, Sprite open, Font font, string text, Vector2 pos,
        float boxWidth, Color textColor, Color hoverColor, UnityEngine.Events.UnityAction onClick)
    {
        float boxH = closed != null ? boxWidth * closed.rect.height / closed.rect.width : boxWidth * 0.75f;
        float labelW = 460f, gap = 28f;
        var go = new GameObject(text, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(boxWidth + gap + labelW, boxH + 16f);
        Image hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        var boxImage = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        boxImage.transform.SetParent(rt, false);
        boxImage.raycastTarget = false;
        boxImage.preserveAspect = true;
        if (closed == null) boxImage.color = new Color(0.3f, 0.36f, 0.2f);
        RectTransform br = boxImage.rectTransform;
        br.anchorMin = br.anchorMax = new Vector2(0f, 0.5f);
        br.pivot = new Vector2(0.5f, 0f);                          // ящик стоит на месте, открытый растёт вверх
        br.anchoredPosition = new Vector2(boxWidth * 0.5f, -boxH * 0.5f);
        br.sizeDelta = new Vector2(boxWidth, boxH);

        var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(rt, false);
        label.font = font;
        label.text = text;
        label.fontSize = Mathf.RoundToInt(boxWidth * 0.36f);
        label.alignment = TextAnchor.MiddleLeft;
        label.color = textColor;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        RectTransform lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0f, 0.5f);
        lr.pivot = new Vector2(0f, 0.5f);
        lr.anchoredPosition = new Vector2(boxWidth + gap, 0f);
        lr.sizeDelta = new Vector2(labelW, boxH);
        label.gameObject.AddComponent<Outline>().effectColor = new Color(0.05f, 0.06f, 0.02f, 0.95f);
        label.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);

        Button b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(onClick);

        var a = go.AddComponent<AmmoBoxButton>();
        a.box = boxImage;
        a.closed = closed;
        a.open = open;
        a.label = label;
        a.normal = textColor;
        a.hover = hoverColor;
        a.boxWidth = boxWidth;
        a.labelX = boxWidth + gap;
        a.ShowSprite(closed, 1f);
        return a;
    }
}
