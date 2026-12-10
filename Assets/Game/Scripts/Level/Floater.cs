using UnityEngine;

// Медленно парит и вращается (листы бумаги в темноте второго уровня и прочие «сонные» предметы)
public class Floater : MonoBehaviour
{
    public float bob = 0.25f;                 // м вверх-вниз
    public float bobSpeed = 0.5f;
    public Vector3 spin = new Vector3(6f, 14f, 4f);   // градусов в секунду
    public float phase;

    private Vector3 basePos;

    void Start() => basePos = transform.localPosition;

    void Update()
    {
        transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * bobSpeed + phase) * bob;
        transform.Rotate(spin * Time.deltaTime, Space.Self);
    }
}
