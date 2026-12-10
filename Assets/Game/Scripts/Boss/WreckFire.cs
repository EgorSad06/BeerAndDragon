using System.Collections.Generic;
using UnityEngine;

// Огонёк на обломках: середина листа взрыва (BossExplosion.Sheet), крутится по кругу, всегда лицом к камере,
// колышется; через life секунд гаснет. Их на арене не больше Limit -- лишний новый не зажигается.
public class WreckFire : MonoBehaviour
{
    public const int Limit = 26;
    static readonly int[] Loop = { 3, 4, 5, 6, 5, 4 };
    static readonly List<WreckFire> all = new List<WreckFire>();
    static readonly int StId = Shader.PropertyToID("_BaseMap_ST");

    public static int Burning
    {
        get
        {
            all.RemoveAll(f => f == null);
            return all.Count;
        }
    }

    private MeshRenderer rend;
    private MaterialPropertyBlock block;
    private float age, life, size, phase;
    private int frame = -1;

    public static void Ignite(Vector3 pos, float size, float life)
    {
        if (BossExplosion.Sheet == null || Burning >= Limit) return;
        GameObject go = BossFx.QuadObject("WreckFire", BossExplosion.Sheet);
        var f = go.AddComponent<WreckFire>();
        f.rend = go.GetComponent<MeshRenderer>();
        f.block = new MaterialPropertyBlock();
        f.size = size;
        f.life = life;
        f.phase = Random.Range(0f, 10f);
        go.transform.position = pos + Vector3.up * size * 0.4f;
        all.Add(f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float fade = Mathf.Clamp01((life - age) / 2f) * Mathf.Clamp01(age / 0.4f);
        if (age >= life) { Destroy(gameObject); return; }
        int f = Loop[Mathf.FloorToInt((age + phase) * 12f) % Loop.Length];
        if (f != frame)
        {
            frame = f;
            rend.GetPropertyBlock(block);
            block.SetVector(StId, SpriteSheet.FrameST(f, BossExplosion.Columns, BossExplosion.Rows));
            rend.SetPropertyBlock(block);
        }
        float s = size * fade * (1f + Mathf.Sin((age + phase) * 9f) * 0.08f);
        transform.localScale = new Vector3(s * 0.72f, s, 1f);
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 look = transform.position - cam.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
    }

    void OnDestroy() => all.Remove(this);
}
