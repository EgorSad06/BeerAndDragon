using System;
using System.Globalization;
using System.IO;
using System.Text;

/// <summary>
/// Отчёт прогона в CSV (МДК.01.04 ПЗ-3, работа с внешним ресурсом): серии замеров проб <c>-decalProbe</c>,
/// <c>-cpuProbe</c>, <c>-ioProbe</c>, <c>-raceProbe</c> пишутся в файл, который читают скрипты обработки серий.
/// </summary>
/// <remarks>
/// <para>Ресурс — файл на диске. Строки пишутся во временный файл <c>&lt;путь&gt;.tmp</c> в том же каталоге;
/// итоговый файл появляется только в <see cref="Commit"/>, после записи всех строк и сброса на носитель
/// (<c>Flush(true)</c>), заменой временного файла. Поэтому частичный отчёт под итоговым именем не публикуется никогда.</para>
/// <para>Владение: дескриптор временного файла принадлежит экземпляру <see cref="ProbeReport"/>; наружу он не передаётся.
/// Освобождение — на всех путях: <see cref="Commit"/> (успех), <see cref="Abort"/> (ошибка), <see cref="Dispose"/>
/// без <see cref="Commit"/> (ранний выход) — дескриптор закрыт, временный файл удалён, прежний итоговый файл не тронут.</para>
/// <para>Таймаут и повтор не применяются: файл локальный, исход операции определён сразу; повтор записи после
/// ошибки диска дал бы тот же отказ. Деградации нет: отчёт либо полный, либо отсутствует (ошибка сообщается).</para>
/// <para>Числа форматируются инвариантной культурой (точка — разделитель дробной части), иначе на русской Windows
/// дробная запятая ломает разбор CSV.</para>
/// </remarks>
public sealed class ProbeReport : IDisposable
{
    /// <summary>Предел числа строк: защита от бесконечной серии (ранний выход с ошибкой).</summary>
    public const int MaxRows = 100000;

    private FileStream file;
    private Stream stream;          // file или обёртка над ним (внесение отказов в тестах)
    private StreamWriter writer;
    private readonly int columns;

    /// <summary>Итоговый путь отчёта.</summary>
    public string TargetPath { get; }
    /// <summary>Временный файл, в который идёт запись до <see cref="Commit"/>.</summary>
    public string TempPath { get; }
    /// <summary>Записано строк данных (без заголовка).</summary>
    public int Rows { get; private set; }
    /// <summary>Текст ошибки, если отчёт прерван; иначе <c>null</c>.</summary>
    public string Error { get; private set; }
    /// <summary>Отчёт завершён: опубликован или прерван. Дальнейшие операции ничего не делают.</summary>
    public bool Finished { get; private set; }

    private ProbeReport(string target, string temp, FileStream file, Stream stream, int columns)
    {
        TargetPath = target;
        TempPath = temp;
        this.file = file;
        this.stream = stream;
        this.columns = columns;
        writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true) { NewLine = "\n" };
    }

    /// <summary>Открыть отчёт: создать временный файл и записать заголовок.</summary>
    /// <param name="path">Итоговый путь; каталог должен существовать.</param>
    /// <param name="header">Имена столбцов.</param>
    /// <param name="error">Причина отказа, если вернулся <c>null</c>.</param>
    /// <param name="wrap">Обёртка потока (только для внесения отказов в тестах); <c>null</c> — без обёртки.</param>
    /// <returns>Открытый отчёт или <c>null</c> при ошибке получения ресурса (ничего не создано).</returns>
    public static ProbeReport Open(string path, string[] header, out string error, Func<Stream, Stream> wrap = null)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(path)) { error = "путь отчёта не задан"; return null; }
        if (header == null || header.Length == 0) { error = "нет заголовка отчёта"; return null; }

        string target;
        try { target = Path.GetFullPath(path); }
        catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException || e is System.Security.SecurityException)
        {
            error = $"недопустимый путь отчёта {path}: {e.Message}";
            return null;
        }
        if (Directory.Exists(target)) { error = $"{target} -- это каталог, а не файл"; return null; }
        string dir = Path.GetDirectoryName(target);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { error = $"нет каталога для отчёта: {dir}"; return null; }

        string temp = target + ".tmp";
        FileStream fs = null;
        ProbeReport report = null;
        try
        {
            // Create: временный файл, оставшийся от аварийно завершённого процесса, перезаписывается
            fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.None);
            Stream s = wrap != null ? wrap(fs) : fs;
            report = new ProbeReport(target, temp, fs, s, header.Length);
            fs = null;   // владение дескриптором передано отчёту
            if (!report.WriteLine(header)) { error = report.Error; return null; }
            ProbeReport opened = report;
            report = null;   // владение отчётом передано вызывающему
            return opened;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException)
        {
            error = $"не удалось создать {temp}: {e.Message}";
            return null;
        }
        finally
        {
            // Находка A1 (CA2000, МДК.03.02 ПЗ-3): на любом пути, кроме успешного возврата, ресурс освобождается
            // здесь -- в том числе при исключении непредусмотренного типа после передачи владения отчёту.
            fs?.Dispose();
            report?.Dispose();
        }
    }

    /// <summary>Добавить строку данных. Числа — в инвариантной культуре.</summary>
    /// <returns><c>false</c> — отчёт прерван (см. <see cref="Error"/>), временный файл удалён.</returns>
    public bool Append(params object[] cells)
    {
        if (Finished) return false;
        if (cells == null || cells.Length != columns) return Abort($"строка {Rows + 1}: {cells?.Length ?? 0} значений вместо {columns}");
        if (Rows >= MaxRows) return Abort($"больше {MaxRows} строк -- серия прервана");
        string[] text = new string[cells.Length];
        for (int i = 0; i < cells.Length; i++) text[i] = Format(cells[i]);
        if (!WriteLine(text)) return false;
        Rows++;
        return true;
    }

    /// <summary>Опубликовать отчёт: сбросить данные на носитель, закрыть файл и заменить им итоговый.</summary>
    /// <returns><c>true</c> — итоговый файл содержит все строки; <c>false</c> — ошибка, прежний итоговый файл не изменён.</returns>
    public bool Commit()
    {
        if (Finished) return false;
        try
        {
            writer.Flush();
            file.Flush(true);   // закрытие не гарантирует записи на носитель -- сбрасываем явно
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ObjectDisposedException)
        {
            return Abort($"ошибка записи {TempPath}: {e.Message}");
        }
        CloseHandles();
        try
        {
            if (File.Exists(TargetPath)) File.Replace(TempPath, TargetPath, null);
            else File.Move(TempPath, TargetPath);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PlatformNotSupportedException)
        {
            return Abort($"не удалось опубликовать {TargetPath}: {e.Message}");
        }
        Finished = true;
        return true;
    }

    /// <summary>Прервать отчёт: закрыть дескриптор, удалить временный файл. Итоговый файл не меняется.</summary>
    /// <returns>Всегда <c>false</c> (удобно для <c>return Abort(...)</c>).</returns>
    public bool Abort(string reason)
    {
        if (Finished) return false;
        Finished = true;
        Error = reason;
        CloseHandles();
        try { if (File.Exists(TempPath)) File.Delete(TempPath); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            // исходная причина не теряется: ошибка удаления дописывается отдельно
            Error = $"{reason}; временный файл {TempPath} не удалён: {e.Message}";
        }
        return false;
    }

    /// <summary>Освободить ресурс. Без <see cref="Commit"/> — ранний выход: отчёт прерывается.</summary>
    public void Dispose()
    {
        if (!Finished) Abort("отчёт не завершён (ранний выход)");
    }

    private bool WriteLine(string[] cells)
    {
        try
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) writer.Write(',');
                writer.Write(Escape(cells[i]));
            }
            writer.Write('\n');
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ObjectDisposedException)
        {
            return Abort($"ошибка записи {TempPath}: {e.Message}");
        }
    }

    private void CloseHandles()
    {
        // Порядок, обратный получению: обёртка записи -> поток-обёртка -> файл. Ошибку при закрытии
        // (недописанный буфер) не выбрасываем: путь ошибки уже выбран, а путь успеха сбросил буфер в Commit.
        try { writer?.Dispose(); } catch (Exception e) when (e is IOException || e is ObjectDisposedException) { }
        try { if (!ReferenceEquals(stream, file)) stream?.Dispose(); } catch (Exception e) when (e is IOException || e is ObjectDisposedException) { }
        try { file?.Dispose(); } catch (Exception e) when (e is IOException || e is ObjectDisposedException) { }
        writer = null;
        stream = null;
        file = null;
    }

    /// <summary>Значение ячейки в инвариантной культуре.</summary>
    public static string Format(object value)
    {
        switch (value)
        {
            case null: return "";
            case float f: return f.ToString("0.######", CultureInfo.InvariantCulture);
            case double d: return d.ToString("0.######", CultureInfo.InvariantCulture);
            case IFormattable x: return x.ToString(null, CultureInfo.InvariantCulture);
            default: return value.ToString();
        }
    }

    private static readonly char[] CsvSpecial = { ',', '"', '\n', '\r' };

    private static string Escape(string s)
    {
        if (s.IndexOfAny(CsvSpecial) < 0) return s;
        return "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";   // A2 (CA1307): сравнение задано явно
    }
}
