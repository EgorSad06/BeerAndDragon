using System.Text;
using NUnit.Framework;

namespace BeerAndDragon.Tests
{
    // МДК.01.04 ПЗ-4: версии вычислительной обработки дают одинаковый результат (проверка до измерений),
    // корректные варианты сводки сохраняют инвариант; кадрирование журнала для отдельного процесса (ПЗ-3).
    public class ShotTableTests
    {
        private const int Shots = 20000;
        private static readonly float[] Distances = ShotTable.DefaultDistances();

        [Test]
        public void Sequential_IsDeterministic_AndFallsWithDistance()
        {
            long[] a = ShotTable.Sequential(Shots, 6f, 0.5f, Distances);
            long[] b = ShotTable.Sequential(Shots, 6f, 0.5f, Distances);
            CollectionAssert.AreEqual(a, b);
            Assert.AreEqual((long)Shots * ShotTable.Pellets, a[0], "на 1 м все дробины в мишени радиуса 0,5 м (конус 6°)");
            for (int k = 1; k < a.Length; k++) Assert.LessOrEqual(a[k], a[k - 1], $"дистанция {Distances[k]} м");
            Assert.Less(a[31], a[0] / 4, "на 32 м попадает меньше четверти");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(8)]
        public void JobsVersion_EqualsSequential(int threads)
        {
            long[] seq = ShotTable.Sequential(Shots, 6f, 0.5f, Distances);
            long[] par = ShotTableJobs.Parallel(Shots, 6f, 0.5f, Distances, threads);
            CollectionAssert.AreEqual(seq, par);
        }

        [Test]
        public void JobsVersion_MorePartsThanThreads_EqualsSequential()
        {
            CollectionAssert.AreEqual(ShotTable.Sequential(Shots, 6f, 0.5f, Distances),
                                      ShotTableJobs.Parallel(Shots, 6f, 0.5f, Distances, 2, parts: 37));
        }

        [Test]
        public void Bound_SplitsWithoutGapsOrOverlap()
        {
            int total = 0;
            for (int part = 0; part < 7; part++) total += ShotTable.Bound(100, 7, part + 1) - ShotTable.Bound(100, 7, part);
            Assert.AreEqual(100, total);
            Assert.AreEqual(0, ShotTable.Bound(100, 7, 0));
            Assert.AreEqual(100, ShotTable.Bound(100, 7, 7));
        }

        [TestCase(ShotTableRace.Variant.Local)]
        [TestCase(ShotTableRace.Variant.Lock)]
        [TestCase(ShotTableRace.Variant.Interlocked)]
        public void CorrectVariants_KeepInvariant_AndMatchSequential(ShotTableRace.Variant variant)
        {
            ShotTableRace.Summary s = ShotTableRace.Run(variant, 5000, 4, 6f, 0.5f, Distances);
            Assert.IsTrue(s.InvariantHolds, $"{s.Actual} != {s.Expected}");
            CollectionAssert.AreEqual(ShotTable.Sequential(5000, 6f, 0.5f, Distances), s.Hits);
        }

        [Test]
        public void RacyVariant_SingleThread_KeepsInvariant()
        {
            // гонке нужен второй поток: с одним потоком та же ошибочная версия считает верно --
            // поэтому успешный тест на одном потоке ничего не говорит об отсутствии гонки
            Assert.IsTrue(ShotTableRace.Run(ShotTableRace.Variant.Racy, 2000, 1, 6f, 0.5f, Distances).InvariantHolds);
        }

        [Test]
        public void LogSinkFrame_HasBigEndianLengthAndUtf8Body()
        {
            byte[] f = LogSinkClient.Encode("Привет");
            int len = Encoding.UTF8.GetByteCount("Привет");
            Assert.AreEqual(new byte[] { 0, 0, 0, (byte)len }, new[] { f[0], f[1], f[2], f[3] });
            Assert.AreEqual("Привет", Encoding.UTF8.GetString(f, 4, f.Length - 4));
        }

        [Test]
        public void LogSinkFrame_LongMessage_TruncatedOnCharBoundary()
        {
            byte[] f = LogSinkClient.Encode(new string('ж', LogSinkClient.MaxFrame));   // 2 байта на символ
            int len = (f[0] << 24) | (f[1] << 16) | (f[2] << 8) | f[3];
            Assert.LessOrEqual(len, LogSinkClient.MaxFrame);
            Assert.AreEqual(len, f.Length - 4);
            string body = Encoding.UTF8.GetString(f, 4, len);
            StringAssert.EndsWith("…", body);
            Assert.IsFalse(body.Contains("�"), "символ не разрезан");
        }

        [TestCase("127.0.0.1:5055", true)]
        [TestCase("127.0.0.1", false)]
        [TestCase("localhost:5055", false)]
        [TestCase("127.0.0.1:0", false)]
        [TestCase("127.0.0.1:70000", false)]
        public void LogSinkEndpoint_Parsing(string value, bool ok)
        {
            Assert.AreEqual(ok, LogSinkClient.TryParseEndpoint(value, out _));
        }
    }
}
