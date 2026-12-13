using UnityEngine;

// Рычаг в секции коридоров замка (Lvl3): игрок рядом -- «[E] Опустить рычаг»; E -- ручка (handle) с лязгом идёт
// вниз, лампа (lamp) зеленеет, секция (CastleSection.Open) поднимает свои решётки. К рычагу от решётки ведёт провод.
public class CastleLever : MonoBehaviour
{
    public CastleSection section;
    public Transform handle;                     // крутится вокруг своей X
    public float upAngle = -55f, downAngle = 55f;
    public float pullTime = 0.35f;
    public float useDistance = 2.6f;
    public KeyCode useKey = KeyCode.E;
    public string prompt = "[E] Опустить рычаг";
    public Renderer lamp;
    public Material lampOn;
    public AudioClip pullSound;

    public bool Pulled { get; private set; }

    private float pulledAt = -10f;

    void Start()
    {
        if (handle != null && !Pulled) handle.localRotation = Quaternion.Euler(upAngle, 0f, 0f);
    }

    void Update()
    {
        if (Pulled)
        {
            if (handle != null)
            {
                float t = Mathf.Clamp01((Time.time - pulledAt) / Mathf.Max(0.01f, pullTime));
                handle.localRotation = Quaternion.Euler(Mathf.Lerp(upAngle, downAngle, t * t), 0f, 0f);
            }
            return;
        }
        PlayerHealth p = PlayerReach.Player;
        if (p == null || p.IsDead || DialogueBox.IsOpen || PlayerInputLock.Locked) return;
        Vector3 d = p.transform.root.position - transform.position;
        if (Mathf.Abs(d.y) > 2.5f) return;
        d.y = 0f;
        if (d.magnitude > useDistance) return;
        DialogueBox.Get().RequestPrompt(prompt);
        if (Input.GetKeyDown(KeyBindings.Map(useKey))) Pull();
    }

    public void Pull()
    {
        if (Pulled) return;
        Pulled = true;
        pulledAt = Time.time;
        if (lamp != null && lampOn != null) lamp.sharedMaterial = lampOn;
        if (pullSound != null) AudioSource.PlayClipAtPoint(pullSound, transform.position, 0.9f);
        if (section != null) section.Open();
    }

    // Уже опущен (перезапуск после смерти, флаг секции стоит)
    public void ShowPulled()
    {
        Pulled = true;
        pulledAt = -10f;
        if (lamp != null && lampOn != null) lamp.sharedMaterial = lampOn;
        if (handle != null) handle.localRotation = Quaternion.Euler(downAngle, 0f, 0f);
    }
}
