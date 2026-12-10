using UnityEngine;

// Гость на вечеринке у Арлекино (комната HarlequinParty): картинка-спрайт подпрыгивает в такт и покачивается,
// всегда повёрнута к камере (только вокруг вертикали). Прыгают все в долю песни (часы HarlequinParty),
// а phase -- чтобы соседи качались не одинаково.
public class PartyDancer : MonoBehaviour
{
    public Transform sprite;
    public float phase;
    public float bpm = 128f;
    public float hop = 0.25f;
    public float sway = 10f;

    private Vector3 basePos;
    private bool ready;

    void Awake() => Init();

    private void Init()
    {
        if (ready || sprite == null) return;
        basePos = sprite.localPosition;
        ready = true;
    }

    // Высота прыжка в момент t (0..hop): на каждую долю -- подскок
    public static float Hop(float t, float bpm, float hop) => Mathf.Abs(Mathf.Sin(t * bpm / 60f * Mathf.PI)) * hop;

    void LateUpdate()
    {
        if (sprite == null) return;
        Init();
        HarlequinParty party = HarlequinParty.Current;
        float t = party != null && party.Dancing ? Mathf.Max(0f, party.DanceTime) : Time.time;
        sprite.localPosition = basePos + Vector3.up * Hop(t, bpm, hop);
        float tilt = Mathf.Sin((t + phase) * bpm / 60f * Mathf.PI * 0.5f) * sway;
        Camera cam = FurryEnemy.ViewCamera();
        Vector3 d = cam != null ? sprite.position - cam.transform.position : transform.forward;
        d.y = 0f;
        if (d.sqrMagnitude > 1e-4f) sprite.rotation = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(0f, 0f, tilt);
    }
}
