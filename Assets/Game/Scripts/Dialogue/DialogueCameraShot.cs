using UnityEngine;

// Точка, с которой камера смотрит во время реплики диалога (Dialogue.Line.cameraShot = id): положение и поворот --
// этого объекта. В окне Scene -- голубая пирамидка обзора.
public class DialogueCameraShot : MonoBehaviour
{
    public string id;

    public static DialogueCameraShot Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (DialogueCameraShot s in FindObjectsByType<DialogueCameraShot>(FindObjectsSortMode.None))
            if (s.id == id) return s;
        return null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.85f, 1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawFrustum(Vector3.zero, 50f, 4f, 0.3f, 16f / 9f);
    }
}
