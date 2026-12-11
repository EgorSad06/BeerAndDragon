using UnityEngine;

// Особый предмет на уровне: висит и крутится в столбе света; игрок коснулся -- экран особого предмета
// (SpecialItemReveal: на весь экран в 3D, аура, «вау»), кликнул по нему -- предмет в инвентаре, а этот исчезает.
// model -- как выглядит (и здесь, и на экране показа); если пусто -- берётся визуал этого объекта.
public class SpecialItemPickup : MonoBehaviour
{
    public ItemDefinition item;
    public int count = 1;
    public GameObject model;
    public string title;                      // пусто -- имя предмета
    [TextArea] public string description;     // пусто -- описание предмета
    public Color aura = new Color(1f, 0.78f, 0.25f);

    [Header("Вид на уровне")]
    public Transform visual;
    public float spinSpeed = 70f;
    public float bobHeight = 0.15f;

    public bool Taken { get; private set; }
    private bool shown;
    private Vector3 visualBase;

    public string Title => !string.IsNullOrEmpty(title) ? title : item != null ? item.displayName : name;
    public string Description => !string.IsNullOrEmpty(description) ? description : item != null ? item.description : "";

    void Start()
    {
        foreach (Collider c in GetComponents<Collider>()) c.isTrigger = true;
        if (visual != null) visualBase = visual.localPosition;
    }

    void Update()
    {
        if (visual == null) return;
        visual.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        visual.localPosition = visualBase + Vector3.up * (Mathf.Sin(Time.time * 2f) * bobHeight);
    }

    void OnTriggerEnter(Collider other)
    {
        if (shown || Taken) return;
        Inventory inv = other.GetComponentInParent<Inventory>();
        if (inv == null) return;
        Reveal(inv);
    }

    public void Reveal(Inventory inv)
    {
        if (shown) return;
        shown = true;
        GameObject look = model != null ? model : visual != null ? visual.gameObject : gameObject;
        SpecialItemReveal.Show(look, Title, Description, () => Take(inv), aura);
    }

    private void Take(Inventory inv)
    {
        Taken = true;
        if (item != null && inv != null) inv.Add(item, count);
        Destroy(gameObject);
    }
}
