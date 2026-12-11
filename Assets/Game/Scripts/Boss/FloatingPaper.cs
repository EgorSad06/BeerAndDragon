using System.Collections.Generic;
using UnityEngine;

// Листочки из разбитых книг и стеллажей: вылетают облаком, тормозят и дальше висят в воздухе до конца боя --
// медленно кружат, покачиваются и вертятся (как в невесомости). Чем дольше бой, тем больше их над ареной.
// Один объект ведёт все листки (Burst -- добавить облако). Больше Limit -- самые старые падают и исчезают.
public class FloatingPaper : MonoBehaviour
{
    public const int Limit = 480;

    class Sheet
    {
        public Transform t;
        public Vector3 vel, home, axis;
        public float phase, spin, age, floor, fall;
    }

    static FloatingPaper inst;
    static Material mat;
    readonly List<Sheet> sheets = new List<Sheet>();

    public static int Count => inst != null ? inst.sheets.Count : 0;

    public static void Burst(Vector3 center, int count, float spread)
    {
        if (count <= 0) return;
        if (inst == null) inst = new GameObject("Boss Floating Paper").AddComponent<FloatingPaper>();
        if (mat == null) mat = BossFx.Cutout("BossPaper", PaperTexture());
        for (int i = 0; i < count; i++) inst.Add(center, spread);
    }

    public static void Clear()
    {
        if (inst != null) Destroy(inst.gameObject);
        inst = null;
    }

    private void Add(Vector3 c, float spread)
    {
        if (sheets.Count >= Limit)
        {
            Sheet old = sheets[0];
            sheets.RemoveAt(0);
            if (old.t != null) Destroy(old.t.gameObject);
        }
        Transform t = BossFx.QuadObject("Paper", mat).transform;
        t.SetParent(transform, true);
        t.position = c + Random.insideUnitSphere * spread * 0.4f;
        t.rotation = Random.rotation;
        float s = Random.Range(0.18f, 0.28f);
        t.localScale = new Vector3(s, s * 1.3f, 1f);
        sheets.Add(new Sheet
        {
            t = t,
            vel = Random.insideUnitSphere * 5f * spread + Vector3.up * Random.Range(3f, 7f),
            axis = Random.onUnitSphere,
            phase = Random.Range(0f, 100f),
            spin = Random.Range(40f, 160f) * (Random.value < 0.5f ? -1f : 1f),
            floor = c.y - 1.2f,
        });
    }

    void Update()
    {
        float dt = Time.deltaTime, time = Time.time;
        for (int i = 0; i < sheets.Count; i++)
        {
            Sheet p = sheets[i];
            if (p.t == null) continue;
            p.age += dt;
            Vector3 pos = p.t.position;
            if (p.age < 1.4f)
            {
                // разлёт: тормозит в воздухе, чуть оседает
                pos += p.vel * dt;
                p.vel *= Mathf.Exp(-2.6f * dt);
                p.vel.y -= 1.5f * dt;
                p.home = pos;
            }
            else
            {
                // невесомость: медленно кружит вокруг своей точки
                float ph = p.phase;
                Vector3 wander = new Vector3(Mathf.Sin(time * 0.37f + ph) * 0.9f, Mathf.Sin(time * 0.53f + ph * 1.3f) * 0.45f,
                                             Mathf.Cos(time * 0.29f + ph * 0.7f) * 0.9f);
                p.home += new Vector3(Mathf.Sin(ph + time * 0.05f), 0.15f, Mathf.Cos(ph * 1.7f + time * 0.04f)) * (dt * 0.12f);
                pos = Vector3.Lerp(pos, p.home + wander, dt * 1.2f);
            }
            pos.y = Mathf.Max(pos.y, p.floor + 1.6f);
            p.t.position = pos;
            p.t.rotation = Quaternion.AngleAxis(p.spin * dt, p.axis) * p.t.rotation;
        }
    }

    // Лист бумаги в клеточку: белый, серые строки, загнутый уголок
    static Texture2D PaperTexture()
    {
        return BossFx.Pixels(16, 20, (x, y) =>
        {
            if (x + (19 - y) > 31) return Color.clear;                         // загнутый уголок
            bool line = y % 3 == 1 && x > 1 && x < 14 && y < 17;
            bool edge = x == 0 || x == 15 || y == 0 || y == 19;
            float v = line ? 0.62f : edge ? 0.78f : 0.95f - ((x * 7 + y * 3) % 5) * 0.012f;
            return new Color(v, v * 0.98f, v * 0.9f, 1f);
        });
    }
}
