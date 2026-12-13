using UnityEngine;

// Мерцание огня ракеты: язык пламени (plume) дёргается по длине и толщине, ядро чуть «дышит»
public class FlameFlicker : MonoBehaviour
{
    public Transform plume;
    private float seed;
    private Vector3 baseScale;

    void Start()
    {
        seed = Random.value * 100f;
        baseScale = transform.localScale;
    }

    void Update()
    {
        float t = Time.time * 18f + seed;
        float n = Mathf.PerlinNoise(t, seed) - 0.5f;
        transform.localScale = baseScale * (1f + n * 0.25f);
        if (plume != null) plume.localScale = new Vector3(1f + n * 0.3f, 1f + n * 0.3f, 1f + (Mathf.PerlinNoise(seed, t) - 0.5f) * 0.6f);
    }
}
