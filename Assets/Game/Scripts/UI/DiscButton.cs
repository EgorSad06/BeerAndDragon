using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Кнопка-диск (пауза на Lvl2 «В голове у кота»): компакт-диск с надписью поверх.
// Как карточки меню, «левитирует» при наведении (MenuButtonHover + MenuCardTilt), а сам диск всё время
// медленно крутится и раскручивается, пока курсор на нём (надпись не крутится). Время -- unscaled: пауза стоит.
public class DiscButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public RectTransform disc;
    public float idleSpeed = 25f;       // град/с
    public float hoverSpeed = 420f;
    public float accel = 4f;

    private bool over;
    private float speed, angle;

    public void OnPointerEnter(PointerEventData e) => over = true;
    public void OnPointerExit(PointerEventData e) => over = false;
    void OnDisable() => over = false;

    void Update()
    {
        if (disc == null) return;
        float dt = Time.unscaledDeltaTime;
        speed = Mathf.Lerp(speed, over ? hoverSpeed : idleSpeed, 1f - Mathf.Exp(-dt * accel));
        angle = Mathf.Repeat(angle - speed * dt, 360f);   // по часовой
        disc.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // Тень (тот же диск, чёрный, ловит мышь и стоит на месте) -> карточка (поднимается) -> диск + надпись
    public static Button Create(Transform parent, Sprite sprite, Font font, string label, Vector2 pos, float diameter,
        Color textColor, Color hoverColor, UnityEngine.Events.UnityAction onClick)
    {
        Vector2 size = Vector2.one * diameter;
        Image shadow = NewRect(label, parent, pos, size).gameObject.AddComponent<Image>();
        shadow.sprite = sprite;
        shadow.color = new Color(0f, 0f, 0f, 0f);
        shadow.raycastTarget = true;

        RectTransform card = NewRect("Card", shadow.transform, Vector2.zero, size);
        Image discImage = NewRect("Disc", card, Vector2.zero, size).gameObject.AddComponent<Image>();
        discImage.sprite = sprite;
        discImage.raycastTarget = false;
        if (sprite == null) discImage.color = new Color(0.6f, 0.75f, 0.95f);

        Text t = NewRect("Label", card, Vector2.zero, new Vector2(diameter * 1.6f, diameter * 0.4f)).gameObject.AddComponent<Text>();
        t.font = font;
        t.text = label;
        t.fontSize = Mathf.RoundToInt(diameter * 0.24f);
        t.alignment = TextAnchor.MiddleCenter;
        t.color = textColor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0.1f, 0.05f, 0.25f, 0.95f);
        t.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);

        Button b = shadow.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(onClick);

        MenuButtonHover h = shadow.gameObject.AddComponent<MenuButtonHover>();
        h.card = card;
        h.shadow = shadow;
        h.label = t;
        h.normal = textColor;
        h.hover = hoverColor;

        shadow.gameObject.AddComponent<DiscButton>().disc = discImage.rectTransform;
        return b;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }
}
