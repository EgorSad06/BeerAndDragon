using UnityEngine;

// «Игрок может взаимодействовать с этой точкой»: жив, не в меню и не в разговоре, ближе distance и смотрит
// примерно в её сторону (вплотную -- можно не смотреть). Для НПС, двери и т.п.
public static class PlayerReach
{
    private static PlayerHealth player;
    private static float nextLook;

    public static PlayerHealth Player
    {
        get
        {
            if (player == null && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.5f;
                player = Object.FindFirstObjectByType<PlayerHealth>();
            }
            return player;
        }
    }

    public static bool CanReach(Vector3 point, float distance)
    {
        if (PlayerInputLock.Locked || PauseMenu.IsPaused || DialogueBox.IsOpen) return false;
        PlayerHealth p = Player;
        if (p == null || p.IsDead) return false;
        Vector3 to = point - p.transform.position;
        to.y = 0f;
        float d = to.magnitude;
        if (d > distance) return false;
        Camera cam = FurryEnemy.ViewCamera();
        if (cam == null || d < 1.2f) return true;
        Vector3 look = cam.transform.forward;
        look.y = 0f;
        return Vector3.Dot(look.normalized, to / d) > 0.5f;
    }
}
