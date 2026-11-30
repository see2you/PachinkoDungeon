using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-d3a: 큰 스킬의 컷인(<see cref="DungeonFx"/>: startCut, drawCutin, drawCut과 glow, runeRing, drawMotif, streak)과 등급의 빛(<see cref="DungeonFx.ArtLight"/> = art.js light + kit.js Kit.light).
    /// 기준은 Tests/Golden/u4d3_fx.json (Tools/golden/make_u4d3.js가 fx.js와 art.js·kit.js를 node로 돌린 것): 캔버스에 부른 것이 한 글자도 같은가,
    /// 메시(<see cref="SceneMesh"/>)와 그림(<see cref="FxSprites"/>)으로 칠한 것이 Chromium의 캔버스와 같은 그림인가.
    /// </summary>
    public class U4d3FxTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d3_fx.json");
                return _g;
            }
        }

        static TableSet Tables
        {
            get
            {
                if (_tables == null) _tables = TableSet.LoadDirectory(TestPaths.DataDir);
                return _tables;
            }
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

        static string Cut(FxCfg cfg, JObject c)
        {
            var fx = new DungeonFx(cfg);
            string id = (string)c["id"];
            var q = new CutQ
            {
                I = 0, Grade = (int)c["grade"], Id = id, Role = (string)c["role"] ?? "", Color = (string)c["color"], Ranged = (bool)c["ranged"], Name = (string)c["name"] ?? "",
                Skill = (string)c["skill"] ?? "", Dur = (double)c["dur"], Font = "disp",
                Face = (cv, x, yb, k) => cv.Mark("art", id, x - 4 * k, yb + 168 * k, k, 0.7, -1, false),
            };
            var rec = new CanvasRec();
            fx.Tick(1, 0, 0);
            fx.StartCut(q, new Lcg((uint)(double)c["seed"]));
            fx.Tick((double)c["t"], 0, 0);
            fx.DrawCutin(rec);
            return rec.Log();
        }

        static void FirstDiff(string a, string b, string name)
        {
            string[] x = a.Split('\n'), y = b.Split('\n');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                string p = i < x.Length ? x[i] : "(없음)", q = i < y.Length ? y[i] : "(없음)";
                if (p == q) continue;
                Console.WriteLine(name + " " + i + "째 줄\n  HTML " + p + "\n  C#   " + q);
                return;
            }
        }

        [Test]
        public void CutinSameAsHtml()
        {
            FxCfg cfg = FxJson.CfgFromTables(Tables);
            int n = 0, bad = 0, full = 0;
            foreach (JObject c in (JArray)G["cuts"])
            {
                string log = Cut(cfg, c), name = c["id"] + " 등급 " + c["grade"] + " t " + c["t"];
                n++;
                if (c["log"] != null && c["log"].Type == JTokenType.String)
                {
                    full++;
                    if ((string)c["log"] != log && bad < 3) FirstDiff((string)c["log"], log, name);
                }
                if (Sha16(log) != (string)c["sha"])
                {
                    if (bad++ < 5) Console.WriteLine(name + ": 다르다");
                }
            }
            Console.WriteLine("컷인 " + n + " (글 전체 " + full + ")");
            Assert.That(n, Is.GreaterThanOrEqualTo(100));
            Assert.AreEqual(0, bad, "컷인");
        }

        [Test]
        public void LightSameAsHtml()
        {
            int n = 0, bad = 0;
            foreach (JObject l in (JArray)G["lights"])
            {
                var rec = new CanvasRec();
                DungeonFx.ArtLight(rec, (double)l["x"], (double)l["y"], (double)l["scale"], (double)l["t"], (double)l["grade"], (string)l["color"], 1);
                string log = rec.Log(), want = (string)l["log"];
                n++;
                if (log != want && bad++ < 3) FirstDiff(want, log, "빛 등급 " + l["grade"] + " " + l["color"] + " t " + l["t"]);
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(40));
            Assert.AreEqual(0, bad, "빛");
        }

        /// <summary>컷인의 띠와 빛을 메시로 칠한 것이 Chromium의 캔버스와 같은 그림인가 (글과 얼굴은 빼고).</summary>
        [Test]
        public void LooksLikeChromium()
        {
            FxCfg cfg = FxJson.CfgFromTables(Tables);
            var cuts = (JArray)G["cuts"];
            var lights = (JArray)G["lights"];
            int n = 0;
            double worstMean = 0;
            foreach (JObject s in (JArray)G["pixels"])
            {
                var rec = new CanvasRec();
                if ((string)s["kind"] == "cut")
                {
                    JObject c = (JObject)cuts[(int)s["cut"]];
                    string id = (string)c["id"];
                    var fx = new DungeonFx(cfg);
                    var q = new CutQ
                    {
                        Grade = (int)c["grade"], Id = id, Role = (string)c["role"] ?? "", Color = (string)c["color"], Ranged = (bool)c["ranged"], Name = (string)c["name"] ?? "",
                        Skill = (string)c["skill"] ?? "", Dur = (double)c["dur"], Font = "disp",
                    };
                    fx.Tick(1, 0, 0);
                    fx.StartCut(q, new Lcg((uint)(double)c["seed"]));
                    fx.Tick((double)c["t"], 0, 0);
                    fx.DrawCutin(rec);
                }
                else
                {
                    JObject l = (JObject)lights[(int)s["light"]];
                    rec.Layer(2);
                    DungeonFx.ArtLight(rec, (double)l["x"], (double)l["y"], (double)l["scale"], (double)l["t"], (double)l["grade"], (string)l["color"], 1);
                }
                int S = (int)s["scale"], B = (int)s["block"], W, H;
                var mesh = new SceneMesh { DevicePerUnit = S };
                mesh.Build(rec.Cmds, 2);
                double X0 = (double)s["x0"], Y0 = (double)s["y0"];
                float[] px = SceneMeshTests.Raster(mesh, S, X0, Y0, (double)s["w"], (double)s["h"], out W, out H);
                double mean;
                int worst, wx, wy;
                SceneMeshTests.Compare(s, px, W, H, out mean, out worst, out wx, out wy);
                worstMean = Math.Max(worstMean, mean);
                Console.WriteLine(s["kind"] + " " + s["id"] + " 등급 " + s["grade"] + " t " + s["t"] + ": 평균 차이 " + mean.ToString("0.000") + ", 가장 큰 차이 " + worst
                    + " (판 " + (X0 + wx * B / (double)S) + ", " + (Y0 + wy * B / (double)S) + "), 삼각형 " + mesh.TriangleCount + ", 덩이 " + mesh.Runs.Count);
                // 지금 평균 ≤ 0.77, 가장 큰 덩이 ≤ 16 (빛의 가는 고리: 이 시험의 래스터는 안티에일리어싱이 없다). 방사 그라데이션을 6각으로 하면 평균 1.8, 빛 20이 되어 잡힌다
                Assert.That(mean, Is.LessThan(1.0), "평균 차이");
                Assert.That(worst, Is.LessThanOrEqualTo(18), "가장 크게 다른 덩이");
                n++;
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(12));
        }

        /// <summary>속성 문양의 SVG 길이 끝까지 읽히고 그림이 빈 것이 아니다 (20종).</summary>
        [Test]
        public void MotifsParse()
        {
            foreach (var kv in DungeonFx.SkillMotif)
            {
                Assert.That(FxSprites.Segments(kv.Value, 48, 48, 1.45).Count, Is.GreaterThan(3), kv.Key);
                int w, h;
                byte[] px = FxSprites.Bitmap(DungeonFx.MotifName(kv.Key, DungeonFx.TH["flame"]), out w, out h);
                Assert.AreEqual(96, w);
                int on = 0;
                for (int i = 3; i < px.Length; i += 4) if (px[i] > 0) on++;
                Assert.That(on, Is.GreaterThan(300), kv.Key);
            }
        }
    }
}
