using NUnit.Framework;

namespace BeerAndDragon.Tests
{
    // CR-001 (спецификация 1.2): лимит дырок от пуль -- параметр конфигурации decalLimit, целое 1..1000, по умолчанию 60.
    // Неверное значение -- ошибка конфигурации (как у остальных параметров: [ERROR][Config], код 2).
    public class DecalLimitConfigTests
    {
        private static string Error(string json)
        {
            Assert.IsFalse(GameConfig.TryParse(json, out _, out string error), "ожидалась ошибка конфигурации");
            return error;
        }

        [Test]
        public void Default_Is60()
        {
            Assert.IsTrue(GameConfig.TryParse("{}", out GameConfig.Values v, out string error), error);
            Assert.AreEqual(60, v.decalLimit);
        }

        [TestCase(1)]
        [TestCase(250)]
        [TestCase(1000)]
        public void ValidLimit_IsApplied(int limit)
        {
            Assert.IsTrue(GameConfig.TryParse($"{{ \"decalLimit\": {limit} }}", out GameConfig.Values v, out string error), error);
            Assert.AreEqual(limit, v.decalLimit);
            StringAssert.Contains($"decalLimit={limit}", GameConfig.Describe(v));
        }

        [TestCase("0")]
        [TestCase("1001")]
        [TestCase("-5")]
        public void OutOfRange_IsError(string raw)
        {
            StringAssert.Contains("вне диапазона 1..1000", Error($"{{ \"decalLimit\": {raw} }}"));
        }

        [TestCase("\"60\"")]
        [TestCase("60.5")]
        [TestCase("1e3")]
        public void NotAnInteger_IsError(string raw)
        {
            StringAssert.Contains("ожидается целое число 1..1000", Error($"{{ \"decalLimit\": {raw} }}"));
        }

        [Test]
        public void UnknownKey_ListsDecalLimit()
        {
            StringAssert.Contains("decalLimit", Error("{ \"decalLimt\": 60 }"));
        }
    }
}
