using System;
using UnityEngine;

// Красный телефон на том конце моста (Lvl3_Bridge) -- спрайт с присланного фото (phone_sprite.png), всегда повёрнут к
// камере. Ring() -- звонит: звонок по кругу, в звон телефон трясётся и подпрыгивает, рядом подсказка -- кнопка E.
// Снял (Answer) -- щелчок рычага, звон стих, Answered. HangUp -- можно позвонить снова (перезапуск мини-игры).
// Старый вариант (3D-модель с трубкой handset) тоже работает: тогда подпрыгивает трубка.
public class BridgePhone : MonoBehaviour
{
    public Transform sprite;                  // спрайт телефона (точка опоры -- снизу)
    public Transform handset;                 // трубка на рычаге (3D-вариант)
    public AudioClip ring, pickup;
    public float reach = 2.4f;
    public string prompt = "E";                // только кнопка (картинкой, KeyText)

    public bool Ringing { get; private set; }
    public bool Answered { get; private set; }
    public bool Shaking { get; private set; }  // прямо сейчас трясётся от звонка
    public event Action OnAnswered;

    private AudioSource source;
    private Vector3 handsetPos, spritePos;
    private Quaternion handsetRot;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 1f;
        source.minDistance = 3f;
        source.maxDistance = 120f;
        source.rolloffMode = AudioRolloffMode.Linear;      // слышно и с середины моста
        source.loop = true;
        source.clip = ring;
        if (handset != null)
        {
            handsetPos = handset.localPosition;
            handsetRot = handset.localRotation;
        }
        if (sprite != null) spritePos = sprite.localPosition;
    }

    public void Ring()
    {
        if (Ringing) return;
        Ringing = true;
        Answered = false;
        if (handset != null) handset.gameObject.SetActive(true);
        if (ring != null) source.Play();
    }

    // Положить трубку (снова можно позвонить -- проигрыш в мини-игре, перезапуск)
    public void HangUp()
    {
        Ringing = Answered = false;
        source.Stop();
        if (handset != null)
        {
            handset.gameObject.SetActive(true);
            handset.localPosition = handsetPos;
            handset.localRotation = handsetRot;
        }
    }

    public void Answer()
    {
        if (!Ringing) return;
        Ringing = false;
        Answered = true;
        source.Stop();
        if (pickup != null) source.PlayOneShot(pickup);
        if (handset != null) handset.gameObject.SetActive(false);     // трубка -- у уха
        OnAnswered?.Invoke();
    }

    void Update()
    {
        // звонок 2 с, пауза 2 с: в звон телефон трясётся
        Shaking = Ringing && (ring == null || (source.isPlaying && source.time < 2f));
        if (handset != null)
        {
            float jump = Shaking ? Mathf.Abs(Mathf.Sin(Time.time * 40f)) * 0.012f : 0f;
            handset.localPosition = handsetPos + Vector3.up * jump;
            handset.localRotation = handsetRot * Quaternion.Euler(0f, 0f, Shaking ? Mathf.Sin(Time.time * 47f) * 3f : 0f);
        }
        if (!Ringing) return;
        PlayerHealth p = PlayerReach.Player;
        if (p == null || p.IsDead || DialogueBox.IsOpen || PlayerInputLock.Locked) return;
        Vector3 d = p.transform.root.position - transform.position;
        d.y = 0f;
        if (d.magnitude > reach) return;
        DialogueBox.Get().RequestPrompt(prompt);
        if (Input.GetKeyDown(KeyBindings.Map(KeyCode.E))) Answer();
    }

    // Спрайт -- лицом к камере (только поворот вокруг вертикали); в звон -- трясётся и подпрыгивает
    void LateUpdate()
    {
        if (sprite == null) return;
        Camera cam = FurryEnemy.ViewCamera();
        Vector3 look = cam != null ? Vector3.ProjectOnPlane(sprite.position - cam.transform.position, Vector3.up) : Vector3.forward;
        Quaternion face = look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look) : sprite.rotation;
        float t = Time.time;
        float tilt = Shaking ? Mathf.Sin(t * 46f) * 7f : 0f;
        float hop = Shaking ? Mathf.Abs(Mathf.Sin(t * 23f)) * 0.06f : 0f;
        sprite.rotation = face * Quaternion.Euler(0f, 0f, tilt);
        sprite.localPosition = spritePos + Vector3.up * hop;
    }
}
