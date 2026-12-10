using UnityEngine;

// Лампа, которая барахлит: свет и светящийся плафон гаснут и вспыхивают.
//  - Flicker -- в основном горит, иногда серия быстрых провалов (как дохнущий стартер);
//  - Dying   -- в основном не горит, изредка коротко вспыхивает с треском.
// Ритм у каждой лампы свой (seed), чтобы коридор не мигал хором.
public class FlickerLamp : MonoBehaviour
{
    public enum Mode { Flicker, Dying }

    public Mode mode = Mode.Flicker;
    public Light lamp;
    public Renderer[] shades;              // плафоны: их свечение (_EmissionColor) гаснет вместе со светом
    public Color emission = new Color(1f, 0.85f, 0.6f) * 2f;
    public int seed;

    public bool IsOn { get; private set; } = true;

    private float baseIntensity, next;
    private int burst;
    private System.Random rng;
    private MaterialPropertyBlock mpb;

    void Awake()
    {
        rng = new System.Random(seed != 0 ? seed : GetInstanceID());
        if (lamp != null) baseIntensity = lamp.intensity;
        mpb = new MaterialPropertyBlock();
        Set(mode == Mode.Flicker);
        next = Time.time + R(0.2f, 2f);
    }

    float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    void Update()
    {
        if (Time.time < next) return;
        if (mode == Mode.Flicker)
        {
            if (burst > 0) { burst--; Set(!IsOn); next = Time.time + R(0.03f, 0.12f); }
            else if (!IsOn) { Set(true); next = Time.time + R(0.8f, 4f); }
            else { burst = rng.Next(3, 9); Set(false); next = Time.time + R(0.03f, 0.1f); }
        }
        else
        {
            if (burst > 0) { burst--; Set(!IsOn); next = Time.time + R(0.02f, 0.08f); }
            else if (IsOn) { Set(false); next = Time.time + R(1.5f, 5f); }
            else { burst = rng.Next(2, 6); Set(true); next = Time.time + R(0.04f, 0.15f); }
        }
    }

    public void Set(bool on)
    {
        IsOn = on;
        if (lamp != null) lamp.intensity = on ? baseIntensity * R(0.85f, 1.1f) : 0f;
        if (shades == null) return;
        foreach (Renderer r in shades)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_EmissionColor", on ? emission : Color.black);
            r.SetPropertyBlock(mpb);
        }
    }
}
