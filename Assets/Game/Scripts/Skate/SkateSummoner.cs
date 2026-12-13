using System.Collections;
using UnityEngine;

// Вызов скейта на T (после вечеринки у Арлекино -- флаг skate_unlocked): рядом с игроком (впереди и чуть сбоку)
// появляется мини-тучка (SkateCloud), из неё выпадает скейт (префаб Skateboard). Встать на него -- как обычно, E.
// Скейт один: вызвал снова -- старый исчезает в облачке, новый падает у ног. На скейте, в меню, мёртвым -- не вызвать.
// Живёт в сцене уровня (Lvl2: на комнате Арлекино, ставит Level2Tool), prefab -- Prefabs/Items/Skateboard.
// Скейт -- подарок навсегда: на остальных уровнях (и после загрузки сохранения) вызов делает общий SkateSummoner
// (создаётся сам, живёт между сценами, префаб -- из Resources/ItemCatalog); если в сцене есть свой -- общий молчит.
public class SkateSummoner : MonoBehaviour
{
    public const string UnlockFlag = "skate_unlocked";

    private static SkateSummoner global;
    private static readonly System.Collections.Generic.List<SkateSummoner> all = new System.Collections.Generic.List<SkateSummoner>();
    private bool isGlobal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallGlobal()
    {
        if (global != null) return;
        var go = new GameObject("SkateSummoner (global)");
        DontDestroyOnLoad(go);
        global = go.AddComponent<SkateSummoner>();
        global.isGlobal = true;
    }

    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }

    // общий молчит, если в сцене есть свой (иначе на T упало бы два скейта)
    private bool Shadowed()
    {
        if (!isGlobal) return false;
        foreach (SkateSummoner s in all)
            if (s != null && s != this && !s.isGlobal && s.isActiveAndEnabled) return true;
        return false;
    }

    public GameObject prefab;
    public KeyCode key = KeyCode.T;
    public float distance = 1.8f;          // от игрока: вперёд
    public float side = 0.9f;              // и вправо, чтобы не упал на голову
    public float cloudHeight = 2.3f;
    public float dropDelay = 0.35f;

    public Skateboard Board { get; private set; }
    public bool Summoning { get; private set; }
    private PlayerHealth skaterOf;
    private SkaterController skater;

    public static bool Unlocked => GameFlags.Has(UnlockFlag);

    void Update()
    {
        if (!Unlocked || Summoning || !Input.GetKeyDown(KeyBindings.Map(key)) || Shadowed()) return;
        if (PlayerInputLock.Locked || PauseMenu.IsPaused || DialogueBox.IsOpen) return;
        PlayerHealth p = PlayerReach.Player;
        if (p == null || p.IsDead) return;
        SkaterController sk = SkaterOf(p);
        if (sk != null && sk.IsRiding) return;
        Summon(p.transform);
    }

    private SkaterController SkaterOf(PlayerHealth p)
    {
        if (skaterOf != p) { skaterOf = p; skater = p.GetComponent<SkaterController>(); }
        return skater;
    }

    // Куда падает скейт: впереди игрока по взгляду (горизонтально) и чуть вправо
    public static Vector3 SpawnPoint(Vector3 player, Vector3 look, float distance, float side)
    {
        look.y = 0f;
        look = look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, look);
        return player + look * distance + right * side;
    }

    public void Summon(Transform player)
    {
        if (prefab == null && isGlobal) prefab = ItemCatalog.Skateboard;
        if (prefab == null)
        {
            Debug.LogWarning("[BeerAndDragon] SkateSummoner: не задан префаб скейта.");
            return;
        }
        Camera cam = FurryEnemy.ViewCamera();
        Vector3 look = cam != null ? cam.transform.forward : player.forward;
        Vector3 at = SpawnPoint(player.position, look, distance, side);
        if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            at.y = hit.point.y;
        StartCoroutine(Drop(at, look));
    }

    private IEnumerator Drop(Vector3 ground, Vector3 look)
    {
        Summoning = true;
        if (Board != null)
        {
            if (!Board.IsRidden)
            {
                SkateCloud.Spawn(Board.transform.position + Vector3.up * 0.4f, 0.6f, 0.15f);   // старый -- пф!
                Destroy(Board.gameObject);
            }
            Board = null;
        }
        Vector3 top = ground + Vector3.up * cloudHeight;
        SkateCloud.Spawn(top, 1f, 0.8f);
        yield return new WaitForSeconds(dropDelay);
        look.y = 0f;
        Quaternion rot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.forward);   // носом -- куда смотрит игрок
        GameObject go = Instantiate(prefab, top - Vector3.up * 0.4f, rot);
        go.name = "Skateboard (вызванный)";
        Board = go.GetComponent<Skateboard>();
        Summoning = false;
    }
}
