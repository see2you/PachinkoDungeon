using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Data;
using PD.Game;
using PD.Save;

namespace PD.Tests
{
    /// <summary>
    /// U4-b: 로비 뼈대. 로비에 보이는 글(<see cref="LobbyView"/>), 덱 무대의 셈(<see cref="TileBoard"/>), 버튼의 결과(<see cref="LobbyActions"/>), JS의 toFixed.
    /// 기준은 Tests/Golden/u4b_lobby.json (Tools/golden/make_u4b.js가 HTML 빌드를 브라우저로 켜서 읽은 것).
    /// </summary>
    public class U4bLobbyTests
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        static JObject _g;
        static TableBundle _app;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4b_lobby.json");
                return _g;
            }
        }

        static TableBundle App
        {
            get
            {
                if (_app == null) _app = TableBundle.FromDirectory(TestPaths.DataDir, Path.Combine(TestPaths.ProjectRoot, "Assets", "_Project", "Config", "tables_manifest.json"));
                return _app;
            }
        }

        static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "pd_u4b_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>저장 글로 켠다 (null이면 저장 없음).</summary>
        static GameSession Boot(string dir, string raw, uint seed = 1)
        {
            if (raw != null) File.WriteAllText(Path.Combine(dir, SaveStore.FileName), raw, Utf8);
            BootResult r = GameBoot.Start(new BootInput { App = App, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(seed) }, 0);
            Assert.IsTrue(r.Ok);
            return r.Session;
        }

        [Test]
        public void ToFixedSameAsHtml()
        {
            int n = 0, bad = 0;
            foreach (JArray c in (JArray)G["fixed"])
            {
                double x = TestPaths.Bits(c[0]);
                string f1 = JsNum.ToFixed(x, 1), f0 = JsNum.ToFixed(x, 0);
                n++;
                if (f1 == (string)c[1] && f0 == (string)c[2]) continue;
                bad++;
                if (bad <= 10) Console.WriteLine("toFixed(" + (string)c[0] + ") HTML " + (string)c[1] + " " + (string)c[2] + " / C# " + f1 + " " + f0);
            }
            Console.WriteLine("toFixed " + n + "개");
            Assert.That(n, Is.GreaterThan(6000));
            Assert.That(bad, Is.EqualTo(0));
            Assert.AreEqual("1.00", JsNum.ToFixed(1.005, 2));    // double 값대로 (1.00499…)
            Assert.AreEqual("-0.0", JsNum.ToFixed(-0.04, 1));
            Assert.AreEqual("0.0", JsNum.ToFixed(-0.0, 1));
        }

        [Test]
        public void TileBoardSameAsHtml()
        {
            var t = (JObject)G["tile"];
            ViewCfg view = ViewJson.CfgFromTables(App.Tables());
            var L = (JObject)t["lobby"];
            Assert.AreEqual((double)L["W"], view.LobbyTile.W);
            Assert.AreEqual((double)L["stage_h"], view.LobbyTile.StageH);
            Assert.AreEqual((double)L["key"], view.LobbyTile.Key);
            var seats = (JArray)t["seats"];
            Assert.AreEqual(seats.Count, view.Seats.Count);
            for (int i = 0; i < seats.Count; i++)
            {
                Assert.AreEqual((int)seats[i][0], view.Seats[i][0]);
                Assert.AreEqual((int)seats[i][1], view.Seats[i][1]);
            }
            int n = 0;
            foreach (JObject c in (JArray)t["cases"])
            {
                TileBoard b = TileBoard.Lobby(view.LobbyTile, (double)c["boxW"]);
                Assert.AreEqual((double)c["cssW"], b.CssW);
                Assert.AreEqual((double)c["cssH"], b.CssH);
                Assert.AreEqual(TestPaths.Bits(c["k"]), b.K);
                Assert.AreEqual(TestPaths.Bits(c["x0"]), b.X0);
                var tiles = (JArray)c["tiles"];
                for (int r = 0; r < 3; r++)
                    for (int col = 0; col < 3; col++)
                    {
                        TilePoint p = b.TileOf(r, col);
                        var w = (JArray)tiles[r * 3 + col];
                        Assert.AreEqual(TestPaths.Bits(w[0]), p.X);
                        Assert.AreEqual(TestPaths.Bits(w[1]), p.Y);
                        Assert.AreEqual(TestPaths.Bits(w[2]), p.Cx);
                        Assert.AreEqual(TestPaths.Bits(w[3]), p.Cy);
                        n++;
                    }
            }
            Console.WriteLine("타일 " + n + "개");
        }

        static string Bad(string name, object want, object got)
        {
            return name + ": HTML [" + want + "] C# [" + got + "]";
        }

        [Test]
        public void LobbySameAsHtml()
        {
            int n = 0, bad = 0;
            foreach (JObject c in (JArray)G["lobby"])
            {
                string raw = c["raw"].Type == JTokenType.Null ? null : (string)c["raw"];
                var o = (JObject)c["out"];
                string dir = TempDir();
                var why = new List<string>();
                try
                {
                    GameSession s = Boot(dir, raw);
                    LobbyView v = LobbyView.From(s);
                    Action<string, string> eq = delegate (string key, string got)
                    {
                        string want = o[key].Type == JTokenType.Null ? null : (string)o[key];
                        if (want != got) why.Add(Bad(key, want, got));
                    };
                    Action<string, bool> eqb = delegate (string key, bool got)
                    {
                        bool want = (long)o[key] == 1;
                        if (want != got) why.Add(Bad(key, want, got));
                    };
                    eq("gold", v.Gold);
                    eq("exp", v.Exp);
                    eq("box", v.Box);
                    eq("ticket", v.Ticket);
                    var tight = (JArray)o["tight"];
                    bool[] tg = { v.GoldTight, v.ExpTight, v.BoxTight, v.TicketTight };
                    for (int i = 0; i < 4; i++)
                        if (((long)tight[i] == 1) != tg[i]) why.Add(Bad("tight" + i, tight[i], tg[i]));
                    eq("lv", v.Level);
                    // 막대의 폭: HTML은 style.width = toFixed(1) + '%'를 읽은 값 (브라우저가 "25.0%"를 "25%"로 적는다). 수로 견준다
                    string bar = (string)o["bar"];
                    if (!bar.EndsWith("%", StringComparison.Ordinal) || JsNum.Parse(bar.Substring(0, bar.Length - 1)) != JsNum.Parse(v.LevelBar)) why.Add(Bad("bar", bar, v.LevelBar));
                    eq("lvTxt", v.LevelText);
                    eq("cp", v.Cp);
                    eq("rec", v.Rec);
                    eq("bandId", v.BandId);
                    eq("bandName", v.BandName);
                    eq("chars", v.CharsBadge);
                    eq("gacha", v.GachaBadge);
                    eqb("gachaDot", v.GachaDot);
                    eq("inv", v.InvBadge);
                    eq("fireLabel", v.MainLabel);
                    eq("fireSub", v.MainSub);
                    eq("fireClass", "fire" + (v.MainClass.Length > 0 ? " " + v.MainClass : "") + (v.MainLong ? " long" : ""));
                    eq("sideSmall", v.SideSmall);
                    eq("sideTxt", v.SideText);
                    eqb("sideDim", v.SideDim);
                    eq("autoTxt", v.AutoText);
                    eq("autoMark", v.AutoMark);
                    eqb("autoOn", v.AutoOn);
                    eq("sound", v.SoundText);
                    eq("speed", v.SpeedText);
                    eqb("bench", v.ShowBench);
                    var deck = new List<string>();
                    foreach (JToken d in (JArray)o["deck"]) deck.Add((string)d);
                    if (string.Join(",", deck) != string.Join(",", s.Save.Deck)) why.Add(Bad("deck", string.Join(",", deck), string.Join(",", s.Save.Deck)));
                    // 덱 무대의 자리: 덱의 i번이 TILE.seats[i]에 선다
                    for (int i = 0; i < v.Seats.Count; i++)
                    {
                        string want = i < deck.Count ? deck[i] : null;
                        if (v.Seats[i].Id != want) why.Add(Bad("seat" + i, want, v.Seats[i].Id));
                        if (want != null && v.Seats[i].GradeColor == null) why.Add("seat" + i + ": 등급 색이 없다");
                    }
                }
                finally
                {
                    Directory.Delete(dir, true);
                }
                n++;
                if (why.Count == 0) continue;
                bad++;
                Console.WriteLine((string)c["label"] + ": " + string.Join(" / ", why));
            }
            Console.WriteLine("로비 " + n + "판");
            Assert.That(n, Is.GreaterThan(15));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void LobbySeatsAndDrawOrder()
        {
            string dir = TempDir();
            try
            {
                GameSession s = Boot(dir, null);
                foreach (string id in new[] { "rian", "fin", "sena" }) PD.Core.Rules.GameRules.GrantChar(s.Db, s.Save, id);
                s.Save.Deck.Clear();
                s.Save.Deck.AddRange(new[] { "hero", "rian", "fin", "sena" });
                LobbyView v = LobbyView.From(s);
                Assert.AreEqual(4, v.DeckMax);
                // 1번 앞 줄 오른쪽, 2번 뒤 줄 오른쪽, 3번 앞 줄 왼쪽, 4번 뒤 줄 왼쪽 (cfg_view.tile.seats, 현 11/29)
                Assert.AreEqual(new[] { 2, 2 }, new[] { v.Seats[0].Row, v.Seats[0].Col });
                Assert.AreEqual(new[] { 0, 2 }, new[] { v.Seats[1].Row, v.Seats[1].Col });
                Assert.AreEqual(new[] { 2, 0 }, new[] { v.Seats[2].Row, v.Seats[2].Col });
                Assert.AreEqual(new[] { 0, 0 }, new[] { v.Seats[3].Row, v.Seats[3].Col });
                // 뒤 줄부터, 같은 줄이면 큰 번호부터: 4번, 2번, 3번, 1번
                CollectionAssert.AreEqual(new[] { 3, 1, 2, 0 }, v.DrawOrder);
                Assert.AreEqual("#9aa5b4", v.Seats[0].GradeColor);   // 일반
                Assert.AreEqual("#5cc36b", v.Seats[3].GradeColor);   // 세나: 고급
                Assert.AreEqual("#e9a26b", v.Seats[0].CharColor);    // char_add의 hero
                Assert.AreEqual("주인공", v.Seats[0].Name);
                s.Save.Deck.RemoveRange(1, 3);
                v = LobbyView.From(s);
                Assert.IsNull(v.Seats[1].Id, "빈 자리는 타일만");
                Assert.IsTrue(v.Seats[1].HasSeat);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void LobbyActionsSameAsHtml()
        {
            var t = (JObject)G["toasts"];
            Assert.AreEqual((string)t["noBall"], LobbyActions.ToastNoBall);
            Assert.AreEqual((string)t["allClear"], LobbyActions.ToastAllClear);
            Assert.AreEqual((string)t["locked"], LobbyActions.ToastLocked);
            Assert.AreEqual((string)t["autoOn"], LobbyActions.ToastAutoOn);
            Assert.AreEqual((string)t["autoOff"], LobbyActions.ToastAutoOff);
            string dir = TempDir();
            try
            {
                GameSession s = Boot(dir, null);
                string file = Path.Combine(dir, SaveStore.FileName);
                // 핀볼: 구슬이 없으면 들어가지 않는다
                LobbyAction a = LobbyActions.Pinball(s);
                Assert.IsNull(a.Scene);
                Assert.AreEqual(LobbyActions.ToastNoBall, a.Toast);
                s.Save.Cur.Ball = 3;
                Assert.AreEqual(SceneNames.Pinball, LobbyActions.Pinball(s).Scene);
                // 출격: 다음 스테이지로. 모두 깼으면 막는다
                a = LobbyActions.Sortie(s);
                Assert.AreEqual(SceneNames.Dungeon, a.Scene);
                Assert.IsNull(a.Toast);
                s.Save.Stage.ClearId = s.Db.StageRows[s.Db.StageRows.Count - 1].Id;
                a = LobbyActions.Sortie(s);
                Assert.IsNull(a.Scene);
                Assert.AreEqual(LobbyActions.ToastAllClear, a.Toast);
                Assert.IsTrue(LobbyView.From(s).AllCleared);
                // 연속 진행: 켜고 끄며 바로 저장한다
                a = LobbyActions.ToggleAuto(s, 100);
                Assert.AreEqual(LobbyActions.ToastAutoOn, a.Toast);
                Assert.AreEqual(1, s.Save.Set.AutoAdvance);
                StringAssert.Contains("\"auto_advance\":1", File.ReadAllText(file, Utf8));
                a = LobbyActions.ToggleAuto(s, 200);
                Assert.AreEqual(LobbyActions.ToastAutoOff, a.Toast);
                StringAssert.Contains("\"auto_advance\":0", File.ReadAllText(file, Utf8));
                // 소리와 배속: 1초 안에 저장 (touchSave)
                Assert.IsFalse(s.Saver.Dirty);
                LobbyActions.ToggleSound(s);
                Assert.IsFalse(s.Save.Set.Sound);
                Assert.AreEqual("무음", LobbyView.From(s).SoundText);
                Assert.IsTrue(s.Saver.Dirty);
                var seen = new List<string>();
                for (int i = 0; i < 4; i++)
                {
                    LobbyActions.CycleSpeed(s);
                    seen.Add(LobbyView.From(s).SpeedText);
                }
                CollectionAssert.AreEqual(new[] { "2배속", "3배속", "1배속", "2배속" }, seen);   // cfg_dungeon.speeds [1, 2, 3]
                Assert.AreEqual(LobbyActions.ToastSoon, LobbyActions.Soon().Toast);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
