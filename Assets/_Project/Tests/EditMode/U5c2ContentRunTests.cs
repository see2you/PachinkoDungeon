using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Content;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;
using PD.Game;
using PD.Save;

namespace PD.Tests
{
    /// <summary>
    /// U5-c2·U5-d3: 반복 던전·끝없는 탑의 판 (<see cref="DungeonSession"/>의 <c>RdStart</c>·<c>TowerStart</c>, 이긴 판의 횟수와 보상, 결과의 팝업, "다음 단계"·"다음 층"(컷인 수를 넘김),
    /// "닫기"로 반복 던전·탑 화면에, 구슬 판 대신 던전 이름)과 던전의 미션·업적 세기(dungeon_run, ach_mon_kill, ach_roulette_max, ach_dungeon_run,
    /// 1초마다의 ccTick: ach_auto_run 연속 진행의 최고, ach_mult_max 배수가 최대에 닿음).
    /// 기준은 Tests/Golden/u5c2_content_run.json (Tools/golden/make_u5c2.js가 game.js의 같은 함수를 content.js 그대로 node로 돌린 것). 틀은 U4dDungeonTests와 같다.
    /// </summary>
    public class U5c2ContentRunTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u5c2_content_run.json");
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

        /// <summary>make_u5c2.js(= make_u4d.js)의 가짜 자리.</summary>
        sealed class FakeGeometry : IDungeonGeometry
        {
            public double HeroX(int i) { return 60 + 70 * i; }
            public double HeroTopY(int i) { return 300 - i; }
            public double MobX(DungeonRun run, int idx) { return 250 + 30 * idx; }
            public double MobTopY(MobUnit m) { return 320 - m.Idx; }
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

        static List<double> Frames(uint seed, int n, string kind)
        {
            var r = new Lcg(seed + 99);
            var list = new List<double>();
            double t = 1000;
            for (int i = 0; i < n; i++)
            {
                double dt = 1000.0 / 60;
                if (kind == "jitter") dt = 8 + r.Next() * 26;
                else if (kind == "slow") dt = 33.4;
                if (r.Next() < 0.004) dt = 120 + r.Next() * 400;
                t += dt;
                list.Add(t);
            }
            return list;
        }

        static string Cell(JToken t)
        {
            if (t.Type == JTokenType.String) return (string)t;
            return JsNum.ToString((double)t);
        }

        static string Cell(object o)
        {
            if (o is string s) return s;
            if (o is double d) return JsNum.ToString(d);
            if (o is int i) return JsNum.ToString(i);
            return Convert.ToString(o, CultureInfo.InvariantCulture);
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

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void RunsSameAsHtml()
        {
            RulesDb db = RulesJson.DbFromTables(Tables);
            DungeonCfg dcfg = DungeonJson.CfgFromTables(Tables);
            ViewCfg view = ViewJson.CfgFromTables(Tables);
            ContentDb cdb = ContentJson.DbFromTables(Tables, db);
            int runs = 0, frames = 0, events = 0, badEvents = 0, badBlocks = 0, badFull = 0, badEnd = 0, contentRuns = 0, pops = 0, idx = 0;
            const int every = 4;                                   // 에디터에서는 긴 판(본 진행, 1,000프레임 넘음)을 네 판마다 하나 (TestBudget)
            foreach (JObject r in (JArray)G["runs"])
            {
                if (!TestBudget.Take(idx++, every) && (double)r["out"]["framesRun"] > 1000) continue;
                string name = (string)r["name"];
                uint seed = (uint)(double)r["seed"];
                cdb.Zone = Zone((string)r["tz"]);
                double now = (double)r["now"];
                var rand = new Lcg(seed);
                SaveState save = GameRules.LoadSave(db, (string)r["start"], new Lcg(seed + 7));
                var leads = (JObject)r["lead"];
                var session = new DungeonSession(db, dcfg, view, save, rand, new Lcg(seed + 1), new FakeGeometry(),
                    id => leads[id] != null ? (double)leads[id] : 0);
                var lobby = new ContentLobby(cdb, save, rand, () => now, ContentJson.PartNames(Tables) ?? ResultView.DefaultPartName);
                session.Content = lobby;
                var log = new List<string>();
                int frameNo = -1;
                Action<string[]> L = parts => log.Add(JsNum.ToString(frameNo) + "|" + string.Join("|", parts));
                lobby.OnTouchSave = () => L(new[] { "touch" });
                lobby.ChainCleared = () => session.Chain != null ? session.Chain.Cleared.Count : double.NaN;
                lobby.DungeonTick = session.MultMaxTick;
                session.Flush += () => L(new[] { "save", Sha16(SaveJson.Stringify(save)) });
                session.TouchSave += () => L(new[] { "touch" });
                session.PopOpened += (title, html, btns) =>
                {
                    var b = new List<string>();
                    foreach (PopButton x in btns) b.Add((x.Main ? "*" : "") + (x.Disabled ? "-" : "") + x.Label);
                    L(new[] { "pop", title, html, string.Join("|", b) });
                };
                session.PhaseChanged += p =>
                {
                    if (p == "rd") L(new[] { "phase", p, session.RdNowDungeon, JsNum.ToString(session.RdNowTier) });
                    else L(new[] { "phase", p });
                };
                session.Toast += s => L(new[] { "toast", s });
                session.Dom = (kind, id, v) => L(new[] { kind, id, Cell(v) });
                var how = (JArray)r["how"];
                if ((string)how[0] == "rd")
                {
                    session.RdNowDungeon = (string)how[1];
                    session.RdNowTier = (double)how[2];
                    session.RdStart();
                    contentRuns++;
                }
                else if ((string)how[0] == "tower")
                {
                    session.TowerStart(null);
                    contentRuns++;
                }
                else session.Sortie();

                var fs = (JArray)r["fspec"];
                List<double> times = Frames((uint)(double)fs[0], (int)(double)fs[1], (string)fs[2]);
                var acts = new List<JArray>();
                foreach (JArray a in (JArray)r["acts"]) acts.Add(a);
                var fullAt = new HashSet<int>();
                foreach (JToken x in (JArray)r["fullAt"]) fullAt.Add((int)(double)x);
                int ai = 0;
                var blocks = new List<string>();
                var block = new List<string>();
                var full = new Dictionary<int, string>();
                for (frameNo = 0; frameNo < times.Count; frameNo++)
                {
                    double t = times[frameNo];
                    // 할 일: [프레임, 일]. 프레임이 -1이면 팝업이 떠 있을 때
                    while (ai < acts.Count && ((double)acts[ai][0] >= 0 ? (double)acts[ai][0] <= frameNo : session.PopOpen))
                    {
                        string what = (string)acts[ai++][1];
                        L(new[] { "act", what });
                        if (what == "auto") session.ToggleAuto();
                        else if (what == "pause") session.OpenPause();
                        else if (what == "note") session.TapAutoNote();
                        else if (what.StartsWith("press:", StringComparison.Ordinal))
                        {
                            string lb = what.Substring(6);
                            PopButton b = session.PopButtons != null ? session.PopButtons.Find(x => x.Label == lb) : null;
                            if (b == null) { L(new[] { "nobutton", lb }); continue; }
                            if (b.Disabled) { L(new[] { "disabled", lb }); continue; }
                            session.Press(b);
                        }
                        else Assert.Fail("모르는 할 일: " + what);
                    }
                    if (session.Phase != "dungeon" || session.Run == null) break;
                    if (session.PopOpen && ai >= acts.Count) break;
                    session.Frame(t);
                    lobby.CcTick(t, false);                       // HTML frame(): 던전 뒤 ccTick(now). 던전은 시간이 쌓이지 않는 화면
                    string text = session.Canvas.Log();
                    block.Add(Sha16(text));
                    if (frameNo % 600 == 0 || fullAt.Contains(frameNo)) full[frameNo] = text;
                    if (block.Count == 30)
                    {
                        blocks.Add(Sha16(string.Join(",", block)));
                        block.Clear();
                    }
                }
                if (block.Count > 0) blocks.Add(Sha16(string.Join(",", block)));
                runs++;
                frames += frameNo;
                JObject o = (JObject)r["out"];

                var want = new List<string>();
                foreach (JArray e in (JArray)o["log"])
                {
                    var parts = new List<string>();
                    foreach (JToken x in e) parts.Add(Cell(x));
                    want.Add(string.Join("|", parts));
                    if ((string)e[1] == "pop") pops++;
                }
                events += want.Count;
                for (int i = 0; i < Math.Max(want.Count, log.Count); i++)
                {
                    string a = i < want.Count ? want[i] : "(없음)", b = i < log.Count ? log[i] : "(없음)";
                    if (a == b) continue;
                    if (badEvents++ < 5) Console.WriteLine(name + " 일 " + i + "\n  HTML " + a + "\n  C#   " + b);
                }
                if ((int)(double)o["framesRun"] != frameNo || (string)o["phase"] != session.Phase)
                {
                    badEnd++;
                    Console.WriteLine(name + ": 프레임 HTML " + o["framesRun"] + " / C# " + frameNo + ", 화면 HTML " + o["phase"] + " / C# " + session.Phase);
                }
                string endJson = SaveJson.Stringify(save);
                if (endJson != (string)o["end"])
                {
                    badEnd++;
                    string w = (string)o["end"];
                    int at = 0;
                    while (at < Math.Min(w.Length, endJson.Length) && w[at] == endJson[at]) at++;
                    int from = Math.Max(0, at - 120);
                    Console.WriteLine(name + ": 끝의 저장이 다르다 (" + at + "번째 글자부터)\n  HTML " + w.Substring(from, Math.Min(300, w.Length - from)) + "\n  C#   " + endJson.Substring(from, Math.Min(300, endJson.Length - from)));
                }
                var wb = (JArray)o["draws"];
                for (int i = 0; i < Math.Max(wb.Count, blocks.Count); i++)
                {
                    string a = i < wb.Count ? (string)wb[i] : "(없음)", b = i < blocks.Count ? blocks[i] : "(없음)";
                    if (a == b) continue;
                    if (badBlocks++ < 3) Console.WriteLine(name + ": 그리기 묶음 " + i + " (프레임 " + i * 30 + " ~)이 다르다");
                }
                foreach (JArray f in (JArray)o["full"])
                {
                    int at = (int)(double)f[0];
                    string a = (string)f[1], b;
                    full.TryGetValue(at, out b);
                    if (a == b) continue;
                    if (badFull++ < 3)
                    {
                        string[] x = a.Split('\n'), y = (b ?? "").Split('\n');
                        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
                        {
                            string p = i < x.Length ? x[i] : "(없음)", q = i < y.Length ? y[i] : "(없음)";
                            if (p == q) continue;
                            Console.WriteLine(name + " 프레임 " + at + "의 그리기 " + i + "째 줄\n  HTML " + p + "\n  C#   " + q);
                            break;
                        }
                    }
                }
            }
            Console.WriteLine("판 " + runs + " (반복 던전·탑 " + contentRuns + "), 프레임 " + frames + ", 일 " + events + ", 팝업 " + pops + TestBudget.Note(every));
            Assert.That(contentRuns, Is.GreaterThanOrEqualTo(10));
            Assert.That(pops, Is.GreaterThanOrEqualTo(20));
            Assert.That(badEvents, Is.EqualTo(0), "일");
            Assert.That(badEnd, Is.EqualTo(0), "끝");
            Assert.That(badFull, Is.EqualTo(0), "그리기 글");
            Assert.That(badBlocks, Is.EqualTo(0), "그리기 지문");
        }

        /// <summary>반복 던전·탑의 결과 팝업(받은 것의 목록 rwlist)을 던전 화면이 덩이로 나눈다: 줄마다 아이콘, 이름, 수.</summary>
        [Test]
        public void RewardListBlocks()
        {
            int lists = 0, rows = 0;
            foreach (JObject r in (JArray)G["runs"])
                foreach (JArray e in (JArray)r["out"]["log"])
                {
                    if ((string)e[1] != "pop") continue;
                    string html = (string)e[3];
                    List<PopBlock> blocks = PopHtml.Blocks(html);
                    int tops = System.Text.RegularExpressions.Regex.Matches(html, "<(p|div|ul) class=\"[a-z]+\">").Count;
                    Assert.AreEqual(tops, blocks.Count, html);
                    foreach (PopBlock b in blocks)
                    {
                        if (b.Kind != "rwlist") continue;
                        lists++;
                        int li = System.Text.RegularExpressions.Regex.Matches(html, "<li>").Count;
                        Assert.AreEqual(li * 3, b.Cells.Count, html);
                        for (int i = 0; i < b.Cells.Count; i += 3)
                        {
                            Assert.That(b.Cells[i], Does.Match("^(ball|gold|exp|ticket|box_[a-z]+)$"), html);
                            Assert.That(b.Cells[i + 1], Does.Not.Contain("<").And.Not.Contain("{"), html);
                            Assert.That(b.Cells[i + 2], Does.Match("^[0-9,]+$"), html);
                            rows++;
                        }
                    }
                }
            Assert.That(lists, Is.GreaterThanOrEqualTo(8));
            Assert.That(rows, Is.GreaterThanOrEqualTo(12));
        }
    }
}
