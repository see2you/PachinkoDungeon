using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;

namespace PD.Tests
{
    /// <summary>
    /// U2-c: JS의 Math.sin, cos, asin, acos, hypot을 PD.Core.JsMath가 V8(node)과 한 비트도 다르지 않게 내는지.
    /// 기준은 Tests/Golden/u2c_math.json (Tools/golden/make_u2c.js가 node로 낸 값). 핀볼 판정은 이 함수들을 매 걸음 쓴다.
    /// </summary>
    public class U2cMathTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u2c_math.json");
                return _g;
            }
        }

        static double Hex(string h)
        {
            return TestPaths.Bits(h);
        }

        static string Bits(double x)
        {
            return TestPaths.BitsOf(x);
        }

        /// <summary>비트가 같은가. NaN은 JS가 서로 가리지 못하므로 NaN끼리는 같다고 본다 (+0과 -0은 가린다).</summary>
        static bool Same(double got, string want)
        {
            if (double.IsNaN(got)) return double.IsNaN(Hex(want));
            return Bits(got) == want;
        }

        [Test]
        public void SinCosSameBitsAsV8()
        {
            var lines = (JArray)G["trig"];
            Assert.Greater(lines.Count, 3000);
            var fails = new List<string>();
            foreach (JToken t in lines)
            {
                string[] p = ((string)t).Split(' ');
                double x = Hex(p[0]);
                double s = JsMath.Sin(x), c = JsMath.Cos(x);
                if (!Same(s, p[1])) fails.Add("sin(" + p[0] + ") = " + Bits(s) + ", V8 " + p[1]);
                if (!Same(c, p[2])) fails.Add("cos(" + p[0] + ") = " + Bits(c) + ", V8 " + p[2]);
                if (fails.Count > 20) break;
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void AsinAcosSameBitsAsV8()
        {
            var lines = (JArray)G["arc"];
            Assert.Greater(lines.Count, 1500);
            var fails = new List<string>();
            foreach (JToken t in lines)
            {
                string[] p = ((string)t).Split(' ');
                double x = Hex(p[0]);
                double s = JsMath.Asin(x), c = JsMath.Acos(x);
                if (!Same(s, p[1])) fails.Add("asin(" + p[0] + ") = " + Bits(s) + ", V8 " + p[1]);
                if (!Same(c, p[2])) fails.Add("acos(" + p[0] + ") = " + Bits(c) + ", V8 " + p[2]);
                if (fails.Count > 20) break;
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void HypotSameBitsAsV8()
        {
            var lines = (JArray)G["hypot"];
            Assert.Greater(lines.Count, 1500);
            var fails = new List<string>();
            foreach (JToken t in lines)
            {
                string[] p = ((string)t).Split(' ');
                double h = JsMath.Hypot(Hex(p[0]), Hex(p[1]));
                if (!Same(h, p[2])) fails.Add("hypot(" + p[0] + ", " + p[1] + ") = " + Bits(h) + ", V8 " + p[2]);
                if (fails.Count > 20) break;
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }
    }
}
