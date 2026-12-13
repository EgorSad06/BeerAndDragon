using System.Collections.Generic;
using UnityEngine;

// Крыша башни ломается от взрывов ракет: зубцы парапета, жаровни, обломанные колонны и камни рядом со взрывом
// пропадают и разлетаются обломками (часть остаётся лежать), на полу -- подпалина и воронка из щебня.
// Что можно ломать -- по именам из Level3Tower.cs (Merlon в Parapet; Brazier, BrokenColumn, Rubble в Props);
// камин и входы не трогаем. Зубцам (они без коллайдеров) -- коробка, чтобы ракета взрывалась о них. ShakeAt -- встряска камеры игрока, слабее с расстоянием.
public static class RoofWreck
{
    struct Part
    {
        public Transform t;
        public Vector3 centre;
        public float size;
        public bool fire;
    }

    static List<Part> parts;
    public static int Broken { get; private set; }
    public static int Craters { get; private set; }
    public static Vector3 LastCrater { get; private set; }
    static readonly Color Stone = new Color(0.4f, 0.38f, 0.36f), Moss = new Color(0.3f, 0.36f, 0.26f), Iron = new Color(0.16f, 0.15f, 0.15f);

    public static void Reset()
    {
        parts = null;
        Broken = 0;
        Craters = 0;
    }

    static void Collect()
    {
        parts = new List<Part>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string parent = t.parent != null ? t.parent.name : "";
            bool merlon = t.name == "Merlon" && parent == "Parapet";
            bool prop = parent == "Props" && (t.name == "Brazier" || t.name == "BrokenColumn" || t.name == "Rubble");
            if (!merlon && !prop) continue;
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            if (merlon && t.GetComponent<Collider>() == null) t.gameObject.AddComponent<BoxCollider>();   // ракета бьётся о зубец
            parts.Add(new Part { t = t, centre = b.center, size = b.size.magnitude, fire = t.name == "Brazier" });
        }
    }

    // Взрыв в точке at радиусом radius: ломает всё рядом и оставляет воронку на полу
    public static void Hit(Vector3 at, float radius)
    {
        if (parts == null) Collect();
        Material m = Breakable.DebrisMaterial();
        for (int i = 0; i < parts.Count; i++)
        {
            Part p = parts[i];
            if (p.t == null || !p.t.gameObject.activeSelf) continue;
            if ((p.centre - at).magnitude > radius * 1.3f + p.size * 0.4f) continue;
            p.t.gameObject.SetActive(false);
            Broken++;
            Vector3 push = p.centre - at;
            push = push.sqrMagnitude > 0.01f ? push.normalized : Vector3.up;
            int n = Mathf.Clamp(Mathf.RoundToInt(p.size * 4f), 8, 18);
            for (int k = 0; k < n; k++)
            {
                Color c = (p.fire && k % 3 == 0 ? Iron : k % 5 == 0 ? Moss : Stone) * Random.Range(0.8f, 1.1f);
                Vector3 pos = p.centre + Random.insideUnitSphere * p.size * 0.25f;
                Vector3 v = push * Random.Range(4f, 10f) + Random.insideUnitSphere * 3f + Vector3.up * Random.Range(3f, 7f);
                Debris.Spawn(pos, Vector3.one * Random.Range(0.18f, 0.5f), c, v, m, k % 2 == 0);
            }
            if (p.fire) WreckFire.Ignite(new Vector3(p.centre.x, p.t.position.y, p.centre.z), Random.Range(1f, 1.5f), Random.Range(20f, 40f));
        }
        // воронка: если взрыв у самого пола -- подпалина и щебень
        if (Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            Craters++;
            LastCrater = hit.point;
            Scorch.Place(hit.point, radius * 1.1f);
            for (int k = 0; k < 16; k++)                                          // выбитые плиты: летят, половина остаётся
            {
                Vector3 pos = hit.point + Random.insideUnitSphere * 1f + Vector3.up * 0.3f;
                Vector3 v = Random.insideUnitSphere * 5f + Vector3.up * Random.Range(5f, 9f);
                Vector3 size = k % 3 == 0 ? new Vector3(Random.Range(0.5f, 0.8f), 0.15f, Random.Range(0.4f, 0.7f)) : Vector3.one * Random.Range(0.15f, 0.4f);
                Debris.Spawn(pos, size, Stone * Random.Range(0.55f, 0.9f), v, m, k % 2 == 0);
            }
        }
    }

    // Встряска камеры игрока: amount -- вплотную, к range -- до нуля
    public static void ShakeAt(Vector3 at, float amount, float range = 40f)
    {
        Camera cam = FurryEnemy.ViewCamera();
        float d = cam != null ? Vector3.Distance(cam.transform.position, at) : 0f;
        float k = 1f - Mathf.Clamp01(d / range);
        if (k > 0f) CameraBob.Shake(amount * Mathf.Lerp(0.35f, 1f, k));
    }
}
