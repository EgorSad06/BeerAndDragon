using UnityEngine;

// Ставит игрока у входа обратно (SceneArrival): живёт два кадра после загрузки сцены.
public class SceneArrivalPlacer : MonoBehaviour
{
    public string from;

    System.Collections.IEnumerator Start()
    {
        yield return null;                                 // пусть сцена сама расставит игрока (Start-ы), потом -- мы
        yield return null;
        Place();
        Destroy(gameObject);
    }

    void Place()
    {
        SceneEntrance back = null;
        foreach (SceneEntrance e in FindObjectsByType<SceneEntrance>(FindObjectsSortMode.None))
            if (e.targetScene == from) { back = e; break; }
        PlayerHealth hp = FindFirstObjectByType<PlayerHealth>();
        if (back == null || hp == null)
        {
            Debug.Log($"[BeerAndDragon] Возвращение из «{from}»: нет входа обратно или игрока -- игрок на обычном старте.");
            return;
        }
        Transform root = hp.transform.root;
        float lift = 0.86f;
        if (Physics.Raycast(root.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit g, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            lift = Mathf.Clamp(root.position.y - g.point.y, 0.3f, 1.5f);
        if (!SceneArrival.FindSpot(back, root.position, lift, out Vector3 spot, out Vector3 facing))
        {
            Debug.Log($"[BeerAndDragon] Возвращение из «{from}»: у входа «{back.name}» нет места -- игрок на обычном старте.");
            return;
        }
        Rigidbody rb = root.GetComponent<Rigidbody>();
        if (rb != null) { rb.position = spot; rb.linearVelocity = Vector3.zero; }
        root.position = spot;
        Quaternion look = Quaternion.LookRotation(facing);
        CameraPOV pov = root.GetComponentInChildren<CameraPOV>();
        if (pov != null)
        {
            pov.Yaw = look.eulerAngles.y;
            if (pov.orientation != null) pov.orientation.rotation = look;
            pov.transform.rotation = look;
        }
        else root.rotation = look;
        SceneArrival.LastPlaced = spot;
        Debug.Log($"[BeerAndDragon] Возвращение из «{from}»: игрок у входа «{back.name}» ({spot}).");
    }
}
