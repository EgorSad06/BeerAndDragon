using UnityEngine;

// Временные эффекты на игроке:
//  - ускорение от энергетика: умножает скорости KnightMovement и слегка расширяет FOV;
//  - стрик подката (KickStreak, SetStreak): тоже скорость и FOV, плюс множитель урона игрока (DamageMultiplier --
//    его берут Weapon, Sword и PlayerSlide). Эффекты складываются: скорости перемножаются, FOV суммируется;
//  - виски (ApplyDrunk): урон игрока x amount на время; Drunkenness (0..1) плавно нарастает и спадает --
//    по нему CameraBob шатает камеру, здесь "дышит" FOV, а NauseaFeature крутит и тянет кадр (как от рыбы-фугу,
//    глобальное _NauseaIntensity). Урон: стрик и виски перемножаются.
// Обычный FOV -- из настроек игрока (GameSettings).
public class PlayerStatusEffects : MonoBehaviour
{
    public KnightMovement movement;          // найдётся сам
    public Camera playerCamera;             // найдётся сам
    public float boostFovAdd = 12f;
    public float fovLerpSpeed = 6f;
    public float maxBoostTime = 30f;        // стакается, но не больше этого

    public float SpeedBoostRemaining { get; private set; }
    public float SpeedBoostTotal { get; private set; }
    public float SpeedMultiplier { get; private set; } = 1f;

    public float StreakSpeed { get; private set; } = 1f;
    public float StreakFov { get; private set; }
    public static float AimFovScale = 1f;      // прицеливание автоматом (RifleControls): поле зрения уже
    public float DamageMultiplier => streakDamage * (DrunkRemaining > 0f ? drunkDamage : 1f);   // урон игрока: дробовик, меч, нога

    [Header("Виски")]
    public float drunkFadeIn = 1.5f;        // сек до полного "куража" камеры
    public float drunkFadeOut = 2.5f;       // сек, за которые отпускает после конца эффекта
    public float drunkFovWobble = 5f;       // град, на сколько "дышит" FOV
    [Range(0f, 1f)] public float nausea = 1f;   // сила искажения кадра в пике (NauseaFeature)

    public float DrunkRemaining { get; private set; }
    public float DrunkTotal { get; private set; }
    public float Drunkenness { get; private set; }   // 0 -- трезв, 1 -- в хлам

    private float streakDamage = 1f;
    private float drunkDamage = 1f;

    private float baseWalk, baseSprint, baseSlide, baseCrouch;

    void Awake()
    {
        if (movement == null) movement = GetComponent<KnightMovement>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();

        if (movement != null)
        {
            baseWalk = movement.walkSpeed;
            baseSprint = movement.sprintSpeed;
            baseSlide = movement.slideSpeed;
            baseCrouch = movement.crouchSpeed;
        }
    }

    public void ApplySpeedBoost(float multiplier, float duration)
    {
        SpeedMultiplier = Mathf.Max(SpeedMultiplier, multiplier);
        SpeedBoostRemaining = Mathf.Min(SpeedBoostRemaining + duration, maxBoostTime);
        SpeedBoostTotal = SpeedBoostRemaining;
        ApplySpeeds();
    }

    // Бонусы ступени стрика подката (KickStreakTiers); 1, 0, 1 -- стрика нет
    public void SetStreak(float speed, float fovAdd, float damage)
    {
        StreakSpeed = speed;
        StreakFov = fovAdd;
        streakDamage = damage;
        ApplySpeeds();
    }

    // Выпили виски: урон x damageMultiplier на duration секунд (стакается по времени, как энергетик)
    public void ApplyDrunk(float damageMultiplier, float duration)
    {
        drunkDamage = DrunkRemaining > 0f ? Mathf.Max(drunkDamage, damageMultiplier) : damageMultiplier;
        DrunkRemaining = Mathf.Min(DrunkRemaining + duration, maxBoostTime);
        DrunkTotal = DrunkRemaining;
    }

    // Шаг времени для виски (вынесен, чтобы проверять тестами без Update)
    public void TickDrunk(float dt)
    {
        if (DrunkRemaining > 0f)
        {
            DrunkRemaining = Mathf.Max(0f, DrunkRemaining - dt);
            Drunkenness = Mathf.MoveTowards(Drunkenness, 1f, dt / Mathf.Max(0.01f, drunkFadeIn));
        }
        else
        {
            drunkDamage = 1f;
            Drunkenness = Mathf.MoveTowards(Drunkenness, 0f, dt / Mathf.Max(0.01f, drunkFadeOut));
        }
    }

    void Update()
    {
        if (SpeedBoostRemaining > 0f)
        {
            SpeedBoostRemaining -= Time.deltaTime;
            if (SpeedBoostRemaining <= 0f)
            {
                SpeedBoostRemaining = 0f;
                SpeedMultiplier = 1f;
                ApplySpeeds();
            }
        }

        TickDrunk(Time.deltaTime);
        Shader.SetGlobalFloat(NauseaFeature.IntensityId, Drunkenness * nausea);

        if (playerCamera != null)
        {
            float target = (GameSettings.FieldOfView + (SpeedBoostRemaining > 0f ? boostFovAdd : 0f) + StreakFov
                         + Mathf.Sin(Time.time * 0.8f) * drunkFovWobble * Drunkenness) * AimFovScale;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, target, Time.deltaTime * fovLerpSpeed);
        }
    }

    void OnDisable()
    {
        Shader.SetGlobalFloat(NauseaFeature.IntensityId, 0f);   // глобальное -- иначе останется после выхода из Play
    }

    private void ApplySpeeds()
    {
        if (movement == null) return;
        float m = SpeedMultiplier * StreakSpeed;
        movement.walkSpeed = baseWalk * m;
        movement.sprintSpeed = baseSprint * m;
        movement.slideSpeed = baseSlide * m;
        movement.crouchSpeed = baseCrouch * m;
    }
}
