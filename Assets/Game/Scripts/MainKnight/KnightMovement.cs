using System;
using UnityEngine;

// Передвижение рыцаря (Rigidbody): ходьба, бег на Ctrl, прыжок, подкат на Shift.
// Отдельной кнопки приседа нет: в подкате рыцарь приседает сам (капсула ниже, камера опускается -- CameraBob).
// Если после подката над головой потолок -- остаётся пригнувшимся и ползёт (crouchSpeed), пока не сможет встать.
// Shift в воздухе -- удар с неба: камнем вниз (slamSpeed), на земле -- событие Slammed(высота падения);
// урон по области и пыль -- PlayerSlam.
// PlayerSlam может навести падение на точку (SlamHoming -- голова врага) и прижать к ней (Pin) на время добивания.
// Трения у капсулы нет (своя физ. «резина» с нулевым трением): в прыжке, упираясь в стену, не прилипаешь к ней --
// останавливает на земле сопротивление groundDrag.
// Подкат не застревает в вещах: впереди -- каст капсулой; вещь под углом -- скользим вдоль неё, в лоб -- отскок назад
// и подкат кончается; на подкате -- непрерывные столкновения (не проскочить внутрь), а если всё же влезли в коллайдер --
// выталкивает наружу (Unstick). Враги (IDamageable) и подвижные предметы -- не помеха: их бьёт ногой PlayerSlide.
public class KnightMovement : MonoBehaviour
{
    [Header("Movement")]
    private float moveSpeed;
    public float walkSpeed;
    public float sprintSpeed;
    public float groundDrag;

    [Header("jump")]
    public float jumpForce;
    public float jumpCooldown;
    public float airMultiplier;
    bool readyToJump;
    
    [Header("crouch (только в подкате и под низким потолком после него)")]
    public CapsuleCollider capsule;
    public float crouchHeight = 1f;  
    public float startHeight;
    public Vector3 startCenter;
    public float crouchSpeed;
    public float crouchYScale;
    public float startYScale;
    private bool isCrouching;

    [Header("Model Rotation")]
    public Transform model;
    public float rotationSpeed = 12f;

    [Header("Keybinds")]
    public KeyCode jumpKey = KeyCode.Space;
    public KeyCode runKey = KeyCode.LeftControl;     // держать -- бег (sprintSpeed)
    public KeyCode slideKey = KeyCode.LeftShift;     // нажать -- подкат
    
    [Header("Ground Check")]
    public float playerHeight;
    public LayerMask whatIsGround;
    bool grounded;

    [Header("Slope Handling")]
    public float maxSlopeAngel;
    private RaycastHit slopeHit; 
    private bool exitingSlope;

    public Transform orientation;

    [Header("Slide setting")]
    public float slideSpeed = 12f;     
    public float slideDuration = 0.6f;   
    public float slideCooldown = 0.4f; 
    

    [Header("Подкат: вещи на пути")]
    public float slideBounce = 4f;            // м/с назад, если въехал в вещь в лоб
    [Range(0f, 1f)] public float headOnDot = 0.85f;   // насколько «в лоб» -- отскок (меньше -- скользим вдоль)

    [Header("Slam (Shift в воздухе)")]
    public float slamSpeed = 32f;           // м/с вниз

    private bool isSlamming;
    private float slamStartY;
    private float slamTime;
    private CollisionDetectionMode collisionBeforeSlam;

    // Удар с неба закончился на земле: высота падения в метрах (от места, где нажали Shift)
    public event Action<float> Slammed;
    public event Action SlamStarted;          // нажали Shift в воздухе -- PlayerSlam ищет, на кого навестись
    public bool IsSlamming => isSlamming;

    // Наведение: лететь ногами к этой точке, а не строго вниз (null -- вниз)
    public Transform SlamHoming { get; set; }
    public Vector3 SlamHomingOffset { get; set; }

    // Прижат к точке (стоим на голове врага): ни падения, ни управления, пока не отпустят (Unpin)
    public bool Pinned { get; private set; }
    private Vector3 pinPosition;

    public void Pin(Vector3 position)
    {
        Pinned = true;
        pinPosition = position;
    }

    // Отпустить -- и дальше падаем строго вниз
    public void Unpin()
    {
        Pinned = false;
        SlamHoming = null;
        slamTime = 0f;
    }

    public Vector3 FeetPosition => transform.position + Vector3.down * (playerHeight * 0.5f);

    private float slideTimer;
    private float slideCooldownTimer;
    private Vector3 slideDir;
    private CollisionDetectionMode collisionBeforeSlide;
    private static PhysicsMaterial noFriction;
    private readonly RaycastHit[] castHits = new RaycastHit[16];
    private readonly Collider[] overlapHits = new Collider[16];

    public int SlideBounces { get; private set; }
    public int Unsticks { get; private set; }
    private bool isSliding;
    private bool shiftConsumed;

    float horizontalInput;
    float verticalInput;

    Vector3 moveDir;

    Rigidbody rb;
    
    public MovementState state;
    public enum MovementState
    {
        walking,
        sprinting,
        air,
        croaching,
        sliding
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        ApplyNoFriction();
    
        startHeight = capsule.height;
        startCenter = capsule.center;

        readyToJump = true; 

        startYScale = transform.localScale.y;

        if (GetComponent<PlayerFootsteps>() == null) gameObject.AddComponent<PlayerFootsteps>();   // звук шагов
        if (GetComponent<PlayerSlide>() == null) gameObject.AddComponent<PlayerSlide>();           // урон и нога в подкате
        if (GetComponent<CameraBob>() == null) gameObject.AddComponent<CameraBob>();               // качание камеры при ходьбе, присед
        if (GetComponent<KickStreak>() == null) gameObject.AddComponent<KickStreak>();             // стрик: сбиваем скелетов подкатом
        if (GetComponent<PlayerSlam>() == null) gameObject.AddComponent<PlayerSlam>();             // удар с неба: урон по области, пыль
    }
    
    void Update()
    {
        grounded = Physics.Raycast(transform.position, Vector3.down, playerHeight * 0.5f + 0.2f, whatIsGround) || StandsOnSolid();
        
        MyInput(); 
        SlideHandler();
        SlamHandler();
        SpeedControl();
        StateHandler();
        
        if(grounded)
            rb.linearDamping = groundDrag;
        else 
            rb.linearDamping = 0;
    }

    private void FixedUpdate()
    {
        MovePlayer();
        RotateModel();
        if (isSliding || isCrouching) Unstick();
    }

    // Без трения: к стенам не липнем (у скейта -- свой материал, он вернёт этот, слезая)
    private void ApplyNoFriction()
    {
        if (noFriction == null)
            noFriction = new PhysicsMaterial("KnightNoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
        foreach (Collider c in GetComponentsInChildren<Collider>())
            if (!c.isTrigger) c.sharedMaterial = noFriction;
    }
    private void RotateModel()
    {
        if (model == null) return;

        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        if (flatVel.sqrMagnitude < 0.01f) return;

        Quaternion targetRot = Quaternion.LookRotation(flatVel.normalized);
        model.rotation = Quaternion.Slerp(model.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime);
    }
    private void MyInput()
    {
        horizontalInput = KeyBindings.Horizontal();
        verticalInput = KeyBindings.Vertical();


        if(Input.GetKeyDown(KeyBindings.Map(jumpKey)) && readyToJump && grounded)
        {
            readyToJump = false;
            Jump();
            Invoke(nameof(ResetJump), jumpCooldown);
        }


    }

    private void SlideHandler()
    {
        if (!Input.GetKey(KeyBindings.Map(slideKey)))
            shiftConsumed = false;

        if (slideCooldownTimer > 0f)
            slideCooldownTimer -= Time.deltaTime;

        if (Input.GetKeyDown(KeyBindings.Map(slideKey)) && !shiftConsumed && StartSlide()) shiftConsumed = true;

        if (isSliding)
        {
            slideTimer -= Time.deltaTime;

            if (slideTimer <= 0f) StopSliding();
        }

        // подкат кончился -- встаём, как только над головой есть место
        if (isCrouching && !isSliding && !HeadBlocked())
        {
            isCrouching = false;
            ApplyCrouchCollider(startHeight);
        }
    }

    // ---------------- удар с неба ----------------

    private void SlamHandler()
    {
        if (!isSlamming)
        {
            if (Input.GetKeyDown(KeyBindings.Map(slideKey)) && !grounded && !isSliding) StartSlam();
            return;
        }
        if (Pinned) return;                        // стоим на голове врага -- ждём, пока PlayerSlam отпустит
        slamTime += Time.deltaTime;
        // приземлились -- или упёрлись во что-то не-землю (голова скелета, ящик): скорость вниз погасла
        // (пока наводимся на голову, скорость может быть и вбок, и вверх -- тогда ждём только землю)
        bool blocked = SlamHoming == null && slamTime > 0.06f && rb.linearVelocity.y > -1f;
        if (grounded || blocked) LandSlam();
    }

    private void StartSlam()
    {
        isSlamming = true;
        shiftConsumed = true;
        slamStartY = transform.position.y;
        slamTime = 0f;
        collisionBeforeSlam = rb.collisionDetectionMode;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // на такой скорости не проскочить сквозь пол
        rb.linearVelocity = Vector3.down * slamSpeed;
        SlamStarted?.Invoke();
    }

    private void LandSlam()
    {
        isSlamming = false;
        Pinned = false;
        SlamHoming = null;
        rb.collisionDetectionMode = collisionBeforeSlam;
        Slammed?.Invoke(Mathf.Max(0f, slamStartY - transform.position.y));
    }

    void OnDisable()
    {
        // движение выключили посреди подката (кат-сцена боя, скейт, смерть) -- подкат кончается сразу: иначе он
        // «замирает» и доезжает, когда движение включат обратно (после боя со Свинтусом -- прямо в выезжающую дверь);
        // Shift, который ещё держат, нового подката не начнёт. Присед -- снять сразу (кат-сцена ставит рыцаря на пол по
        // росту стоя: присевшего, по пояс в полу, Unstick выталкивал вниз, сквозь пол); под низким потолком -- потом
        if (isSliding)
        {
            isSliding = false;
            slideTimer = 0f;
            if (!isSlamming && rb != null) rb.collisionDetectionMode = collisionBeforeSlide;
        }
        if (isCrouching && capsule != null && !HeadBlocked())
        {
            isCrouching = false;
            ApplyCrouchCollider(startHeight);
        }
        shiftConsumed = true;
        if (!isSlamming) return;   // умерли / сели на скейт посреди падения
        isSlamming = false;
        Pinned = false;
        SlamHoming = null;
        if (rb != null) rb.collisionDetectionMode = collisionBeforeSlam;
    }

    private bool HeadBlocked()
    {
        float heightDiff = startHeight - crouchHeight;
        if (Physics.Raycast(transform.position, Vector3.up, heightDiff + 0.1f, whatIsGround, QueryTriggerInteraction.Ignore)) return true;
        if (capsule == null) return false;
        // там, где встанет голова, -- любая неподвижная вещь (не только земля): не вставать внутрь неё
        CapsuleEnds(out Vector3 top, out Vector3 _, out float r);
        Vector3 head = top + capsule.transform.up * heightDiff * Mathf.Abs(capsule.transform.lossyScale.y);
        int n = Physics.OverlapCapsuleNonAlloc(top + capsule.transform.up * 0.05f, head, r * 0.9f, overlapHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (Blocks(overlapHits[i])) return true;
        return false;
    }

    private void StateHandler()
    {
        if (isSliding)
        {
            state = MovementState.sliding;
            moveSpeed = slideSpeed;
        }
        else if (isCrouching)
        {
            state = MovementState.croaching;
            moveSpeed = crouchSpeed;
        }
        else if (grounded && Input.GetKey(KeyBindings.Map(runKey)))
        {
            state = MovementState.sprinting;
            moveSpeed = sprintSpeed;
        }
        else if (grounded)
        {
            state = MovementState.walking;
            moveSpeed = walkSpeed;            
        }
        else
        {
            state = MovementState.air;
        }
    }


    private void ApplyCrouchCollider(float targetHeight)
    {
        float bottomOffset = capsule.center.y - capsule.height * 0.5f;
        capsule.height = targetHeight;
        capsule.center = new Vector3(startCenter.x, bottomOffset + targetHeight * 0.5f, startCenter.z);
    }

    private void MovePlayer()
    {
        if (isSlamming)
        {
            if (Pinned)
            {
                rb.useGravity = false;
                rb.linearVelocity = Vector3.zero;
                rb.MovePosition(pinPosition);
                return;
            }
            rb.useGravity = true;
            Vector3 dir = Vector3.down;                     // строго вниз, без сноса вбок...
            if (SlamHoming != null)                         // ...или ногами к цели
            {
                Vector3 to = SlamHoming.position + SlamHomingOffset - FeetPosition;
                if (to.sqrMagnitude > 0.0001f) dir = to.normalized;
            }
            rb.linearVelocity = dir * slamSpeed;
            return;
        }

        if (isSliding)
        {
            slideDir = SlideAround(slideDir);
            if (!isSliding) return;                         // въехали в лоб -- отскок, подкат кончился
            rb.linearVelocity = new Vector3(slideDir.x * slideSpeed, rb.linearVelocity.y, slideDir.z * slideSpeed);
            rb.useGravity = !OnSlope();
            return;
        }

        //slope
        if (OnSlope() && !exitingSlope)
        {
            rb.AddForce(GetSlopeMoveDir() * moveSpeed * 20f, ForceMode.Force);

            if(rb.linearVelocity.y > 0)
            {
                rb.AddForce(Vector2.down * 80f, ForceMode.Force);
            }
        }
        moveDir = orientation.forward * verticalInput + orientation.right * horizontalInput;
        //ground
        if(grounded)
            rb.AddForce(moveDir.normalized * moveSpeed * 10f, ForceMode.Force);
        //air
        else if(!grounded)
            rb.AddForce(moveDir.normalized * moveSpeed * 10f * airMultiplier, ForceMode.Force);
        //turn gravite off if slope
        rb.useGravity = !OnSlope();
    }

    private void SpeedControl()
    {
        if (isSliding) return;

        //limiting speed for slope
        if (OnSlope() && !exitingSlope)
        {
            if(rb.linearVelocity.magnitude > moveSpeed)
            {
                rb.linearVelocity = rb.linearVelocity.normalized * moveSpeed;
            }
        }
        else
        {
            Vector3 flatVelo = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

            if (flatVelo.magnitude > moveSpeed)
            {
                Vector3 limitedVel = flatVelo.normalized * moveSpeed;
                rb.linearVelocity = new Vector3(limitedVel.x, rb.linearVelocity.y, limitedVel.z);
            }
        }


        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        if(flatVel.magnitude > moveSpeed)
        {
            Vector3 limitedVel = flatVel.normalized * moveSpeed;
            rb.linearVelocity = new Vector3(limitedVel.x, rb.linearVelocity.y, limitedVel.z);
        }
    }

    private void Jump()
    {
        if (grounded)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(transform.up * jumpForce, ForceMode.Impulse);
            exitingSlope =true;
        }

    }

    private void ResetJump()
    {
        readyToJump = true;
         exitingSlope = false;
    }

    private bool OnSlope()
    {
        if(Physics.Raycast(transform.position, Vector3.down, out slopeHit, playerHeight * 0.5f + 0.3f))
        {
            float angle = Vector3.Angle(Vector3.up, slopeHit.normal);
            return angle < maxSlopeAngel && angle != 0;
        }
        
        return false;
    }

    private Vector3 GetSlopeMoveDir()
    {
        return Vector3.ProjectOnPlane(moveDir, slopeHit.normal).normalized;
    }

    public bool IsGrounded()
    {
        return grounded;
    }

    // Пригнулся: в подкате или застрял под низким потолком после него (камеру опускает CameraBob)
    public bool IsCrouched => isCrouching || isSliding;

    public bool IsSliding => isSliding;

    // Продлить идущий подкат: осталось не меньше seconds (стрик -- сбили скелета, катимся на ноге дальше)
    public void ExtendSlide(float seconds)
    {
        if (isSliding) slideTimer = Mathf.Max(slideTimer, seconds);
    }

    // Прервать подкат сейчас (стрик: отпустили Shift); встанем, как только над головой будет место
    public void EndSlide()
    {
        if (!isSliding) return;
        StopSliding();
    }

    // Начать подкат (Shift на земле): вперёд по взгляду, присев; false -- сейчас нельзя
    public bool StartSlide()
    {
        if (isSliding || slideCooldownTimer > 0f || !grounded) return false;
        isSliding = true;
        slideTimer = slideDuration;
        slideDir = Flat(orientation.forward);
        collisionBeforeSlide = rb.collisionDetectionMode;
        if (!isSlamming) rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // на скорости не влезть внутрь
        // в подкате приседаем: капсула ниже (проезжаем под препятствиями), камеру опускает CameraBob
        isCrouching = true;
        ApplyCrouchCollider(crouchHeight);
        return true;
    }

    private void StopSliding()
    {
        isSliding = false;
        slideCooldownTimer = slideCooldown;
        if (!isSlamming && rb != null) rb.collisionDetectionMode = collisionBeforeSlide;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
    }

    // Капсула игрока в мире: концы и радиус
    private void CapsuleEnds(out Vector3 top, out Vector3 bottom, out float radius)
    {
        Transform t = capsule.transform;
        Vector3 s = t.lossyScale;
        radius = capsule.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        float half = Mathf.Max(0f, capsule.height * 0.5f * Mathf.Abs(s.y) - radius);
        Vector3 c = t.TransformPoint(capsule.center);
        top = c + t.up * half;
        bottom = c - t.up * half;
    }

    // Помеха подкату: неподвижная вещь (не враг -- врагов бьём ногой, не катящийся предмет -- его толкаем)
    private bool Blocks(Collider c)
    {
        if (c == null || c.isTrigger || c.transform.IsChildOf(transform)) return false;
        Rigidbody r = c.attachedRigidbody;
        if (r != null && !r.isKinematic) return false;
        return c.GetComponentInParent<IDamageable>() == null;
    }

    // Куда катиться дальше: впереди вещь под углом -- вдоль неё, в лоб -- отскок
    private Vector3 SlideAround(Vector3 dir)
    {
        if (capsule == null) return dir;
        CapsuleEnds(out Vector3 top, out Vector3 bottom, out float r);
        float lift = 0.12f;                                       // пол под ногами не цепляем
        float dist = slideSpeed * Time.fixedDeltaTime + 0.25f;
        int n = Physics.CapsuleCastNonAlloc(top, bottom + Vector3.up * lift, r * 0.9f, dir, castHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 normal = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = castHits[i];
            if (h.distance <= 0f || !Blocks(h.collider) || Mathf.Abs(h.normal.y) > 0.7f) continue;   // склоны и пол -- не стена
            if (h.distance < best) { best = h.distance; normal = h.normal; }
        }
        if (best == float.MaxValue) return dir;
        Vector3 wall = Flat(normal);
        if (Vector3.Dot(dir, -wall) >= headOnDot)
        {
            SlideBounces++;
            StopSliding();
            rb.linearVelocity = wall * slideBounce + Vector3.up * Mathf.Max(0f, rb.linearVelocity.y);
            return dir;
        }
        return Flat(Vector3.ProjectOnPlane(dir, wall));
    }

    // Под ногами не «земля», а любая неподвижная вещь (крыша навеса, ящик, скамейка), не круче maxSlopeAngel --
    // тоже стоим: тормозим, прыгаем, а не съезжаем, как по льду
    private bool StandsOnSolid()
    {
        if (capsule == null) return false;
        CapsuleEnds(out Vector3 _, out Vector3 bottom, out float r);
        float probe = r * 0.9f;
        Vector3 from = bottom + Vector3.up * (r - probe + 0.05f);
        int n = Physics.SphereCastNonAlloc(from, probe, Vector3.down, castHits, 0.3f, ~0, QueryTriggerInteraction.Ignore);
        float minUp = Mathf.Cos(Mathf.Clamp(maxSlopeAngel, 1f, 89f) * Mathf.Deg2Rad);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = castHits[i];
            if (h.distance > 0f && h.normal.y >= minUp && Blocks(h.collider)) return true;
        }
        return false;
    }

    // Влезли в коллайдер (подкат, встали из приседа) -- вытолкнуть наружу по кратчайшему пути
    private void Unstick()
    {
        if (capsule == null) return;
        CapsuleEnds(out Vector3 top, out Vector3 bottom, out float r);
        int n = Physics.OverlapCapsuleNonAlloc(top, bottom, r, overlapHits, ~0, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Collider c = overlapHits[i];
            if (!Blocks(c)) continue;
            if (Physics.ComputePenetration(capsule, capsule.transform.position, capsule.transform.rotation,
                                           c, c.transform.position, c.transform.rotation, out Vector3 d, out float depth) && depth > 0.05f)
                push += d * depth;
        }
        if (push.sqrMagnitude < 1e-6f) return;
        Unsticks++;
        rb.position += push;
        Vector3 v = rb.linearVelocity;
        Vector3 into = Vector3.Project(v, -push.normalized);
        if (Vector3.Dot(v, push) < 0f) rb.linearVelocity = v - into;     // не давить обратно в вещь
    }


}