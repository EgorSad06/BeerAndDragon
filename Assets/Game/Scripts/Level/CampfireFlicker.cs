using UnityEngine;

// Свет костра (Lvl3, лагерь артиллеристов): яркость и чуть-чуть положение света дрожат по шуму, как от пламени.
[RequireComponent(typeof(Light))]
public class CampfireFlicker : MonoBehaviour
{
    public float baseIntensity = 2.2f;
    public float amount = 0.6f;          // доля дрожания
    public float speed = 7f;

    private Light lamp;
    private Vector3 home;
    private float seed;

    void Awake()
    {
        lamp = GetComponent<Light>();
        home = transform.localPosition;
        seed = Random.value * 100f;
    }

    void Update()
    {
        float t = Time.time * speed + seed;
        float n = Mathf.PerlinNoise(t, seed) * 0.7f + Mathf.PerlinNoise(t * 2.3f, seed + 9f) * 0.3f;
        lamp.intensity = baseIntensity * (1f - amount * 0.5f + amount * n);
        transform.localPosition = home + new Vector3(Mathf.PerlinNoise(t * 0.5f, 3f) - 0.5f, 0f, Mathf.PerlinNoise(5f, t * 0.5f) - 0.5f) * 0.08f;
    }
}
