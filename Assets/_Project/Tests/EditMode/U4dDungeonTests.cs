using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;
using PD.Game;
using PD.Save;

namespace PD.Tests
{
    /// <summary>
    /// U4-d: 던전 화면의 한 판 (<see cref="DungeonSession"/>: 출격, hooks, 클리어·전멸·끝내기의 저장, 종료의 알림, 연속 진행, 일시 정지)과
    /// 위아래 정보와 덮개의 그리기 (<see cref="CanvasRec"/>에 적은 것).
    /// 기준은 Tests/Golden/u4d_dungeon.json (Tools/golden/make_u4d.js가 game.js의 같은 함수를 node로 돌린 것).
    /// </summary>
    public class U4dDungeonTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d_dungeon.json");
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

        /// <summary>make_u4d.js의 가짜 자리: heroX(i) = 60 + 70i, heroTopY(i) = 300 - i, mobXs()[k] = 250 + 30k, mobTopY(m) = 320 - m.idx.</summary>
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

        /// <summary>make_u4d.js framesOf: 1000에서 시작, even 1000/60, jitter 8 + r × 26, slow 33.4, 그 뒤 r &lt; 0.004면 120 + r × 400.</summary>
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

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void RunsSameAsHtml()
        {
            RulesDb db = RulesJson.DbFromTables(Tables);
            DungeonCfg dcfg = DungeonJson.CfgFromTables(Tables);
            ViewCfg view = ViewJson.CfgFromTables(Tables);
            int runs = 0, frames = 0, events = 0, badEvents = 0, badBlocks = 0, badFull = 0, badEnd = 0, idx = 0;
            const int every = 4;                                   // 에디터에서는 네 판마다 하나 (TestBudget)
            foreach (JObject r in (JArray)G["runs"])
            {
                if (!TestBudget.Take(idx++, every)) continue;
                string name = (string)r["name"];
                uint seed = (uint)(double)r["seed"];
                SaveState save = GameRules.LoadSave(db, (string)r["start"], new Lcg(seed + 7));
                var leads = (JObject)r["lead"];
                var session = new DungeonSession(db, dcfg, view, save, new Lcg(seed), new Lcg(seed + 1), new FakeGeometry(),
                    id => leads[id] != null ? (double)leads[id] : 0);
                var log = new List<string>();
                int frameNo = -1;
                Action<string[]> L = parts => log.Add(JsNum.ToString(frameNo) + "|" + string.Join("|", parts));
                session.Flush += () => L(new[] { "save", Sha16(SaveJson.Stringify(save)) });
                session.PopOpened += (title, html, btns) =>
                {
                    var b = new List<string>();
                    foreach (PopButton x in btns) b.Add((x.Main ? "*" : "") + (x.Disabled ? "-" : "") + x.Label);
                    L(new[] { "pop", title, html, string.Join("|", b) });
                };
                session.PhaseChanged += p => L(new[] { "phase", p });
                session.Toast += s => L(new[] { "toast", s });
                session.Dom = (kind, id, v) => L(new[] { kind, id, Cell(v) });
                session.Sortie();

                var fs = (JArray)r["fspec"];
                List<double> times = Frames((uint)(double)fs[0], (int)(double)fs[1], (string)fs[2]);
                var acts = new List<JArray>();
                foreach (JArray a in (JArray)r["acts"]) acts.Add(a);
                int ai = 0;
                var blocks = new List<string>();
                var block = new List<string>();
                var full = new Dictionary<int, string>();
                for (frameNo = 0; frameNo < times.Count; frameNo++)
                {
                    double now = times[frameNo];
                    while (ai < acts.Count && (double)acts[ai][0] <= frameNo)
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
                    session.Frame(now);
                    string text = session.Canvas.Log();
                    block.Add(Sha16(text));
                    if (frameNo % 600 == 0) full[frameNo] = text;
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

                // 일어난 일
                var want = new List<string>();
                foreach (JArray e in (JArray)o["log"])
                {
                    var parts = new List<string>();
                    foreach (JToken x in e) parts.Add(Cell(x));
                    want.Add(string.Join("|", parts));
                }
                events += want.Count;
                for (int i = 0; i < Math.Max(want.Count, log.Count); i++)
                {
                    string a = i < want.Count ? want[i] : "(없음)", b = i < log.Count ? log[i] : "(없음)";
                    if (a == b) continue;
                    if (badEvents++ < 5) Console.WriteLine(name + " 일 " + i + "\n  HTML " + a + "\n  C#   " + b);
                }
                // 프레임 수와 끝의 저장
                if ((int)(double)o["framesRun"] != frameNo || (string)o["phase"] != session.Phase)
                {
                    badEnd++;
                    Console.WriteLine(name + ": 프레임 HTML " + o["framesRun"] + " / C# " + frameNo + ", 화면 HTML " + o["phase"] + " / C# " + session.Phase);
                }
                string endJson = SaveJson.Stringify(save);
                if (endJson != (string)o["end"])
                {
                    badEnd++;
                    Console.WriteLine(name + ": 끝의 저장이 다르다\n  HTML " + ((string)o["end"]).Substring(0, Math.Min(400, ((string)o["end"]).Length)) + "\n  C#   " + endJson.Substring(0, Math.Min(400, endJson.Length)));
                }
                // 그리기: 30프레임 묶음의 지문, 600프레임마다 글 전체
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
            Console.WriteLine("판 " + runs + ", 프레임 " + frames + ", 일 " + events + TestBudget.Note(every));
            Assert.That(runs, Is.GreaterThanOrEqualTo(TestBudget.Least(16, every)));
            Assert.That(frames, Is.GreaterThan(TestBudget.Least(40000, every)));
            Assert.That(badEvents, Is.EqualTo(0), "일");
            Assert.That(badEnd, Is.EqualTo(0), "끝");
            Assert.That(badFull, Is.EqualTo(0), "그리기 글");
            Assert.That(badBlocks, Is.EqualTo(0), "그리기 지문");
        }

        /// <summary>팝업의 HTML(기준 결과의 pop 글 전부)을 화면이 덩이로 나눈다: 덩이 수, 구슬 칸, "덱을 키워 보자"의 버튼, 남은 HTML 태그가 없음.</summary>
        [Test]
        public void PopHtmlBlocks()
        {
            int n = 0, grow = 0;
            foreach (JObject r in (JArray)G["runs"])
                foreach (JArray e in (JArray)r["out"]["log"])
                {
                    if ((string)e[1] != "pop") continue;
                    string html = (string)e[3];
                    List<PopBlock> blocks = PopHtml.Blocks(html);
                    int tops = System.Text.RegularExpressions.Regex.Matches(html, "<(p|div) class=\"(endline|endballs|firstline|endcp|popnote|popline|chainline|growline)\"").Count;
                    Assert.AreEqual(tops, blocks.Count, html);
                    foreach (PopBlock b in blocks)
                    {
                        if (b.Kind == "endballs")
                        {
                            Assert.AreEqual(4, b.Cells.Count, html);
                            Assert.That(b.Cells[1], Does.Not.Contain("{"));
                            continue;
                        }
                        Assert.That(b.Rich, Does.Not.Match("</?(p|div|span|i|small|button|canvas)\\b"), b.Rich);
                        Assert.That(b.Rich.Length, Is.GreaterThan(0), html);
                        if (b.Kind == "growline")
                        {
                            grow++;
                            Assert.That(b.Grow.Count, Is.GreaterThanOrEqualTo(1));
                            Assert.AreEqual(b.Grow.Count, b.GrowLabel.Count);
                        }
                    }
                    n++;
                }
            Assert.That(n, Is.GreaterThanOrEqualTo(15));
            Assert.That(grow, Is.GreaterThanOrEqualTo(2));
            List<PopBlock> x = PopHtml.Blocks("<p class=\"growline\"><span>덱을 키워 보자</span> <button type=\"button\" class=\"mini\" data-grow=\"gacha\">뽑기 <i class=\"cnt\">3</i></button></p>");
            Assert.AreEqual("뽑기 3", x[0].GrowLabel[0]);
            Assert.AreEqual("덱을 키워 보자", x[0].Rich);
        }

        [Test]
        public void MeasureSameAsChromium()
        {
            int n = 0;
            foreach (var kv in (JObject)G["measure"])
            {
                int i = kv.Key.IndexOf('|');
                string font = kv.Key.Substring(0, i), s = kv.Key.Substring(i + 1);
                Assert.AreEqual((double)kv.Value, CanvasRec.DefaultMeasure(font, s), kv.Key);
                n++;
            }
            Assert.That(n, Is.GreaterThan(100));
        }

        [Test]
        public void ColorsSameAsHtml()
        {
            var c = (JObject)G["col"];
            Assert.AreEqual((string)c["ink"], DungeonSession.Ink);
            Assert.AreEqual((string)c["cave"], DungeonSession.Cave);
            Assert.AreEqual((string)c["cave2"], DungeonSession.Cave2);
            Assert.AreEqual((string)c["stone"], DungeonSession.Stone);
            Assert.AreEqual((string)c["shade"], DungeonSession.Shade);
            Assert.AreEqual((string)c["torch"], DungeonSession.Torch);
            Assert.AreEqual((string)c["ember"], DungeonSession.Ember);
            Assert.AreEqual((string)c["aqua"], DungeonSession.Aqua);
            Assert.AreEqual((string)c["rose"], DungeonSession.Rose);
            Assert.AreEqual((string)c["cream"], DungeonSession.Cream);
            Assert.AreEqual((string)c["dim"], DungeonSession.Dim);
        }
    }
}
