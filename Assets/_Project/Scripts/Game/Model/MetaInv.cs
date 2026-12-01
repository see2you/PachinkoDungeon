using System;
using System.Collections.Generic;
using System.Text;
using PD.Core;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>인벤토리 장비 칸의 하나 (HTML <c>renderInv</c>의 .eqslot).</summary>
    public sealed class InvSlotView
    {
        public string Key, Id, Part, GradeColor;
        public double Grade;
        public int Shape;
        /// <summary>"이름[ +n]".</summary>
        public string Name;
        /// <summary>"×n" (하나면 null).</summary>
        public string Count;
        /// <summary>낀 캐릭터 (얼굴). 없으면 null.</summary>
        public string By;
        public bool Lock, Fresh;
        public string Aria;
    }

    /// <summary>상자 한 줄 (HTML <c>renderInv</c>의 .boxrow).</summary>
    public sealed class BoxRowView
    {
        public string Box, Name, Count;
        public double N;
        /// <summary>버튼 셋: 1개, bulk개, 전부 (n이 0이면 모두 꺼짐).</summary>
        public string[] Labels, Ns;
    }

    /// <summary>
    /// 인벤토리 (HTML <c>renderInv</c>, scr_inventory): 장비·상자 탭. 장비 탭은 정렬, 파츠·등급 걸러 보기(여럿), "장비 n개 · k칸", 칸(이름, ×n, 낀 캐릭터, 잠금, 새).
    /// 상자 탭은 상자 넷(1개, 10개, 전부), 일괄 개봉, 안내 한 줄, 자동 판매.
    /// </summary>
    public sealed class InvView
    {
        public string Tab;
        /// <summary>상자 탭의 수 (0이면 "").</summary>
        public string TabBoxN;
        public string Sort;
        public List<string> FilterParts = new List<string>();
        public List<double> FilterGrades = new List<double>();
        public string Count;
        public List<InvSlotView> Slots = new List<InvSlotView>();
        /// <summary>칸이 없을 때의 한 줄 (있으면 null).</summary>
        public string Empty;
        public List<BoxRowView> Boxes = new List<BoxRowView>();
        public bool OpenAllDisabled;
        public string BoxNote;
        public string AutoSell;

        public static InvView From(MetaSession ms)
        {
            GameSession s = ms.Game;
            RulesDb db = s.Db;
            SaveState save = s.Save;
            InventoryState inv = save.Inv;
            double total = save.Cur.Box;
            var v = new InvView { Tab = ms.InvTab, TabBoxN = total > 0 ? GameRules.FmtNum(total) : "", Sort = inv.Sort };
            v.FilterParts.AddRange(ms.InvFilterParts);
            v.FilterGrades.AddRange(ms.InvFilterGrades);
            if (ms.InvTab == "equip")
            {
                List<InvEntry> list = GameRules.InvList(db, save, inv.Sort, ms.InvFilterParts, ms.InvFilterGrades), all = GameRules.InvList(db, save, inv.Sort);
                double sum = 0;
                foreach (InvEntry x in all) sum += x.N;
                v.Count = "장비 " + GameRules.FmtNum(sum) + "개 · " + all.Count + "칸";
                foreach (InvEntry x in list)
                {
                    GradeLook g = ms.Cfg.GradeOf(x.Grade);
                    bool by = !string.IsNullOrEmpty(x.By), lk = Truthy(x.Lock), fr = Truthy(x.Fresh);
                    v.Slots.Add(new InvSlotView
                    {
                        Key = x.Key, Id = x.Id, Part = x.Part, Grade = x.Grade, GradeColor = g != null ? g.Color : null, Shape = MetaCards.EquipShape(ms.Cfg, x.Id),
                        Name = x.Name + (Truthy(x.Enh) ? " +" + JsNum.ToString(x.Enh) : ""), Count = x.N > 1 ? "×" + GameRules.FmtNum(x.N) : null,
                        By = by ? x.By : null, Lock = lk, Fresh = fr,
                        Aria = x.Name + (Truthy(x.Enh) ? " +" + JsNum.ToString(x.Enh) : "") + " " + JsNum.ToString(x.N) + "개" + (by ? ", " + ms.NameOf(x.By) + " 착용 중" : "") + (lk ? ", 잠김" : "") + (fr ? ", 새로 들어옴" : ""),
                    });
                }
                if (list.Count == 0) v.Empty = all.Count > 0 ? "고른 조건에 맞는 장비가 없습니다." : "장비가 없습니다. 상자를 열면 여기에 들어옵니다.";
            }
            else
            {
                string bulk = JsNum.ToString(ms.Cfg.BoxOpenBulk);
                foreach (string bx in RulesDb.BoxIds)
                {
                    double n = inv.Boxes.Get(bx, 0);
                    if (double.IsNaN(n)) n = 0;
                    v.Boxes.Add(new BoxRowView { Box = bx, Name = ms.BoxName(bx), Count = GameRules.FmtNum(n) + "개", N = n, Labels = new[] { "1개", bulk + "개", "전부" }, Ns = new[] { "1", bulk, "all" } });
                }
                v.OpenAllDisabled = total <= 0;
                v.BoxNote = total > 0 ? "" : MetaSession.ToastNoBox;
                v.AutoSell = JsNum.ToString(inv.AutoSell);
            }
            return v;
        }

        static bool Truthy(double v)
        {
            return v != 0 && !double.IsNaN(v);
        }
    }

    /// <summary>인벤토리의 팝업 (상자 결과, 상자 확률, 장비 상세, 일괄 판매).</summary>
    public static class MetaInvPops
    {
        /// <summary>josa(w, a, b): 끝 글자에 받침이 있으면 a, 없으면 b를 붙인다.</summary>
        public static string Josa(string w, string a, string b)
        {
            if (string.IsNullOrEmpty(w)) return w + b;
            int c = w[w.Length - 1] - 0xac00;
            return w + (c >= 0 && c < 11172 && c % 28 != 0 ? a : b);
        }

        /// <summary>statWord(part): 체력 | 공격.</summary>
        public static string StatWord(RulesDb db, string part)
        {
            return GameRules.EqStatOf(db, part) == "hp" ? "체력" : "공격";
        }

        /// <summary>showBoxResult(r): 가장 높은 등급, 연 상자의 수(등급마다), 남은 장비(등급 높은 순), 자동 판매.</summary>
        public static MetaPop BoxResult(MetaSession ms, OpenBoxesResult r)
        {
            RulesDb db = ms.Game.Db;
            var kept = new JsDict<double>();
            var byGrade = new Dictionary<double, double>();
            double top = 0;
            foreach (OpenedItem it in r.Items)
            {
                top = Math.Max(top, it.Grade);
                if (it.Sold) continue;
                kept[it.Id] = kept.Get(it.Id, 0) + 1;
                double c;
                byGrade[it.Grade] = (byGrade.TryGetValue(it.Grade, out c) ? c : 0) + 1;
            }
            GradeLook tg = ms.Cfg.GradeOf(top);
            List<string> keys = kept.Keys();
            JsSort.Sort(keys, (a, b) =>
            {
                double d = db.EquipOf[b].Grade - db.EquipOf[a].Grade;
                if (d != 0 && !double.IsNaN(d)) return d;
                return string.CompareOrdinal(a, b) < 0 ? -1 : 1;
            });
            var p = new MetaPop { Kind = "boxResult", Title = r.Items.Count > 1 ? "상자 " + GameRules.FmtNum(r.Items.Count) + "개를 열었습니다" : "상자를 열었습니다", TopColor = tg != null ? tg.Color : null, TopName = tg != null ? tg.Name : "undefined" };
            p.Lines.Add("가장 높은 등급" + p.TopName);
            string line = "연 상자 " + GameRules.FmtNum(r.Items.Count) + "개";
            if (r.Items.Count > 1)
            {
                var parts = new List<string>();
                for (int i = db.Grades.Count - 1; i >= 0; i--)
                {
                    double c;
                    if (byGrade.TryGetValue(db.Grades[i].Grade, out c) && c != 0) parts.Add(db.Grades[i].Name + " " + GameRules.FmtNum(c));
                }
                line += " · " + string.Join(" · ", parts);
            }
            p.Lines.Add(line);
            if (keys.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (string id in keys)
                {
                    EquipRow e = db.EquipOf[id];
                    GradeLook g = ms.Cfg.GradeOf(e.Grade);
                    var row = new MetaPopRow { Label = e.Name, Value = "×" + GameRules.FmtNum(kept[id]), Color = g != null ? g.Color : null, Part = e.Part, Shape = MetaCards.EquipShape(ms.Cfg, id) };
                    p.Table.Add(row);
                    sb.Append(row.Label).Append(row.Value);
                }
                p.TableText = sb.ToString();
                p.Lines.Add(MetaPop.TableMark);
            }
            if (r.Sold != 0 && !double.IsNaN(r.Sold)) p.Lines.Add("자동 판매 " + GameRules.FmtNum(r.Sold) + "개 · 골드 +" + GameRules.FmtNum(r.Gold));
            p.Buttons.Add(new MetaPopButton { Label = "확인", Main = true });
            return p;
        }

        /// <summary>
        /// openBoxPicker(): 정산의 "상자 열기" (pop_box_open). 상자마다 이름·가진 수와 1개·bulk개·전부 (가진 것이 없으면 줄이 흐리고 버튼이 꺼짐),
        /// 버튼은 [닫기] [모두 열기] (상자가 있으면 큰 버튼). 글 줄은 HTML의 줄마다 글(textContent)이다.
        /// </summary>
        public static MetaPop BoxPicker(MetaSession ms)
        {
            SaveState save = ms.Game.Save;
            string bulk = JsNum.ToString(ms.Cfg.BoxOpenBulk);
            var p = new MetaPop { Kind = "boxPick", Title = "상자 열기" };
            foreach (string bx in RulesDb.BoxIds)
            {
                double n = save.Inv.Boxes.Get(bx, 0);
                if (double.IsNaN(n)) n = 0;                    // save.inv.boxes[bx] || 0
                var row = new BoxRowView { Box = bx, Name = ms.BoxName(bx), Count = GameRules.FmtNum(n) + "개", N = n, Labels = new[] { "1개", bulk + "개", "전부" }, Ns = new[] { "1", bulk, "all" } };
                p.Boxes.Add(row);
                p.Lines.Add(row.Name + row.Count + string.Join("", row.Labels));
            }
            p.Icons = p.Boxes.Count;                           // 줄마다 상자 아이콘 하나
            p.Buttons.Add(new MetaPopButton { Label = "닫기" });
            p.Buttons.Add(new MetaPopButton { Label = "모두 열기", Main = save.Cur.Box > 0, Act = "boxAll" });
            return p;
        }

        /// <summary>pct(v) = (Math.round(v * 100000) / 1000) + '%' (상자의 확률은 0 ~ 1).</summary>
        static string Pct(double v)
        {
            return JsNum.ToString(JsMath.Round(v * 100000) / 1000) + "%";
        }

        /// <summary>showBoxRates(): 상자마다 등급의 확률과 그 등급의 종류 수, 핀볼에서 나오는 상자의 종류.</summary>
        public static MetaPop BoxRates(MetaSession ms)
        {
            RulesDb db = ms.Game.Db;
            var p = new MetaPop { Kind = "boxRates", Title = "상자 확률 보기", Icons = RulesDb.BoxIds.Length };
            p.Lines.Add("상자를 열면 먼저 등급을 뽑고, 그 파츠와 그 등급의 장비 가운데 하나가 같은 확률로 나옵니다.");
            foreach (string bx in RulesDb.BoxIds)
            {
                p.Lines.Add(" " + ms.BoxName(bx));
                var sb = new StringBuilder();
                var rows = new List<MetaPopRow>();
                List<WeightedGrade> rates;
                if (db.BoxRate.TryGetValue(bx, out rates))
                    foreach (WeightedGrade x in rates)
                    {
                        GradeLook g = ms.Cfg.GradeOf(x.Grade);
                        Dictionary<string, List<EquipRow>> byPart;
                        List<EquipRow> list = null;
                        if (db.EquipBy.TryGetValue(bx.Substring(4), out byPart)) byPart.TryGetValue(JsNum.ToString(x.Grade), out list);
                        int n = list != null ? list.Count : 0;
                        var row = new MetaPopRow { Label = (g != null ? g.Name : "undefined") + " ", Sub = n + "종", Value = Pct(x.Rate), GradeRow = true, Color = g != null ? g.Color : null };
                        rows.Add(row);
                        sb.Append(row.Label).Append(row.Sub).Append(row.Value);
                    }
                p.Lines.Add(MetaPop.TableMark);
                p.Tables.Add(rows);
                p.TableTexts.Add(sb.ToString());
            }
            var parts = new List<string>();
            foreach (WeightedBox x in db.BoxPartRate) parts.Add(ms.BoxName(x.Box) + " " + Pct(x.Rate));
            p.Lines.Add("핀볼에서 상자가 나오면 종류가 정해집니다: " + string.Join(", ", parts) + ".");
            p.Buttons.Add(new MetaPopButton { Label = "닫기", Main = true });
            return p;
        }

        /// <summary>openItem(uid): 하나씩 둔 장비(낀 것, 강화한 것)의 상세: 잠금, 강화, 팔기.</summary>
        public static MetaPop Item(MetaSession ms, string uid)
        {
            RulesDb db = ms.Game.Db;
            EquipItem it = ms.Game.Save.Inv.Items[uid];
            GradeLook g = ms.Cfg.GradeOf(it.G);
            double price = GameRules.ItemSellGold(db, it), ratio = GameRules.EqRatio(db, it.Part, it.G, it.Enh);
            bool enh = it.Enh != 0 && !double.IsNaN(it.Enh), by = !string.IsNullOrEmpty(it.By), lk = it.Lock != 0 && !double.IsNaN(it.Lock);
            var p = new MetaPop { Kind = "item", Title = "장비", Uid = uid, Head = Head(ms, it.Part, it.G, it.Enh, it.Id) };
            p.Head.Name = MetaCards.EquipName(db, it.Id) + (enh ? " +" + JsNum.ToString(it.Enh) : "");
            p.Head.Small = (g != null ? g.Name : "undefined") + " " + MetaCards.PartName(ms.Cfg, it.Part) + " · " + StatWord(db, it.Part) + " +" + JsNum.ToString(DetailView.PctOf(ratio)) + "%";
            p.Lines.Add((p.Head.Icon.Enh ?? "") + p.Head.Name + p.Head.Small);   // 아이콘의 "+n"이 머리 글의 앞에 온다
            p.Lines.Add(by ? Josa(ms.NameOf(it.By), "이", "가") + " 끼고 있어요 · 낀 장비는 팔 수 없습니다"
                : lk ? "잠겨 있어 팔 수 없습니다"
                : "팔면 골드 " + GameRules.FmtNum(price) + (enh ? " (강화에 쓴 골드의 " + JsNum.ToString(JsMath.Round(db.SellRefund * 100)) + "%를 돌려받음)" : ""));
            p.Buttons.Add(new MetaPopButton { Label = lk ? "잠금 풀기" : "잠그기", Act = "itemLock" });
            p.Buttons.Add(new MetaPopButton { Label = "강화", Act = "itemEnh" });
            p.Buttons.Add(new MetaPopButton { Label = by || lk ? "팔 수 없음" : "팔기 (골드 " + GameRules.FmtNum(price) + ")", Main = !by && !lk, Act = "itemSell" });
            p.Buttons.Add(new MetaPopButton { Label = "닫기" });
            return p;
        }

        /// <summary>openEquip(id): 쌓인 장비(강화하지 않았고 아무도 끼지 않음)의 상세: 잠금, 강화, 팔 수 고르기, 팔기.</summary>
        public static MetaPop Stack(MetaSession ms, string id, double k)
        {
            RulesDb db = ms.Game.Db;
            EquipStack st = ms.Game.Save.Inv.Stacks[id];
            EquipRow row;
            string name = id, part = id.Split('_')[0];
            if (db.EquipOf.TryGetValue(id, out row))
            {
                name = row.Name;
                part = row.Part;
            }
            GradeLook g = ms.Cfg.GradeOf(st.G);
            double price = GameRules.SellGold(db, st.G);
            bool lk = st.Lock != 0 && !double.IsNaN(st.Lock);
            var p = new MetaPop { Kind = "stack", Title = "장비", StackId = id, K = k, Head = Head(ms, part, st.G, 0, id) };
            p.Head.Name = name;
            p.Head.Small = (g != null ? g.Name : "undefined") + " " + MetaCards.PartName(ms.Cfg, part) + " · 가진 수 " + GameRules.FmtNum(st.N);
            p.Lines.Add(p.Head.Name + p.Head.Small);
            p.Lines.Add(StatWord(db, part) + " +" + JsNum.ToString(DetailView.PctOf(GameRules.EqRatio(db, part, st.G, 0))) + "% · 강화하지 않음 · 아무도 끼지 않았어요. 캐릭터 상세의 장비 칸에서 낍니다.");
            p.Lines.Add("하나에 골드 " + GameRules.FmtNum(price) + (lk ? " · 잠겨 있어 팔 수 없습니다" : ""));
            if (st.N > 1 && !lk)
            {
                p.Stepper = JsNum.ToString(k);
                p.Lines.Add("－" + p.Stepper + "＋전부");
            }
            p.Buttons.Add(new MetaPopButton { Label = lk ? "잠금 풀기" : "잠그기", Act = "stackLock" });
            p.Buttons.Add(new MetaPopButton { Label = "강화", Act = "stackEnh" });
            p.Buttons.Add(new MetaPopButton { Label = lk ? "팔 수 없음" : "팔기 (골드 " + GameRules.FmtNum(price * k) + ")", Main = !lk, Act = "stackSell" });
            p.Buttons.Add(new MetaPopButton { Label = "닫기" });
            return p;
        }

        /// <summary>openBulkSell(): 등급과 파츠를 골라 한꺼번에 팔기 (처음에는 일반·고급, 모든 파츠. 잠근 것은 빠진다).</summary>
        public static MetaPop BulkSell(MetaSession ms, List<double> grades, List<string> parts)
        {
            RulesDb db = ms.Game.Db;
            BulkSellPlan plan = GameRules.BulkSellPlanOf(db, ms.Game.Save, grades, parts);
            var p = new MetaPop { Kind = "bulk", Title = "일괄 판매", Plan = plan };
            p.Lines.Add("고른 등급과 파츠의 장비를 한 번에 팝니다. 잠근 장비는 빠집니다. 판 것은 되돌릴 수 없습니다.");
            var sg = new StringBuilder();
            foreach (GradeRow g in db.Grades)
            {
                GradeLook gl = ms.Cfg.GradeOf(g.Grade);
                p.Chips.Add(new MetaChip { Key = "g" + JsNum.ToString(g.Grade), Label = g.Name, On = grades.Contains(g.Grade), Color = gl != null ? gl.Color : null });
                sg.Append(g.Name);
            }
            p.Lines.Add(sg.ToString());
            var sp = new StringBuilder();
            foreach (string pt in RulesDb.Parts)
            {
                p.Chips.Add(new MetaChip { Key = "p" + pt, Label = MetaCards.PartName(ms.Cfg, pt), On = parts.Contains(pt) });
                sp.Append(MetaCards.PartName(ms.Cfg, pt));
            }
            p.Lines.Add(sp.ToString());
            p.Lines.Add((plan.N != 0 ? "팔 장비 " + GameRules.FmtNum(plan.N) + "개 · 받을 골드 " + GameRules.FmtNum(plan.Gold) : "팔 장비가 없습니다") + (plan.Skipped != 0 ? " · 빠진 것 " + GameRules.FmtNum(plan.Skipped) + "개" : ""));
            if (plan.High != 0) p.Lines.Add("영웅 이상 " + GameRules.FmtNum(plan.High) + "개가 들어 있습니다.");
            p.Buttons.Add(new MetaPopButton { Label = "닫기" });
            p.Buttons.Add(new MetaPopButton { Label = plan.N != 0 ? "팔기" : "팔 장비 없음", Main = plan.N > 0, Act = "bulkSell" });
            return p;
        }

        /// <summary>일괄 판매의 한 번 더 확인 (영웅 이상이 있으면, P-5).</summary>
        public static MetaPop BulkConfirm(double high)
        {
            var p = new MetaPop { Kind = "bulkConfirm", Title = "한 번 더 확인" };
            p.Lines.Add("영웅 이상 장비 " + GameRules.FmtNum(high) + "개가 함께 팔립니다. 팔까요?");
            p.Buttons.Add(new MetaPopButton { Label = "그만두기" });
            p.Buttons.Add(new MetaPopButton { Label = "팔기", Main = true, Act = "bulkGo" });
            return p;
        }

        static MetaPopHead Head(MetaSession ms, string part, double grade, double enh, string id)
        {
            GradeLook g = ms.Cfg.GradeOf(grade);
            return new MetaPopHead
            {
                Icon = new EquipCellView
                {
                    Part = part, PartName = MetaCards.PartName(ms.Cfg, part), ItemId = id, Grade = grade, GradeColor = g != null ? g.Color : null,
                    Gems = g != null ? MetaCards.GemCount(ms.Cfg, grade) : 0, Shape = MetaCards.EquipShape(ms.Cfg, id),
                    Enh = enh > 0 ? "+" + JsNum.ToString(enh) : null, Uid = g != null ? "" : null,
                },
            };
        }
    }
}
