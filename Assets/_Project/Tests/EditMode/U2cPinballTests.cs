using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Pinball;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// U2-c: 핀볼 판정(PD.Core.Pinball)이 HTML의 sim_core.js와 game.js의 핀볼 규칙과 같은 결과를 내는지.
    /// 기준은 Tests/Golden/u2c_pinball.json (Tools/golden/make_u2c.js가 HTML 코드로 돌린 판들).
    /// 판마다 같은 설정, 같은 씨앗, 같은 화면 시각과 누르기로 돌려, 일어난 일과 1초(240걸음)마다의 상태를 한 줄씩 견준다.
    /// </summary>
    public class U2cPinballTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u2c_pinball.json");
                return _g;
            }
        }

        const int SnapEvery = 240;

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        /// <summary>JS의 String(x). 넣지 않은 값(undefined)은 NaN으로 들고 있다.</summary>
        static string SU(double x)
        {
            return double.IsNaN(x) ? "undefined" : JsNum.ToString(x);
        }

        static string B(bool x)
        {
            return x ? "1" : "0";
        }

        /// <summary>판 설정: 기준 파일의 cfg(= db.pinball)에 판마다 바꾼 칸을 얕게 덮는다 (HTML Object.assign).</summary>
        static PinballCfg CfgOf(JObject sc)
        {
            var v = (JObject)G["cfg"].DeepClone();
            var over = sc["cfg"] as JObject;
            if (over != null) foreach (KeyValuePair<string, JToken> kv in over) v[kv.Key] = kv.Value.DeepClone();
            return PinballJson.Cfg(v, (JObject)G["reward"]);
        }

        /// <summary>시험용 저장: HTML의 save.cur, Rules.addBoxes, Rules.ballUse, Content 호출을 make_u2c.js와 같은 줄로 적는다.</summary>
        sealed class TestWallet : IPinballWallet
        {
            public double Ball, Gold, Exp, Box, Ticket, Mult, BallMultV;
            public double[] Boxes;
            public string[] BoxIds;
            public double[] BoxRates;
            public List<double> Jp;
            public int JpAt;
            public IRandom Rand;
            public TraceHooks T;

            public double Balls
            {
                get { return Ball; }
            }

            public double ShotMult
            {
                get { return Mult; }
            }

            public double BallMult()
            {
                return BallMultV > 0 ? BallMultV : 1;
            }

            public void Add(string kind, double amount)
            {
                switch (kind)
                {
                    case "gold": Gold += amount; break;
                    case "exp": Exp += amount; break;
                    case "ticket": Ticket += amount; break;
                    case "box":
                    {
                        double v = Box + amount;
                        if (v > Box) AddBoxes(v - Box);
                        break;
                    }
                    default: throw new ArgumentException(kind);
                }
            }

            // HTML Rules.addBoxes(db, save, n, rand): 받을 때 종류가 정해진다 (box_part_rate)
            void AddBoxes(double n)
            {
                var got = new double[BoxIds.Length];
                double m = Math.Max(0, Math.Floor(n));
                for (int i = 0; i < m; i++)
                {
                    double r = Rand.Next(), acc = 0;
                    int pick = BoxIds.Length - 1;
                    for (int j = 0; j < BoxIds.Length; j++)
                    {
                        acc += BoxRates[j];
                        if (r < acc)
                        {
                            pick = j;
                            break;
                        }
                    }
                    Boxes[pick]++;
                    got[pick]++;
                }
                Box = 0;
                foreach (double b in Boxes) Box += b;
                var parts = new List<string>();
                foreach (double g in got) parts.Add(S(g));
                T.L("box", S(n), string.Join(":", parts));
            }

            public void BallUse(double k)
            {
                double n = Math.Max(0, Math.Min(Math.Floor(k), Ball));
                Ball -= n;
                T.L("use", S(k), S(n));
            }

            public double JackpotShot(double k)
            {
                return Jp[JpAt++];
            }

            public void Achieve(string id, double n)
            {
                T.L("ach", id, S(n));
            }

            public void Mission(string type, double n)
            {
                T.L("bump", type, S(n));
            }
        }

        /// <summary>make_u2c.js의 기록과 같은 줄을 적는다.</summary>
        sealed class TraceHooks : PinballHooks
        {
            public readonly List<string> Lines = new List<string>();
            public PinballBoard Board;
            public Func<string> Snap;

            public long StepNo
            {
                get { return Board != null ? Board.StepCount - 1 : -1; }
            }

            public void L(params string[] a)
            {
                Lines.Add(StepNo.ToString(CultureInfo.InvariantCulture) + " " + string.Join(" ", a));
            }

            public override void OnSwing(double imp, PinBall b) { L("swing", S(imp), S(b.Id)); }
            public override void OnBumper(int k, double imp, bool broke, PinBall b, double boxes) { L("bumper", S(k), S(imp), B(broke), S(b.Id)); }
            public override void OnRing(PinBall b, bool queued) { L("ring", S(b.Id)); }
            public override void OnSlot(int idx, PinBall b, string kind, double amount) { L("slot", S(idx), S(b.Id)); }
            public override void OnGrant(string kind, double amountIn, double k, double jp, double given) { L("grant", kind, S(amountIn), SU(k), SU(jp), S(given)); }

            public override void OnFire(PinballShot q)
            {
                L("fire", S(Board.BatchN), S(q.K), S(q.Jp), S(q.Nx), S(q.Ny), S(q.At));
            }

            public override void OnLaunch(PinBall b) { L("launch", S(b.Id), S(b.X), S(b.Y), S(b.Vx), S(b.Vy)); }
            public override void OnSpinStart(PinballLed led) { L("spin", led.Result, string.Join("", led.Final), S(led.K), SU(led.Jp), S(led.Pending)); }
            public override void OnSpinEnd(PinballLed led) { L("spinEnd", led.Result, S(Board.FeverLeft)); }
            public override void OnSweep(PinBall b) { L("sweep", S(b.Id)); }
            public bool SettledSeen;

            public override void OnSettle(double keep)
            {
                SettledSeen = true;
                L("settle", S(keep));
            }

            public override void OnStep(long n)
            {
                long stepNo = n - 1;
                if (stepNo % SnapEvery == 0) Lines.Add(stepNo.ToString(CultureInfo.InvariantCulture) + " snap " + Snap());
            }
        }

        /// <summary>make_u2c.js의 snap()과 같은 글.</summary>
        static string SnapOf(PinballBoard bd, TestWallet w)
        {
            PinballStats st = bd.Stats;
            PinballLed led = bd.Led;
            var slots = new List<string>();
            foreach (double x in st.Slot) slots.Add(S(x));
            var boxes = new List<string>();
            foreach (double x in w.Boxes) boxes.Add(S(x));
            var ks = new List<string>();
            foreach (double[] k in led.Ks) ks.Add(S(k[0]) + ":" + S(k[1]));
            var stops = new List<string>();
            foreach (double x in led.Stops) stops.Add(S(x));
            string head = string.Join(" ", new[]
            {
                S(bd.Sim.T), S(bd.Acc), S(bd.FeverLeft), S(bd.InFlight), S(bd.BatchN), bd.HoldKey == null ? "-" : S(bd.HoldKey.Value), S(bd.HoldNext), S(bd.LockTotal),
                S(bd.QuietAt), S(bd.SettleAt), S(w.Ball), S(w.Gold), S(w.Exp), S(w.Box), S(w.Ticket), string.Join(":", boxes),
                string.Join(",", new[] { S(st.Fired), S(st.Resolved), string.Join(":", slots), S(st.Ring), S(st.Gold), S(st.Exp), S(st.Box), S(st.Ticket), S(st.BumperHits) }),
                string.Join(",", new[]
                {
                    S(led.Pending), ks.Count > 0 ? string.Join("/", ks) : "-", B(led.Spinning), S(led.Start), string.Join(":", stops), string.Join("", led.Final),
                    led.Result ?? "-", S(led.DoneAt), B(led.Win), S(led.K), double.IsNaN(led.Jp) ? "u" : S(led.Jp),
                }),
            });
            var q = new List<string>();
            foreach (PinballShot e in bd.Queue) q.Add(S(e.At) + "," + S(e.K) + "," + S(e.Jp) + "," + S(e.Nx) + "," + S(e.Ny));
            return head + " | " + (q.Count > 0 ? string.Join(";", q) : "-") + " | " + Bumpers(bd.Sim) + " | " + SwingOf(bd.Sim) + " | " + PinsOf(bd.Sim) + " | " + BallsOf(bd.Sim, false);
        }

        static string Bumpers(PinballSim sim)
        {
            var bs = new List<string>();
            foreach (PinballBumper b in sim.Bumpers) bs.Add(S(b.Hp) + "," + S(b.DownUntil) + "," + S(b.Hit));
            return string.Join(";", bs);
        }

        static string SwingOf(PinballSim sim)
        {
            PinballSwing s = sim.Swing;
            return string.Join(",", new[] { S(s.Angle), S(s.X1), S(s.Y1), S(s.X2), S(s.Y2), S(s.Hit) });
        }

        static string PinsOf(PinballSim sim)
        {
            double ph = 0, pn = 0;
            foreach (PinballPin p in sim.Pins)
                if (p.Hit > -9)
                {
                    pn++;
                    ph += p.Hit;
                }
            return S(pn) + "," + S(ph);
        }

        static string BallsOf(PinballSim sim, bool simOnly)
        {
            var list = new List<string>();
            foreach (PinBall b in sim.Balls)
            {
                if (simOnly)
                    list.Add(string.Join(",", new[] { S(b.Id), S(b.X), S(b.Y), S(b.Vx), S(b.Vy), S(b.At), S(b.Nudges), S(b.Shot), b.Rail != null ? S(b.Rail.Th) + ":" + S(b.Rail.End) : "-" }));
                else
                    list.Add(string.Join(",", new[] { S(b.Id), S(b.X), S(b.Y), S(b.Vx), S(b.Vy), S(b.At), S(b.Nudges), double.IsNaN(b.K) ? "u" : S(b.K), double.IsNaN(b.Jp) ? "u" : S(b.Jp) }));
            }
            return list.Count > 0 ? string.Join(";", list) : "-";
        }

        /// <summary>make_u2c.js의 runScenario()와 같은 화면 시각과 누르기로 한 판을 돌린다.</summary>
        static List<string> RunScenario(JObject sc)
        {
            PinballCfg cfg = CfgOf(sc);
            var rand = Lcg.FromJsNumber((double)sc["seed"]);
            var hooks = new TraceHooks();
            var start = (JObject)sc["start"];
            var rates = (JArray)sc["boxPartRate"];
            var w = new TestWallet
            {
                Ball = (double)sc["balls"], Gold = (double)start["gold"], Exp = (double)start["exp"], Box = (double)start["box"], Ticket = (double)start["ticket"],
                Mult = (double)sc["mult"], BallMultV = (double)sc["ballMult"], Boxes = ((JArray)start["boxes"]).ToObject<double[]>(),
                BoxIds = new string[rates.Count], BoxRates = new double[rates.Count], Jp = ((JArray)sc["jp"]).ToObject<List<double>>(), Rand = rand, T = hooks,
            };
            for (int i = 0; i < rates.Count; i++)
            {
                w.BoxIds[i] = (string)rates[i][0];
                w.BoxRates[i] = (double)rates[i][1];
            }
            var bd = new PinballBoard(cfg, rand, w, hooks);
            hooks.Board = bd;
            hooks.Snap = () => SnapOf(bd, w);
            hooks.Lines.Add("-1 snap " + SnapOf(bd, w));

            double speed = (double)sc["speed"], feverSaved = (double)sc["feverSaved"], nowMs = (double)sc["t0"], lastFrame = 0;
            double frames = (double)sc["frames"];
            Lcg frameRand = frames != 0 ? Lcg.FromJsNumber(frames) : null;
            int frameCount = (int)sc["frameCount"];
            var acts = new Dictionary<int, List<JArray>>();
            foreach (JToken a in (JArray)sc["acts"])
            {
                int f = (int)a[0];
                if (!acts.ContainsKey(f)) acts[f] = new List<JArray>();
                acts[f].Add((JArray)a);
            }
            bool paused = false, done = false;
            int frameNo;
            for (frameNo = 0; frameNo < frameCount; frameNo++)
            {
                double dms = frameRand != null ? 4 + frameRand.Next() * 60 : 1000.0 / 60;
                nowMs += dms;
                List<JArray> list;
                if (acts.TryGetValue(frameNo, out list))
                    foreach (JArray a in list)
                    {
                        string what = (string)a[1];
                        string val = a.Count > 2 ? S((double)a[2]) : "";
                        hooks.L("act", S(frameNo), what, val);
                        switch (what)
                        {
                            case "enter":
                                if (!bd.Enter(feverSaved)) hooks.L("toast", "던전에서 구슬을 벌어 오자");
                                break;
                            case "down": bd.HoldStart((int)a[2], nowMs, paused); break;
                            case "up": bd.HoldEnd((int)a[2]); break;
                            case "mult": w.Mult = (double)a[2]; break;
                            case "speed": speed = (double)a[2]; break;
                            case "pop": paused = (double)a[2] != 0; break;
                            default: throw new InvalidOperationException("모르는 행동 " + what);
                        }
                    }
                // HTML frame(): 화면 한 장의 초는 0.05에서 자른다
                double el = (nowMs - lastFrame) / 1000;
                if (el == 0 || double.IsNaN(el)) el = 0;
                el = JsMath.Min(0.05, el);
                lastFrame = nowMs;
                bd.Frame(el, nowMs, speed, paused);
                if (hooks.SettledSeen) done = true;
            }
            hooks.Lines.Add(S(bd.StepCount - 1) + " final " + S(frameNo) + " " + B(done) + " pinball " + SnapOf(bd, w));
            return hooks.Lines;
        }

        sealed class SimTrace : IPinballSimHooks
        {
            public readonly List<string> Lines = new List<string>();
            public long StepNo = -1;
            public double PinHits;

            public void L(params string[] a)
            {
                Lines.Add(StepNo.ToString(CultureInfo.InvariantCulture) + " " + string.Join(" ", a));
            }

            public void OnPin(PinballPin pin, double imp) { PinHits++; }
            public void OnSwing(double imp, PinBall b) { L("swing", S(imp), S(b.Id)); }
            public void OnBumper(int k, double imp, bool broke, PinBall b) { L("bumper", S(k), S(imp), B(broke), S(b.Id)); }
            public void OnRing(PinBall b) { L("ring", S(b.Id)); }
            public void OnSlot(int idx, PinBall b) { L("slot", S(idx), S(b.Id)); }
        }

        /// <summary>make_u2c.js의 runSimOnly(): sim_core.js의 spawn(관과 천장 레일)과 step만.</summary>
        static List<string> RunSimOnly(JObject sc)
        {
            PinballCfg cfg = CfgOf(sc);
            var tr = new SimTrace();
            var sim = new PinballSim(cfg, Lcg.FromJsNumber((double)sc["seed"]), tr);
            var geo = new List<string> { S(sim.Pins.Count), S(sim.Segs.Count) };
            foreach (PinballPin p in sim.Pins) geo.Add(S(p.X) + "," + S(p.Y));
            foreach (PinballSeg s in sim.Segs) geo.Add(string.Join(",", new[] { S(s.X1), S(s.Y1), S(s.X2), S(s.Y2), S(s.R), S(s.Rest) }));
            foreach (PinPoint p in sim.RoofPts) geo.Add(S(p.X) + "," + S(p.Y));
            foreach (PinPoint p in sim.BowlPts) geo.Add(S(p.X) + "," + S(p.Y));
            tr.Lines.Add("geo " + string.Join(" ", geo));
            Func<string> snap = () => string.Join(" | ", new[] { S(sim.T), S(tr.PinHits), Bumpers(sim), SwingOf(sim), BallsOf(sim, true) });
            tr.Lines.Add("-1 snap " + snap());
            double dt = (double)sc["dt"];
            int steps = (int)sc["steps"], every = (int)sc["every"], shots = (int)sc["shots"], shot = 0;
            for (int i = 0; i < steps; i++)
            {
                if (i % every == 0 && shot < shots)
                {
                    PinBall b = sim.Spawn(++shot);
                    tr.L("spawn", S(b.Id), S(b.X), S(b.Y), S(b.Rail.End));
                }
                sim.Step(dt);
                tr.StepNo++;
                if (tr.StepNo % SnapEvery == 0) tr.Lines.Add(tr.StepNo + " snap " + snap());
            }
            tr.Lines.Add(tr.StepNo + " final " + snap());
            return tr.Lines;
        }

        static string FirstDiff(string name, List<string> want, List<string> got)
        {
            int n = Math.Min(want.Count, got.Count), i = 0;
            while (i < n && want[i] == got[i]) i++;
            if (i == n && want.Count == got.Count) return null;
            string w = i < want.Count ? want[i] : "(끝)", g = i < got.Count ? got[i] : "(끝)";
            if (w.Length > 600) w = w.Substring(0, 600) + "…";
            if (g.Length > 600) g = g.Substring(0, 600) + "…";
            return name + ": " + i + "번째 줄부터 다르다\n  HTML: " + w + "\n  C#:   " + g;
        }

        static string Describe(PinballCfg c)
        {
            var sb = new StringBuilder();
            foreach (double x in new[]
                     {
                         c.W, c.H, c.DomeR, c.Gravity, c.Drag, c.Pin.Y0, c.Pin.Dy, c.Pin.Rows, c.Pin.Dx, c.Pin.OffA, c.Pin.OffB, c.BallR, c.PinR, c.RestPin, c.RestWall,
                         c.RestBall, c.RestDivider, c.RestGuide, c.Entry.X, c.Entry.Jitter, c.Entry.Vx, c.Entry.Vy, c.RailSpeed, c.Swing.X, c.Swing.Y, c.Swing.Half,
                         c.Swing.R, c.Swing.Amp, c.Swing.Period, c.Swing.Rest, c.Roof.Y0, c.Roof.HalfW, c.Roof.Sag, c.Bowl.Y0, c.Bowl.HalfW, c.Bowl.Sag, c.GuideR,
                         c.GuideN, c.Ring.X, c.Ring.Y, c.Ring.R, c.Ring.CatchR, c.Ring.EntryGold, c.Ring.OverflowGold, c.SlotTop, c.SlotLine, c.Mystery.BoxChance,
                         c.Mystery.Min, c.Mystery.Max, c.Mystery.Step, c.BumperR, c.BumperHP, c.BumperRespawn, c.BumperHitGold, c.BumperKick, c.Led.Ticket, c.Led.Fever,
                         c.Led.Gold, c.Led.GoldAmount, c.Led.MaxPending, c.FeverBallCnt, c.FeverMult, c.FeverKeep ? 1 : 0, c.BallStuckSec, c.LeaveShowSec,
                         c.FireLock ? 1 : 0, c.HoldGapSec, c.HoldLimit, c.Launch.TBend, c.Launch.TExit, c.Launch.THit, c.Launch.Deflector.X, c.Launch.Deflector.Y,
                         c.Launch.Deflector.Gap, c.Launch.Deflector.AngleMin, c.Launch.Deflector.AngleMax, c.Launch.Deflector.Bounce, c.Launch.Deflector.Keep,
                         c.Launch.Wall.Gap, c.Launch.Wall.N, c.Launch.Wall.Cap,
                     })
                sb.Append(S(x)).Append(' ');
            foreach (SlotDef s in c.Slots) sb.Append(s.Kind).Append(':').Append(S(s.Amount)).Append(' ');
            foreach (double[] b in c.Bumpers) sb.Append(S(b[0])).Append(',').Append(S(b[1])).Append(' ');
            foreach (double[] r in c.Launch.Rail) sb.Append(S(r[0])).Append(',').Append(S(r[1])).Append(' ');
            foreach (double[] e in c.ExtraPins) sb.Append(string.Join(",", Array.ConvertAll(e, S))).Append(' ');
            foreach (double[] e in c.Ledges) sb.Append(string.Join(",", Array.ConvertAll(e, S))).Append(' ');
            foreach (double x in c.ShotMults) sb.Append(S(x)).Append(',');
            var keys = new List<string>(c.Reward.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string k in keys) sb.Append(' ').Append(k).Append('=').Append(S(c.Reward[k]));
            return sb.ToString();
        }

        [Test]
        public void CfgFromTablesSameAsHtml()
        {
            TableSet tables = TableSet.LoadDirectory(TestPaths.DataDir);
            PinballCfg fromTables = PinballJson.CfgFromTables(tables);
            PinballCfg fromGolden = PinballJson.Cfg((JObject)G["cfg"], (JObject)G["reward"]);
            Assert.AreEqual(Describe(fromGolden), Describe(fromTables));
            Assert.AreEqual(5, fromTables.Slots.Count);
            Assert.IsNotNull(fromTables.Launch);
            Assert.IsNotNull(fromTables.Launch.Wall);
        }

        [Test]
        public void EveryBoardSameAsHtml()
        {
            var scenarios = (JArray)G["scenarios"];
            var fails = new List<string>();
            int boards = 0, sims = 0;
            foreach (JToken t in scenarios)
            {
                var sc = (JObject)t;
                string name = (string)sc["name"];
                var want = ((JArray)sc["trace"]).ToObject<List<string>>();
                bool simOnly = sc["simOnly"] != null && (bool)sc["simOnly"];
                List<string> got = simOnly ? RunSimOnly(sc) : RunScenario(sc);
                if (simOnly) sims++;
                else boards++;
                string d = FirstDiff(name, want, got);
                if (d != null) fails.Add(d);
            }
            Assert.GreaterOrEqual(boards, 8);
            Assert.GreaterOrEqual(sims, 2);
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void SettleAndLeave()
        {
            // 구슬이 다 떨어지면 정산으로 가고, 남은 피버는 fever_keep이 아니면 사라진다. 끝난 판은 더 흐르지 않는다.
            PinballCfg cfg = PinballJson.CfgFromTables(TableSet.LoadDirectory(TestPaths.DataDir));
            var hooks = new TraceHooks();
            var w = new TestWallet { Ball = 0, Mult = 1, BallMultV = 1, Boxes = new double[4], BoxIds = new[] { "a", "b", "c", "d" }, BoxRates = new[] { 0.25, 0.25, 0.25, 0.25 }, Jp = new List<double> { 0, 0, 0 }, T = hooks };
            var bd = new PinballBoard(cfg, new Lcg(1u), w, hooks);
            w.Rand = new Lcg(2u);
            hooks.Board = bd;
            hooks.Snap = () => "";
            Assert.IsFalse(bd.Enter(0), "구슬이 0개면 들어가지 않는다 (09 예외 1)");
            Assert.IsTrue(bd.Settled);
            w.Ball = 3;
            Assert.IsTrue(bd.Enter(5));
            Assert.AreEqual(0, bd.FeverLeft, "fever_keep 0이면 저장된 피버를 잇지 않는다");
            bd.Frame(0.016, 1000, 1, false);
            Assert.IsTrue(bd.LeaveShown, "처음 들어와 아직 쏘지 않았을 때는 로비로가 보인다");
            bd.HoldStart(1, 1000, true);
            Assert.AreEqual(0, bd.Queue.Count, "팝업이 떠 있으면 쏘지 않는다");
            bd.HoldStart(1, 1000, false);
            Assert.AreEqual(1, bd.Queue.Count);
            Assert.AreEqual(1, bd.InFlight);
            Assert.AreEqual(2, bd.BallsLeft);
            double keep = bd.Leave();
            Assert.AreEqual(0, keep);
            Assert.AreEqual(0, bd.InFlight, "판 위의 구슬은 가진 구슬로 돌아온다");
            Assert.AreEqual(3, w.Ball);
            double t = bd.Sim.T;
            bd.Frame(0.05, 2000, 1, false);
            Assert.AreEqual(t, bd.Sim.T, "끝난 판은 흐르지 않는다");
        }
    }
}
