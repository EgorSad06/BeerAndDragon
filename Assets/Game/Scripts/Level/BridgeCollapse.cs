using System.Collections.Generic;
using UnityEngine;

// Мост рушится (Lvl3_Bridge, после победы батареи): куски настила, парапеты, фонари, арки -- pieces (собраны
// Level3Tool) -- по Blast(x0, x1) отваливаются и, кувыркаясь, падают в пропасть. Опоры-столбы остаются стоять.
// Instant -- сразу «рухнувший» мост (перезапуск сцены после победы).
public class BridgeCollapse : MonoBehaviour
{
    public Transform[] pieces = new Transform[0];
    public float bottomY = -150f;                  // ниже -- кусок пропадает

    public int Fallen { get; private set; }        // сколько кусков уже отвалилось
    public int Total => pieces != null ? pieces.Length : 0;

    private class Fall
    {
        public Transform t;
        public Vector3 velocity, spin;
    }
    private readonly List<Fall> falling = new List<Fall>();
    private readonly HashSet<Transform> gone = new HashSet<Transform>();

    // Взорвать кусок моста по X от x0 до x1: всё, что там, -- вниз. Ответ -- сколько кусков.
    public int Blast(float x0, float x1, Vector3 from)
    {
        int n = 0;
        foreach (Transform t in pieces)
        {
            if (t == null || gone.Contains(t)) continue;
            float x = t.position.x;
            if (x < x0 || x > x1) continue;
            gone.Add(t);
            foreach (Collider c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
            Vector3 away = t.position - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            falling.Add(new Fall
            {
                t = t,
                velocity = away * Random.Range(1f, 5f) + Vector3.up * Random.Range(2f, 9f),
                spin = new Vector3(Random.Range(-70f, 70f), Random.Range(-30f, 30f), Random.Range(-70f, 70f)),
            });
            n++;
        }
        Fallen += n;
        return n;
    }

    // Мост уже рухнул (перезапуск после победы): кусков нет
    public void Instant()
    {
        foreach (Transform t in pieces)
        {
            if (t == null || gone.Contains(t)) continue;
            gone.Add(t);
            t.gameObject.SetActive(false);
            Fallen++;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            Fall f = falling[i];
            if (f.t == null) { falling.RemoveAt(i); continue; }
            f.velocity += Physics.gravity * dt;
            f.t.position += f.velocity * dt;
            f.t.rotation = Quaternion.Euler(f.spin * dt) * f.t.rotation;
            if (f.t.position.y < bottomY)
            {
                f.t.gameObject.SetActive(false);
                falling.RemoveAt(i);
            }
        }
    }
}
