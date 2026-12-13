using System.Collections.Generic;
using UnityEngine;

// Толпа скелетов-спрайтов (Lvl3_Bridge): плоские «скриншоты» скелетов (Level3Tool.BakeCrowdSprites), повёрнутые к камере
// и чуть покачивающиеся. Места -- в координатах самой толпы (двигаешь объект -- идёт вся толпа).
//   за армией на записи FPV-дрона -- всегда огромная армия, сколько бы настоящих ни накрыло (Show с записью, Blast);
//   heap > 0 -- «гора скелетов»: к середине площадки лезут друг на друга (у ворот замка);
//   running -- бегут (часто подпрыгивают, без покачивания) -- орда за армией в погоне;
//   Arrange -- расставить заново в другой площадке (мир), Drop -- мост под ними взорван: падают в пропасть.
public class SpriteCrowd : MonoBehaviour
{
    public Material[] looks = new Material[0];      // спрайты скелетов (cutout, без отбора граней)
    public float aspect = 0.5f;                      // ширина/высота спрайта
    public float height = 2.1f;                      // рост спрайта (м)
    public Vector3 areaMin, areaMax;                 // где стоят (мир, при сборке): по X -- вдоль моста, по Z -- поперёк
    public int count = 150;
    public float gap = 0.8f;                         // не ближе друг к другу
    public float heap;                               // высота «горы» в середине площадки (м), 0 -- ровно
    public bool running;                             // бегут

    public bool Visible { get; private set; }
    public int Count => people.Count;
    public int Standing
    {
        get
        {
            int n = 0;
            foreach (Person p in people) if (p.go.activeSelf && p.flying < 0f) n++;
            return n;
        }
    }

    private class Person
    {
        public GameObject go;
        public Vector3 home, velocity, spin;
        public float phase, flying = -1f, life = 1.6f;
        public bool used = true;                      // есть место в площадке (Arrange)
    }

    private readonly List<Person> people = new List<Person>();
    private Mesh quad;

    void Awake()
    {
        Build();
        if (!Visible) gameObject.SetActive(false);          // при загрузке сцены -- спрятана до первой записи
    }

    private void Build()
    {
        if (people.Count > 0 || looks == null || looks.Length == 0) return;
        quad = new Mesh { name = "CrowdQuad" };                // низ спрайта -- у ног (точка опоры -- снизу)
        float w = height * aspect * 0.5f;
        quad.vertices = new[] { new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(-w, height, 0f), new Vector3(w, height, 0f) };
        quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateNormals();
        quad.RecalculateBounds();
        var rnd = new System.Random(4242);
        List<Vector3> spots = Spots(areaMin, areaMax, rnd);
        for (int i = 0; i < spots.Count; i++)
        {
            var go = new GameObject("CrowdSkeleton");
            go.transform.SetParent(transform, true);
            go.transform.position = spots[i];
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.08f, (float)rnd.NextDouble());
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = looks[rnd.Next(looks.Length)];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            people.Add(new Person { go = go, home = transform.InverseTransformPoint(spots[i]), phase = (float)rnd.NextDouble() * 10f });
        }
    }

    // места в площадке (мир): не ближе gap; heap -- к середине выше (лезут друг на друга)
    private List<Vector3> Spots(Vector3 min, Vector3 max, System.Random rnd)
    {
        var spots = new List<Vector3>();
        float g = heap > 0f ? gap * 0.6f : gap;             // в горе -- теснее (стоят друг на друге)
        for (int tries = 0; tries < count * 40 && spots.Count < count; tries++)
        {
            float u = (float)rnd.NextDouble(), v = (float)rnd.NextDouble();
            var p = new Vector3(Mathf.Lerp(min.x, max.x, u), min.y, Mathf.Lerp(min.z, max.z, v));
            if (heap > 0f)
            {
                float r = new Vector2(u * 2f - 1f, v * 2f - 1f).magnitude;
                float h = heap * Mathf.Clamp01(1f - r * r);
                p.y += h * (0.75f + 0.25f * (float)rnd.NextDouble());
            }
            if (spots.Exists(o => (o - p).sqrMagnitude < g * g)) continue;
            spots.Add(p);
        }
        return spots;
    }

    // Расставить заново в другой площадке (мир) -- например, за строем армии, где он встал
    public void Arrange(Vector3 min, Vector3 max)
    {
        Build();
        areaMin = min;
        areaMax = max;
        List<Vector3> spots = Spots(min, max, new System.Random(777));
        for (int i = 0; i < people.Count; i++)
        {
            Person p = people[i];
            bool has = i < spots.Count;
            p.flying = -1f;
            p.used = has;
            if (has) p.home = transform.InverseTransformPoint(spots[i]);
            p.go.SetActive(has);
            if (has) p.go.transform.position = transform.TransformPoint(p.home);
        }
    }

    // Мост под ними взорван (по X от x0 до x1, мир): падают в пропасть, кувыркаясь. Ответ -- сколько.
    public int Drop(float x0, float x1)
    {
        int n = 0;
        foreach (Person p in people)
        {
            if (!p.go.activeSelf || p.flying >= 0f) continue;
            float x = transform.TransformPoint(p.home).x;
            if (x < x0 || x > x1) continue;
            p.velocity = new Vector3(Random.Range(-2f, 2f), Random.Range(1f, 5f), Random.Range(-3f, 3f));
            p.spin = new Vector3(Random.Range(-200f, 200f), 0f, Random.Range(-300f, 300f));
            p.flying = 0f;
            p.life = 7f;
            n++;
        }
        return n;
    }

    // Включить/выключить вместе с записью дрона; включили -- все снова стоят на местах
    public void Show(bool on)
    {
        Build();
        Visible = on;
        if (on)
            foreach (Person p in people)
            {
                if (!p.used) continue;
                p.flying = -1f;
                p.life = 1.6f;
                p.go.SetActive(true);
                p.go.transform.position = transform.TransformPoint(p.home);
            }
        gameObject.SetActive(on);
    }

    // Снаряд лёг в point: кто ближе radius -- разлетаются (вверх и в стороны, кувыркаясь) и пропадают. Ответ -- сколько.
    public int Blast(Vector3 point, float radius)
    {
        int n = 0;
        foreach (Person p in people)
        {
            if (!p.go.activeSelf || p.flying >= 0f) continue;
            Vector3 d = transform.TransformPoint(p.home) - point;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            Vector2 c = Random.insideUnitCircle.normalized;
            Vector3 away = d.sqrMagnitude > 0.01f ? d.normalized : new Vector3(c.x, 0f, c.y);
            p.velocity = away * Random.Range(6f, 12f) + Vector3.up * Random.Range(7f, 13f);
            p.spin = new Vector3(Random.Range(-500f, 500f), 0f, Random.Range(-700f, 700f));
            p.flying = 0f;
            p.life = 1.6f;
            n++;
        }
        return n;
    }

    void LateUpdate()
    {
        if (!Visible) return;
        DroneFeed feed = DroneFeed.Instance;
        Camera cam = feed != null && feed.Showing ? feed.Cam : FurryEnemy.ViewCamera();
        float dt = Time.deltaTime, t = Time.time;
        foreach (Person p in people)
        {
            if (!p.go.activeSelf) continue;
            Transform tr = p.go.transform;
            if (p.flying >= 0f)                               // разлетается
            {
                p.flying += dt;
                p.velocity += Physics.gravity * dt;
                tr.position += p.velocity * dt;
                tr.rotation *= Quaternion.Euler(p.spin * dt);
                if (p.flying > p.life) p.go.SetActive(false);
                continue;
            }
            Vector3 look = cam != null ? Vector3.ProjectOnPlane(tr.position - cam.transform.position, Vector3.up) : Vector3.right;
            float sway = running ? Mathf.Sin(t * 9f + p.phase) * 7f : Mathf.Sin(t * 2.1f + p.phase) * 4f;   // бегут / переминаются
            if (look.sqrMagnitude > 0.0001f) tr.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(0f, 0f, sway);
            float bob = running ? Mathf.Abs(Mathf.Sin(t * 11f + p.phase)) * 0.28f : Mathf.Abs(Mathf.Sin(t * 3.3f + p.phase)) * (heap > 0f ? 0.15f : 0.06f);
            tr.position = transform.TransformPoint(p.home) + Vector3.up * bob;
        }
    }

    void OnDestroy()
    {
        if (quad != null) Destroy(quad);
    }
}
