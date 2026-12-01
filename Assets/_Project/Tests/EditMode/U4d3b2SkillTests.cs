using System;
using System.Collections.Generic;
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
    /// U4-d3b2a: 스킬의 이펙트 (<see cref="DungeonFx.PlaySkill"/>: 틀, skillAccent, impact·shake·zoomPunch, 잠깐 나오는 것, 역할의 FX 셋 crossfire·bulwark·grove,
    /// sceneTransform의 흔들림과 당겨 보기, drawBack의 어둡게·번짐, casting, 넷을 넘으면 가장 오래된 것을 지움)와 미리 그려 두는 그림(문양 고리 seal, 방패 판 plate).
    /// 기준은 Tests/Golden/u4d3b2_skill.json (Tools/golden/make_u4d3b2.js가 fx.js를 node로 돌린 것).
    /// </summary>
    public class U4d3b2SkillTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d3b2_skill.json");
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

        /// <summary>판 하나를 기준 결과의 일(ops)대로 다시 한다. 그릴 때마다 onDraw(번째, 캔버스, casting).</summary>
        internal static DungeonFx Replay(JObject c, FxCfg cfg, Func<int, CanvasRec> canvas, Action<int, CanvasRec, bool> onDraw)
        {
            var fx = new DungeonFx(cfg) { Rand = new Lcg((uint)(double)c["seed"]) };
            fx.Reset();
            var heroes = new List<FxHero>();
            foreach (JArray h in (JArray)c["heroes"]) heroes.Add(new FxHero { I = (int)h[0], X = (double)h[1], Fy = (double)h[2], Grade = (double)h[3] });
            var refs = new[] { new object(), new object(), new object(), new object() };
            fx.Sync(heroes, new List<FxEnemy>());
            int draws = 0;
            foreach (JArray op in (JArray)c["ops"])
            {
                string k = (string)op[0];
                switch (k)
                {
                    case "tick": fx.Tick((double)op[1], (double)op[2], (double)op[3]); break;
                    case "sync":
                    {
                        var es = new List<FxEnemy>();
                        foreach (JArray e in (JArray)op[1])
                            es.Add(new FxEnemy { X = (double)e[0], W = (double)e[1], H = (double)e[2], Lift = (double)e[3], Alive = (int)e[4] != 0, Ref = refs[(int)e[5]], Shown = (int)e[6] != 0 });
                        fx.Sync(heroes, es);
                        break;
                    }
                    case "skill":
                        fx.PlaySkill(new FxSkillQ { I = (int)op[1], Id = (string)op[2], Grade = (double)op[3], Role = (string)op[4], Color = (string)op[5], Ranged = (bool)op[6], Big = (bool)op[7] });
                        break;
                    case "enemy": fx.EnemyAttack(heroes[(int)op[1]]); break;
                    case "draw":
                    {
                        CanvasRec rec = canvas(draws);
                        fx.SceneTransform(rec);
                        fx.DrawBack(rec);
                        fx.DrawFront(rec);
                        onDraw(draws, rec, fx.Casting());
                        draws++;
                        break;
                    }
                    default: Assert.Fail("모르는 일: " + k); break;
                }
            }
            return fx;
        }

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void SkillsSameAsHtml()
        {
            SameAsHtml(G, Tables, 36, 3500);
        }

        /// <summary>기준 결과의 판을 모두 다시 해 그리기마다 글(의 지문)과 끝의 파편·이펙트 수를 견준다 (U4-d3b2b도 쓴다).</summary>
        internal static void SameAsHtml(JObject g, TableSet tables, int minCases, int minDraws)
        {
            FxCfg cfg = FxJson.CfgFromTables(tables);
            int cases = 0, draws = 0, bad = 0, badFull = 0, badEnd = 0, fullN = 0, idx = 0;
            int every = minCases > 50 ? 12 : 7;                    // 에디터에서는 열두 판(고유 큰 스킬) 또는 일곱 판(역할의 스킬)마다 하나 (TestBudget)
            foreach (JObject c in (JArray)g["cases"])
            {
                if (!TestBudget.Take(idx++, every)) continue;
                string name = c["fx"] + " " + c["id"] + " 등급 " + c["grade"] + ((bool)c["big"] ? " 큰 스킬" : " 작은 스킬");
                var shas = (JArray)c["out"]["draws"];
                var full = new Dictionary<int, string>();
                foreach (JArray f in (JArray)c["out"]["full"]) full[(int)f[0]] = (string)f[1];
                int caseBad = 0;
                var rec = new CanvasRec();
                DungeonFx fx = Replay(c, cfg, i => { rec.Clear(); return rec; }, (i, r, casting) =>
                {
                    string log = r.Log() + "\ncasting|" + (casting ? "true" : "false");
                    draws++;
                    string want;
                    if (full.TryGetValue(i, out want))
                    {
                        fullN++;
                        if (want != log && badFull++ < 3) FirstDiff(want, log, name + " 그리기 " + i);
                    }
                    if (i >= shas.Count || (string)shas[i] != Sha16(log))
                        if (caseBad++ == 0 && bad++ < 6) Console.WriteLine(name + ": 그리기 " + i + "이 다르다");
                });
                JObject o = (JObject)c["out"];
                if (fx.PartCount != (int)o["parts"] || fx.Peak != (double)o["peak"] || fx.FxCount != (int)o["fx"])
                {
                    if (badEnd++ < 3) Console.WriteLine(name + ": 끝의 파편 " + o["parts"] + "/" + fx.PartCount + ", peak " + o["peak"] + "/" + fx.Peak + ", 이펙트 " + o["fx"] + "/" + fx.FxCount);
                }
                cases++;
            }
            Console.WriteLine("판 " + cases + ", 그리기 " + draws + " (글 전체 " + fullN + ")" + TestBudget.Note(every));
            Assert.That(cases, Is.GreaterThanOrEqualTo(TestBudget.Least(minCases, every)));
            Assert.That(draws, Is.GreaterThan(TestBudget.Least(minDraws, every)));
            Assert.AreEqual(0, badFull, "그리기 글");
            Assert.AreEqual(0, bad, "그리기 지문");
            Assert.AreEqual(0, badEnd, "끝");
        }

        /// <summary>스킬의 이펙트를 메시로 칠한 것이 Chromium의 캔버스와 같은 그림인가 (문양 고리와 방패 판은 <see cref="MeshRaster"/>로 만든 그림).</summary>
        [Test]
        public void LooksLikeChromium()
        {
            // 지금 평균 ≤ 2.45, 가장 큰 덩이 ≤ 43. 스킬은 빛이 수십 겹 더해져 공격 이펙트(≤ 0.07)보다 크다: 크롬이 조금 더 밝고(등급 6 큰 스킬에서 파랑 평균 +3.6 / 255),
            // 큰 빛 알갱이(반지름 300)를 키울 때의 띠, 안티에일리어싱 없는 붓 가장자리 (2026-12-01에 두 그림을 나란히 놓고 확인)
            Pixels(G, Tables, 3.0, 50, 8);
        }

        internal static void Pixels(JObject g, TableSet tables, double maxMean, int maxWorst, int minN)
        {
            FxCfg cfg = FxJson.CfgFromTables(tables);
            var cases = (JArray)g["cases"];
            int n = 0;
            foreach (JObject sm in (JArray)g["pixels"])
            {
                JObject c = (JObject)cases[(int)sm["case"]];
                int at = (int)sm["draw"];
                CanvasRec got = null;
                Replay(c, cfg, i => { var r = new CanvasRec(); r.Layer(DungeonSession.FrontLayer); return r; }, (i, r, casting) => { if (i == at) got = r; });
                int S = (int)sm["scale"], B = (int)sm["block"], W, H;
                var mesh = new SceneMesh { DevicePerUnit = S };
                mesh.Build(got.Cmds, DungeonSession.FrontLayer);
                double X0 = (double)sm["x0"], Y0 = (double)sm["y0"];
                float[] px = SceneMeshTests.Raster(mesh, S, X0, Y0, (double)sm["w"], (double)sm["h"], out W, out H);
                double mean;
                int worst, wx, wy;
                SceneMeshTests.Compare(sm, px, W, H, out mean, out worst, out wx, out wy);
                Console.WriteLine(sm["fx"] + " 등급 " + sm["grade"] + ((bool)sm["big"] ? " 큰" : " 작은") + " 그리기 " + at + ": 평균 차이 " + mean.ToString("0.000") + ", 가장 큰 차이 " + worst
                    + " (판 " + (X0 + wx * B / (double)S) + ", " + (Y0 + wy * B / (double)S) + "), 삼각형 " + mesh.TriangleCount + ", 덩이 " + mesh.Runs.Count);
                Assert.That(mean, Is.LessThan(maxMean), "평균 차이");
                Assert.That(worst, Is.LessThanOrEqualTo(maxWorst), "가장 크게 다른 덩이");
                n++;
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(minN));
        }
    }
}
