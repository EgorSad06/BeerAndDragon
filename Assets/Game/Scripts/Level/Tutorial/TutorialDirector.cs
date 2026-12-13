using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Сон рыцаря -- уровень-обучение (сцена Tutorial, строит TutorialTool): крошечный летающий остров в небе, на рыцаря
// орёт сержант Гвоздёв (DrillSergeant). Каждый шаг: сержант орёт, что делать (сверху -- его реплика, под ней --
// задание с картинками кнопок, KeyText) -> игрок делает -> «ОК!» -> рыцарь моргает (веки, Blink), и пока глаза
// закрыты, на острове меняется: появляется / пропадает скелет-болванчик (TrainingDummy), выдаётся оружие и расходники.
// Шаги: WASD до флажка -> прыжок -> подкат в болванчика -> двустволка -> меч -> удар с неба -> сигареты (сержант
// сначала даёт подзатыльник) -> Ред Булл -> виски и удар. Потом «ПРОСЫПАЙСЯ!» -- веки закрываются, грузится первый
// уровень (nextScene); из сна с собой ничего не берём (SceneCarry.DontCarry).
// Упал с острова -- обратно на старт. F (держать) -- пропустить сон.
public class TutorialDirector : MonoBehaviour
{
    public const string SceneName = "Tutorial", DoneFlag = "tutorial_done";
    public const string Speaker = "Сержант Гвоздёв";

    public enum Step { Wake, Move, Jump, Slide, Shotgun, Sword, Slam, Smoke, Energy, Whisky, WakeUp, Done }

    public string nextScene = "Lvl1";            // просыпается в лесу -- первый уровень
    public DrillSergeant sergeant;
    public TrainingDummy dummy;
    public Transform flag;                     // WASD: дойти сюда
    public Transform[] dummySpots;             // 0 -- рядом (подкат, меч), 1 -- далеко (двустволка), 2 -- для удара с неба
    public ItemDefinition shotgun, sword, cigarettes, energy, whisky;
    public Vector3 spawn;
    public float spawnYaw;
    public float fallY = -6f;
    public float skipHold = 1.2f;

    public static TutorialDirector Current { get; private set; }
    public Step Now { get; private set; }
    public int Blinks { get; private set; }
    public bool EyesClosed => lids > 0.98f;
    public string LineText => line != null ? line.text : "";
    public string TaskText => task != null ? task.text : "";
    public bool Finished { get; private set; }
    public int Falls { get; private set; }
    public Func<string> Watch;                 // для проверок: что сейчас ждём (подсказка в логе)

    private Inventory inv;
    private PlayerHealth health;
    private KnightMovement move;
    private Rigidbody body;
    private Text speaker, line, task, skipText;
    private RectTransform panel, lidTop, lidBottom;
    private Image skipFill;
    private float lids = 1f, lineAge, skipT;
    private bool slid, slammed, skipping;

    void Awake() => Current = this;

    void OnDestroy()
    {
        if (Current == this) Current = null;
        Unhook();
    }

    IEnumerator Start()
    {
        BuildUi();
        if (dummy != null) dummy.Hide();
        while ((health = FindFirstObjectByType<PlayerHealth>()) == null) yield return null;
        Transform root = health.transform.root;
        inv = root.GetComponentInChildren<Inventory>();
        move = root.GetComponentInChildren<KnightMovement>();
        body = root.GetComponentInChildren<Rigidbody>();
        yield return null;                                       // стартовых предметов во сне нет (TutorialTool)
        Hook();
        yield return Run();
    }

    // ---------------------------------------------------------------- сценарий
    private IEnumerator Run()
    {
        Now = Step.Wake;
        yield return Lids(0f, 1.4f);                                // глаза открываются
        Say("ПОДЪЁМ, СОНЯ!!! Ты кто -- рыцарь или мешок с репой?! Слушай мою команду!", "", 2.4f);
        yield return Wait(2.6f);

        Now = Step.Move;
        Say("Шагом марш до флажка! Живее, живее!", "W  A  S  D -- идти,   Ctrl -- бегом", 1.6f);
        yield return Until(() => flag == null || Flat(Player() - flag.position) < 1.8f);
        yield return Ok("ОК! Ходить умеешь. Уже лучше, чем мой прошлый призыв.", null);

        Now = Step.Jump;
        Say("Прыжок! Выше! Ещё выше! Ты что, к земле прирос?!", "ПРОБЕЛ -- прыжок", 1.6f);
        yield return Until(() => move != null && !move.IsGrounded() && body != null && body.linearVelocity.y > 1.5f);
        yield return Ok("ОК! Высоко... для мешка с репой.", () => ShowDummy(0));

        Now = Step.Slide;
        slid = false;
        Say("Это костлявый. Он не кусается. Пока. С разбегу -- подкат ему по ногам!", "Ctrl -- бегом,   Shift -- подкат в скелета", 2f);
        yield return Until(() => slid);
        yield return Ok("ОК! Чуть не снёс ему таз!", () => { ShowDummy(1); Give(shotgun, 1, true); });

        Now = Step.Shotgun;
        int hits = dummy != null ? dummy.Hits : 0;
        Say("Двустволка! Не путать с кочергой! Огонь по костлявому!", "ЛКМ -- огонь,   ПКМ -- прицел,   R -- перезарядка", 1.8f);
        yield return Until(() => dummy == null || (dummy.Hits > hits && Holding(shotgun)));
        yield return Ok("ОК! Попал. Случайно, но попал!", () => { ShowDummy(0); Give(sword, 1, true); });

        Now = Step.Sword;
        hits = dummy != null ? dummy.Hits : 0;
        Say("Меч! Подойди вплотную и вломи ему как следует!", "ЛКМ -- удар мечом", 1.6f);
        yield return Until(() => dummy == null || (dummy.Hits > hits && Holding(sword)));
        yield return Ok("ОК! Вот это по-нашему!", () => ShowDummy(2));

        Now = Step.Slam;
        slammed = false;
        Say("А теперь мой любимый приём! Прыгай -- и с неба задом ему по черепу!", "ПРОБЕЛ -- прыжок,   в воздухе Shift -- удар с неба", 2f);
        yield return Until(() => slammed);
        yield return Ok("ОК!!! Аж облака задрожали!", () => { if (dummy != null) dummy.Hide(); });

        Now = Step.Smoke;
        Slap();
        Give(cigarettes, 1, false);
        int had = Count(cigarettes);
        Say("Это тебе за осанку! Что, больно?! Не ной -- на, кури. Сигареты лечат. Во сне можно.", "Tab -- колесо предметов: выбери сигареты", 2.2f);
        yield return Until(() => cigarettes == null || Count(cigarettes) < had);
        yield return Ok("ОК! Вредно, зато полезно.", () => Give(energy, 1, false));

        Now = Step.Energy;
        had = Count(energy);
        Say("Ред Булл! Окрыляет... ну, ноги -- точно. Пей!", "Tab -- выпей Ред Булл: бегаешь быстрее", 1.8f);
        yield return Until(() => energy == null || Count(energy) < had);
        yield return Ok("ОК! Не трясись, это нормально.", () => { ShowDummy(0); Give(whisky, 1, false); });

        Now = Step.Whisky;
        had = Count(whisky);
        Say("Виски! Для храбрости. Бьёшь больнее, но земля качается. Пей -- и вломи костлявому!", "Tab -- выпей виски,   потом ЛКМ -- ударь скелета", 2.2f);
        yield return Until(() => whisky == null || Count(whisky) < had);
        hits = dummy != null ? dummy.Hits : 0;
        yield return Until(() => dummy == null || dummy.Hits > hits);
        yield return WakeUp();
    }

    private IEnumerator WakeUp()
    {
        Now = Step.WakeUp;
        Say("ОК! Вольно, боец! ...А ТЕПЕРЬ -- ПРОСЫПАЙСЯ!!!", "", 2.4f, true);
        CameraBob.Shake(0.5f);
        yield return Wait(1.8f);
        yield return Lids(1f, 1.2f);
        Finished = true;
        Now = Step.Done;
        GameFlags.Set(DoneFlag);
        line.text = "";
        task.text = "";
        speaker.text = "";
        SceneCarry.Clear();
        SceneCarry.DontCarry = true;                                 // из сна ничего с собой
        if (!string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene)) LoadingScreen.Load(nextScene);
        else GameLog.Info("Tutorial", "Нет сцены " + nextScene + " в сборке -- просыпаться некуда");
    }

    // «ОК!» -- пауза -- моргнуть (пока глаза закрыты -- change)
    private IEnumerator Ok(string text, Action change)
    {
        Say(text, "", 1.2f);
        yield return Wait(1.6f);
        yield return Blink(change);
    }

    private IEnumerator Blink(Action whileClosed)
    {
        Blinks++;
        yield return Lids(1f, 0.16f);
        yield return Wait(0.2f);
        whileClosed?.Invoke();
        yield return Wait(0.15f);
        yield return Lids(0f, 0.3f);
    }

    private IEnumerator Lids(float to, float time)
    {
        float from = lids;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            lids = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        lids = to;
    }

    private IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s && !skipping; t += Time.deltaTime) yield return null;
    }

    private IEnumerator Until(Func<bool> done)
    {
        while (!skipping && !done()) yield return null;
    }

    // ---------------------------------------------------------------- действия
    private void Say(string text, string todo, float yell, bool big = false)
    {
        line.text = text;
        task.text = todo;
        lineAge = 0f;
        if (sergeant != null) sergeant.Yell(yell, big);
        CameraBob.Shake(big ? 0.35f : 0.08f);
        GameLog.Info("Tutorial", Now + ": " + text);
    }

    private void ShowDummy(int spot)
    {
        if (dummy == null || dummySpots == null || dummySpots.Length == 0) return;
        Transform s = dummySpots[Mathf.Clamp(spot, 0, dummySpots.Length - 1)];
        dummy.Show(s.position, Player() - s.position);
    }

    private void Give(ItemDefinition item, int count, bool equip)
    {
        if (inv == null || item == null) return;
        inv.Add(item, count, silent: true);
        if (!equip) return;
        for (int i = 0; i < inv.HotbarSize; i++)
            if (inv.Slots[i].item == item) { inv.SelectHotbar(i); break; }
    }

    private int Count(ItemDefinition item) => inv != null && item != null ? inv.CountOf(item) : 0;

    private bool Holding(ItemDefinition weapon)
    {
        if (weapon == null || inv == null) return true;
        WeaponSwitcher sw = inv.weaponSwitcher;
        return sw == null || sw.CurrentName == weapon.weaponObjectName;
    }

    // подзатыльник: здоровья -- треть, но не до смерти
    private void Slap()
    {
        if (health == null || health.IsDead) return;
        float target = health.maxHealth * 0.35f;
        if (health.Health > target) health.TakeDamage(health.Health - target);
        CameraBob.Shake(0.6f);
    }

    private Vector3 Player() => health != null ? health.transform.position : transform.position;
    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    private void Hook()
    {
        if (move == null) return;
        move.Slammed += OnSlam;
        var slide = move.GetComponent<PlayerSlide>();
        if (slide != null) slide.KickedTarget += OnKick;
    }

    private void Unhook()
    {
        if (move == null) return;
        move.Slammed -= OnSlam;
        var slide = move.GetComponent<PlayerSlide>();
        if (slide != null) slide.KickedTarget -= OnKick;
    }

    private void OnSlam(float height) { if (Now == Step.Slam) slammed = true; }

    private void OnKick(Collider c, bool first)
    {
        if (Now == Step.Slide && dummy != null && c != null && c.transform.IsChildOf(dummy.transform)) slid = true;
    }

    // ---------------------------------------------------------------- каждый кадр
    void Update()
    {
        if (health == null) return;
        // упал с острова -- обратно
        if (Player().y < fallY && !Finished)
        {
            Falls++;
            CastleRun.Move(spawn, spawnYaw);
            Say("КУДА С ОСТРОВА?! Назад, в строй!", task.text, 1.4f);
        }
        // F держать -- пропустить сон
        if (!skipping && !Finished && !PauseMenu.IsPaused)
        {
            skipT = Input.GetKey(KeyCode.F) ? skipT + Time.deltaTime : Mathf.Max(0f, skipT - Time.deltaTime * 2f);
            if (skipT >= skipHold) Skip();
        }
        if (skipFill != null) skipFill.fillAmount = Mathf.Clamp01(skipT / skipHold);

        lineAge += Time.deltaTime;
        float pop = 1f + 0.12f * Mathf.Exp(-lineAge * 9f);
        float jitter = sergeant != null && sergeant.Yelling ? 3f : 0f;
        panel.localScale = Vector3.one * pop;
        panel.anchoredPosition = new Vector2(UnityEngine.Random.Range(-jitter, jitter), -30f + UnityEngine.Random.Range(-jitter, jitter));
        float h = 0.5f * lids;
        lidTop.anchorMin = new Vector2(0f, 1f - h);
        lidBottom.anchorMax = new Vector2(1f, h);
    }

    // Пропустить сон: сразу «просыпайся»
    public void Skip()
    {
        if (skipping || Finished) return;
        skipping = true;
        StopAllCoroutines();
        StartCoroutine(SkipRun());
    }

    private IEnumerator SkipRun()
    {
        skipping = false;                                             // дальше ждём по-настоящему
        yield return WakeUp();
    }

    // ---------------------------------------------------------------- экран
    private void BuildUi()
    {
        var go = new GameObject("TutorialUi", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        panel = Rect("Panel", go.transform, new Vector2(0.5f, 1f), new Vector2(1240f, 200f));
        var bg = panel.gameObject.AddComponent<Image>();
        bg.color = new Color(0.06f, 0.07f, 0.04f, 0.72f);
        bg.raycastTarget = false;
        speaker = Label("Speaker", panel, font, 30, new Color(1f, 0.55f, 0.25f), TextAnchor.UpperLeft, new Vector2(0f, -14f), new Vector2(1180f, 40f));
        speaker.fontStyle = FontStyle.Bold;
        speaker.text = Speaker;
        line = Label("Line", panel, font, 40, new Color(1f, 0.97f, 0.9f), TextAnchor.UpperLeft, new Vector2(0f, -56f), new Vector2(1180f, 130f));
        line.fontStyle = FontStyle.Bold;
        line.horizontalOverflow = HorizontalWrapMode.Wrap;

        RectTransform tr = Rect("TaskBox", go.transform, new Vector2(0.5f, 1f), new Vector2(1400f, 90f));
        tr.anchoredPosition = new Vector2(0f, -250f);
        task = Label("Task", tr, font, 34, new Color(1f, 0.86f, 0.3f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1400f, 90f));
        task.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        KeyText.Attach(task).iconScale = 1.9f;

        RectTransform sk = Rect("Skip", go.transform, new Vector2(0f, 0f), new Vector2(520f, 60f));
        sk.pivot = new Vector2(0f, 0f);
        sk.anchoredPosition = new Vector2(30f, 24f);
        skipFill = sk.gameObject.AddComponent<Image>();
        skipFill.color = new Color(1f, 0.85f, 0.3f, 0.35f);
        skipFill.type = Image.Type.Filled;
        skipFill.fillMethod = Image.FillMethod.Horizontal;
        skipFill.fillAmount = 0f;
        skipFill.raycastTarget = false;
        skipText = Label("SkipText", sk, font, 26, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, Vector2.zero, new Vector2(500f, 60f));
        skipText.rectTransform.anchorMin = skipText.rectTransform.anchorMax = skipText.rectTransform.pivot = new Vector2(0f, 0.5f);
        skipText.rectTransform.anchoredPosition = new Vector2(10f, 0f);
        skipText.text = "F (держать) -- проснуться сразу";
        KeyText.Attach(skipText).iconScale = 1.7f;

        lidTop = Lid("LidTop", go.transform, true);
        lidBottom = Lid("LidBottom", go.transform, false);
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 size)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = size;
        return rt;
    }

    private static Text Label(string name, RectTransform parent, Font font, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        return t;
    }

    // веко: чёрная полоса от края экрана к середине, края чуть размыты не нужны -- сон
    private static RectTransform Lid(string name, Transform parent, bool top)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = top ? new Vector2(0f, 0.5f) : Vector2.zero;
        rt.anchorMax = top ? Vector2.one : new Vector2(1f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0.02f, 0.01f, 0.02f, 1f);
        img.raycastTarget = false;
        return rt;
    }
}
