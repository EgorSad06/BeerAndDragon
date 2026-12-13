using UnityEngine;

// Плоская картинка всегда смотрит на камеру (ореол огня в бою с Вендиго)
public class FaceCamera : MonoBehaviour
{
    private Camera cam;

    void LateUpdate()
    {
        if (cam == null || !cam.isActiveAndEnabled) cam = FurryEnemy.ViewCamera();
        if (cam == null) return;
        transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
