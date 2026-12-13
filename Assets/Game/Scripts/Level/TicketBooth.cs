using System.Collections;
using UnityEngine;

// Касса на перроне второго уровня (Level2Tool.BuildBooth). Вешается на НПС в окошке (вместе с DialogueNpc).
//  - пока Свинтус не повержен (requiredFlag) -- будка пустая: в окошке темно, на прилавке табличка «ЗАКРЫТО»,
//    лампа не горит, заговорить не с кем (DialogueNpc.silent);
//  - после победы в окошке сидит Jolygolf (фото clerk), горит лампа; E -- разговор (диалог Npc_Jolygolf из «диалог.docx»),
//    пока он говорит -- фото чуть покачивается; в первый раз после победы -- подсказка «На вокзале открылась касса»;
//  - реплика «НЕПРАВИЛЬНО» ставит slamFlag: разговор закрылся -- ставня окошка с грохотом падает. Заговорить можно снова:
//    E -- ставня поднимается, разговор начинается заново;
//  - реплики «поезд прибывает» ставят trainFlag: разговор закрылся -- гудок, из камина выезжает поезд (train), камера
//    следит за ним; поезд тормозит у перрона светящейся дверью вагона (door) у кассы и ждёт (флаг lvl2_train_waiting);
//  - игрок заходит в дверь (подошёл вплотную -- или E рядом) -- он в вагоне (lvl2_train_boarded), гудок, поезд трогается
//    на юг, через departDelay -- переход в коридор с котом (targetScene). Ключ задания (QuestKeys doneKey) -- кот в
//    коридоре отойдёт и пропустит к двери на третий уровень.
public class TicketBooth : MonoBehaviour, IDialogueTalkHook
{
    public string requiredFlag = "lvl2_boss_defeated";
    public string slamFlag = "jolygolf_slam", trainFlag = "jolygolf_train";
    public string hintFlag = "jolygolf_hint";            // подсказка «касса открылась» -- один раз
    public string hint = "На вокзале открылась касса. Тебе туда.";
    public string doneKey = CorridorReturn.DefaultDoneKey;
    public string targetScene = "Lvl2_Corridor";

    [Header("Будка")]
    public DialogueNpc npc;
    public Renderer clerk;                 // фото в окошке
    public GameObject closedSign;          // «ЗАКРЫТО» -- пока никого нет
    public Light lamp;
    public Transform shutter;              // ставня: localScale.y = 1 -- опущена, shutterRolled -- свёрнута наверху
    public float shutterRolled = 0.04f, slamTime = 0.14f, raiseTime = 0.55f;

    [Header("Поезд")]
    public Transform train;
    public Vector3 trainFrom, trainStop, trainTo;   // нос: в камине -> у перрона (дверь у кассы) -> далеко на юге (по -Z)
    public float arriveTime = 7f, departTime = 8f;
    public float departDelay = 2.6f;                // поехали -- через столько переход в коридор
    public Transform door;                          // дверь вагона (со стороны перрона)
    public float walkInDistance = 1.3f;             // подошёл к двери ближе (по земле) -- зашёл в вагон
    public float boardDistance = 3f;
    public string boardPrompt = "[E] Сесть в поезд";
    public string waitCaption = "Поезд ждёт. Заходи в вагон.";

    public bool Present { get; private set; }
    public bool ShutterDown { get; private set; }
    public bool TrainComing { get; private set; }
    public bool TrainWaiting { get; private set; }   // стоит у перрона, ждёт игрока
    public bool Boarded { get; private set; }        // игрок в вагоне, поезд тронулся
    public bool Departed { get; private set; }       // переход в коридор начался
    public int Slams { get; private set; }

    private float shutterK, shutterFrom, shutterTo = 0f, shutterT = 1f, shutterDur = 1f;
    private bool talkAfterRaise;
    private Vector3 clerkBase;
    private float shutterTop, shutterHeight;
    private AudioSource sfx;

    void Awake()
    {
        if (npc == null) npc = GetComponent<DialogueNpc>();
        if (clerk != null) clerkBase = clerk.transform.localPosition;
        if (shutter != null)
        {
            shutterHeight = shutter.localScale.y;
            shutterTop = shutter.localPosition.y + shutterHeight * 0.5f;    // верх ставни прибит к коробу
        }
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0.7f;
        sfx.playOnAwake = false;
        if (train != null) train.gameObject.SetActive(false);
        GameFlags.Unset(slamFlag);           // остались с прошлого разговора (сохранение) -- не в счёт
        GameFlags.Unset(trainFlag);
        GameFlags.Unset(QuestBook.TrainWaiting);     // поезд мог ждать в прошлый раз (уровень загрузили заново)
        SetPresent(GameFlags.Has(requiredFlag));
        SetShutter(0f);
    }

    private void SetPresent(bool on)
    {
        Present = on;
        if (npc != null) npc.silent = !on;
        if (clerk != null) clerk.enabled = on;
        if (closedSign != null) closedSign.SetActive(!on);
        if (lamp != null) lamp.enabled = on;
    }

    void Start()
    {
        if (!Present || GameFlags.Has(hintFlag)) return;
        GameFlags.Set(hintFlag);
        ScreenCaption.Show(hint, 4f, new Color(1f, 0.85f, 0.4f));
    }

    void Update()
    {
        if (!Present && GameFlags.Has(requiredFlag)) SetPresent(true);
        AnimateShutter();
        AnimateClerk();
        if (DialogueBox.IsOpen || TrainComing) return;
        if (GameFlags.Has(slamFlag))
        {
            GameFlags.Unset(slamFlag);
            Slam();
        }
        if (GameFlags.Has(trainFlag))
        {
            GameFlags.Unset(trainFlag);
            StartCoroutine(TrainArrives());
        }
    }

    // Разговор: ставня опущена -- сперва поднять её, разговор начнётся, когда окошко откроется
    public bool OnTalk(DialogueNpc who)
    {
        if (!Present || TrainComing) return true;
        if (!ShutterDown && shutterT >= 1f) return false;
        if (ShutterDown) Raise();
        talkAfterRaise = true;
        return true;
    }

    // Захлопнуть окошко (после «НЕПРАВИЛЬНО»)
    public void Slam()
    {
        ShutterDown = true;
        Slams++;
        MoveShutter(1f, slamTime);
        Play(Bang(), 1f);
    }

    public void Raise()
    {
        ShutterDown = false;
        MoveShutter(0f, raiseTime);
        Play(Rattle(), 0.6f);
    }

    private void MoveShutter(float to, float time)
    {
        shutterFrom = shutterK;
        shutterTo = to;
        shutterT = 0f;
        shutterDur = Mathf.Max(0.01f, time);
    }

    private void AnimateShutter()
    {
        if (shutterT < 1f)
        {
            shutterT = Mathf.Min(1f, shutterT + Time.deltaTime / shutterDur);
            float e = shutterTo > shutterFrom ? shutterT * shutterT : 1f - (1f - shutterT) * (1f - shutterT);   // падает с разгона
            SetShutter(Mathf.Lerp(shutterFrom, shutterTo, e));
            if (shutterT >= 1f && shutterTo <= 0f && talkAfterRaise)
            {
                talkAfterRaise = false;
                if (npc != null && !DialogueBox.IsOpen) npc.Talk();
            }
        }
    }

    private void SetShutter(float k)
    {
        shutterK = k;
        if (shutter == null) return;
        float h = Mathf.Lerp(shutterRolled, 1f, k) * shutterHeight;
        Vector3 s = shutter.localScale;
        shutter.localScale = new Vector3(s.x, h, s.z);
        Vector3 p = shutter.localPosition;
        shutter.localPosition = new Vector3(p.x, shutterTop - h * 0.5f, p.z);
    }

    // Пока Jolygolf говорит -- фото чуть покачивается
    private void AnimateClerk()
    {
        if (clerk == null || !clerk.enabled) return;
        float talk = npc != null && npc.Talking ? 1f : 0f;
        float t = Time.unscaledTime;
        clerk.transform.localPosition = clerkBase + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 7f)) * 0.025f * talk + Mathf.Sin(t * 1.3f) * 0.004f);
        clerk.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 7f) * 2.2f * talk);
    }

    // Поезд выезжает из камина, камера следит за ним, тормозит дверью у кассы и ждёт, пока игрок не зайдёт;
    // зашёл -- поезд трогается на юг, через departDelay -- переход в коридор (кадр закручивается, пока поезд едет)
    private IEnumerator TrainArrives()
    {
        TrainComing = true;
        if (npc != null) npc.silent = true;          // кассир своё сказал -- теперь только поезд
        PlayerInputLock.Locked = true;
        CameraPOV pov = FindFirstObjectByType<CameraPOV>();
        float yaw0 = pov != null ? pov.Yaw : 0f;
        float pitch0 = pov != null ? NormalizePitch(pov.transform.eulerAngles.x) : 0f;
        AudioSource chug = null;
        if (train != null)
        {
            train.gameObject.SetActive(true);
            train.position = trainFrom;
            chug = train.gameObject.AddComponent<AudioSource>();
            chug.clip = Chug();
            chug.loop = true;
            chug.spatialBlend = 0.85f;
            chug.minDistance = 8f;
            chug.maxDistance = 120f;
            chug.Play();
            AudioSource.PlayClipAtPoint(Whistle(), trainFrom, 1f);
        }
        for (float t = 0f; t < arriveTime; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / arriveTime);
            float e = 1f - (1f - k) * (1f - k);                              // выкатывается ходом и тормозит
            if (train != null) train.position = Vector3.Lerp(trainFrom, trainStop, e);
            if (chug != null) chug.pitch = Mathf.Lerp(1.4f, 0.5f, k);
            LookAtTrain(pov, ref yaw0, ref pitch0);
            yield return null;
        }
        if (train != null) train.position = trainStop;
        if (chug != null) chug.Stop();
        Play(Hiss(), 0.7f);
        TrainWaiting = true;
        GameFlags.Set(QuestBook.TrainWaiting);
        PlayerInputLock.Locked = false;
        if (!string.IsNullOrEmpty(waitCaption)) ScreenCaption.Show(waitCaption, 3.5f, new Color(1f, 0.85f, 0.4f));

        while (!Boarded)
        {
            if (WalkedIn()) Board();
            else if (!DialogueBox.IsOpen && !PlayerInputLock.Locked && door != null && PlayerReach.CanReach(door.position, boardDistance))
            {
                DialogueBox.Get().RequestPrompt(boardPrompt);
                if (Input.GetKeyDown(KeyBindings.Map(KeyCode.E))) Board();
            }
            yield return null;
        }

        // в вагоне: игрок едет вместе с поездом, смотрит в открытую дверь на уходящий перрон
        PlayerHealth player = PlayerReach.Player;
        Rigidbody body = player != null ? player.GetComponent<Rigidbody>() : null;
        if (body != null) { body.linearVelocity = Vector3.zero; body.isKinematic = true; }
        Vector3 seat = SeatPoint(player);
        Vector3 offset = train != null ? seat - train.position : Vector3.zero;
        float lookYaw = door != null && train != null                   // в дверь, на перрон
            ? Quaternion.LookRotation(Flat(new Vector3(door.position.x - train.position.x, 0f, 0f))).eulerAngles.y : yaw0;
        AudioSource.PlayClipAtPoint(Whistle(), door != null ? door.position : trainStop, 0.9f);
        if (chug != null) { chug.pitch = 0.5f; chug.Play(); }
        for (float t = 0f; t < departTime; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / departTime);
            if (train != null) train.position = Vector3.Lerp(trainStop, trainTo, k * k);   // трогается медленно
            if (chug != null) chug.pitch = Mathf.Lerp(0.5f, 1.8f, k);
            if (player != null && train != null)
            {
                Vector3 at = train.position + offset;
                if (body != null) body.position = at;
                player.transform.position = at;
            }
            Look(pov, ref yaw0, ref pitch0, lookYaw, 4f);
            if (!Departed && t >= departDelay)
            {
                Departed = true;
                SceneTransition.Load(targetScene);                          // ввод держит сам переход
            }
            yield return null;
        }
        if (chug != null) chug.Stop();
        if (!Departed)
        {
            Departed = true;
            SceneTransition.Load(targetScene);
        }
    }

    // Подошёл к двери вагона вплотную (по земле)
    private bool WalkedIn()
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null || door == null || PlayerInputLock.Locked) return false;
        Vector3 d = p.transform.position - door.position;
        return new Vector2(d.x, d.z).magnitude < walkInDistance;
    }

    // Зайти в вагон (ждёт у перрона)
    public void Board()
    {
        if (!TrainWaiting || Boarded) return;
        Boarded = true;
        TrainWaiting = false;
        GameFlags.Unset(QuestBook.TrainWaiting);
        GameFlags.Set(QuestBook.TrainBoarded);
        QuestKeys.Add(doneKey);
        PlayerInputLock.Locked = true;
        Play(Rattle(), 0.5f);
        StartCoroutine(SlideDoor());
    }

    // Светящаяся дверь отъезжает вдоль вагона: из вагона виден уходящий перрон
    private IEnumerator SlideDoor()
    {
        if (door == null) yield break;
        Vector3 a = door.localPosition, b = a + Vector3.forward * (door.localScale.z + 0.05f);
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.45f)
        {
            door.localPosition = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        door.localPosition = b;
    }

    // Где стоит игрок в вагоне: за дверью, на полу вагона (рост игрока над полом -- как на перроне)
    private Vector3 SeatPoint(PlayerHealth p)
    {
        if (door == null || train == null) return p != null ? p.transform.position : Vector3.zero;
        Vector3 inward = Flat(new Vector3(train.position.x - door.position.x, 0f, 0f));   // поперёк путей -- внутрь вагона
        float stand = p != null ? p.transform.position.y - GroundBelow(p.transform.position) : 0.86f;
        Vector3 at = door.position + inward.normalized * 0.7f;
        at.y = door.position.y - door.lossyScale.y * 0.5f + stand;
        return at;
    }

    private static float GroundBelow(Vector3 at) =>
        Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y - 0.86f;

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v : Vector3.forward; }

    // Взгляд к заданному повороту (yaw), голова почти прямо
    private static void Look(CameraPOV pov, ref float yaw, ref float pitch, float wantYaw, float speed)
    {
        if (pov == null) return;
        float k = 1f - Mathf.Exp(-Time.deltaTime * speed);
        yaw = Mathf.LerpAngle(yaw, wantYaw, k);
        pitch = Mathf.Lerp(pitch, 4f, k);
        pov.Yaw = yaw;
        pov.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (pov.orientation != null) pov.orientation.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // Плавно повернуть взгляд игрока к паровозу (мышь в это время не работает)
    private void LookAtTrain(CameraPOV pov, ref float yaw, ref float pitch)
    {
        if (pov == null || train == null) return;
        Vector3 d = train.position + Vector3.up * 2f - pov.transform.position;
        if (d.sqrMagnitude < 1f) return;
        Quaternion want = Quaternion.LookRotation(d);
        float k = 1f - Mathf.Exp(-Time.deltaTime * 2.5f);
        yaw = Mathf.LerpAngle(yaw, want.eulerAngles.y, k);
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(NormalizePitch(want.eulerAngles.x), -30f, 30f), k);
        pov.Yaw = yaw;
        pov.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (pov.orientation != null) pov.orientation.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private static float NormalizePitch(float x) => x > 180f ? x - 360f : x;

    private void Play(AudioClip clip, float volume)
    {
        if (sfx == null || clip == null) return;
        sfx.PlayOneShot(clip, volume);
    }

    // ---------------------------------------------------------------- звуки (синтез, своих файлов нет)

    private static AudioClip Make(string name, float seconds, System.Func<float, System.Random, float> f)
    {
        const int rate = 22050;
        int n = (int)(rate * seconds);
        var data = new float[n];
        var rng = new System.Random(name.Length * 31 + n);
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)rate, rng), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Железный удар ставни
    private static AudioClip Bang() => Make("booth_bang", 0.7f, (t, r) =>
    {
        float noise = (float)r.NextDouble() * 2f - 1f;
        float env = Mathf.Exp(-t * 9f);
        return (noise * 0.7f + Mathf.Sin(t * 2f * Mathf.PI * 140f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 523f) * 0.2f) * env;
    });

    // Дребезг поднимаемой ставни
    private static AudioClip Rattle() => Make("booth_rattle", 0.55f, (t, r) =>
    {
        float noise = (float)r.NextDouble() * 2f - 1f;
        float clicks = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 38f)), 30f);
        return noise * (0.15f + clicks * 0.6f) * Mathf.Clamp01((0.55f - t) * 6f);
    });

    // Паровозный гудок: аккорд с вибрато
    private static AudioClip Whistle() => Make("train_whistle", 2.2f, (t, r) =>
    {
        float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((2.2f - t) * 3f);
        float v = 1f + Mathf.Sin(t * 2f * Mathf.PI * 5.5f) * 0.006f;
        float s = Mathf.Sin(t * 2f * Mathf.PI * 370f * v) + Mathf.Sin(t * 2f * Mathf.PI * 466f * v) * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 554f * v) * 0.6f;
        float breath = ((float)r.NextDouble() * 2f - 1f) * 0.15f;
        return (s * 0.22f + breath) * env;
    });

    // Шипение пара: поезд встал
    private static AudioClip Hiss() => Make("train_hiss", 1.4f, (t, r) =>
    {
        float noise = (float)r.NextDouble() * 2f - 1f;
        return noise * 0.35f * Mathf.Clamp01(t * 20f) * Mathf.Exp(-t * 2.2f);
    });

    // «Чух-чух»: шипящие толчки с глухим стуком колёс (зацикленный)
    private static AudioClip Chug() => Make("train_chug", 1f, (t, r) =>
    {
        float noise = (float)r.NextDouble() * 2f - 1f;
        float puff = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 4f)), 6f);
        float clack = Mathf.Exp(-((t * 2f) % 1f) * 40f);
        return noise * puff * 0.45f + Mathf.Sin(t * 2f * Mathf.PI * 60f) * clack * 0.5f;
    });
}
