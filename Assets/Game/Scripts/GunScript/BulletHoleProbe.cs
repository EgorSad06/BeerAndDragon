using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Воспроизводимый прогон модуля-кандидата (ПЗ-2, ADR-002): аргумент запуска <c>-decalProbe N</c>.
/// Ставит N декалей через того же потребителя <see cref="BulletHoles"/>, что и выстрелы, в фиксированные точки
/// (сетка под уровнем, вне поля зрения), и пишет в журнал реализацию пула, счётчики, выделенную память и время.
/// Вход одинаковый при каждом запуске, поэтому результаты разных реализаций можно сравнивать.
/// </summary>
/// <remarks>
/// С ПЗ-3/ПЗ-4 МДК.01.04 прогон выполняется серией (<see cref="ProbeOptions"/>: <c>-probeRepeat</c>, <c>-probeWarmup</c>,
/// <c>-probeOut</c> и др.), строки серии пишутся в CSV через <see cref="ProbeReport"/>. Без этих аргументов — один замер,
/// как раньше. Лимит декалей задаётся параметром конфигурации <c>decalLimit</c> (CR-001).
/// </remarks>
public static class BulletHoleProbe
{
    public const string Arg = "-decalProbe";

    /// <summary>Столбцы отчёта серии.</summary>
    public static readonly string[] Header = { "rep", "pool", "n", "capacity", "created", "active", "recycled", "heapPlusBytes", "timeMs" };

    /// <summary>Результат одного замера.</summary>
    public struct Result
    {
        public string Pool;
        public int N, Capacity, Created, Active, Recycled;
        public long HeapPlus;     // -1 — не измерено (сборщик мусора сработал во время прогона)
        public double TimeMs;
    }

    /// <summary>Выполнить прогон, если задан <c>-decalProbe N</c>. Возвращает <c>true</c>, если прогон был.</summary>
    public static bool RunIfRequested(BulletHoles holes, string[] args)
    {
        if (holes == null || args == null) return false;
        string value = GameLog.ArgValue(args, Arg);
        if (value == null) return false;
        if (!int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) || n <= 0)
        {
            GameLog.Error("Probe", $"{Arg} {value} -- ожидается целое число > 0");
            return true;
        }

        ProbeOptions options = ProbeOptions.Parse(args);
        if (options.Repeat == 1 && options.Warmup == 0 && options.OutPath == null && !options.Quit && options.Delay <= 0f)
        {
            Run(holes, n);   // прежний режим ПЗ-2: один замер в журнал
            return true;
        }
        float now = Time.time;
        ProbeRunner.Begin("decalProbe", Header, rep =>
        {
            Result r = Measure(holes, n, now);
            return new object[] { rep, r.Pool, r.N, r.Capacity, r.Created, r.Active, r.Recycled, r.HeapPlus, r.TimeMs };
        }, options);
        return true;
    }

    /// <summary>Один замер с записью в журнал (формат ПЗ-2).</summary>
    public static void Run(BulletHoles holes, int n)
    {
        if (holes == null) throw new ArgumentNullException(nameof(holes));
        Result r = Measure(holes, n, Time.time);
        GameLog.Info("Probe", $"decalProbe: pool={r.Pool} N={r.N} capacity={r.Capacity} " +
                              $"created={r.Created} active={r.Active} recycled={r.Recycled} " +
                              $"heap+={(r.HeapPlus >= 0 ? r.HeapPlus + " Б" : "н/д")} time={r.TimeMs:0.000} мс");
    }

    /// <summary>Один замер: прогрев на Capacity постановок, затем N постановок под секундомером.</summary>
    public static Result Measure(BulletHoles holes, int n, float now)
    {
        if (holes == null) throw new ArgumentNullException(nameof(holes));
        IObjectPool<GameObject> pool = holes.Pool;

        // Прогрев: первый проход по коду (JIT, инициализация типов) не измеряем
        for (int i = 0; i < pool.Capacity; i++) holes.Place(Point(i), Vector3.up, 0f, now);

        // Прирост используемой кучи Mono за прогон. GC.GetAllocatedBytesForCurrentThread в Mono плеера Unity
        // всегда 0, поэтому берём размер кучи; сборщик мусора во время прогона уменьшил бы его -- тогда "н/д".
        GC.Collect();
        long before = Profiler.GetMonoUsedSizeLong();
        int gcBefore = GC.CollectionCount(0);
        int recycledStart = pool.Recycled;
        Stopwatch sw = Stopwatch.StartNew();
        for (int i = 0; i < n; i++) holes.Place(Point(i), Vector3.up, i * 37 % 360, now);
        sw.Stop();
        long after = Profiler.GetMonoUsedSizeLong();
        bool gcRan = GC.CollectionCount(0) != gcBefore || after < before;

        return new Result
        {
            Pool = pool.GetType().Name.Replace("`1", "", StringComparison.Ordinal),
            N = n,
            Capacity = pool.Capacity,
            Created = pool.CreatedTotal,
            Active = pool.CountActive,
            Recycled = pool.Recycled - recycledStart,
            HeapPlus = before > 0 && !gcRan ? after - before : -1,
            TimeMs = sw.Elapsed.TotalMilliseconds,
        };
    }

    private static Vector3 Point(int i) => new Vector3(i % 50 * 0.2f, -500f, i / 50 % 50 * 0.2f);
}
