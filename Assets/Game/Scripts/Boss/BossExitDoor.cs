using UnityEngine;

// Дверь из арены после победы над Свинтусом. До победы её нет (рама со створкой спрятана под полом);
// бой закончился (PigBossFight.Finish -> Rise) -- пол трескается, обломки разлетаются, дверь с гулом выезжает
// из пола. Игрок рядом -- «[E] Открыть дверь»: створка распахивается, за ней -- жёлтая неоновая панель
// (SceneEntrance, сцена Lvl2): шагнул в неё -- назад на второй уровень, к входу в колонку (returnToEntrance).
// Если Свинтус уже повержен (вернулся в арену, загрузка) -- дверь сразу стоит.
public class BossExitDoor : MonoBehaviour
{
    public Transform rise;                 // всё, что выезжает: рама, створка, панель
    public Transform hinge;
    public Collider blocker;               // закрывает проём, пока створка закрыта
    public SceneEntrance entrance;         // неоновая панель за створкой
    public string requiredFlag = "lvl2_boss_defeated";
    public float depth = 3.8f, riseTime = 3.2f;
    public float openAngle = 105f, openTime = 1f, useDistance = 3.5f;
    public KeyCode useKey = KeyCode.E;
    public string prompt = "[E] Открыть дверь";
    public Color floorColor = new Color(0.86f, 0.8f, 0.7f);

    public bool Up { get; private set; }
    public bool Rising => riseT >= 0f;
    public bool IsOpen { get; private set; }

    private Vector3 upPos;
    private Quaternion closedRot;
    private float riseT = -1f, openedAt, crack;
    private AudioSource rumble;

    void Awake()
    {
        upPos = rise.localPosition;
        if (hinge != null) closedRot = hinge.localRotation;
        if (entrance != null)
        {
            entrance.enabled = false;                          // до открытия створки не пускает
            if (entrance.glow != null) entrance.glow.enabled = false;
        }
        if (GameFlags.Has(requiredFlag)) { Up = true; return; }
        rise.localPosition = upPos - Vector3.up * depth;
        rise.gameObject.SetActive(false);
    }

    // Выехать из пола (зовёт бой после победы)
    public void Rise()
    {
        if (Up || Rising) return;
        rise.gameObject.SetActive(true);
        riseT = 0f;
        Vector3 c = transform.position;
        Debris.ClearAround(c, 2.6f);
        rumble = gameObject.AddComponent<AudioSource>();
        rumble.clip = Rumble();
        rumble.spatialBlend = 0.6f;
        rumble.volume = 0.9f;
        rumble.Play();
        Crack(16);
    }

    void Update()
    {
        if (Rising)
        {
            riseT += Time.deltaTime;
            float k = Mathf.Clamp01(riseT / riseTime);
            float e = k * k * (3f - 2f * k);
            Vector3 shake = k < 1f ? new Vector3(Mathf.Sin(riseT * 53f), 0f, Mathf.Sin(riseT * 41f)) * 0.025f * (1f - k) : Vector3.zero;
            rise.localPosition = upPos - Vector3.up * depth * (1f - e) + shake;
            crack += Time.deltaTime;
            if (k < 0.85f && crack > 0.35f) { crack = 0f; Crack(3); }
            if (k >= 1f) { riseT = -1f; Up = true; rise.localPosition = upPos; }
            return;
        }
        if (IsOpen)
        {
            float t = Mathf.Clamp01((Time.time - openedAt) / Mathf.Max(0.01f, openTime));
            if (hinge != null) hinge.localRotation = closedRot * Quaternion.Euler(0f, openAngle * t * t * (3f - 2f * t), 0f);
            return;
        }
        if (!Up || PlayerInputLock.Locked) return;
        if (!PlayerReach.CanReach(transform.position + Vector3.up * 1.5f, useDistance)) return;
        DialogueBox.Get().RequestPrompt(prompt);
        if (Input.GetKeyDown(KeyBindings.Map(useKey))) Open();
    }

    public void Open()
    {
        if (!Up || IsOpen) return;
        IsOpen = true;
        openedAt = Time.time;
        if (blocker != null) blocker.enabled = false;
        if (entrance != null) entrance.enabled = true;
    }

    // Куски пола разлетаются из-под выезжающей двери
    private void Crack(int n)
    {
        Vector3 c = transform.position;
        for (int i = 0; i < n; i++)
        {
            Vector2 r = Random.insideUnitCircle * 1.3f;
            Vector3 p = c + transform.right * r.x + transform.forward * r.y * 0.4f + Vector3.up * 0.1f;
            Vector3 v = (p - c).normalized * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(2.5f, 5f);
            Debris.Spawn(p, Vector3.one * Random.Range(0.08f, 0.22f), floorColor * Random.Range(0.8f, 1.05f), v, Breakable.DebrisMaterial(), false);
        }
    }

    // Низкий гул с хрустом камня
    static AudioClip Rumble()
    {
        const int rate = 22050;
        int n = (int)(rate * 3.4f);
        var data = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((3.4f - t) * 1.5f);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            lp += (noise - lp) * 0.04f;                                    // глухой шум
            float crackle = rng.NextDouble() < 0.0015 ? noise : 0f;
            data[i] = Mathf.Clamp((lp * 2.2f + Mathf.Sin(t * 2f * Mathf.PI * 42f) * 0.25f) * env + crackle * 0.6f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("door_rumble", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
