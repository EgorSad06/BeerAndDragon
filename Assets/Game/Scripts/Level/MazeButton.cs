using UnityEngine;

// Кнопка на стене: игрок рядом и смотрит на неё -- «[E] Нажать кнопку»; нажал -- колпачок вдавливается,
// загорается зелёным, щелчок и надпись; дальше она больше не нажимается. Дверь (ButtonDoor) открывается только после.
public class MazeButton : MonoBehaviour
{
    public Transform cap;                  // что вдавливается (кнопка смотрит в коридор по +Z, колпачок уходит по -Z)
    public Renderer lamp;                  // загорается зелёным
    public Light glow;
    public float useDistance = 3f;
    public KeyCode useKey = KeyCode.E;
    public string prompt = "[E] Нажать кнопку";
    [TextArea] public string pressedText = "Щёлк! Где-то в лабиринте открылся замок.";
    public AudioClip clickSound;

    public bool Pressed { get; private set; }

    private Vector3 capRest;
    private float pressedAt = -10f;

    void Awake()
    {
        if (cap != null) capRest = cap.localPosition;
    }

    void Update()
    {
        if (Pressed)
        {
            if (cap != null)
            {
                float k = Mathf.Clamp01((Time.time - pressedAt) / 0.15f);
                cap.localPosition = capRest - Vector3.forward * (0.08f * k);   // кнопка смотрит в коридор (+Z), вдавливается в стену
            }
            return;
        }
        if (PlayerInputLock.Locked) return;
        if (!PlayerReach.CanReach(transform.position, useDistance)) return;
        DialogueBox.Get().RequestPrompt(prompt);
        if (Input.GetKeyDown(KeyBindings.Map(useKey))) Press();
    }

    public void Press()
    {
        if (Pressed) return;
        Pressed = true;
        pressedAt = Time.time;
        Color green = new Color(0.2f, 1f, 0.35f);
        if (lamp != null)
        {
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", green);
            mpb.SetColor("_EmissionColor", green * 3f);
            lamp.SetPropertyBlock(mpb);
        }
        if (glow != null) glow.color = green;
        AudioClip click = clickSound != null ? clickSound : Click();
        AudioSource.PlayClipAtPoint(click, transform.position, 0.9f);
        if (!string.IsNullOrEmpty(pressedText)) ScreenCaption.Show(pressedText, 4f, new Color(0.6f, 1f, 0.6f));
    }

    static AudioClip click;

    // Щелчок кнопки (синтез): короткий шум с быстрым спадом
    public static AudioClip Click()
    {
        if (click != null) return click;
        const int rate = 22050;
        int len = rate / 10;
        var d = new float[len];
        var rng = new System.Random(3);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            d[i] = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.8f + Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 60f) * 0.3f;
        }
        click = AudioClip.Create("ButtonClick", len, 1, rate, false);
        click.SetData(d, 0);
        return click;
    }
}
