using System;
using System.IO;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using UIs = UnityEngine.TestTools.Constraints.Is;

namespace BeerAndDragon.Tests
{
    // Динамическая диагностика участка (МДК.03.02 ПЗ-4, Р1). Наблюдатели: счётчик выделений управляемой кучи
    // (ограничение Unity Test Framework Is.Not.AllocatingGCMemory -- Profiler-регистратор GC.Alloc) и число дескрипторов
    // процесса (WinAPI GetProcessHandleCount, то же, что «Дескрипторы» в диспетчере задач). Стимулы -- серии операций с ветками ошибок.
    // Схема измерения ресурса: покой -> серия -> штатное освобождение -> повторное измерение (без сборки мусора: утечку,
    // которую закрыл бы только финализатор, сборщик мусора скрыл бы).
    // Отчёт и строка запуска -- docs/mdk0302/pz04/diagnostics.md.
    public class ZoneDiagnosticsTests
    {
        private string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "bd-diag-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        // ---- Память: правила магазина в устойчивом режиме не выделяют кучу (каждый кадр игры) ----

        [Test]
        public void D1_AmmoMagazine_FireReloadTick_Series_DoesNotAllocate()
        {
            var m = new AmmoMagazine(2, 1_000_000, 1_000_000, 0.9f);
            float now = 0f;
            Assert.That(() =>
            {
                for (int i = 0; i < 10000; i++)
                {
                    m.TryFire();
                    m.TryFire();
                    m.TryStartReload(now);
                    now += 0.5f;
                    m.Tick(now);
                    now += 0.5f;
                    m.Tick(now);
                    m.AddAmmo(1);
                }
            }, UIs.Not.AllocatingGCMemory());
        }

        // ---- Ресурсы: серия операций отчёта с ветками ошибок не оставляет дескрипторов и временных файлов ----

        // Process.HandleCount в Mono редактора Unity всегда 0 (проверено первым прогоном: «покой 0, после серии 0») --
        // наблюдатель, который ничего не видит. Число дескрипторов берётся у Windows напрямую.
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool GetProcessHandleCount(IntPtr process, out uint count);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        // На Linux (Unity-тесты в CI, game-ci) kernel32 нет: там дескрипторы процесса -- записи /proc/self/fd.
        internal static int Handles()
        {
            if (!System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
            {
                if (!Directory.Exists("/proc/self/fd")) Assert.Ignore("нет ни WinAPI, ни /proc/self/fd -- дескрипторы не посчитать");
                int fds = Directory.GetFileSystemEntries("/proc/self/fd").Length;
                Assert.Greater(fds, 0, "наблюдатель не работает: 0 дескрипторов");
                return fds;
            }
            Assert.IsTrue(GetProcessHandleCount(GetCurrentProcess(), out uint n), "GetProcessHandleCount");
            Assert.Greater(n, 0u, "наблюдатель не работает: 0 дескрипторов");
            return (int)n;
        }

        private void ErrorPathSeries(int count)
        {
            string target = Path.Combine(dir, "series.csv");
            string[] header = { "rep", "timeMs" };
            string[] longHeader = { new string('h', 5000) };
            for (int i = 0; i < count; i++)
            {
                // 1) успех
                ProbeReport ok = ProbeReport.Open(target, header, out _);
                ok.Append(i, 1.5);
                ok.Commit();
                // 2) ошибка получения: нет каталога
                ProbeReport.Open(Path.Combine(dir, "no-dir", "x.csv"), header, out _);
                // 3) ранний выход без Commit
                using (ProbeReport early = ProbeReport.Open(target, header, out _)) early.Append(i, 2.0);
                // 4) исключение непредусмотренного типа в Open (ветка находки A1)
                try { ProbeReport.Open(target, longHeader, out _, s => new NotWritableStream(s)); }
                catch (NotSupportedException) { }
            }
        }

        [Test]
        public void D2_ProbeReport_ErrorPathSeries_ReleasesHandlesWithoutGC()
        {
            ErrorPathSeries(5);                        // прогрев: загрузка типов, кэши ОС
            int rest = Handles();
            ErrorPathSeries(200);
            int afterSeries = Handles();               // штатное освобождение -- без GC.Collect
            TestContext.WriteLine($"дескрипторы: покой {rest}, после серии из 200 циклов {afterSeries}, прирост {afterSeries - rest}");
            Assert.LessOrEqual(afterSeries - rest, 10, "дескрипторы остаются открытыми после серии (утечка на ветке ошибки)");
            Assert.IsEmpty(Directory.GetFiles(dir, "*.tmp"), "временные файлы не удалены");
        }

        private sealed class NotWritableStream : Stream
        {
            private readonly Stream inner;
            public NotWritableStream(Stream inner) { this.inner = inner; }
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("внесённый отказ");
            public override void Flush() { }
            protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => 0;
            public override long Position { get => 0; set => throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }
    }
}
