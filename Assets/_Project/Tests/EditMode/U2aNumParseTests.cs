using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// 글을 수로 바꾸기가 JS와 비트까지 같은지 (U2-a 고침, 2026-11-30).
    /// 유니티의 Mono·IL2CPP에서는 Json.NET이 부르는 <c>double.Parse</c>가 정확히 반올림하지 않아 표의 소수 14개가 다르게 읽혔다.
    /// 그래서 <see cref="JsNum.Parse"/>(JS의 Number(글))와 <see cref="TableJson"/>(JSON.parse)가 런타임의 BCL 없이 정확히 읽는다.
    /// 기준은 Tests/Golden/u2a_num.json (Tools/golden/make_u2a_num.js가 node로 낸 값): 어려운 소수(17자리, 반올림의 한가운데와 그 위아래,
    /// 가장 작은·큰 수 근처, 지수 표기, 긴 자릿수, 큰 정수, JS만 받는 글)와 난수로 만든 글.
    /// Mono로도 돌려 본다: Tools/dotnet/test_mono.sh.
    /// </summary>
    public class U2aNumParseTests
    {
        static JArray _cases;

        static JArray Cases
        {
            get
            {
                if (_cases == null) _cases = (JArray)TestPaths.Golden("u2a_num.json")["cases"];
                return _cases;
            }
        }

        static bool Same(double got, string want)
        {
            if (double.IsNaN(got)) return double.IsNaN(TestPaths.Bits(want));   // NaN끼리는 JS도 가리지 못한다
            return TestPaths.BitsOf(got) == want;
        }

        static string Show(string s)
        {
            return s.Length > 80 ? s.Substring(0, 80) + "…(" + s.Length + "자)" : s;
        }

        [Test]
        public void NumberOfStringSameAsJs()
        {
            Assert.Greater(Cases.Count, 5000);
            var fails = new List<string>();
            foreach (JToken c in Cases)
            {
                string s = (string)c[0], want = (string)c[1];
                double got = JsNum.Parse(s);
                if (!Same(got, want)) fails.Add("Number(\"" + Show(s) + "\") = " + TestPaths.BitsOf(got) + ", JS " + want);
                if (fails.Count > 20) break;
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void JsonNumberSameAsJsonParse()
        {
            var fails = new List<string>();
            int n = 0;
            foreach (JToken c in Cases)
            {
                string s = (string)c[0], want = (string)c[2];
                if (string.IsNullOrEmpty(want)) continue;
                n++;
                JToken v = TableJson.Parse("[" + s + "]")[0];
                double got = JsValue.ToNumber(v);
                if (!Same(got, want)) fails.Add("JSON.parse(" + Show(s) + ") = " + TestPaths.BitsOf(got) + ", JS " + want);
                if (fails.Count > 20) break;
            }
            Assert.Greater(n, 5000);
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void NumbersThatMonoReadWrong()
        {
            // 유니티 Test Runner에서 틀렸던 표의 수 (Mono의 double.Parse가 마지막 비트를 하나 틀렸다). 값은 node의 Number(글).
            var want = new Dictionary<string, string>
            {
                { "14.8441343181673", "402db0325f93eb6c" },
                { "513.991611416485", "40800feed1f76125" },
                { "5084.805726795184", "40b3dcce441c7ad3" },
                { "86576.3554271424", "40f52305afd45f0b" },
                { "48157313.58640166", "4186f6940cb0f35b" },
            };
            foreach (var kv in want)
            {
                Assert.AreEqual(kv.Value, TestPaths.BitsOf(JsNum.Parse(kv.Key)), "Number " + kv.Key);
                Assert.AreEqual(kv.Value, TestPaths.BitsOf(JsValue.ToNumber(TableJson.Parse(kv.Key))), "JSON " + kv.Key);
            }
        }

        [Test]
        public void JsonLikeJsonParse()
        {
            // 정수는 long, 소수와 지수는 double, -0은 -0, long에 안 드는 정수는 double
            Assert.AreEqual(JTokenType.Integer, TableJson.Parse("123").Type);
            Assert.AreEqual(JTokenType.Integer, TableJson.Parse("-999999999999999999").Type);
            Assert.AreEqual(JTokenType.Float, TableJson.Parse("1.0").Type);
            Assert.AreEqual(JTokenType.Float, TableJson.Parse("1e2").Type);
            Assert.AreEqual("8000000000000000", TestPaths.BitsOf(JsValue.ToNumber(TableJson.Parse("-0"))), "-0은 JS처럼 -0");
            Assert.AreEqual(1.2345678901234568e22, JsValue.ToNumber(TableJson.Parse("12345678901234567890123")));
            // 글: 이스케이프, 날짜처럼 보이는 글은 그대로
            Assert.AreEqual("a\"b\\c/d\b\f\n\r\t\u00e9\ud83d\ude00", (string)TableJson.Parse("\"a\\\"b\\\\c\\/d\\b\\f\\n\\r\\t\\u00e9\\ud83d\\ude00\""));
            Assert.AreEqual("2026-11-30T12:00:00Z", (string)TableJson.Parse("\"2026-11-30T12:00:00Z\""));
            // 같은 열쇠는 뒤의 값, 자리는 앞의 것
            var o = (JObject)TableJson.Parse("{\"a\":1,\"b\":2,\"a\":3}");
            Assert.AreEqual("a,b", string.Join(",", new List<string>(PropNames(o))));
            Assert.AreEqual(3.0, JsValue.ToNumber(o["a"]));
            // 빈칸 (JSON의 넷만)
            Assert.AreEqual(2, ((JArray)TableJson.Parse(" \t\r\n[ 1 , 2 ]\n")).Count);
            // JSON.parse가 받지 않는 것은 틀린 글
            foreach (string bad in new[]
                     {
                         "", " ", "[1,]", "{\"a\":1,}", "{'a':1}", "[1] x", "// c\n1", "/* c */ 1", "01", "1.", ".5", "+1", "-", "1e", "1e+", "0x10", "NaN", "Infinity",
                         "tru", "nul", "\"a", "\"\\x\"", "\"\\u12g4\"", "\"a\nb\"", "[1 2]", "{\"a\" 1}", "{1:2}", "\u00a01", "[", "{",
                     })
                Assert.Throws<JsonReaderException>(() => TableJson.Parse(bad), "틀린 글: " + bad);
            // 깊이 (256까지)
            Assert.DoesNotThrow(() => TableJson.Parse(new string('[', 256) + new string(']', 256)));
            Assert.Throws<JsonReaderException>(() => TableJson.Parse(new string('[', 300) + new string(']', 300)));
        }

        static IEnumerable<string> PropNames(JObject o)
        {
            foreach (JProperty p in o.Properties()) yield return p.Name;
        }

        [Test]
        public void NumberOfJsonValueLikeJs()
        {
            // DungeonJson.Num(글)는 JS의 Number(글)다
            Assert.AreEqual(12.0, DungeonJson.Num(new JValue(" 12 ")));
            Assert.AreEqual(0.0, DungeonJson.Num(new JValue("")));
            Assert.AreEqual(31.0, DungeonJson.Num(new JValue("0x1F")));
            Assert.IsTrue(double.IsNaN(DungeonJson.Num(new JValue("1,5"))));
            Assert.IsTrue(double.IsPositiveInfinity(DungeonJson.Num(new JValue("Infinity"))));
            Assert.AreEqual("402db0325f93eb6c", TestPaths.BitsOf(DungeonJson.Num(new JValue("14.8441343181673"))));
        }
    }
}
