using System.Collections.Generic;
using System.Text;
using PD.Core;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>장비 고르기의 한 줄 (HTML <c>openEquipSelect</c>의 .eqopt).</summary>
    public sealed class EquipOptView
    {
        public string Key;
        public bool Cur, Sel;
        /// <summary>다른 캐릭터가 낀 장비: 그 캐릭터 (테두리는 그 캐릭터의 고유색, Q-10). 없으면 null.</summary>
        public string Worn;
        public string WornColor;
        public EquipCellView Icon;
        /// <summary>"이름[ +n][ ×n]".</summary>
        public string Name;
        /// <summary>"×n" (하나면 null).</summary>
        public string Count;
        /// <summary>eqLine: "등급 · 체력 +n%".</summary>
        public string Line;
        /// <summary>"○○ 착용 중" (없으면 null).</summary>
        public string Owner;
        /// <summary>오른쪽: "지금 낀 것" 또는 지금 것과의 차이 ("▲ +n%p", "▼ -n%p", "= 0%p").</summary>
        public string Diff;
        /// <summary>up, down, same, cur.</summary>
        public string DiffKind;
    }

    /// <summary>장비 강화 팝업 안의 버튼 (한꺼번에 강화, 강화, 최대 단계예요).</summary>
    public sealed class EnhBtnView
    {
        public string Label, Small;
        public bool Disabled, Main;
        /// <summary>all, one, (최대면 null).</summary>
        public string Times;
    }

    /// <summary>장비 고르기·옮겨 끼기·장비 강화 팝업 (HTML <c>openEquipSelect</c>, <c>tryEquip</c>, <c>openEquipEnh</c>).</summary>
    public static class MetaEquipPops
    {
        /// <summary>diffHtml(d)의 글.</summary>
        public static string DiffText(double d, out string kind)
        {
            double v = DetailView.PctOf(d);
            if (v > 0)
            {
                kind = "up";
                return "▲ +" + JsNum.ToString(v) + "%p";
            }
            if (v < 0)
            {
                kind = "down";
                return "▼ " + JsNum.ToString(v) + "%p";
            }
            kind = "same";
            return "= 0%p";
        }

        static string Pct(double v)
        {
            return JsNum.ToString(DetailView.PctOf(v));
        }

        static EquipCellView Icon(MetaSession ms, string part, double grade, double enh, string id)
        {
            GradeLook g = ms.Cfg.GradeOf(grade);
            return new EquipCellView
            {
                Part = part, PartName = MetaCards.PartName(ms.Cfg, part), ItemId = id, Grade = grade, GradeColor = g != null ? g.Color : null,
                Gems = g != null ? MetaCards.GemCount(ms.Cfg, grade) : 0, Shape = MetaCards.EquipShape(ms.Cfg, id), Enh = enh > 0 ? "+" + JsNum.ToString(enh) : null,
            };
        }

        /// <summary>장비 고르기 (scr_equip_select): 맨 위가 지금 낀 것, 아래는 비율이 높은 순. 가진 것이 없으면 상자로 가는 팝업 (04 예외 1).</summary>
        public static MetaPop Select(MetaSession ms, string cid, string part, string selKey)
        {
            RulesDb db = ms.Game.Db;
            SaveState save = ms.Game.Save;
            string pn = MetaCards.PartName(ms.Cfg, part);
            List<EquipOption> opts = GameRules.EquipOptions(db, save, cid, part);
            EquipOption cur = null;
            foreach (EquipOption o in opts) if (o.Cur) { cur = o; break; }
            var list = new List<EquipOption>();
            if (cur != null) list.Add(cur);
            foreach (EquipOption o in opts) if (!o.Cur) list.Add(o);
            var p = new MetaPop { Kind = "select", Title = pn + " 고르기", Cid = cid, Part = part };
            if (list.Count == 0)
            {
                p.Kind = "selectNone";
                p.Lines.Add("가진 " + MetaInvPops.Josa(pn, "이", "가") + " 없어요" + pn + " 상자를 열면 나옵니다.");
                p.NoneText = new[] { "가진 " + MetaInvPops.Josa(pn, "이", "가") + " 없어요", pn + " 상자를 열면 나옵니다." };
                p.Buttons.Add(new MetaPopButton { Label = "닫기" });
                p.Buttons.Add(new MetaPopButton { Label = pn + " 상자 열러 가기", Main = true, Act = "boxGo" });
                return p;
            }
            EquipOption sel = null;
            foreach (EquipOption o in list) if (o.Key == selKey) { sel = o; break; }
            if (sel == null) sel = cur ?? list[0];
            p.Sel = sel.Key;
            p.Lines.Add(ms.NameOf(cid) + "의 " + pn + " · 비율이 높은 순");
            var ul = new StringBuilder();
            foreach (EquipOption o in list)
            {
                bool other = !string.IsNullOrEmpty(o.By) && o.By != cid;
                GradeLook g = ms.Cfg.GradeOf(o.Grade);
                var v = new EquipOptView
                {
                    Key = o.Key, Cur = o.Cur, Sel = o.Key == sel.Key, Worn = other ? o.By : null, WornColor = other ? ms.CharColor(o.By) : null,
                    Icon = Icon(ms, part, o.Grade, o.Enh, o.Id),
                    Name = o.Name + (o.Enh > 0 ? " +" + JsNum.ToString(o.Enh) : "") + (o.N > 1 ? " ×" + GameRules.FmtNum(o.N) : ""),
                    Count = o.N > 1 ? "×" + GameRules.FmtNum(o.N) : null,
                    Line = (g != null ? g.Name : "") + " · " + MetaInvPops.StatWord(db, part) + " +" + Pct(o.Ratio) + "%",
                    Owner = other ? ms.NameOf(o.By) + " 착용 중" : null,
                };
                string kind;
                if (o.Cur)
                {
                    v.Diff = "지금 낀 것";
                    v.DiffKind = "cur";
                }
                else
                {
                    v.Diff = DiffText(GameRules.EquipDiff(db, save, cid, part, o.Key), out kind);
                    v.DiffKind = kind;
                }
                p.Options.Add(v);
                ul.Append(v.Icon.Enh ?? "").Append(v.Name).Append(v.Line).Append(v.Owner ?? "").Append(v.Diff);
            }
            p.Lines.Add(MetaPop.TableMark);
            p.TableText = ul.ToString();
            p.Buttons.Add(new MetaPopButton { Label = "닫기" });
            if (cur != null) p.Buttons.Add(new MetaPopButton { Label = "벗기기", Act = "eqOff" });
            p.Buttons.Add(new MetaPopButton { Label = "강화", Act = "eqSelEnh" });
            if (!sel.Cur) p.Buttons.Add(new MetaPopButton { Label = "끼우기", Main = true, Act = "eqPut" });
            return p;
        }

        /// <summary>옮겨 끼기 (Q-4, 04 예외 2): 다른 캐릭터가 낀 것이면 두 캐릭터의 변화를 보여 주고 묻는다.</summary>
        public static MetaPop Move(MetaSession ms, string cid, string part, EquipOption o)
        {
            RulesDb db = ms.Game.Db;
            SaveState save = ms.Game.Save;
            string sw = MetaInvPops.StatWord(db, part), w = GameRules.EquipWorn(save, cid, part);
            EquipItem mine = !string.IsNullOrEmpty(w) && save.Inv.Items.ContainsKey(w) ? save.Inv.Items[w] : null;
            double myNow = mine != null ? GameRules.EqRatio(db, part, mine.G, mine.Enh) : 0;
            var p = new MetaPop { Kind = "move", Title = "옮겨 낄까요?", Cid = cid, Part = part, Sel = o.Key };
            p.Lines.Add(MetaInvPops.Josa(o.Name + (o.Enh > 0 ? " +" + JsNum.ToString(o.Enh) : ""), "은", "는") + " 지금 " + MetaInvPops.Josa(ms.NameOf(o.By), "이", "가") + " 끼고 있어요.");
            string k;
            p.Lines.Add(ms.NameOf(cid) + sw + " +" + Pct(myNow) + "% → +" + Pct(o.Ratio) + "%" + DiffText(o.Ratio - myNow, out k));
            p.Lines.Add(ms.NameOf(o.By) + sw + " +" + Pct(o.Ratio) + "% → +" + Pct(0) + "%" + DiffText(0 - o.Ratio, out k));
            p.Buttons.Add(new MetaPopButton { Label = "그만", Act = "moveBack" });
            p.Buttons.Add(new MetaPopButton { Label = "옮겨 끼기", Main = true, Act = "moveGo" });
            return p;
        }

        /// <summary>장비 강화 (pop_equip_detail의 강화, +20까지): 지금·다음 비율, 단계, 모자란 골드, 한꺼번에 강화·강화.</summary>
        public static MetaPop Enh(MetaSession ms, string key, string back)
        {
            RulesDb db = ms.Game.Db;
            ItemRef x = GameRules.KeyItem(db, ms.Game.Save, key);
            if (x == null) return null;
            GradeLook g = ms.Cfg.GradeOf(x.Grade);
            string sw = MetaInvPops.StatWord(db, x.Part);
            double max = db.EqEnhMax;
            bool isMax = x.Enh >= max;
            EqEnhPlan one = GameRules.EqEnhPlanOf(db, ms.Game.Save, key, 1), all = GameRules.EqEnhPlanOf(db, ms.Game.Save, key, double.PositiveInfinity);
            double now = GameRules.EqRatio(db, x.Part, x.Grade, x.Enh), nxt = isMax ? now : GameRules.EqRatio(db, x.Part, x.Grade, x.Enh + 1);
            string who = !string.IsNullOrEmpty(x.By) ? MetaInvPops.Josa(ms.NameOf(x.By), "이", "가") + " 끼고 있어요"
                : "아무도 끼지 않았어요" + (x.N > 1 ? " · 가진 수 " + GameRules.FmtNum(x.N) + " (하나가 떨어져 나와 강화됩니다)" : "");
            var p = new MetaPop { Kind = "enh", Title = "장비 강화", EnhKey = key, Back = back };
            p.Head = new MetaPopHead { Icon = Icon(ms, x.Part, x.Grade, x.Enh, x.Id), Name = MetaCards.EquipName(db, x.Id), Small = (g != null ? g.Name : "") + " · " + MetaCards.PartName(ms.Cfg, x.Part), Who = who };
            p.Lines.Add((p.Head.Icon.Enh ?? "") + p.Head.Small + p.Head.Name + who);
            p.StatNow = "+" + Pct(now) + "%";
            p.StatNext = isMax ? null : "→ +" + Pct(nxt) + "%";
            p.StatWord = sw;
            p.StepText = JsNum.ToString(x.Enh) + " / " + JsNum.ToString(max) + (isMax ? " (최대)" : "");
            p.Lines.Add(sw + p.StatNow + (p.StatNext != null ? " " + p.StatNext : "") + "강화 단계" + p.StepText);
            if (!isMax && !one.Ok)
            {
                p.Lack = "골드가 " + GameRules.FmtNum(one.Lack) + " 모자라요";
                p.Lines.Add(p.Lack);
            }
            if (isMax) p.EnhBtns.Add(new EnhBtnView { Label = "최대 단계예요", Disabled = true });
            else
            {
                p.EnhBtns.Add(new EnhBtnView { Label = "한꺼번에 강화", Small = all.Ok ? "+" + JsNum.ToString(all.Steps) + "단계 · " + GameRules.FmtNum(all.Gold) : "골드가 모자라요", Disabled = !all.Ok, Times = "all" });
                p.EnhBtns.Add(new EnhBtnView { Label = "강화", Small = GameRules.FmtNum(one.Next), Disabled = !one.Ok, Main = true, Times = "one" });
            }
            var sb = new StringBuilder();
            foreach (EnhBtnView b in p.EnhBtns) sb.Append(b.Label).Append(b.Small ?? "");
            p.Lines.Add(sb.ToString());
            p.Buttons.Add(new MetaPopButton { Label = back != null ? "뒤로" : "닫기", Act = back != null ? "enhBack" : null });
            return p;
        }
    }
}
