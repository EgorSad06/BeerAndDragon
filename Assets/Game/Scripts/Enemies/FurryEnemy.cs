using UnityEngine;
using UnityEngine.UI;

// Фурри: плоская 2D-картинка (всегда повёрнута к камере), бегает за игроком и бьёт вблизи -- стрелять не умеет.
//  - картинка -- случайная из skins (материалы со спрайтами), бег -- подпрыгивания и покачивание картинки;
//  - удар: короткий замах, потом урон игроку, звук «НЯЯ» и надпись «NYAA~» над головой;
//  - упёрся в дерево -- обходит сбоку; от ударов отлетает (Damageable.LastHitImpulse);
//  - смерть: крик Вильгельма, картинка подлетает с вращением, падает плашмя на землю и исчезает.
// Здоровье и вспышка от урона -- Damageable; оружие, меч, подкат и удар с неба бьют фурри как любого врага.
// Префаб: Assets/Game/Prefabs/Enemies/Furry (Tools > BeerAndDragon > Build Furry Enemy); появляются из FurrySpawnZone.
[RequireComponent(typeof(CharacterController), typeof(Damageable))]
public class FurryEnemy : MonoBehaviour
{
    [Header("Вид")]
    public Material[] skins;
    public float height = 1.9f;
    public Transform sprite;

    [Header("Погоня")]
    public float speed = 5.5f;
    [Range(0f, 0.5f)] public float speedJitter = 0.15f;
    public float detectRange = 60f;
    public float gravity = 20f;

    [Header("Атака")]
    public float attackRange = 1.7f;
    public float damage = 10f;
    public float windup = 0.25f;
    public float cooldown = 1.1f;

    [Header("Звуки")]
    public AudioClip nya;
    public AudioClip deathScream;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Надпись над головой при ударе")]
    public string shout = "NYAA~";
    public Color shoutColor = new Color(1f, 0.55f, 0.8f);
    public Color shoutOutline = new Color(0.2f, 0f, 0.1f);

    private enum State { Chase, Windup, Dead }

    private CharacterController cc;
    private Damageable health;
    private AudioSource voice;
    private Renderer spriteRenderer;
    private Transform player;
    private PlayerHealth playerHealth;
    private State state;
    private float runSpeed, verticalSpeed, phase, stateTime, nextAttack, nextLook;
    private float sidestep, stuckTime, sideUntil;
    private Vector3 knock, lastPos;
    private float facing = 1f;

    // смерть
    private Vector3 deathVel;
    private float deathSpin, deathRoll, deathTime, groundY;
    private bool landed;

    // надпись «NYAA~»
    private Text bubble;
    private float bubbleTime = -1f;

    public bool IsDead => state == State.Dead;
    public Material Skin { get; private set; }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        health = GetComponent<Damageable>();
        health.destroyOnDeath = false;
        health.Damaged += OnDamaged;
        health.Died += OnDied;
        if (sprite == null) sprite = transform.Find("Sprite");
        spriteRenderer = sprite != null ? sprite.GetComponent<Renderer>() : null;
        if (skins != null && skins.Length > 0 && spriteRenderer != null) SetSkin(skins[Random.Range(0, skins.Length)]);
        runSpeed = speed * (1f + Random.Range(-speedJitter, speedJitter));
        phase = Random.value * 10f;

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0.85f;
        voice.minDistance = 4f;
        voice.maxDistance = 40f;
        voice.rolloffMode = AudioRolloffMode.Linear;
        lastPos = transform.position;
    }

    // Картинка фурри: материал и пропорции квадрата по текстуре (низ картинки -- у ног)
    public void SetSkin(Material m)
    {
        Skin = m;
        spriteRenderer.sharedMaterial = m;
        Texture tex = m != null ? m.mainTexture : null;
        float aspect = tex != null && tex.height > 0 ? tex.width / (float)tex.height : 0.6f;
        sprite.localScale = new Vector3(height * aspect, height, 1f);
        sprite.localPosition = new Vector3(0f, height * 0.5f, 0f);
    }

    void Update()
    {
        if (state == State.Dead)
        {
            DeathUpdate(Time.deltaTime);
            return;
        }
        float dt = Time.deltaTime;
        FindPlayer();
        Vector3 move = Vector3.zero;
        bool alive = player != null && playerHealth != null && !playerHealth.IsDead;

        if (state == State.Windup)
        {
            stateTime += dt;
            if (stateTime >= windup)
            {
                if (alive && FurryTactics.InReach(transform.position, player.position, attackRange * 1.25f)) Strike();
                state = State.Chase;
                nextAttack = Time.time + cooldown;
            }
        }
        else if (alive)
        {
            float dist = Flat(player.position - transform.position).magnitude;
            if (FurryTactics.InReach(transform.position, player.position, attackRange) && Time.time >= nextAttack)
            {
                state = State.Windup;
                stateTime = 0f;
            }
            else if (dist <= detectRange && dist > attackRange * 0.75f)
            {
                // в лабиринте (MazeNav) -- по клеткам пути, а не напрямик сквозь стены
                Vector3 target = player.position;
                MazeNav nav = MazeNav.Current;
                bool chase = true;
                if (nav != null)
                {
                    target = nav.Waypoint(transform.position, player.position, out int cells);
                    chase = cells <= nav.detectCells;
                }
                float side = Time.time < sideUntil && nav == null ? sidestep : 0f;
                if (chase) move = FurryTactics.ChaseDirection(transform.position, target, side) * runSpeed;
            }
        }

        if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed -= gravity * dt;
        knock = Vector3.MoveTowards(knock, Vector3.zero, 12f * dt);
        Vector3 before = transform.position;
        cc.Move((move + knock + Vector3.up * verticalSpeed) * dt);

        // упёрся (дерево, камень) -- полсекунды обходит сбоку
        float moved = Flat(transform.position - before).magnitude;
        if (move.sqrMagnitude > 0f && FurryTactics.Stuck(moved, move.magnitude * dt)) stuckTime += dt;
        else stuckTime = 0f;
        if (stuckTime > 0.25f && Time.time >= sideUntil)
        {
            sidestep = Random.value < 0.5f ? -70f : 70f;
            sideUntil = Time.time + 0.7f;
            stuckTime = 0f;
        }
        Vector3 v = Flat(transform.position - lastPos) / Mathf.Max(dt, 1e-4f);
        lastPos = transform.position;
        phase += v.magnitude * dt * 2.4f;
    }

    void LateUpdate()
    {
        Camera cam = ViewCamera();
        if (sprite == null || cam == null) return;
        Vector3 look = Flat(sprite.position - cam.transform.position);
        if (look.sqrMagnitude < 1e-4f) look = cam.transform.forward;
        Quaternion face = Quaternion.LookRotation(look.normalized, Vector3.up);

        if (state == State.Dead)
        {
            DeathPose(face);
        }
        else
        {
            // смотрит туда, куда бежит (картинка отражается)
            Vector3 v = Flat(player != null ? player.position - transform.position : Vector3.zero);
            float side = Vector3.Dot(v, cam.transform.right);
            if (Mathf.Abs(side) > 0.2f) facing = side > 0f ? 1f : -1f;

            float amount = Mathf.Clamp01(Flat(cc.velocity).magnitude / Mathf.Max(0.1f, runSpeed));
            FurryTactics.RunPose(phase, amount, out float hop, out float roll, out float squash);
            float grow = 1f;
            if (state == State.Windup)
            {
                float k = Mathf.Clamp01(stateTime / Mathf.Max(0.01f, windup));
                grow = 1f + 0.15f * k;              // замах: раздувается и откидывается
                roll -= 12f * k * facing;
            }
            Vector3 baseScale = BaseScale();
            sprite.localScale = new Vector3(baseScale.x * facing * grow, baseScale.y * squash * grow, 1f);
            sprite.localPosition = new Vector3(0f, height * 0.5f * squash * grow + hop, 0f);
            sprite.rotation = face * Quaternion.Euler(0f, 0f, roll);
        }
        UpdateBubble(cam);
    }

    private Vector3 BaseScale()
    {
        Texture tex = Skin != null ? Skin.mainTexture : null;
        float aspect = tex != null && tex.height > 0 ? tex.width / (float)tex.height : 0.6f;
        return new Vector3(height * aspect, height, 1f);
    }

    // Камера, к которой повёрнута картинка: у камеры игрока (PlayerCam) нет тега MainCamera, поэтому
    // Camera.main бывает пуст -- тогда камера в иерархии игрока, иначе любая включённая
    private static Camera view;

    public static Camera ViewCamera()
    {
        if (view != null && view.isActiveAndEnabled) return view;
        view = Camera.main;
        if (view != null) return view;
        PlayerHealth p = FindFirstObjectByType<PlayerHealth>();
        if (p != null) view = p.transform.root.GetComponentInChildren<Camera>();
        if (view == null)
            foreach (Camera c in Camera.allCameras)
                if (c.targetTexture == null) { view = c; break; }
        return view;
    }

    private void FindPlayer()
    {
        if (player != null || Time.time < nextLook) return;
        nextLook = Time.time + 1f;
        playerHealth = FindFirstObjectByType<PlayerHealth>();
        player = playerHealth != null ? playerHealth.transform : null;
    }

    // Удар достал: урон игроку и «НЯЯ»
    private void Strike()
    {
        playerHealth.TakeDamage(damage);
        Say();
    }

    public void Say()
    {
        if (nya != null)
        {
            voice.pitch = Random.Range(0.95f, 1.15f);
            voice.PlayOneShot(nya, volume);
        }
        ShowBubble();
    }

    private void OnDamaged(float amount)
    {
        Vector3 imp = Flat(health.LastHitImpulse);
        if (imp.sqrMagnitude > 1e-4f) knock = Vector3.ClampMagnitude(imp, 9f);
        if (state == State.Windup) stateTime *= 0.5f;   // сбили замах
    }

    // ---------------- Смерть ----------------

    private void OnDied()
    {
        state = State.Dead;
        cc.enabled = false;
        groundY = transform.position.y;
        Vector3 away = Flat(health.LastHitImpulse);
        if (away.sqrMagnitude < 1e-4f && player != null) away = Flat(transform.position - player.position);
        away = away.sqrMagnitude > 1e-4f ? away.normalized : -transform.forward;
        deathVel = away * 4f + Vector3.up * 6f;
        deathSpin = (Random.value < 0.5f ? -1f : 1f) * Random.Range(540f, 900f);
        if (deathScream != null)
        {
            // отдельный объект: крик доигрывает, даже когда фурри исчезнет
            GameObject s = new GameObject("WilhelmScream");
            s.transform.position = transform.position + Vector3.up;
            AudioSource src = s.AddComponent<AudioSource>();
            src.clip = deathScream;
            src.volume = volume;
            src.spatialBlend = 0.6f;
            src.minDistance = 8f;
            src.maxDistance = 60f;
            src.pitch = Random.Range(0.97f, 1.03f);
            src.Play();
            Destroy(s, deathScream.length + 0.5f);
        }
        Destroy(gameObject, 4f);
    }

    private void DeathUpdate(float dt)
    {
        deathTime += dt;
        if (!landed)
        {
            deathVel.y -= gravity * dt;
            transform.position += deathVel * dt;
            deathRoll += deathSpin * dt;
            if (transform.position.y <= groundY && deathVel.y < 0f)
            {
                transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
                landed = true;
                deathTime = 0f;
            }
        }
    }

    // Пока летит -- крутится лицом к камере; упал -- ложится плашмя на землю, потом сжимается
    private void DeathPose(Quaternion face)
    {
        Vector3 s = BaseScale();
        s.x *= facing;
        if (!landed)
        {
            sprite.localScale = s;
            sprite.localPosition = new Vector3(0f, height * 0.5f, 0f);
            sprite.rotation = face * Quaternion.Euler(0f, 0f, deathRoll);
            return;
        }
        float k = Mathf.Clamp01(deathTime / 0.25f);
        Quaternion flat = Quaternion.Euler(90f, face.eulerAngles.y, 0f);
        sprite.rotation = Quaternion.Slerp(face * Quaternion.Euler(0f, 0f, deathRoll), flat, k);
        sprite.localPosition = Vector3.Lerp(new Vector3(0f, height * 0.5f, 0f), new Vector3(0f, 0.05f, 0f), k);
        float shrink = 1f - Mathf.Clamp01((deathTime - 1.8f) / 0.6f);
        sprite.localScale = s * shrink;
    }

    // ---------------- «NYAA~» ----------------

    private void ShowBubble()
    {
        if (bubble == null)
        {
            GameObject go = new GameObject("Nya", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(400f, 120f);
            rt.localScale = Vector3.one * 0.0025f;
            GameObject t = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            t.transform.SetParent(go.transform, false);
            bubble = t.GetComponent<Text>();
            Font font = Resources.Load<Font>("UI/Menu/PirataOne-Regular");
            bubble.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bubble.fontSize = 90;
            bubble.alignment = TextAnchor.MiddleCenter;
            bubble.horizontalOverflow = HorizontalWrapMode.Overflow;
            bubble.verticalOverflow = VerticalWrapMode.Overflow;
            bubble.raycastTarget = false;
            bubble.text = shout;
            bubble.GetComponent<Outline>().effectColor = shoutOutline;
            bubble.GetComponent<Outline>().effectDistance = new Vector2(4f, -4f);
            RectTransform tr = bubble.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
        }
        bubbleTime = 0f;
        bubble.transform.parent.gameObject.SetActive(true);
    }

    private void UpdateBubble(Camera cam)
    {
        if (bubble == null || bubbleTime < 0f) return;
        bubbleTime += Time.deltaTime;
        Transform canvas = bubble.transform.parent;
        if (bubbleTime > 0.9f || state == State.Dead)
        {
            canvas.gameObject.SetActive(false);
            bubbleTime = -1f;
            return;
        }
        Vector3 toCam = Flat(cam.transform.position - transform.position);
        toCam = toCam.sqrMagnitude > 1e-4f ? toCam.normalized : Vector3.zero;
        canvas.position = transform.position + toCam * 0.35f + Vector3.up * (height * 0.8f + bubbleTime * 0.35f);
        canvas.rotation = cam.transform.rotation;
        float pop = bubbleTime < 0.12f ? bubbleTime / 0.12f : 1f;
        canvas.localScale = Vector3.one * 0.0025f * (0.6f + 0.4f * pop);
        bubble.color = new Color(shoutColor.r, shoutColor.g, shoutColor.b, Mathf.Clamp01((0.9f - bubbleTime) / 0.3f));
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}
