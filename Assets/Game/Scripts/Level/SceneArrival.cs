using UnityEngine;
using UnityEngine.SceneManagement;

// Возвращение через вход: игрок ушёл со сцены From (например, из «Музыкального центра» через дверь после босса) --
// в новой сцене он появляется не на обычном старте, а снаружи того входа (SceneEntrance), что ведёт обратно в From:
// у неонового «Вход» в колонку на Lvl2. Место -- одна из 8 сторон вокруг куба: свободная, на земле, ничем не
// отгороженная от входа и ближе всего к обычному старту сцены (то есть «лицом к миру»); игрок смотрит от входа.
public static class SceneArrival
{
    public static string From { get; set; }       // имя сцены, из которой уходим (ставит SceneEntrance.returnToEntrance)
    public static Vector3? LastPlaced { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { From = null; LastPlaced = null; }

    static void OnLoaded(Scene s, LoadSceneMode mode)
    {
        if (string.IsNullOrEmpty(From) || mode != LoadSceneMode.Single) return;
        new GameObject("Scene Arrival").AddComponent<SceneArrivalPlacer>().from = From;
        From = null;
    }

    // Куда поставить игрока у входа e: точка на земле (y -- где стоит корень игрока, groundLift над землёй)
    public static bool FindSpot(SceneEntrance e, Vector3 prefer, float groundLift, out Vector3 spot, out Vector3 facing)
    {
        Bounds b = e.Area();
        float ring = Mathf.Max(b.extents.x, b.extents.z) + e.reach + 1.6f;
        spot = Vector3.zero;
        facing = Vector3.forward;
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Vector3 top = new Vector3(b.center.x, b.max.y + 3f, b.center.z) + dir * ring;
            if (!Physics.Raycast(top, Vector3.down, out RaycastHit ground, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (ground.point.y > b.min.y + 1.2f || ground.point.y < b.min.y - 2.5f) continue;     // крыша, яма
            Vector3 feet = ground.point;
            Vector3 p = feet + Vector3.up * groundLift;
            if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.6f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            Vector3 from = new Vector3(b.center.x, feet.y + 1f, b.center.z);
            if (Physics.Linecast(from, feet + Vector3.up * 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;   // за стеной
            float score = Vector3.Distance(p, prefer);
            if (score < best) { best = score; spot = p; facing = dir; found = true; }
        }
        return found;
    }
}
