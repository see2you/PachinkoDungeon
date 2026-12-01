using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Pinball;
using PD.Core.Rules;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-e: 핀볼 화면 (<see cref="PinballView"/>: 판이 알린 일로 만든 연출, 판 그리기, 전광판·로비로·배수·피버 띠·발사 버튼·재화 줄의 글).
    /// 기준은 Tests/Golden/u4e_pinball_view.json (Tools/golden/make_u4e.js가 game.js의 같은 함수를 node로 돌린 것).
    /// 판의 규칙은 U2-c(<see cref="PinballBoard"/>)가 이미 같음을 보였다. 여기서는 화면이 같은지 본다.
    /// </summary>
    public class U4ePinballViewTests
    {
        static JObject _g;
        static TableSet _tables;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4e_pinball_view.json");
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

        // 기준의 일 한 줄을 글로 (수는 JS String(수))
        static string Cell(JToken t)
        {
            if (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) return JsNum.ToString((double)t);
            if (t.Type == JTokenType.Boolean) return (bool)t ? "true" : "false";
            return (string)t;
        }

        sealed class Run
        {
            public readonly List<string> Log = new List<string>();
            public readonly List<string> Draws = new List<string>();
            public readonly List<KeyValuePair<int, string>> Full = new List<KeyValuePair<int, string>>();
            public int FramesRun;
            public bool Settled;
            public SaveState Save;
        }

        static PinballCfg CfgOf(JObject sc)
        {
            var v = (JObject)Tables.Value("cfg_pinball").DeepClone();
            var over = sc["cfg"] as JObject;
            if (over != null) foreach (KeyValuePair<string, JToken> kv in over) v[kv.Key] = kv.Value.DeepClone();   // Object.assign (얕게)
            JToken reward = Tables.TryGet("cfg_reward");
            return PinballJson.Cfg(v, reward != null ? reward["value"] as JObject : null);
        }

        /// <summary>make_u4e.js의 runScenario()와 같은 화면 시각과 누르기로 한 판을 돌린다.</summary>
        static Run RunScenario(JObject sc, int fullEvery, int blockN)
        {
            RulesDb db = RulesJson.DbFromTables(Tables);
            PinballCfg cfg = CfgOf(sc);
            var run = new Run();
            int frameNo = -1;
            Action<string[]> L = e => run.Log.Add(frameNo.ToString(CultureInfo.InvariantCulture) + "|" + string.Join("|", e));

            SaveState save = GameRules.NewSave(db, new Lcg(1u));
            save.Cur.Ball = (double)sc["balls"];
            save.BallMult = (double)sc["ballMult"];
            save.Set.ShotMult = (double)sc["mult"];
            save.Set.Speed = (double)sc["speed"];
            save.FeverLeft = (double)sc["feverSaved"];
            if ((double)sc["gold"] != 0) save.Cur.Gold = (double)sc["gold"];
            run.Save = save;

            double seed = (double)sc["seed"];
            Lcg rand = Lcg.FromJsNumber(seed);
            Lcg fxRand = Lcg.FromJsNumber((double)(((int)seed) ^ 0x5bd1e995));
            var jps = ((JArray)sc["jp"]).ToObject<List<double>>();
            int jpAt = 0;
            var view = new PinballView(db, save, cfg, rand, fxRand, k => jps[jpAt++]);
            view.CanvasW = (double)G["canvas"]["width"];
            view.CanvasH = (double)G["canvas"]["height"];
            view.BgCount = (int)G["bg"]["n"];
            view.BgW = (double)G["bg"]["w"];
            view.BgH = (double)G["bg"]["h"];
            view.Dom = L;
            view.Toast = s => L(new[] { "toast", s });
            bool done = false;
            view.Settled = keep => { L(new[] { "settle", JsNum.ToString(save.FeverLeft) }); done = true; };

            double nowMs = (double)sc["t0"];
            double frames = (double)sc["frames"];
            Lcg frameRand = frames != 0 ? Lcg.FromJsNumber(frames) : null;
            int maxFrames = (int)sc["maxFrames"];
            var acts = new Dictionary<int, List<JArray>>();
            int lastAct = int.MinValue;
            foreach (JToken a in (JArray)sc["acts"])
            {
                int f = (int)a[0];
                if (!acts.ContainsKey(f)) acts[f] = new List<JArray>();
                acts[f].Add((JArray)a);
                lastAct = Math.Max(lastAct, f);
            }
            var block = new List<string>();
            PinballBoard bd = view.Board;
            Func<bool> idle = () => bd.Sim.Balls.Count == 0 && bd.Queue.Count == 0 && !bd.Led.Spinning && bd.Led.Pending == 0 && bd.FeverLeft == 0;
            for (frameNo = 0; !done && frameNo < maxFrames && !(frameNo > lastAct + 30 && idle()); frameNo++)
            {
                double dms = frameRand != null ? 4 + frameRand.Next() * 60 : 1000.0 / 60;
                nowMs += dms;
                List<JArray> list;
                if (acts.TryGetValue(frameNo, out list))
                {
                    foreach (JArray a in list)
                    {
                        string what = (string)a[1];
                        L(new[] { "act", what, a.Count > 2 ? Cell(a[2]) : "" });
                        if (what == "enter") view.Enter();
                        else if (what == "down") view.HoldStart((int)a[2], nowMs);
                        else if (what == "up") view.HoldEnd((int)a[2]);
                        else if (what == "mult") save.Set.ShotMult = (double)a[2];
                        else if (what == "speed") save.Set.Speed = (double)a[2];
                        else if (what == "pop") view.Paused = (int)a[2] != 0;
                        else throw new InvalidOperationException("모르는 행동 " + what);
                    }
                }
                view.Frame(nowMs);
                if (done) break;
                string text = view.Canvas.Log();
                block.Add(Sha16(text));
                if (frameNo % fullEvery == 0) run.Full.Add(new KeyValuePair<int, string>(frameNo, text));
                if (block.Count == blockN)
                {
                    run.Draws.Add(Sha16(string.Join(",", block)));
                    block.Clear();
                }
            }
            if (block.Count > 0) run.Draws.Add(Sha16(string.Join(",", block)));
            run.FramesRun = frameNo;
            run.Settled = done;
            return run;
        }

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void ViewSameAsHtml()
        {
            int fullEvery = (int)G["fullEvery"], blockN = (int)G["block"];
            var fails = new List<string>();
            int idx = 0, runs = 0;
            const int every = 4;                                   // 에디터에서는 네 판마다 하나 (TestBudget)
            foreach (JObject sc in (JArray)G["runs"])
            {
                if (!TestBudget.Take(idx++, every)) continue;
                runs++;
                string name = (string)sc["name"];
                var o = (JObject)sc["out"];
                Run run = RunScenario(sc, fullEvery, blockN);
                // 일: 정산한 화면은 정산까지 (HTML 기준은 정산 뒤에 핀볼의 버튼·재화 줄을 한 번 더 썼다. 실제 게임은 정산 화면으로 바뀐다)
                var want = new List<string>();
                foreach (JToken e in (JArray)o["log"])
                {
                    var parts = new List<string>();
                    foreach (JToken x in (JArray)e) parts.Add(Cell(x));
                    want.Add(string.Join("|", parts));
                    if (parts[1] == "settle") break;
                }
                int n = Math.Max(want.Count, run.Log.Count);
                for (int i = 0; i < n; i++)
                {
                    string w = i < want.Count ? want[i] : "(없음)", g = i < run.Log.Count ? run.Log[i] : "(없음)";
                    if (w != g)
                    {
                        fails.Add(name + ": 일 " + i + "번째가 다르다. 기준 " + w + " / 유니티 " + g);
                        break;
                    }
                }
                Assert.AreEqual((int)o["framesRun"], run.FramesRun, name + ": 화면 수");
                Assert.AreEqual((bool)o["settled"], run.Settled, name + ": 정산");
                // 그리기: 300장마다 전체 글, 30장 묶음의 해시
                var full = (JArray)o["full"];
                for (int i = 0; i < full.Count && i < run.Full.Count; i++)
                {
                    string w = (string)full[i][1], g = run.Full[i].Value;
                    if (w == g) continue;
                    string[] wl = w.Split('\n'), gl = g.Split('\n');
                    int k = 0;
                    while (k < wl.Length && k < gl.Length && wl[k] == gl[k]) k++;
                    fails.Add(name + ": 화면 " + (int)full[i][0] + "의 그리기 " + k + "번째 줄이 다르다. 기준 " + (k < wl.Length ? wl[k] : "(끝)") + " / 유니티 " + (k < gl.Length ? gl[k] : "(끝)"));
                    break;
                }
                Assert.AreEqual(full.Count, run.Full.Count, name + ": 전체 글의 수");
                var draws = (JArray)o["draws"];
                for (int i = 0; i < Math.Max(draws.Count, run.Draws.Count); i++)
                {
                    string w = i < draws.Count ? (string)draws[i] : "(없음)", g = i < run.Draws.Count ? run.Draws[i] : "(없음)";
                    if (w == g) continue;
                    fails.Add(name + ": 그리기 묶음 " + i + "(화면 " + (i * blockN) + " ~)이 다르다");
                    break;
                }
                var end = (JObject)o["end"];
                Assert.AreEqual((double)end["ball"], run.Save.Cur.Ball, name + ": 끝 구슬");
                Assert.AreEqual((double)end["gold"], run.Save.Cur.Gold, name + ": 끝 골드");
                Assert.AreEqual((double)end["exp"], run.Save.Cur.Exp, name + ": 끝 경험치");
                Assert.AreEqual((double)end["box"], run.Save.Cur.Box, name + ": 끝 상자");
                Assert.AreEqual((double)end["ticket"], run.Save.Cur.Ticket, name + ": 끝 뽑기권");
            }
            Console.WriteLine("판 " + runs + TestBudget.Note(every));
            if (fails.Count > 0) Assert.Fail(string.Join("\n", fails));
        }

        [Test]
        public void ColorsAndSizeSameAsHtml()
        {
            var c = (JObject)G["col"];
            Assert.AreEqual((string)c["ink"], PinballView.Ink);
            Assert.AreEqual((string)c["stone"], PinballView.Stone);
            Assert.AreEqual((string)c["shade"], PinballView.Shade);
            Assert.AreEqual((string)c["torch"], PinballView.Torch);
            Assert.AreEqual((string)c["ember"], PinballView.Ember);
            Assert.AreEqual((string)c["aqua"], PinballView.Aqua);
            Assert.AreEqual((string)c["rose"], PinballView.Rose);
            Assert.AreEqual((string)c["cream"], PinballView.Cream);
            Assert.AreEqual((string)c["dim"], PinballView.Dim);
            PinballCfg cfg = PinballJson.CfgFromTables(Tables);
            Assert.AreEqual(45, cfg.BgFrames, "사제 배경 컷 수 (cfg_pinball.bg_frames)");
            Assert.AreEqual(0.3, cfg.BgDim, "bg_dim");
            Assert.AreEqual(19, cfg.Launch.Tube, "관의 굵기");
        }
    }
}
