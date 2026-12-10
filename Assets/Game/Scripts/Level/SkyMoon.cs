using UnityEngine;

// Луна в небе: квад с картинкой (кот-луна) всегда в стороне direction от камеры, на distance метрах (но не дальше
// 90% дальней плоскости) и всегда лицом к камере -- как настоящая луна, до неё не дойти и не обойти её.
// Двигается после всех, кто двигает камеру (CameraBob, DialogueStage), -- в том же кадре, без дрожания.
// Дымку и перекрытие домами решает шейдер BeerAndDragon/SkyMoon.
[ExecuteAlways]
[DefaultExecutionOrder(2000)]
public class SkyMoon : MonoBehaviour
{
    public Vector3 direction = new Vector3(0.5f, 0.8f, 1f);
    public float distance = 300f;
    public float diameter = 64f;

    // Высота луны над горизонтом, градусы
    public static float Elevation(Vector3 dir) =>
        Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;

    // Угловой диаметр, градусы
    public static float AngularSize(float diameter, float distance) =>
        2f * Mathf.Atan2(diameter * 0.5f, distance) * Mathf.Rad2Deg;

    // Где стоит луна для камеры в eye с дальней плоскостью far
    public static Vector3 PlaceFor(Vector3 eye, Vector3 dir, float distance, float far) =>
        eye + dir.normalized * Mathf.Min(distance, far * 0.9f);

    void LateUpdate()
    {
        Camera cam = Application.isPlaying ? FurryEnemy.ViewCamera() : Camera.main;
        Place(cam);
    }

    public void Place(Camera cam)
    {
        if (direction.sqrMagnitude < 1e-6f) return;
        Vector3 eye = cam != null ? cam.transform.position : Vector3.up * 1.7f;
        float far = cam != null ? cam.farClipPlane : 1000f;
        float d = Mathf.Min(distance, far * 0.9f);
        transform.SetPositionAndRotation(PlaceFor(eye, direction, distance, far), Quaternion.LookRotation(direction.normalized, Vector3.up));
        transform.localScale = Vector3.one * (diameter * d / distance);    // ближе плоскость -- меньше, угол тот же
    }
}
