using UnityEngine;

// Класс йоги Григория Лепса-Линова (Lvl2), на группе Yoga: пустой коврик игрока рядом с мастером и конец занятия.
//  - флаг yoga_mat_ready (мастер позвал на коврик, реплика 3) -- коврик загорается и пульсирует (свет glow);
//  - игрок встал на горящий коврик -- мини-игра YogaMiniGame: кликать по кругам в ритм, рыцарь гнётся в асанах,
//    лимон снизу шутит и переходит на хинди. Доиграл (с любым счётом) -- занятие окончено, флаг yoga_done,
//    рыцарь стал крепче: +healthBonus к здоровью (и к максимуму), об этом -- надпись;
//    погиб посреди игры -- коврик ждёт снова;
//  - yoga_done -- друзья Арлекино (YogaFriend) закончили медитацию и ушли (на вечеринку к Арлекино), коврик гаснет.
public class YogaClass : MonoBehaviour
{
    public const string MatReady = "yoga_mat_ready", Done = "yoga_done";

    public Transform mat;
    public Light glow;
    public Texture lemonPicture;                     // мастер в углу экрана мини-игры (npc/YogaLemon)
    public float glowIntensity = 5f, pulseSpeed = 3f;
    public float reach = 0.25f;
    public float healthBonus = 10f;
    [TextArea] public string doneText = "Занятие окончено. Друзья Арлекино пошли к нему на вечеринку.";
    [TextArea] public string healthText = "Йога укрепила тело: здоровье +{0} (теперь {1})";

    public bool Playing { get; private set; }
    public int LastScore { get; private set; } = -1;
    public bool MatActive => GameFlags.Has(MatReady) && !GameFlags.Has(Done);

    private Renderer matRenderer;
    private DialogueNpc master;

    void Awake()
    {
        if (mat != null) matRenderer = mat.GetComponent<Renderer>();
        master = GetComponentInChildren<DialogueNpc>(true);
    }

    void OnEnable()
    {
        GameFlags.Changed += OnFlag;
        if (GameFlags.Has(Done)) FriendsLeave();
    }

    void OnDisable() => GameFlags.Changed -= OnFlag;

    private void OnFlag(string f)
    {
        if (f == Done && GameFlags.Has(Done)) FriendsLeave();
    }

    // Друзья ушли: прячем их (и их коврики остаются пустыми)
    public void FriendsLeave()
    {
        foreach (YogaFriend y in GetComponentsInChildren<YogaFriend>(true)) y.gameObject.SetActive(false);
    }

    // Точка p на коврике (его границы с запасом reach)
    public bool OnMat(Vector3 p)
    {
        if (mat == null) return false;
        Renderer r = matRenderer != null ? matRenderer : mat.GetComponent<Renderer>();
        Bounds b = r != null ? r.bounds : new Bounds(mat.position, mat.lossyScale);
        b.Expand(new Vector3(reach * 2f, 4f, reach * 2f));                 // по высоте -- игрок стоит над ковриком
        return b.Contains(p);
    }

    void Update()
    {
        bool on = MatActive;
        if (glow != null)
        {
            glow.enabled = on;
            if (on) glow.intensity = glowIntensity * (0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
        }
        if (!on || Playing || DialogueBox.IsOpen || PauseMenu.IsPaused) return;
        PlayerHealth p = PlayerReach.Player;
        if (p != null && !p.IsDead && OnMat(p.transform.position)) Begin();
    }

    // Мини-игра на коврике; конец -- флаг yoga_done и надпись
    public void Begin()
    {
        if (Playing || mat == null) return;
        Playing = true;
        Vector3 masterAt = master != null ? master.transform.position : mat.position - mat.forward;
        YogaMiniGame.Begin(LemonPicture(), mat.position, masterAt, OnGameOver);
    }

    private void OnGameOver(int score)
    {
        Playing = false;
        if (score < 0) return;                       // погиб -- коврик ждёт снова
        LastScore = score;
        GameFlags.Set(Done);
        string text = doneText;
        PlayerHealth p = PlayerReach.Player;
        if (p != null && healthBonus > 0f)
        {
            float max = AddHealth(p, healthBonus);
            text += "\n" + string.Format(healthText, Mathf.RoundToInt(healthBonus), Mathf.RoundToInt(max));
        }
        ScreenCaption.Show(text, 5f, new Color(1f, 0.92f, 0.55f));
    }

    // +bonus к максимуму здоровья и столько же лечит; возвращает новый максимум
    public static float AddHealth(PlayerHealth p, float bonus)
    {
        p.maxHealth += bonus;
        p.Heal(bonus);
        return p.maxHealth;
    }

    // Картинка мастера: задана сборкой, иначе -- с его спрайта в сцене
    public Texture LemonPicture()
    {
        if (lemonPicture != null) return lemonPicture;
        Renderer r = master != null ? master.GetComponentInChildren<Renderer>() : null;
        Material m = r != null ? r.sharedMaterial : null;
        if (m == null) return null;
        return m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
    }
}
