using System.Collections;
using UnityEngine;

// Арлекино (Lvl2): что меняется по флагам сюжета (GameFlags), которые ставят реплики его диалога и класс йоги.
//  - harlequin_asked (согласился позвать друзей) -- в журнале квест «Позвать друзей Арлекино» (журнал ведёт QuestBook);
//  - harlequin_insulted (поругались, «НА БУМАГУ!») -- в инвентарь грамота «Почётный идиот»; дальше разговор начинается
//    с «ПШЁЛ ОТСЮДА!» (реплика с условием), а с kickAfter + 1-й попытки заговорить он пинает игрока от дома:
//    крик, урон kickDamage, игрока отбрасывает на kickDistance м;
//  - yoga_done (друзья освободились, YogaClass) -- квест выполнен, из окон дома -- разноцветный свет, Арлекино
//    подпрыгивает; новый квест «Вечеринка у Арлекино»; вход в дом открыт (Level2Tool.HouseDoorCondition) и ведёт
//    в его комнату на вечеринку (HarlequinParty, она и закрывает квест);
//  - harlequin_party («Заходи скорее!») -- с ним больше не поговорить (DialogueNpc.silent).
public class HarlequinMood : MonoBehaviour, IDialogueTalkHook
{
    public const string Asked = "harlequin_asked", Insulted = "harlequin_insulted", FriendsFree = "yoga_done",
                        Party = "harlequin_party", GramotaGiven = "harlequin_gramota_given";
    public const string FriendsQuest = "lvl2_harlequin_friends", PartyQuest = "lvl2_harlequin_party";

    public ItemDefinition gramota;
    [Header("Обида: пинок")]
    public int kickAfter = 5;
    public float kickDamage = 20f, kickDistance = 9f, kickTime = 0.5f, kickHeight = 2.5f;
    public string kickScream = "ПШЁЛ ОТСЮДА!!!";
    [Header("Вечеринка")]
    public Transform house;
    public Renderer[] windows;
    public Light windowLight;
    public float hopHeight = 0.22f, hopSpeed = 6f, colorSpeed = 0.35f;

    public int Attempts { get; private set; }
    public int Kicks { get; private set; }
    public bool Partying => GameFlags.Has(FriendsFree) && !GameFlags.Has(Insulted);

    private DialogueNpc npc;
    private Vector3 basePos;
    private MaterialPropertyBlock block;

    private float lightIntensity;

    // Пнуть на этой попытке заговорить (1, 2, ...): больше limit раз -- да
    public static bool ShouldKick(int attempt, int limit) => attempt > limit;

    // Цвет окна i в момент t: по кругу радуги, соседние окна -- разного цвета
    public static Color PartyColor(float t, int i, float speed) =>
        Color.HSVToRGB(Mathf.Repeat(t * speed + i * 0.33f, 1f), 0.75f, 1f);

    void Awake()
    {
        npc = GetComponent<DialogueNpc>();
        basePos = transform.position;
        if (windowLight != null) lightIntensity = windowLight.intensity;
    }

    void OnEnable()
    {
        GameFlags.Changed += OnFlag;
        foreach (string f in new[] { Asked, Insulted, FriendsFree, Party })
            if (GameFlags.Has(f)) OnFlag(f);
    }

    void OnDisable() => GameFlags.Changed -= OnFlag;

    private void OnFlag(string f)
    {
        if (!GameFlags.Has(f)) return;
        switch (f)
        {
            case Insulted:
                if (gramota != null && !GameFlags.Has(GramotaGiven))
                {
                    // после разговора -- на экране особого предмета; кликнул -- грамота в инвентаре
                    ItemDefinition g = gramota;
                    GameFlags.Set(GramotaGiven);
                    System.Action take = () =>
                    {
                        Inventory inv = FindFirstObjectByType<Inventory>();
                        if (inv != null) inv.Add(g, 1);
                    };
                    if (g.icon != null) SpecialItemReveal.ShowCard(g.icon.texture, g.displayName, g.description, take, new Color(1f, 0.45f, 0.3f));
                    else take();
                }
                break;
            case Party:
                if (npc != null) npc.silent = true;
                break;
        }
    }

    // Обиделся: каждая попытка заговорить считается, с kickAfter + 1-й -- пинок вместо разговора
    public bool OnTalk(DialogueNpc who)
    {
        if (!GameFlags.Has(Insulted)) return false;
        Attempts++;
        if (!ShouldKick(Attempts, kickAfter)) return false;
        Attempts = 0;
        Kick();
        return true;
    }

    public void Kick()
    {
        Kicks++;
        DialogueBox.Get().OpenScream(npc, kickScream, null);
        StartCoroutine(Fly());
    }

    // Куда отлетит игрок: от дома (или от Арлекино) по горизонтали на distance
    public static Vector3 KickTarget(Vector3 from, Vector3 player, float distance)
    {
        Vector3 d = player - from;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) d = Vector3.right;
        return player + d.normalized * distance;
    }

    private IEnumerator Fly()
    {
        PlayerHealth hp = PlayerReach.Player;
        if (hp == null) yield break;
        hp.TakeDamage(kickDamage);
        Transform p = hp.transform;
        Rigidbody body = hp.GetComponent<Rigidbody>();
        Vector3 start = p.position;
        Vector3 end = KickTarget(house != null ? house.position : transform.position, start, kickDistance);
        if (Physics.Raycast(end + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore))
            end.y = hit.point.y + 0.05f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, kickTime))
        {
            Vector3 at = Vector3.Lerp(start, end, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * kickHeight;
            Place(p, body, at);
            yield return null;
        }
        Place(p, body, end);
    }

    private static void Place(Transform p, Rigidbody body, Vector3 at)
    {
        if (body != null) { body.position = at; body.linearVelocity = Vector3.zero; }
        p.position = at;
    }

    void Update()
    {
        if (!Partying) return;
        float t = Time.time;
        transform.position = basePos + Vector3.up * Mathf.Abs(Mathf.Sin(t * hopSpeed)) * hopHeight;
        if (block == null) block = new MaterialPropertyBlock();
        for (int i = 0; i < windows.Length; i++)
        {
            if (windows[i] == null) continue;
            windows[i].GetPropertyBlock(block);
            block.SetColor("_BaseColor", PartyColor(t, i, colorSpeed) * 1.6f);
            windows[i].SetPropertyBlock(block);
        }
        if (windowLight != null)
        {
            windowLight.color = PartyColor(t, 0, colorSpeed);
            windowLight.intensity = Mathf.Max(lightIntensity, 3.5f);
        }
    }
}
