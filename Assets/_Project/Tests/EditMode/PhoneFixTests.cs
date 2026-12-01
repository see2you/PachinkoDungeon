using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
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
    /// 2026-12-01 현이 안드로이드 폰(갤럭시, 1080 × 2220급)에서 본 고칠 것 넷 (총괄이 사진을 읽어 넘긴 것).
    /// 1 전투 그림이 빌드에서 안 나옴 → 전투 그림의 Addressables 그룹을 앱 안(Local)으로 (원격 카탈로그는 켠 채).
    /// 2 연속 진행 스위치의 손잡이가 트랙 밖으로 → HTML .cont .sw (index.html)와 같은 크기·자리 (pd.uss .pd-sw).
    /// 3 스크롤을 모바일 게임처럼 → 모든 ScrollView를 Ui.Scroll로 (ScrollFeel, pd.uss .pd-scroll).
    /// 4 클리어 룰렛이 세로로 긴 타원, 글이 흐린 사본처럼 겹침 → 원은 같은 배율로(CanvasMap), 바퀴는 같은 배율 구역, 글의 바깥선은 비껴 놓은 사본(TextStroke).
    /// 화면(UI Toolkit)은 유니티 밖에서 돌릴 수 없어 여기서는 그 값과 계산을 본다. 폰의 모습은 현·총괄이 본다.
    /// </summary>
    public class PhoneFixTests
    {
        static string Root
        {
            get { return TestPaths.ProjectRoot; }
        }

        static string Read(params string[] parts)
        {
            var all = new List<string> { Root };
            all.AddRange(parts);
            return File.ReadAllText(Path.Combine(all.ToArray())).Replace("\r\n", "\n");
        }

        /// <summary>USS의 규칙 하나의 몸 (선택자 그대로).</summary>
        static string Rule(string uss, string selector)
        {
            Match m = Regex.Match(uss, "(?m)^" + Regex.Escape(selector) + "\\s*\\{([^}]*)\\}");
            Assert.IsTrue(m.Success, "USS에 '" + selector + "'이 없다");
            return m.Groups[1].Value;
        }

        static double Px(string body, string prop)
        {
            Match m = Regex.Match(body, "(?:^|[;\\s])" + Regex.Escape(prop) + ":\\s*(-?[0-9.]+)(px)?\\s*;");
            Assert.IsTrue(m.Success, prop + "이 없다: " + body);
            return JsNum.Parse(m.Groups[1].Value);
        }

        static string Val(string body, string prop)
        {
            Match m = Regex.Match(body, "(?:^|[;\\s])" + Regex.Escape(prop) + ":\\s*([^;]+);");
            Assert.IsTrue(m.Success, prop + "이 없다: " + body);
            return m.Groups[1].Value.Trim();
        }

        // ───── 1 전투 그림 ─────

        /// <summary>전투 그림의 그룹(Combat Sprites Remote)이 앱 안의 프로필 값(Local.BuildPath, Local.LoadPath)을 쓰고, 원격 카탈로그는 켜져 있다.</summary>
        [Test]
        public void CombatSpritesInApp()
        {
            string settings = Read("Assets", "AddressableAssetsData", "AddressableAssetSettings.asset");
            var names = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(settings, "    - m_Id: ([0-9a-f]{32})\n      m_Name: (\\S+)\n")) names[m.Groups[1].Value] = m.Groups[2].Value;
            Assert.AreEqual("Local.BuildPath", names["0d93a0c22836046799fcec175b8befb0"]);
            Assert.AreEqual("Local.LoadPath", names["7569333e7b0f84a2aa25ef44cb7298bb"]);
            StringAssert.Contains("\n  m_BuildRemoteCatalog: 1\n", settings);   // 끄지 않는다 (08 1장)

            string schema = Read("Assets", "AddressableAssetsData", "AssetGroups", "Schemas", "Combat Sprites Remote_BundledAssetGroupSchema.asset");
            Match build = Regex.Match(schema, "\n  m_BuildPath:\n    m_Id: ([0-9a-f]{32})\n");
            Match load = Regex.Match(schema, "\n  m_LoadPath:\n    m_Id: ([0-9a-f]{32})\n");
            Assert.IsTrue(build.Success && load.Success);
            Assert.AreEqual("Local.BuildPath", names[build.Groups[1].Value], "빌드할 곳");
            Assert.AreEqual("Local.LoadPath", names[load.Groups[1].Value], "불러올 곳");

            // 메뉴(Import Combat Sprites, PD/Build Scenes의 EnsureInApp)도 같은 곳으로 둔다
            string importer = Read("Assets", "_Project", "Editor", "CombatSpriteImporter.cs");
            StringAssert.Contains("BuildPathVar = \"Local.BuildPath\", LoadPathVar = \"Local.LoadPath\"", importer);
            Assert.IsFalse(importer.Contains("SetVariableByName(settings, \"Remote."), "Import가 원격으로 되돌리면 안 된다");
            StringAssert.Contains("CombatSpriteImporter.EnsureInApp()", Read("Assets", "_Project", "Editor", "PdSceneBuilder.cs"));
            StringAssert.Contains("ui.AddComponent<DungeonScreen>().SetArt(art)", Read("Assets", "_Project", "Editor", "PdSceneBuilder.cs"));
        }

        /// <summary>U6-a의 빌드 전 점검으로 보면: 원격 그룹이 없다 (전투 그림이 앱 안).</summary>
        [Test]
        public void BuildCheckSeesNoRemoteGroup()
        {
            var f = new AndroidBuildFacts
            {
                ProductName = "MoyeoraYongsa", PackageName = AndroidBuildSpec.PackageName, BundleVersion = "1.0", VersionCode = 1, MinSdk = 25,
                ScriptingBackend = "IL2CPP", Arm64 = true, Orientation = "Portrait", ColorSpace = "Linear", InputSystemOnly = true,
                TextureFormats = new[] { "ASTC" }, InsecureHttp = "NotAllowed", Scenes = AndroidBuildSpec.Scenes(), AddressablesFound = true,
                RemoteCatalog = true, RemoteCatalogLoadPath = "<undefined>",
            };
            f.Groups.Add(new AddressablesGroupFact { Name = "Combat Sprites Remote", Entries = 114, LoadPath = AndroidBuildCheck.LocalLoadPrefix + "/Android" });
            List<CheckFinding> apk = AndroidBuildCheck.Check(f, AndroidPackageKind.Apk);
            Assert.IsTrue(apk.Exists(c => c.Item == "원격 그룹" && c.Level == CheckLevel.Ok));
            Assert.IsFalse(apk.Exists(c => c.Item.StartsWith("원격 그룹 '", StringComparison.Ordinal)));
        }

        // ───── 2 연속 진행 스위치 ─────

        /// <summary>
        /// HTML (Build/index.html 530 ~ 533, 915): .cont .sw { width 38px; height 20px; border 1.5px; flex: none }, 던전은 width 32px,
        /// .sw i { top 1px; left 1px; 15 × 15; border-radius 50% }, 켜지면 { left: auto; right: 1px } (box-sizing: border-box).
        /// </summary>
        [Test]
        public void SwitchSameAsHtml()
        {
            const double W = 38, WDun = 32, H = 20, Border = 1.5, Knob = 15, Inset = 1;
            string pd = Read("Assets", "_Project", "Art", "UI", "Styles", "pd.uss");
            string sw = Rule(pd, ".pd-frame .pd-sw");
            Assert.AreEqual(W, Px(sw, "width"));
            Assert.AreEqual(H, Px(sw, "height"));
            Assert.AreEqual(Border, Px(sw, "border-width"));
            Assert.AreEqual(0, Px(sw, "flex-shrink"), "트랙이 줄지 않는다 (HTML flex: none)");
            Assert.AreEqual("relative", Val(sw, "position"));
            Assert.AreEqual(WDun, Px(Rule(pd, ".pd-frame .pd-sw.narrow"), "width"));
            string knob = Rule(pd, ".pd-frame .pd-sw-knob");
            Assert.AreEqual("absolute", Val(knob, "position"));
            Assert.AreEqual(Knob, Px(knob, "width"));
            Assert.AreEqual(Knob, Px(knob, "height"));
            Assert.AreEqual(Inset, Px(knob, "left"));
            Assert.AreEqual(Inset, Px(knob, "top"));
            Assert.AreEqual(Knob / 2, Px(knob, "border-radius"));
            // 세로 가운데: 테 안쪽 높이 (20 − 3)에서 손잡이 15를 뺀 나머지의 반 = 1
            Assert.AreEqual((H - 2 * Border - Knob) / 2, Inset);
            // 켜짐: 오른쪽 1px = 왼쪽 (트랙 − 테 둘 − 1 − 15)
            Assert.AreEqual(W - 2 * Border - Inset - Knob, Px(Rule(pd, ".pd-frame .on .pd-sw-knob"), "left"));
            Assert.AreEqual(WDun - 2 * Border - Inset - Knob, Px(Rule(pd, ".pd-frame .on .pd-sw.narrow .pd-sw-knob"), "left"));
            // 손잡이가 트랙 안: 꺼짐·켜짐 모두 0 ≤ left, left + 15 ≤ 안쪽 폭
            foreach (double w in new[] { W, WDun })
                foreach (double left in new[] { Inset, w - 2 * Border - Inset - Knob })
                {
                    Assert.That(left, Is.GreaterThanOrEqualTo(0));
                    Assert.That(left + Knob, Is.LessThanOrEqualTo(w - 2 * Border));
                }
            string mark = Rule(pd, ".pd-frame .pd-sw-mark");
            Assert.AreEqual(10, Px(mark, "font-size"));
            Assert.AreEqual("#0a0f26", Val(mark, "color"));
            Assert.AreEqual("middle-center", Val(mark, "-unity-text-align"));

            // 예전의 따로 둔 규칙(트랙이 줄고 글자만 가운데에 있던 던전, 왼쪽 20px의 로비)은 없다
            string lobby = Read("Assets", "_Project", "Art", "UI", "Styles", "lobby.uss"), dun = Read("Assets", "_Project", "Art", "UI", "Styles", "dungeon.uss");
            foreach (string id in new[] { "#auto-sw", "#auto-mark", "#dun-auto-sw", "#dun-auto-mark" })
            {
                Assert.IsFalse(Regex.IsMatch(lobby, Regex.Escape(id) + "\\b[^-]"), "lobby.uss " + id);
                Assert.IsFalse(Regex.IsMatch(dun, Regex.Escape(id) + "\\b[^-]"), "dungeon.uss " + id);
            }
            string ls = Read("Assets", "_Project", "Scripts", "Game", "Unity", "LobbyScreen.cs"), ds = Read("Assets", "_Project", "Scripts", "Game", "Unity", "DungeonScreen.cs");
            StringAssert.Contains("Ui.Switch(_autoBtn, \"auto-sw\", \"auto-mark\", false)", ls);
            StringAssert.Contains("Ui.Switch(_autoBtn, \"dun-auto-sw\", \"dun-auto-mark\", true)", ds);
            // 던전 버튼의 안 여백: HTML padding-inline 7px 4px
            StringAssert.Contains("margin: 0; padding: 0 4px 0 7px;", dun);
        }

        // ───── 3 스크롤 ─────

        /// <summary>화면의 ScrollView는 모두 Ui.Scroll로 만든다 (new ScrollView는 Ui.cs에만). 모양은 .pd-scroll.</summary>
        [Test]
        public void EveryScrollIsMobile()
        {
            string dir = Path.Combine(Root, "Assets", "_Project", "Scripts", "Game");
            int uses = 0;
            foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                bool isUi = Path.GetFileName(file) == "Ui.cs";
                if (!isUi) Assert.IsFalse(Regex.IsMatch(text, "new\\s+ScrollView\\s*\\("), file + "가 new ScrollView를 쓴다 (Ui.Scroll로)");
                uses += Regex.Matches(text, "Ui\\.Scroll\\(\\)").Count;
            }
            Assert.That(uses, Is.GreaterThanOrEqualTo(7), "캐릭터·뽑기·인벤토리·장비(판 사이 화면), 팝업 둘, 도전 둘, 지속 콘텐츠 팝업, 켜기의 오류");

            Assert.AreEqual("pd-scroll", ScrollFeel.UssClass);
            Assert.AreEqual("pd-scrolling", ScrollFeel.ShowingClass);
            Assert.That(ScrollFeel.ShowMs, Is.InRange(300, 1500));
            Assert.That(ScrollFeel.Elasticity, Is.GreaterThan(0f));
            Assert.That(ScrollFeel.DecelerationRate, Is.InRange(0.05f, 0.5f));

            string pd = Read("Assets", "_Project", "Art", "UI", "Styles", "pd.uss");
            Assert.AreEqual("none", Val(Rule(pd, ".pd-frame .pd-scroll .unity-scroller--horizontal"), "display"));
            StringAssert.Contains(".pd-frame .pd-scroll .unity-scroller__low-button,\n.pd-frame .pd-scroll .unity-scroller__high-button {\n    display: none;", pd);
            string bar = Rule(pd, ".pd-frame .pd-scroll .unity-scroller--vertical");
            Assert.AreEqual(ScrollFeel.BarWidth, Px(bar, "width"));
            Assert.AreEqual("absolute", Val(bar, "position"), "막대가 내용의 자리를 차지하지 않는다");
            Assert.AreEqual(0, Px(bar, "opacity"), "넘기지 않을 때는 숨는다");
            Assert.AreEqual(1, Px(Rule(pd, ".pd-frame .pd-scroll.pd-scrolling .unity-scroller--vertical"), "opacity"));
            string drag = Rule(pd, ".pd-frame .pd-scroll .unity-scroller--vertical .unity-base-slider__dragger");
            Assert.AreEqual(ScrollFeel.BarWidth, Px(drag, "width"));
            Assert.AreEqual(ScrollFeel.BarWidth / 2, Px(drag, "border-radius"), "둥근 끝");
            StringAssert.StartsWith("rgba(", Val(drag, "background-color"), "반투명");

            string ui = Read("Assets", "_Project", "Scripts", "Game", "Unity", "Ui.cs");
            StringAssert.Contains("ScrollView.TouchScrollBehavior.Elastic", ui);
            StringAssert.Contains("horizontalScrollerVisibility = ScrollerVisibility.Hidden", ui);
        }

        // ───── 4 룰렛과 글 ─────

        sealed class Geo : IDungeonGeometry
        {
            public double HeroX(int i) { return 60 + 70 * i; }
            public double HeroTopY(int i) { return 300 - i; }
            public double MobX(DungeonRun run, int idx) { return 250 + 30 * idx; }
            public double MobTopY(MobUnit m) { return 320 - m.Idx; }
        }

        struct St
        {
            public double Tx, Ty, S;
        }

        /// <summary>
        /// 기준 결과(u4d_dungeon.json)의 판을 돌려 클리어 룰렛이 그려지는 프레임마다: 같은 배율 구역이 바퀴(칸·글·테·가운데·바늘)만 감싸고,
        /// HTML #dun과 같은 352 × 628 요소에서 바퀴의 원은 둥글고(가운데에서의 거리가 늘 같다), 칸의 글은 그 칸의 가운데 각에 반지름 0.7로 놓이고,
        /// 세로의 자리는 HTML과 같다. 구역 밖의 원(방 진행의 점)도 둥글다. Log(HTML과 견주는 글)에는 구역이 없다.
        /// </summary>
        [Test]
        public void RouletteIsRound()
        {
            TableSet tables = TableSet.LoadDirectory(TestPaths.DataDir);
            RulesDb db = RulesJson.DbFromTables(tables);
            DungeonCfg dcfg = DungeonJson.CfgFromTables(tables);
            ViewCfg view = ViewJson.CfgFromTables(tables);
            JObject g = TestPaths.Golden("u4d_dungeon.json");
            int frames = 0, spinning = 0, stopped = 0, arcs = 0, labels = 0, dots = 0;
            double worst = 0;
            foreach (JObject r in (JArray)g["runs"])
            {
                uint seed = (uint)(double)r["seed"];
                SaveState save = GameRules.LoadSave(db, (string)r["start"], new Lcg(seed + 7));
                var session = new DungeonSession(db, dcfg, view, save, new Lcg(seed), new Lcg(seed + 1), new Geo(), id => 0.24);
                session.Sortie();
                double t = 1000;
                for (int i = 0; i < 40000 && session.Phase == "dungeon" && session.Run != null && !session.PopOpen; i++)
                {
                    t += 1000.0 / 60;
                    session.Frame(t);
                    if (session.Run == null || session.Run.Roulette == null) continue;
                    if (session.Run.Phase == DungeonPhase.Done && session.PopOpen) continue;   // 종료 팝업이 열린 프레임은 덮개를 그리지 않는다 (HTML drawOverlays)
                    frames++;
                    if (session.Run.Phase == DungeonPhase.Roulette) spinning++;
                    else stopped++;
                    Check(session.Canvas, dcfg.RouletteSegs.Count, ref arcs, ref labels, ref dots, ref worst);
                    if (frames > 2000) break;
                }
                if (frames > 2000 && stopped > 0) break;
            }
            Console.WriteLine("룰렛 프레임 " + frames + " (도는 중 " + spinning + ", 멈춤 " + stopped + "), 바퀴의 원 " + arcs + ", 칸의 글 " + labels + ", 구역 밖의 점 " + dots
                + ", 둥근 정도의 가장 큰 어긋남 " + worst.ToString("e2"));
            Assert.That(spinning, Is.GreaterThan(30));
            Assert.That(stopped, Is.GreaterThan(0));
            Assert.That(worst, Is.LessThan(1e-9));

            // 같은 값을 HTML처럼(가로세로 따로) 그리면 세로가 가로보다 이만큼 길다 (고칠 것 4의 "세로로 긴 타원")
            var html = new CanvasMap(352, 628);
            Assert.That(html.Sy / html.Sx, Is.EqualTo((628.0 / 648) / (352.0 / 406)).Within(1e-12));
            Assert.That(html.Sy / html.Sx, Is.GreaterThan(1.11));
        }

        static void Check(CanvasRec rec, int segs, ref int arcs, ref int labels, ref int dots, ref double worst)
        {
            List<CanvasCmd> cmds = rec.Cmds;
            int u = cmds.FindIndex(c => c.Op == "uniform"), e = cmds.FindIndex(c => c.Op == "uniformEnd");
            Assert.That(u, Is.GreaterThanOrEqualTo(0), "같은 배율 구역의 시작");
            Assert.That(e, Is.GreaterThan(u), "같은 배율 구역의 끝");
            Assert.AreEqual(u, cmds.FindLastIndex(c => c.Op == "uniform"), "구역은 하나");
            Assert.IsFalse(rec.Log().Contains("uniform"), "HTML과 견주는 글에는 없다");
            // 제목은 구역 앞, 아래 글(모은 구슬, 구슬 수)은 구역 뒤
            int title = cmds.FindIndex(c => c.Op == "fillText" && (c.S == "클리어 룰렛" || c.S == "던전 종료"));
            if (title >= 0) Assert.That(title, Is.LessThan(u));
            Assert.IsTrue(cmds.FindIndex(e, c => c.Op == "fillText") > e, "아래 글은 구역 뒤");
            double cx = cmds[u].A[0], cy = cmds[u].A[1];
            Assert.AreEqual(216, cx);
            Assert.AreEqual(352, cy);

            var map = new CanvasMap(352, 628);
            var st = new St { S = 1 };
            var stack = new Stack<St>();
            int segLabels = 0;
            for (int i = 0; i < cmds.Count; i++)
            {
                CanvasCmd c = cmds[i];
                switch (c.Op)
                {
                    case "save": stack.Push(st); break;
                    case "restore": st = stack.Pop(); break;
                    case "translate": st.Tx += c.A[0] * st.S; st.Ty += c.A[1] * st.S; break;
                    case "scale": st.S *= c.A[0]; break;
                    case "uniform": map.Begin(st.Tx + c.A[0] * st.S, st.Ty + c.A[1] * st.S); break;
                    case "uniformEnd": map.End(); break;
                    case "arc":
                    {
                        double ax = st.Tx + c.A[0] * st.S, ay = st.Ty + c.A[1] * st.S, ar = c.A[2] * st.S;
                        double mx, my;
                        map.Map(ax, ay, out mx, out my);
                        double want = map.Radius(ar);
                        for (int k = 0; k <= 64; k++)
                        {
                            double a = c.A[3] + (c.A[4] - c.A[3]) * k / 64, px, py;
                            map.ArcPoint(ax, ay, ar, a, out px, out py);
                            double d = Math.Sqrt((px - mx) * (px - mx) + (py - my) * (py - my));
                            worst = Math.Max(worst, Math.Abs(d - want) / want);
                        }
                        if (map.Uniform) arcs++;
                        else dots++;
                        break;
                    }
                    case "fillText":
                        if (map.Uniform)
                        {
                            // 칸의 글: (cx + cos(mid) · 89.6, cy + sin(mid) · 89.6 + 7) → 화면에서 가운데로부터 89.6 × 세로 배율
                            Assert.IsTrue(c.S.StartsWith("×", StringComparison.Ordinal), c.S);
                            double gx, gy, ox, oy;
                            map.Map(st.Tx + c.A[0] * st.S, st.Ty + (c.A[1] - 7) * st.S, out gx, out gy);
                            map.Map(cx, cy, out ox, out oy);
                            double d = Math.Sqrt((gx - ox) * (gx - ox) + (gy - oy) * (gy - oy));
                            worst = Math.Max(worst, Math.Abs(d - 128 * 0.7 * map.Sy) / (128 * 0.7 * map.Sy));
                            Assert.AreEqual(1.0, map.TextScaleX, "구역 안의 글은 가로를 줄이지 않는다");
                            segLabels++;
                            labels++;
                        }
                        else Assert.That(map.TextScaleX, Is.EqualTo((352.0 / 406) / (628.0 / 648)).Within(1e-12), "구역 밖의 글은 HTML처럼");
                        break;
                    case "moveTo":
                    case "lineTo":
                        if (map.Uniform)
                        {
                            // 세로의 자리는 HTML과 같다 (가로만 넓어진다)
                            double px, py;
                            map.Map(st.Tx + c.A[0] * st.S, st.Ty + c.A[1] * st.S, out px, out py);
                            Assert.That(py, Is.EqualTo((st.Ty + c.A[1] * st.S - 13) * map.Sy).Within(1e-9));
                        }
                        break;
                }
            }
            Assert.AreEqual(segs, segLabels, "칸마다 글 하나");
        }

        /// <summary>
        /// 세로로 긴 폰들 (9:18.5 등): PanelSettings(Expand)가 390 × 760 틀을 가로세로 같은 배율로 늘려 화면 안에 넣는다.
        /// 그래서 캔버스(352 × 628)의 원은 폰의 비율과 상관없이 둥글고, 룰렛의 지름은 틀의 폭 안에 들어간다.
        /// </summary>
        [Test]
        public void PhonesKeepTheFrameUniform()
        {
            var screens = new[] { new[] { 1080, 2220 }, new[] { 1080, 2340 }, new[] { 1080, 2400 }, new[] { 1440, 3088 }, new[] { 720, 1600 }, new[] { 1080, 1920 }, new[] { 1600, 2560 }, new[] { 1170, 2532 } };
            foreach (int[] wh in screens)
            {
                double w = wh[0], h = wh[1], s = PanelFit.Expand(w, h);
                double fw = PanelFit.RefW * s, fh = PanelFit.RefH * s;
                Assert.That(fw, Is.LessThanOrEqualTo(w + 1e-9), wh[0] + "×" + wh[1]);
                Assert.That(fh, Is.LessThanOrEqualTo(h + 1e-9), wh[0] + "×" + wh[1]);
                Assert.IsTrue(Math.Abs(fw - w) < 1e-9 || Math.Abs(fh - h) < 1e-9, "한쪽은 꽉 찬다");
                // 캔버스 요소 (틀 단위 352 × 628)는 기기에서도 352s × 628s: 원의 반지름은 가로세로 같은 기기 px
                var map = new CanvasMap(352, 628);
                double rx = map.Radius(132) * s, ry = map.Radius(132) * s;
                Assert.AreEqual(rx, ry);
                // 룰렛(테 바깥 132 + 선 4.5)이 캔버스 폭 안: 지름 ≤ 352
                Assert.That(2 * map.Radius(132 + 4.5), Is.LessThanOrEqualTo(352));
                // 세로 배율로 둥글게 그려도 바늘 끝(가운데 위 148)이 제목(y 191의 글 아래) 아래에 있다: 세로의 자리는 HTML과 같다
                double px, py;
                map.Begin(216, 352);
                map.Map(216, 352 - 148, out px, out py);
                map.End();
                Assert.That(py, Is.EqualTo((352 - 148 - 13) * map.Sy).Within(1e-9));
            }
        }

        /// <summary>글의 바깥선 = 같은 글 여덟을 lineWidth / 2 × 배율만큼 둘레에 비껴 놓는다 (HTML strokeText의 바깥쪽 반).</summary>
        [Test]
        public void StrokeOffsets()
        {
            Assert.AreEqual(0, TextStroke.Offsets(0, 1).Length);
            Assert.AreEqual(0, TextStroke.Offsets(4, 0).Length);
            Assert.AreEqual(0, TextStroke.Offsets(double.NaN, 1).Length);
            foreach (double lw in new[] { 4.0, 5, 7, 8 })
            {
                double scale = 628.0 / 648;
                double[][] o = TextStroke.Offsets(lw, scale);
                Assert.AreEqual(TextStroke.Directions, o.Length);
                double sx = 0, sy = 0;
                foreach (double[] d in o)
                {
                    Assert.That(Math.Sqrt(d[0] * d[0] + d[1] * d[1]), Is.EqualTo(lw / 2 * scale).Within(2e-6));
                    sx += d[0];
                    sy += d[1];
                }
                Assert.That(Math.Abs(sx), Is.LessThan(1e-5), "고르게 둘러 있다");
                Assert.That(Math.Abs(sy), Is.LessThan(1e-5));
            }
            // 두 화면 모두 USS의 글자 바깥선을 쓰지 않는다 (CanvasLabels가 0으로 둔다)
            foreach (string f in new[] { "DungeonCanvasView.cs", "Canvas2DView.cs" })
            {
                string src = Read("Assets", "_Project", "Scripts", "Game", "Unity", f);
                Assert.IsFalse(src.Contains("unityTextOutlineWidth"), f);
                StringAssert.Contains("_texts.Place(", src);
            }
        }
    }
}
