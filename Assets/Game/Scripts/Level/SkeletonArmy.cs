using System.Collections.Generic;
using UnityEngine;

// Армия скелетов на мосту (Lvl3_Bridge): выбегает из ворот замка (gate). Не бойцы, а сюжет и цель для пушки:
// SkeletonAI выключен, двигает их этот скрипт.
//   Chase(target) -- погоня: бегут за игроком по своим дорожкам поперёк моста (у цели -- сходятся на неё);
//   Halt(front)   -- встают строем поперёк моста шеренгами (первая -- на frontX, лицом по facing), стоят, переминаются;
//   KillAround    -- накрыло снарядом: в радиусе все разлетаются (урон с толчком -- кости в стороны);
//   Fall(x0, x1)  -- мост под ними взорван: кто стоит в этом куске -- падает в пропасть, кувыркаясь;
//   Reinforce     -- из ворот выбегают ещё (цели не кончаются).
public class SkeletonArmy : MonoBehaviour
{
    public GameObject[] prefabs = new GameObject[0];      // скелеты (SkeletonCreep, Damageable)
    public Vector3 gate;                                  // ворота башни (мир), отсюда выбегают
    public float frontX = 150f;                           // первая шеренга (по X)
    public float facing = -1f;                            // куда смотрит строй: -1 -- к меньшему X, +1 -- к большему
    public float deckY;                                   // настил моста
    public float halfWidth = 3.2f;                        // строятся в пределах +-halfWidth по Z
    public int perRow = 7;
    public float rowGap = 1.6f;
    public float runSpeed = 5.5f;
    public float chaseSpeed = 7.4f;                       // погоня: чуть медленнее бега рыцаря (8), быстрее шага (5)
    public float catchUpGap = 12f, catchUpSpeed = 14f;    // отстали дальше -- догоняют быстро (орда всё время на хвосте)
    public Transform chase;                               // за кем бегут (null -- стоят строем)
    public float rearSpawn;                               // > 0: подкрепление выбегает не из ворот, а из-за спин строя (на столько м)
    public float boneGlow = 0.85f;

    public int Alive
    {
        get
        {
            int n = 0;
            foreach (Soldier s in army) if (s.creep != null && !s.creep.IsDead) n++;
            return n;
        }
    }
    public int Spawned => army.Count;
    public int Falling { get; private set; }
    // самый передний / самый задний живой (по X, вдоль погони)
    public float LeadX => Extreme(true, false);
    public float RearX => Extreme(false, false);
    public bool Formed { get; private set; }
    public Vector3 Center
    {
        get
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Soldier s in army)
                if (s.creep != null && !s.creep.IsDead) { sum += s.creep.transform.position; n++; }
            return n > 0 ? sum / n : new Vector3(frontX + rowGap * 2f, deckY, 0f);
        }
    }

    private class Soldier
    {
        public SkeletonCreep creep;
        public Damageable health;
        public Vector3 slot;
        public float delay;
        public float lane, pace;                          // дорожка поперёк моста и скорость в погоне
        public bool falling;
        public Vector3 velocity, spin;
    }

    private readonly List<Soldier> army = new List<Soldier>();
    private int slots;

    // count -- сколько выбегает; spread -- за сколько секунд выбегут все (по одному из ворот)
    public void March(int count, float spread)
    {
        for (int i = 0; i < count; i++) Add(i * spread / Mathf.Max(1, count));
    }

    public void Reinforce(int count) => March(count, count * 0.25f);

    private void Add(float delay)
    {
        if (prefabs == null || prefabs.Length == 0) return;
        GameObject prefab = prefabs[slots % prefabs.Length];
        if (prefab == null) return;
        int k = FreeSlot();
        int row = k / perRow, col = k % perRow;
        float z = perRow > 1 ? Mathf.Lerp(-halfWidth, halfWidth, col / (float)(perRow - 1)) : 0f;
        z += (row % 2 == 0 ? 0f : 0.45f);                      // шахматкой
        var slot = new Vector3(frontX - facing * row * rowGap, deckY, Mathf.Clamp(z, -halfWidth, halfWidth));
        Vector3 from = rearSpawn > 0f && Alive > 0 ? new Vector3(Extreme(false, true) - facing * rearSpawn, deckY, 0f) : gate;
        Vector3 at = from + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-1.2f, 1.2f));
        GameObject go = Instantiate(prefab, at, Quaternion.LookRotation(Vector3.right * facing), transform);
        go.name = prefab.name + "_" + slots;
        slots++;
        var ai = go.GetComponent<SkeletonAI>();
        if (ai != null) ai.enabled = false;                    // не дерутся -- стоят строем
        CastleSection.BrightenSkeleton(go, boneGlow);
        var anim = go.GetComponent<Animator>();
        if (anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var s = new Soldier { creep = go.GetComponent<SkeletonCreep>(), health = go.GetComponent<Damageable>(), slot = slot, delay = Time.time + delay,
                              lane = Random.Range(-halfWidth, halfWidth) * 0.92f, pace = Random.Range(0.93f, 1.06f) };
        if (delay > 0f) go.SetActive(false);
        army.Add(s);
    }

    // первое место в строю, где никто живой не стоит (убитых -- заменяют)
    private int FreeSlot()
    {
        var taken = new HashSet<Vector3>();
        foreach (Soldier s in army) if (s.creep != null && !s.creep.IsDead) taken.Add(s.slot);
        for (int k = 0; ; k++)
        {
            int row = k / perRow, col = k % perRow;
            float z = perRow > 1 ? Mathf.Lerp(-halfWidth, halfWidth, col / (float)(perRow - 1)) : 0f;
            z += (row % 2 == 0 ? 0f : 0.45f);
            var slot = new Vector3(frontX - facing * row * rowGap, deckY, Mathf.Clamp(z, -halfWidth, halfWidth));
            if (!taken.Contains(slot)) return k;
        }
    }

    void Update()
    {
        bool formed = army.Count > 0;
        float dt = Time.deltaTime;
        Falling = 0;
        foreach (Soldier s in army)
        {
            if (s.creep == null) continue;
            if (s.falling)                                    // падает в пропасть
            {
                Falling++;
                Transform ft = s.creep.transform;
                s.velocity += Physics.gravity * dt;
                ft.position += s.velocity * dt;
                ft.rotation *= Quaternion.Euler(s.spin * dt);
                if (ft.position.y < deckY - 170f) { Destroy(s.creep.gameObject); s.creep = null; }
                continue;
            }
            if (s.creep.IsDead) continue;
            GameObject go = s.creep.gameObject;
            if (!go.activeSelf)
            {
                formed = false;
                if (Time.time >= s.delay) go.SetActive(true);
                continue;
            }
            Transform t = go.transform;
            if (chase != null)                                // погоня: по своей дорожке, у цели -- прямо на неё
            {
                formed = false;
                Vector3 goal = chase.position;
                float gap = Mathf.Abs(goal.x - t.position.x);
                float z = Mathf.Lerp(goal.z, s.lane, Mathf.Clamp01((gap - 2f) / 8f));
                Vector3 to = new Vector3(goal.x, deckY, z) - t.position;
                to.y = 0f;
                float far = to.magnitude;
                if (far > 0.05f)
                {
                    float speed = gap > catchUpGap ? catchUpSpeed : chaseSpeed;
                    float step = Mathf.Min(far, speed * s.pace * dt);
                    t.position = new Vector3(t.position.x + to.x / far * step, deckY, t.position.z + to.z / far * step);
                    t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(to / far), 720f * dt);
                }
                s.creep.SetMove(runSpeed, 0f);
                continue;
            }
            Vector3 d = s.slot - t.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > 0.15f)
            {
                formed = false;
                float step = Mathf.Min(dist, runSpeed * dt);
                t.position += d / dist * step;
                t.position = new Vector3(t.position.x, deckY, t.position.z);
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(d / dist), 540f * dt);
                s.creep.SetMove(runSpeed, 0f);
            }
            else
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(Vector3.right * facing), 360f * dt);
                s.creep.SetMove(0f, 0f);
            }
        }
        Formed = formed;
    }

    // Погоня за target (игроком)
    public void Chase(Transform target) => chase = target;

    // Встать строем: первая шеренга на front, лицом по facing; места -- по порядку, ближние к фронту -- вперёд
    public void Halt(float front)
    {
        chase = null;
        frontX = front;
        var alive = army.FindAll(s => s.creep != null && !s.creep.IsDead && !s.falling);
        alive.Sort((a, b) => (b.creep.transform.position.x * facing).CompareTo(a.creep.transform.position.x * facing));
        for (int k = 0; k < alive.Count; k++)
        {
            int row = k / perRow, col = k % perRow;
            float z = perRow > 1 ? Mathf.Lerp(-halfWidth, halfWidth, col / (float)(perRow - 1)) : 0f;
            z += (row % 2 == 0 ? 0f : 0.45f);
            alive[k].slot = new Vector3(frontX - facing * row * rowGap, deckY, Mathf.Clamp(z, -halfWidth, halfWidth));
            // отставшие далеко позади (игрок их не разглядит в дымке) -- сразу ближе к своему месту
            Transform t = alive[k].creep.transform;
            if (t.gameObject.activeSelf && (alive[k].slot.x - t.position.x) * facing > 12f)
                t.position = new Vector3(alive[k].slot.x - facing * 12f, deckY, t.position.z);
        }
    }

    // Ближайший живой скелет к точке (по земле), м; никого -- бесконечность
    public float Nearest(Vector3 point)
    {
        float best = float.MaxValue;
        foreach (Soldier s in army)
        {
            if (s.creep == null || s.creep.IsDead || s.falling || !s.creep.gameObject.activeSelf) continue;
            Vector3 d = s.creep.transform.position - point;
            d.y = 0f;
            best = Mathf.Min(best, d.magnitude);
        }
        return best;
    }

    // lead -- самый передний по X (иначе задний); byFacing -- «передний» считать по строю (facing), а не по +X
    private float Extreme(bool lead, bool byFacing)
    {
        float best = lead ? float.MinValue : float.MaxValue;
        bool any = false;
        float sign = byFacing ? facing : 1f;
        foreach (Soldier s in army)
        {
            if (s.creep == null || s.creep.IsDead || s.falling || !s.creep.gameObject.activeSelf) continue;
            float x = s.creep.transform.position.x * sign;
            best = lead ? Mathf.Max(best, x) : Mathf.Min(best, x);
            any = true;
        }
        return any ? best * sign : gate.x;
    }

    // Мост под ногами взорван (по X от x0 до x1): живые и мёртвые оттуда падают в пропасть. Ответ -- сколько.
    public int Fall(float x0, float x1)
    {
        int n = 0;
        foreach (Soldier s in army)
        {
            if (s.creep == null || s.falling || !s.creep.gameObject.activeSelf) continue;
            float x = s.creep.transform.position.x;
            if (x < x0 || x > x1) continue;
            s.falling = true;
            s.velocity = new Vector3(Random.Range(-2f, 2f), Random.Range(2f, 6f), Random.Range(-3f, 3f));
            s.spin = new Vector3(Random.Range(-260f, 260f), Random.Range(-90f, 90f), Random.Range(-260f, 260f));
            foreach (Collider c in s.creep.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (Rigidbody rb in s.creep.GetComponentsInChildren<Rigidbody>())      // кости убитых -- тоже вниз
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.WakeUp();
            }
            n++;
        }
        return n;
    }

    // Снаряд лёг в point: в радиусе все убиты, кости -- от взрыва. Ответ -- сколько убило.
    public int KillAround(Vector3 point, float radius)
    {
        int n = 0;
        foreach (Soldier s in army)
        {
            if (s.creep == null || s.creep.IsDead || !s.creep.gameObject.activeSelf || s.health == null) continue;
            Vector3 p = s.creep.transform.position;
            Vector3 d = p - point;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            Vector3 push = (d.sqrMagnitude > 0.01f ? d.normalized : Random.insideUnitSphere) * 14f + Vector3.up * 9f;
            s.health.TakeHit(99999f, p + Vector3.up, push);
            n++;
        }
        return n;
    }

    // Все разом (победа: по армии отработала вся батарея)
    public int KillAll()
    {
        int n = 0;
        foreach (Soldier s in army)
        {
            if (s.creep == null || s.creep.IsDead || s.health == null) continue;
            if (!s.creep.gameObject.activeSelf) { Destroy(s.creep.gameObject); continue; }
            s.health.TakeHit(99999f, s.creep.transform.position + Vector3.up, Random.insideUnitSphere * 10f + Vector3.up * 10f);
            n++;
        }
        return n;
    }
}
