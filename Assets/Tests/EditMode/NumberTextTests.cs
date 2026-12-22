using System.Globalization;
using APC.Core;
using NUnit.Framework;

namespace APC.Tests
{
    /// <summary>R10-1 `NumberText`: 쉼표 숫자가 `ToString("N0")`와 같은 모양.</summary>
    public sealed class NumberTextTests
    {
        [TestCase(0)] [TestCase(7)] [TestCase(999)] [TestCase(1000)] [TestCase(1240)] [TestCase(999999)] [TestCase(1000000)]
        [TestCase(-1)] [TestCase(-1234567)] [TestCase(int.MaxValue)] [TestCase(int.MinValue)]
        public void Grouped_MatchesN0(int value)
        {
            var buffer = new char[32];
            var n = NumberText.PutGrouped(buffer, 0, value);
            Assert.AreEqual(value.ToString("N0", CultureInfo.InvariantCulture), new string(buffer, 0, n));
        }

        [TestCase(0, "00:00")] [TestCase(5, "00:05")] [TestCase(65, "01:05")] [TestCase(600, "10:00")] [TestCase(6000, "100:00")] [TestCase(-3, "00:00")]
        public void Clock(int seconds, string expected)
        {
            var buffer = new char[16];
            var n = NumberText.PutClock(buffer, 0, seconds);
            Assert.AreEqual(expected, new string(buffer, 0, n));
        }

        [Test]
        public void PrefixMiddleSuffix()
        {
            var buffer = new char[32];
            var n = NumberText.Put(buffer, 0, "₩");
            n = NumberText.PutGrouped(buffer, n, 1240);
            n = NumberText.Put(buffer, n, "/₩");
            n = NumberText.PutGrouped(buffer, n, 2000);
            Assert.AreEqual("₩1,240/₩2,000", new string(buffer, 0, n));
        }
    }
}
