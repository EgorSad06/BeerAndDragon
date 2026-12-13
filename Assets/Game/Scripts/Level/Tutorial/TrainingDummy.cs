using System;
using UnityEngine;

// Скелет-болванчик из сна-обучения: стоит и терпит. Урон считает (Hits, событие Hit), но не умирает и не дерётся --
// от удара только качается (пружина) и хрустит костями. Show / Hide -- появиться / исчезнуть (пока игрок моргает).
public class TrainingDummy : MonoBehaviour, IDamageable
{
    public Transform model;                   // что качается (модель скелета)
    public AudioClip[] cracks;
    public AudioSource audioSource;

    public int Hits { get; private set; }
    public float LastHitTime { get; private set; } = -100f;
    public event Action<float> Hit;
    public bool Shown => gameObject.activeSelf;

    private float tilt, tiltVel;
    private Vector3 tiltAxis = Vector3.right;
    private Quaternion modelRest = Quaternion.identity;

    void Awake()
    {
        if (model != null) modelRest = model.localRotation;
    }

    public void TakeDamage(float amount)
    {
        if (!gameObject.activeInHierarchy) return;
        Hits++;
        LastHitTime = Time.time;
        // качнуть от игрока
        PlayerHealth p = PlayerReach.Player;
        Vector3 away = p != null ? transform.position - p.transform.position : transform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = transform.forward;
        tiltAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, away.normalized));
        tiltVel += Mathf.Clamp(amount, 10f, 80f) * 6f;
        if (audioSource != null && cracks != null && cracks.Length > 0)
            audioSource.PlayOneShot(cracks[UnityEngine.Random.Range(0, cracks.Length)], 0.8f);
        Hit?.Invoke(amount);
    }

    public void Show(Vector3 at, Vector3 face)
    {
        transform.position = at;
        face.y = 0f;
        if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face.normalized);
        tilt = tiltVel = 0f;
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);

    void Update()
    {
        // пружина: качнулся и вернулся
        tiltVel += (-tilt * 90f - tiltVel * 7f) * Time.deltaTime;
        tilt = Mathf.Clamp(tilt + tiltVel * Time.deltaTime, -35f, 35f);
        if (model != null) model.localRotation = Quaternion.AngleAxis(tilt, tiltAxis) * modelRest;
    }
}
