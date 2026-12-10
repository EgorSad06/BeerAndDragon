using System.Collections.Generic;
using UnityEngine;

// Предмет на арене Свинтуса, который тот сносит на бегу: стеллаж, стол с лампой, витрина, глобус, стопка книг.
// Break(): в точке -- взрыв, целый вид (visual) пропадает, разлетаются обломки (кубики цветов предмета) и книги,
// а на месте остаётся сломанный вид (wreck: погнутый торшер, разбитая витрина, перевёрнутый стол...) -- он
// «оседает» из облака взрыва и остаётся до конца боя, под ним -- подпалина, над ним парят листочки (papers),
// иногда ещё догорает огонёк (fireChance). Книги и часть обломков остаются лежать на полу (Debris).
// Без visual (например, край стеллажа) -- из полок вылетают книги и листы, wreck -- пустые полки.
public class Breakable : MonoBehaviour
{
    public Transform visual;                     // целый предмет (детей прячем)
    public float radius = 1.6f;                  // Свинтус ближе (по горизонтали) -- предмет сломан
    public int chunks = 10;
    public Color[] colors = { new Color(0.4f, 0.26f, 0.14f) };
    public bool books;                           // летят ещё и книги
    public float explosionSize = 4f;
    public Transform wreck;                      // сломанный вид (выключен до Break)
    public int papers;                           // сколько листочков взлетит
    [Range(0f, 1f)] public float fireChance = 0.35f;
    public float effectHeight = 1.4f;            // без visual: центр облака над точкой

    public static readonly List<Breakable> All = new List<Breakable>();
    public bool Broken { get; private set; }
    public static int BrokenCount { get; private set; }

    private float settle = -1f;
    private Vector3 wreckPos;
    private Quaternion wreckRot;

    static readonly Color[] BookColors =
    {
        new Color(0.47f, 0.11f, 0.09f), new Color(0.15f, 0.23f, 0.16f), new Color(0.11f, 0.16f, 0.27f),
        new Color(0.59f, 0.47f, 0.27f), new Color(0.82f, 0.77f, 0.63f), new Color(0.2f, 0.13f, 0.09f),
    };
    static Material debrisMat;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Break(Vector3 from)
    {
        if (Broken) return;
        Broken = true;
        BrokenCount++;
        Vector3 c = visual != null ? Center(visual) : transform.position + Vector3.up * effectHeight;
        if (visual != null) visual.gameObject.SetActive(false);
        foreach (Collider col in GetComponents<Collider>()) col.enabled = false;
        BossExplosion.Spawn(new Vector3(c.x, transform.position.y, c.z), explosionSize);
        Scorch.Place(new Vector3(c.x, transform.position.y, c.z), explosionSize * 0.55f);
        if (wreck != null)
        {
            wreck.gameObject.SetActive(true);
            wreckPos = wreck.localPosition;
            wreckRot = wreck.localRotation;
            settle = 0f;
            Settle(0f);
        }
        FloatingPaper.Burst(c + Vector3.up * 0.5f, papers, 1f);
        if (Random.value < fireChance) WreckFire.Ignite(new Vector3(c.x, transform.position.y, c.z), Random.Range(0.9f, 1.5f), Random.Range(20f, 40f));
        var rng = new System.Random(GetInstanceID());
        Vector3 push = c - from;
        push.y = 0f;
        push = push.sqrMagnitude > 0.01f ? push.normalized : Vector3.forward;
        int total = chunks + (books ? chunks : 0);
        for (int i = 0; i < total; i++)
        {
            bool book = i >= chunks;
            Color col = book ? BookColors[rng.Next(BookColors.Length)] : colors[rng.Next(colors.Length)];
            Vector3 size = book ? new Vector3(0.16f, 0.24f, 0.05f) : Vector3.one * (0.15f + (float)rng.NextDouble() * 0.35f);
            Vector3 p = c + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble() - 0.5f);
            Vector3 v = (push * (4f + (float)rng.NextDouble() * 6f) + Random.insideUnitSphere * 3f) + Vector3.up * (3f + (float)rng.NextDouble() * 5f);
            Debris.Spawn(p, size, col, v, DebrisMaterial(), book || rng.NextDouble() < 0.4);
        }
    }

    void Update()
    {
        if (settle < 0f) return;
        settle += Time.deltaTime;
        Settle(settle);
        if (settle >= 0.45f) settle = -1f;
    }

    // Сломанный вид «падает» на место: сверху, с перекосом, с отскоком
    private void Settle(float t)
    {
        float k = Mathf.Clamp01(t / 0.45f);
        float drop = (1f - k) * (1f - k) * 0.8f - Mathf.Sin(k * Mathf.PI) * 0.06f;
        wreck.localPosition = wreckPos + Vector3.up * drop;
        wreck.localRotation = wreckRot * Quaternion.Euler((1f - k) * 14f, 0f, (1f - k) * -9f);
    }

    public static void ResetCount() => BrokenCount = 0;

    static Vector3 Center(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return t.position;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b.center;
    }

    public static Material DebrisMaterial()
    {
        if (debrisMat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            debrisMat = new Material(s != null ? s : Shader.Find("Standard")) { name = "BossDebris", enableInstancing = true };
        }
        return debrisMat;
    }
}
