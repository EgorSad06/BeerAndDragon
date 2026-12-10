using System.Collections.Generic;
using UnityEngine;

// Правила ритм-боя со Свинтусом (без картинок -- их рисует PigRhythmUi, проверяют тесты).
// Четыре дорожки (D F J K), ноты падают к линии; нажал клавишу дорожки около момента ноты -- попадание:
// чем точнее, тем сильнее удар по Свинтусу и больше очков; серия (COMBO) растёт, промах её сжигает.
// Не нажал до конца окна -- промах (Свинтус бьёт взрывом по ковру). Нажал мимо нот -- ничего.
// Ноты -- из самой песни: Detect ищет удары (бочка и хлопки), сетку долей и ставит ноты на сильные доли и восьмые.
public class PigRhythm
{
    public enum Grade { None, Miss, Good, Great, Perfect }

    public struct Note
    {
        public float time;
        public int lane;
        public Note(float time, int lane) { this.time = time; this.lane = lane; }
    }

    public const int Lanes = 4;
    public const float PerfectWindow = 0.05f, GreatWindow = 0.1f, GoodWindow = 0.15f;

    public readonly List<Note> notes;
    public readonly bool[] done;          // нота сыграна или пропущена
    public int Score { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int Hits { get; private set; }
    public int Misses { get; private set; }
    public Grade Last { get; private set; }
    public int Remaining { get; private set; }
    public bool Finished => Remaining == 0;

    private int first;                    // все ноты до first уже done

    public PigRhythm(List<Note> notes)
    {
        this.notes = notes;
        notes.Sort((a, b) => a.time.CompareTo(b.time));
        done = new bool[notes.Count];
        Remaining = notes.Count;
    }

    public static Grade Judge(float error)
    {
        float e = Mathf.Abs(error);
        if (e <= PerfectWindow) return Grade.Perfect;
        if (e <= GreatWindow) return Grade.Great;
        if (e <= GoodWindow) return Grade.Good;
        return Grade.None;
    }

    // Сила удара по Свинтусу (в «базовых» ударах) и очки
    public static float Power(Grade g) => g == Grade.Perfect ? 1.15f : g == Grade.Great ? 1f : g == Grade.Good ? 0.6f : 0f;
    public static int Points(Grade g, int combo) =>
        (g == Grade.Perfect ? 300 : g == Grade.Great ? 200 : g == Grade.Good ? 100 : 0) * (10 + Mathf.Min(combo, 50) / 5) / 10;

    // Нажали дорожку lane в момент now: попадание по ближайшей несыгранной ноте этой дорожки (или None)
    public Grade Press(int lane, float now, out int index)
    {
        index = -1;
        float best = float.MaxValue;
        for (int i = first; i < notes.Count; i++)
        {
            if (notes[i].time - now > GoodWindow) break;
            if (done[i] || notes[i].lane != lane) continue;
            float e = Mathf.Abs(now - notes[i].time);
            if (e < best) { best = e; index = i; }
        }
        if (index < 0) return Grade.None;
        Grade g = Judge(now - notes[index].time);
        if (g == Grade.None) { index = -1; return g; }
        Close(index);
        Hits++;
        Combo++;
        MaxCombo = Mathf.Max(MaxCombo, Combo);
        Score += Points(g, Combo);
        Last = g;
        return g;
    }

    // Время идёт: ноты, у которых окно кончилось, -- промахи. Возвращает, сколько новых промахов
    public int Tick(float now)
    {
        int missed = 0;
        for (int i = first; i < notes.Count; i++)
        {
            if (notes[i].time + GoodWindow >= now) break;
            if (done[i]) continue;
            Close(i);
            missed++;
        }
        if (missed > 0)
        {
            Misses += missed;
            Combo = 0;
            Last = Grade.Miss;
        }
        return missed;
    }

    private void Close(int i)
    {
        done[i] = true;
        Remaining--;
        while (first < notes.Count && done[first]) first++;
    }

    // ---------------------------------------------------------------- ноты из песни

    public const float Hop = 512f;          // отсчётов на кадр огибающей

    // Огибающая ударов: рост энергии низов (бочка) + рост энергии верхов (хлопки, тарелки)
    public static float[] Onsets(float[] mono, int rate, out float frameTime)
    {
        int hop = (int)Hop;
        int n = mono.Length / hop;
        frameTime = hop / (float)rate;
        var low = new float[n];
        var high = new float[n];
        float lp = 0f, a = 1f - Mathf.Exp(-2f * Mathf.PI * 150f / rate);   // однополюсный НЧ-фильтр ~150 Гц
        for (int f = 0; f < n; f++)
        {
            double el = 0, eh = 0;
            for (int k = f * hop; k < (f + 1) * hop; k++)
            {
                lp += a * (mono[k] - lp);
                float hp = mono[k] - lp;
                el += lp * lp;
                eh += hp * hp;
            }
            low[f] = Mathf.Log(1e-6f + (float)(el / hop));
            high[f] = Mathf.Log(1e-6f + (float)(eh / hop));
        }
        var env = new float[n];
        for (int f = 1; f < n; f++)
            env[f] = Mathf.Max(0f, low[f] - low[f - 1]) + 0.6f * Mathf.Max(0f, high[f] - high[f - 1]);
        return env;
    }

    // Период доли (сек) по автокорреляции огибающей: 70..190 ударов в минуту
    public static float BeatPeriod(float[] env, float frameTime)
    {
        int minLag = Mathf.RoundToInt(60f / 190f / frameTime), maxLag = Mathf.RoundToInt(60f / 70f / frameTime);
        float best = float.MinValue;
        int bestLag = minLag;
        for (int lag = minLag; lag <= maxLag && lag < env.Length; lag++)
        {
            double s = 0;
            for (int i = lag; i < env.Length; i++) s += env[i] * env[i - lag];
            s /= env.Length - lag;
            if (s > best) { best = (float)s; bestLag = lag; }
        }
        return bestLag * frameTime;
    }

    // Сетка долей: период (точнее кадра огибающей -- иначе за минуту сетка уезжает) и фаза, при которых сумма
    // ударов на долях наибольшая
    public static void Grid(float[] env, float ft, out float period, out float phase)
    {
        float coarse = BeatPeriod(env, ft);
        float total = env.Length * ft;
        var smooth = new float[env.Length];                     // чуть размытая огибающая: сумма плавно зависит от сдвига
        for (int i = 0; i < env.Length; i++)
            smooth[i] = env[i] * 0.5f + (i > 0 ? env[i - 1] * 0.25f : 0f) + (i + 1 < env.Length ? env[i + 1] * 0.25f : 0f);
        period = coarse;
        phase = 0f;
        float best = float.MinValue;
        for (int pi = -40; pi <= 40; pi++)
        {
            float p = coarse + pi * ft / 40f;
            for (int ph = 0; ph < 48; ph++)
            {
                float start = p * ph / 48f, sum = 0f;
                for (float t = start; t < total; t += p) sum += Sample(smooth, t / ft);
                if (sum > best) { best = sum; period = p; phase = start; }
            }
        }
    }

    // Ноты: сетка долей (период и фаза -- по огибающей), на доле нота, если там есть удар; на восьмой -- если удар сильный.
    // Дорожки -- «узором»: соседние ноты на разных дорожках, на самых сильных долях -- аккорд из двух.
    public static List<Note> Detect(float[] mono, int rate, int seed = 7, float startAfter = 1.5f)
    {
        float[] env = Onsets(mono, rate, out float ft);
        var notes = new List<Note>();
        if (env.Length < 16) return notes;
        Grid(env, ft, out float period, out float bestPhase);

        // порог силы удара -- по самим долям: на доле нота, если удар хотя бы в полсилы обычного,
        // на восьмой -- только если удар почти как на доле
        var strengths = new List<float>();
        for (float t = bestPhase; t < env.Length * ft; t += period) strengths.Add(Peak(env, ft, t));
        strengths.Sort();
        float median = strengths.Count > 0 ? strengths[strengths.Count / 2] : 0f;
        float strong = strengths.Count > 0 ? strengths[(int)(strengths.Count * 0.9f)] : 0f;

        var rng = new System.Random(seed);
        int lastLane = -1, half = 0;
        for (float t = bestPhase; t < env.Length * ft - 0.2f; t += period * 0.5f, half++)
        {
            if (t < startAfter) continue;
            float s = Peak(env, ft, t);
            bool onBeat = half % 2 == 0;
            if (s < median * (onBeat ? 0.5f : 0.8f) || s <= 1e-4f) continue;
            int lane = rng.Next(Lanes);
            if (lane == lastLane) lane = (lane + 1 + rng.Next(Lanes - 1)) % Lanes;
            notes.Add(new Note(t, lane));
            if (onBeat && s >= strong && rng.NextDouble() < 0.45)
                notes.Add(new Note(t, (lane + 1 + rng.Next(Lanes - 1)) % Lanes));   // аккорд
            lastLane = lane;
        }
        return notes;
    }

    static float Sample(float[] e, float f)
    {
        int i = Mathf.FloorToInt(f);
        if (i < 0 || i + 1 >= e.Length) return 0f;
        return Mathf.Lerp(e[i], e[i + 1], f - i);
    }

    // Сила удара около момента t (максимум огибающей в ±40 мс)
    static float Peak(float[] env, float ft, float t)
    {
        int c = Mathf.RoundToInt(t / ft), r = Mathf.Max(1, Mathf.RoundToInt(0.04f / ft));
        float m = 0f;
        for (int i = Mathf.Max(0, c - r); i <= Mathf.Min(env.Length - 1, c + r); i++) m = Mathf.Max(m, env[i]);
        return m;
    }

    public static float[] Mono(float[] interleaved, int channels)
    {
        if (channels <= 1) return interleaved;
        var m = new float[interleaved.Length / channels];
        for (int i = 0; i < m.Length; i++)
        {
            float s = 0f;
            for (int c = 0; c < channels; c++) s += interleaved[i * channels + c];
            m[i] = s / channels;
        }
        return m;
    }
}
