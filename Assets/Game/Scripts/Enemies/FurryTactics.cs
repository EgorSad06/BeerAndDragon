using UnityEngine;

// Чистые расчёты фурри (без сцены, покрыты FurryTests): достал ли удар, куда бежать, «бег» плоского спрайта.
public static class FurryTactics
{
    // Удар достаёт: по горизонтали не дальше range, по высоте -- в пределах роста
    public static bool InReach(Vector3 self, Vector3 target, float range, float height = 2f)
    {
        Vector3 d = target - self;
        float dy = Mathf.Abs(d.y);
        d.y = 0f;
        return d.sqrMagnitude <= range * range && dy <= height;
    }

    // Куда бежать к цели (по земле, единичный вектор). Упёрся в препятствие -- обходит сбоку:
    // поворот на sidestep градусов (знак -- в какую сторону)
    public static Vector3 ChaseDirection(Vector3 self, Vector3 target, float sidestep = 0f)
    {
        Vector3 d = target - self;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-6f) return Vector3.zero;
        d.Normalize();
        return sidestep == 0f ? d : Quaternion.Euler(0f, sidestep, 0f) * d;
    }

    // Застрял: за шаг прошёл меньше доли ожидаемого пути
    public static bool Stuck(float moved, float expected, float share = 0.3f) =>
        expected > 1e-4f && moved < expected * share;

    // «Бег» плоской картинки: подпрыгивание (м), наклон (град) и сплющивание по высоте на фазе шага
    public static void RunPose(float phase, float amount, out float hop, out float roll, out float squash)
    {
        float s = Mathf.Sin(phase);
        hop = Mathf.Abs(s) * 0.12f * amount;
        roll = s * 6f * amount;
        squash = 1f + Mathf.Cos(phase * 2f) * 0.05f * amount;
    }
}
