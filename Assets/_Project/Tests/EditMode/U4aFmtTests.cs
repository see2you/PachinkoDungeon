using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core.Rules;

namespace PD.Tests
{
    /// <summary>
    /// U4-a: 수의 표기 (HTML <c>rules.js</c>의 <c>fmtNum</c>). 기준은 Tests/Golden/u4a_fmt.json (Tools/golden/make_u4a.js가 node로 돌린 것).
    /// </summary>
    public class U4aFmtTests
    {
        [Test]
        public void FmtNumSameAsHtml()
        {
            JObject g = TestPaths.Golden("u4a_fmt.json");
            int n = 0, bad = 0;
            foreach (JArray c in (JArray)g["cases"])
            {
                double x = TestPaths.Bits(c[0]);
                string want = (string)c[1], got = GameRules.FmtNum(x);
                n++;
                if (got == want) continue;
                bad++;
                if (bad <= 10) Console.WriteLine("fmtNum(" + (string)c[0] + ") HTML " + want + " / C# " + got);
            }
            Console.WriteLine("수 " + n + "개");
            Assert.That(n, Is.GreaterThan(3000));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void FmtNumExamples()
        {
            Assert.AreEqual("0", GameRules.FmtNum(double.NaN));
            Assert.AreEqual("0", GameRules.FmtNum(-0.0));
            Assert.AreEqual("-0", GameRules.FmtNum(-0.5));          // HTML: '-' + fmtNum(0.5)
            Assert.AreEqual("1", GameRules.FmtNum(0.999999999));    // Math.floor(v + 1e-9)
            Assert.AreEqual("99,999", GameRules.FmtNum(99999.9));
            Assert.AreEqual("10만", GameRules.FmtNum(100000));
            Assert.AreEqual("12.3만", GameRules.FmtNum(123456));
            Assert.AreEqual("1.23억", GameRules.FmtNum(123456789));
            Assert.AreEqual("1,234만", GameRules.FmtNum(12345678));
            Assert.AreEqual("2,053만", GameRules.FmtNum(20538380));
            Assert.AreEqual("-12.3만", GameRules.FmtNum(-123456));
            Assert.AreEqual("∞자", GameRules.FmtNum(double.PositiveInfinity));
            Assert.AreEqual("1,180,591,620,717,411,300,000", GameRules.LocaleInt(Math.Pow(2, 70)));
        }
    }
}
