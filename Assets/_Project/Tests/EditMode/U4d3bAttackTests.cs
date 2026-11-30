using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Rules;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-d3b1: 기본 공격의 이펙트(<see cref="DungeonFx.Attack"/>: 갈래 15가지, 맞을 적에 묶이기), 적의 공격(<see cref="DungeonFx.EnemyAttack"/>), 파편(emit·stepParts·drawParts),
    /// 섬광(tr·drawTr), drawBack·drawFront, releaseBattle·clearAttacks, 그리고 <see cref="DungeonSession.AtkSpec"/>(game.js atkSpec)와 JS의 Math.exp·atan2.
    /// 기준은 Tests/Golden/u4d3b_attack.json (Tools/golden/make_u4d3b.js가 fx.js와 game.js의 atkSpec을 node로 돌린 것): 캔버스에 부른 것이 한 글자도 같은가,
    /// 메시(<see cref="SceneMesh"/>)와 그림(<see cref="FxSprites"/>)으로 칠한 것이 Chromium의 캔버스와 같은 그림인가. 장면 안에서는 <see cref="U4d2SceneTests"/>가 본다.
    /// </summary>
    public class U4d3bAttackTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d3b_attack.json");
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

        static double Hex(string s)
        {
            return BitConverter.Int64BitsToDouble(long.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        static bool SameBits(double a, double b)
        {
            if (double.IsNaN(a) && double.IsNaN(b)) return true;
            return BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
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
        public void MathSameAsNode()
        {
            int n = 0, bad = 0;
            foreach (JArray e in (JArray)G["math"]["exp"])
            {
                double x = Hex((string)e[0]), want = Hex((string)e[1]), got = JsMath.Exp(x);
                n++;
                if (!SameBits(want, got) && bad++ < 5) Console.WriteLine("exp(" + x.ToString("R", CultureInfo.InvariantCulture) + ") node " + want.ToString("R", CultureInfo.InvariantCulture) + " / C# " + got.ToString("R", CultureInfo.InvariantCulture));
            }
            foreach (JArray e in (JArray)G["math"]["atan2"])
            {
                double y = Hex((string)e[0]), x = Hex((string)e[1]), want = Hex((string)e[2]), got = JsMath.Atan2(y, x);
                n++;
                if (!SameBits(want, got) && bad++ < 5) Console.WriteLine("atan2(" + y.ToString("R", CultureInfo.InvariantCulture) + ", " + x.ToString("R", CultureInfo.InvariantCulture) + ") node " + want.ToString("R", CultureInfo.InvariantCulture) + " / C# " + got.ToString("R", CultureInfo.InvariantCulture));
            }
            Assert.That(n, Is.GreaterThan(8000));
            Assert.AreEqual(0, bad, "Math.exp, Math.atan2");
        }

        /// <summary>장면을 그리는 세션 하나 (atkSpec을 묻는다). u4d2의 첫 판의 저장과 화면.</summary>
        static DungeonSession Session()
        {
            RulesDb db = RulesJson.DbFromTables(Tables);
            JObject r = (JObject)((JArray)TestPaths.Golden("u4d2_scene.json")["runs"])[0];
            SaveState save;
            return U4d2SceneTests.Session(r, db, DungeonJson.CfgFromTables(Tables), ViewJson.CfgFromTables(Tables), SceneArtJson.CfgFromTables(Tables), out save);
        }

        static string ThText(FxTheme th)
        {
            return string.Join(",", th.Core) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Deep) + ";" + th.Motif + ";" + JsNum.ToString(th.Pg);
        }

        [Test]
        public void AtkSpecSameAsHtml()
        {
            DungeonSession s = Session();
            int n = 0, bad = 0;
            foreach (JObject w in (JArray)G["atk"])
            {
                string id = (string)w["id"];
                FxAtk a = s.AtkSpec(id);
                var diffs = new List<string>();
                Action<string, string, string> eq = (k, x, y) => { if (x != y) diffs.Add(k + " HTML " + x + " / C# " + y); };
                Func<JToken, string> num = t => JsNum.ToString((double)t);
                eq("type", (string)w["type"], a.Type);
                eq("base", (string)w["base"], a.Base);
                eq("sprite", ((bool)w["sprite"]).ToString(), a.Sprite.ToString());
                eq("trailOff", ((bool)w["trailOff"]).ToString(), a.TrailOff.ToString());
                eq("from", num(w["from"][0]) + "," + num(w["from"][1]), JsNum.ToString(a.From[0]) + "," + JsNum.ToString(a.From[1]));
                eq("pre", num(w["pre"]), JsNum.ToString(a.Pre));
                eq("hit", num(w["hit"]), JsNum.ToString(a.Hit));
                eq("tv", num(w["tv"]), JsNum.ToString(a.Tv));
                eq("arc", num(w["arc"]), JsNum.ToString(a.Arc));
                eq("aoe", ((bool)w["aoe"]).ToString(), a.Aoe.ToString());
                eq("rate", num(w["rate"]), JsNum.ToString(a.Rate));
                eq("animLen", num(w["animLen"]), JsNum.ToString(a.AnimLen));
                eq("lead", num(w["lead"]), JsNum.ToString(a.Lead));
                eq("th", (string)w["th"], ThText(a.Th));
                n++;
                if (diffs.Count > 0 && bad++ < 5) Console.WriteLine(id + ": " + string.Join(", ", diffs));
            }
            Assert.AreEqual(21, n);
            Assert.AreEqual(0, bad, "atkSpec");
        }

        /// <summary>판 하나를 기준 결과의 일(ops)대로 다시 한다. 그릴 때마다 onDraw(번째, 캔버스).</summary>
        internal static DungeonFx Replay(JObject c, FxCfg cfg, DungeonSession s, Func<int, CanvasRec> canvas, Action<int, CanvasRec> onDraw)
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
                    case "attack": fx.Attack(heroes[(int)op[1]], s.AtkSpec((string)op[2]), (double)op[3], false); break;
                    case "enemy": fx.EnemyAttack(heroes[(int)op[1]]); break;
                    case "release": fx.ReleaseBattle(); break;
                    case "clear": fx.ClearAttacks(); break;
                    case "draw":
                    {
                        CanvasRec rec = canvas(draws);
                        fx.DrawBack(rec);
                        fx.DrawFront(rec);
                        onDraw(draws, rec);
                        draws++;
                        break;
                    }
                    default: Assert.Fail("모르는 일: " + k); break;
                }
            }
            return fx;
        }

        [Test]
        public void AttacksSameAsHtml()
        {
            FxCfg cfg = FxJson.CfgFromTables(Tables);
            DungeonSession s = Session();
            int cases = 0, draws = 0, bad = 0, badFull = 0, badEnd = 0, fullN = 0;
            foreach (JObject c in (JArray)G["cases"])
            {
                string name = c["id"] + " " + c["v"];
                var shas = (JArray)c["out"]["draws"];
                var full = new Dictionary<int, string>();
                foreach (JArray f in (JArray)c["out"]["full"]) full[(int)f[0]] = (string)f[1];
                int caseBad = 0;
                var rec = new CanvasRec();
                DungeonFx fx = Replay(c, cfg, s, i => { rec.Clear(); return rec; }, (i, r) =>
                {
                    string log = r.Log();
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
            Console.WriteLine("판 " + cases + ", 그리기 " + draws + " (글 전체 " + fullN + ")");
            Assert.That(cases, Is.GreaterThanOrEqualTo(42));
            Assert.That(draws, Is.GreaterThan(3000));
            Assert.AreEqual(0, badFull, "그리기 글");
            Assert.AreEqual(0, bad, "그리기 지문");
            Assert.AreEqual(0, badEnd, "끝");
        }

        /// <summary>공격 이펙트와 파편을 메시로 칠한 것이 Chromium의 캔버스와 같은 그림인가.</summary>
        [Test]
        public void LooksLikeChromium()
        {
            FxCfg cfg = FxJson.CfgFromTables(Tables);
            DungeonSession s = Session();
            var cases = (JArray)G["cases"];
            int n = 0;
            foreach (JObject sm in (JArray)G["pixels"])
            {
                JObject c = (JObject)cases[(int)sm["case"]];
                int at = (int)sm["draw"];
                CanvasRec got = null;
                Replay(c, cfg, s, i => { var r = new CanvasRec(); r.Layer(DungeonSession.FrontLayer); return r; }, (i, r) => { if (i == at) got = r; });
                int S = (int)sm["scale"], B = (int)sm["block"], W, H;
                var mesh = new SceneMesh { DevicePerUnit = S };
                mesh.Build(got.Cmds, DungeonSession.FrontLayer);
                double X0 = (double)sm["x0"], Y0 = (double)sm["y0"];
                float[] px = SceneMeshTests.Raster(mesh, S, X0, Y0, (double)sm["w"], (double)sm["h"], out W, out H);
                double mean;
                int worst, wx, wy;
                SceneMeshTests.Compare(sm, px, W, H, out mean, out worst, out wx, out wy);
                Console.WriteLine(sm["id"] + " " + sm["v"] + " 그리기 " + at + ": 평균 차이 " + mean.ToString("0.000") + ", 가장 큰 차이 " + worst
                    + " (판 " + (X0 + wx * B / (double)S) + ", " + (Y0 + wy * B / (double)S) + "), 삼각형 " + mesh.TriangleCount + ", 덩이 " + mesh.Runs.Count);
                // 지금 평균 ≤ 0.07, 가장 큰 덩이 ≤ 20 (화살촉의 뾰족한 이음과 가는 선: 이 시험의 래스터는 안티에일리어싱이 없다).
                // 꼬인 물방울(teardrop)을 부채꼴로 칠하면 29 · 36, 둥근 끝이 없으면 28이 되어 잡힌다
                Assert.That(mean, Is.LessThan(0.2), "평균 차이");
                Assert.That(worst, Is.LessThanOrEqualTo(24), "가장 크게 다른 덩이");
                n++;
            }
            Assert.That(n, Is.GreaterThanOrEqualTo(15));
        }

        /// <summary>새 그림(파편 넷, 불티, 빛기둥, 돔)이 만들어지고 비지 않았다.</summary>
        [Test]
        public void SpritesBuild()
        {
            FxTheme th = DungeonFx.TH["arcane"];
            var names = new List<string> { DungeonFx.EmberName(th), DungeonFx.PillarName(th.Mid), DungeonFx.DomeName(th) };
            foreach (string k in FxSprites.FragInk.Keys) names.Add(DungeonFx.FragName(k, th));
            foreach (string name in names)
            {
                int w, h;
                byte[] px = FxSprites.Bitmap(name, out w, out h);
                Assert.IsNotNull(px, name);
                Assert.AreEqual(w * h * 4, px.Length, name);
                int on = 0;
                for (int i = 3; i < px.Length; i += 4) if (px[i] > 8) on++;
                Assert.That(on, Is.GreaterThan(30), name);
            }
        }
    }
}
