using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>Общие параметры серий замеров в собранной игре (МДК.01.04 ПЗ-3/ПЗ-4).</summary>
/// <remarks>
/// <c>-probeRepeat R</c> — число замеров в серии (по умолчанию 1); <c>-probeWarmup W</c> — прогревочные замеры, в отчёт не идут;
/// <c>-probeOut файл.csv</c> — отчёт серии (<see cref="ProbeReport"/>); <c>-probeDelay с</c> — пауза перед серией;
/// <c>-probeHold с</c> — пауза после серии; <c>-probeQuit</c> — выйти после серии;
/// <c>-probeTimeLimit с</c> — предел длительности серии: при превышении серия прерывается, отчёт не публикуется.
/// Коды выхода: 0 — успех, 3 — ошибка отчёта, 4 — серия прервана по пределу времени.
/// </remarks>
public sealed class ProbeOptions
{
    public const int ExitReportError = 3, ExitTimeLimit = 4;

    public int Repeat = 1;
    public int Warmup;
    public string OutPath;
    public float Delay;
    public float Hold;
    public bool Quit;
    public float TimeLimit = float.PositiveInfinity;

    public static ProbeOptions Parse(string[] args)
    {
        var o = new ProbeOptions();
        o.Repeat = Math.Max(1, Int(args, "-probeRepeat", 1));
        o.Warmup = Math.Max(0, Int(args, "-probeWarmup", 0));
        o.OutPath = GameLog.ArgValue(args, "-probeOut");
        o.Delay = Math.Max(0f, Float(args, "-probeDelay", 0f));
        o.Hold = Math.Max(0f, Float(args, "-probeHold", 0f));
        o.Quit = GameLog.HasArg(args, "-probeQuit");
        float limit = Float(args, "-probeTimeLimit", 0f);
        if (limit > 0f) o.TimeLimit = limit;
        return o;
    }

    public static int Int(string[] args, string name, int fallback)
    {
        string v = GameLog.ArgValue(args, name);
        return v != null && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) ? r : fallback;
    }

    public static float Float(string[] args, string name, float fallback)
    {
        string v = GameLog.ArgValue(args, name);
        return v != null && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) ? r : fallback;
    }
}

/// <summary>
/// Выполняет серию замеров по кадрам: пауза, прогрев, R замеров (по одному за кадр), запись строк в отчёт, публикация отчёта.
/// Один замер — синхронный вызов <c>measure(номер)</c>, возвращающий строку отчёта.
/// </summary>
public sealed class ProbeRunner : MonoBehaviour
{
    private string probeName;
    private string[] header;
    private Func<int, object[]> measure;
    private ProbeOptions options;
    private ProbeReport report;

    /// <summary>Запустить серию на отдельном объекте (живёт между сценами).</summary>
    public static ProbeRunner Begin(string name, string[] header, Func<int, object[]> measure, ProbeOptions options)
    {
        var go = new GameObject("[Probe] " + name);
        DontDestroyOnLoad(go);
        ProbeRunner r = go.AddComponent<ProbeRunner>();
        r.probeName = name;
        r.header = header;
        r.measure = measure;
        r.options = options;
        r.StartCoroutine(r.Series());
        return r;
    }

    private IEnumerator Series()
    {
        if (options.Delay > 0f) yield return new WaitForSecondsRealtime(options.Delay);

        if (!string.IsNullOrEmpty(options.OutPath))
        {
            report = ProbeReport.Open(options.OutPath, header, out string error);
            if (report == null)
            {
                GameLog.Error("Probe", $"{probeName}: отчёт не открыт -- {error}; серия не выполняется");
                Finish(ProbeOptions.ExitReportError, "ошибка отчёта");
                yield break;
            }
            GameLog.Info("Probe", $"{probeName}: отчёт {report.TempPath} открыт");
        }

        for (int w = 0; w < options.Warmup; w++)
        {
            measure(-1 - w);
            yield return null;
        }

        float started = Time.realtimeSinceStartup;
        for (int rep = 0; rep < options.Repeat; rep++)
        {
            if (Time.realtimeSinceStartup - started > options.TimeLimit)
            {
                // ранний выход: недописанная серия под итоговым именем не публикуется
                report?.Dispose();
                GameLog.Warn("Probe", $"{probeName}: серия прервана после {rep} замеров (-probeTimeLimit {options.TimeLimit:0.##} с), " +
                                      (report != null ? $"отчёт не опубликован ({report.Error})" : "отчёта нет"));
                Finish(ProbeOptions.ExitTimeLimit, "серия прервана по пределу времени");
                yield break;
            }

            object[] row = measure(rep);
            GameLog.Info("Probe", $"{probeName} #{rep}: " + string.Join(" ", Describe(row)));
            if (report != null && !report.Append(row))
            {
                GameLog.Error("Probe", $"{probeName}: {report.Error}");
                Finish(ProbeOptions.ExitReportError, "ошибка записи отчёта");
                yield break;
            }
            yield return null;
        }

        if (report != null)
        {
            if (!report.Commit())
            {
                GameLog.Error("Probe", $"{probeName}: {report.Error}");
                Finish(ProbeOptions.ExitReportError, "ошибка публикации отчёта");
                yield break;
            }
            GameLog.Info("Probe", $"{probeName}: отчёт {report.TargetPath}, строк {report.Rows}");
        }
        if (options.Hold > 0f) yield return new WaitForSecondsRealtime(options.Hold);
        Finish(0, $"серия {probeName} завершена");
    }

    private string[] Describe(object[] row)
    {
        var parts = new string[row.Length];
        for (int i = 0; i < row.Length; i++) parts[i] = header[i] + "=" + ProbeReport.Format(row[i]);
        return parts;
    }

    private void Finish(int code, string reason)
    {
        if (options.Quit) GameLog.Quit(code, reason);
    }

    // Выход из игры посреди серии (закрытие окна, Application.Quit) -- тоже ранний выход
    private void OnDestroy()
    {
        report?.Dispose();
    }
}
