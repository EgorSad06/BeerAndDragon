using UnityEngine;
using UnityEngine.Rendering;

// Второй уровень после победы над Свинтусом (музыка в голове кота починена, флаг dayFlag): наступает день.
//  - вместо кота-луны в небе -- кот-солнце (тот же SkyMoon, на том же месте), «лунный» свет становится солнечным;
//  - небо и дымка -- голубые (свой Volume dayVolume поверх ночного), окружающий свет -- светлее;
//  - клубы тумана -- светлая полупрозрачная дымка, а не лиловая стена;
//  - из колонки-бумбокса летят ноты (notes -- система частиц, ноты из sky_notes.png) и уплывают в небо.
// Флаг появился прямо на уровне -- день наступает плавно за transition секунд; уровень загрузили уже с флагом -- сразу.
// Ставит Level2Tool (группа Sky Moon).
public class Lvl2Daylight : MonoBehaviour
{
    public string dayFlag = "lvl2_music_fixed";
    public float transition = 4f;

    [Header("Небо")]
    public GameObject moon;
    public GameObject sun;
    public Volume dayVolume;

    [Header("Свет")]
    public Light mainLight;
    public Color dayLightColor = new Color(1f, 0.95f, 0.84f);
    public float dayLightIntensity = 1.25f;
    public Color dayAmbient = new Color(0.5f, 0.53f, 0.6f);
    public Light[] nightOnly;                     // ночные подсветки: днём гаснут (пусто -- найти по именам nightOnlyNames)
    public string[] nightOnlyNames = { "HillMoon", "FogGlow" };   // лунный прожектор на холм, лиловые огоньки в тумане

    [Header("Туман и ноты")]
    public Color dayFogLow = new Color(0.62f, 0.68f, 0.78f), dayFogHigh = new Color(0.86f, 0.9f, 0.97f);
    public float dayFogOpacity = 0.28f;          // днём туман -- лёгкая дымка у земли, а не стена
    public ParticleSystem notes;

    public bool IsDay { get; private set; }
    public float Blend { get; private set; }

    private Color nightLightColor, nightAmbient, nightFogLow, nightFogHigh;
    private float nightFogOpacity = 0.6f;
    private float nightLightIntensity;
    private float[] nightOnlyIntensity;
    private FogPatch[] fog;
    private MaterialPropertyBlock block;
    private static readonly int LowId = Shader.PropertyToID("_ColorLow"), HighId = Shader.PropertyToID("_ColorHigh"),
                                OpacityId = Shader.PropertyToID("_Opacity");

    void Start()
    {
        if (mainLight != null) { nightLightColor = mainLight.color; nightLightIntensity = mainLight.intensity; }
        nightAmbient = RenderSettings.ambientLight;
        if (nightOnly == null || nightOnly.Length == 0) nightOnly = FindNightLights();
        fog = FindObjectsByType<FogPatch>(FindObjectsSortMode.None);
        Material fm = fog.Length > 0 ? fog[0].GetComponent<MeshRenderer>().sharedMaterial : null;
        nightFogLow = fm != null && fm.HasProperty(LowId) ? fm.GetColor(LowId) : Color.gray;
        nightFogHigh = fm != null && fm.HasProperty(HighId) ? fm.GetColor(HighId) : Color.gray;
        if (fm != null && fm.HasProperty(OpacityId)) nightFogOpacity = fm.GetFloat(OpacityId);
        nightOnlyIntensity = new float[nightOnly != null ? nightOnly.Length : 0];
        for (int i = 0; i < nightOnlyIntensity.Length; i++) nightOnlyIntensity[i] = nightOnly[i] != null ? nightOnly[i].intensity : 0f;
        if (GameFlags.Has(dayFlag))
        {
            IsDay = true;
            Apply(1f);
        }
        else Apply(0f);
    }

    void Update()
    {
        if (!IsDay && GameFlags.Has(dayFlag)) IsDay = true;
        if (!IsDay || Blend >= 1f) return;
        Apply(Mathf.MoveTowards(Blend, 1f, Time.deltaTime / Mathf.Max(0.01f, transition)));
    }

    private Light[] FindNightLights()
    {
        var list = new System.Collections.Generic.List<Light>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            foreach (string n in nightOnlyNames)
                if (l.name.StartsWith(n)) { list.Add(l); break; }
        return list.ToArray();
    }

    public void Apply(float k)
    {
        Blend = k;
        bool day = k > 0.5f;
        if (moon != null) moon.SetActive(!day);
        if (sun != null) sun.SetActive(day);
        if (dayVolume != null) dayVolume.weight = k;
        if (mainLight != null)
        {
            mainLight.color = Color.Lerp(nightLightColor, dayLightColor, k);
            mainLight.intensity = Mathf.Lerp(nightLightIntensity, dayLightIntensity, k);
        }
        RenderSettings.ambientLight = Color.Lerp(nightAmbient, dayAmbient, k);
        for (int i = 0; i < nightOnlyIntensity.Length; i++)
            if (nightOnly[i] != null) nightOnly[i].intensity = nightOnlyIntensity[i] * (1f - k);
        if (fog != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (FogPatch f in fog)
            {
                if (f == null) continue;
                var r = f.GetComponent<MeshRenderer>();
                r.GetPropertyBlock(block);                       // FogPatch держит в том же блоке своё (игрок, радиус)
                block.SetColor(LowId, Color.Lerp(nightFogLow, dayFogLow, k));
                block.SetColor(HighId, Color.Lerp(nightFogHigh, dayFogHigh, k));
                block.SetFloat(OpacityId, Mathf.Lerp(nightFogOpacity, dayFogOpacity, k));
                r.SetPropertyBlock(block);
            }
        }
        if (notes != null && k > 0f && !notes.gameObject.activeSelf)
        {
            notes.gameObject.SetActive(true);
            if (k >= 1f) notes.Simulate(20f, true, true);         // уровень загрузили днём -- ноты уже в небе
            notes.Play(true);
        }
        else if (notes != null && k <= 0f && notes.gameObject.activeSelf) notes.gameObject.SetActive(false);
    }
}
