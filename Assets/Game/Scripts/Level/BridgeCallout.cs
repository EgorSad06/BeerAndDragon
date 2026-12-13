using UnityEngine;

// Lvl3, мост к замку: игрок ступил на мост -- сзади окликает Астольфо («Господин рыцарь! Подождите ~~~»), подбегает,
// разговор (диалог callout), потом -- экран особого предмета с АК-47; забрал -- автомат в руках (WeaponGift), к нему
// патроны rifle (коробки AmmoPickup в замке), ворота замка поднимаются (gateLeaf вверх, gateBlock выключается),
// за ними -- вход в коридоры (CastleEntrance).
// Флаг GivenFlag: АК уже выдан -- при перезапуске уровня (смерть) автомат сразу в руках, ворота открыты, Астольфо не бежит.
public class BridgeCallout : MonoBehaviour
{
    public const string GivenFlag = "lvl3_ak";
    public enum State { Idle, Running, Talking, Reveal, Opening, Done }

    public Bounds trigger;                       // мост
    public DialogueNpc astolfo;
    public Dialogue callout;
    public Vector3 runFrom;                      // откуда прибегает (начало моста, за спиной у игрока)
    public float runSpeed = 6.5f;
    public float talkDistance = 2.2f;
    public string shout = "Господин рыцарь! Подождите ~~~";

    [Header("АК-47")]
    public GameObject weaponPrefab;              // оружие в руки (Weapon, имя -- item.weaponObjectName)
    public GameObject revealModel;               // модель на экране особого предмета
    public ItemDefinition item;
    public string revealTitle = "АК-47";
    [TextArea] public string revealDescription = "Автомат Калашникова. Колесо мыши -- сменить оружие, ЛКМ -- огонь очередью, R -- перезарядка. Патроны -- коробки «Automatic Ammo».";

    [Header("Ворота")]
    public Transform gateLeaf;
    public Collider gateBlock;
    public float gateRise = 9f;
    public float gateTime = 3f;

    public State Now { get; private set; } = State.Idle;
    public float GateOpen { get; private set; }  // 0..1

    private Vector3 leafHome;
    private bool started;
    private float hop;

    void Start()
    {
        if (gateLeaf != null) leafHome = gateLeaf.localPosition;
    }

    void Update()
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        Transform root = p.transform.root;
        if (!started)
        {
            started = true;
            if (GameFlags.Has(GivenFlag))
            {
                Give(true);
                SetGate(1f);
                Now = State.Done;
                return;
            }
        }
        switch (Now)
        {
            case State.Idle:
                if (!p.IsDead && !DialogueBox.IsOpen && trigger.Contains(root.position)) BeginRun();
                break;
            case State.Running:
                Run(root.position);
                break;
            case State.Talking:
                if (!DialogueBox.IsOpen) BeginReveal();
                break;
            case State.Opening:
                SetGate(Mathf.MoveTowards(GateOpen, 1f, Time.deltaTime / Mathf.Max(0.1f, gateTime)));
                if (GateOpen >= 1f) Now = State.Done;
                break;
        }
    }

    private void BeginRun()
    {
        Now = State.Running;
        ScreenCaption.Show("Астольфо: " + shout, 3f, new Color(1f, 0.6f, 0.8f));
        if (astolfo != null) astolfo.transform.position = Ground(runFrom);
    }

    private void Run(Vector3 player)
    {
        if (astolfo == null) { BeginTalk(); return; }
        Transform a = astolfo.transform;
        Vector3 to = player - a.position;
        to.y = 0f;
        if (to.magnitude <= talkDistance) { a.position = Ground(a.position); BeginTalk(); return; }
        hop += Time.deltaTime * 11f;
        Vector3 next = a.position + to.normalized * Mathf.Min(to.magnitude, runSpeed * Time.deltaTime);
        a.position = Ground(next) + Vector3.up * Mathf.Abs(Mathf.Sin(hop)) * 0.22f;     // вприпрыжку
    }

    private void BeginTalk()
    {
        Now = State.Talking;
        if (callout != null) DialogueBox.Get().Open(callout, astolfo);
    }

    private void BeginReveal()
    {
        Now = State.Reveal;
        if (revealModel == null) { OnAccepted(); return; }
        SpecialItemReveal.Show(revealModel, revealTitle, revealDescription, OnAccepted, new Color(1f, 0.6f, 0.8f));
    }

    private void OnAccepted()
    {
        Give(false);
        GameFlags.Set(GivenFlag);
        if (gateBlock != null) gateBlock.enabled = false;
        ScreenCaption.Show("Ворота замка поднимаются!", 3f, new Color(1f, 0.85f, 0.45f));
        Now = State.Opening;
    }

    private void Give(bool silent)
    {
        PlayerHealth p = PlayerReach.Player;
        Inventory inv = p != null ? p.transform.root.GetComponentInChildren<Inventory>() : null;
        if (inv == null) inv = FindFirstObjectByType<Inventory>();
        WeaponGift.Give(inv, weaponPrefab, item, true, silent);
    }

    private void SetGate(float k)
    {
        GateOpen = k;
        if (gateLeaf != null) gateLeaf.localPosition = leafHome + Vector3.up * gateRise * Mathf.SmoothStep(0f, 1f, k);
        if (gateBlock != null && k > 0f) gateBlock.enabled = false;
    }

    // Точка на мосту / земле под pos (мимо игрока и самой Астольфо)
    private Vector3 Ground(Vector3 pos)
    {
        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 6f, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 at = pos;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<PlayerHealth>() != null) continue;
            if (astolfo != null && h.collider.transform.IsChildOf(astolfo.transform)) continue;
            if (h.distance < best) { best = h.distance; at = h.point; }
        }
        return at;
    }
}
