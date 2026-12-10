using UnityEngine;
using UnityEngine.Events;

// Вход в здание (неоновый куб «Вход»): игрок зашёл в куб (его границы плюс reach) -- переход на сцену targetScene
// через SceneTransition (затемнение). Сцены нет, но есть обработчики entered -- зовутся они (дом Арлекино: комната
// с вечеринкой в той же сцене, HarlequinParty). Ни того, ни другого -- вход пока никуда не ведёт (одна запись в лог).
// Свет glow (если есть) мягко пульсирует -- неоновая вывеска.
// requiredFlag -- условие сюжета (GameFlags.Check: «a,b,!c»), пока не выполнено -- вход закрыт (куб и свет погашены,
// не пускает): дом Арлекино -- только после занятия йогой.
public class SceneEntrance : MonoBehaviour
{
    [Tooltip("Сцена за входом (имя из Build Settings); пусто -- пока никуда")]
    public string targetScene;
    public float reach = 0.5f;
    public Light glow;
    public float glowIntensity = 6f;
    public float pulseSpeed = 2.2f;
    [Range(0f, 1f)] public float pulse = 0.25f;
    [Tooltip("Условие сюжета, без которого вход закрыт: флаги через запятую, !флаг -- его не должно быть (пусто -- открыт всегда)")]
    public string requiredFlag;
    [Tooltip("Что делать при входе, если сцена не задана")]
    public UnityEvent entered = new UnityEvent();
    [Tooltip("В новой сцене игрок появляется не на старте, а у входа, ведущего обратно сюда (SceneArrival)")]
    public bool returnToEntrance;

    public bool Open => GameFlags.Check(requiredFlag);

    public bool Entered { get; private set; }

    private int listeners;                      // обработчики, добавленные кодом (AddListener не виден в счётчике)

    public void AddEnterListener(UnityAction a)
    {
        entered.AddListener(a);
        listeners++;
    }

    private Transform player;
    private Renderer cube;
    private float nextLook;
    private bool warned;

    // Точка p внутри границ b с запасом reach
    public static bool Inside(Bounds b, Vector3 p, float reach)
    {
        b.Expand(reach * 2f);
        return b.Contains(p);
    }

    public Bounds Area()
    {
        var c = GetComponent<Collider>();
        if (c != null && c.enabled) return c.bounds;
        var r = GetComponent<Renderer>();
        return r != null ? r.bounds : new Bounds(transform.position, transform.lossyScale);
    }

    void Awake() => cube = GetComponent<Renderer>();

    void Update()
    {
        bool open = Open;
        if (cube != null && cube.enabled != open) cube.enabled = open;
        if (glow != null && glow.enabled != open) glow.enabled = open;
        if (!open) return;
        if (glow != null)
            glow.intensity = glowIntensity * (1f - pulse * 0.5f + pulse * 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
        if (Entered || DialogueBox.IsOpen || PlayerInputLock.Locked) return;
        Transform p = FindPlayer();
        if (p != null && Inside(Area(), p.position, reach)) Enter();
    }

    public void Enter()
    {
        if (!Open) return;
        if (string.IsNullOrEmpty(targetScene) && entered != null && entered.GetPersistentEventCount() + listeners > 0)
        {
            entered.Invoke();
            return;
        }
        if (string.IsNullOrEmpty(targetScene))
        {
            if (!warned) Debug.Log($"[BeerAndDragon] Вход «{name}» пока никуда не ведёт (SceneEntrance.targetScene пусто).");
            warned = true;
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            if (!warned) Debug.LogError($"[BeerAndDragon] Сцена «{targetScene}» за входом «{name}» не добавлена в Build Settings.");
            warned = true;
            return;
        }
        Entered = true;
        if (returnToEntrance) SceneArrival.From = gameObject.scene.name;
        SceneTransition.Load(targetScene);
    }

    private Transform FindPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        if (Time.unscaledTime < nextLook) return null;
        nextLook = Time.unscaledTime + 1f;
        PlayerHealth hp = FindFirstObjectByType<PlayerHealth>();
        player = hp != null ? hp.transform : null;
        return player;
    }
}
