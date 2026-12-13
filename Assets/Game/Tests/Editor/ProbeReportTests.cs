using System;
using System.IO;
using NUnit.Framework;

namespace BeerAndDragon.Tests
{
    // Работа с внешним ресурсом -- файл отчёта прогона (МДК.01.04 ПЗ-3, Р5; МДК.03.02 ПЗ-4, внесение отказов).
    // Ожидания записаны до запуска в docs/pz03/protocol.md, раздел 5: ресурс освобождён (файл можно удалить,
    // число дескрипторов процесса вернулось), ложный успех не опубликован, частичного итогового файла нет, ошибка сообщена.
    // Все файлы -- во временном учебном каталоге теста; реальные данные не используются.
    public class ProbeReportTests
    {
        private string dir;
        private static readonly string[] Header = { "rep", "timeMs" };

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "bd-probe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        private string Target => Path.Combine(dir, "series.csv");

        // Ресурс освобождён: на Windows открытый дескриптор не дал бы удалить файл
        private static void AssertReleased(string path)
        {
            if (!File.Exists(path)) return;
            Assert.DoesNotThrow(() => { using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } },
                $"{path} всё ещё открыт");
        }

        // ---- 1. Успешный путь ----

        [Test]
        public void Success_PublishesAllRows_AndReleasesFile()
        {
            int handlesBefore = ZoneDiagnosticsTests.Handles();
            using (ProbeReport r = ProbeReport.Open(Target, Header, out string error))
            {
                Assert.IsNotNull(r, error);
                Assert.IsFalse(File.Exists(Target), "до Commit итогового файла нет");
                Assert.IsTrue(r.Append(0, 1.5));
                Assert.IsTrue(r.Append(1, 2.25f));
                Assert.IsTrue(r.Commit(), r.Error);
            }
            Assert.AreEqual("rep,timeMs\n0,1.5\n1,2.25\n", File.ReadAllText(Target), "все строки, точка -- разделитель дроби");
            Assert.IsFalse(File.Exists(Target + ".tmp"), "временный файл убран");
            AssertReleased(Target);
            Assert.LessOrEqual(ZoneDiagnosticsTests.Handles(), handlesBefore + 2, "дескрипторы не накапливаются");
        }

        [Test]
        public void Success_ReplacesPreviousReport()
        {
            File.WriteAllText(Target, "old");
            ProbeReport r = ProbeReport.Open(Target, Header, out _);
            r.Append(7, 1);
            Assert.IsTrue(r.Commit(), r.Error);
            Assert.AreEqual("rep,timeMs\n7,1\n", File.ReadAllText(Target));
        }

        [Test]
        public void Format_UsesInvariantCulture()
        {
            var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
                Assert.AreEqual("2.853", ProbeReport.Format(2.853));
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = saved; }
        }

        // ---- 2. Ошибка получения ресурса ----

        [Test]
        public void Acquire_MissingDirectory_ReturnsNullAndCreatesNothing()
        {
            string path = Path.Combine(dir, "no-such-dir", "series.csv");
            Assert.IsNull(ProbeReport.Open(path, Header, out string error));
            StringAssert.Contains("нет каталога", error);
            Assert.IsFalse(Directory.Exists(Path.Combine(dir, "no-such-dir")));
        }

        [Test]
        public void Acquire_PathIsDirectory_ReturnsNull()
        {
            Assert.IsNull(ProbeReport.Open(dir, Header, out string error));
            StringAssert.Contains("каталог", error);
        }

        [Test]
        public void Acquire_TempLockedByAnotherHandle_ReturnsNull_TargetUntouched()
        {
            File.WriteAllText(Target, "old");
            using (new FileStream(Target + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Assert.IsNull(ProbeReport.Open(Target, Header, out string error));
                StringAssert.Contains("не удалось создать", error);
            }
            Assert.AreEqual("old", File.ReadAllText(Target));
        }

        // Находка A1 анализатора (CA2000, МДК.03.02 ПЗ-3): исключение непредусмотренного типа при записи заголовка
        // не должно оставлять открытый дескриптор и временный файл
        [Test]
        public void Acquire_UnexpectedWriterException_ReleasesHandle()
        {
            // заголовок длиннее буфера StreamWriter (4096) -- запись доходит до потока уже в Open
            string[] longHeader = { new string('h', 5000) };
            Assert.Throws<NotSupportedException>(() => ProbeReport.Open(Target, longHeader, out _, s => new ThrowingStream(s)));
            Assert.IsFalse(File.Exists(Target + ".tmp"), "временный файл удалён, дескриптор закрыт");
        }

        // ---- 3. Ошибка во время работы ----

        [Test]
        public void WriteFailure_MidFile_AbortsAndKeepsPreviousReport()
        {
            File.WriteAllText(Target, "old");
            ProbeReport r = ProbeReport.Open(Target, Header, out string error, s => new FailingStream(s, failAfterBytes: 4096 + 100));
            Assert.IsNotNull(r, error);
            bool ok = true;
            for (int i = 0; i < 2000 && ok; i++) ok = r.Append(i, i * 0.5);
            ok = ok && r.Commit();
            Assert.IsFalse(ok, "отказ записи должен прервать отчёт");
            StringAssert.Contains("ошибка записи", r.Error);
            Assert.AreEqual("old", File.ReadAllText(Target), "прежний отчёт не изменён, ложного успеха нет");
            Assert.IsFalse(File.Exists(Target + ".tmp"), "частичный результат удалён");
            Assert.IsTrue(r.Finished);
            Assert.IsFalse(r.Append(1, 1), "после прерывания запись не продолжается");
        }

        // Блокировка FileShare.None -- поведение Windows; на Linux (CI) блокировки файлов рекомендательные и замену не мешают
        [Test]
        [UnityEngine.TestTools.UnityPlatform(UnityEngine.RuntimePlatform.WindowsEditor)]
        public void PublishFailure_TargetLocked_KeepsPreviousReport()
        {
            File.WriteAllText(Target, "old");
            ProbeReport r = ProbeReport.Open(Target, Header, out _);
            r.Append(1, 1);
            using (new FileStream(Target, FileMode.Open, FileAccess.Read, FileShare.None))   // файл открыт другим процессом без общего доступа
            {
                Assert.IsFalse(r.Commit());
                StringAssert.Contains("не удалось опубликовать", r.Error);
            }
            Assert.AreEqual("old", File.ReadAllText(Target));
            Assert.IsFalse(File.Exists(Target + ".tmp"));
        }

        [Test]
        public void WrongColumnCount_AbortsReport()
        {
            ProbeReport r = ProbeReport.Open(Target, Header, out _);
            Assert.IsFalse(r.Append(1, 2, 3));
            StringAssert.Contains("3 значений вместо 2", r.Error);
            Assert.IsFalse(File.Exists(Target));
            Assert.IsFalse(File.Exists(Target + ".tmp"));
        }

        // ---- 4. Ранний выход ----

        [Test]
        public void EarlyExit_DisposeWithoutCommit_PublishesNothing()
        {
            using (ProbeReport r = ProbeReport.Open(Target, Header, out _))
            {
                r.Append(0, 1);
                // выход из блока до Commit -- как исключение или прерванная серия
            }
            Assert.IsFalse(File.Exists(Target), "незавершённая серия не публикуется");
            Assert.IsFalse(File.Exists(Target + ".tmp"), "временный файл удалён");
        }

        [Test]
        public void EarlyExit_StaleTempFromCrash_IsOverwritten()
        {
            File.WriteAllText(Target + ".tmp", "остаток аварийного прогона");
            ProbeReport r = ProbeReport.Open(Target, Header, out string error);
            Assert.IsNotNull(r, error);
            r.Append(1, 1);
            Assert.IsTrue(r.Commit(), r.Error);
            Assert.AreEqual("rep,timeMs\n1,1\n", File.ReadAllText(Target));
        }

        // Поток, на любой записи бросающий исключение, которого ProbeReport не ожидает
        private sealed class ThrowingStream : Stream
        {
            private readonly Stream inner;
            public ThrowingStream(Stream inner) { this.inner = inner; }
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("внесённый отказ: поток не поддерживает запись");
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

        // Поток, отказывающий после заданного числа байтов (внесение отказа «сбой записи посередине файла»)
        private sealed class FailingStream : Stream
        {
            private readonly Stream inner;
            private long left;

            public FailingStream(Stream inner, long failAfterBytes) { this.inner = inner; left = failAfterBytes; }

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (count > left) throw new IOException("внесённый отказ: на диске нет места");
                left -= count;
                inner.Write(buffer, offset, count);
            }

            public override void Flush() => inner.Flush();
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => inner.Length;
            public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }
    }
}
