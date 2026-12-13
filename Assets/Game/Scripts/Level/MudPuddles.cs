using System;
using System.Collections.Generic;
using UnityEngine;

// Лужи грязи на тропе от ящика к пушке (Lvl3_Bridge, батарея ларперов): пока идёт мини-игра (running), каждая лужа
// живёт life секунд, потом высыхает (сжимается за dryTime) и появляется в новом месте тропы (растёт за growTime).
// Новое место -- в коридоре corridor вокруг линии from -> to, не ближе keepClearRadius к пушке и ящику и не впритык к другим лужам.
// Наступить можно только на «мокрую» лужу (Wetness > 0.35): высыхающая уже не скользит.
public class MudPuddles : MonoBehaviour
{
    public Transform[] puddles = new Transform[0];    // объекты луж (плоские цилиндры), переезжают при высыхании
    public Vector3 from, to;                         // тропа (мир)
    public float corridor = 2.4f;                    // полуширина тропы
    public float radius = 1.7f;                      // радиус лужи в полную силу (по нему -- поскользнуться)
    public Vector2 life = new Vector2(12f, 22f);     // секунд до начала высыхания
    public float dryTime = 3.5f, growTime = 2.5f;
    public Vector3[] keepClear = new Vector3[0];
    public float keepClearRadius = 3.5f;             // у пушки и ящика -- сухо
    public float minGap = 2.8f;                      // между центрами луж (лужа -- до 2.8 x 2.1 м: не касаются)
    public float moveAway = 3f;                      // высохла -- новая не ближе этого к прежнему месту
    public bool running;

    public int Dried { get; private set; }           // сколько раз какая-нибудь лужа высохла
    public event Action<int, Vector3> Moved;         // лужа i переехала в новую точку

    private Vector3[] full;                          // масштаб каждой лужи в полную силу
    private float[] wet;                             // 0 -- сухо, 1 -- полная лужа
    private float[] dryAt;                           // когда начнёт сохнуть
    private int[] phase;                             // 0 -- стоит, 1 -- сохнет, 2 -- растёт
    private readonly System.Random rnd = new System.Random();

    public int Count => puddles != null ? puddles.Length : 0;
    public float Wetness(int i) => wet != null && i >= 0 && i < wet.Length ? wet[i] : 0f;
    public Vector3 Center(int i) => puddles[i] != null ? puddles[i].position : Vector3.zero;

    // Центры луж сейчас (для LarpArtillery и проверок)
    public Vector3[] Centers()
    {
        var c = new Vector3[Count];
        for (int i = 0; i < c.Length; i++) c[i] = Center(i);
        return c;
    }

    void Awake()
    {
        Init();
    }

    private void Init()
    {
        if (full != null && full.Length == Count) return;
        full = new Vector3[Count];
        wet = new float[Count];
        dryAt = new float[Count];
        phase = new int[Count];
        for (int i = 0; i < Count; i++)
        {
            full[i] = puddles[i] != null ? puddles[i].localScale : Vector3.one;
            wet[i] = 1f;
            dryAt[i] = Time.time + Life() * (0.5f + 0.5f * i / Mathf.Max(1, Count));   // высыхают не все разом
        }
    }

    private float Life() => Mathf.Lerp(life.x, life.y, (float)rnd.NextDouble());

    // Лужа, в которую наступили (только мокрая), или -1
    public int Find(Vector3 pos)
    {
        Init();
        for (int i = 0; i < Count; i++)
        {
            if (puddles[i] == null || wet[i] < 0.35f) continue;
            Vector3 d = puddles[i].position - pos;
            d.y = 0f;
            if (d.magnitude < radius * wet[i]) return i;
        }
        return -1;
    }

    // Начать заново: все лужи полные, отсчёт сначала
    public void ResetAll()
    {
        Init();
        for (int i = 0; i < Count; i++)
        {
            wet[i] = 1f;
            phase[i] = 0;
            dryAt[i] = Time.time + Life() * (0.5f + 0.5f * i / Mathf.Max(1, Count));
            Apply(i);
        }
    }

    // Высушить лужу i сейчас (для проверок)
    public void DryNow(int i)
    {
        Init();
        if (i < 0 || i >= Count) return;
        dryAt[i] = Time.time;
        if (phase[i] == 0) phase[i] = 1;
    }

    void Update()
    {
        if (!running || Count == 0) return;
        Init();
        for (int i = 0; i < Count; i++)
        {
            if (puddles[i] == null) continue;
            switch (phase[i])
            {
                case 0:
                    if (Time.time >= dryAt[i]) phase[i] = 1;
                    break;
                case 1:
                    wet[i] = Mathf.Max(0f, wet[i] - Time.deltaTime / Mathf.Max(0.05f, dryTime));
                    if (wet[i] <= 0f)
                    {
                        Dried++;
                        puddles[i].position = NewSpot(i, puddles[i].position.y);
                        puddles[i].localRotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 180f, 0f);
                        phase[i] = 2;
                        Moved?.Invoke(i, puddles[i].position);
                    }
                    break;
                case 2:
                    wet[i] = Mathf.Min(1f, wet[i] + Time.deltaTime / Mathf.Max(0.05f, growTime));
                    if (wet[i] >= 1f)
                    {
                        phase[i] = 0;
                        dryAt[i] = Time.time + Life();
                    }
                    break;
            }
            Apply(i);
        }
    }

    private void Apply(int i)
    {
        if (puddles[i] == null) return;
        float k = wet[i];
        puddles[i].localScale = new Vector3(full[i].x * k, full[i].y, full[i].z * k);
        bool show = k > 0.02f;
        if (puddles[i].gameObject.activeSelf != show) puddles[i].gameObject.SetActive(show);
    }

    // Новая точка на тропе: в коридоре, не у пушки/ящика, не впритык к другим лужам и не ближе moveAway к прежнему
    // месту этой лужи. Идеальной точки не нашлось (тропа короткая, луж три) -- лучшая из тех, что ушли от прежнего места
    // (переезд важнее зазоров); совсем нет таких -- просто лучшая.
    public Vector3 NewSpot(int self, float y)
    {
        Vector3 along = to - from;
        along.y = 0f;
        Vector3 side = Vector3.Cross(Vector3.up, along.normalized);
        Vector3 old = self >= 0 && self < Count && puddles[self] != null ? puddles[self].position : from + along * 0.5f;
        Vector3 best = from + along * 0.5f, bestMoved = best;
        float bestScore = float.MinValue, bestMovedScore = float.MinValue;
        for (int tries = 0; tries < 60; tries++)
        {
            Vector3 p = from + along * Mathf.Lerp(0.08f, 0.95f, (float)rnd.NextDouble()) + side * (((float)rnd.NextDouble() * 2f - 1f) * corridor);
            p.y = y;
            float score = float.MaxValue;
            foreach (Vector3 k in keepClear) score = Mathf.Min(score, Flat(p - k) - keepClearRadius);
            for (int j = 0; j < Count; j++)
                if (j != self && puddles[j] != null) score = Mathf.Min(score, Flat(p - puddles[j].position) - minGap);
            float away = Flat(p - old) - moveAway;
            if (Mathf.Min(score, away) >= 0f) return p;
            if (away >= 0f && score > bestMovedScore) { bestMovedScore = score; bestMoved = p; }
            if (Mathf.Min(score, away) > bestScore) { bestScore = Mathf.Min(score, away); best = p; }
        }
        Vector3 pick = bestMovedScore > float.MinValue ? bestMoved : best;
        pick.y = y;
        return pick;
    }

    private static float Flat(Vector3 d)
    {
        d.y = 0f;
        return d.magnitude;
    }
}
