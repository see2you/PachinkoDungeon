using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-c: 인트로 → 로딩 → 로비. 흐름(<see cref="IntroFlow"/>: 타이머, 막대, 팁, 배경 컷), 글, 자리(Art/UI/Styles/intro.uss),
    /// 움직임(<see cref="CssAnim"/>), 그라데이션(<see cref="CssGradient"/>).
    /// 기준은 Tests/Golden/u4c_intro.json (Tools/golden/make_u4c.js가 game.js의 줄을 node로 돌리고 샘플 html을 Chromium으로 켜서 잰 것).
    /// </summary>
    public class U4cIntroTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4c_intro.json");
                return _g;
            }
        }

        sealed class SeqRandom : IRandom
        {
            readonly Queue<double> _q = new Queue<double>();

            public SeqRandom(JArray xs)
            {
                foreach (JToken x in xs) _q.Enqueue((double)x);
            }

            public double Next()
            {
                return _q.Dequeue();
            }
        }

        static string Show(object[] e)
        {
            var parts = new List<string>();
            foreach (object o in e) parts.Add(o is double d ? JsNum.ToString(d) : Convert.ToString(o, CultureInfo.InvariantCulture));
            return "[" + string.Join(", ", parts) + "]";
        }

        static string Show(JArray e)
        {
            var parts = new List<string>();
            foreach (JToken o in e) parts.Add(o.Type == JTokenType.String ? (string)o : JsNum.ToString((double)o));
            return "[" + string.Join(", ", parts) + "]";
        }

        static bool Same(object[] c, JArray h)
        {
            if (c.Length != h.Count) return false;
            for (int i = 0; i < c.Length; i++)
            {
                if (h[i].Type == JTokenType.String)
                {
                    if (!(c[i] is string s) || s != (string)h[i]) return false;
                }
                else if (!(c[i] is double d) || BitConverter.DoubleToInt64Bits(d) != BitConverter.DoubleToInt64Bits((double)h[i])) return false;
            }
            return true;
        }

        [Test]
        public void FlowSameAsHtml()
        {
            int flows = 0, events = 0, bad = 0;
            foreach (JObject sc in (JArray)G["flows"])
            {
                var frames = (JArray)sc["frames"];
                var others = (JArray)sc["others"];
                int n = frames.Count;
                var q = new LoadQueue();
                q.Total += n + others.Count;
                var ready = new bool[n];
                var flow = new IntroFlow(q, n, (double)sc["fps"], k => ready[k], 0, true);
                var loads = new List<double[]>();     // [때, 컷 번호(그 밖의 그림은 -1), 풀림]
                for (int i = 0; i < n; i++)
                    if ((double)frames[i][0] >= 0) loads.Add(new[] { (double)frames[i][0], i, (double)frames[i][1] });
                foreach (JToken t in others)
                    if ((double)t >= 0) loads.Add(new[] { (double)t, -1, 0 });
                loads.Sort((a, b) => a[0] != b[0] ? a[0].CompareTo(b[0]) : a[1].CompareTo(b[1]));
                var taps = new List<double>();
                foreach (JToken t in (JArray)sc["taps"]) taps.Add((double)t);
                taps.Sort();
                var rand = new SeqRandom((JArray)sc["random"]);
                int li = 0, ti = 0;
                foreach (JToken tt in (JArray)sc["times"])
                {
                    double t = (double)tt;
                    while (li < loads.Count && loads[li][0] <= t)
                    {
                        double[] x = loads[li++];
                        if (x[1] >= 0) ready[(int)x[1]] = x[2] != 0;
                        q.Done++;
                    }
                    while (ti < taps.Count && taps[ti] <= t)
                    {
                        ti++;
                        flow.Tap(t, rand);
                    }
                    flow.Advance(t);
                }
                var log = (JArray)sc["out"]["log"];
                flows++;
                events += log.Count;
                int m = Math.Max(log.Count, flow.Log.Count), shown = 0;
                for (int i = 0; i < m; i++)
                {
                    object[] c = i < flow.Log.Count ? flow.Log[i] : null;
                    JArray h = i < log.Count ? (JArray)log[i] : null;
                    if (c != null && h != null && Same(c, h)) continue;
                    bad++;
                    if (shown++ < 3) Console.WriteLine("판 " + (flows - 1) + " 일 " + i + ": HTML " + (h != null ? Show(h) : "없음") + " / C# " + (c != null ? Show(c) : "없음"));
                }
                string gate = flow.Gate == IntroGate.Intro ? "intro" : flow.Gate == IntroGate.Loading ? "loading" : "null";
                Assert.AreEqual((string)sc["out"]["gate"], gate, "판 " + (flows - 1) + "의 끝 gate");
                Assert.AreEqual((double)sc["out"]["total"], q.Total);
                Assert.AreEqual((double)sc["out"]["done"], q.Done);
            }
            Console.WriteLine("흐름 " + flows + "판, 일 " + events + "개");
            Assert.That(flows, Is.GreaterThanOrEqualTo(40));
            Assert.That(events, Is.GreaterThan(3000));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void PickFrameSameAsHtml()
        {
            int n = 0, bad = 0;
            foreach (JArray c in (JArray)G["pick"])
            {
                string bits = (string)c[3];
                int k = IntroFlow.PickFrame((double)c[0], (int)(double)c[1], (double)c[2], j => bits[j] == '1');
                n++;
                if (k == (int)(double)c[4]) continue;
                bad++;
                if (bad <= 10) Console.WriteLine("pinBgFrame(" + JsNum.ToString((double)c[0]) + ", n " + c[1] + ", fps " + c[2] + ", " + bits + ") HTML " + c[4] + " / C# " + k);
            }
            Console.WriteLine("배경 고르기 " + n + "개");
            Assert.That(n, Is.GreaterThan(2000));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void TextsAndTipsSameAsHtml()
        {
            var t = (JObject)G["text"];
            Assert.AreEqual((string)t["title1"], IntroText.Title1);
            Assert.AreEqual((string)t["title2"], IntroText.Title2);
            Assert.AreEqual((string)t["sub"], IntroText.Sub);
            Assert.AreEqual((string)t["tap"], IntroText.Tap);
            Assert.AreEqual((string)t["legal"], IntroText.Legal);
            Assert.AreEqual((string)t["ltitle"], IntroText.LoadTitle);
            Assert.AreEqual((string)t["pct0"], IntroText.Pct0);
            var tips = (JArray)G["tips"];
            Assert.AreEqual(tips.Count, IntroFlow.Tips.Length);
            for (int i = 0; i < tips.Count; i++) Assert.AreEqual((string)tips[i], IntroFlow.Tips[i]);
            Assert.AreEqual("연발을 올리면 한 번에 여러 발을 쏜다. <b><color=#E6C272>구슬은 그만큼 준다.</color></b>", IntroText.TipRich(IntroFlow.Tips[0]));
            Assert.AreEqual("a <noparse><</noparse> b", IntroText.TipRich("a < b"));
            var cfg = (JObject)G["cfg"];                  // 표의 값 (PinballJson이 읽는다)
            TableSet tables = TableSet.LoadDirectory(TestPaths.DataDir);
            var pc = PinballJson.CfgFromTables(tables);
            Assert.AreEqual((double)cfg["bg_frames"], pc.BgFrames);
            Assert.AreEqual((double)cfg["bg_fps"], pc.BgFps);
        }

        /// <summary>USS의 <c>#id { left: …px; top: …px; width: …px; height: …px; }</c>가 HTML을 390 × 760으로 켜서 잰 자리와 같다.</summary>
        [Test]
        public void UssLayoutSameAsHtml()
        {
            string uss = File.ReadAllText(Path.Combine(TestPaths.ProjectRoot, "Assets", "_Project", "Art", "UI", "Styles", "intro.uss"));
            int n = 0;
            foreach (var kv in (JObject)G["layout"])
            {
                if (kv.Key == "intro-sub-text") continue;        // 글의 폭은 글꼴이 정한다 (유니티의 flex가 가운데에 둔다)
                Match m = Regex.Match(uss, "(?m)^#" + Regex.Escape(kv.Key) + "\\s*\\{([^}]*)\\}");
                Assert.IsTrue(m.Success, "intro.uss에 #" + kv.Key + "이 없다");
                string body = m.Groups[1].Value;
                string[] names = { "left", "top", "width", "height" };
                for (int i = 0; i < 4; i++)
                {
                    Match p = Regex.Match(body, "(?:^|[;\\s])" + names[i] + ":\\s*(-?[0-9.]+)px");
                    Assert.IsTrue(p.Success, "#" + kv.Key + "에 " + names[i] + "이 없다");
                    double want = (double)kv.Value[i], got = JsNum.Parse(p.Groups[1].Value);
                    Assert.That(got, Is.EqualTo(want).Within(0.001), "#" + kv.Key + " " + names[i]);
                    n++;
                }
            }
            var inner = (JArray)G["barInner"];
            Assert.AreEqual((double)inner[0], IntroArt.BarW);
            Assert.AreEqual((double)inner[1], IntroArt.BarH);
            Console.WriteLine("자리 " + n + "개");
            Assert.That(n, Is.GreaterThanOrEqualTo(48));
        }

        [Test]
        public void AnimSameAsHtml()
        {
            int n = 0;
            double worstO = 0, worstY = 0, worstS = 0;
            foreach (JArray d in (JArray)G["anim"]["dots"])
            {
                CssAnim.Dot c = CssAnim.LoadDot((int)(double)d[0], (double)d[1]);
                worstO = Math.Max(worstO, Math.Abs(c.Opacity - (double)d[2]));
                worstY = Math.Max(worstY, Math.Abs(c.Y - (double)d[3]));
                n++;
            }
            foreach (JArray s in (JArray)G["anim"]["stripe"])
            {
                worstS = Math.Max(worstS, Math.Abs(CssAnim.Stripe((double)s[0]) - (double)s[1]));
                n++;
            }
            Console.WriteLine("움직임 " + n + "개, 가장 큰 차이: opacity " + worstO + ", y " + worstY + "px, 줄무늬 " + worstS + "px");
            Assert.That(n, Is.GreaterThan(700));
            Assert.That(worstO, Is.LessThan(2e-5));    // Chromium은 소수 여섯 자리로 적는다
            Assert.That(worstY, Is.LessThan(2e-4));
            Assert.That(worstS, Is.LessThan(1e-3));
            Assert.AreEqual(0.0, CssAnim.Ease(0));
            Assert.AreEqual(1.0, CssAnim.Ease(1));
            Assert.That(CssAnim.CubicBezier(0, 0, 1, 1, 0.37), Is.EqualTo(0.37).Within(1e-9));   // linear
        }

        [Test]
        public void CoverSameAsCss()
        {
            double[] r = CssAnim.Cover(496, 640, 390, 760, 0.5, 0.23);   // 인트로의 사제 배경 (좌우 확장본 496 × 640)
            Assert.That(r[2], Is.EqualTo(589).Within(1e-9));
            Assert.That(r[3], Is.EqualTo(760).Within(1e-9));
            Assert.That(r[0], Is.EqualTo(-99.5).Within(1e-9));
            Assert.That(r[1], Is.EqualTo(0).Within(1e-9));
            r = CssAnim.Cover(800, 200, 390, 760, 0.5, 0.23);
            Assert.That(r[3], Is.EqualTo(760).Within(1e-9));
            Assert.That(r[0], Is.EqualTo((390 - 3040) * 0.5).Within(1e-9));
            r = CssAnim.Cover(100, 1000, 390, 760, 0.5, 0.23);
            Assert.That(r[2], Is.EqualTo(390).Within(1e-9));
            Assert.That(r[1], Is.EqualTo((760 - 3900) * 0.23).Within(1e-9));
        }

        /// <summary>그라데이션: C#이 그린 화소를 검정과 흰 바탕에 얹은 색이 Chromium이 그린 것과 ±3 안 (Chromium은 디더링한다).</summary>
        [Test]
        public void GradientsSameAsHtml()
        {
            var mine = new Dictionary<string, string>
            {
                { "introVeil", IntroArt.IntroVeil }, { "loadVeil", IntroArt.LoadVeil }, { "tap", IntroArt.Tap },
                { "barGold", IntroArt.BarGold }, { "barStripe", IntroArt.BarStripe }, { "barTip", IntroArt.BarTip },
            };
            int n = 0, worst = 0;
            foreach (JObject g in (JArray)G["grad"])
            {
                string id = (string)g["id"];
                Assert.AreEqual((string)g["css"], mine[id], id + "의 CSS 글이 HTML과 다르다");
                int w = (int)(double)g["w"], h = (int)(double)g["h"];
                byte[] px = CssGradient.Render(mine[id], w, h);
                int gw = 0;
                foreach (JArray p in (JArray)g["px"])
                {
                    int x = (int)(double)p[0], y = (int)(double)p[1], o = (y * w + x) * 4;
                    double a = px[o + 3] / 255.0;
                    for (int c = 0; c < 3; c++)
                    {
                        double v = px[o + c] * a;
                        int onBlack = (int)Math.Round(v), onWhite = (int)Math.Round(v + 255 * (1 - a));
                        gw = Math.Max(gw, Math.Abs(onBlack - (int)(double)p[2 + c]));
                        gw = Math.Max(gw, Math.Abs(onWhite - (int)(double)p[5 + c]));
                    }
                    n++;
                }
                Console.WriteLine(id + " " + w + "x" + h + ": 가장 큰 차이 " + gw);
                worst = Math.Max(worst, gw);
            }
            Console.WriteLine("그라데이션 화소 " + n + "개, 가장 큰 차이 " + worst + " / 255");
            Assert.That(n, Is.GreaterThan(3000));
            Assert.That(worst, Is.LessThanOrEqualTo(3));
        }

        [Test]
        public void GradientParse()
        {
            double[] c = CssGradient.Color("#c8b5fb31", out int end);
            Assert.AreEqual(9, end);
            Assert.That(c[3], Is.EqualTo(0x31 / 255.0).Within(1e-12));
            c = CssGradient.Color("rgba(5, 8, 22, .6) 10px", out end);
            Assert.AreEqual(18, end);
            Assert.That(c[0], Is.EqualTo(5 / 255.0).Within(1e-12));
            Assert.That(c[3], Is.EqualTo(0.6).Within(1e-12));
            c = CssGradient.Color("#abc", out end);
            Assert.That(c[0], Is.EqualTo(0xaa / 255.0).Within(1e-12));
            Assert.Throws<FormatException>(() => CssGradient.Parse("conic-gradient(red, blue)"));
            Assert.Throws<FormatException>(() => CssGradient.Parse("linear-gradient(90deg, red)"));
            byte[] px = CssGradient.Render("linear-gradient(90deg, #000 50%, #fff 50%)", 4, 1);   // 딱 끊김
            Assert.AreEqual(0, px[4]);
            Assert.AreEqual(255, px[8]);
            // 자리가 없는 멈춤이 이어지면 고르게 나눈다 (0, 2, 4, 6px): x = 2.5는 #f00(2)과 #0f0(4)의 1/4
            px = CssGradient.Render("linear-gradient(90deg, #000, #f00, #0f0, #fff)", 6, 1);
            Assert.AreEqual(191, px[8]);
            Assert.AreEqual(64, px[9]);
            // 되풀이는 첫 멈춤의 앞쪽으로도 이어진다: x = 0.5 → 2.5 (#000 2px, #fff 4px의 1/4)
            px = CssGradient.Render("repeating-linear-gradient(90deg, #000 2px, #fff 4px)", 8, 1);
            Assert.AreEqual(64, px[0]);
            // HTML의 그라데이션에는 위의 두 갈래가 없다 (멈춤마다 자리가 있거나 둘뿐이고, 줄무늬는 0에서 시작한다)
        }
    }
}
