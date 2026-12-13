using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Огонь на полу: упал огненный шар / метеор Вендиго (WendigoFight.LeaveFire). Несколько языков пламени -- картинка
// по кадрам (fire_sheet.png, 4x4, tools/sprites/lvl3_boss_fx.py), всегда лицом к камере, свет мерцает.
// Игрок стоит в огне (а не перепрыгивает его) -- урон каждые 0.25 с; через life секунд огонь гаснет и пропадает.
public class FirePatch : MonoBehaviour
{
    public const int Columns = 4, Frames = 16;
    public const float Fps = 18f, Tick = 0.25f;

    public static readonly List<FirePatch> Live = new List<FirePatch>();

    public float radius = 1.8f, dps = 12f, life = 4f;
    public float Age { get; private set; }
    public float Dealt { get; private set; }     // сколько урона уже нанёс (для проверки)

    private readonly List<Transform> flames = new List<Transform>();
    private readonly List<Renderer> views = new List<Renderer>();
    private readonly List<float> starts = new List<float>();
    private readonly List<Vector3> sizes = new List<Vector3>();
    private MaterialPropertyBlock block;
    private Light glow;
    private float tick;

    void OnEnable() => Live.Add(this);
    void OnDisable() => Live.Remove(this);

    public static FirePatch Spawn(Vector3 at, Material sheet, float radius, float dps, float life)
    {
        var go = new GameObject("FirePatch");
        go.transform.position = at;
        var f = go.AddComponent<FirePatch>();
        f.radius = radius;
        f.dps = dps;
        f.life = life;
        f.block = new MaterialPropertyBlock();
        int n = 6;
        for (int i = 0; i < n; i++)
        {
            Vector2 o = i == 0 ? Vector2.zero : Random.insideUnitCircle.normalized * radius * Random.Range(0.35f, 0.8f);
            float h = (i == 0 ? 2.2f : Random.Range(1.2f, 1.8f)) * radius / 1.8f;
            var q = BossFx.QuadObject("Flame", sheet);
            q.transform.SetParent(go.transform, false);
            q.transform.localPosition = new Vector3(o.x, h * 0.5f - 0.05f, o.y);
            Vector3 size = new Vector3(h * 0.8f, h, 1f);
            q.transform.localScale = size;
            f.flames.Add(q.transform);
            f.views.Add(q.GetComponent<Renderer>());
            f.starts.Add(Random.Range(0f, Frames));
            f.sizes.Add(size);
        }
        f.glow = new GameObject("Glow").AddComponent<Light>();
        f.glow.transform.SetParent(go.transform, false);
        f.glow.transform.localPosition = Vector3.up * 1f;
        f.glow.type = LightType.Point;
        f.glow.color = new Color(1f, 0.5f, 0.15f);
        f.glow.range = radius * 4f;
        f.glow.shadows = LightShadows.None;
        return f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Age += dt;
        if (Age >= life) { Destroy(gameObject); return; }
        float grow = Mathf.Clamp01(Age / 0.25f) * Mathf.Clamp01((life - Age) / 0.6f);
        Camera cam = FurryEnemy.ViewCamera();
        for (int i = 0; i < flames.Count; i++)
        {
            Transform t = flames[i];
            Vector3 s = sizes[i];
            t.localScale = new Vector3(s.x, s.y * grow, 1f);
            t.localPosition = new Vector3(t.localPosition.x, s.y * grow * 0.5f - 0.05f, t.localPosition.z);
            if (cam != null)
            {
                Vector3 d = t.position - cam.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(d);
            }
            int frame = (int)(starts[i] + Age * Fps) % Frames;
            int col = frame % Columns, row = frame / Columns;
            block.SetVector("_BaseMap_ST", new Vector4(1f / Columns, 1f / Columns, col / (float)Columns, (Columns - 1 - row) / (float)Columns));
            views[i].SetPropertyBlock(block);
        }
        if (glow != null) glow.intensity = (2.5f + Mathf.PerlinNoise(Time.time * 9f, transform.position.x) * 2f) * grow;

        tick -= dt;
        PlayerHealth p = PlayerReach.Player;
        if (tick > 0f || p == null || p.IsDead) return;
        tick = Tick;
        Vector3 pos = p.transform.root.position;
        Vector2 flat = new Vector2(pos.x - transform.position.x, pos.z - transform.position.z);
        WendigoFight fight = WendigoFight.Current;
        float feet = fight != null ? fight.FeetAboveFloor : 0f;
        if (flat.magnitude < radius && feet < 1.2f)
        {
            p.TakeDamage(dps * Tick);
            Dealt += dps * Tick;
        }
    }

    public static void ClearAll()
    {
        foreach (FirePatch f in Live.ToArray()) if (f != null) Destroy(f.gameObject);
    }
}
