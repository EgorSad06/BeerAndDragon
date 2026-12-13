using System.Collections.Generic;
using UnityEngine;

// Друг Арлекино на занятии йогой (Lvl2, класс Йог-мастера Лимона): картинка-спрайт, как у DialogueNpc, но без разговора.
//  - картинка (дочерний квадрат sprite) всегда повёрнута к камере (только вокруг вертикали);
//  - держит позу pose: дышит (Breathe), наклоняется вбок (SideBend), стоит на голове (Headstand), парит в лотосе
//    (Levitate), скручивается (Twist), тянется вверх (Reach); дыхание у всего класса общее, в такт; время -- реальное
//    (пока игрок говорит с Лимоном, игра стоит, а йога идёт);
//  - игрок рядом и смотрит на него -- подсказка «[E] Поговорить»; E -- вместо разговора надпись busyText (ScreenCaption).
//    Из нескольких друзей рядом откликается один -- ближайший.
// Класс ставит Level2Tool (группа Yoga): Tools > BeerAndDragon > Level 2 Station или задача lvl2yoga.
public class YogaFriend : MonoBehaviour
{
    public const string BusyText = "Невозможно отвлечь от глубокой йоги";
    public const float BreathPeriod = 6f;          // вдох-выдох, с

    public enum Pose { Breathe, SideBend, Headstand, Levitate, Twist, Reach }

    public Transform sprite;
    public Pose pose;
    [Tooltip("Сдвиг в цикле позы, с: чтобы соседи не качались одинаково")]
    public float phase;
    public KeyCode talkKey = KeyCode.E;
    public float talkDistance = 2.6f;
    public string promptText = "[E] Поговорить";
    public string busyText = BusyText;
    public float captionSeconds = 2.2f;
    public Color captionColor = new Color(1f, 0.93f, 0.55f);

    // Сколько раз этот друг отказался говорить (для проверок)
    public int Refusals { get; private set; }

    static readonly List<YogaFriend> all = new List<YogaFriend>();
    static int pickedFrame = -1;
    static YogaFriend picked;

    private Vector3 spriteBase;
    private float baseHeight;
    private Vector3 baseScale;
    private bool ready;

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Awake() => Init();

    void Init()
    {
        if (ready || sprite == null) return;
        spriteBase = sprite.localPosition;
        baseScale = sprite.localScale;
        baseHeight = baseScale.y;
        ready = true;
    }

    void Update()
    {
        if (DialogueBox.IsOpen || !CanTalkNow() || Current() != this) return;
        DialogueBox.Get().RequestPrompt(promptText);
        if (Input.GetKeyDown(KeyBindings.Map(talkKey))) Talk();
    }

    // «Заговорить»: друг в глубокой йоге -- только надпись
    public void Talk()
    {
        Refusals++;
        ScreenCaption.Show(busyText, captionSeconds, captionColor);
    }

    // Игрок рядом, жив, не в меню и смотрит примерно на друга
    public bool CanTalkNow() => PlayerReach.CanReach(transform.position, talkDistance);

    // Тот, кто откликается в этом кадре (ближайший из достижимых), или null
    static YogaFriend Current()
    {
        if (pickedFrame != Time.frameCount)
        {
            pickedFrame = Time.frameCount;
            PlayerHealth p = PlayerReach.Player;
            picked = p == null ? null : Nearest(all, p.transform.position, f => f.CanTalkNow());
        }
        return picked;
    }

    // Ближайший к from (по земле) из тех, для кого reachable -- true
    public static YogaFriend Nearest(IList<YogaFriend> friends, Vector3 from, System.Func<YogaFriend, bool> reachable)
    {
        YogaFriend best = null;
        float bestD = float.MaxValue;
        foreach (YogaFriend f in friends)
        {
            if (f == null || !reachable(f)) continue;
            Vector3 d = f.transform.position - from;
            d.y = 0f;
            if (d.sqrMagnitude < bestD)
            {
                bestD = d.sqrMagnitude;
                best = f;
            }
        }
        return best;
    }

    // Поза в момент t (с): наклон angle (градусы, вокруг низа картинки), вверх ногами ли (flip), масштаб к исходному
    // и подъём над землёй lift (м). Дыхание -- общее для всех (без phase), движение позы -- со сдвигом phase.
    public static void Evaluate(Pose pose, float t, float phase, out float angle, out bool flip, out Vector2 scale, out float lift)
    {
        float breath = Mathf.Sin(t * 2f * Mathf.PI / BreathPeriod);
        float u = t + phase;
        angle = 0f;
        flip = false;
        lift = 0f;
        scale = new Vector2(1f - 0.02f * breath, 1f + 0.035f * breath);
        switch (pose)
        {
            case Pose.SideBend:
                angle = 16f * Mathf.Sin(u * 2f * Mathf.PI / 9f);
                break;
            case Pose.Headstand:
                flip = true;
                angle = 2.5f * Mathf.Sin(u * 2f * Mathf.PI / 3.3f);        // чуть шатается
                scale = new Vector2(1f, 1f + 0.015f * breath);
                break;
            case Pose.Levitate:
                lift = 0.35f + 0.12f * Mathf.Sin(u * 2f * Mathf.PI / 5f);
                break;
            case Pose.Twist:
                scale.x *= Mathf.Lerp(0.6f, 1f, 0.5f + 0.5f * Mathf.Cos(u * 2f * Mathf.PI / 10f));
                break;
            case Pose.Reach:
                float r = 0.5f - 0.5f * Mathf.Cos(u * 2f * Mathf.PI / 7f);
                scale = new Vector2(1f - 0.06f * r, 1f + 0.12f * r + 0.02f * breath);
                break;
        }
    }

    void LateUpdate()
    {
        if (sprite == null) return;
        Init();
        Camera cam = FurryEnemy.ViewCamera();
        if (cam != null)
        {
            Vector3 d = sprite.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }
        Evaluate(pose, Time.unscaledTime, phase, out float angle, out bool flip, out Vector2 k, out float lift);
        // наклон -- вокруг низа картинки (для стойки на голове низ -- это голова); вверх ногами -- поворот вокруг середины
        Vector3 pivot = spriteBase - new Vector3(0f, baseHeight * 0.5f, 0f) + Vector3.up * lift;
        Quaternion tilt = Quaternion.Euler(0f, 0f, angle);
        sprite.localRotation = tilt * Quaternion.Euler(0f, 0f, flip ? 180f : 0f);
        sprite.localPosition = pivot + tilt * new Vector3(0f, baseHeight * k.y * 0.5f, 0f);
        sprite.localScale = new Vector3(baseScale.x * k.x, baseHeight * k.y, baseScale.z);
    }
}
