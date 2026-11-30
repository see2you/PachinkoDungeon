using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;

namespace PD.Tests
{
    /// <summary>
    /// U2-a: 난수와 JS 수의 규칙이 HTML과 같은지. 기준은 Tests/Golden/u2a_rng.json (Tools/golden/make_u2a.js가 HTML 코드로 만든 것).
    /// </summary>
    public class U2aRandomTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u2a_rng.json");
                return _g;
            }
        }

        [Test]
        public void SeedToUint32AndInt32SameAsHtml()
        {
            var fails = new List<string>();
            foreach (JToken e in (JArray)G["seeds"])
            {
                double seed = TestPaths.Bits(e["seedBits"]);
                uint u = JsNum.ToUint32(seed);
                int i = JsNum.ToInt32(seed);
                if (u != (uint)e["state0"]) fails.Add("seed " + e["seed"] + " >>> 0: " + u + " != " + e["state0"]);
                if (i != (int)e["int32"]) fails.Add("seed " + e["seed"] + " | 0: " + i + " != " + e["int32"]);
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void LcgSameSequenceAsHtml()
        {
            int nLong = (int)G["nLong"];
            var seeds = (JArray)G["seeds"];
            Assert.Greater(seeds.Count, 0);
            foreach (JToken e in seeds)
            {
                double seed = TestPaths.Bits(e["seedBits"]);
                var r = Lcg.FromJsNumber(seed);
                Assert.AreEqual((uint)e["state0"], r.State, "seed " + e["seed"] + "의 처음 상태");
                var first = (JArray)e["firstStates"];
                double sum = 0, x = 0;
                for (int i = 0; i < nLong; i++)
                {
                    x = r.Next();
                    if (i < first.Count)
                    {
                        uint want = (uint)first[i];
                        Assert.AreEqual(want, r.State, "seed " + e["seed"] + "의 " + i + "번째 상태");
                        Assert.AreEqual((double)want, x * 4294967296.0, "seed " + e["seed"] + "의 " + i + "번째 수");
                    }
                    sum += x;   // HTML과 같은 차례로 더한다
                }
                Assert.AreEqual((string)e["lastBits"], TestPaths.BitsOf(x), "seed " + e["seed"] + "의 " + nLong + "번째 수");
                Assert.AreEqual((string)e["sumBits"], TestPaths.BitsOf(sum), "seed " + e["seed"] + "의 " + nLong + "개 합");
            }
        }

        [Test]
        public void LcgIsIRandom()
        {
            IRandom r = new Lcg(12345u);
            double x = r.Next();
            Assert.That(x, Is.GreaterThanOrEqualTo(0.0).And.LessThan(1.0));
        }

        [Test]
        public void NumberToStringSameAsHtml()
        {
            var fails = new List<string>();
            var list = (JArray)G["numToString"];
            Assert.Greater(list.Count, 1000);
            foreach (JToken e in list)
            {
                double x = TestPaths.Bits(e[0]);
                string want = (string)e[1];
                string got = JsNum.ToString(x);
                if (got != want) fails.Add((string)e[0] + ": " + got + " != " + want);
                if (fails.Count > 20) break;
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }
    }
}
