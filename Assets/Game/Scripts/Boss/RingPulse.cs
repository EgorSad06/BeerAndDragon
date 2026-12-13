using UnityEngine;

// Круг-предупреждение пульсирует
public class RingPulse : MonoBehaviour
{
    private Vector3 baseScale;
    void Start() => baseScale = transform.localScale;
    void Update() => transform.localScale = baseScale * (1f + Mathf.Sin(Time.time * 12f) * 0.05f);
}
