using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Принцесса Тето на крыше башни (Lvl3_Tower). Модель -- TetoPrincess.fbx (tools/blender/lvl3_princess.py), анимации Legacy:
// Idle, Scared, Cheer. С ней говорят через DialogueNpc (тот же объект; поворачивает её к игроку, покачивает «Body»,
// пока говорит; во время разговора игра стоит -- анимация тоже).
//  - пока Вендиго не повержен (нет флага TowerRoof.BossDownFlag), её нет: она -- Тето-груша в руке Вендиго;
//  - финал (WendigoFight.Boom): Вендиго взорвался, груша прыгает в центр арены и превращается в Тето (Appear) --
//    вспышка, Тето вырастает и радуется (Cheer), потом стоит (Idle);
//  - с ней можно поговорить: «Ты меня спас!» -- реплика ставит SavedFlag (задание «Спаси принцессу» выполнено), окно
//    закрылось -- финал (событие Ending и EndingScreen: две картинки, лимон «Спасибо за игру», главное меню),
//    говорить больше нельзя;
//  - камера в разговоре смотрит на её лицо (DialogueNpc.lookAt -- кость головы).
public class TetoPrincess : MonoBehaviour
{
    public const string SavedFlag = "lvl3_princess_saved";

    public Transform model;                      // модель (с компонентом Animation)
    public float cheerTime = 4f;
    public AudioClip appearSound;

    public bool Free { get; private set; }
    public bool EndingStarted { get; private set; }
    public static event System.Action<TetoPrincess> Ending;      // начался финал
    public float endingDelay = 1.2f;                             // пауза после разговора до затемнения
    public string Clip { get; private set; } = "";

    private Animation anim;
    private readonly Dictionary<string, string> clips = new Dictionary<string, string>();
    private float cheer;

    void Awake()
    {
        anim = model != null ? model.GetComponentInChildren<Animation>() : GetComponentInChildren<Animation>();
        if (anim == null) return;
        foreach (AnimationState s in anim)                     // «TetoRig|Idle» -> «Idle»
        {
            clips[s.name.Substring(s.name.LastIndexOf('|') + 1)] = s.name;
            s.wrapMode = WrapMode.Loop;
        }
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
    }

    void Start()
    {
        if (GameFlags.Has(TowerRoof.BossDownFlag)) Appear(false);
        else if (model != null) model.gameObject.SetActive(false);
    }

    public void Play(string name, float fade = 0.3f)
    {
        if (anim == null || !clips.TryGetValue(name, out string full) || Clip == name) return;
        Clip = name;
        if (fade <= 0f) anim.Play(full);
        else anim.CrossFade(full, fade);
    }

    // Появиться (show -- с вспышкой: груша превратилась в Тето; нет -- просто стоит, бой уже выигран раньше)
    public void Appear(bool show)
    {
        if (Free) return;
        Free = true;
        if (model != null) model.gameObject.SetActive(true);
        if (!show)
        {
            Play("Idle", 0f);
            return;
        }
        cheer = cheerTime;
        Play("Cheer", 0f);
        if (appearSound != null) AudioSource.PlayClipAtPoint(appearSound, transform.position, 1f);
        StartCoroutine(Grow());
    }

    // После «Ты меня спас!» -- финал: событие Ending, Тето радуется, через endingDelay -- EndingScreen
    private void StartEnding()
    {
        EndingStarted = true;
        var npc = GetComponent<DialogueNpc>();
        if (npc != null) npc.silent = true;
        Play("Cheer");
        Ending?.Invoke(this);
        StartCoroutine(EndingLater());
    }

    private IEnumerator EndingLater()
    {
        PlayerInputLock.Locked = true;
        for (float t = 0f; t < endingDelay; t += Time.unscaledDeltaTime) yield return null;
        EndingScreen.Play();
    }

    private IEnumerator Grow()
    {
        Vector3 full = model.localScale;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float k = t / 0.5f;
            float pop = 1f + Mathf.Sin(k * Mathf.PI) * 0.15f;           // чуть больше и обратно
            model.localScale = full * Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, k)) * pop;
            yield return null;
        }
        model.localScale = full;
    }

    void Update()
    {
        if (Free && !EndingStarted && GameFlags.Has(SavedFlag) && !DialogueBox.IsOpen) StartEnding();
        if (!Free || cheer <= 0f) return;
        cheer -= Time.deltaTime;
        if (cheer <= 0f) Play("Idle", 0.5f);
    }
}
