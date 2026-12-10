using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Пробы экспериментов МДК.01.04 ПЗ-4 в собранной игре (режим поставки). Все — серии через <see cref="ProbeRunner"/>
/// (<c>-probeRepeat</c>, <c>-probeWarmup</c>, <c>-probeOut</c>, <c>-probeQuit</c>…).
/// </summary>
/// <remarks>
/// <c>-cpuProbe S [-threads p]</c> — таблица кучности на S выстрелов: p = 0 — последовательная версия
/// (<see cref="ShotTable.Sequential"/>), p ≥ 1 — система задач (<see cref="ShotTableJobs.Parallel"/>).<br/>
/// <c>-raceProbe S -threads p -raceVariant racy|lock|interlocked|local [-raceWindow n]</c> — разделяемая сводка
/// (<see cref="ShotTableRace"/>), в отчёте — выполнение инварианта.<br/>
/// <c>-ioPrepare каталог [-ioFiles n] [-ioSizeKiB k]</c> — создать набор файлов и выйти;
/// <c>-ioProbe каталог -ioConcurrency k -ioCache warm|cold</c> — чтение набора (<see cref="IoProbe"/>).
/// </remarks>
public static class ExperimentProbes
{
    public const float ConeDeg = 6f, TargetRadius = 0.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        string[] args = Environment.GetCommandLineArgs();
        // С главным меню (коммит b3f901c) первой загружается сцена MainMenu, в которой нет оружия, -- прогон
        // -decalProbe не выполнялся, игра оставалась в меню (найдено при подготовке наблюдения, МДК.01.04 ПЗ-3).
        // Диагностический запуск сразу загружает игровую сцену; другую сцену можно задать аргументом -scene.
        string scene = GameLog.ArgValue(args, "-scene") ?? (GameLog.HasArg(args, "-decalProbe") ? "SampleScene" : null);
        if (scene != null && SceneManager.GetActiveScene().name != scene)
        {
            GameLog.Info("Probe", $"диагностический запуск: загружаю сцену {scene}");
            SceneManager.LoadScene(scene);
        }
        if (RunIfRequested(args)) GameLog.Info("Probe", "эксперимент запущен, условия: " + Conditions());
    }

    public static string Conditions() =>
        $"CPU {SystemInfo.processorType} логических {Environment.ProcessorCount} ({SystemInfo.processorCount}), " +
        $"рабочих потоков задач {ShotTableJobs.Workers}, {SystemInfo.operatingSystem}, Unity {Application.unityVersion}, " +
        $"сборка {BuildInfo.Full}, {(UnityEngine.Debug.isDebugBuild ? "Development" : "Release")}";

    public static bool RunIfRequested(string[] args)
    {
        ProbeOptions o = ProbeOptions.Parse(args);
        float[] distances = ShotTable.DefaultDistances();

        string cpu = GameLog.ArgValue(args, "-cpuProbe");
        if (cpu != null)
        {
            int shots = Math.Max(1, ProbeOptions.Int(args, "-cpuProbe", 100000));
            int p = Math.Max(0, ProbeOptions.Int(args, "-threads", 0));
            int parts = Math.Max(0, ProbeOptions.Int(args, "-parts", 0));
            ProbeRunner.Begin("cpuProbe", new[] { "rep", "variant", "p", "parts", "shots", "timeMs", "checksum" }, rep =>
            {
                var sw = Stopwatch.StartNew();
                long[] hits = p == 0 ? ShotTable.Sequential(shots, ConeDeg, TargetRadius, distances)
                                     : ShotTableJobs.Parallel(shots, ConeDeg, TargetRadius, distances, p, parts);
                sw.Stop();
                return new object[] { rep, p == 0 ? "seq" : "jobs", p, p == 0 ? 1 : (parts > 0 ? parts : p), shots, sw.Elapsed.TotalMilliseconds, ShotTable.Checksum(hits) };
            }, o);
            return true;
        }

        string race = GameLog.ArgValue(args, "-raceProbe");
        if (race != null)
        {
            int shots = Math.Max(1, ProbeOptions.Int(args, "-raceProbe", 100000));
            int p = Math.Max(1, ProbeOptions.Int(args, "-threads", 4));
            int window = Math.Max(0, ProbeOptions.Int(args, "-raceWindow", 0));
            string name = GameLog.ArgValue(args, "-raceVariant") ?? "racy";
            if (!Enum.TryParse(name, true, out ShotTableRace.Variant variant))
            {
                GameLog.Error("Probe", $"-raceVariant {name} -- ожидается racy, lock, interlocked или local");
                return true;
            }
            ProbeRunner.Begin("raceProbe", new[] { "rep", "variant", "p", "shots", "window", "timeMs", "expected", "actual", "invariant" }, rep =>
            {
                var sw = Stopwatch.StartNew();
                ShotTableRace.Summary s = ShotTableRace.Run(variant, shots, p, ConeDeg, TargetRadius, distances, window);
                sw.Stop();
                return new object[] { rep, variant.ToString().ToLowerInvariant(), p, shots, window, sw.Elapsed.TotalMilliseconds, s.Expected, s.Actual, s.InvariantHolds ? "ok" : "VIOLATED" };
            }, o);
            return true;
        }

        string prepare = GameLog.ArgValue(args, "-ioPrepare");
        if (prepare != null)
        {
            int files = ProbeOptions.Int(args, "-ioFiles", IoProbe.DefaultFiles), size = ProbeOptions.Int(args, "-ioSizeKiB", IoProbe.DefaultSizeKiB);
            IoProbe.Prepare(prepare, files, size);
            GameLog.Info("Probe", $"ioPrepare: {files} файлов по {size} КиБ в {prepare}");
            if (o.Quit) GameLog.Quit(0, "набор создан");
            return true;
        }

        string io = GameLog.ArgValue(args, "-ioProbe");
        if (io != null)
        {
            int files = ProbeOptions.Int(args, "-ioFiles", IoProbe.DefaultFiles);
            int k = Math.Max(1, ProbeOptions.Int(args, "-ioConcurrency", 1));
            bool cold = string.Equals(GameLog.ArgValue(args, "-ioCache"), "cold", StringComparison.OrdinalIgnoreCase);
            if (!cold) IoProbe.Read(io, files, 4, false);   // warm: набор один раз в кэш ОС до серии
            ProbeRunner.Begin("ioProbe", new[] { "rep", "cache", "k", "files", "bytes", "timeMs", "mibPerSec", "checksum" }, rep =>
            {
                IoProbe.Result r = IoProbe.Read(io, files, k, cold);
                return new object[] { rep, cold ? "cold" : "warm", k, r.Files, r.Bytes, r.TimeMs, r.MiBps, r.Checksum };
            }, o);
            return true;
        }
        return false;
    }
}
