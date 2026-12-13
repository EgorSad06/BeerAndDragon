using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

// Коридоры замка Lvl3 (стоят в той же сцене, далеко от поля -- инвентарь, АК и здоровье не теряются):
//  - вход: открытые ворота замка (АК выдан, BridgeCallout.GivenFlag) -- игрок шагнул в door, экран темнеет, игрок --
//    в начале коридоров (start), флаг EnteredFlag;
//  - смерть внутри -- уровень перезапускается, игрок сразу в замке: у двери в самую дальнюю секцию, куда дошёл;
//  - внутри своё освещение: солнца нет, свет -- факелы и люстры, тёмный тёплый фон (туман -- местный Volume замка);
//  - карта путей скелетов (NavMesh) строится при запуске по коллайдерам коридоров и мебели (решётки -- не помеха пути);
//  - в конце -- дверь к мосту (endDoor): с инвентарём (SceneCarry) -- в сцену nextScene (Lvl3_Bridge, BridgeRun).
public class CastleRun : MonoBehaviour
{
    public const string EnteredFlag = "lvl3_castle";

    public Bounds door;                          // проём ворот на поле
    public Vector3 start;
    public float startYaw = 90f;
    public Bounds inside;                        // коридоры целиком
    public List<CastleSection> sections = new List<CastleSection>();
    public Bounds endDoor;
    public NavMeshSurface nav;                   // пол и стены коридоров (без решёток и предметов)
    public string endText = "Дверь в башню заперта... Продолжение следует.";   // если сцены nextScene нет
    public string nextScene = BridgeRun.SceneName;

    [Header("Свет внутри")]
    public Color ambient = new Color(0.2f, 0.17f, 0.15f);
    public float sunInside = 0f;

    public bool Inside { get; private set; }
    public float Blend { get; private set; }
    public bool NavReady { get; private set; }

    private Color outAmbient;
    private float outSun = 1f;
    private bool placed, endShown;

    void Start()
    {
        outAmbient = RenderSettings.ambientLight;
        if (RenderSettings.sun != null) outSun = RenderSettings.sun.intensity;
        if (nav != null)
        {
            nav.BuildNavMesh();
            NavReady = nav.navMeshData != null;
        }
    }

    // Инвентарь и патроны с сохранения -- кадром позже, когда АК уже выдан (BridgeCallout, первый кадр)
    private System.Collections.IEnumerator RestoreInventory(PlayerHealth p)
    {
        yield return null;
        if (p != null && CheckpointState.Restore(p.transform.root.GetComponentInChildren<Inventory>()))
            GameLog.Info("Castle", "Инвентарь и патроны -- как на сохранении");
    }

    void Update()
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        Transform root = p.transform.root;
        if (!placed)
        {
            placed = true;
            if (GameFlags.Has(EnteredFlag))
            {
                Checkpoint(out _, out _);
                StartCoroutine(RestoreInventory(p));
            }
        }
        Vector3 pos = root.position;
        if (!ScreenFade.Busy && !p.IsDead && GameFlags.Has(BridgeCallout.GivenFlag) && door.Contains(pos))
            ScreenFade.Run(() => { Move(start, startYaw); GameFlags.Set(EnteredFlag); });

        Inside = inside.Contains(pos);
        Blend = Mathf.MoveTowards(Blend, Inside ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        RenderSettings.ambientLight = Color.Lerp(outAmbient, ambient, Blend);
        if (RenderSettings.sun != null) RenderSettings.sun.intensity = Mathf.Lerp(outSun, sunInside, Blend);

        bool atEnd = endDoor.Contains(pos);
        if (atEnd && !endShown && !p.IsDead) ToNextScene(root);
        endShown = atEnd;
    }

    // Конец лабиринта: к мосту (с тем, что в инвентаре), а если сцены нет в сборке -- только подпись
    private void ToNextScene(Transform player)
    {
        if (string.IsNullOrEmpty(nextScene) || !Application.CanStreamedLevelBeLoaded(nextScene) || SceneTransition.Busy)
        {
            ScreenCaption.Show(endText, 3.5f, new Color(1f, 0.85f, 0.6f));
            return;
        }
        SceneCarry.Save(player.GetComponentInChildren<Inventory>(), nextScene);
        SceneTransition.Load(nextScene);
    }

    // Где начинать после смерти: у двери в самую дальнюю секцию, куда игрок дошёл (сохранение у каждой двери)
    public void Checkpoint(out Vector3 at, out float yaw)
    {
        at = start;
        yaw = startYaw;
        foreach (CastleSection s in sections)      // самая дальняя дверь, у которой сохранились
            if (s != null && !string.IsNullOrEmpty(s.checkpointFlag) && GameFlags.Has(s.checkpointFlag))
            {
                at = s.entry;
                yaw = s.entryYaw;
            }
        Move(at, yaw);
    }

    public static void Move(Vector3 at, float yaw)
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        Transform root = p.transform.root;
        root.position = at;
        var rb = root.GetComponent<Rigidbody>();
        if (rb != null) { rb.position = at; rb.linearVelocity = Vector3.zero; }
        var pov = Object.FindFirstObjectByType<CameraPOV>();
        if (pov != null)
        {
            pov.Yaw = yaw;
            pov.Pitch = 0f;
            if (pov.orientation != null) pov.orientation.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
        Physics.SyncTransforms();
    }
}
