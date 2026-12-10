using System.Collections.Generic;
using UnityEngine;

// Правила мини-игры йоги (без картинок -- их проверяют тесты, рисует YogaMiniGame).
// Ноты идут по очереди, у каждой свой момент time -- когда сжимающееся кольцо ложится на круг:
//  - тыкалка (круг): клик по кругу около этого момента -- очки: чем точнее, тем больше, с серией -- больше (до двойных);
//  - тянулка (slider): клик по голове -- как по кругу, дальше кнопку держать и вести курсор за шариком, который катится
//    по дорожке (кривая Безье pos -> ctrl -> end) length секунд. Довёл до конца -- ещё очки (чем больше времени курсор
//    был на шарике, тем больше); отпустил раньше -- сорвался: промах, серия сгорает.
// Не успел до конца окна -- промах. Слишком рано или мимо круга -- ничего не происходит.
// Поле -- прямоугольник 0..1 по обеим осям (YogaMiniGame растягивает его на середину экрана).
public class YogaRhythm
{
    public enum Grade { None, Miss, Meh, Good, Perfect }

    public struct Note
    {
        public float time;
        public Vector2 pos;
        public int number;
        public bool slider;
        public Vector2 ctrl, end;      // тянулка: изгиб и конец дорожки
        public float length;           // тянулка: сколько секунд катится шарик

        public float EndTime => slider ? time + length : time;

        // Где шарик тянулки в долю пути t (0..1); у круга -- сам круг
        public Vector2 PointAt(float t) => slider ? Bezier(pos, ctrl, end, Mathf.Clamp01(t)) : pos;
    }

    public const float PerfectWindow = 0.07f, GoodWindow = 0.15f, MehWindow = 0.25f;
    public const float ReleaseGrace = 0.12f;       // отпустил тянулку за столько до конца -- не срыв
    public const int Goal = 10000;                 // «SCORE n/10000»: без промахов набирается ~19000
    public const int ComboCap = 10;                // с 10-й серии очки двойные

    public readonly List<Note> notes;
    public int Next { get; private set; }
    public int Score { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int Hits { get; private set; }
    public int Misses { get; private set; }
    public bool Sliding { get; private set; }      // голову текущей тянулки нажали, ведём шарик
    public float Tracked { get; private set; }     // сколько секунд курсор был на шарике
    public bool Finished => Next >= notes.Count;

    public YogaRhythm(List<Note> notes) { this.notes = notes; }

    public static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    public static int BasePoints(Grade g) => g == Grade.Perfect ? 300 : g == Grade.Good ? 100 : g == Grade.Meh ? 50 : 0;

    public static int Points(Grade g, int combo) => BasePoints(g) * (10 + Mathf.Clamp(combo, 0, ComboCap)) / 10;

    // error -- насколько клик раньше (минус) или позже (плюс) момента круга
    public static Grade Judge(float error)
    {
        float e = Mathf.Abs(error);
        return e <= PerfectWindow ? Grade.Perfect : e <= GoodWindow ? Grade.Good : e <= MehWindow ? Grade.Meh : Grade.None;
    }

    // Доля времени на шарике -> оценка конца тянулки
    public static Grade TailGrade(float trackedShare) =>
        trackedShare >= 0.85f ? Grade.Perfect : trackedShare >= 0.55f ? Grade.Good : Grade.Meh;

    // Клик в момент now; onCircle -- попал ли курсор в текущий круг (голову тянулки)
    public Grade Click(float now, bool onCircle)
    {
        if (Finished || Sliding || !onCircle) return Grade.None;
        Note n = notes[Next];
        Grade g = Judge(now - n.time);
        if (g == Grade.None) return Grade.None;    // рано (поздно не бывает: такую ноту Tick уже снял)
        Hit(g);
        if (n.slider)
        {
            Sliding = true;
            Tracked = 0f;
        }
        else Next++;
        return g;
    }

    // Каждый кадр, пока ведём тянулку: held -- кнопка зажата, onBall -- курсор на шарике.
    // Возвращает Miss -- сорвался, оценку -- довёл до конца, None -- ещё едем (или не тянем)
    public Grade Slide(float now, float dt, bool held, bool onBall)
    {
        if (!Sliding) return Grade.None;
        Note n = notes[Next];
        bool atEnd = now >= n.EndTime - ReleaseGrace;
        if (!held && !atEnd)
        {
            Sliding = false;
            Next++;
            Misses++;
            Combo = 0;
            return Grade.Miss;
        }
        if (held && onBall) Tracked += Mathf.Max(0f, dt);
        if (now < n.EndTime && held) return Grade.None;
        Sliding = false;
        Next++;
        Grade g = TailGrade(n.length > 0f ? Tracked / n.length : 1f);
        Hit(g);
        return g;
    }

    private void Hit(Grade g)
    {
        Score += Points(g, Combo);
        Combo++;
        MaxCombo = Mathf.Max(MaxCombo, Combo);
        Hits++;
    }

    // Время идёт: ноты, окно которых прошло без клика, -- промахи. Возвращает, сколько нот сгорело за этот вызов
    public int Tick(float now)
    {
        int missed = 0;
        while (!Finished && !Sliding && now - notes[Next].time > MehWindow)
        {
            Next++;
            Misses++;
            Combo = 0;
            missed++;
        }
        return missed;
    }

    // Схема: count нот, первая -- в момент start; шаг между ними от slow к концу плавно уменьшается до fast.
    // Каждая sliderEvery-я нота (4-я, 8-я...) -- тянулка: дорожка 0.22..0.38 поля с изгибом, катится 0.9..0.7 с;
    // следующая нота -- после её конца. Каждая следующая -- недалеко от конца предыдущей (0.18..0.34 поля), внутри
    // поля с отступом margin. Номера -- 1..groupSize по кругу (связками). sliderEvery 0 -- только круги.
    public static List<Note> Chart(int count, float start, float slow, float fast, int seed, float margin = 0.12f,
                                   int groupSize = 5, int sliderEvery = 4)
    {
        var rng = new System.Random(seed);
        var list = new List<Note>(count);
        Vector2 p = new Vector2(0.3f, 0.5f);
        float t = start;
        for (int i = 0; i < count; i++)
        {
            float k = count > 1 ? (float)i / (count - 1) : 0f;
            if (i > 0)
            {
                Note prev = list[i - 1];
                p = Step(rng, prev.slider ? prev.end : prev.pos, 0.18f, 0.34f, margin);
                t = prev.EndTime + Mathf.Lerp(slow, fast, k);
            }
            var n = new Note { time = t, pos = p, number = i % Mathf.Max(1, groupSize) + 1 };
            if (sliderEvery > 0 && i % sliderEvery == sliderEvery - 1)
            {
                n.slider = true;
                n.end = Step(rng, p, 0.22f, 0.38f, margin);
                Vector2 mid = (p + n.end) * 0.5f, along = n.end - p;
                Vector2 side = new Vector2(-along.y, along.x).normalized * (rng.NextDouble() < 0.5 ? -1f : 1f);
                n.ctrl = Clamp(mid + side * Mathf.Lerp(0.05f, 0.14f, (float)rng.NextDouble()), margin);
                n.length = Mathf.Lerp(0.9f, 0.7f, k);
            }
            list.Add(n);
        }
        return list;
    }

    // Точка на расстоянии min..max от from в случайную сторону, внутри поля; не вышло -- ближе к середине
    private static Vector2 Step(System.Random rng, Vector2 from, float min, float max, float margin)
    {
        for (int k = 0; k < 40; k++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float d = Mathf.Lerp(min, max, (float)rng.NextDouble());
            Vector2 q = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            if (q.x >= margin && q.x <= 1f - margin && q.y >= margin && q.y <= 1f - margin) return q;
        }
        return Vector2.MoveTowards(from, new Vector2(0.5f, 0.5f), (min + max) * 0.5f);
    }

    private static Vector2 Clamp(Vector2 p, float margin) =>
        new Vector2(Mathf.Clamp(p.x, margin, 1f - margin), Mathf.Clamp(p.y, margin, 1f - margin));
}
