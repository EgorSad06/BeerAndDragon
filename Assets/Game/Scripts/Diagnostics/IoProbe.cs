using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

/// <summary>
/// I/O-bound эксперимент (МДК.01.04 ПЗ-4, Р3): чтение набора файлов последовательно (k = 1) и конкурентно
/// (k потоков, каждый забирает следующий файл из общего счётчика). Результат обеих версий — одинаковая
/// контрольная сумма байтов набора.
/// </summary>
/// <remarks>
/// <para>Режимы кэша. <c>warm</c> — обычное чтение <see cref="FileStream"/>; набор перед серией читается один раз,
/// поэтому данные в кэше файловой системы (измеряется копирование из памяти, а не диск).
/// <c>cold</c> — эквивалент холодного кэша без прав администратора: файлы открываются с
/// <c>FILE_FLAG_NO_BUFFERING</c> (Windows), чтение идёт с накопителя в выровненный по странице буфер,
/// кэш ОС не используется. На других ОС <c>cold</c> недоступен.</para>
/// <para>Источник задержки — реальный накопитель; искусственных задержек нет.</para>
/// </remarks>
public static class IoProbe
{
    public const int DefaultFiles = 256, DefaultSizeKiB = 64;

    /// <summary>Создать набор: <paramref name="files"/> файлов по <paramref name="sizeKiB"/> КиБ с детерминированным содержимым.</summary>
    public static void Prepare(string dir, int files, int sizeKiB)
    {
        Directory.CreateDirectory(dir);
        var buf = new byte[sizeKiB * 1024];
        for (int f = 0; f < files; f++)
        {
            uint x = (uint)(f + 1) * 2654435761U;
            for (int i = 0; i < buf.Length; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                buf[i] = (byte)x;
            }
            File.WriteAllBytes(FileName(dir, f), buf);
        }
    }

    public static string FileName(string dir, int f) => Path.Combine(dir, $"io_{f:D4}.bin");

    /// <summary>Результат прогона.</summary>
    public struct Result
    {
        public int Files;
        public long Bytes;
        public long Checksum;
        public double TimeMs;
        public double MiBps => Bytes / (1024.0 * 1024.0) / (TimeMs / 1000.0);
    }

    /// <summary>Прочитать набор с <paramref name="concurrency"/> одновременными операциями.</summary>
    public static Result Read(string dir, int files, int concurrency, bool cold)
    {
        if (concurrency < 1) throw new ArgumentOutOfRangeException(nameof(concurrency));
        if (cold && !ColdSupported) throw new PlatformNotSupportedException("cold: FILE_FLAG_NO_BUFFERING есть только в Windows");
        int next = -1;
        long bytes = 0, checksum = 0;
        Exception failure = null;

        void Worker()
        {
            using (var reader = new Reader(cold))
            {
                while (true)
                {
                    int f = Interlocked.Increment(ref next);
                    if (f >= files || Volatile.Read(ref failure) != null) break;
                    try
                    {
                        long sum = reader.ReadAll(FileName(dir, f), out long n);
                        Interlocked.Add(ref bytes, n);
                        Interlocked.Add(ref checksum, sum);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ExternalException)
                    {
                        Interlocked.CompareExchange(ref failure, e, null);
                    }
                }
            }
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        if (concurrency == 1) Worker();   // синхронная версия: файлы по очереди в вызывающем потоке
        else
        {
            var threads = new Thread[concurrency];
            for (int i = 0; i < concurrency; i++) { threads[i] = new Thread(Worker) { IsBackground = true, Name = "IoProbe-" + i }; threads[i].Start(); }
            foreach (Thread t in threads) t.Join();
        }
        sw.Stop();
        if (failure != null) throw new IOException("ошибка чтения набора: " + failure.Message, failure);
        return new Result { Files = files, Bytes = bytes, Checksum = checksum, TimeMs = sw.Elapsed.TotalMilliseconds };
    }

    public static bool ColdSupported => Environment.OSVersion.Platform == PlatformID.Win32NT;

    // Читатель одного потока: буфер выделяется один раз на поток (для cold -- выровнен по странице)
    private sealed class Reader : IDisposable
    {
        private const int Chunk = 64 * 1024;
        // Контрольная сумма -- по одному байту на 64 (строка кэша): совпадение версий проверяется, а вычисление
        // не превращает I/O-эксперимент в вычислительный (сумма всех 16 МиБ в Mono стоит десятки миллисекунд).
        private const int SumStride = 64;
        private readonly bool cold;
        private readonly byte[] managed;
        private IntPtr aligned;

        public Reader(bool cold)
        {
            this.cold = cold;
            if (cold)
            {
                aligned = VirtualAlloc(IntPtr.Zero, (UIntPtr)Chunk, MemCommit | MemReserve, PageReadWrite);
                if (aligned == IntPtr.Zero) throw new OutOfMemoryException("VirtualAlloc");
            }
            else managed = new byte[Chunk];
        }

        public long ReadAll(string path, out long total)
        {
            total = 0;
            long sum = 0;
            if (!cold)
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan))
                {
                    int n;
                    while ((n = fs.Read(managed, 0, managed.Length)) > 0)
                    {
                        for (int i = 0; i < n; i += SumStride) sum += managed[i];
                        total += n;
                    }
                }
                return sum;
            }

            IntPtr h = CreateFileW(path, GenericRead, FileShareRead, IntPtr.Zero, OpenExisting, FlagNoBuffering | FlagSequentialScan, IntPtr.Zero);
            if (h == InvalidHandle) throw new IOException($"CreateFile {path}: ошибка {Marshal.GetLastWin32Error()}");
            try
            {
                while (true)
                {
                    if (!ReadFile(h, aligned, Chunk, out int n, IntPtr.Zero)) throw new IOException($"ReadFile {path}: ошибка {Marshal.GetLastWin32Error()}");
                    if (n == 0) break;
                    for (int i = 0; i < n; i += SumStride) sum += Marshal.ReadByte(aligned, i);
                    total += n;
                }
            }
            finally { CloseHandle(h); }
            return sum;
        }

        public void Dispose()
        {
            if (aligned != IntPtr.Zero) { VirtualFree(aligned, UIntPtr.Zero, MemRelease); aligned = IntPtr.Zero; }
        }
    }

    private const uint GenericRead = 0x80000000, FileShareRead = 1, OpenExisting = 3;
    private const uint FlagNoBuffering = 0x20000000, FlagSequentialScan = 0x08000000;
    private const uint MemCommit = 0x1000, MemReserve = 0x2000, MemRelease = 0x8000, PageReadWrite = 0x04;
    private static readonly IntPtr InvalidHandle = new IntPtr(-1);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(IntPtr h, IntPtr buffer, int toRead, out int read, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFree(IntPtr address, UIntPtr size, uint type);
}
