using Lemons.Core.Format;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class NumberFormatterTests
    {
        [TestCase(0, "0")]
        [TestCase(7, "7")]
        [TestCase(999, "999")]
        [TestCase(1500, "1.5K")]
        [TestCase(2_300_000, "2.3M")]
        [TestCase(4_100_000_000, "4.1B")]
        [TestCase(7.8e12, "7.8T")]
        [TestCase(1e15, "1aa")]
        [TestCase(1e18, "1ab")]
        [TestCase(-1500, "-1.5K")]
        [TestCase(999_999, "999.9K")]
        public void English(double v, string expected) => Assert.AreEqual(expected, NumberFormatter.Format(v, Language.English));

        [TestCase(1500, "1,5 mil")]
        [TestCase(2_300_000, "2,3 M")]
        [TestCase(4_100_000_000, "4,1 mil M")]
        [TestCase(7.8e12, "7,8 B")]
        [TestCase(1e15, "1 aa")]
        [TestCase(2.5, "2,5")]
        public void Spanish(double v, string expected) => Assert.AreEqual(expected, NumberFormatter.Format(v, Language.Spanish));

        [Test]
        public void FullFormatSpanishUsesDotsForThousands() =>
            Assert.AreEqual("1.000.000.000", NumberFormatter.FormatFull(1e9, Language.Spanish));

        [Test]
        public void FullFormatEnglishUsesCommas() =>
            Assert.AreEqual("1,000,000,000", NumberFormatter.FormatFull(1e9, Language.English));

        [Test]
        public void Scientific() => Assert.AreEqual("1.23e6", NumberFormatter.Format(1_234_567, Language.English, scientific: true));

        [Test]
        public void NaNIsDash() => Assert.AreEqual("—", NumberFormatter.Format(double.NaN, Language.English));

        [TestCase(0, "aa")]
        [TestCase(1, "ab")]
        [TestCase(26, "ba")]
        public void LetterSuffix(int i, string expected) => Assert.AreEqual(expected, NumberFormatter.LetterSuffix(i));
    }
}
