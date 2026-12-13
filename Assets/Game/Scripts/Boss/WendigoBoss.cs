using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Вендиго -- финальный босс (Lvl3_Tower, первая фаза). Ведёт его WendigoFight.
//   Idle    -- стоит в ритуальном круге, смотрит на игрока (ждёт, пока тот подойдёт -- диалог);
//   Fly     -- летает над крышей от точки к точке (выше роста, но в досягаемости пули), всегда лицом к игроку,
//              покачивается и клонится по ходу; по очереди атакует:
//                0 -- залп огненных шаров (3, к концу -- 5; летят за игроком, где упали -- горит огонь 4 с);
//                1 -- веер ледяных осколков;
//                2 -- огненный дождь (метеоры в отмеченные круги вокруг игрока, тоже оставляют огонь);
//                3 -- прыжок-удар: круг на полу, падает туда и бьёт -- потом пару секунд стоит на полу
//                     (по нему можно рубить мечом, урон больше);
//                4 -- прыжок с кольцами: взмывает высоко, обрушивается на крышу -- по полу расходятся огненные
//                     кольца-волны (5, с половины здоровья -- 7; их надо перепрыгивать), потом стоит на полу;
//   Down    -- здоровье кончилось: опускается к краю крыши, шатается (дальше -- вертолёт);
//   Carried -- его увёл вертолёт (WendigoFight двигает сам).
// Анимации (Wendigo.fbx, Legacy): Idle, Fly, Cast, Slam, Roar -- tools/blender/lvl3_boss_models.py.
// Урон получает через IDamageable (пули, меч, подкат) -- по коллайдеру тела.
public class WendigoBoss : MonoBehaviour, IDamageable
{
    public enum State { Idle, Fly, Swoop, Grounded, Down, Carried }
    public const int Fireballs = 0, Ice = 1, Rain = 2, Swoop = 3, Rings = 4;

    public WendigoFight fight;
    public Transform model;                      // модель (лицом к +Z), растёт от ног
    public Transform head;                       // кость головы -- отсюда летят шары
    public Transform pear;                       // Тето-груша в правой руке (в финале -- превращается в Тето)
    public float height = 6.5f;                  // рост модели, м
    public float maxHealth = 4200f;
    public float flyHeight = 6.5f, flySpeed = 9f;
    public float arenaRadius = 28f;              // летает над кругом такого радиуса
    public float attackEvery = 2.4f;             // пауза между атаками (к концу -- быстрее)
    public float groundedBonus = 1.6f;           // на полу урон по нему больше
    public float slamDamage = 26f, slamRadius = 4.5f;
    public int ringCount = 5;
    public float ringGap = 0.7f;
    public Light glow;                           // свечение пасти: цвет атаки, перед ней -- разгорается
    public AudioClip roar, fireCast, iceCast;

    public State Now { get; private set; } = State.Idle;
    public float Health { get; private set; }
    public float Fraction => maxHealth > 0f ? Mathf.Clamp01(Health / maxHealth) : 0f;
    public bool Vulnerable => Now == State.Fly || Now == State.Swoop || Now == State.Grounded;
    public Vector3 Mouth => head != null ? head.position + transform.forward * height * 0.08f
                                         : transform.position + transform.rotation * new Vector3(0f, height * 0.78f, height * 0.42f);
    public Vector3 Center => transform.position + Vector3.up * height * 0.55f;
    public int Attacks { get; private set; }
    public int LastAttack { get; private set; } = -1;
    public string Clip { get; private set; } = "";
    public System.Action Defeated;

    private Vector3 goal, vel;
    private float nextAttack, stateT, flash, lean;
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private AudioSource voice;
    private Coroutine attack;
    private int queued = -1;
    private Animation anim;
    private readonly Dictionary<string, string> clips = new Dictionary<string, string>();

    void Awake()
    {
        Health = maxHealth;
        renderers = model != null ? model.GetComponentsInChildren<Renderer>() : GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 0.6f;
        voice.minDistance = 12f;
        voice.maxDistance = 140f;
        if (glow != null) glow.intensity = 0f;
        anim = model != null ? model.GetComponentInChildren<Animation>() : GetComponentInChildren<Animation>();
        if (anim != null)
        {
            foreach (AnimationState s in anim)                     // «WendigoRig|Fly» -> «Fly»
            {
                string key = s.name.Substring(s.name.LastIndexOf('|') + 1);
                clips[key] = s.name;
                bool loop = key == "Idle" || key == "Fly";
                s.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            }
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            Play("Idle", 0f);
        }
    }

    // Анимация по короткому имени (Idle, Fly, Cast, Slam, Roar), плавно
    public void Play(string name, float fade = 0.25f)
    {
        if (anim == null || !clips.TryGetValue(name, out string full)) return;
        Clip = name;
        if (fade <= 0f) anim.Play(full);
        else
        {
            anim[full].time = 0f;
            anim.CrossFade(full, fade);
        }
    }

    public void ResetHealth() => Health = maxHealth;

    public void Roar()
    {
        if (roar != null) voice.PlayOneShot(roar, 1f);
    }

    // Следующей будет эта атака (проверки, сценарий)
    public void QueueAttack(int kind)
    {
        queued = kind;
        nextAttack = Mathf.Min(nextAttack, 0.2f);
    }

    // Начало боя: взмывает над кругом
    public void TakeOff()
    {
        Now = State.Fly;
        stateT = 0f;
        nextAttack = 1.6f;
        goal = transform.position + Vector3.up * flyHeight;
        Roar();
        Play("Fly");
    }

    public void TakeDamage(float amount)
    {
        if (!Vulnerable || amount <= 0f) return;
        Health -= amount * (Now == State.Grounded ? groundedBonus : 1f);
        flash = 1f;
        if (Health <= 0f)
        {
            Health = 0f;
            if (attack != null) StopCoroutine(attack);
            attack = null;
            if (glow != null) glow.intensity = 0f;
            Now = State.Down;
            stateT = 0f;
            Roar();
            Play("Roar");
            Defeated?.Invoke();
        }
    }

    // Вертолёт забирает: дальше двигает WendigoFight
    public void Carry()
    {
        if (attack != null) StopCoroutine(attack);
        attack = null;
        Now = State.Carried;
        Play("Fly");
    }

    // Восстановить сразу во второй фазе (после смерти игрока): здоровье 0, в вертолёте
    public void SkipToCarried()
    {
        Health = 0f;
        Carry();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        stateT += dt;
        flash = Mathf.Max(0f, flash - dt * 6f);
        Tint();
        PlayerHealth p = PlayerReach.Player;
        Vector3 target = p != null ? p.transform.root.position : transform.position + transform.forward;

        switch (Now)
        {
            case State.Idle:
                Face(target, dt, 2f);
                break;
            case State.Fly:
                if (Arrived()) goal = NextPoint(target);
                Move(dt);
                Face(target, dt, 4f);
                if (fight != null && fight.Busy) break;
                nextAttack -= dt;
                if (nextAttack <= 0f && attack == null && p != null && !p.IsDead) attack = StartCoroutine(Attack(p));
                break;
            case State.Swoop:
            case State.Grounded:
                Face(target, dt, 1.5f);
                break;
            case State.Down:
                transform.position = Vector3.SmoothDamp(transform.position, goal, ref vel, 1.2f, 12f, dt);
                transform.rotation = Quaternion.Euler(Mathf.Sin(stateT * 3f) * 6f, transform.eulerAngles.y, Mathf.Sin(stateT * 2.3f) * 8f);
                if (stateT > 1.6f && Clip == "Roar") Play("Idle", 0.5f);
                break;
        }
        if (Now == State.Fly || Now == State.Idle)
        {
            Vector3 v = vel;
            v.y = 0f;
            lean = Mathf.Lerp(lean, Mathf.Clamp(Vector3.Dot(v, transform.forward) * 1.5f, -12f, 14f), dt * 3f);
            if (model != null) model.localRotation = Quaternion.Euler(lean, 0f, Mathf.Sin(Time.time * 1.3f) * 4f);
            if (model != null) model.localPosition = Vector3.up * (Now == State.Fly ? Mathf.Sin(Time.time * 2.1f) * 0.35f : 0f);
        }
        else if (model != null)
        {
            model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.identity, dt * 4f);
            model.localPosition = Vector3.Lerp(model.localPosition, Vector3.zero, dt * 4f);
        }
    }

    // Куда опуститься, когда кончилось здоровье (вертолёт заберёт отсюда)
    public void SinkTo(Vector3 at)
    {
        goal = at;
        vel = Vector3.zero;
    }

    private bool Arrived() => (transform.position - goal).sqrMagnitude < 4f || stateT > 6f;

    private Vector3 NextPoint(Vector3 player)
    {
        stateT = 0f;
        Vector3 c = fight != null ? fight.ArenaCenter : Vector3.zero;
        for (int i = 0; i < 10; i++)
        {
            Vector2 r = Random.insideUnitCircle * arenaRadius;
            Vector3 p = c + new Vector3(r.x, 0f, r.y);
            float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(player.x, 0f, player.z));
            if (d > 9f && d < 26f) return p + Vector3.up * (flyHeight + Random.Range(-1f, 2.5f));
        }
        return c + Vector3.up * flyHeight;
    }

    private void Move(float dt) => transform.position = Vector3.SmoothDamp(transform.position, goal, ref vel, 1.1f, flySpeed, dt);

    private void Face(Vector3 target, float dt, float speed)
    {
        Vector3 d = target - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        Quaternion want = Quaternion.LookRotation(d.normalized);
        transform.rotation = Quaternion.Slerp(Quaternion.Euler(0f, transform.eulerAngles.y, 0f), want, Mathf.Clamp01(dt * speed));
    }

    private void Tint()
    {
        if (renderers == null) return;
        Color c = Color.Lerp(Color.white, new Color(1f, 0.35f, 0.3f), flash);
        foreach (Renderer r in renderers)
        {
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }
    }

    // ---------------------------------------------------------------- атаки

    private int Pick()
    {
        if (queued >= 0) { int q = queued; queued = -1; return q; }
        if (Attacks == 0) return Fireballs;
        // огненные шары -- чаще всего, кольца -- часто, остальное -- реже; одно и то же два раза подряд -- редко
        int[] bag = { Fireballs, Fireballs, Fireballs, Ice, Rain, Swoop, Rings, Rings };
        int kind;
        int tries = 0;
        do kind = bag[Random.Range(0, bag.Length)]; while (kind == LastAttack && ++tries < 4);
        return kind;
    }

    private IEnumerator Attack(PlayerHealth p)
    {
        int kind = Pick();
        LastAttack = kind;
        Attacks++;
        if (kind == Swoop || kind == Rings)
        {
            if (glow != null) glow.intensity = 0f;
            yield return kind == Swoop ? SwoopAt(p) : LeapRings(p);
        }
        else
        {
            Color c = kind == Ice ? new Color(0.45f, 0.8f, 1f) : new Color(1f, 0.45f, 0.12f);
            Play("Cast", 0.15f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)                  // замах: пасть разгорается
            {
                if (glow != null) { glow.color = c; glow.intensity = Mathf.Lerp(0f, 9f, t / 0.6f); }
                yield return null;
            }
            switch (kind)
            {
                case Fireballs:
                    if (fireCast != null) voice.PlayOneShot(fireCast, 0.9f);
                    int n = Fraction < 0.5f ? 5 : 3;
                    for (int i = 0; i < n; i++)
                    {
                        float side = n > 1 ? Mathf.Lerp(-1f, 1f, i / (float)(n - 1)) : 0f;
                        fight.Fireball(Mouth, p, side * 14f);
                        yield return new WaitForSeconds(0.22f);
                    }
                    break;
                case Ice:
                    if (iceCast != null) voice.PlayOneShot(iceCast, 0.9f);
                    int volleys = Fraction < 0.5f ? 2 : 1;
                    for (int v = 0; v < volleys; v++)
                    {
                        fight.IceFan(Mouth, p, 5 + v * 2, 36f);
                        yield return new WaitForSeconds(0.5f);
                    }
                    break;
                default:
                    if (fireCast != null) voice.PlayOneShot(fireCast, 0.7f);
                    Roar();
                    yield return fight.FireRain(p, Fraction < 0.5f ? 8 : 6);
                    break;
            }
            yield return new WaitForSeconds(0.3f);
            if (Now == State.Fly) Play("Fly", 0.4f);
        }
        if (glow != null) glow.intensity = 0f;
        nextAttack = attackEvery * Mathf.Lerp(0.6f, 1f, Fraction) + Random.Range(-0.4f, 0.6f);
        attack = null;
    }

    private Vector3 Floor(Vector3 at)
    {
        at.y = fight != null ? fight.ArenaCenter.y : 0f;
        return at;
    }

    // Прыжок-удар: круг на полу, падает туда, бьёт, стоит на полу -- можно рубить
    private IEnumerator SwoopAt(PlayerHealth p)
    {
        Now = State.Swoop;
        Vector3 at = Floor(p.transform.root.position);
        GameObject ring = fight != null ? fight.WarnRing(at, slamRadius) : null;
        Vector3 from = transform.position, up = from + Vector3.up * 3f;
        Play("Slam", 0.2f);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)                     // подлетел и замер над целью
        {
            transform.position = Vector3.Lerp(from, up, Mathf.SmoothStep(0f, 1f, t / 0.8f));
            yield return null;
        }
        Roar();
        from = transform.position;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = t / 0.45f;
            transform.position = Vector3.Lerp(from, at, k * k);
            yield return null;
        }
        transform.position = at;
        if (ring != null) Destroy(ring);
        if (fight != null) fight.Slam(at, slamRadius, slamDamage);
        yield return Stand(at, 2.2f);
    }

    // Прыжок с кольцами: свечой вверх, обрушился -- по полу расходятся огненные кольца (перепрыгивать)
    private IEnumerator LeapRings(PlayerHealth p)
    {
        Now = State.Swoop;
        Vector3 c = fight != null ? fight.ArenaCenter : Vector3.zero;
        Vector3 at = Floor(Vector3.Lerp(c, p.transform.root.position, 0.35f));
        Vector3 from = transform.position, top = at + Vector3.up * 16f;
        Play("Roar", 0.2f);
        Roar();
        for (float t = 0f; t < 0.5f; t += Time.deltaTime) yield return null;
        Play("Slam", 0.2f);
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)                     // вверх по дуге
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            transform.position = Vector3.Lerp(from, top, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 3f;
            yield return null;
        }
        GameObject warn = fight != null ? fight.WarnRing(at, slamRadius * 1.3f) : null;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime) yield return null;   // завис -- круг на полу
        from = transform.position;
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            float k = t / 0.4f;
            transform.position = Vector3.Lerp(from, at, k * k);
            yield return null;
        }
        transform.position = at;
        if (warn != null) Destroy(warn);
        if (fight != null)
        {
            fight.Slam(at, slamRadius, slamDamage);
            fight.FireRings(at, Fraction < 0.5f ? ringCount + 2 : ringCount, ringGap);
        }
        yield return Stand(at, 2.6f);
    }

    // Стоит на полу после удара (уязвим сильнее), потом снова взлетает
    private IEnumerator Stand(Vector3 at, float seconds)
    {
        Now = State.Grounded;
        vel = Vector3.zero;
        for (float t = 0f; t < seconds && Now == State.Grounded; t += Time.deltaTime)
        {
            if (t > 0.9f && Clip == "Slam") Play("Roar", 0.3f);
            yield return null;
        }
        if (Now != State.Grounded) yield break;
        Now = State.Fly;
        stateT = 0f;
        goal = at + Vector3.up * flyHeight;
        Play("Fly", 0.3f);
    }
}
