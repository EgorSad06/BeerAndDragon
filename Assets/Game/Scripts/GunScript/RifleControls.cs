using UnityEngine;

// Управление автоматом (АК-47 с Lvl3) поверх Weapon:
//  - прицеливание -- держать aimKey (ПКМ): ствол (aimPivot) едет к центру экрана, камера чуть приближается
//    (PlayerStatusEffects.AimFovScale), разброс и отдача меньше, перекрестие гаснет (GameHUD берёт AimAmount);
//  - стрельба -- Weapon.fireKey (на АК это ЛКМ, ставит Level3Castle);
//  - modeKey (V) -- одиночные / очередь (Weapon.fireMode SemiAuto / Automatic), подпись в ленте сообщений.
//    Пока автомат в руках, V не переключает вид от третьего лица (ThirdPersonCamera смотрит на Current).
[RequireComponent(typeof(Weapon))]
public class RifleControls : MonoBehaviour
{
    public KeyCode aimKey = KeyCode.Mouse1;
    public KeyCode modeKey = KeyCode.V;
    public Transform aimPivot;                  // между корнем оружия и Kick: его двигает прицеливание
    public Vector3 aimOffset = new Vector3(-0.2f, 0.16f, -0.06f);   // куда сдвинуть, чтобы прицел встал по центру
    public float aimSpeed = 9f;
    [Range(0.4f, 1f)] public float aimFovScale = 0.72f;
    [Range(0f, 1f)] public float aimSpread = 0.2f;   // доля разброса при прицеливании
    [Range(0f, 1f)] public float aimRecoil = 0.6f;

    public static RifleControls Current { get; private set; }
    public static float AimAmount => Current != null ? Current.aim : 0f;
    public bool Automatic => weapon != null && weapon.fireMode == Weapon.FireMode.Automatic;

    private Weapon weapon;
    private Vector3 pivotHome;
    private float baseSpread, baseMaxSpread, baseKick, aim;

    void Awake()
    {
        weapon = GetComponent<Weapon>();
        baseSpread = weapon.baseSpreadAngle;
        baseMaxSpread = weapon.maxSpreadAngle;
        baseKick = weapon.recoilKickPitch;
        if (aimPivot != null) pivotHome = aimPivot.localPosition;
    }

    void OnEnable() => Current = this;

    void OnDisable()
    {
        if (Current == this) Current = null;
        aim = 0f;
        ForceAim = false;
        Apply();
    }

    void Update()
    {
        bool free = !PlayerInputLock.Locked && !ItemWheel.IsOpen && Time.timeScale > 0f;
        if (free && Input.GetKeyDown(KeyBindings.Map(modeKey))) ToggleMode();
        bool held = ForceAim || (free && Input.GetKey(KeyBindings.Map(aimKey)));
        aim = Mathf.MoveTowards(aim, held ? 1f : 0f, Time.deltaTime * aimSpeed);
        Apply();
    }

    public void ToggleMode()
    {
        weapon.fireMode = Automatic ? Weapon.FireMode.SemiAuto : Weapon.FireMode.Automatic;
        HudMessages.Post(Automatic ? "АК: очередь" : "АК: одиночные");
    }

    // Для проверок: держать прицел без мыши (плавно, как с кнопкой) / сразу поставить
    public bool ForceAim { get; set; }

    public void SetAim(float amount)
    {
        aim = Mathf.Clamp01(amount);
        Apply();
    }

    private void Apply()
    {
        float k = Mathf.SmoothStep(0f, 1f, aim);
        if (aimPivot != null) aimPivot.localPosition = pivotHome + aimOffset * k;
        if (weapon != null)
        {
            weapon.baseSpreadAngle = baseSpread * Mathf.Lerp(1f, aimSpread, k);
            weapon.maxSpreadAngle = baseMaxSpread * Mathf.Lerp(1f, aimSpread * 2f, k);
            weapon.recoilKickPitch = baseKick * Mathf.Lerp(1f, aimRecoil, k);
        }
        PlayerStatusEffects.AimFovScale = Mathf.Lerp(1f, aimFovScale, k);
    }
}
