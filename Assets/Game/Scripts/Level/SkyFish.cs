using System.Collections.Generic;
using UnityEngine;

// Рыбы в небе: каждая -- плоская картинка (двусторонний квад), плывёт по своему эллипсу вокруг center на высоте height,
// покачиваясь вверх-вниз и виляя (поворот вокруг вертикали). Головой -- по ходу движения: на картинке голова слева
// (локальный -X квада), квад стоит вертикально вдоль пути, так что с любой стороны рыба плывёт вперёд головой.
// В редакторе -- стоят на начальных точках пути; время -- игровое (в паузе и в разговоре висят на месте).
[ExecuteAlways]
public class SkyFish : MonoBehaviour
{
    [System.Serializable]
    public class Swimmer
    {
        public Transform fish;
        public Vector3 center;
        public float radiusX = 20f, radiusZ = 14f;
        public float height = 14f;
        public float speed = 0.12f;            // радиан в секунду по эллипсу
        public float phase;
        public bool clockwise;
        public float bob = 1.2f, bobSpeed = 0.7f;
        public float wiggle = 7f, wiggleSpeed = 3f;
    }

    public List<Swimmer> fish = new List<Swimmer>();

    // Точка пути рыбы s в момент t
    public static Vector3 PathPoint(Swimmer s, float t)
    {
        float a = s.phase + t * s.speed * (s.clockwise ? -1f : 1f);
        float y = s.height + Mathf.Sin(t * s.bobSpeed + s.phase * 3f) * s.bob;
        return s.center + new Vector3(Mathf.Cos(a) * s.radiusX, y, Mathf.Sin(a) * s.radiusZ);
    }

    // Поворот квада: голова (-X) -- по направлению dir, квад вертикален (вверх -- к небу)
    public static Quaternion Facing(Vector3 dir)
    {
        if (dir.sqrMagnitude < 1e-8f) return Quaternion.identity;
        Vector3 right = -dir.normalized;
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, right);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.forward;
        up.Normalize();
        return Quaternion.LookRotation(Vector3.Cross(right, up), up);
    }

    void Update() => Place(Application.isPlaying ? Time.time : 0f);

    public void Place(float t)
    {
        foreach (Swimmer s in fish)
        {
            if (s.fish == null) continue;
            Vector3 p = PathPoint(s, t);
            Vector3 dir = PathPoint(s, t + 0.05f) - p;
            float w = Mathf.Sin(t * s.wiggleSpeed + s.phase * 5f) * s.wiggle;
            s.fish.SetPositionAndRotation(p, Facing(dir) * Quaternion.Euler(0f, w, 0f));
        }
    }
}
