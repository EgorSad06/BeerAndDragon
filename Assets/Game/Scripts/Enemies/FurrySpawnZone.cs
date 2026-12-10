using System.Collections.Generic;
using UnityEngine;

// Зона появления фурри -- как SkeletonSpawnZone: круг радиуса radius вокруг объекта (виден только в редакторе),
// в нём один раз появляются count фурри в случайных точках круга -- на земле (луч сверху вниз, без луча --
// по высоте Terrain), не ближе minSpacing друг к другу.
// Когда: при старте сцены или когда игрок подошёл к кругу ближе triggerDistance.
// Создать: GameObject > BeerAndDragon > Furry Spawn Zone; радиус -- полем или маркером на круге в сцене.
// На уровне «Лес» (Lvl1) зоны ставит Tools > BeerAndDragon > Place Furry Zones In Level.
public class FurrySpawnZone : MonoBehaviour
{
    public enum When { OnStart, PlayerNear }

    [Min(0.5f)] public float radius = 8f;
    [Min(0)] public int count = 4;

    [Header("Когда появляются")]
    public When spawnWhen = When.PlayerNear;
    [Tooltip("Для PlayerNear: игрок ближе этого к краю круга")]
    public float triggerDistance = 15f;

    [Header("Расстановка")]
    public float minSpacing = 1.5f;
    [Tooltip("0 -- каждый раз по-разному")]
    public int seed = 0;
    public LayerMask groundMask = ~0;

    [Header("Префаб (подставляется сам)")]
    public GameObject furryPrefab;

    private readonly List<GameObject> spawned = new List<GameObject>();
    private bool done;
    private PlayerHealth player;
    private float nextLook;

    public bool HasSpawned => done;
    public IReadOnlyList<GameObject> Spawned => spawned;

    // Все появившиеся фурри мертвы (или удалены)
    public bool Cleared
    {
        get
        {
            if (!done) return false;
            foreach (GameObject f in spawned)
                if (f != null && !f.GetComponent<FurryEnemy>().IsDead) return false;
            return true;
        }
    }

    void Start()
    {
        if (spawnWhen == When.OnStart) Spawn();
    }

    void Update()
    {
        if (done || spawnWhen != When.PlayerNear) return;
        if (player == null && !LookForPlayer()) return;
        Vector3 d = player.transform.position - transform.position;
        d.y = 0f;
        if (d.magnitude <= radius + triggerDistance) Spawn();
    }

    // Игрока ищем раз в секунду, а не каждый кадр
    private bool LookForPlayer()
    {
        if (Time.time < nextLook) return false;
        nextLook = Time.time + 1f;
        player = FindFirstObjectByType<PlayerHealth>();
        return player != null;
    }

    // Расставить фурри (один раз)
    public void Spawn()
    {
        if (done) return;
        done = true;
        if (furryPrefab == null || count <= 0) return;
        var rng = seed != 0 ? new System.Random(seed) : new System.Random();
        List<Vector2> points = SkeletonSpawnZone.PickPoints(count, radius, minSpacing, rng);
        foreach (Vector2 p in points)
        {
            Vector3 pos = Ground(transform.position + new Vector3(p.x, 0f, p.y));
            Quaternion rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            spawned.Add(Instantiate(furryPrefab, pos, rot));
        }
    }

    // Точка на земле под (над) pos: луч сверху вниз мимо других фурри; не попал -- высота Terrain
    private Vector3 Ground(Vector3 pos)
    {
        Vector3 from = pos + Vector3.up * 30f;
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 80f, groundMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<FurryEnemy>() != null) continue;
            return h.point + Vector3.up * 0.05f;
        }
        Terrain t = Terrain.activeTerrain;
        if (t != null) pos.y = t.transform.position.y + t.SampleHeight(pos);
        return pos + Vector3.up * 0.05f;
    }

#if UNITY_EDITOR
    // Префаб по умолчанию -- при добавлении компонента
    void Reset()
    {
        furryPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Enemies/Furry.prefab");
    }

    void OnDrawGizmos() => DrawZone(false);
    void OnDrawGizmosSelected() => DrawZone(true);

    private void DrawZone(bool selected)
    {
        if (DebugGizmos.Hidden) return;   // в окне Game во время игры не рисуем
        var color = new Color(1f, 0.45f, 0.75f);
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, radius, selected ? 3f : 1.5f);
        if (!selected) return;
        UnityEditor.Handles.color = new Color(color.r, color.g, color.b, 0.08f);
        UnityEditor.Handles.DrawSolidDisc(transform.position, Vector3.up, radius);
        if (spawnWhen == When.PlayerNear)
        {
            UnityEditor.Handles.color = new Color(color.r, color.g, color.b, 0.5f);
            UnityEditor.Handles.DrawDottedLine(transform.position + Vector3.right * radius,
                                               transform.position + Vector3.right * (radius + triggerDistance), 4f);
        }
        UnityEditor.Handles.Label(transform.position + Vector3.up * 0.5f, $"Фурри: {count}");
    }
#endif
}
