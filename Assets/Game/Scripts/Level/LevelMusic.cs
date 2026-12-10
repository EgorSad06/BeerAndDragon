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
//  - Hush(owner, true) -- своя музыка поверх (вечеринка Арлекино, йога): фон затихает, пока её не выключат;
//  - переход между сценами (SceneTransition) -- FadeOutAll, музыка тонет вместе с кадром.
// Новый трек: файл в Resources/Music и строка в Tracks.
public class LevelMusic : MonoBehaviour
{
    public struct Track
    {
        public string scene, clip, altClip, altFlag;
        public float volume, altVolume;
        public bool quietInArena;
        public Track(string scene, string clip, float volume, string altClip = null, float altVolume = 0f, string altFlag = null, bool quietInArena = false)
        {
            this.scene = scene; this.clip = clip; this.volume = volume;
            this.altClip = altClip; this.altVolume = altVolume; this.altFlag = altFlag; this.quietInArena = quietInArena;
        }
    }

    public const string MusicFixedFlag = "lvl2_music_fixed";
    // Громкость = 0.043 / средняя громкость файла (RMS: грустный 0.158, весёлый 0.198, лабиринт 0.261) -- все три
    // звучат одинаково тихо, фоном.
    public const float TargetRms = 0.043f;
    public static readonly Track[] Tracks =
    {
        new Track("Lvl2", "lvl2_sad", 0.27f, "lvl2_happy", 0.21f, MusicFixedFlag),
        new Track("Lvl2_Boombox", "boombox_maze", 0.165f, quietInArena: true),
    };

    public const float FadeIn = 2.5f, CrossFade = 2f;

    public static LevelMusic Current { get; private set; }
    public Track track;
    public bool Alt { get; private set; }
    public float Level { get; private set; }               // 0..1 -- насколько слышно (затухание, тишина на арене)
    public AudioSource Source => main;

    private AudioSource main, other;                        // other -- уходящий трек при смене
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
        main = Play(Alt ? track.altClip : track.clip);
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

    private float TrackVolume => Alt ? track.altVolume : track.volume;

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
        if (other != null)
        {
            other.volume = Mathf.MoveTowards(other.volume, 0f, dt / CrossFade * 0.4f);
            if (other.volume <= 0f) { Destroy(other); other = null; }
        }
    }
}
