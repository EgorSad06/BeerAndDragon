using UnityEngine;

// Дверь, которую открывает кнопка (MazeButton). Игрок рядом -- «[E] Открыть дверь»; E:
//  - кнопка нажата -- створка (hinge) распахивается, блокирующий коллайдер выключается -- проход в следующую комнату;
//  - не нажата -- звук lockedSound («звонок царю») и подсказка, что сначала надо найти и нажать кнопку;
//    игрок умер, пока «звонок» играет, -- звук обрывается (на экране смерти музыке не место).
public class ButtonDoor : MonoBehaviour
{
    public MazeButton button;
    public Transform hinge;
    public Collider blocker;               // закрывает проём, пока дверь заперта
    public float openAngle = -100f;
    public float openTime = 0.9f;
    public float useDistance = 3.5f;
    public KeyCode useKey = KeyCode.E;
    public bool oneSided;                  // открывается только со стороны +Z двери (сзади -- ни подсказки, ни звонка)
    public string prompt = "[E] Открыть дверь";
    [TextArea] public string lockedHint = "Заперто. Где-то в лабиринте есть кнопка -- сначала нажми её.";
    public AudioClip lockedSound;
    public AudioClip openSound;
    [Tooltip("Табло у двери: красное, пока кнопка не нажата, потом зелёное")]
    public Renderer statusLamp;
    public Light statusLight;

    public bool IsOpen { get; private set; }
    public int LockedTries { get; private set; }

    private Quaternion closedRot;
    private float openedAt, lastLocked = -10f;
    private AudioSource voice;

    void Awake()
    {
        if (hinge != null) closedRot = hinge.localRotation;
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;           // «звонок» -- прямо в уши, как подсказка
    }

    private bool shownUnlocked;

    void Start() => ShowStatus(false);

    public bool Ringing => voice != null && voice.isPlaying;

    private static bool PlayerDead()
    {
        PlayerHealth p = PlayerReach.Player;
        return p != null && p.IsDead;
    }

    void Update()
    {
        bool unlocked = button != null && button.Pressed;
        if (unlocked != shownUnlocked) ShowStatus(unlocked);
        if (voice != null && voice.isPlaying && PlayerDead()) voice.Stop();
        if (IsOpen)
        {
            float t = Mathf.Clamp01((Time.time - openedAt) / Mathf.Max(0.01f, openTime));
            if (hinge != null) hinge.localRotation = closedRot * Quaternion.Euler(0f, openAngle * t * t * (3f - 2f * t), 0f);
            return;
        }
        if (PlayerInputLock.Locked) return;
        if (!PlayerReach.CanReach(transform.position + Vector3.up * 1.5f, useDistance)) return;
        if (oneSided && PlayerReach.Player != null &&
            Vector3.Dot(PlayerReach.Player.transform.position - transform.position, transform.forward) < 0f) return;
        DialogueBox.Get().RequestPrompt(prompt);
        if (Input.GetKeyDown(KeyBindings.Map(useKey))) Use();
    }

    private void ShowStatus(bool unlocked)
    {
        shownUnlocked = unlocked;
        Color c = unlocked ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.12f, 0.08f);
        if (statusLamp != null)
        {
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_EmissionColor", c * 3f);
            statusLamp.SetPropertyBlock(mpb);
        }
        if (statusLight != null) statusLight.color = c;
    }

    public void Use()
    {
        if (IsOpen) return;
        if (button == null || !button.Pressed)
        {
            LockedTries++;
            if (Time.unscaledTime - lastLocked < 1f) return;
            lastLocked = Time.unscaledTime;
            if (lockedSound != null && !voice.isPlaying) voice.PlayOneShot(lockedSound);
            ScreenCaption.Show(lockedHint, 4f, new Color(1f, 0.85f, 0.4f));
            return;
        }
        IsOpen = true;
        openedAt = Time.time;
        if (blocker != null) blocker.enabled = false;
        if (openSound != null) AudioSource.PlayClipAtPoint(openSound, transform.position);
    }
}
