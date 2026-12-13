using UnityEngine;

// НПС-картинка, с которым можно поговорить.
//  - картинка (дочерний квадрат sprite) всегда повёрнута к камере (только вокруг вертикали), чуть «дышит»;
//  - игрок ближе talkDistance и смотрит в его сторону -- подсказка «[E] Поговорить», E -- разговор (DialogueBox);
//  - пока НПС говорит, картинка покачивается из стороны в сторону и чуть подпрыгивает (время -- реальное:
//    игра во время разговора стоит);
//  - рядом живые враги (ближе enemyRadius) -- вместо разговора НПС орёт screamText и окно само закрывается.
//  - silent -- с НПС больше нельзя заговорить (нет подсказки, E не работает), картинка по-прежнему к камере;
//  - requiredFlag -- заговорить можно, только когда выполнено условие сюжета (GameFlags.Check: «a,!b»); пока нет --
//    вместо «[E] Поговорить» подсказка lockedPrompt (пустая -- никакой), E не работает;
//  - компоненты IDialogueTalkHook на НПС могут перехватить разговор (HarlequinMood: обиделся -- пинает).
// Префаб и место на уровне «Лес» -- Tools > BeerAndDragon > Build Dialogue NPC.
public interface IDialogueTalkHook
{
    // true -- разговор перехвачен, окно не открывать
    bool OnTalk(DialogueNpc npc);
}

public class DialogueNpc : MonoBehaviour
{
    public Dialogue dialogue;
    public Transform sprite;
    public Transform lookAt;              // куда смотрит камера в разговоре (лицо); пусто -- верх картинки sprite
    public KeyCode talkKey = KeyCode.E;
    public float talkDistance = 3.5f;
    public string promptText = "[E] Поговорить";

    [Header("Враги рядом -- не до разговоров")]
    public float enemyRadius = 18f;
    public string screamText = "ААААААААА!!!";
    [Tooltip("Звук крика; пусто -- заглушка (высокое бормотание по буквам)")]
    public AudioClip scream;

    [Header("Голос-заглушка и покачивание")]
    [Tooltip("Высота «бормотания», пока у реплик нет файлов с голосом")]
    public float voicePitch = 1.25f;
    public float swayAngle = 5f;          // градусов в каждую сторону
    public float swaySpeed = 7f;
    public float bobHeight = 0.04f;

    [Tooltip("С НПС больше нельзя заговорить")]
    public bool silent;
    [Tooltip("Условие сюжета (флаги через запятую, «!флаг» -- не должно быть), без которого с НПС не заговорить")]
    public string requiredFlag = "";
    [Tooltip("Подсказка, пока условие не выполнено (пусто -- без подсказки)")]
    public string lockedPrompt = "";

    public bool Locked => !string.IsNullOrEmpty(requiredFlag) && !GameFlags.Check(requiredFlag);

    public bool Talking { get; private set; }

    private Vector3 spriteBase;
    private float baseHeight;
    private float talkBlend, closedAt = -10f;

    void Awake()
    {
        if (sprite == null) return;
        spriteBase = sprite.localPosition;
        baseHeight = sprite.localScale.y;
    }

    public void SetTalking(bool on) => Talking = on;

    public void OnDialogueClosed()
    {
        Talking = false;
        closedAt = Time.unscaledTime;    // та же E, что закрыла разговор, не начнёт его снова
    }

    void Update()
    {
        // в меню, рюкзаке, мини-игре, переходе между сценами -- не заговорить (и подсказку не показывать)
        if (silent || DialogueBox.IsOpen || PlayerInputLock.Locked || dialogue == null || !CanTalkNow()) return;
        DialogueBox box = DialogueBox.Get();
        if (Locked)
        {
            if (!string.IsNullOrEmpty(lockedPrompt)) box.RequestPrompt(lockedPrompt);
            return;
        }
        box.RequestPrompt(Shown(promptText));
        if (Input.GetKeyDown(KeyBindings.Map(talkKey)) && Time.unscaledTime - closedAt > 0.3f) Talk();
    }

    // Над НПС -- только кнопка: «[E] Поговорить ...» показывается как одна картинка E (KeyText); другие подсказки -- как есть
    public static string Shown(string prompt)
    {
        if (string.IsNullOrEmpty(prompt)) return prompt;
        string p = prompt.TrimStart();
        if (!p.StartsWith("[")) return prompt;
        int close = p.IndexOf(']');
        if (close < 0) return prompt;
        string rest = p.Substring(close + 1).TrimStart(' ', '-', '—', '–');
        return rest.StartsWith("Поговорить") ? p.Substring(0, close + 1) : prompt;
    }

    // Заговорить: враги рядом -- крик вместо разговора
    public void Talk()
    {
        DialogueBox box = DialogueBox.Get();
        foreach (IDialogueTalkHook hook in GetComponents<IDialogueTalkHook>())
            if (hook.OnTalk(this)) return;
        if (EnemiesNear()) box.OpenScream(this, screamText, scream);
        else box.Open(dialogue, this);
    }

    // Живые фурри и скелеты ближе enemyRadius
    public bool EnemiesNear()
    {
        float r2 = enemyRadius * enemyRadius;
        foreach (FurryEnemy f in FindObjectsByType<FurryEnemy>(FindObjectsSortMode.None))
            if (!f.IsDead && (f.transform.position - transform.position).sqrMagnitude <= r2) return true;
        foreach (SkeletonAI s in FindObjectsByType<SkeletonAI>(FindObjectsSortMode.None))
        {
            Damageable h = s.GetComponent<Damageable>();
            if ((h == null || !h.IsDead) && (s.transform.position - transform.position).sqrMagnitude <= r2) return true;
        }
        foreach (SkeletonCreep c in FindObjectsByType<SkeletonCreep>(FindObjectsSortMode.None))
            if (!c.IsDead && (c.transform.position - transform.position).sqrMagnitude <= r2) return true;
        return false;
    }

    // Игрок рядом, жив, не в меню и смотрит примерно на НПС
    public bool CanTalkNow() => PlayerReach.CanReach(transform.position, talkDistance);

    void LateUpdate()
    {
        if (sprite == null) return;
        Camera cam = FurryEnemy.ViewCamera();
        if (cam != null)
        {
            Vector3 d = sprite.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }
        float t = Time.unscaledTime;
        talkBlend = Mathf.MoveTowards(talkBlend, Talking ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        float sway = Mathf.Sin(t * swaySpeed) * swayAngle * talkBlend;
        float bob = Mathf.Abs(Mathf.Sin(t * swaySpeed)) * bobHeight * talkBlend;
        float breathe = 1f + Mathf.Sin(t * 1.7f) * 0.008f;
        // качаемся вокруг низа картинки, а не её середины
        Vector3 pivot = spriteBase - new Vector3(0f, baseHeight * 0.5f, 0f);
        Quaternion r = Quaternion.Euler(0f, 0f, sway);
        sprite.localRotation = r;
        sprite.localPosition = pivot + r * (spriteBase - pivot) + Vector3.up * bob;
        Vector3 s = sprite.localScale;
        sprite.localScale = new Vector3(s.x, baseHeight * breathe, s.z);
    }
}
