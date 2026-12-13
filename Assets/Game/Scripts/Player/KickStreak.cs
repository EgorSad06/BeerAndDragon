using UnityEngine;

// Стрик подката: сбил скелета ногой (PlayerSlide) -- рыцарь "встаёт на ногу" и катится на ней дальше обычного,
// пока держишь Shift. Каждый сбитый продлевает заезд на rideWindow секунд; не сбил следующего за это время,
// отпустил Shift или погиб -- стрик сброшен.
// Ступени (KickStreakTiers): цвет дыма из-под ноги и надпись, обзор, полоски скорости, скорость, урон и защита.
// Бонусы раздают PlayerStatusEffects (скорость, обзор, урон) и PlayerHealth (входящий урон); дым -- StreakSmoke;
// полоски и надпись -- SpeedLines (UI сам цепляется к стрику через Spawned).
// Добавляется сам из KnightMovement -- в сцене ничего настраивать не нужно.
[RequireComponent(typeof(KnightMovement))]
public class KickStreak : MonoBehaviour
{
    [Header("Стрик")]
    public float rideWindow = 2.5f;          // после каждого сбитого катимся на ноге ещё столько секунд...
    public float rideWindowPerLevel = 0.25f; // ...и чуть дольше на каждой ступени

    public int Kicks { get; private set; }
    public int Level => KickStreakTiers.LevelFor(Kicks);
    public KickStreakTiers.Tier Tier => KickStreakTiers.For(Kicks);
    public bool Riding => Kicks > 0 && movement != null && movement.IsSliding;

    public event System.Action<int> Changed;                  // новое число сбитых (0 -- стрик кончился)
    public event System.Action<int> LevelUp;                  // новая ступень
    public static event System.Action<KickStreak> Spawned;    // стрик появился у игрока -- UI строит полоски

    private KnightMovement movement;
    private PlayerSlide slide;
    private PlayerStatusEffects status;
    private PlayerHealth health;
    private StreakSmoke smoke;

    void Awake()
    {
        movement = GetComponent<KnightMovement>();
        slide = GetComponent<PlayerSlide>();
        status = GetComponent<PlayerStatusEffects>();
        health = GetComponent<PlayerHealth>();
        if (slide != null) slide.KickedTarget += OnKicked;
        if (health != null) health.Died += ResetStreak;
    }

    void Start()
    {
        smoke = StreakSmoke.Create(this);
        Spawned?.Invoke(this);
    }

    void OnDestroy()
    {
        if (slide != null) slide.KickedTarget -= OnKicked;
        if (health != null) health.Died -= ResetStreak;
    }

    private void OnKicked(Collider col, bool wasAlive)
    {
        if (!wasAlive || col == null) return;
        if (col.GetComponentInParent<SkeletonAI>() == null && col.GetComponentInParent<SkeletonCreep>() == null &&
            col.GetComponentInParent<FurryEnemy>() == null) return;   // считаем только врагов: скелетов и фурри
        if (health != null && health.IsDead) return;
        if (!Input.GetKey(KeyBindings.Map(movement.slideKey))) return;   // подкат-тап без удержания Shift стрик не начинает

        int before = Level;
        Kicks++;
        movement.ExtendSlide(rideWindow + rideWindowPerLevel * Level);
        Apply();

        bool up = Level != before;
        if (smoke != null) smoke.Burst(col.bounds.center, Tier.smoke, up);
        if (up)
        {
            GameLog.Info("Streak", $"Стрик подката x{Kicks}: {Tier.label}");
            LevelUp?.Invoke(Level);
        }
        Changed?.Invoke(Kicks);
    }

    public void ResetStreak()
    {
        if (Kicks == 0) return;
        Kicks = 0;
        Apply();
        Changed?.Invoke(0);
    }

    private void Apply()
    {
        KickStreakTiers.Tier t = Tier;
        if (status != null) status.SetStreak(t.speed, t.fovAdd, t.damageDealt);
        if (health != null) health.incomingDamageMultiplier = t.damageTaken;
    }

    void Update()
    {
        if (Kicks == 0) return;
        bool held = Input.GetKey(KeyBindings.Map(movement.slideKey));
        if (!held && movement.IsSliding) movement.EndSlide();   // отпустил Shift -- слез с ноги
        if (!held || !movement.IsSliding) ResetStreak();       // ...или заезд кончился: никого не сбил вовремя
    }
}
