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
    /// U4-d2: 던전 장면 (<see cref="DungeonSession"/>의 drawScene: 벽, 타일 판, 횃불, 배수 방의 기운, 슬롯 테두리, 흔들림, 발밑의 그림자와 등급 고리,
    /// 캐릭터 그림을 부르는 자리, 몬스터 Codex 시트의 칸과 크기와 그림자와 체력 막대, 피해 글자)와 HTML의 자리(heroX, mobGeo, mobXs 등).
    /// 기준은 Tests/Golden/u4d2_scene.json (Tools/golden/make_u4d2.js가 game.js의 같은 함수를 node로 돌린 것).
    /// 바닥 층의 메시(<see cref="SceneMesh"/>)는 <see cref="SceneMeshTests"/>.
    /// </summary>
    public class U4d2SceneTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4d2_scene.json");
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

        /// <summary>판 하나를 HTML과 같이 돌린다 (make_u4d2.js의 runCase). 프레임마다 부르는 것이 있으면 부른다.</summary>
        internal static DungeonSession Session(JObject r, RulesDb db, DungeonCfg dcfg, ViewCfg view, SceneArtCfg art, out SaveState save)
        {
            uint seed = (uint)(double)r["seed"];
            save = GameRules.LoadSave(db, (string)r["start"], new Lcg(seed + 7));
            DungeonSession session = null;
            session = new DungeonSession(db, dcfg, view, save, new Lcg(seed), new Lcg(seed + 1), null, id => session.AtkLead(id));
            session.Art = art;
            session.Effects = new DungeonFx(FxJson.CfgFromTables(Tables));   // 큰 스킬의 컷인 (U4-d3a)
            var sc = (JArray)r["screen"];
            session.SetScreen((double)sc[0], (double)sc[1]);
            return session;
        }

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void SceneSameAsHtml()
        {
            RulesDb db = RulesJson.DbFromTables(Tables);
            DungeonCfg dcfg = DungeonJson.CfgFromTables(Tables);
            ViewCfg view = ViewJson.CfgFromTables(Tables);
            SceneArtCfg art = SceneArtJson.CfgFromTables(Tables);
            int runs = 0, frames = 0, events = 0, badEvents = 0, badBlocks = 0, badFull = 0, badEnd = 0, badGeo = 0, idx = 0;
            // 에디터에서는 판 5와 10만 (TestBudget: 짧은 둘, 약한 덱의 흔들림·쓰러짐과 다른 공격 넷)
            foreach (JObject r in (JArray)G["runs"])
            {
                int ri = idx++;
                if (!TestBudget.Full && ri != 5 && ri != 10) continue;
                string name = (string)r["name"];
                SaveState save;
                DungeonSession session = Session(r, db, dcfg, view, art, out save);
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

                // 화면 배율과 슬롯마다의 그림 (출격 직후)
                var geo = (JObject)r["geo"];
                if ((double)geo["sprK"] != session.SprK || (double)geo["walkPx"] != session.WalkPx)
                {
                    badGeo++;
                    Console.WriteLine(name + ": sprK HTML " + geo["sprK"] + " / C# " + session.SprK + ", walkPx HTML " + geo["walkPx"] + " / C# " + session.WalkPx);
                }

                var fs = (JArray)r["fspec"];
                List<double> times = Frames((uint)(double)fs[0], (int)(double)fs[1], (string)fs[2]);
                var acts = new List<JArray>();
                foreach (JArray a in (JArray)r["acts"]) acts.Add(a);
                int ai = 0;
                var blocks = new List<string>();
                var block = new List<string>();
                var full = new Dictionary<int, string>();
                var wantFull = new HashSet<int>();   // 900프레임마다와 컷인 몇 프레임 (make_u4d2.js)
                foreach (JArray f in (JArray)r["out"]["full"]) wantFull.Add((int)(double)f[0]);
                var scroll = new Dictionary<int, double>();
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
                    if (frameNo % 900 == 0) scroll[frameNo] = session.WallScroll;
                    if (wantFull.Contains(frameNo)) full[frameNo] = text;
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
                if (SaveJson.Stringify(save) != (string)o["end"])
                {
                    badEnd++;
                    Console.WriteLine(name + ": 끝의 저장이 다르다");
                }
                foreach (JArray sv in (JArray)o["scroll"])
                {
                    double got;
                    if (!scroll.TryGetValue((int)(double)sv[0], out got) || got != (double)sv[1])
                    {
                        badGeo++;
                        Console.WriteLine(name + ": 프레임 " + sv[0] + "의 wallScroll HTML " + sv[1] + " / C# " + got);
                    }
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
            Console.WriteLine("판 " + runs + ", 프레임 " + frames + ", 일 " + events + TestBudget.Note("판 5와 10만 봄"));
            Assert.That(runs, Is.GreaterThanOrEqualTo(TestBudget.Full ? 9 : 2));
            Assert.That(frames, Is.GreaterThan(TestBudget.Full ? 20000 : 2000));
            Assert.That(badGeo, Is.EqualTo(0), "배율과 바닥");
            Assert.That(badEvents, Is.EqualTo(0), "일");
            Assert.That(badEnd, Is.EqualTo(0), "끝");
            Assert.That(badFull, Is.EqualTo(0), "그리기 글");
            Assert.That(badBlocks, Is.EqualTo(0), "그리기 지문");
        }

        /// <summary>그림자 그림(<see cref="DungeonSession.ShadowPixels"/>)이 HTML의 sprites/shadow.png와 같다.</summary>
        [Test]
        public void ShadowSameAsHtml()
        {
            var png = (JObject)G["shadow"];
            Assert.AreEqual(28, (int)png["w"]);
            Assert.AreEqual(10, (int)png["h"]);
            var rows = (JArray)png["rows"];
            for (int y = 0; y < 10; y++) Assert.AreEqual((string)rows[y], DungeonSession.ShadowPixels[y], "줄 " + y);
            Assert.AreEqual("20,16,28", (string)png["rgb"]);
        }
    }
}
