using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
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
    /// U4-f2: 덱 편성, 캐릭터 목록, 캐릭터 상세와 강화 (<see cref="MetaSession"/>, <see cref="DeckView"/>, <see cref="CharsView"/>, <see cref="DetailView"/>).
    /// 기준은 Tests/Golden/u4f2_meta.json (Tools/golden/make_u4f2.js가 HTML 빌드를 브라우저로 켜고 버튼을 씨앗 있는 난수로 누르며 읽은 것).
    /// 누를 때마다 화면에 보이는 것(글, 켜짐·꺼짐, 카드의 표식), 한 줄 알림, 팝업, 저장 글(cc를 뺀 것), 미션의 진행과 업적의 수(cc)가 같아야 한다.
    /// </summary>
    public class U4f2MetaTests
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        static JObject _g;
        static TableBundle _app;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u4f2_meta.json");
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

        internal static GameSession Boot(string raw)
        {
            string dir = Path.Combine(Path.GetTempPath(), "pd_u4f_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, SaveStore.FileName), raw, Utf8);
            BootResult r = GameBoot.Start(new BootInput { App = App, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(1) }, 0);
            Assert.IsTrue(r.Ok);
            return r.Session;
        }

        internal static string Sha16(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Utf8.GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>저장 글에서 cc(지속 콘텐츠)를 null로 둔 것 (U5 전까지 견주지 않는다).</summary>
        internal static string SaveNoCc(GameSession s)
        {
            JsNode n = SaveJson.ToNode(s.Save);
            if (n.Props.ContainsKey("cc")) n.Set("cc", JsNode.Null);
            return JsJson.Stringify(n);
        }

        internal static string SaveNoCc(string raw)
        {
            JsNode n = JsJson.Parse(raw);
            if (n.Props.ContainsKey("cc")) n.Set("cc", JsNode.Null);
            return JsJson.Stringify(n);
        }

        /// <summary>JSON.stringify({ prog: cc.ms.prog, ach: { enh, gacha, equip } }): 강화·뽑기·장비 강화가 세는 미션의 진행과 업적의 수.</summary>
        static readonly string[][] DefaultCcKeys = { new[] { "enh", "ach_char_enh_sum" }, new[] { "gacha", "ach_gacha" }, new[] { "equip", "ach_equip_enh_sum" } };
        static string[][] _ccKeys = DefaultCcKeys;
        static bool _richPop, _popEquip;

        internal static string CcCount(GameSession s)
        {
            JsNode cc = s.Save.Cc, o = JsNode.NewObject();
            JsNode ms = cc != null && cc.IsObjectLike ? cc.Get("ms") : JsNode.Undefined;
            JsNode prog = ms.IsObjectLike ? ms.Get("prog") : JsNode.Undefined;
            JsNode ach = cc != null && cc.IsObjectLike ? cc.Get("ach_cnt") : JsNode.Undefined;
            if (!prog.IsUndefined) o.Set("prog", prog);
            if (!ach.IsUndefined)
            {
                var pick = JsNode.NewObject();   // 화면의 버튼이 세는 업적만 (나머지는 1초마다의 ccTick: U5)
                foreach (var kv in _ccKeys)
                {
                    JsNode v = ach.IsObjectLike ? ach.Get(kv[1]) : JsNode.Undefined;
                    if (!v.IsUndefined) pick.Set(kv[0], v);
                }
                o.Set("ach", pick);
            }
            return JsJson.Stringify(o);
        }

        static JToken S(string s)
        {
            return s == null ? JValue.CreateNull() : new JValue(s);
        }

        internal static JToken N(double v)
        {
            if (v == Math.Floor(v) && Math.Abs(v) < 9e15) return new JValue((long)v);
            return new JValue(v);
        }

        internal static JObject Card(GCardView c)
        {
            if (c == null) return null;
            return new JObject
            {
                ["k"] = c.Kind, ["g"] = N(c.Grade), ["c"] = S(c.Color), ["gems"] = c.Gems, ["rivet"] = c.Rivet ? 2 : 0, ["notch"] = c.Notch ? 1 : 0,
                ["orn"] = c.Orn ? 4 : 0, ["ornFill"] = S(c.OrnFill), ["crest"] = S(c.CrestFill), ["wing"] = c.Wing, ["shine"] = c.Shine ? 1 : 0,
                ["role"] = S(c.RoleName), ["roleSvg"] = c.Role == "guard" || c.Role == "attack" || c.Role == "support" ? 1 : 0,
                ["enh"] = S(c.Enh), ["max"] = c.EnhMax, ["q"] = null,
            };
        }

        static JObject Cp(CpLineView c)
        {
            return new JObject { ["cp"] = c.Cp, ["rec"] = S(c.Rec), ["band"] = S(c.BandId), ["bandName"] = S(c.BandName), ["n"] = c.Rec != null ? 3 : 1 };
        }

        static JObject Deck(MetaSession ms)
        {
            DeckView v = DeckView.From(ms);
            var slots = new JArray();
            foreach (DeckSlotView s in v.Slots)
            {
                if (s.Id == null) slots.Add(new JObject { ["empty"] = true, ["pos"] = s.Pos, ["txt"] = "비어 있음" });
                else slots.Add(new JObject { ["i"] = s.Index, ["id"] = s.Id, ["g"] = S(s.GradeColor), ["pos"] = s.Pos, ["gc"] = Card(s.Card), ["nm"] = s.Name, ["aria"] = s.Aria, ["sk"] = 1 });
            }
            var roster = new JArray();
            foreach (CharCardView c in v.Roster)
                roster.Add(new JObject
                {
                    ["id"] = c.Id, ["g"] = S(c.GradeColor), ["pressed"] = c.Pressed.HasValue ? (c.Pressed.Value ? "true" : "false") : null, ["gc"] = Card(c.Card),
                    ["nm"] = c.Name, ["enh"] = c.Enh, ["gtag"] = c.GradeName, ["trait"] = c.GradeName + " " + c.RoleName, ["stat"] = c.Stat, ["badge"] = S(c.Badge),
                });
            return new JObject { ["sub"] = v.Sub, ["cp"] = Cp(v.Cp), ["slots"] = slots, ["eqDis"] = v.EquipDisabled, ["ordDis"] = v.OrderDisabled, ["sort"] = v.Sort, ["roster"] = roster };
        }

        static JObject Chars(MetaSession ms)
        {
            CharsView v = CharsView.From(ms);
            var cells = new JArray();
            foreach (CharCellView c in v.Cells)
            {
                var tags = new JArray();
                if (c.New) tags.Add("new|새로");
                if (c.Up) tags.Add("up|▲ 강화");
                if (c.Seat > 0) tags.Add("deck|덱 " + c.Seat);
                cells.Add(new JObject { ["id"] = c.Id, ["gc"] = Card(c.Card), ["tags"] = tags, ["nm"] = c.Name, ["rl"] = c.RoleName });
            }
            var unk = new JArray();
            for (int i = 0; i < v.Unknown; i++) unk.Add("ccell unk|????");
            return new JObject { ["count"] = v.Count, ["cells"] = cells, ["unkHidden"] = v.Unknown == 0, ["unk"] = unk, ["filter"] = v.Filter, ["sort"] = v.Sort };
        }

        static JObject Detail(MetaSession ms)
        {
            DetailView v = DetailView.From(ms);
            var stats = new JArray();
            foreach (StatRowView r in v.Stats)
            {
                int nodes = 1 + (r.Next != null ? 1 : 0) + (r.Equip != null ? (r.Next != null ? 2 : 1) : 0);
                stats.Add(new JArray(r.Label, r.Now + (r.Next != null || r.Equip != null ? " " : ""), S(r.Next != null ? "→ " + r.Next : null), S(r.Equip), S(r.Equip != null ? "eqp" : null), nodes));
            }
            var skills = new JArray();
            foreach (SkillLineView k in v.Skills)
            {
                if (k.Wait) skills.Add(new JObject { ["cls"] = "hasico wait", ["b"] = k.KindName, ["txt"] = k.KindName + " 스킬 설계서가 오면 붙습니다", ["small"] = "스킬 설계서가 오면 붙습니다", ["span"] = null, ["ico"] = 1 });
                else skills.Add(new JObject { ["cls"] = "hasico", ["b"] = k.KindName, ["txt"] = k.KindName + " " + k.Name + (k.Cool != null ? " " + k.Cool : "") + k.Desc, ["small"] = S(k.Cool), ["span"] = k.Desc, ["ico"] = 1 });
            }
            var eq = new JArray();
            foreach (EquipCellView e in v.Equip)
                eq.Add(new JObject
                {
                    ["part"] = e.Part, ["empty"] = e.Uid == null, ["none"] = e.GradeColor == null, ["g"] = S(e.GradeColor), ["gems"] = e.Gems, ["enh"] = S(e.Enh),
                    ["better"] = e.Better, ["lbl"] = e.PartName, ["aria"] = e.Aria,
                });
            return new JObject
            {
                ["name"] = v.Name, ["prevHidden"] = v.PrevHidden, ["nextHidden"] = v.NextHidden,
                ["tags"] = new JObject { ["txt"] = v.GradeName + "  " + v.Trait + v.Enh, ["gname"] = v.GradeName, ["gcol"] = S(v.GradeColor), ["gems"] = v.Gems, ["dcol"] = S(v.GradeColor), ["enh"] = v.Enh, ["max"] = v.EnhMax },
                ["g"] = v.GradeColor ?? "", ["stats"] = stats, ["skills"] = skills, ["eq"] = eq,
                ["dupe"] = v.Dupe, ["cost"] = "", ["msg"] = v.Msg + (v.GoGacha ? "뽑기" : ""), ["goGacha"] = v.GoGacha,
                ["oneHidden"] = v.OneHidden, ["allHidden"] = v.AllHidden, ["maxHidden"] = v.MaxHidden, ["oneDis"] = v.OneDisabled, ["allDis"] = v.AllDisabled,
                ["one"] = "강화 " + v.OneCost + " · 중복 1", ["oneIco"] = 1,
                ["all"] = "일괄 강화" + (v.AllTo != null ? v.AllTo + " ·  " + v.AllGold : "되는 단계 없음"), ["allIco"] = v.AllTo != null ? 1 : 0,
            };
        }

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
            var o = new JObject { ["title"] = p.Title, ["lines"] = lines, ["ico"] = ico, ["btns"] = btns };
            if (_richPop)
            {
                // head.name: HTML은 머리의 첫 b를 읽는다 (아이콘의 "+n"이 있으면 그것)
                o["head"] = p.Head != null ? new JObject { ["g"] = S(p.Head.Icon.GradeColor), ["name"] = p.Head.Icon.Enh ?? p.Head.Name, ["small"] = p.Head.Small } : null;
                var chips = new JArray();
                foreach (MetaChip c in p.Chips) chips.Add(c.Key + "|" + c.Label + "|" + (c.On ? "true" : "false"));
                o["chips"] = chips;
                o["step"] = S(p.Stepper);
            }
            if (_popEquip)
            {
                var opts = new JArray();
                foreach (EquipOptView x in p.Options)
                    opts.Add(new JObject
                    {
                        ["key"] = x.Key, ["cls"] = "eqopt" + (x.Cur ? " cur" : "") + (x.Worn != null ? " worn" : "") + (x.Sel ? " sel" : ""), ["pressed"] = x.Sel ? "true" : "false",
                        ["wc"] = S(x.WornColor), ["name"] = x.Name, ["line"] = x.Line, ["owner"] = S(x.Owner), ["df"] = x.Diff,
                        ["dcls"] = x.DiffKind == "cur" ? "dcur" : x.DiffKind == "up" ? "dup" : x.DiffKind == "down" ? "ddown" : "dsame",
                    });
                o["opts"] = opts;
                var eb = new JArray();
                foreach (EnhBtnView b in p.EnhBtns) eb.Add(b.Label + (b.Small ?? "") + "|" + (b.Disabled ? "true" : "false") + "|" + (b.Times == "all" ? "eqAll" : b.Times == "one" ? "eqOne" : ""));
                o["enhBtns"] = eb;
            }
            return o;
        }

        static JObject Inv(MetaSession ms)
        {
            InvView v = InvView.From(ms);
            var o = new JObject { ["tab"] = v.Tab, ["tabBoxN"] = v.TabBoxN, ["equipHidden"] = v.Tab != "equip", ["boxHidden"] = v.Tab != "box" };
            if (v.Tab == "equip")
            {
                o["sort"] = v.Sort;
                var f = new JArray();
                foreach (string pt in new[] { "helm", "armor", "boots", "weapon" }) f.Add(pt + "|" + (v.FilterParts.Contains(pt) ? "true" : "false"));
                for (int g = 1; g <= 6; g++) f.Add(g + "|" + (v.FilterGrades.Contains(g) ? "true" : "false"));
                o["filter"] = f;
                o["count"] = v.Count;
                var grid = new JArray();
                foreach (InvSlotView x in v.Slots)
                    grid.Add(new JObject { ["key"] = x.Key, ["cls"] = "eqslot gcard" + (x.Lock ? " has-lock" : ""), ["g"] = S(x.GradeColor), ["name"] = x.Name, ["cnt"] = S(x.Count), ["by"] = x.By != null, ["lock"] = x.Lock, ["fresh"] = x.Fresh, ["aria"] = x.Aria });
                if (v.Empty != null) grid.Add(new JObject { ["note"] = v.Empty });
                o["grid"] = grid;
            }
            else
            {
                var boxes = new JArray();
                foreach (BoxRowView b in v.Boxes)
                {
                    var btns = new JArray();
                    for (int i = 0; i < 3; i++) btns.Add(b.Box + "|" + b.Ns[i] + "|" + b.Labels[i] + "|" + (b.N == 0 ? "true" : "false"));
                    boxes.Add(new JObject { ["cls"] = "boxrow" + (b.N != 0 ? "" : " empty"), ["name"] = b.Name, ["n"] = b.Count, ["btns"] = btns });
                }
                o["boxes"] = boxes;
                o["openAllDis"] = v.OpenAllDisabled;
                o["note"] = v.BoxNote;
                o["autoSell"] = v.AutoSell;
            }
            return o;
        }

        internal static JArray Main(MetaSession ms)
        {
            if (ms.Phase == "lobby")
            {
                LobbyView lv = LobbyView.From(ms.Game);
                return new JArray(lv.MainLabel, lv.MainSub, "fire" + (lv.MainClass != "" ? " " + lv.MainClass : "") + (lv.MainLong ? " long" : ""));
            }
            string[] t = ms.MainText();
            return new JArray(t[0], t[1], "fire" + (t[0].Length > 3 ? " long" : ""));
        }

        static JObject Draw(DrawControlsView d, bool barHidden)
        {
            return new JObject { ["oneDis"] = d.OneDisabled, ["manyDis"] = d.ManyDisabled, ["manyTxt"] = d.ManyText, ["manyCost"] = d.ManyCost, ["barHidden"] = barHidden };
        }

        static JObject Gacha(MetaSession ms)
        {
            GachaView v = GachaView.From(ms);
            var pool = new JArray();
            foreach (PoolRowView r in v.Pool)
            {
                var chars = new JArray();
                foreach (PoolCharView c in r.Chars) chars.Add(new JObject { ["title"] = c.Name, ["notyet"] = c.NotYet, ["gc"] = Card(c.Card) });
                pool.Add(new JObject { ["g"] = S(r.GradeColor), ["gtag"] = r.GradeName, ["chars"] = chars });
            }
            return new JObject { ["ticket"] = v.Ticket, ["xticket"] = v.Xticket, ["msg"] = v.Msg, ["draw"] = Draw(v.Draw, false), ["pool"] = pool };
        }

        static JObject Gres(MetaSession ms)
        {
            GresView v = GresView.From(ms);
            var cards = new JArray();
            int i = 0;
            foreach (GresCardView c in v.Cards)
                cards.Add(new JObject { ["cls"] = "gres " + c.Kind, ["g"] = S(c.GradeColor), ["i"] = (i++).ToString(CultureInfo.InvariantCulture), ["gc"] = Card(c.Card), ["gname"] = c.Name, ["gkind"] = c.Tag });
            return new JObject { ["title"] = v.Title, ["g"] = v.TopColor ?? "", ["cards"] = cards, ["draw"] = Draw(v.Draw, false), ["deckHidden"] = false, ["againHidden"] = true, ["enhHidden"] = true };
        }

        static JObject Read(MetaSession ms, MetaResult r)
        {
            var o = new JObject { ["phase"] = ms.Phase, ["main"] = Main(ms), ["toast"] = S(r.Toast), ["pop"] = Pop(ms.Pop) };
            if (ms.Phase == "deck") o["deck"] = Deck(ms);
            else if (ms.Phase == "chars") o["chars"] = Chars(ms);
            else if (ms.Phase == "detail") o["detail"] = Detail(ms);
            else if (ms.Phase == "gacha") o["gacha"] = Gacha(ms);
            else if (ms.Phase == "gres") o["gres"] = Gres(ms);
            else if (ms.Phase == "inv") o["inv"] = Inv(ms);
            o["save"] = Sha16(SaveNoCc(ms.Game));
            o["cc"] = CcCount(ms.Game);
            return o;
        }

        static MetaResult Act(MetaSession ms, JObject st)
        {
            string a = (string)st["a"];
            switch (a)
            {
                case "openDeck": ms.SetPhase("deck"); return new MetaResult();
                case "openChars": ms.SetPhase("chars"); return new MetaResult();
                case "fire": return ms.Main();
                case "roster": return ms.RosterTap((string)st["id"]);
                case "slot": return ms.SlotTap((int)st["i"]);
                case "auto": return ms.DeckAuto();
                case "order": return ms.DeckOrder();
                case "sort": ms.SetDeckSort((string)st["v"]); return new MetaResult();
                case "drag": return ms.Drag((int)st["from"], (int)st["to"]);
                case "deckEq": return ms.DeckEquip();
                case "press": return ms.OpenDetail((string)st["id"], "deck");
                case "filter": ms.SetCharFilter((string)st["f"]); return new MetaResult();
                case "csort": ms.SetCharSort((string)st["v"]); return new MetaResult();
                case "cell": return ms.OpenDetail((string)st["id"], "chars");
                case "enhOne": return ms.EnhOne();
                case "enhAll": return ms.EnhAll();
                case "next": return ms.Step(1);
                case "prev": return ms.Step(-1);
                case "eqRec": return ms.EquipRecommend();
                case "back": return ms.DetailBackPress();
                case "lobby": ms.SetPhase("lobby"); return new MetaResult();
                case "popOk": return ms.PopChoose(true);
                case "popCancel": return ms.PopChoose(false);
                case "openGacha": ms.SetPhase("gacha"); return new MetaResult();
                case "drawOne": return ms.DrawOne(new Lcg((uint)st["seed"]));
                case "drawMany": return ms.DrawMany(new Lcg((uint)st["seed"]));
                case "rates": return ms.ShowRates();
                case "gachaBack": ms.SetPhase("lobby"); return new MetaResult();
                case "navBack": return ms.Main();
                case "gresDeck": ms.SetPhase("deck"); return new MetaResult();
                case "goGacha": ms.SetPhase("gacha"); return new MetaResult();
                case "openInv": ms.SetPhase("inv"); return new MetaResult();
                case "tabBox": ms.SetInvTab("box"); return new MetaResult();
                case "tabEquip": ms.SetInvTab("equip"); return new MetaResult();
                case "invSort": ms.SetInvSort((string)st["v"]); return new MetaResult();
                case "invFilter":
                {
                    string f = (string)st["f"];
                    if (f.Length == 1 && f[0] >= '0' && f[0] <= '9') ms.ToggleInvGrade(f[0] - '0');
                    else ms.ToggleInvPart(f);
                    return new MetaResult();
                }
                case "invSlot": return ms.InvSlot((string)st["key"]);
                case "bulk": return ms.OpenBulkSell();
                case "openBox": return ms.OpenBox((string)st["bx"], (string)st["n"], new Lcg((uint)st["seed"]));
                case "boxRates": return ms.ShowBoxRates();
                case "autoSell": return ms.SetAutoSell(JsNum.Parse((string)st["v"]));
                case "popBtn":
                {
                    string label = (string)st["label"];
                    for (int i = 0; ms.Pop != null && i < ms.Pop.Buttons.Count; i++) if (ms.Pop.Buttons[i].Label == label) return ms.PopPress(i);
                    return new MetaResult();
                }
                case "popChip": return ms.PopChip((string)st["key"]);
                case "eqCell": return ms.EquipCell((string)st["part"]);
                case "popOpt": return ms.PopOption((string)st["key"]);
                case "popEnh": return ms.PopEnh((string)st["t"]);
                case "popStep": return ms.PopStep((string)st["k"]);
                case "none": return new MetaResult();
            }
            throw new Exception("모르는 누름: " + a);
        }

        static int FirstDiff(JToken want, JToken got, string path, List<string> outLines)
        {
            if (JToken.DeepEquals(want, got)) return 0;
            if (want is JObject wo && got is JObject go)
            {
                int n = 0;
                foreach (var p in wo) n += FirstDiff(p.Value, go[p.Key], path + "." + p.Key, outLines);
                foreach (var p in go) if (wo[p.Key] == null && p.Value.Type != JTokenType.Null) { outLines.Add(path + "." + p.Key + ": HTML 없음 / C# " + p.Value.ToString(Newtonsoft.Json.Formatting.None)); n++; }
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
        public void EquipShapeSameAsHtml()
        {
            MetaCfg m = new MetaSession(Boot((string)((JArray)G["runs"])[0]["start"])).Cfg;
            var shapes = (JObject)G["shapes"];
            Assert.That(shapes.Count, Is.GreaterThan(10));
            foreach (var p in shapes) Assert.AreEqual((int)p.Value, MetaCards.EquipShape(m, p.Key), p.Key);
            Assert.AreEqual(shapes.Count, m.EquipShape.Count);
        }

        [Test]
        public void DeckCharsDetailSameAsHtml()
        {
            RunGolden(G, 800);
        }

        /// <summary>기준 결과의 판마다 저장으로 켜고 같은 버튼을 눌러 누를 때마다 견준다.</summary>
        internal static void RunGolden(JObject golden, int minSteps)
        {
            _richPop = golden["ccKeys"] != null;
            _popEquip = golden["popEquip"] != null;
            _ccKeys = DefaultCcKeys;
            if (golden["ccKeys"] != null)
            {
                var keys = new List<string[]>();
                foreach (JArray k in (JArray)golden["ccKeys"]) keys.Add(new[] { (string)k[0], (string)k[1] });
                _ccKeys = keys.ToArray();
            }
            int steps = 0, bad = 0, runs = 0;
            var acts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (JObject run in (JArray)golden["runs"])
            {
                runs++;
                GameSession s = Boot((string)run["start"]);
                Assert.AreEqual(SaveNoCc((string)run["start"]), SaveNoCc(s), (string)run["label"] + ": 켠 뒤의 저장");
                var ms = new MetaSession(s);
                int k = 0;
                foreach (JObject st in (JArray)run["steps"])
                {
                    k++;
                    steps++;
                    string a = (string)st["a"];
                    acts[a] = acts.TryGetValue(a, out int c) ? c + 1 : 1;
                    MetaResult r = Act(ms, st);
                    JObject got = Read(ms, r), want = (JObject)st["out"];
                    var lines = new List<string>();
                    if (FirstDiff(want, got, "", lines) == 0) continue;
                    bad++;
                    if (bad <= 6)
                    {
                        Console.WriteLine((string)run["label"] + " #" + k + " " + st.ToString(Newtonsoft.Json.Formatting.None).Substring(0, Math.Min(60, st.ToString(Newtonsoft.Json.Formatting.None).Length)));
                        for (int i = 0; i < lines.Count && i < 8; i++) Console.WriteLine("  " + lines[i]);
                    }
                    break;   // 한 판에서 처음 어긋난 뒤로는 견주지 않는다
                }
                if (bad == 0) Assert.AreEqual((string)run["end"], SaveNoCc(s), (string)run["label"] + ": 끝 저장");
            }
            var sb = new StringBuilder();
            foreach (var p in acts) sb.Append(p.Key).Append(' ').Append(p.Value).Append(", ");
            Console.WriteLine(runs + "판, 누름 " + steps + "번: " + sb);
            Assert.That(steps, Is.GreaterThan(minSteps));
            Assert.That(bad, Is.EqualTo(0));
        }
    }
}
