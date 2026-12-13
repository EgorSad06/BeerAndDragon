using System.Collections;
using UnityEngine;

// Соседняя пушка ларперов: пока идёт мини-игра (firing), стреляет раз в несколько секунд -- пламя, дым, грохот.
public class LarpGun : MonoBehaviour
{
    public Transform muzzle;
    public AudioClip fireSound;
    public LarpArtillery game;
    public Vector2 every = new Vector2(6f, 12f);
    public bool firing;
    public float nearShake = 0.35f, nearShakeDistance = 35f;

    public int Shots { get; private set; }

    private AudioSource source;
    private float next;
    private Vector3 home;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 1f;
        source.minDistance = 6f;
        source.maxDistance = 120f;
        home = transform.localPosition;
        next = Time.time + UnityEngine.Random.Range(1f, every.y);
    }

    void Update()
    {
        if (!firing || game == null || Time.time < next) return;
        next = Time.time + UnityEngine.Random.Range(every.x, every.y);
        Shots++;
        game.Shot(muzzle != null ? muzzle.position : transform.position + Vector3.up, fireSound, source);
        // соседняя пушка рядом -- камеру тоже встряхивает (чем ближе, тем сильнее)
        PlayerHealth p = PlayerReach.Player;
        if (p != null)
        {
            float d = Vector3.Distance(p.transform.root.position, transform.position);
            if (d < nearShakeDistance) CameraBob.Shake(nearShake * (1f - d / nearShakeDistance));
        }
        StartCoroutine(Kick());
    }

    private IEnumerator Kick()
    {
        Vector3 back = home - (transform.parent != null ? transform.parent.InverseTransformDirection(transform.forward) : transform.forward) * 0.45f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            float k = t < 0.1f ? t / 0.1f : 1f - (t - 0.1f) / 0.9f;
            transform.localPosition = Vector3.Lerp(home, back, Mathf.Clamp01(k));
            yield return null;
        }
        transform.localPosition = home;
    }
}
