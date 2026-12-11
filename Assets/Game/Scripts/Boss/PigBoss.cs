using System;
using System.Collections.Generic;
using UnityEngine;

// Мистер Есений Свинтус -- босс музыкального центра: огромная плоская картинка (Lvl2/Boombox/Boss/svintus_boss.png)
// лицом к камере. Бегает по арене маршрутами (routes, по кругу один за другим; на перепадах высоты -- прыжок по дуге),
// переваливается на бегу, сносит всё, что рядом (Breakable), а за ним тянется след из взрывов (BossExplosion).
// Удары ритм-боя -- Hit(урон): вспыхивает красным и дёргается. Финал: Lunge -- прыжок на игрока и зависание в воздухе,
// Die -- улетает, кувыркаясь. Ведёт его PigBossFight.
public class PigBoss : MonoBehaviour
{
    [Serializable]
    public class Route
    {
        public Vector3[] points;
    }

    public enum State { Idle, Run, Lunge, Hover, Dead }

    [Header("Вид")]
    public Transform body;                       // квадрат с картинкой (низ -- у ног), ребёнок этого объекта
    public float height = 4.2f;

    [Header("Бег")]
    public Route[] routes;
    public float speed = 10f;
    public float hopHeight = 3f;                 // прыжок между ярусами -- на столько выше верхней точки
    public float trailEvery = 0.2f;              // взрывы за спиной -- так часто
    public float trailSize = 3.2f;

    [Header("Здоровье")]
    public float maxHealth = 1000f;

    public State Mode { get; private set; }
    public float Health { get; private set; }
    public float Fraction => maxHealth > 0f ? Health / maxHealth : 0f;
    public int RouteIndex { get; private set; }
    public int Laps { get; private set; }
    public int Smashed { get; private set; }
    public Vector3 Velocity { get; private set; }
    public Vector3 Center => transform.position + Vector3.up * height * 0.5f;

    private int point;
    private Vector3 from, to;
    private float legT, legLen, legHop;
    private float trailT, hitFlash, wobble;
    private Renderer rend;
    private MaterialPropertyBlock mpb;
    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
    private Vector3 lungeFrom, lungeTo;
    private float lungeT, lungeTime, deadT;
    private Vector3 deadVel;
    private bool facingLeft = true;

    void Awake()
    {
        Health = maxHealth;
        if (body != null) rend = body.GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();
    }

    public void ResetHealth() => Health = maxHealth;

    public void StartRunning()
    {
        if (routes == null || routes.Length == 0) return;
        Mode = State.Run;
        RouteIndex = 0;
        point = 0;
        from = transform.position;
        BeginLeg(routes[0].points[0]);
    }

    public void Hit(float damage)
    {
        if (Mode == State.Dead) return;
        Health = Mathf.Max(0f, Health - damage);
        hitFlash = 1f;
        wobble = 1f;
    }

    // Прыжок на точку (у камеры игрока) за time секунд; там он зависает и мелко дрожит
    public void Lunge(Vector3 target, float time)
    {
        Mode = State.Lunge;
        lungeFrom = transform.position;
        lungeTo = target;
        lungeT = 0f;
        lungeTime = Mathf.Max(0.1f, time);
    }

    // Отлететь чуть назад (после промаха игрока) и снова зависнуть
    public void Recoil(Vector3 away, float dist)
    {
        lungeTo += away.normalized * dist;
        transform.position = lungeTo;
    }

    public void Die(Vector3 from)
    {
        Mode = State.Dead;
        Health = 0f;
        Vector3 d = transform.position - from;
        d.y = 0f;
        deadVel = (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * 18f + Vector3.up * 14f;
        deadT = 0f;
        hitFlash = 1f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        hitFlash = Mathf.Max(0f, hitFlash - dt * 4f);
        wobble = Mathf.Max(0f, wobble - dt * 3f);
        switch (Mode)
        {
            case State.Run: Run(dt); break;
            case State.Lunge:
                lungeT += dt;
                float k = Mathf.Clamp01(lungeT / lungeTime);
                transform.position = Vector3.Lerp(lungeFrom, lungeTo, 1f - (1f - k) * (1f - k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 3f;
                if (k >= 1f) Mode = State.Hover;
                break;
            case State.Hover:
                transform.position = lungeTo + new Vector3(Mathf.Sin(Time.unscaledTime * 31f), Mathf.Sin(Time.unscaledTime * 23f), 0f) * 0.04f;
                break;
            case State.Dead:
                deadT += dt;
                deadVel += Physics.gravity * dt * 0.5f;
                transform.position += deadVel * dt;
                if (deadT > 3f) gameObject.SetActive(false);
                break;
        }
        Animate();
    }

    private void Run(float dt)
    {
        legT += dt * speed;
        float k = legLen > 0.01f ? Mathf.Clamp01(legT / legLen) : 1f;
        Vector3 p = Vector3.Lerp(from, to, k);
        if (legHop > 0f) p.y = Mathf.Lerp(from.y, to.y, k) + Mathf.Sin(k * Mathf.PI) * legHop;
        Velocity = (p - transform.position) / Mathf.Max(dt, 1e-4f);
        transform.position = p;
        if (k >= 1f) NextPoint();

        trailT += dt;
        if (trailT >= trailEvery && legHop <= 0f)
        {
            trailT = 0f;
            Vector3 back = Velocity;
            back.y = 0f;
            back = back.sqrMagnitude > 0.1f ? back.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, back) * UnityEngine.Random.Range(-1.2f, 1.2f);
            Vector3 at = transform.position - back * 2.2f + side;
            BossExplosion.Spawn(at, trailSize * UnityEngine.Random.Range(0.8f, 1.2f), UnityEngine.Random.value < 0.35f);
            if (UnityEngine.Random.value < 0.55f) Scorch.Place(at, trailSize * 0.5f);        // след остаётся на полу
        }

        for (int i = Breakable.All.Count - 1; i >= 0; i--)
        {
            Breakable b = Breakable.All[i];
            if (b == null || b.Broken) continue;
            Vector3 d = b.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 2.5f) continue;
            d.y = 0f;
            if (d.sqrMagnitude <= b.radius * b.radius) { b.Break(transform.position); Smashed++; wobble = 1f; }
        }
    }

    private void NextPoint()
    {
        point++;
        Vector3[] pts = routes[RouteIndex].points;
        if (point >= pts.Length)
        {
            point = 0;
            RouteIndex = (RouteIndex + 1) % routes.Length;
            if (RouteIndex == 0) Laps++;
            pts = routes[RouteIndex].points;
        }
        from = transform.position;
        BeginLeg(pts[point]);
    }

    private void BeginLeg(Vector3 target)
    {
        to = target;
        Vector3 flat = to - from;
        flat.y = 0f;
        legLen = flat.magnitude;
        legT = 0f;
        legHop = Mathf.Abs(to.y - from.y) > 0.5f ? hopHeight + Mathf.Abs(to.y - from.y) * 0.5f : 0f;
        if (legHop > 0f) legLen = Mathf.Max(legLen, 6f);      // прыжок не мгновенный
    }

    // Лицом к камере, переваливается на бегу, после удара дёргается и краснеет
    private void Animate()
    {
        if (body == null) return;
        Camera cam = Camera.main;
        float t = Time.time;
        if (cam != null)
        {
            Vector3 look = transform.position - cam.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            // бежит вправо по экрану -- отражаем (на картинке пятачок смотрит влево)
            float side = Vector3.Dot(Velocity, cam.transform.right);
            if (Mode == State.Run && Mathf.Abs(side) > 1f) facingLeft = side < 0f;
        }
        bool running = Mode == State.Run;
        float step = running ? Mathf.Sin(t * 14f) : Mathf.Sin(t * 3f) * 0.4f;
        float squash = 1f + step * 0.06f + wobble * Mathf.Sin(t * 50f) * 0.08f;
        float sx = height / squash * (facingLeft ? 1f : -1f);
        body.localScale = new Vector3(sx, height * squash, 1f);
        body.localPosition = new Vector3(0f, height * squash * 0.5f + (running ? Mathf.Abs(step) * 0.25f : 0f), 0f);
        float roll = running ? step * 6f : 0f;
        if (Mode == State.Dead) roll = deadT * 720f;
        if (Mode == State.Lunge || Mode == State.Hover) roll = Mathf.Sin(t * 9f) * 4f;
        body.localRotation = Quaternion.Euler(0f, 0f, roll);

        if (rend != null)
        {
            rend.GetPropertyBlock(mpb);
            mpb.SetColor(ColorId, Color.Lerp(Color.white, new Color(1f, 0.25f, 0.25f), hitFlash));
            rend.SetPropertyBlock(mpb);
        }
    }

    public static float RouteLength(IList<Vector3> pts)
    {
        float s = 0f;
        for (int i = 1; i < pts.Count; i++) s += Vector3.Distance(pts[i - 1], pts[i]);
        return s;
    }
}
