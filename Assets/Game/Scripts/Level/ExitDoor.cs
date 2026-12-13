using UnityEngine;

// Дверь на другой уровень. Игрок рядом и смотрит на неё -- подсказка; E:
//  - есть ключ keyId -- створка (hinge) распахивается, через openTime загружается сцена targetScene;
//  - нет ключа -- «Заперто. Нужен ключ.» в HUD (lockedPrompt пустой -- дверь без ключа молчит).
// Сцена должна быть в Build Settings (её туда добавляет Tools > BeerAndDragon > Key, Exit Door & Level 2).
public class ExitDoor : MonoBehaviour
{
    public string keyId = "lvl1_exit";
    public string targetScene = "Lvl2_Corridor";
    public Transform hinge;
    public float openAngle = -100f;
    public float openTime = 1.1f;
    public float useDistance = 3.5f;
    public KeyCode useKey = KeyCode.E;
    [Tooltip("Подсказка без ключа; пусто -- без ключа дверь молчит (ни подсказки, ни «Заперто»)")]
    public string lockedPrompt = "[E] Дверь заперта";
    public AudioClip openSound;

    public bool Opening { get; private set; }

    private float openedAt, lastLockedMsg = -10f;
    private Quaternion closedRot;

    void Awake()
    {
        if (hinge != null) closedRot = hinge.localRotation;
    }

    void Update()
    {
        if (Opening)
        {
            float t = Mathf.Clamp01((Time.time - openedAt) / (openTime * 0.7f));
            if (hinge != null) hinge.localRotation = closedRot * Quaternion.Euler(0f, openAngle * t * t * (3f - 2f * t), 0f);
            if (Time.time - openedAt >= openTime) LoadTarget();
            return;
        }
        Vector3 center = transform.position + Vector3.up * 1.5f;
        if (!PlayerReach.CanReach(center, useDistance)) return;
        bool hasKey = QuestKeys.Has(keyId);
        if (!hasKey && string.IsNullOrEmpty(lockedPrompt)) return;
        DialogueBox.Get().RequestPrompt(hasKey ? "[E] Открыть дверь" : lockedPrompt);
        if (Input.GetKeyDown(KeyBindings.Map(useKey))) Use();
    }

    public void Use()
    {
        if (Opening) return;
        if (!QuestKeys.Has(keyId))
        {
            if (Time.unscaledTime - lastLockedMsg > 1f) HudMessages.Post("Заперто. Нужен ключ.");
            lastLockedMsg = Time.unscaledTime;
            return;
        }
        Opening = true;
        openedAt = Time.time;
        PlayerInputLock.Locked = true;
        if (openSound != null) AudioSource.PlayClipAtPoint(openSound, transform.position);
    }

    private void LoadTarget()
    {
        enabled = false;
        PlayerInputLock.Locked = false;
        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError($"[BeerAndDragon] Сцена «{targetScene}» не добавлена в Build Settings -- Tools > BeerAndDragon > Key, Exit Door & Level 2.");
            HudMessages.Post($"Уровень «{targetScene}» ещё не готов");
            return;
        }
        LoadingScreen.Load(targetScene);
    }
}
