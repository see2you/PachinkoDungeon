using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Dungeon;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// U2-b: 던전 한 판(PD.Core.Dungeon.DungeonRun)이 HTML의 dungeon_core.js와 같은 결과를 내는지.
    /// 기준은 Tests/Golden/u2b_dungeon.json (Tools/golden/make_u2b.js가 HTML 코드로 돌린 판들).
    /// 판마다 같은 입력, 같은 씨앗, 같은 걸음으로 돌려, 일어난 일과 60걸음마다의 상태를 한 줄씩 견준다.
    /// </summary>
    public class U2bDungeonTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u2b_dungeon.json");
                return _g;
            }
        }

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string B(bool x)
        {
            return x ? "1" : "0";
        }

        static string U(DungeonUnit u)
        {
            if (u == null) return "-";
            return (u.IsHero ? "h" : "m") + S(u.Idx);
        }

        static string PhaseName(DungeonPhase p)
        {
            switch (p)
            {
                case DungeonPhase.Walk: return "walk";
                case DungeonPhase.Enter: return "enter";
                case DungeonPhase.Fight: return "fight";
                case DungeonPhase.Roulette: return "roulette";
                default: return "done";
            }
        }

        static string Buffs(DungeonUnit u)
        {
            var keys = new List<string>(u.Buffs.Keys);
            keys.Sort(StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (string k in keys) parts.Add(k + "=" + S(u.Buffs[k].V) + "@" + S(u.Buffs[k].Left));
            return string.Join("+", parts);
        }

        /// <summary>make_u2b.js의 snap()과 같은 글.</summary>
        static string Snap(DungeonRun run)
        {
            var head = new List<string>
            {
                S(run.T), S(run.Bt), S(run.Room), PhaseName(run.Phase), S(run.PhaseT), S(run.Balls), S(run.Base), S(run.Kills), S(run.Cleared), S(run.Gauge),
                B(run.Slot.On), B(run.Slot.Spinning), S(run.Slot.Mult), S(run.Slot.Left), S(run.Slot.SpinLeft), S(run.Slot.Count),
                S(run.RoomMult), S(run.S3Hold), S(run.CutSec), S(run.Casts),
                run.Cut != null ? "h" + S(run.Cut.Hero.Idx) + ":" + S(run.Cut.Left) : "-",
                run.Roulette != null ? S(run.Roulette.Idx) + ":" + S(run.Roulette.Mult) + ":" + S(run.Roulette.Before) + ":" + S(run.Roulette.After) : "-",
            };
            var hs = new List<string>();
            foreach (HeroUnit h in run.Heroes)
            {
                var lefts = new List<string>();
                foreach (SkillState s in h.Skills) lefts.Add(S(s.Left));
                hs.Add(string.Join(",", new[]
                {
                    S(h.Hp), S(h.Cd), S(h.HealCd), B(h.Alive), S(h.Shield), S(h.ShieldLeft), S(h.AtkN), S(h.KillN), S(h.Cutins), B(h.Wound),
                    S(h.WindB), S(h.ActB), S(h.Act), S(h.Hit), Buffs(h), string.Join("/", lefts),
                }));
            }
            var ms = new List<string>();
            foreach (MobUnit m in run.Mobs)
                ms.Add(string.Join(",", new[] { m.Type, S(m.Hp), S(m.Cd), B(m.Alive), S(m.Atk), S(m.Shield), Buffs(m) }));
            return string.Join(" ", head) + " | " + string.Join(";", hs) + " | " + string.Join(";", ms);
        }

        /// <summary>make_u2b.js의 hooks와 같은 줄을 적는다.</summary>
        sealed class TraceHooks : DungeonHooks
        {
            public readonly List<string> Lines = new List<string>();
            public int StepNo = -1;
            public DungeonRun Run;

            public void L(params string[] a)
            {
                Lines.Add(StepNo.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + string.Join(" ", a));
            }

            public override void OnSlotSpin(double mult) { L("slotSpin", S(mult)); }
            public override void OnSlotOn(double mult) { L("slotOn", S(mult)); }
            public override void OnSlotOff() { L("slotOff"); }
            public override void OnHit(HeroUnit h, DungeonUnit m, double dmg, bool crit, bool bySkill) { L("hit", U(h), U(m), S(dmg), B(crit), B(bySkill), S(m.Hp)); }
            public override void OnKill(DungeonUnit m, double gain, double baseBalls, double k) { L("kill", U(m), S(gain), S(baseBalls), S(k), Run != null ? S(Run.Balls) : "-", Run != null ? S(Run.Gauge) : "-"); }
            public override void OnHeal(HeroUnit h, DungeonUnit t, double v) { L("heal", U(h), U(t), S(v), S(t.Hp)); }
            public override void OnBuff(HeroUnit h, DungeonUnit t, string eff, double v) { L("buff", U(h), U(t), eff, S(v), S(t.Shield)); }
            public override void OnRevive(HeroUnit h, DungeonUnit t) { L("revive", U(h), U(t), S(t.Hp)); }
            public override void OnSkill(HeroUnit h, SkillDef s) { L("skill", U(h), s.Id, Run != null ? S(Run.S3Hold) : "-"); }
            public override void OnWalk(int room) { L("walk", S(room)); }

            public override void OnRoom(int room, string kind, double mult)
            {
                var ms = new List<string>();
                foreach (MobUnit m in Run.Mobs) ms.Add(m.Type + ":" + S(m.Hp) + ":" + S(m.Atk) + ":" + S(m.Cd));
                L("room", S(room), kind, S(mult), string.Join(",", ms));
            }

            public override void OnEnd(string kind) { L("end", kind); }
            public override void OnCutin(HeroUnit h, SkillDef s, double sec) { L("cutin", U(h), s.Id, S(sec)); }
            public override void OnCutinEnd(HeroUnit h, SkillDef s) { L("cutinEnd", U(h), s.Id); }
            public override void OnWindup(HeroUnit h) { L("windup", U(h), S(h.WindB)); }
            public override void OnHurt(MobUnit m, HeroUnit h, double dmg, bool heavy) { L("hurt", U(m), U(h), S(dmg), B(heavy), S(h.Hp), S(h.Shield)); }
            public override void OnFall(HeroUnit h) { L("fall", U(h)); }

            public override void OnClear(RouletteResult r)
            {
                L("clear", r != null ? S(r.Idx) + ":" + S(r.Mult) + ":" + S(r.Before) + ":" + S(r.After) : "null");
            }

            public override void OnRouletteStart(int idx, double mult) { L("rStart", S(idx), S(mult)); }
            public override void OnRouletteStop(double mult, double balls) { L("rStop", S(mult), S(balls)); }
        }

        /// <summary>make_u2b.js의 runScenario()와 같은 걸음으로 한 판을 돌린다.</summary>
        static List<string> RunScenario(DungeonCfg cfg, JObject sc)
        {
            StageDef stage = DungeonJson.Stage((JObject)sc["stage"]);
            List<PartyMemberDef> party = DungeonJson.Party((JArray)sc["party"]);
            var hooks = new TraceHooks();
            DungeonRun run = DungeonRun.Create(cfg, party, stage, Lcg.FromJsNumber((double)sc["seed"]), hooks);
            hooks.Run = run;
            hooks.Lines.Add("-1 snap " + Snap(run));
            double speed = (double)sc["speed"];
            double frames = (double)sc["frames"];
            int quitAt = (int)sc["quitAt"];
            Lcg frameRand = frames != 0 ? Lcg.FromJsNumber(frames) : null;
            Action<double> one = delegate (double d)
            {
                hooks.StepNo++;
                run.Step(d, d / speed);
                if (quitAt > 0 && hooks.StepNo == quitAt) hooks.L("quit", B(run.Quit()));
                if (hooks.StepNo % 60 == 0) hooks.Lines.Add(hooks.StepNo + " snap " + Snap(run));
            };
            int guard = 0;
            while (run.Phase != DungeonPhase.Done && guard++ < 400000)
            {
                if (frameRand != null)
                {
                    // 게임의 frame()과 같게: 한 화면의 시간(0 ~ 0.05초) × 배속을 1/60씩 나눠 흘린다
                    double left = JsMath.Min(0.05, frameRand.Next() * 0.05) * speed;
                    while (left > 1e-6 && run.Phase != DungeonPhase.Done)
                    {
                        double d = JsMath.Min(1.0 / 60, left);
                        left -= d;
                        one(d);
                    }
                }
                else one(1.0 / 60);
            }
            hooks.Lines.Add(hooks.StepNo + " final " + (run.Ended ?? "null") + " " + Snap(run));
            return hooks.Lines;
        }

        static string Describe(DungeonCfg c)
        {
            var sb = new StringBuilder();
            foreach (double x in new[] { c.CritChance, c.CritMult, c.AtkSpread, c.HeavyMult, c.MobSpread, c.WalkSec, c.EnterSec, c.GaugeMax, c.GaugePerHit,
                         c.GaugePerKill, c.SlotSec, c.SlotSpinSec, c.RouletteSpinSec, c.MultSumCap, c.SlotHoldSec })
                sb.Append(S(x)).Append(' ');
            foreach (WeightedValue w in c.MultTable) sb.Append(S(w.Value)).Append('x').Append(S(w.Weight)).Append(' ');
            foreach (double x in c.RouletteSegs) sb.Append(S(x)).Append(',');
            return sb.ToString();
        }

        [Test]
        public void CfgFromTablesSameAsHtml()
        {
            DungeonCfg fromGolden = DungeonJson.Cfg((JObject)G["cfg"]);
            DungeonCfg fromTables = DungeonJson.CfgFromTables(TableSet.LoadDirectory(TestPaths.DataDir));
            Assert.AreEqual(Describe(fromGolden), Describe(fromTables));
            Assert.Greater(fromTables.MultTable.Count, 0);
            Assert.Greater(fromTables.RouletteSegs.Count, 0);
        }

        [Test]
        public void EveryRunSameAsHtml()
        {
            DungeonCfg cfg = DungeonJson.Cfg((JObject)G["cfg"]);
            var scenarios = (JArray)G["scenarios"];
            Assert.Greater(scenarios.Count, 10);
            var fails = new List<string>();
            foreach (JToken t in scenarios)
            {
                var sc = (JObject)t;
                string name = (string)sc["name"];
                var want = ((JArray)sc["trace"]).ToObject<List<string>>();
                List<string> got = RunScenario(cfg, sc);
                int n = Math.Min(want.Count, got.Count), i = 0;
                while (i < n && want[i] == got[i]) i++;
                if (i < n || want.Count != got.Count)
                {
                    string w = i < want.Count ? want[i] : "(끝)", g = i < got.Count ? got[i] : "(끝)";
                    fails.Add(name + ": " + i + "번째 줄부터 다르다\n  HTML: " + w + "\n  C#:   " + g);
                }
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void EndsAndBallsSameAsHtml()
        {
            DungeonCfg cfg = DungeonJson.Cfg((JObject)G["cfg"]);
            foreach (JToken t in (JArray)G["scenarios"])
            {
                var sc = (JObject)t;
                if ((double)sc["frames"] != 0 || (int)sc["quitAt"] > 0 || (double)sc["speed"] != 1) continue;   // 걸음이 단순한 판만
                // 화면 없이 (hooks 없이) 돌려도 같은 끝이 나와야 한다
                DungeonRun run = DungeonRun.Create(cfg, DungeonJson.Party((JArray)sc["party"]), DungeonJson.Stage((JObject)sc["stage"]), Lcg.FromJsNumber((double)sc["seed"]));
                int guard = 0;
                while (run.Phase != DungeonPhase.Done && guard++ < 400000) run.Step(1.0 / 60);
                Assert.AreEqual((string)sc["ended"], run.Ended, (string)sc["name"]);
                Assert.AreEqual((double)sc["balls"], run.Balls, (string)sc["name"]);
            }
        }

        [Test]
        public void QuitOnlyBeforeRoulette()
        {
            DungeonCfg cfg = DungeonJson.Cfg((JObject)G["cfg"]);
            var sc = (JObject)((JArray)G["scenarios"])[0];
            DungeonRun run = DungeonRun.Create(cfg, DungeonJson.Party((JArray)sc["party"]), DungeonJson.Stage((JObject)sc["stage"]), new Lcg(1u));
            Assert.IsTrue(run.Quit());
            Assert.AreEqual("quit", run.Ended);
            Assert.AreEqual(DungeonPhase.Done, run.Phase);
            Assert.IsFalse(run.Quit());
            double t = run.T;
            run.Step(1.0 / 60);
            Assert.AreEqual(t, run.T, "끝난 판은 더 흐르지 않는다");
        }

        [Test]
        public void JsRoundMatchesHtml()
        {
            Assert.AreEqual(3.0, JsMath.Round(2.5));
            Assert.AreEqual(-2.0, JsMath.Round(-2.5));
            Assert.AreEqual(1.0, JsMath.Round(0.5));
            Assert.AreEqual(0.0, JsMath.Round(0.49999999999999994));
            Assert.AreEqual(-1.0, JsMath.Round(-1.5));
            Assert.AreEqual(4503599627370497.0, JsMath.Round(4503599627370497.0));
            Assert.IsTrue(double.IsNegativeInfinity(1.0 / JsMath.Round(-0.4)), "-0.4는 -0");
        }
    }
}
