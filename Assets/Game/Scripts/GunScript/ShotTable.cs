using System;
using System.Threading;

/// <summary>
/// Таблица кучности дробовика методом Монте-Карло (МДК.01.04 ПЗ-4, вычислительная обработка, CPU-bound):
/// для каждой дистанции из набора считает, сколько дробин из S выстрелов по 12 дробин попадает в круглую мишень.
/// По таблице видно, на какой дистанции дробовик ещё эффективен (используется при настройке разброса и урона).
/// </summary>
/// <remarks>
/// <para>Разброс — та же модель, что в <see cref="Weapon.SpreadDirection"/>: угол от оси θ = √u · конус,
/// поворот φ = 2πv, u и v равномерны на [0, 1). На дистанции d дробина смещена на (tg θ cos φ, tg θ sin φ) · d;
/// она попадает в мишень радиуса r, центр которой на <see cref="TargetOffsetY"/> ниже точки прицела.</para>
/// <para>Случайные числа выстрела выводятся из его номера (хеш-функция), а не из общего генератора:
/// результат не зависит от числа потоков и порядка обработки, поэтому последовательная и параллельные версии
/// дают одинаковые целые счётчики (проверяется тестами и в пробе).</para>
/// <para>Чистый C#: не зависит от Unity и проверяется EditMode-тестами; параллельная версия на системе задач Unity —
/// <c>ShotTableJobs</c>, версии с разделяемым состоянием — <see cref="ShotTableRace"/>.</para>
/// </remarks>
public static class ShotTable
{
    public const int Pellets = 12;

    /// <summary>Дистанции по умолчанию: 1, 2, …, 32 м.</summary>
    public static float[] DefaultDistances()
    {
        var d = new float[32];
        for (int i = 0; i < d.Length; i++) d[i] = i + 1;
        return d;
    }

    /// <summary>Псевдослучайное 32-битное число из номера выстрела и дробины (lowbias32, Chris Wellons).</summary>
    public static uint Hash(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352dU;
        x ^= x >> 15;
        x *= 0x846ca68bU;
        x ^= x >> 16;
        return x;
    }

    private static float Unit(uint h) => (h >> 8) * (1f / 16777216f);   // [0, 1), 24 бита

    /// <summary>Смещение центра мишени от оси прицела по вертикали, м (прицел чуть выше центра).</summary>
    public const float TargetOffsetY = 0.15f;

    /// <summary>Направление дробины <paramref name="pellet"/> выстрела <paramref name="shot"/> при конусе <paramref name="coneRad"/>:
    /// смещение на дистанции 1 м по горизонтали (<paramref name="tx"/>) и вертикали (<paramref name="ty"/>).</summary>
    public static void PelletOffset(int shot, int pellet, float coneRad, out float tx, out float ty)
    {
        uint key = (uint)shot * 2654435761U ^ (uint)pellet * 40503U;
        float u = Unit(Hash(key));
        float v = Unit(Hash(key ^ 0x9e3779b9U));
        float theta = MathF.Sqrt(u) * coneRad;
        float phi = 2f * MathF.PI * v;
        float t = MathF.Tan(theta);
        tx = t * MathF.Cos(phi);
        ty = t * MathF.Sin(phi);
    }

    /// <summary>Попала ли дробина со смещением (<paramref name="tx"/>, <paramref name="ty"/>) в мишень радиуса <paramref name="radius"/> на дистанции <paramref name="distance"/>.</summary>
    public static bool Hits(float tx, float ty, float distance, float radius)
    {
        float x = tx * distance, y = ty * distance - TargetOffsetY;
        return x * x + y * y <= radius * radius;
    }

    /// <summary>
    /// Добавляет в <paramref name="hits"/>[k] попадания выстрелов [from, to) на дистанции distances[k].
    /// Счётчики только этого вызова: общих данных нет (ядро для всех версий).
    /// </summary>
    public static void Accumulate(int from, int to, float coneRad, float radius, float[] distances, long[] hits)
    {
        int d = distances.Length;
        for (int shot = from; shot < to; shot++)
        {
            for (int p = 0; p < Pellets; p++)
            {
                PelletOffset(shot, p, coneRad, out float tx, out float ty);
                for (int k = 0; k < d; k++)
                    if (Hits(tx, ty, distances[k], radius)) hits[k]++;
            }
        }
    }

    /// <summary>Последовательная версия: все выстрелы в одном потоке.</summary>
    public static long[] Sequential(int shots, float coneDeg, float radius, float[] distances)
    {
        var hits = new long[distances.Length];
        Accumulate(0, shots, coneDeg * MathF.PI / 180f, radius, distances, hits);
        return hits;
    }

    /// <summary>Граница части <paramref name="part"/> из <paramref name="parts"/> при делении <paramref name="shots"/> выстрелов поровну.</summary>
    public static int Bound(int shots, int parts, int part) => (int)((long)shots * part / parts);

    /// <summary>Сумма счётчиков (контроль совпадения версий).</summary>
    public static long Checksum(long[] hits)
    {
        long s = 0;
        foreach (long h in hits) s += h;
        return s;
    }
}

/// <summary>
/// Эксперимент с разделяемым изменяемым состоянием (МДК.01.04 ПЗ-4, Р4): потоки считают таблицу кучности,
/// складывая попадания и промахи в общую сводку. Инвариант: попадания + промахи = выстрелы × 12 × число дистанций.
/// </summary>
public static class ShotTableRace
{
    public enum Variant { Racy, Lock, Interlocked, Local }

    /// <summary>Сводка серии: попадания по дистанциям и общее число промахов.</summary>
    public sealed class Summary
    {
        public long[] Hits;
        public long Misses;
        public long Expected;
        public long Actual => ShotTable.Checksum(Hits) + Misses;
        public bool InvariantHolds => Actual == Expected;
    }

    /// <summary>Посчитать таблицу на <paramref name="threads"/> потоках с выбранным способом обновления сводки.</summary>
    /// <param name="windowSpins">Искусственная пауза между чтением и записью счётчика (только <see cref="Variant.Racy"/>), итераций.</param>
    public static Summary Run(Variant variant, int shots, int threads, float coneDeg, float radius, float[] distances, int windowSpins = 0)
    {
        if (threads < 1) throw new ArgumentOutOfRangeException(nameof(threads));
        float cone = coneDeg * MathF.PI / 180f;
        int d = distances.Length;
        var summary = new Summary { Hits = new long[d], Expected = (long)shots * ShotTable.Pellets * d };
        long[] misses = new long[1];   // общий счётчик промахов (массив -- чтобы передать по ссылке в Interlocked)
        object gate = new object();
        var workers = new Thread[threads];

        for (int w = 0; w < threads; w++)
        {
            int from = ShotTable.Bound(shots, threads, w), to = ShotTable.Bound(shots, threads, w + 1);
            workers[w] = new Thread(() =>
            {
                long[] localHits = variant == Variant.Local ? new long[d] : null;
                long localMisses = 0;
                for (int shot = from; shot < to; shot++)
                {
                    for (int p = 0; p < ShotTable.Pellets; p++)
                    {
                        ShotTable.PelletOffset(shot, p, cone, out float tx, out float ty);
                        for (int k = 0; k < d; k++)
                        {
                            bool hit = ShotTable.Hits(tx, ty, distances[k], radius);
                            switch (variant)
                            {
                                case Variant.Racy:
                                    // чтение -> (окно) -> запись: обновление другого потока между ними теряется
                                    if (hit)
                                    {
                                        long v = summary.Hits[k];
                                        for (int s = 0; s < windowSpins; s++) Thread.SpinWait(1);
                                        summary.Hits[k] = v + 1;
                                    }
                                    else misses[0] = misses[0] + 1;
                                    break;
                                case Variant.Lock:
                                    lock (gate) { if (hit) summary.Hits[k]++; else misses[0]++; }
                                    break;
                                case Variant.Interlocked:
                                    if (hit) Interlocked.Increment(ref summary.Hits[k]); else Interlocked.Increment(ref misses[0]);
                                    break;
                                default:   // Local: сводка закреплена за потоком
                                    if (hit) localHits[k]++; else localMisses++;
                                    break;
                            }
                        }
                    }
                }
                if (variant == Variant.Local)
                {
                    // объединение: один короткий участок под блокировкой на поток, а не на каждое попадание
                    lock (gate)
                    {
                        for (int k = 0; k < d; k++) summary.Hits[k] += localHits[k];
                        misses[0] += localMisses;
                    }
                }
            }) { IsBackground = true, Name = "ShotTable-" + w };
        }
        foreach (Thread t in workers) t.Start();
        foreach (Thread t in workers) t.Join();
        summary.Misses = misses[0];
        return summary;
    }
}
