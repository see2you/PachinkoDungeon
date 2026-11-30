using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Content;
using PD.Core.Rules;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U5-c1: 도전 화면, 반복 던전·끝없는 탑의 고르기 화면, 소탕(PD.Game.ChallengeView)이 HTML game.js와 같은 것을 DOM에 쓰고 같은 일을 하는지.
    /// 기준은 Tests/Golden/u5c_challenge.json (Tools/golden/make_u5c.js가 game.js의 함수들을 글 그대로 잘라 돌린 것).
    /// </summary>
    public class U5cChallengeTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u5c_challenge.json");
                return _g;
            }
        }

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string PopLine(ContentPop p)
        {
            var b = new List<string>();
            foreach (ContentPopButton x in p.Buttons) b.Add(x.Label + ":" + (x.Main ? 1 : 0) + ":" + (x.Disabled ? 1 : 0));
            return string.Join("|", new[] { "pop", p.Title, p.Body, string.Join(",", b), p.Sticky ? "1" : "0", p.ClaimList ? "1" : "0" });
        }

        static string Dump(SaveState s)
        {
            string cc = s.Cc == null ? "undefined" : JsJson.Stringify(s.Cc);
            var cur = JsNode.NewObject();
            cur.Set("gold", JsNode.Num(s.Cur.Gold));
            cur.Set("exp", JsNode.Num(s.Cur.Exp));
            cur.Set("box", JsNode.Num(s.Cur.Box));
            cur.Set("ticket", JsNode.Num(s.Cur.Ticket));
            cur.Set("xticket", JsNode.Num(s.Cur.Xticket));
            cur.Set("ball", JsNode.Num(s.Cur.Ball));
            foreach (string k in s.Cur.Extra.Keys()) cur.Set(k, JsNode.Num(s.Cur.Extra[k]));
            var boxes = JsNode.NewObject();
            foreach (string k in s.Inv.Boxes.Keys()) boxes.Set(k, JsNode.Num(s.Inv.Boxes[k]));
            return string.Join("|", new[] { cc, JsJson.Stringify(cur), S(s.BallMult), JsJson.Stringify(boxes), S(s.Stage.ClearId) });
        }

        static string Hash16(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static double N(JToken t)
        {
            if (t == null || t.Type == JTokenType.Null) return double.NaN;
            return JsValue.ToNumber(t);
        }

        static TimeZoneInfo Zone(string id)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception)
            {
                Assert.Ignore("시간대 " + id + "를 찾지 못했다 (IANA 시간대가 없는 기기)");
                return null;
            }
        }

        static string StartJson(ContentRunReq r)
        {
            if (r.Tower) return "{\"tower\":true,\"floor\":" + S(r.Floor) + ",\"cutins\":null}";
            return "{\"dungeon\":\"" + r.Dungeon + "\",\"tier\":" + S(r.Tier) + ",\"part\":\"" + r.Part + "\"}";
        }

        static IEnumerable<TestCaseData> Scenarios()
        {
            var list = new List<TestCaseData>();
            JArray sc = (JArray)TestPaths.Golden("u5c_challenge.json")["scenarios"];
            for (int i = 0; i < sc.Count; i++) list.Add(new TestCaseData(i).SetName("U5cScenario_" + i + "_" + (string)sc[i]["name"]));
            return list;
        }

        [TestCaseSource("Scenarios")]
        public void ScenarioMatchesHtml(int index)
        {
            var sc = (JObject)((JArray)G["scenarios"])[index];
            if (_tables == null) _tables = TableSet.LoadDirectory(TestPaths.DataDir);
            RulesDb rdb = RulesJson.DbFromTables(_tables);
            ContentDb db = ContentJson.DbFromTables(_tables, rdb);
            db.Zone = Zone((string)sc["tz"]);
            var rr = new Lcg((uint)(long)sc["seed"]);
            SaveState save = GameRules.NewSave(rdb, rr);
            if (N(sc["clear"]) != 0) save.Stage.ClearId = N(sc["clear"]);
            double now = N(sc["start"]);
            ContentRules.Norm(db, save, now);
            ContentRules.Touch(db, save, now, true);
            ContentRules.Tick(db, save, now);
            if (N(sc["towerAt"]) != 0) save.Cc.Set("tower_floor", JsNode.Num(N(sc["towerAt"])));
            var entries = new List<string>();
            ContentPop current = null;
            var lobby = new ContentLobby(db, save, rr, () => now);
            lobby.OnPop = p => { current = p; entries.Add(PopLine(p)); };
            lobby.OnClose = () => entries.Add("close");
            lobby.OnToast = t => entries.Add("toast|" + t);
            lobby.OnFlush = () => entries.Add("flush");
            lobby.OnBand = v =>
            {
                entries.Add("hidden|jpBand|" + (v.Hidden ? 1 : 0));
                entries.Add("cls|jpBand|on|" + (v.On ? 1 : 0));
                entries.Add("text|jpTxt|" + v.Txt);
                entries.Add("html|jpSub|" + v.SubHtml);
                entries.Add("hidden|jpStrip|" + (v.StripHidden ? 1 : 0));
                entries.Add("text|jpStrip|" + v.StripText);
            };
            lobby.OnJackpotFx = (mode, done) => { entries.Add("fx|" + mode); done(); };
            lobby.OnIcons = ic =>
            {
                entries.Add("text|ccIdleTxt|" + ic.IdleText);
                entries.Add("cls|ccIdle|full|" + (ic.IdleFull ? 1 : 0));
                entries.Add("dot|ccIdle|" + (ic.DotIdle ? 0 : 1));
                entries.Add("dot|ccMission|" + (ic.DotMission ? 0 : 1));
                entries.Add("dot|menuChallenge|" + (ic.DotChallenge ? 0 : 1));
                entries.Add("dot|menuCodex|" + (ic.DotAchieve ? 0 : 1));
            };
            var view = new ChallengeView(lobby, rr);
            view.Dom = w => entries.Add(w[0] + "|" + w[1] + "|" + w[2]);
            view.OnPhase = p => entries.Add("phase|" + p);
            view.OnStart = r => entries.Add("start|" + StartJson(r));
            var acts = (JArray)sc["acts"];
            var outs = (JArray)sc["out"];
            for (int i = 0; i < acts.Count; i++)
            {
                var a = (JArray)acts[i];
                string name = (string)a[0];
                entries.Clear();
                switch (name)
                {
                    case "at":
                        now = N(a[1]);
                        ContentRules.Touch(db, save, now, true);
                        ContentRules.Tick(db, save, now);
                        break;
                    case "phase": view.SetPhase((string)a[1]); break;
                    case "main": view.Back(); break;
                    case "card": view.Card((string)a[1]); break;
                    case "part": view.Part((string)a[1]); break;
                    case "tier": view.Tier(N(a[1])); break;
                    case "btn":
                    {
                        string id = (string)a[1];
                        bool off = id == "rdGo" ? view.RdGoOff : id == "rdSweep" || id == "rdSweepAll" ? view.RdSweepOff : id == "towerGo" && view.TowerGoOff;
                        if (off)
                        {
                            entries.Add("disabled");
                            break;
                        }
                        switch (id)
                        {
                            case "rdGo": view.RdGo(); break;
                            case "rdSweep": view.Sweep(false); break;
                            case "rdSweepAll": view.Sweep(true); break;
                            case "rdBack": case "towerBack": view.SetPhase("challenge"); break;
                            case "towerGo": view.TowerGo(); break;
                            default: Assert.Fail("모르는 단추 " + id); break;
                        }
                        break;
                    }
                    case "popBtn":
                    {
                        int k = (int)N(a[1]);
                        ContentPopButton b = current != null && k < current.Buttons.Count ? current.Buttons[k] : null;
                        if (b == null || b.Disabled)
                        {
                            entries.Add("nobtn");
                            break;
                        }
                        current = null;
                        lobby.Click(b);
                        break;
                    }
                    case "win":
                        if ((string)a[1] == "tower") ContentRules.TowerWin(db, save, save.Cc.Get("tower_floor").ToNumber() + 1, rr);
                        else ContentRules.RdWin(db, save, (string)a[1], N(a[2]), null, rr);
                        break;
                    case "setClear": save.Stage.ClearId = N(a[1]); break;
                    default: Assert.Fail("모르는 일: " + name); break;
                }
                string got = string.Join("\n", entries) + " # " + Hash16(Dump(save));
                string want = (string)outs[i];
                if (want != got)
                {
                    string[] w = want.Split('\n'), g = got.Split('\n');
                    int k = 0;
                    while (k < w.Length && k < g.Length && w[k] == g[k]) k++;
                    Assert.Fail(sc["name"] + " " + i + "번째 " + a.ToString(Newtonsoft.Json.Formatting.None) + "의 " + k + "번째 줄\n기대: " + (k < w.Length ? w[k] : "(없음)") + "\n결과: " + (k < g.Length ? g[k] : "(없음)"));
                }
            }
        }
    }
}
