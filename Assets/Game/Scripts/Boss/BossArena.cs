using UnityEngine;

// Арена Свинтуса (библиотека за дверью лабиринта):
//  - пока игрок внутри area -- свой свет: солнце сквозь стеклянную крышу, светлее и почти без тумана
//    (в лабиринте -- тёплый полумрак и туман, вышел -- всё возвращается);
//  - зашёл в startZone -- бой (PigBossFight.Begin), флаг reachedFlag: после смерти игрок появляется сразу
//    у входа в арену (checkpoint), а не в начале лабиринта;
//  - Свинтус уже повержен -- его нет, ковёр лежит на полу.
public class BossArena : MonoBehaviour
{
    public PigBossFight fight;
    public Bounds area;
    public Bounds startZone;
    public Vector3 checkpoint;
    public string reachedFlag = "lvl2_pig_reached";

    [Header("Свет внутри")]
    public Light sun;
    public Color ambient = new Color(0.55f, 0.52f, 0.48f);
    public Color fogColor = new Color(0.75f, 0.72f, 0.66f);
    public float fogDensity = 0.004f;

    public bool Inside { get; private set; }
    public float Blend { get; private set; }

    private Color outAmbient, outFogColor;
    private float outFog;
    private bool placed;

    void Start()
    {
        outAmbient = RenderSettings.ambientLight;
        outFogColor = RenderSettings.fogColor;
        outFog = RenderSettings.fogDensity;
        if (sun != null) sun.enabled = false;
        if (fight != null && GameFlags.Has(fight.defeatedFlag))
        {
            if (fight.pig != null) fight.pig.gameObject.SetActive(false);
            if (fight.carpet != null)
            {
                fight.carpet.transform.position = fight.landing + Vector3.up * 0.05f;
                fight.carpet.landed = true;
            }
        }
    }

    void Update()
    {
        PlayerHealth p = PlayerReach.Player;
        if (p == null) return;
        Transform root = p.transform.root;
        if (!placed)
        {
            placed = true;
            if (GameFlags.Has(reachedFlag) && fight != null && !GameFlags.Has(fight.defeatedFlag)) MovePlayer(root, checkpoint);
        }
        Vector3 pos = root.position;
        Inside = area.Contains(pos) || (fight != null && fight.Running);
        Blend = Mathf.MoveTowards(Blend, Inside ? 1f : 0f, Time.unscaledDeltaTime * 1.5f);
        RenderSettings.ambientLight = Color.Lerp(outAmbient, ambient, Blend);
        RenderSettings.fogColor = Color.Lerp(outFogColor, fogColor, Blend);
        RenderSettings.fogDensity = Mathf.Lerp(outFog, fogDensity, Blend);
        if (sun != null) { sun.enabled = Blend > 0.01f; sun.intensity = 1.3f * Blend; }

        if (fight != null && !fight.Running && !fight.Won && !GameFlags.Has(fight.defeatedFlag) && !p.IsDead && startZone.Contains(pos))
        {
            GameFlags.Set(reachedFlag);
            fight.Begin();
        }
    }

    static void MovePlayer(Transform root, Vector3 at)
    {
        root.position = at;
        var rb = root.GetComponent<Rigidbody>();
        if (rb != null) { rb.position = at; rb.linearVelocity = Vector3.zero; }
    }
}
