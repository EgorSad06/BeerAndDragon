using Unity.Collections;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;

/// <summary>
/// Параллельная версия <see cref="ShotTable"/> на системе задач Unity (Job System) — МДК.01.04 ПЗ-4, Р1.
/// </summary>
/// <remarks>
/// <para>Разбиение: S выстрелов делятся на <c>parts</c> непрерывных диапазонов поровну (<see cref="ShotTable.Bound"/>);
/// диапазон — один индекс <see cref="IJobParallelFor"/> (пакет из одного индекса), задачи забирают рабочие потоки
/// и главный поток во время <c>Complete</c>.</para>
/// <para>Общие данные: дистанции — только чтение; результаты — массив <c>parts × D</c>, каждая часть пишет только
/// в свою строку (поэтому снято ограничение записи по индексу). Объединение — сложение строк в главном потоке
/// после <c>Complete</c>. Число исполнителей задаётся <see cref="JobsUtility.JobWorkerCount"/> = p − 1
/// (плюс главный поток).</para>
/// <para>Без Burst: та же управляемая функция, что в последовательной версии, — сравнивается организация исполнения,
/// а не компилятор.</para>
/// </remarks>
public static class ShotTableJobs
{
    private struct ChunkJob : IJobParallelFor
    {
        public int Shots, Parts;
        public float ConeRad, Radius;
        [ReadOnly] public NativeArray<float> Distances;
        [NativeDisableParallelForRestriction] public NativeArray<long> Partial;   // строка part — только эта часть

        public void Execute(int part)
        {
            int d = Distances.Length;
            int from = ShotTable.Bound(Shots, Parts, part), to = ShotTable.Bound(Shots, Parts, part + 1);
            // То же ядро, что у последовательной версии (ShotTable.Accumulate), на локальных управляемых массивах:
            // сравнивается организация исполнения, а не способ доступа к данным (без Burst чтение NativeArray
            // во внутреннем цикле в Mono заметно дороже обычного массива -- первая версия задачи, ПЗ-4).
            float[] dist = Distances.ToArray();
            var local = new long[d];
            ShotTable.Accumulate(from, to, ConeRad, Radius, dist, local);
            int row = part * d;
            for (int k = 0; k < d; k++) Partial[row + k] = local[k];
        }
    }

    /// <summary>Посчитать таблицу на <paramref name="threads"/> исполнителях, разбив работу на <paramref name="parts"/> частей.</summary>
    /// <param name="parts">Число частей; 0 — по числу исполнителей.</param>
    public static long[] Parallel(int shots, float coneDeg, float radius, float[] distances, int threads, int parts = 0)
    {
        if (threads < 1) threads = 1;
        if (parts <= 0) parts = threads;
        int d = distances.Length;
        int savedWorkers = JobsUtility.JobWorkerCount;
        JobsUtility.JobWorkerCount = System.Math.Max(0, System.Math.Min(threads - 1, JobsUtility.JobWorkerMaximumCount));
        var dist = new NativeArray<float>(distances, Allocator.TempJob);
        var partial = new NativeArray<long>(parts * d, Allocator.TempJob, NativeArrayOptions.ClearMemory);
        try
        {
            var job = new ChunkJob
            {
                Shots = shots, Parts = parts, ConeRad = coneDeg * System.MathF.PI / 180f, Radius = radius,
                Distances = dist, Partial = partial,
            };
            job.Schedule(parts, 1).Complete();

            var hits = new long[d];
            for (int part = 0; part < parts; part++)
                for (int k = 0; k < d; k++) hits[k] += partial[part * d + k];
            return hits;
        }
        finally
        {
            dist.Dispose();
            partial.Dispose();
            JobsUtility.JobWorkerCount = savedWorkers;
        }
    }

    /// <summary>Сколько рабочих потоков системы задач сейчас задано (для журнала условий).</summary>
    public static int Workers => JobsUtility.JobWorkerCount;
}
