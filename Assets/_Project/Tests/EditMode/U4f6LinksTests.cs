using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U4-f6: 끊긴 버튼 잇기. 정산의 [상자 열기] (<see cref="MetaSession.OpenBoxPicker"/>, <see cref="MetaSession.PickBox"/>, 팝업의 "모두 열기",
    /// <see cref="ResultView.BoxOpened"/>), 미션의 "가기"(<see cref="ContentLobby.GoOf"/>), 다른 장면에서 판 사이 화면으로(<see cref="LobbyActions.ToMeta"/>).
    /// 기준은 Tests/Golden/u4f6_links.json (Tools/golden/make_u4f6.js가 game.js의 openBoxPicker·openBox·showBoxResult를 글 그대로 잘라 node로 돌린 것.
    /// 상자를 열 때 Math.random을 씨앗 있는 난수로 바꾸고 씨앗을 적었다). 누를 때마다 팝업, 상자 열기의 줄, 알림, resOpen에 쓴 것, 저장, 미션·업적의 수가 같아야 한다.
    /// </summary>
    public class U4f6LinksTests
    {
        static JObject _g;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4f6_links.json");
                return _g;
            }
        }

        static JToken S(string s)
        {
            return s == null ? JValue.CreateNull() : new JValue(s);
        }

        static string Cell(JToken t)
        {
            if (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) return JsNum.ToString((double)t);
            if (t.Type == JTokenType.Boolean) return (bool)t ? "true" : "false";
            return (string)t;
        }

        // HTML: 몸의 줄마다 textContent, canvas.ico 수, 버튼 [글, 큰 버튼, 꺼짐]
        static JToken Pop(MetaPop p)
        {
            if (p == null) return JValue.CreateNull();
            var lines = new JArray();
            int ico = p.Icons, ti = 0;
            foreach (string l in p.Lines)
            {
                if (l.Contains(MetaPop.GoldIcon)) ico++;
                lines.Add(l == MetaPop.TableMark ? (p.TableTexts.Count > 0 ? p.TableTexts[ti++] : p.TableText) : l.Replace(MetaPop.GoldIcon, ""));
            }
            var btns = new JArray();
            foreach (MetaPopButton b in p.Buttons) btns.Add(new JArray(b.Label, b.Main, b.Disabled));
            return new JObject { ["title"] = p.Title, ["lines"] = lines, ["ico"] = ico, ["btns"] = btns };
        }

        static JToken Rows(MetaPop p)
        {
            if (p == null || p.Kind != "boxPick") return JValue.CreateNull();
            var rows = new JArray();
            foreach (BoxRowView r in p.Boxes)
            {
                var btns = new JArray();
                for (int i = 0; i < r.Ns.Length; i++) btns.Add(r.Box + "|" + r.Ns[i] + "|" + r.Labels[i] + "|" + (r.N == 0 ? "true" : "false"));
                rows.Add(new JObject { ["cls"] = "boxrow" + (r.N != 0 ? "" : " empty"), ["name"] = r.Name, ["n"] = r.Count, ["btns"] = btns });
            }
            return rows;
        }

        // JSON.stringify({ prog: cc.ms.prog, ach: { box: ach_box_open, epic: ach_equip_epic } }) (있는 것만)
        static string Cc(GameSession s)
        {
            JsNode cc = s.Save.Cc, o = JsNode.NewObject();
            JsNode ms = cc != null && cc.IsObjectLike ? cc.Get("ms") : JsNode.Undefined;
            JsNode prog = ms.IsObjectLike ? ms.Get("prog") : JsNode.Undefined;
            JsNode ach = cc != null && cc.IsObjectLike ? cc.Get("ach_cnt") : JsNode.Undefined;
            if (!prog.IsUndefined) o.Set("prog", prog);
            if (!ach.IsUndefined)
            {
                var pick = JsNode.NewObject();
                foreach (string[] kv in new[] { new[] { "box", "ach_box_open" }, new[] { "epic", "ach_equip_epic" } })
                {
                    JsNode v = ach.IsObjectLike ? ach.Get(kv[1]) : JsNode.Undefined;
                    if (!v.IsUndefined) pick.Set(kv[0], v);
                }
                o.Set("ach", pick);
            }
            return JsJson.Stringify(o);
        }

        static int FirstDiff(JToken want, JToken got, string path, List<string> outLines)
        {
            if (JToken.DeepEquals(want, got)) return 0;
            if (want is JObject wo && got is JObject go)
            {
                int n = 0;
                foreach (var p in wo) n += FirstDiff(p.Value, go[p.Key], path + "." + p.Key, outLines);
                foreach (var p in go) if (wo[p.Key] == null) { outLines.Add(path + "." + p.Key + ": HTML 없음 / C# " + p.Value.ToString(Newtonsoft.Json.Formatting.None)); n++; }
                return n;
            }
            if (want is JArray wa && got is JArray ga && wa.Count == ga.Count)
            {
                int n = 0;
                for (int i = 0; i < wa.Count; i++) n += FirstDiff(wa[i], ga[i], path + "[" + i + "]", outLines);
                return n;
            }
            outLines.Add(path + ": HTML " + (want == null ? "없음" : want.ToString(Newtonsoft.Json.Formatting.None)) + " / C# " + (got == null ? "없음" : got.ToString(Newtonsoft.Json.Formatting.None)));
            return 1;
        }

        [Test]
        public void ResultBoxOpenSameAsHtml()
        {
            int steps = 0, bad = 0, opened = 0, off = 0, all = 0;
            foreach (JObject run in (JArray)G["runs"])
            {
                string label = (string)run["label"];
                GameSession s = U4f2MetaTests.Boot((string)run["start"]);
                Assert.AreEqual(U4f2MetaTests.SaveNoCc((string)run["start"]), U4f2MetaTests.SaveNoCc(s), label + ": 켠 뒤의 저장");
                var ms = new MetaSession(s);
                var res = new ResultView();
                var dom = new JArray();
                res.Dom = e =>
                {
                    var a = new JArray();
                    foreach (string x in e) a.Add(x);
                    dom.Add(a);
                };
                int k = 0;
                foreach (JObject st in (JArray)run["steps"])
                {
                    k++;
                    steps++;
                    dom.Clear();
                    string a = (string)st["a"];
                    MetaResult r;
                    if (a == "resOpen") r = ms.OpenBoxPicker();
                    else if (a == "row")
                    {
                        if (st["seed"] == null) off++;
                        r = ms.PickBox((string)st["bx"], (string)st["n"], new Lcg(st["seed"] != null ? (uint)st["seed"] : 0u));
                    }
                    else if (a == "popBtn")
                    {
                        string bl = (string)st["label"];
                        if (st["seed"] != null) s.Rand = new Lcg((uint)st["seed"]);   // "모두 열기": 화면은 게임의 난수(GameSession.Rand)를 쓴다
                        if (bl == "모두 열기") all++;
                        r = new MetaResult();
                        for (int i = 0; ms.Pop != null && i < ms.Pop.Buttons.Count; i++)
                            if (ms.Pop.Buttons[i].Label == bl)
                            {
                                r = ms.PopPress(i);
                                break;
                            }
                    }
                    else throw new Exception("모르는 누름: " + a);
                    if (r.Opened)
                    {
                        opened++;
                        res.BoxOpened(s.Save);                                       // PinballScreen이 하는 것 (HTML openBox의 then, phase === 'result')
                    }
                    var got = new JObject
                    {
                        ["pop"] = Pop(ms.Pop), ["rows"] = Rows(ms.Pop), ["toast"] = S(r.Toast), ["dom"] = dom.DeepClone(),
                        ["save"] = U4f2MetaTests.Sha16(U4f2MetaTests.SaveNoCc(s)), ["cc"] = Cc(s),
                    };
                    var want = (JObject)((JObject)st["out"]).DeepClone();
                    var wd = new JArray();                                                // hidden의 0·1은 글로
                    foreach (JArray e in (JArray)want["dom"])
                    {
                        var x = new JArray();
                        foreach (JToken t in e) x.Add(Cell(t));
                        wd.Add(x);
                    }
                    want["dom"] = wd;
                    var lines = new List<string>();
                    if (FirstDiff(want, got, "", lines) == 0) continue;
                    bad++;
                    if (bad <= 6)
                    {
                        Console.WriteLine(label + " #" + k + " " + st.ToString(Newtonsoft.Json.Formatting.None).Substring(0, Math.Min(80, st.ToString(Newtonsoft.Json.Formatting.None).Length)));
                        for (int i = 0; i < lines.Count && i < 8; i++) Console.WriteLine("  " + lines[i]);
                    }
                    break;   // 한 판에서 처음 어긋난 뒤로는 견주지 않는다
                }
                if (bad == 0) Assert.AreEqual((string)run["end"], U4f2MetaTests.SaveNoCc(s), label + ": 끝 저장");
            }
            Console.WriteLine(((JArray)G["runs"]).Count + "판, 누름 " + steps + "번 (상자를 연 것 " + opened + ", 꺼진 줄 " + off + ", 모두 열기 " + all + ")");
            Assert.That(steps, Is.GreaterThan(150));
            Assert.That(opened, Is.GreaterThan(40));
            Assert.That(off, Is.GreaterThan(5));
            Assert.That(all, Is.GreaterThan(0));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void MissionGoSameAsHtml()
        {
            var want = (JObject)G["msGo"];
            var types = new List<string>(ContentLobby.GoTypes);
            Assert.AreEqual(want.Count, types.Count, "MS_GO의 수");
            foreach (var p in want) Assert.AreEqual((string)p.Value, ContentLobby.GoOf(p.Key), "MS_GO." + p.Key);
            Assert.IsNull(ContentLobby.GoOf("daily_all"), "가기가 없는 미션");
        }

        /// <summary>
        /// 던전 종료의 "덱을 키워 보자"(gacha, chars, inv)와 정산의 [뽑기](gacha): 로비 장면을 켜고(<see cref="LobbyActions.ToMeta"/>) 로비가 그 화면을 연다(<see cref="MetaSession.SetPhase"/>).
        /// HTML은 한 페이지에서 <c>setPhase(그 화면)</c>이라 인벤토리의 [← 뒤로]가 던전(run이 없는 빈 던전 화면)으로 간다. 유니티는 로비 위의 덮개라 로비로 간다 (기록의 가정).
        /// </summary>
        [Test]
        public void ToMetaOpensOverLobby()
        {
            foreach (string p in new[] { "gacha", "chars", "inv" })
            {
                GameSession s = U4f2MetaTests.Boot((string)((JArray)G["runs"])[0]["start"]);
                LobbyAction a = LobbyActions.ToMeta(s, p);
                Assert.AreEqual(SceneNames.Lobby, a.Scene, p);
                Assert.IsNull(a.Toast, p);
                Assert.AreEqual(p, s.MetaOpen, p);
                var ms = new MetaSession(s);
                string tip0 = JsNum.ToString(s.Save.Flag.Get("gacha_tip", 0));
                s.MetaOpen = null;                                  // LobbyScreen.Start가 받는다
                ms.SetPhase(p);
                Assert.AreEqual(p, ms.Phase, p);
                Assert.AreEqual("lobby", ms.InvBack, p + ": 인벤토리의 [← 뒤로]");
                Assert.AreEqual(p == "gacha" ? "1" : tip0, JsNum.ToString(s.Save.Flag.Get("gacha_tip", 0)), p + ": 뽑기 말풍선");
                ms.Main();                                          // 인벤토리의 [← 뒤로], 캐릭터의 큰 버튼 "로비" (뽑기는 아래 줄의 [← 뒤로] = toLobby)
                Assert.AreEqual("lobby", ms.Phase, p + ": 돌아가는 곳");
            }
        }
    }
}
