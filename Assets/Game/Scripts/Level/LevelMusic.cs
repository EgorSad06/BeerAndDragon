using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Фоновая музыка уровней. Ставится сама: после загрузки сцены из таблицы Tracks берётся трек этой сцены
// (Resources/Music/<имя>), играет по кругу, без пространства (2D), тихо -- громкость у каждого трека своя,
// подобрана по средней громкости файла, чтобы все звучали одинаково негромко; появляется и затихает плавно.
//  - Lvl2: до победы над Свинтусом -- «грустный фон», после (флаг lvl2_music_fixed) -- «весёлый фон»;
//    флаг появился прямо на уровне -- треки плавно сменяются;
//  - Lvl2_Boombox (лабиринт музыкального центра) -- «фон мм»; игрок на арене Свинтуса (BossArena.Inside) --
//    музыка затихает (там играет песня боя), вышел -- возвращается;
//  - Lvl3 -- «горящий замок» (lvl3_burning_castle), один на весь уровень;
//  - ambient -- второй слой по кругу (ветер: мост Lvl3_Bridge и крыша башни Lvl3_Tower); Hush его не глушит;
//  - Lvl3_Tower -- сначала только ветер; бой с Вендиго включает свою музыку по стадиям (Switch) и убирает
//    ветер (Ambient(false)), после победы музыка затихает, ветер возвращается;
//  - Hush(owner, true) -- своя музыка поверх (вечеринка Арлекино, йога): фон затихает, пока её не выключат;
//  - переход между сценами (SceneTransition) -- FadeOutAll, музыка тонет вместе с кадром.
// Новый трек: файл в Resources/Music и строка в Tracks.
public class LevelMusic : MonoBehaviour
{
    public struct Track
    {
        public string scene, clip, altClip, altFlag, ambient;
        public float volume, altVolume, ambientVolume;
        public bool quietInArena;
        public Track(string scene, string clip, float volume, string altClip = null, float altVolume = 0f, string altFlag = null, bool quietInArena = false,
                     string ambient = null, float ambientVolume = 0f)
        {
            this.scene = scene; this.clip = clip; this.volume = volume;
            this.altClip = altClip; this.altVolume = altVolume; this.altFlag = altFlag; this.quietInArena = quietInArena;
            this.ambient = ambient; this.ambientVolume = ambientVolume;
        }
    }

    public const string MusicFixedFlag = "lvl2_music_fixed";
    // Громкость = 0.043 / средняя громкость файла (RMS: грустный 0.158, весёлый 0.198, лабиринт 0.261, горящий
    // замок 0.562 -- он в 3.6 раза громче грустного) -- все звучат одинаково тихо, фоном.
    public const float TargetRms = 0.043f;
    public static readonly Track[] Tracks =
    {
        new Track("Lvl2", "lvl2_sad", 0.27f, "lvl2_happy", 0.21f, MusicFixedFlag),
        new Track("Lvl2_Boombox", "boombox_maze", 0.165f, quietInArena: true),
        new Track("Lvl3", "lvl3_burning_castle", 0.076f),               // эмбиент «горящий замок»: и снаружи, и в коридорах
        new Track("Lvl3_Bridge", "lvl3_burning_castle", 0.076f, ambient: Wind, ambientVolume: 0.3f),   // мост к башне (в мини-игре с пушкой -- своя песня, Hush); ветер
        new Track("Lvl3_Tower", null, 0f, ambient: Wind, ambientVolume: 0.45f),                          // крыша: ветер; музыка боя -- Switch
        new Track("Tutorial", "tutorial_calm", 0.12f),                                                     // сон-обучение: спокойная музыка (tools/audio/tutorial_calm_music.py), без ветра
    };

    public const string Wind = "lvl3_wind";                 // ветер (громкость поднята, петля без шва)
    public const float FadeIn = 2.5f, CrossFade = 2f;

    public static LevelMusic Current { get; private set; }
    public Track track;
    public bool Alt { get; private set; }
    public float Level { get; private set; }               // 0..1 -- насколько слышно (затухание, тишина на арене)
    public AudioSource Source => main;

    private AudioSource main, other;                        // other -- уходящий трек при смене
    private AudioSource ambient;
    private float switchVolume = -1f;                       // трек сменён через Switch -- его громкость
    private bool ambientOn = true;
    private float ambientLevel;
    public string Clip => main != null && main.clip != null ? main.clip.name : "";
    public bool AmbientPlaying => ambient != null && ambient.isPlaying && ambient.volume > 0.01f;
    private float fadeOut = -1f, fadeOutTime = 1f;
    private BossArena arena;
    private static readonly HashSet<int> hushers = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        hushers.Clear();
        Current = null;
        SceneManager.sceneLoaded -= OnLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        hushers.Clear();
        foreach (Track t in Tracks)
        {
            if (t.scene != scene.name) continue;
            if (Current != null && Current.gameObject.scene == scene) return;     // уже играет
            var go = new GameObject("Level Music");
            SceneManager.MoveGameObjectToScene(go, scene);
            var m = go.AddComponent<LevelMusic>();
            m.track = t;
            return;
        }
    }

    // Своя музыка поверх фона: пока хоть кто-то просит -- фон молчит
    public static void Hush(Object owner, bool on)
    {
        if (owner == null) return;
        if (on) hushers.Add(owner.GetInstanceID());
        else hushers.Remove(owner.GetInstanceID());
    }

    public static bool Hushed => hushers.Count > 0;

    // Затихнуть за time секунд (переход на другую сцену)
    public static void FadeOutAll(float time)
    {
        if (Current == null) return;
        Current.fadeOut = 0f;
        Current.fadeOutTime = Mathf.Max(0.05f, time);
    }

    void Awake() => Current = this;

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void Start()
    {
        arena = track.quietInArena ? FindFirstObjectByType<BossArena>() : null;
        Alt = !string.IsNullOrEmpty(track.altFlag) && GameFlags.Has(track.altFlag);
        if (main == null && !string.IsNullOrEmpty(Alt ? track.altClip : track.clip)) main = Play(Alt ? track.altClip : track.clip);
        if (!string.IsNullOrEmpty(track.ambient)) ambient = Play(track.ambient);
    }

    // Сменить трек (музыка боя по стадиям): старый плавно затихает, новый плавно нарастает; clip null -- тишина
    public static void Switch(string clip, float volume)
    {
        if (Current == null) return;
        Current.SwitchTo(clip, volume);
    }

    // Слой ветра: убрать / вернуть (плавно)
    public static void Ambient(bool on)
    {
        if (Current != null) Current.ambientOn = on;
    }

    private void SwitchTo(string clip, float volume)
    {
        if (main != null && main.clip != null && main.clip.name == clip) { switchVolume = volume; return; }
        if (other != null) Destroy(other);
        other = main;
        main = string.IsNullOrEmpty(clip) ? null : Play(clip);
        switchVolume = volume;
    }

    private AudioSource Play(string clipName)
    {
        AudioClip clip = string.IsNullOrEmpty(clipName) ? null : Resources.Load<AudioClip>("Music/" + clipName);
        if (clip == null)
        {
            Debug.LogWarning("[BeerAndDragon] Нет музыки Resources/Music/" + clipName);
            return null;
        }
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.spatialBlend = 0f;
        s.playOnAwake = false;
        s.priority = 0;                                    // музыку не вытесняют звуки
        s.volume = 0f;
        s.ignoreListenerPause = false;
        s.Play();
        return s;
    }

    private float TrackVolume => switchVolume >= 0f ? switchVolume : Alt ? track.altVolume : track.volume;

    void Update()
    {
        // флаг появился на уровне -- плавная смена трека
        if (!Alt && !string.IsNullOrEmpty(track.altFlag) && GameFlags.Has(track.altFlag))
        {
            Alt = true;
            if (other != null) Destroy(other);
            other = main;
            main = Play(track.altClip);
        }
        bool quiet = Hushed || (arena != null && arena.Inside);
        float dt = Time.unscaledDeltaTime;
        Level = Mathf.MoveTowards(Level, quiet ? 0f : 1f, dt / (quiet ? 1.2f : FadeIn));
        float outK = 1f;
        if (fadeOut >= 0f)
        {
            fadeOut += dt;
            outK = Mathf.Clamp01(1f - fadeOut / fadeOutTime);
        }
        if (main != null) main.volume = TrackVolume * Level * outK * Mathf.Clamp01(main.time / CrossFade + (other == null ? 1f : 0f));
        if (ambient != null)
        {
            ambientLevel = Mathf.MoveTowards(ambientLevel, ambientOn ? 1f : 0f, dt / (ambientOn ? FadeIn : CrossFade));
            ambient.volume = track.ambientVolume * ambientLevel * outK;
        }
        if (other != null)
        {
            other.volume = Mathf.MoveTowards(other.volume, 0f, dt / CrossFade * 0.4f);
            if (other.volume <= 0f) { Destroy(other); other = null; }
        }
    }
}
