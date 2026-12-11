using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Взрыв из листа кадров (Lvl2/Boombox/Boss/explosion_sheet.png, 14 кадров 5 x 3): плоская картинка, всегда лицом
// к камере, с короткой вспышкой света и «бабахом». Взрывы берутся из небольшого пула (за Свинтусом их много).
// Материал задаёт PigBossFight (BossExplosion.Sheet); звук синтезируется: шум с низким «бумом», затухает.
public class BossExplosion : MonoBehaviour
{
    public const int Columns = 5, Rows = 3, Frames = 14;
    public const float Fps = 22f;
    public const int PoolSize = 24, LightLimit = 6;

    public static Material Sheet;
    public static float Volume = 0.55f;

    static readonly List<BossExplosion> pool = new List<BossExplosion>();
    static readonly int StId = Shader.PropertyToID("_BaseMap_ST");
    static AudioClip boom;
    static int lights;

    public float Age { get; private set; }
    public bool Busy => gameObject.activeSelf;

    private MeshRenderer rend;
    private MaterialPropertyBlock block;
    private Light flash;
    private AudioSource src;
    private float size;
    private int frame = -1;

    public static int Active
    {
        get
        {
            int n = 0;
            foreach (BossExplosion e in pool) if (e != null && e.Busy) n++;
            return n;
        }
    }

    // Взрыв в точке (низ картинки -- на pos), размером size метров
    public static BossExplosion Spawn(Vector3 pos, float size, bool loud = true)
    {
        pool.RemoveAll(e => e == null);
        BossExplosion ex = null;
        foreach (BossExplosion e in pool) if (!e.Busy) { ex = e; break; }
        if (ex == null)
        {
            if (pool.Count >= PoolSize)
            {
                ex = pool[0];                                     // самый старый -- заново
                foreach (BossExplosion e in pool) if (e.Age > ex.Age) ex = e;
            }
            else ex = Create();
        }
        ex.Begin(pos, size, loud);
        return ex;
    }

    public static void ClearPool()
    {
        foreach (BossExplosion e in pool) if (e != null) Destroy(e.gameObject);
        pool.Clear();
        lights = 0;
    }

    static BossExplosion Create()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "BossExplosion";
        Destroy(go.GetComponent<Collider>());
        var ex = go.AddComponent<BossExplosion>();
        ex.rend = go.GetComponent<MeshRenderer>();
        ex.rend.sharedMaterial = Sheet;
        ex.rend.shadowCastingMode = ShadowCastingMode.Off;
        ex.rend.receiveShadows = false;
        ex.block = new MaterialPropertyBlock();
        ex.src = go.AddComponent<AudioSource>();
        ex.src.spatialBlend = 0.7f;
        ex.src.minDistance = 6f;
        ex.src.maxDistance = 80f;
        ex.src.playOnAwake = false;
        pool.Add(ex);
        return ex;
    }

    private void Begin(Vector3 pos, float s, bool loud)
    {
        gameObject.SetActive(true);
        if (rend.sharedMaterial != Sheet) rend.sharedMaterial = Sheet;
        size = s;
        Age = 0f;
        frame = -1;
        transform.position = pos + Vector3.up * (s * 0.45f);
        transform.localScale = new Vector3(s * 0.72f, s, 1f);
        if (flash == null && lights < LightLimit)
        {
            flash = new GameObject("Flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.62f, 0.25f);
            flash.shadows = LightShadows.None;
            lights++;
        }
        if (flash != null) { flash.range = s * 3.5f; flash.intensity = 6f; flash.enabled = true; }
        if (loud)
        {
            if (boom == null) boom = Boom();
            src.pitch = Random.Range(0.8f, 1.15f);
            src.PlayOneShot(boom, Volume);
        }
        Show(0);
    }

    void Update()
    {
        Age += Time.deltaTime;
        int f = Mathf.FloorToInt(Age * Fps);
        if (f >= Frames) { gameObject.SetActive(false); return; }
        Show(f);
        if (flash != null) flash.intensity = Mathf.Max(0f, 6f * (1f - Age * 3f));
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 look = transform.position - cam.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
    }

    private void Show(int f)
    {
        if (f == frame) return;
        frame = f;
        rend.GetPropertyBlock(block);
        block.SetVector(StId, SpriteSheet.FrameST(f, Columns, Rows));
        rend.SetPropertyBlock(block);
    }

    // «Бум»: низкий тон, падающий по частоте, плюс шум, всё затухает за ~0.9 с
    public static AudioClip Boom()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.9f);
        var data = new float[n];
        var rng = new System.Random(5);
        float phase = 0f, noiseLp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float freq = Mathf.Lerp(90f, 32f, t / 0.9f);
            phase += 2f * Mathf.PI * freq / rate;
            float noise = (float)(rng.NextDouble() * 2 - 1);
            noiseLp += 0.18f * (noise - noiseLp);
            float env = Mathf.Exp(-t * 5.5f) * Mathf.Clamp01(t * 400f);
            data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.8f + noiseLp * 1.6f) * env, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("boss_boom", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
