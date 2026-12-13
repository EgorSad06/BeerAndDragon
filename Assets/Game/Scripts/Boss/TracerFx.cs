using UnityEngine;

// Трассер пули (пулемёт вертолёта): светящийся отрезок летит от ствола к точке попадания и гаснет
public class TracerFx : MonoBehaviour
{
    public const float Speed = 260f, Length = 6f;

    private Vector3 from, to;
    private float t, total;
    private LineRenderer line;

    public static void Spawn(Vector3 from, Vector3 to, Material m)
    {
        var go = new GameObject("Tracer");
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = m;
        line.positionCount = 2;
        line.startWidth = 0.09f;
        line.endWidth = 0.04f;
        line.startColor = new Color(1f, 0.85f, 0.4f, 1f);
        line.endColor = new Color(1f, 0.55f, 0.15f, 0.4f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        var f = go.AddComponent<TracerFx>();
        f.from = from;
        f.to = to;
        f.line = line;
        f.total = Vector3.Distance(from, to);
        f.Apply();
    }

    void Update()
    {
        t += Time.deltaTime * Speed;
        if (t - Length > total) { Destroy(gameObject); return; }
        Apply();
    }

    private void Apply()
    {
        Vector3 d = total > 0.01f ? (to - from) / total : Vector3.forward;
        line.SetPosition(0, from + d * Mathf.Clamp(t, 0f, total));
        line.SetPosition(1, from + d * Mathf.Clamp(t - Length, 0f, total));
    }
}
