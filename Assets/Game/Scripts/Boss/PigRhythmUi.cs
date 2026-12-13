using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Экран ритм-боя со Свинтусом (как в ритм-играх с падающими нотами): внизу посередине -- дорожка в перспективе
// (HighwayGraphic) с четырьмя полосами D F J K, ноты-«пилюли» летят к линии удара (крайние -- розовые, средние --
// голубые), на попадании -- вспышка кольца и «PERFECT / GREAT / GOOD», на промахе -- «MISS»; справа -- COMBO,
// сверху справа -- SCORE, сверху слева -- полоска HP Свинтуса с его лицом, снизу слева -- твоё здоровье.
// Поверх -- большие надписи (отсчёт, «СВИНТУС НАБРАСЫВАЕТСЯ!»), подсказки обучения, облачко со словами лимона
// (сам лимон -- на арене, облачко висит над ним), QTE финала (кнопка в кружке, к ней сжимается кольцо: жать,
// когда кольцо легло на кружок; шаг «1/3») и прицел для выстрела из РПГ-7.
// Всё рисует сам (картинки нот и колец -- процедурные). Холст 1920 x 1080, порядок 240 (над HUD, под паузой).
public class PigRhythmUi : MonoBehaviour
{
    public const float HighwayHeight = 520f;
    public static readonly string[] Keys = { "D", "F", "J", "K" };
    public static readonly Color Pink = new Color(1f, 0.3f, 0.85f), Cyan = new Color(0.3f, 0.9f, 1f);

    public Canvas Canvas { get; private set; }
    public HighwayGraphic Highway { get; private set; }
    public string Judgement => judgeText != null ? judgeText.text : "";
    public string BannerText => banner != null && banner.color.a > 0.01f ? banner.text : "";
    public bool LemonShown => bubble != null && bubble.gameObject.activeSelf;
    public string LemonText => lemonText != null ? lemonText.text : "";
    public RectTransform Crosshair => crosshair;
    public string Tutorial => tutorial != null && tutorial.enabled ? tutorial.text : "";
    public string QteKey => qteRoot != null && qteRoot.gameObject.activeSelf ? qteKey.text : "";
    public bool QteShown => qteRoot != null && qteRoot.gameObject.activeSelf;

    private Font font;
    private CanvasGroup rhythmGroup;
    private RectTransform notesLayer, crosshair, qteRoot;
    private Text judgeText, comboText, comboLabel, scoreText, bossName, banner, sub, keysHint, lemonText, tutorial, qteKey, qteTitle, qteStep;
    private Image bossFill, playerFill, flash, bubble, qteBadge, qteRing, qteTarget;
    private readonly Text[] keyLabels = new Text[4];
    private readonly Image[] receptors = new Image[4];
    private readonly Image[] rings = new Image[4];
    private readonly float[] ringT = { 9f, 9f, 9f, 9f };
    private readonly float[] pressT = { 9f, 9f, 9f, 9f };
    private readonly List<Image> notePool = new List<Image>();
    private Sprite pill, ring, round;
    private float judgeT = 9f, bannerT, bannerHold, flashA, qtePop;
    private float shownScore;
    private int score;

    public static PigRhythmUi Create(Texture pigFace, Texture crosshairTex)
    {
        var go = new GameObject("PigRhythmUi", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var ui = go.AddComponent<PigRhythmUi>();
        ui.Build(pigFace, crosshairTex);
        return ui;
    }

    private void Build(Texture pigFace, Texture crosshairTex)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Canvas = GetComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas.sortingOrder = 240;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        pill = MakeSprite(128, 44, Pill);
        ring = MakeSprite(128, 128, Ring);
        round = MakeSprite(64, 64, Disc);

        var rg = Rect("Rhythm", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        rhythmGroup = rg.gameObject.AddComponent<CanvasGroup>();
        rhythmGroup.alpha = 0f;

        // дорожка
        Highway = new GameObject("Highway", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<HighwayGraphic>();   // без CanvasRenderer не рисуется
        RectTransform hw = Highway.rectTransform;
        hw.SetParent(rg, false);
        hw.anchorMin = hw.anchorMax = new Vector2(0.5f, 0f);
        hw.pivot = new Vector2(0.5f, 0f);
        hw.sizeDelta = new Vector2(Highway.bottomWidth, HighwayHeight);
        hw.anchoredPosition = new Vector2(0f, 40f);
        Highway.raycastTarget = false;
        for (int i = 0; i < 4; i++)
        {
            float x = Highway.LaneX(i, Highway.judgeY);
            float w = Highway.WidthAt(Highway.judgeY) / 4f * 0.86f;
            receptors[i] = Img("Receptor" + i, hw, pill, new Color(LaneColor(i).r, LaneColor(i).g, LaneColor(i).b, 0.35f));
            receptors[i].type = Image.Type.Sliced;
            Place(receptors[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(x, Highway.judgeY), new Vector2(w, 34f));
            rings[i] = Img("Ring" + i, hw, ring, Color.clear);
            Place(rings[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(x, Highway.judgeY), new Vector2(w, w));
            Text k = Label("Key" + i, hw, Keys[i], 30, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter);
            Place(k.rectTransform, new Vector2(0.5f, 0f), new Vector2(x, Highway.judgeY - 46f), new Vector2(80f, 40f));
            keyLabels[i] = k;
        }
        notesLayer = Rect("Notes", hw, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        judgeText = Label("Judge", rg, "", 96, Color.white, TextAnchor.MiddleCenter, true);
        Place(judgeText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f + HighwayHeight + 70f), new Vector2(900f, 130f));
        comboLabel = Label("ComboLabel", rg, "COMBO", 38, Pink, TextAnchor.MiddleCenter, true);
        Place(comboLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(560f, 470f), new Vector2(300f, 50f));
        comboText = Label("Combo", rg, "", 110, Color.white, TextAnchor.MiddleCenter, true);
        Place(comboText.rectTransform, new Vector2(0.5f, 0f), new Vector2(560f, 380f), new Vector2(360f, 130f));

        var scoreLabel = Label("ScoreLabel", rg, "SCORE", 34, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleRight, true);
        Place(scoreLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-330f, -56f), new Vector2(200f, 46f));
        scoreText = Label("Score", rg, "0", 64, Color.white, TextAnchor.MiddleRight, true);
        Place(scoreText.rectTransform, new Vector2(1f, 1f), new Vector2(-150f, -62f), new Vector2(360f, 80f));

        // HP Свинтуса
        var bossBack = Img("BossBar", rg, null, new Color(0f, 0f, 0f, 0.6f));
        Place(bossBack.rectTransform, new Vector2(0f, 1f), new Vector2(560f, -60f), new Vector2(760f, 34f));
        bossFill = Img("BossFill", bossBack.rectTransform, null, new Color(1f, 0.2f, 0.45f));
        bossFill.rectTransform.anchorMin = Vector2.zero;
        bossFill.rectTransform.anchorMax = Vector2.one;
        bossFill.rectTransform.offsetMin = new Vector2(4f, 4f);
        bossFill.rectTransform.offsetMax = new Vector2(-4f, -4f);
        bossFill.type = Image.Type.Filled;
        bossFill.fillMethod = Image.FillMethod.Horizontal;
        bossFill.sprite = round;
        var hp = Label("HP", rg, "HP", 34, new Color(1f, 0.4f, 0.7f), TextAnchor.MiddleLeft, true);
        Place(hp.rectTransform, new Vector2(0f, 1f), new Vector2(205f, -60f), new Vector2(80f, 40f));
        bossName = Label("BossName", rg, "МИСТЕР ЕСЕНИЙ СВИНТУС", 26, Color.white, TextAnchor.MiddleLeft, true);
        Place(bossName.rectTransform, new Vector2(0f, 1f), new Vector2(560f, -98f), new Vector2(760f, 36f));
        if (pigFace != null)
        {
            var face = new GameObject("PigFace", typeof(RectTransform)).AddComponent<RawImage>();
            face.rectTransform.SetParent(rg, false);
            face.texture = pigFace;
            face.raycastTarget = false;
            Place(face.rectTransform, new Vector2(0f, 1f), new Vector2(100f, -78f), new Vector2(120f, 120f));
        }

        // твоё здоровье
        var you = Label("You", rg, "ТЫ", 26, new Color(0.6f, 1f, 0.6f), TextAnchor.MiddleLeft, true);
        Place(you.rectTransform, new Vector2(0f, 0f), new Vector2(70f, 60f), new Vector2(80f, 36f));
        var pBack = Img("PlayerBar", rg, null, new Color(0f, 0f, 0f, 0.6f));
        Place(pBack.rectTransform, new Vector2(0f, 0f), new Vector2(280f, 60f), new Vector2(320f, 22f));
        playerFill = Img("PlayerFill", pBack.rectTransform, round, new Color(0.35f, 0.95f, 0.45f));
        playerFill.rectTransform.anchorMin = Vector2.zero;
        playerFill.rectTransform.anchorMax = Vector2.one;
        playerFill.rectTransform.offsetMin = new Vector2(3f, 3f);
        playerFill.rectTransform.offsetMax = new Vector2(-3f, -3f);
        playerFill.type = Image.Type.Filled;
        playerFill.fillMethod = Image.FillMethod.Horizontal;

        keysHint = Label("KeysHint", rg, "D  F  J  K -- бей в такт, когда нота на линии!", 30, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter, true);
        Place(keysHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1200f, 40f));
        KeyText.Attach(keysHint).fixedKeys = true;              // дорожки D F J K не переназначаются

        // большие надписи и вспышка
        flash = Img("Flash", transform, null, Color.clear);
        Stretch(flash.rectTransform);
        banner = Label("Banner", transform, "", 120, Color.white, TextAnchor.MiddleCenter, true);
        Place(banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(1800f, 200f));
        sub = Label("Sub", transform, "", 40, Color.white, TextAnchor.MiddleCenter, true);
        Place(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1600f, 60f));

        // обучение: подсказка над дорожкой
        tutorial = Label("Tutorial", transform, "", 42, new Color(1f, 0.95f, 0.75f), TextAnchor.MiddleCenter, true);
        Place(tutorial.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f + HighwayHeight + 150f), new Vector2(1700f, 120f));
        tutorial.enabled = false;
        KeyText.Attach(tutorial).fixedKeys = true;

        // облачко лимона (сам лимон -- на арене)
        bubble = Img("Bubble", transform, round, new Color(1f, 1f, 0.92f, 0.97f));
        bubble.type = Image.Type.Sliced;
        bubble.rectTransform.anchorMin = bubble.rectTransform.anchorMax = Vector2.zero;
        bubble.rectTransform.pivot = new Vector2(0.5f, 0f);
        bubble.rectTransform.sizeDelta = new Vector2(640f, 130f);
        lemonText = Label("Say", bubble.rectTransform, "", 44, new Color(0.15f, 0.1f, 0.05f), TextAnchor.MiddleCenter, true);
        Stretch(lemonText.rectTransform);
        bubble.gameObject.SetActive(false);

        // QTE финала: кнопка в кружке, к ней сжимается кольцо
        qteRoot = Rect("Qte", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
        qteRoot.sizeDelta = new Vector2(10f, 10f);
        qteRoot.anchoredPosition = new Vector2(0f, 300f);
        qteTarget = Img("Target", qteRoot, ring, new Color(1f, 1f, 1f, 0.9f));
        Place(qteTarget.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 230f));
        qteBadge = Img("Badge", qteRoot, round, new Color(0.08f, 0.02f, 0.12f, 0.88f));
        Place(qteBadge.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 190f));
        qteKey = Label("Key", qteRoot, "", 70, Color.white, TextAnchor.MiddleCenter, true);
        Place(qteKey.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 120f));
        KeyText.Attach(qteKey).iconScale = 1.3f;                 // R / ПКМ / ЛКМ / E -- картинкой (мельче кружка, чтобы его было видно)
        qteRing = Img("Ring", qteRoot, ring, new Color(1f, 0.85f, 0.2f, 1f));
        Place(qteRing.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 230f));
        qteTitle = Label("Title", qteRoot, "", 64, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, true);
        Place(qteTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1400f, 90f));
        qteStep = Label("Step", qteRoot, "", 34, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, true);
        Place(qteStep.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(600f, 50f));
        qteRoot.gameObject.SetActive(false);

        // прицел (выстрел из РПГ-7)
        crosshair = Rect("Crosshair", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        crosshair.sizeDelta = new Vector2(220f, 220f);
        if (crosshairTex != null)
        {
            var ci = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            ci.rectTransform.SetParent(crosshair, false);
            ci.texture = crosshairTex;
            ci.raycastTarget = false;
            Stretch(ci.rectTransform);
        }
        crosshair.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- каждый кадр

    public void SetRhythmVisible(float alpha) => rhythmGroup.alpha = alpha;
    public float RhythmAlpha => rhythmGroup.alpha;
    public void SetBoss(float frac) => bossFill.fillAmount = Mathf.Clamp01(frac);
    public void SetPlayer(float frac) => playerFill.fillAmount = Mathf.Clamp01(frac);
    public void SetHint(bool on) => keysHint.enabled = on;

    public void SetScore(int s) => score = s;

    public void SetCombo(int c)
    {
        comboText.text = c >= 2 ? c.ToString() : "";
        comboLabel.enabled = c >= 2;
    }

    public void Notes(PigRhythm r, float now, float approach)
    {
        int used = 0;
        float h = HighwayHeight;
        for (int i = 0; i < r.notes.Count; i++)
        {
            PigRhythm.Note n = r.notes[i];
            float dt = n.time - now;
            if (dt > approach) break;
            if (r.done[i] && dt > -0.05f) continue;                 // сыграна -- исчезает
            if (dt < -0.35f) continue;
            float p = 1f - dt / approach;                           // 0 -- верх, 1 -- линия удара
            float f = p <= 1f ? Mathf.Pow(Mathf.Max(0f, p), 1.6f) : p;
            float y = Mathf.LerpUnclamped(h, Highway.judgeY, f);
            if (y < 0f) continue;
            float w = Highway.WidthAt(y) / 4f * 0.86f;
            float s = Highway.WidthAt(y) / Highway.bottomWidth;
            Image img = NoteImage(used++);
            img.rectTransform.anchoredPosition = new Vector2(Highway.LaneX(n.lane, y), y);
            img.rectTransform.sizeDelta = new Vector2(w, 34f * s);
            Color c = LaneColor(n.lane);
            c.a = r.done[i] ? 0.25f : Mathf.Clamp01(p * 3f);
            img.color = c;
        }
        for (int i = used; i < notePool.Count; i++) notePool[i].enabled = false;
    }

    public void Pressed(int lane) => pressT[lane] = 0f;

    // Обучение: дорожка вспыхивает, её клавиша подпрыгивает
    public void Highlight(int lane)
    {
        pressT[lane] = 0f;
        ringT[lane] = 0f;
        keyLabels[lane].rectTransform.localScale = Vector3.one * 2f;
    }

    public void SetTutorial(string text)
    {
        tutorial.enabled = !string.IsNullOrEmpty(text);
        tutorial.text = text ?? "";
    }

    public void Judge(PigRhythm.Grade g, int lane)
    {
        judgeT = 0f;
        switch (g)
        {
            case PigRhythm.Grade.Perfect: judgeText.text = "PERFECT"; judgeText.color = new Color(0.85f, 1f, 0.3f); break;
            case PigRhythm.Grade.Great: judgeText.text = "GREAT"; judgeText.color = Cyan; break;
            case PigRhythm.Grade.Good: judgeText.text = "GOOD"; judgeText.color = new Color(1f, 0.8f, 0.4f); break;
            default: judgeText.text = "MISS"; judgeText.color = new Color(1f, 0.25f, 0.25f); break;
        }
        if (lane >= 0 && g != PigRhythm.Grade.Miss) ringT[lane] = 0f;
    }

    public void Banner(string text, Color color, float hold, string subText = "")
    {
        banner.text = text;
        banner.color = color;
        sub.text = subText;
        sub.color = Color.white;
        bannerT = 0f;
        bannerHold = hold;
    }

    public void Flash(Color c, float alpha)
    {
        flash.color = c;
        flashA = alpha;
    }

    // Облачко лимона: низ облачка -- в точке экрана над лимоном (пиксели экрана)
    public void LemonSay(bool show, string text, Vector2 screenPos)
    {
        bubble.gameObject.SetActive(show);
        if (!show) return;
        lemonText.text = text;
        var canvasRt = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPos, null, out Vector2 local);
        Vector2 size = canvasRt.rect.size;
        Vector2 p = local + size * 0.5f;                                      // от левого нижнего угла холста
        p.x = Mathf.Clamp(p.x, 340f, size.x - 340f);
        p.y = Mathf.Clamp(p.y, 40f, size.y - 180f);
        bubble.rectTransform.anchoredPosition = p;
    }

    // QTE: кнопка key в кружке, ring01 -- кольцо (1 -- далеко, 0 -- сжалось), hot -- кольцо в окне попадания
    public void Qte(bool show, string key = "", string title = "", int step = 0, int steps = 3, float ring01 = 1f, bool hot = false)
    {
        if (show && !qteRoot.gameObject.activeSelf) qtePop = 0f;
        qteRoot.gameObject.SetActive(show);
        if (!show) return;
        qteKey.text = key;
        qteKey.fontSize = key.Length > 1 ? 54 : 84;
        qteTitle.text = title;
        qteStep.text = step + " / " + steps;
        bool ringOn = ring01 >= 0f;
        qteRing.enabled = ringOn;
        float scale = 0.6f + Mathf.Clamp01(ring01) * 2.2f;
        qteRing.rectTransform.localScale = Vector3.one * scale;
        qteRing.color = hot ? new Color(0.3f, 1f, 0.4f, 1f) : new Color(1f, 0.85f, 0.2f, Mathf.Clamp01(0.4f + (1f - ring01) * 0.8f));
        qteTarget.color = hot ? new Color(0.3f, 1f, 0.4f, 1f) : new Color(1f, 1f, 1f, 0.85f);
        qteBadge.color = hot ? new Color(0.1f, 0.4f, 0.15f, 0.92f) : new Color(0.08f, 0.02f, 0.12f, 0.88f);
    }

    // Прицел РПГ-7: позиция на экране (пиксели экрана)
    public void Aim(bool show, Vector2 screenPos)
    {
        crosshair.gameObject.SetActive(show);
        if (!show) return;
        var canvasRt = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPos, null, out Vector2 local);
        crosshair.anchoredPosition = local;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < 4; i++)
        {
            ringT[i] += dt;
            pressT[i] += dt;
            float k = Mathf.Clamp01(ringT[i] / 0.3f);
            Color c = LaneColor(i);
            rings[i].color = new Color(Mathf.Lerp(1f, c.r, k), Mathf.Lerp(1f, c.g, k), Mathf.Lerp(1f, c.b, k), 1f - k);
            rings[i].rectTransform.localScale = Vector3.one * (0.6f + k * 1.3f);
            float pk = Mathf.Clamp01(pressT[i] / 0.15f);
            receptors[i].color = new Color(c.r, c.g, c.b, Mathf.Lerp(1f, 0.35f, pk));
            receptors[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, pk);
            keyLabels[i].rectTransform.localScale = Vector3.Lerp(keyLabels[i].rectTransform.localScale, Vector3.one, dt * 4f);
        }
        qtePop += dt;
        if (qteRoot.gameObject.activeSelf) qteRoot.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(qtePop / 0.15f));
        judgeT += dt;
        float jk = Mathf.Clamp01(judgeT / 0.12f);
        judgeText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, jk);
        Color jc = judgeText.color;
        jc.a = judgeT < 0.6f ? 1f : Mathf.Clamp01(1f - (judgeT - 0.6f) / 0.25f);
        judgeText.color = jc;

        shownScore = Mathf.MoveTowards(shownScore, score, Mathf.Max(50f, (score - shownScore) * 8f) * dt);
        scoreText.text = Mathf.RoundToInt(shownScore).ToString("N0").Replace(' ', ',');
        comboText.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.15f - judgeT));

        bannerT += dt;
        float ba = bannerT < 0.15f ? bannerT / 0.15f : bannerT < 0.15f + bannerHold ? 1f : Mathf.Clamp01(1f - (bannerT - 0.15f - bannerHold) / 0.3f);
        Color bc = banner.color;
        bc.a = ba;
        banner.color = bc;
        banner.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, Mathf.Clamp01(bannerT / 0.15f));
        Color sc = sub.color;
        sc.a = ba;
        sub.color = sc;

        flashA = Mathf.Max(0f, flashA - dt * 2.5f);
        Color fc = flash.color;
        fc.a = flashA;
        flash.color = fc;
    }

    public static Color LaneColor(int lane) => lane == 0 || lane == 3 ? Pink : Cyan;

    // ---------------------------------------------------------------- построение

    private Image NoteImage(int i)
    {
        while (notePool.Count <= i)
        {
            Image img = Img("Note", notesLayer, pill, Color.white);
            img.type = Image.Type.Sliced;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            notePool.Add(img);
        }
        notePool[i].enabled = true;
        return notePool[i];
    }

    private RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        return rt;
    }

    private Image Img(string name, Transform parent, Sprite s, Color c)
    {
        var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private Text Label(string name, Transform parent, string text, int size, Color c, TextAnchor anchor, bool bold = false)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        t.rectTransform.SetParent(parent, false);
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = c;
        t.alignment = anchor;
        t.fontStyle = bold ? FontStyle.BoldAndItalic : FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.05f, 0f, 0.1f, 0.9f);
        o.effectDistance = new Vector2(3f, -3f);
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // ---------------------------------------------------------------- процедурные картинки

    delegate float Shape(float x, float y, int w, int h);

    static Sprite MakeSprite(int w, int h, Shape shape)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(shape(x + 0.5f, y + 0.5f, w, h));
                float core = Mathf.Clamp01(a * 1.4f - 0.4f);
                byte v = (byte)(200 + 55 * core);
                px[y * w + x] = new Color32(v, v, v, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(h * 0.45f, 0, h * 0.45f, 0));
    }

    // скруглённая «пилюля» со светлой серединой
    static float Pill(float x, float y, int w, int h)
    {
        float r = h * 0.5f;
        float cx = Mathf.Clamp(x, r, w - r);
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, r));
        float edge = Mathf.Clamp01((r - d) / 2f);
        float glow = 1f - Mathf.Abs(y - r) / r * 0.5f;
        return edge * glow;
    }

    static float Ring(float x, float y, int w, int h)
    {
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.5f));
        float r = w * 0.42f;
        return Mathf.Clamp01(1f - Mathf.Abs(d - r) / 6f);
    }

    static float Disc(float x, float y, int w, int h)
    {
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.5f));
        return Mathf.Clamp01((w * 0.5f - d) / 1.5f);
    }
}
