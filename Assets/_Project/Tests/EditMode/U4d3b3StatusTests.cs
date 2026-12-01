using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-d3b3: 전투 중 캐릭터의 상태 표시 (<see cref="FxStatus"/> = HTML js/fx_status.js의 shield·shieldHit·shieldBreak·heal).
    /// 기준은 Tests/Golden/u4d3b3_status.json (Tools/golden/make_u4d3b3.js가 fx_status.js를 node로 부른 것). 던전 장면에 붙인 것은 <see cref="U4d2SceneTests"/>가 본다.
    /// </summary>
    public class U4d3b3StatusTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d3b3_status.json");
                return _g;
            }
        }

        static int[] Ints(JToken t)
        {
            var a = (JArray)t;
            var o = new int[a.Count];
            for (int i = 0; i < a.Count; i++) o[i] = (int)a[i];
            return o;
        }

        static FxTheme Theme(JToken t)
        {
            if (t == null || t.Type == JTokenType.Null) return null;
            var a = (JArray)t;
            return new FxTheme(Ints(a[0]), Ints(a[1]), Ints(a[2]), Ints(a[3]), null, "", 0);
        }

        static string Sha16(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>판 하나를 그린다 (기준 결과의 인자대로).</summary>
        static void Draw(JObject c, CanvasRec rec)
        {
            var o = new FxStatusOpt { Th = Theme(c["th"]), Reduce = (bool)c["reduce"] };
            if (c["t"].Type != JTokenType.Null) o.T = (double)c["t"];
            if (c["age"].Type != JTokenType.Null) o.Age = (double)c["age"];
            if (c["frac"].Type != JTokenType.Null) o.Frac = (double)c["frac"];
            double x = (double)c["x"], y = (double)c["y"], h = (double)c["h"];
            switch ((string)c["fn"])
            {
                case "shield": FxStatus.Shield(rec, x, y, h, o); break;
                case "shieldHit": FxStatus.ShieldHit(rec, x, y, h, o); break;
                case "shieldBreak": FxStatus.ShieldBreak(rec, x, y, h, o); break;
                case "heal": FxStatus.HealFx(rec, x, y, h, o); break;
                default: Assert.Fail("모르는 함수: " + c["fn"]); break;
            }
        }

        [Test]
        public void ConstantsSameAsHtml()
        {
            JObject len = (JObject)G["len"];
            Assert.AreEqual((double)len["shieldHit"], FxStatus.LenShieldHit);
            Assert.AreEqual((double)len["shieldBreak"], FxStatus.LenShieldBreak);
            Assert.AreEqual((double)len["heal"], FxStatus.LenHeal);
            foreach (var pair in new[] { Tuple.Create(G["steel"], FxStatus.Steel), Tuple.Create(G["heal"], FxStatus.Heal) })
            {
                FxTheme want = Theme(pair.Item1), got = pair.Item2;
                CollectionAssert.AreEqual(want.Core, got.Core);
                CollectionAssert.AreEqual(want.Hot, got.Hot);
                CollectionAssert.AreEqual(want.Mid, got.Mid);
                CollectionAssert.AreEqual(want.Deep, got.Deep);
            }
        }

        [Test]
        public void StatusSameAsHtml()
        {
            int n = 0, drawn = 0, bad = 0, full = 0;
            var rec = new CanvasRec();
            foreach (JObject c in (JArray)G["cases"])
            {
                rec.Clear();
                Draw(c, rec);
                string log = rec.Log(), name = c["fn"] + " h " + c["h"] + " t " + c["t"] + " age " + c["age"] + " frac " + c["frac"] + (c["th"].Type == JTokenType.Null ? "" : " 색 단") + ((bool)c["reduce"] ? " 줄이기" : "");
                int lines = log.Length == 0 ? 0 : log.Split('\n').Length;
                if (lines > 0) drawn++;
                JToken want = c["log"];
                if (want != null)
                {
                    full++;
                    if ((string)want != log && bad++ < 4) Console.WriteLine(name + ": 글이 다르다");
                }
                else if ((string)c["sha"] != Sha16(log) || (int)c["n"] != lines)
                {
                    if (bad++ < 4) Console.WriteLine(name + ": 지문이 다르다 (줄 " + c["n"] + " / " + lines + ")");
                }
                n++;
            }
            Console.WriteLine("판 " + n + ", 그린 것 " + drawn + " (글 전체 " + full + ")");
            Assert.That(n, Is.GreaterThanOrEqualTo(800));
            Assert.That(drawn, Is.GreaterThanOrEqualTo(700));
            Assert.AreEqual(0, bad);
        }

        /// <summary>상태 표시를 메시로 칠한 것이 Chromium의 캔버스와 같은 그림인가.</summary>
        [Test]
        public void LooksLikeChromium()
        {
            var cases = (JArray)G["cases"];
            int n = 0;
            foreach (JObject sm in (JArray)G["pixels"])
            {
                JObject c = (JObject)cases[(int)sm["case"]];
                var rec = new CanvasRec();
                rec.Layer(DungeonSession.FrontLayer);
                Draw(c, rec);
                int S = (int)sm["scale"], B = (int)sm["block"], W, H;
                var mesh = new SceneMesh { DevicePerUnit = S };
                mesh.Build(rec.Cmds, DungeonSession.FrontLayer);
                double X0 = (double)sm["x0"], Y0 = (double)sm["y0"];
                float[] px = SceneMeshTests.Raster(mesh, S, X0, Y0, (double)sm["w"], (double)sm["h"], out W, out H);
                double mean;
                int worst, wx, wy;
                SceneMeshTests.Compare(sm, px, W, H, out mean, out worst, out wx, out wy);
                Console.WriteLine(c["fn"] + " h " + c["h"] + ": 평균 차이 " + mean.ToString("0.000") + ", 가장 큰 차이 " + worst + " (판 " + (X0 + wx * B / (double)S) + ", " + (Y0 + wy * B / (double)S) + "), 삼각형 " + mesh.TriangleCount);
                Assert.That(mean, Is.LessThan(0.2), "평균 차이");
                Assert.That(worst, Is.LessThanOrEqualTo(24), "가장 크게 다른 덩이");
                n++;
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(8));
        }
    }
}
