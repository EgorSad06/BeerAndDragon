using UnityEngine;

// Солдат артиллерийского расчёта на Lvl3 (ставит Level3Tool) -- плоский спрайт, как остальные НПС: картинка (бюст
// в каске «Born to LARP») всегда повёрнута к камере (только вокруг вертикали) и стоит на земле (высота -- по Terrain,
// так что никто не висит в воздухе).
// Занятия (job):
//  - Carry  -- таскает снаряды: от склада (from) к пушке (to) со снарядом в руках (спрайт shell), обратно --
//              налегке; идёт вприпрыжку (снаряд -- с той стороны, куда идёт); на месте ненадолго приседает;
//  - Repair -- чинит пушку (lookAt): стучит молотком (спрайт hammer -- замах медленно, удар резко);
//  - Idle   -- стоит у костра и покачивается (idleStyle 2 -- сидит на бревне: чуть выше, качается меньше).
// У сержанта вместо этого DialogueNpc (с ним можно поговорить).
public class ArtillerySoldier : MonoBehaviour
{
    public enum Job { Idle, Carry, Repair }

    public Job job;
    public int idleStyle;                 // Idle: 0 -- стоит, 2 -- сидит
    public Vector3 from, to;              // Carry: склад и пушка (мир)
    public Transform lookAt;              // Repair: что чинит
    public float speed = 1.5f;
    public float pause = 1.2f;
    public float seatHeight = 0.35f;      // Idle 2: на сколько выше земли

    [Header("Спрайты (строит Level3Tool)")]
    public Transform sprite;              // картинка солдата (квадрат), низ -- на земле
    public Transform shell, hammer;       // картинки в руках (дети корня, чуть ближе к камере); x -- для взгляда вправо

    public bool Carrying => carrying;
    public int Trips => trips;

    private bool carrying = true, toGun = true;
    private float wait, walk, t0, facing = 1f;
    private int trips;
    private Vector3 spriteBase, hammerBase, shellBase;
    private float spriteHeight;

    void Start()
    {
        t0 = Random.value * 10f;
        if (sprite != null)
        {
            spriteBase = sprite.localPosition;
            spriteHeight = sprite.localScale.y;
        }
        if (hammer != null) hammerBase = hammer.localPosition;
        if (shell != null) shellBase = shell.localPosition;
        if (job == Job.Carry) transform.position = from;
        Ground();
        if (shell != null) shell.gameObject.SetActive(job == Job.Carry && carrying);
        if (hammer != null) hammer.gameObject.SetActive(job == Job.Repair);
    }

    void Update()
    {
        float t = Time.time + t0;
        switch (job)
        {
            case Job.Carry: UpdateCarry(); break;
            case Job.Repair: UpdateRepair(t); break;
            default: UpdateIdle(t); break;
        }
    }

    void LateUpdate()
    {
        Camera cam = FurryEnemy.ViewCamera();
        if (cam == null) return;
        Vector3 d = transform.position - cam.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        // саму картинку не зеркалим (надпись на каске читалась бы задом наперёд) -- только предмет в руках
        Mirror(shell, shellBase);
        Mirror(hammer, hammerBase);
    }

    // Предмет в руках -- с той стороны, куда смотрит солдат
    private void Mirror(Transform item, Vector3 home)
    {
        if (item == null) return;
        Vector3 p = item.localPosition;
        p.x = home.x * facing;
        item.localPosition = p;
        Vector3 s = item.localScale;
        item.localScale = new Vector3(Mathf.Abs(s.x) * facing, s.y, s.z);
    }

    // Высота земли под ногами (Terrain)
    private void Ground()
    {
        Terrain t = Terrain.activeTerrain;
        if (t == null) return;
        Vector3 p = transform.position;
        p.y = t.SampleHeight(p) + t.transform.position.y;
        transform.position = p;
    }

    // В какую сторону экрана идёт / смотрит (предмет в руках -- с этой стороны)
    private void FaceScreen(Vector3 worldDir)
    {
        Camera cam = FurryEnemy.ViewCamera();
        if (cam == null) return;
        float side = Vector3.Dot(worldDir, cam.transform.right);
        if (Mathf.Abs(side) > 0.05f) facing = side > 0f ? 1f : -1f;
    }

    // lift -- подскок (м), tilt -- наклон (град), squash -- присед (доля высоты); низ картинки остаётся на земле
    private void SetSprite(float lift, float tilt, float squash = 1f)
    {
        if (sprite == null) return;
        sprite.localPosition = spriteBase + Vector3.up * (lift - spriteHeight * (1f - squash) * 0.5f);
        sprite.localRotation = Quaternion.Euler(0f, 0f, tilt);
        Vector3 s = sprite.localScale;
        sprite.localScale = new Vector3(s.x, spriteHeight * squash, s.z);
    }

    // ---------------- занятия ----------------

    private void UpdateCarry()
    {
        Vector3 target = toGun ? to : from;
        Vector3 pos = transform.position;
        Vector3 d = target - pos;
        d.y = 0f;
        if (wait > 0f)
        {
            wait -= Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(1f - wait / pause) * Mathf.PI);
            SetSprite(0f, 0f, 1f - 0.12f * k);                    // присел: положить / взять
            if (wait <= 0f)
            {
                toGun = !toGun;
                if (!toGun) { carrying = false; trips++; }       // снаряд у пушки
                else carrying = true;                             // взял новый на складе
                if (shell != null) shell.gameObject.SetActive(carrying);
            }
            return;
        }
        if (d.magnitude < 0.15f)
        {
            wait = pause;
            return;
        }
        float step = Mathf.Min(d.magnitude, speed * (carrying ? 0.8f : 1f) * Time.deltaTime);
        transform.position = pos + d.normalized * step;
        Ground();
        FaceScreen(d);
        walk += step * 3.4f;
        SetSprite(Mathf.Abs(Mathf.Sin(walk)) * 0.12f, Mathf.Sin(walk) * 5f);
        if (shell != null) shell.localPosition = shellBase + Vector3.up * Mathf.Abs(Mathf.Cos(walk)) * 0.03f;
    }

    private void UpdateRepair(float t)
    {
        if (lookAt != null) FaceScreen(lookAt.position - transform.position);
        // замах медленно, удар быстро: фаза 0..1 за 0.9 с
        float p = Mathf.Repeat(t / 0.9f, 1f);
        float up = p < 0.75f ? Mathf.SmoothStep(0f, 1f, p / 0.75f) : 1f - (p - 0.75f) / 0.25f;
        SetSprite(0f, 4f * up, p >= 0.75f ? 0.95f : 1f);
        if (hammer != null)
        {
            hammer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-70f, 40f, up) * facing);
            hammer.localPosition = hammerBase + Vector3.up * up * 0.08f;
        }
    }

    private void UpdateIdle(float t)
    {
        float sway = Mathf.Sin(t * 0.9f);
        float breathe = 1f + Mathf.Sin(t * 1.7f) * 0.012f;
        SetSprite(idleStyle == 2 ? seatHeight : 0f, sway * (idleStyle == 2 ? 1.5f : 3f), breathe);
    }
}
