using UnityEngine;
using UnityEngine.UI;

// Постановка в разговоре (живёт на окне DialogueBox): взгляд игрока плавно наводится на собеседника (Focus) -- камера
// остаётся у игрока, поворачивается на лицо НПС; разговор кончился -- так и смотрит на него (CameraPOV.Yaw/Pitch), без
// рывка назад. У реплики задан cameraShot -- камера плавно улетает на точку
// DialogueCameraShot и смотрит оттуда; задан picture -- сверху экрана появляется фотокарточка. Следующая реплика без
// них -- камера возвращается к игроку, карточка пропадает. Разговор закрылся -- всё сразу на место.
// Пока камера не у игрока, оружие и руки на камере спрятаны (иначе дробовик летит вместе с ней).
// Время -- реальное (игра в разговоре на паузе). Порядок выполнения поздний -- поверх скриптов, двигающих камеру.
[DefaultExecutionOrder(1000)]
public class DialogueStage : MonoBehaviour
{
    public float flyTime = 1.1f;
    public float focusTime = 0.35f;                    // за сколько взгляд доходит до собеседника
    public float focusMaxPitch = 55f;
    [Range(0.1f, 0.5f)] public float focusScreenY = 0.33f;   // лицо собеседника -- на этой доле высоты сверху (над плашкой с текстом)
    public float cardTime = 0.3f;
    public float cardHeight = 430f;                    // в пикселях эталонного экрана 1920 x 1080
    public float cardTilt = -4f;

    public DialogueCameraShot Shot { get; private set; }
    public float Blend { get; private set; }           // 0 -- камера у игрока, 1 -- на точке
    public Texture Picture => card != null ? card.texture : null;
    public bool PictureShown => card != null && cardGroup.alpha > 0.99f;

    private Camera cam;
    private bool captured;
    private Vector3 homePos, homeLocalPos;
    private Quaternion homeRot, homeLocalRot;
    private RawImage card;
    private CanvasGroup cardGroup;
    private bool cardWanted;
    private readonly System.Collections.Generic.List<Renderer> hiddenViewModel = new System.Collections.Generic.List<Renderer>();
    public bool ViewModelHidden => hiddenViewModel.Count > 0;

    public Transform Focused => focus;
    private Transform focus;
    private CameraPOV pov;
    private float yaw, pitch, yawVel, pitchVel;

    // Навести взгляд на собеседника (null -- не наводить)
    public void Focus(Transform target)
    {
        focus = target;
        if (target == null) return;
        Camera c = FurryEnemy.ViewCamera();
        pov = c != null ? c.GetComponent<CameraPOV>() : null;
        if (c == null) { focus = null; return; }
        Vector3 e = c.transform.eulerAngles;
        yaw = pov != null ? pov.Yaw : e.y;
        pitch = pov != null ? pov.Pitch : Mathf.DeltaAngle(0f, e.x);
        yawVel = pitchVel = 0f;
    }

    // Куда смотреть: на лицо -- верх спрайта НПС (или полтора метра над его ногами)
    public static Vector3 LookPoint(Transform target)
    {
        var npc = target.GetComponent<DialogueNpc>();
        if (npc != null && npc.lookAt != null) return npc.lookAt.position;
        Renderer r = npc != null && npc.sprite != null ? npc.sprite.GetComponentInChildren<Renderer>() : target.GetComponentInChildren<Renderer>();
        if (r != null) { Bounds b = r.bounds; return b.center + Vector3.up * b.extents.y * 0.55f; }
        return target.position + Vector3.up * 1.5f;
    }

    private void Aim(float dt)
    {
        Camera c = FurryEnemy.ViewCamera();
        if (c == null) return;
        Vector3 d = LookPoint(focus) - c.transform.position;
        float flat = new Vector2(d.x, d.z).magnitude;
        if (flat < 0.05f) return;
        float wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        // камера смотрит чуть ниже лица -- лицо выше середины кадра, над плашкой с текстом
        float lower = Mathf.Atan((1f - 2f * focusScreenY) * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        float wantPitch = Mathf.Clamp(-Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg + lower, -focusMaxPitch, focusMaxPitch);
        float step = Mathf.Max(dt, 1e-4f);
        yaw = Mathf.SmoothDampAngle(yaw, wantYaw, ref yawVel, focusTime, Mathf.Infinity, step);
        pitch = Mathf.SmoothDampAngle(pitch, wantPitch, ref pitchVel, focusTime, Mathf.Infinity, step);
        c.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (pov != null)
        {
            pov.Yaw = yaw;
            pov.Pitch = pitch;
            if (pov.orientation != null) pov.orientation.rotation = Quaternion.Euler(0f, yaw, 0f);   // и рыцарь лицом к нему
        }
    }

    // Новая реплика (null -- разговор окончен)
    public void Show(Dialogue.Line line)
    {
        if (line == null) { End(); return; }
        Shot = DialogueCameraShot.Find(line.cameraShot);
        if (!string.IsNullOrEmpty(line.cameraShot) && Shot == null)
            Debug.LogWarning($"[BeerAndDragon] Нет точки камеры «{line.cameraShot}» (DialogueCameraShot) для реплики {line.id}.");
        if (Shot != null && !captured) Capture();
        cardWanted = line.picture != null;
        if (cardWanted)
        {
            if (card == null) Build();
            if (card.texture != line.picture)
            {
                card.texture = line.picture;
                float aspect = line.picture.height > 0 ? (float)line.picture.width / line.picture.height : 0.75f;
                card.rectTransform.sizeDelta = new Vector2(cardHeight * aspect, cardHeight);
            }
        }
    }

    // Разговор закрыт: камера -- сразу к игроку, карточка -- прочь
    public void End()
    {
        Shot = null;
        focus = null;
        cardWanted = false;
        Blend = 0f;
        Release();
        if (cardGroup != null) cardGroup.alpha = 0f;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        if (cardGroup != null)
        {
            cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, cardWanted ? 1f : 0f, dt / Mathf.Max(0.01f, cardTime));
            float a = cardGroup.alpha;
            card.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, a);
            card.rectTransform.localRotation = Quaternion.Euler(0f, 0f, cardTilt * a + (1f - a) * 8f);
        }
        if (focus != null && Shot == null && !captured) Aim(dt);
        if (!captured) return;
        Blend = Mathf.MoveTowards(Blend, Shot != null ? 1f : 0f, dt / Mathf.Max(0.01f, flyTime));
        if (cam == null) { captured = false; return; }
        if (Blend <= 0f && Shot == null) { Release(); return; }
        if (Shot != null)
        {
            float t = Mathf.SmoothStep(0f, 1f, Blend);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(homePos, Shot.transform.position, t),
                                                 Quaternion.Slerp(homeRot, Shot.transform.rotation, t));
            last = Shot.transform;
        }
        else if (last != null)
        {
            float t = Mathf.SmoothStep(0f, 1f, Blend);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(homePos, last.position, t), Quaternion.Slerp(homeRot, last.rotation, t));
        }
    }

    private Transform last;                            // точка, с которой камера возвращается

    private void Capture()
    {
        cam = FurryEnemy.ViewCamera();
        if (cam == null) return;
        Transform t = cam.transform;
        homePos = t.position;
        homeRot = t.rotation;
        homeLocalPos = t.localPosition;
        homeLocalRot = t.localRotation;
        captured = true;
        hiddenViewModel.Clear();
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            if (r.enabled) { r.enabled = false; hiddenViewModel.Add(r); }
    }

    private void Release()
    {
        if (captured && cam != null)
        {
            cam.transform.localPosition = homeLocalPos;
            cam.transform.localRotation = homeLocalRot;
        }
        foreach (Renderer r in hiddenViewModel) if (r != null) r.enabled = true;
        hiddenViewModel.Clear();
        captured = false;
        last = null;
    }

    // Карточка: по центру сверху, над затемнением с текстом; поверх -- ничего не ловит мышью
    private void Build()
    {
        var go = new GameObject("Picture", typeof(RectTransform), typeof(CanvasGroup), typeof(RawImage));
        go.transform.SetParent(transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -40f - cardHeight * 0.5f);
        cardGroup = go.GetComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;
        card = go.GetComponent<RawImage>();
        card.raycastTarget = false;
        Shadow s = go.AddComponent<Shadow>();
        s.effectColor = new Color(0f, 0f, 0f, 0.6f);
        s.effectDistance = new Vector2(8f, -8f);
    }
}
