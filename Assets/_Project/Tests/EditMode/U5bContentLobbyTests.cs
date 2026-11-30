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
    /// U5-b: 로비의 지속 콘텐츠(PD.Game.ContentLobby)가 HTML game.js의 팝업·아이콘·날이 바뀜·1초마다의 일과 같은 것을 남기는지.
    /// 기준은 Tests/Golden/u5b_content_lobby.json (Tools/golden/make_u5b.js가 game.js의 함수들을 글 그대로 잘라 돌린 것).
    /// 한 일마다 남긴 것(팝업의 제목·본문 HTML·버튼, 닫기, 알림, 저장, 아이콘의 글과 빨간 점, 미션의 가기)과 저장의 지문을 견준다.
    /// </summary>
    public class U5bContentLobbyTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u5b_content_lobby.json");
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

        static IEnumerable<TestCaseData> Scenarios()
        {
            var list = new List<TestCaseData>();
            JArray sc = (JArray)TestPaths.Golden("u5b_content_lobby.json")["scenarios"];
            for (int i = 0; i < sc.Count; i++) list.Add(new TestCaseData(i).SetName("U5bScenario_" + i + "_" + (string)sc[i]["name"]));
            return list;
        }

        static TableSet _tables;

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
            var entries = new List<string>();
            ContentPop current = null;
            string lastBody = "";
            var lobby = new ContentLobby(db, save, rr, () => now);
            lobby.OnPop = p => { current = p; lastBody = p.Body; entries.Add(PopLine(p)); };
            lobby.OnClose = () => entries.Add("close");
            lobby.OnToast = t => entries.Add("toast|" + t);
            lobby.OnFlush = () => entries.Add("flush");
            lobby.OnTouchSave = () => entries.Add("touch");
            lobby.OnGo = g => entries.Add("go|" + g);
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
            var acts = (JArray)sc["acts"];
            var outs = (JArray)sc["out"];
            for (int i = 0; i < acts.Count; i++)
            {
                var a = (JArray)acts[i];
                string name = (string)a[0];
                entries.Clear();
                switch (name)
                {
                    case "boot": lobby.Boot(); break;
                    case "at": now = N(a[1]); break;
                    case "dailyCheck": lobby.DailyCheck(true); break;
                    case "refreshCc": lobby.RefreshCc(); break;
                    case "openIdle": lobby.OpenIdle(); break;
                    case "openMission": lobby.OpenMission(); break;
                    case "openAttend": lobby.OpenAttend(null); break;
                    case "openCodex": lobby.OpenCodex(); break;
                    case "btn":
                    {
                        int k = (int)N(a[1]);
                        ContentPopButton b = current != null && k < current.Buttons.Count ? current.Buttons[k] : null;
                        if (b == null) entries.Add("nobtn");
                        else if (b.Disabled) entries.Add("disabled");
                        else
                        {
                            current = null;
                            lobby.Click(b);
                        }
                        break;
                    }
                    case "data":
                    {
                        string key = (string)a[1], v = (string)a[2];
                        if (lastBody.IndexOf("data-" + key + "=\"" + v + "\"", StringComparison.Ordinal) < 0)
                        {
                            entries.Add("nodata");
                            break;
                        }
                        switch (key)
                        {
                            case "tab": lobby.MissionTab(v); break;
                            case "claim": lobby.MissionClaim(v); break;
                            case "tier": lobby.MissionTier(JsNum.Parse(v)); break;
                            case "go2": lobby.MissionGo(v); break;
                            default: Assert.Fail("모르는 단추 " + key); break;
                        }
                        break;
                    }
                    case "cdx":
                    {
                        string key = (string)a[1], v = (string)a[2];
                        if (key == "ctab") lobby.CodexTabClick(v);
                        else if (key == "ag") lobby.AchGroupClick(v);
                        else lobby.AchClaim(v);
                        break;
                    }
                    case "tick":
                    {
                        string ph = (string)a[2];
                        lobby.Phase = ph;
                        if (lobby.CcTick(N(a[1]), Array.IndexOf(ContentLobby.NoBattle, ph) >= 0))
                        {
                            if (ph == "lobby")
                            {
                                lobby.RefreshCc();
                                lobby.DailyCheck(true);
                                lobby.JackpotFxCheck();
                            }
                            if (ph == "pinball" || ph == "lobby") lobby.RenderJackpot(now);
                            if (ph == "pinball") lobby.JackpotFxCheck();
                        }
                        lobby.Phase = "lobby";
                        break;
                    }
                    case "band": lobby.BandTap(); break;
                    case "setClear": save.Stage.ClearId = N(a[1]); break;
                    case "give":
                    {
                        string k = (string)a[1];
                        save.Cur.Set(k, save.Cur.Get(k) + N(a[2]));
                        break;
                    }
                    case "bumpDaily":
                        foreach (string t in new[] { "login", "dungeon_run", "ball_shot", "enh", "rd_run", "box_open" }) ContentRules.Bump(db, save, t, 1000, "daily");
                        break;
                    case "bump": ContentRules.Bump(db, save, (string)a[1], N(a[2])); break;
                    case "achAdd": ContentRules.AchAdd(db, save, (string)a[1], N(a[2])); break;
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
