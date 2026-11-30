using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Rules;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-f1: 정산 화면 (<see cref="ResultView"/> = game.js toResult와 정산의 renderMain).
    /// 기준은 Tests/Golden/u4f_result.json (Tools/golden/make_u4f.js가 game.js의 같은 함수를 node로 돌린 것).
    /// </summary>
    public class U4fResultTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4f_result.json");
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

        static string Cell(JToken t)
        {
            if (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) return JsNum.ToString((double)t);
            if (t.Type == JTokenType.Boolean) return (bool)t ? "true" : "false";
            return (string)t;
        }

        static double Num(JToken o, string k, double d = 0)
        {
            JToken t = o != null ? o[k] : null;
            return t == null || t.Type == JTokenType.Null ? d : (double)t;
        }

        [Test]
        public void ResultSameAsHtml()
        {
            var fails = new List<string>();
            foreach (JObject run in (JArray)G["runs"])
            {
                string name = (string)run["name"];
                var c = (JObject)run["case"];
                RulesDb db = RulesJson.DbFromTables(Tables);
                SaveState save = GameRules.NewSave(db, new Lcg(1u));
                var b0 = (JObject)c["before"];
                save.Cur.Gold = Num(b0, "gold");
                save.Cur.Exp = Num(b0, "exp");
                save.Cur.Ticket = Num(b0, "ticket");
                save.Cur.Ball = Num(b0, "ball");
                var bb = b0["boxes"] as JObject;
                foreach (string k in RulesDb.BoxIds) save.Inv.Boxes[k] = Num(bb, k);
                save.Cur.Box = 0;
                foreach (string k in RulesDb.BoxIds) save.Cur.Box += save.Inv.Boxes.Get(k, 0);
                if (c["ballMult"] != null) save.BallMult = (double)c["ballMult"];
                if (c["cleared"] != null) save.Stage.ClearId = (double)c["cleared"];
                if (c["fail"] != null) save.Stage.FailCnt = (double)c["fail"];
                if (c["auto"] != null) save.Set.AutoAdvance = 1;
                if (c["boxFirst"] != null) save.Flag["box_first"] = 1;
                ResultView.Before before = ResultView.Snapshot(db, save);
                var a = (JObject)c["after"];
                save.Cur.Gold += Num(a, "gold");
                save.Cur.Exp += Num(a, "exp");
                save.Cur.Ticket += Num(a, "ticket");
                if (a["ball"] != null) save.Cur.Ball = (double)a["ball"];
                var ab = a["boxes"] as JObject;
                foreach (string k in RulesDb.BoxIds)
                {
                    double n = Num(ab, k);
                    save.Inv.Boxes[k] = save.Inv.Boxes.Get(k, 0) + n;
                    save.Cur.Box += n;
                }
                DungeonSession.LastRunInfo lastRun = null;
                var lr = c["lastRun"] as JObject;
                if (lr != null)
                {
                    var cl = (JObject)lr["clear"];
                    var rw = (JObject)cl["rewards"];
                    lastRun = new DungeonSession.LastRunInfo
                    {
                        Stage = (string)lr["stage"], Cleared = (double)lr["cleared"], Rooms = (double)lr["rooms"], FirstShown = (bool)lr["firstShown"],
                        Clear = new StageClearResult { First = (bool)cl["first"], Rewards = new StageRewards { Gold = Num(rw, "gold"), Box = Num(rw, "box"), Ticket = Num(rw, "ticket") } }
                    };
                }
                DungeonSession.ChainInfo chain = null;
                var ch = c["chain"] as JObject;
                if (ch != null)
                {
                    var f = (JObject)ch["first"];
                    chain = new DungeonSession.ChainInfo { Runs = (double)ch["runs"], FirstN = (double)ch["firstN"], FirstGold = Num(f, "gold"), FirstBox = Num(f, "box"), FirstTicket = Num(f, "ticket"), SettleShown = (bool)ch["settleShown"] };
                }

                var got = new List<string>();
                double now = 0;
                var view = new ResultView();
                view.Dom = e => got.Add(JsNum.ToString(now) + "|" + string.Join("|", e));
                bool open = view.Open(db, save, before, lastRun, chain);
                if (!open) got.Add("0|lobby");
                // 막대의 움직임: 때가 된 것을 차례로 (기준 결과의 가짜 시계와 같다)
                foreach (double t in new double[] { 16, 32, 650 })
                {
                    now = t;
                    view.Advance(t);
                }
                var o = (JObject)run["out"];
                var want = new List<string>();
                foreach (JToken e in (JArray)o["log"])
                {
                    var parts = new List<string>();
                    foreach (JToken x in (JArray)e) parts.Add(Cell(x));
                    want.Add(string.Join("|", parts));
                }
                for (int i = 0; i < System.Math.Max(want.Count, got.Count); i++)
                {
                    string w = i < want.Count ? want[i] : "(없음)", g = i < got.Count ? got[i] : "(없음)";
                    if (w == g) continue;
                    fails.Add(name + ": " + i + "번째가 다르다. 기준 " + w + " / 유니티 " + g);
                    break;
                }
                Assert.AreEqual((string)o["phase"], open ? "result" : "lobby", name + ": 화면");
                if (lastRun != null) Assert.AreEqual((bool)o["firstShown"], lastRun.FirstShown, name + ": 첫 클리어 줄을 보였다");
                if (chain != null) Assert.AreEqual((bool)o["settleShown"], chain.SettleShown, name + ": 연속 진행 정산");
                Assert.AreEqual(Cell(o["boxFirst"]), JsNum.ToString(save.Flag.Get("box_first", 0)), name + ": 상자 처음 표시");
            }
            if (fails.Count > 0) Assert.Fail(string.Join("\n", fails));
        }
    }
}
