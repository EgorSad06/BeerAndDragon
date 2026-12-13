using UnityEngine;

// Камера от первого лица "живёт" вместе с рыцарем:
//  - при ходьбе качается в такт шагам (PlayerFootsteps): на каждом шаге приседает, раз в два шага уходит вбок
//    и чуть кренится; на бегу (Ctrl) -- размашистей, стоим -- плавно затихает;
//  - при приземлении проседает и пружинит обратно (тем сильнее, чем быстрее падали);
//  - в подкате и под низким потолком после него (KnightMovement.IsCrouched) опускается -- рыцарь присел;
//  - после виски (PlayerStatusEffects.Drunkenness) камеру водит: медленный крен, качание и кивки вразнобой;
//  - CameraBob.Shake(0..1) -- встряска (выстрел пушки, взрыв): камеру трясёт и она быстро успокаивается.
// Сила качания и пружины умножается на GameSettings.CameraKick (настройка CAMERA SHAKE), 0 -- выключено.
// Владеет localPosition камеры от 1-го лица; от 3-го лица и на скейте камерой рулят ThirdPersonCamera / SkaterController.
// Добавляется сам из KnightMovement -- в сцене ничего настраивать не нужно.
[RequireComponent(typeof(KnightMovement))]
public class CameraBob : MonoBehaviour
{
    [Header("Ходьба")]
    public float bobHeight = 0.045f;        // м: насколько камера проседает на каждом шаге
    public float bobSide = 0.03f;           // м: качание вбок (туда-обратно за два шага)
    public float bobRoll = 0.7f;            // град: крен вслед за качанием
    public float bobPitch = 0.5f;           // град: кивок на шаге
    public float runBoost = 1.6f;           // на бегу качает во столько раз сильнее
    public float minSpeed = 1f;             // медленнее -- стоим
    public float fadeSpeed = 6f;            // как быстро качание нарастает / затихает

    [Header("Приземление")]
    public float landKick = 0.12f;          // м/с толчка вниз на каждый м/с скорости падения
    public float landMinFall = 3f;          // падали медленнее -- не пружиним (ступеньки, кочки)
    public float landMaxKick = 2f;
    public float landSpring = 60f;
    public float landDamping = 11f;
    public float landPitch = 18f;           // град кивка на метр просадки

    [Header("Виски")]
    public float drunkRoll = 8f;            // град крена в пике
    public float drunkYaw = 3.5f;           // град -- взгляд уводит в сторону от направления ходьбы
    public float drunkPitch = 2.5f;         // град
    public Vector2 drunkSway = new Vector2(0.07f, 0.035f);   // м: качание вбок / вверх-вниз

    [Header("Присед (подкат)")]
    public float crouchDrop = 0.7f;         // м: насколько опускается камера
    public float crouchRate = 6f;           // доля пути в секунду

    private KnightMovement movement;
    private PlayerFootsteps footsteps;
    private PlayerStatusEffects status;
    private ThirdPersonCamera thirdPersonCamera;
    private SkaterController skater;
    private Rigidbody rb;
    private CameraPOV look;
    private Vector3 rest;

    private float intensity;
    private float phase;                    // в шагах: целое -- нога встала
    private float ownTravelled;             // если PlayerFootsteps нет -- считаем шаги сами
    private float crouch;
    private bool wasGrounded = true;
    private float lastFallSpeed;
    private float land, landVel;

    // ---- тряска (выстрел пушки, взрыв рядом): «встряска» 0..1, гаснет сама; сила -- в квадрате, как принято ----
    public float shakeAngle = 6f;           // град в пике (тангаж / рыскание, крен -- половина)
    public float shakeMove = 0.12f;         // м в пике
    public float shakeDecay = 1.3f;         // встряски в секунду
    public static float Trauma { get; private set; }

    // Встряхнуть камеру игрока (amount 0..1, складывается до 1). Настройка CAMERA SHAKE = 0 -- не трясёт.
    public static void Shake(float amount) => Trauma = Mathf.Clamp01(Trauma + amount);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetShake() => Trauma = 0f;

    // Смещение камеры от тряски при встряске trauma в момент t: (поворот, сдвиг). Шум Перлина -- без рывков кадр к кадру.
    public static (Vector3 rot, Vector3 pos) ShakeOffset(float trauma, float t, float angle, float move)
    {
        float k = trauma * trauma;
        if (k <= 0f) return (Vector3.zero, Vector3.zero);
        float N(float seed) => Mathf.PerlinNoise(seed, t * 22f) * 2f - 1f;
        return (new Vector3(N(1.3f) * angle, N(7.1f) * angle, N(3.7f) * angle * 0.5f) * k,
                new Vector3(N(5.5f), N(9.2f), 0f) * move * k);
    }

    void Awake()
    {
        movement = GetComponent<KnightMovement>();
        footsteps = GetComponent<PlayerFootsteps>();
        status = GetComponent<PlayerStatusEffects>();
        thirdPersonCamera = GetComponent<ThirdPersonCamera>();
        skater = GetComponent<SkaterController>();
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        look = GetComponentInChildren<CameraPOV>();
        if (look == null) look = FindFirstObjectByType<CameraPOV>();
        if (look != null) rest = look.transform.localPosition;   // камера от 1-го лица -- ребёнок игрока
    }

    void OnDisable()
    {
        if (look != null) look.Shake = Vector3.zero;
    }

    private bool FirstPerson => (thirdPersonCamera == null || !thirdPersonCamera.thirdPerson) && (skater == null || !skater.IsRiding);

    void Update()
    {
        if (look == null || rb == null) return;
        float dt = Time.deltaTime;

        bool riding = skater != null && skater.IsRiding;
        bool grounded = movement.IsGrounded();
        Vector3 v = rb.linearVelocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        bool walking = grounded && !riding && movement.state != KnightMovement.MovementState.sliding && speed >= minSpeed;

        // ---- качание в такт шагам ----
        float target = 0f;
        if (walking)
        {
            float walk = Mathf.Max(minSpeed + 0.01f, movement.walkSpeed);
            float run = Mathf.Max(walk + 0.01f, movement.sprintSpeed);
            target = Mathf.Clamp01((speed - minSpeed) / (walk - minSpeed));
            target *= Mathf.Lerp(1f, runBoost, Mathf.InverseLerp(walk, run, speed));

            if (footsteps != null && footsteps.isActiveAndEnabled)
                phase = footsteps.StepCount + footsteps.StepProgress;
            else
            {
                ownTravelled += speed * dt;
                phase = ownTravelled / 1.7f;
            }
        }
        intensity = Mathf.MoveTowards(intensity, target, dt * fadeSpeed);   // стоим -- фаза замирает, качание затихает

        float a = Mathf.PI * phase;                     // a = k*pi -- нога встала
        float dip = Mathf.Cos(a); dip *= dip;           // 1 в момент шага, 0 между шагами
        float sway = Mathf.Sin(a);                      // влево-вправо за два шага
        float k = intensity * GameSettings.CameraKick;

        // ---- пружина приземления ----
        if (grounded && !wasGrounded && !riding && lastFallSpeed > landMinFall)
            landVel -= Mathf.Min(landMaxKick, lastFallSpeed * landKick);
        wasGrounded = grounded;
        lastFallSpeed = grounded ? 0f : Mathf.Max(0f, -v.y);
        landVel += (-landSpring * land - landDamping * landVel) * dt;
        land += landVel * dt;
        float landing = land * GameSettings.CameraKick;

        // ---- присед ----
        crouch = Mathf.MoveTowards(crouch, movement.IsCrouched ? 1f : 0f, dt * crouchRate);
        float crouchEased = crouch * crouch * (3f - 2f * crouch);

        Trauma = Mathf.MoveTowards(Trauma, 0f, dt * shakeDecay);
        var (shakeRot, shakePos) = ShakeOffset(Trauma * GameSettings.CameraKick, Time.time, shakeAngle, shakeMove);

        if (!FirstPerson)
        {
            look.Shake = shakeRot;
            return;
        }

        // виски: несколько синусов с некратными частотами -- движение не повторяется и "плывёт"
        float drunk = status != null ? status.Drunkenness : 0f;
        Vector3 drunkPos = Vector3.zero, drunkRot = Vector3.zero;
        if (drunk > 0f)
        {
            float t = Time.time;
            drunkRot = new Vector3(
                (Mathf.Sin(t * 1.1f) * 0.7f + Mathf.Sin(t * 2.9f + 1f) * 0.3f) * drunkPitch,
                (Mathf.Sin(t * 0.5f + 2f) * 0.8f + Mathf.Sin(t * 1.7f) * 0.2f) * drunkYaw,
                (Mathf.Sin(t * 0.85f) * 0.75f + Mathf.Sin(t * 2.3f + 0.5f) * 0.25f) * drunkRoll) * drunk;
            drunkPos = new Vector3(Mathf.Sin(t * 0.7f + 1.3f) * drunkSway.x, Mathf.Sin(t * 1.3f) * drunkSway.y, 0f) * drunk;
        }

        Vector3 offset = new Vector3(sway * bobSide * k, -dip * bobHeight * k + landing, 0f)
                       + Vector3.down * (crouchDrop * crouchEased) + drunkPos + shakePos;
        look.transform.localPosition = rest + offset;
        look.Shake = new Vector3(dip * bobPitch * k - landing * landPitch, 0f, -sway * bobRoll * k) + drunkRot + shakeRot;
    }
}
