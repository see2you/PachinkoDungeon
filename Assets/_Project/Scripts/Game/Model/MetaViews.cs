using System.Collections.Generic;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>덱 전투력 줄 (HTML <c>cpLine(cp, rec)</c>): 덱 전투력 <b>cp</b> [권장 <b>rec</b> 띠].</summary>
    public sealed class CpLineView
    {
        public string Cp;
        /// <summary>권장이 없으면 null (띠도 없다).</summary>
        public string Rec;
        public string BandId, BandName;

        public static CpLineView Of(RulesDb db, double cp, double rec)
        {
            var v = new CpLineView { Cp = GameRules.FmtNum(cp) };
            if (rec != 0 && !double.IsNaN(rec))
            {
                CpBandRow band = GameRules.CpBand(db, cp, rec);
                v.Rec = GameRules.FmtNum(rec);
                v.BandId = band != null ? band.Id : "undefined";
                v.BandName = band != null ? band.Name : "undefined";
            }
            return v;
        }
    }

    /// <summary>덱의 자리 하나 (HTML <c>renderDeck</c>의 #lineup li).</summary>
    public sealed class DeckSlotView
    {
        public int Index;
        /// <summary>"1 맨 앞", "2", …</summary>
        public string Pos;
        /// <summary>빈 자리면 null ("비어 있음").</summary>
        public string Id;
        public string GradeColor;
        public GCardView Card;
        public string Name;
        /// <summary>큰 스킬 아이콘 (<c>id + '_s3'</c>).</summary>
        public string SkillIcon;
        public string Aria;
    }

    /// <summary>
    /// 덱 편성 (HTML game.js <c>renderDeck</c>, scr_deck): 설명 한 줄, 덱 전투력 줄, 자리 넷, 추천 편성·추천 순서·덱 추천 장착, 정렬, 가진 캐릭터.
    /// 확인: Tests/Golden/u4f2_meta.json.
    /// </summary>
    public sealed class DeckView
    {
        public string Sub;
        public CpLineView Cp;
        public List<DeckSlotView> Slots = new List<DeckSlotView>();
        /// <summary>덱 추천 장착 (덱이 비면 꺼짐).</summary>
        public bool EquipDisabled;
        /// <summary>추천 순서 (손으로 놓은 덱일 때만 켜짐, D-6).</summary>
        public bool OrderDisabled;
        public string Sort;
        public List<CharCardView> Roster = new List<CharCardView>();

        public static DeckView From(MetaSession ms)
        {
            GameSession s = ms.Game;
            RulesDb db = s.Db;
            SaveState save = s.Save;
            var v = new DeckView();
            int n = (int)GameRules.DeckMax(db);
            for (int i = 0; i < n; i++)
            {
                string id = i < save.Deck.Count ? save.Deck[i] : null;
                CharRow c = null;
                if (!string.IsNullOrEmpty(id)) db.CharOf.TryGetValue(id, out c);
                var sl = new DeckSlotView { Index = i, Pos = (i + 1) + (i == 0 ? " 맨 앞" : "") };
                if (c != null)
                {
                    GradeLook g = ms.Cfg.GradeOf(c.Grade);
                    sl.Id = id;
                    sl.GradeColor = g != null ? g.Color : null;
                    sl.Card = MetaCards.GCard(s, ms.Cfg, id, "s");
                    sl.Name = c.Name;
                    sl.SkillIcon = id + "_s3";
                    sl.Aria = (i + 1) + "번 자리 " + c.Name + ". 누르면 빠지고, 끌면 순서가 바뀝니다";
                }
                v.Slots.Add(sl);
            }
            v.EquipDisabled = save.Deck.Count == 0;
            v.Cp = CpLineView.Of(db, GameRules.DeckCp(db, save), ms.SelStageRec());
            v.OrderDisabled = !save.DeckManual;
            v.Sub = (save.DeckManual ? "손으로 놓은 순서입니다. " : "추천 순서입니다. ") + "오른쪽 1번 자리가 맨 앞에서 먼저 맞습니다. 자리를 끌면 순서가 바뀝니다.";
            v.Sort = ms.DeckSort;
            foreach (string id in ms.OwnedIds(ms.DeckSort))
            {
                bool inDeck = save.Deck.IndexOf(id) >= 0;
                v.Roster.Add(MetaCards.CharCard(s, ms.Cfg, id, inDeck, inDeck ? "덱" : save.NewChars.ContainsKey(id) ? "새로 얻음" : ""));
            }
            return v;
        }
    }

    /// <summary>캐릭터 목록의 칸 하나 (HTML <c>renderChars</c>의 .ccell).</summary>
    public sealed class CharCellView
    {
        public string Id;
        public GCardView Card;
        /// <summary>"새로" 표시 (new_chars).</summary>
        public bool New;
        /// <summary>"▲ 강화" 표시 (canEnh).</summary>
        public bool Up;
        /// <summary>"덱 n" 표시 (덱에 없으면 0).</summary>
        public int Seat;
        public string Name;
        public string RoleName;
    }

    /// <summary>
    /// 캐릭터 목록 (HTML <c>renderChars</c>, scr_char_list): 걸러 보기(역할), 정렬, "가진 캐릭터 n종", M 카드, 아직 못 만난 동료(물음표 칸).
    /// </summary>
    public sealed class CharsView
    {
        public string Count;
        public List<CharCellView> Cells = new List<CharCellView>();
        /// <summary>아직 못 만난 동료의 수 (0이면 제목을 감춘다).</summary>
        public int Unknown;
        public string Filter;
        public string Sort;

        public static CharsView From(MetaSession ms)
        {
            GameSession s = ms.Game;
            RulesDb db = s.Db;
            SaveState save = s.Save;
            var v = new CharsView { Filter = ms.CharFilter, Sort = ms.CharSort };
            List<string> ids = ms.ListOrder();
            v.Count = "가진 캐릭터 " + ids.Count + "종";
            foreach (string id in ids)
            {
                CharRow c = db.CharOf[id];
                string rn;
                v.Cells.Add(new CharCellView
                {
                    Id = id, Card = MetaCards.GCard(s, ms.Cfg, id, "m"), New = save.NewChars.ContainsKey(id), Up = GameRules.CanEnh(db, save, id),
                    Seat = save.Deck.IndexOf(id) + 1, Name = c.Name, RoleName = c.Role != null && ms.Cfg.RoleName.TryGetValue(c.Role, out rn) ? rn : "undefined",
                });
            }
            foreach (CharRow c in db.Chars)
                if (c.Use == 1 && c.Hp > 0 && !save.Chars.ContainsKey(c.Id) && ms.Pass(c.Id)) v.Unknown++;
            return v;
        }
    }

    /// <summary>캐릭터 상세의 능력치 한 줄 (HTML <c>row(label, a, b, x)</c>): 라벨, 지금 값, 다음 값(→, 같으면 없음), 장비 몫.</summary>
    public sealed class StatRowView
    {
        public string Label, Now;
        /// <summary>"→ 다음" 자리 (없거나 지금과 같으면 null).</summary>
        public string Next;
        /// <summary>"장비 +n%" (없으면 null).</summary>
        public string Equip;
    }

    /// <summary>캐릭터 상세의 스킬 한 줄.</summary>
    public sealed class SkillLineView
    {
        public string Icon;
        /// <summary>스킬, 특성, 큰 스킬.</summary>
        public string KindName;
        /// <summary>스킬 설계서가 오기 전의 빈 자리 ("스킬 설계서가 오면 붙습니다").</summary>
        public bool Wait;
        public string Name;
        /// <summary>"쿨타임 n초" (쿨타임이 아니면 null).</summary>
        public string Cool;
        public string Desc;
    }

    /// <summary>캐릭터 상세의 장비 칸 하나 (HTML <c>renderDetailEq</c>).</summary>
    public sealed class EquipCellView
    {
        public string Part;
        public string PartName;
        /// <summary>낀 장비 (없으면 null: 빈 칸).</summary>
        public string Uid;
        public string ItemId;
        public double Grade;
        public string GradeColor;
        public int Gems;
        public int Shape;
        /// <summary>"+n" (0이면 null).</summary>
        public string Enh;
        /// <summary>더 좋은 장비가 있다 (▲).</summary>
        public bool Better;
        public string Aria;
    }

    /// <summary>
    /// 캐릭터 상세와 강화 (HTML <c>renderDetail</c>, scr_char_detail): 이전·다음, 이름과 표식, 능력치(→ 다음 단계, 장비 몫), 장비 칸 넷, 스킬,
    /// 가진 중복, 막힌 까닭(중복 필요 + 뽑기, 모자란 골드), 강화·일괄 강화 버튼, 최대 +99.
    /// </summary>
    public sealed class DetailView
    {
        public string Id;
        public bool PrevHidden, NextHidden;
        public string Name;
        public string GradeName, GradeColor;
        public int Gems;
        /// <summary>"지원 · 멀리서 · " (역할과 멀리서·가까이서).</summary>
        public string Trait;
        public string Enh;
        public bool EnhMax;
        public List<StatRowView> Stats = new List<StatRowView>();
        public List<EquipCellView> Equip = new List<EquipCellView>();
        public List<SkillLineView> Skills = new List<SkillLineView>();
        /// <summary>"가진 중복 n개[ · 중복을 다 모았습니다]" (최대면 "").</summary>
        public string Dupe;
        /// <summary>막힌 까닭의 글 ("중복 필요 ", "모자란 골드 n", ""). <see cref="GoGacha"/>면 뒤에 [뽑기] 버튼.</summary>
        public string Msg;
        public bool GoGacha;
        public bool OneHidden, AllHidden, MaxHidden, OneDisabled, AllDisabled;
        /// <summary>강화 버튼의 골드 (fmtS(chk.cost)).</summary>
        public string OneCost;
        /// <summary>일괄 강화: 되는 단계가 있으면 "+to"와 골드, 없으면 null ("되는 단계 없음").</summary>
        public string AllTo, AllGold;

        static string F(double v)
        {
            return GameRules.FmtNum(v);
        }

        /// <summary>num1(v): 1000 이상이면 fmtS, 아니면 소수 한 자리까지.</summary>
        public static string Num1(double v)
        {
            return v >= 1000 ? F(v) : JsNum.ToString(JsMath.Round(v * 10) / 10);
        }

        /// <summary>pctOf(v) = Math.round(v * 1000) / 10.</summary>
        public static double PctOf(double v)
        {
            return JsMath.Round(v * 1000) / 10;
        }

        static string Eqx(double v)
        {
            return v > 1 + 1e-9 ? "장비 +" + JsNum.ToString(PctOf(v - 1)) + "%" : null;
        }

        static StatRowView Row(string label, string a, string b, string x)
        {
            return new StatRowView { Label = label, Now = a, Next = b != null && b != a ? b : null, Equip = string.IsNullOrEmpty(x) ? null : x };
        }

        static readonly string[] KindName = { "", "스킬", "특성", "큰 스킬" };

        public static DetailView From(MetaSession ms)
        {
            GameSession s = ms.Game;
            RulesDb db = s.Db;
            SaveState save = s.Save;
            string id = ms.DetailId;
            CharRow c = db.CharOf[id];
            OwnedChar o = save.Chars[id];
            GradeLook g = ms.Cfg.GradeOf(c.Grade);
            var v = new DetailView { Id = id, Name = c.Name };
            int di = ms.DetailOrder.IndexOf(id);
            v.PrevHidden = di <= 0;
            v.NextHidden = di < 0 || di >= ms.DetailOrder.Count - 1;
            double acc = GameRules.AccMult(db, save);
            EqMultiplier em = GameRules.EqMult(db, save, id);
            CharStats now = GameRules.CharStats(db, id, o.Enh, acc, em);
            bool isMax = o.Enh >= db.EnhMax;
            CharStats next = isMax ? null : GameRules.CharStats(db, id, o.Enh + 1, acc, em);
            v.GradeName = g != null ? g.Name : "undefined";
            v.GradeColor = g != null ? g.Color : null;
            v.Gems = MetaCards.GemCount(ms.Cfg, c.Grade);
            string rn;
            v.Trait = (c.Role != null && ms.Cfg.RoleName.TryGetValue(c.Role, out rn) ? rn : "undefined") + " · " + (c.AtkType == "ranged" ? "멀리서" : "가까이서") + " · ";
            v.Enh = "+" + JsNum.ToString(o.Enh);
            v.EnhMax = o.Enh >= db.EnhMax;

            v.Stats.Add(Row("전투력", F(GameRules.CharCp(db, id, o.Enh, acc, em)), next != null ? F(GameRules.CharCp(db, id, o.Enh + 1, acc, em)) : null, null));
            v.Stats.Add(Row("체력", F(now.Hp), next != null ? F(next.Hp) : null, Eqx(em.Hp)));
            v.Stats.Add(Row("공격", Num1(now.Atk), next != null ? Num1(next.Atk) : null, Eqx(em.Atk)));
            v.Stats.Add(Row("공격 간격", JsNum.ToString(now.Cd) + "초", null, null));
            if (now.Heal != 0 && !double.IsNaN(now.Heal))
                v.Stats.Add(Row("회복", F(now.Heal) + " / " + JsNum.ToString(now.HealCd) + "초", next != null ? F(next.Heal) + " / " + JsNum.ToString(next.HealCd) + "초" : null, null));

            // 스킬: 표에 있는 것 + 아직 없는 종류(스킬, 특성)의 빈 자리. 아이콘 파일 이름의 _s(n)로 정렬한다 (그림이 파일 안에 있으면 이름이 없어 차례 그대로)
            var lines = new List<SkillLineView>();
            var have = new HashSet<int>();
            foreach (SkillDef sk in GameRules.SkillsOf(db, id))
            {
                have.Add(sk.Kind);
                lines.Add(new SkillLineView
                {
                    Icon = sk.Id, KindName = sk.Kind >= 1 && sk.Kind <= 3 ? KindName[sk.Kind] : "undefined", Name = sk.Name,
                    Cool = sk.Trigger == "cooldown" ? "쿨타임 " + JsNum.ToString(sk.TriggerValue) + "초" : null, Desc = sk.Desc,
                });
            }
            for (int k = 1; k <= 3; k++)
                if (!have.Contains(k)) lines.Add(new SkillLineView { Icon = id + "_s" + k, KindName = KindName[k], Wait = true });
            JsSort.Sort(lines, delegate (SkillLineView x, SkillLineView y) { return ms.SkillOrderKey(x.Icon) - ms.SkillOrderKey(y.Icon); });
            v.Skills = lines;

            EnhResult chk = GameRules.EnhCheck(db, save, id);
            EnhBulkPlan plan = GameRules.EnhBulkPlanOf(db, save, id);
            bool full = GameRules.IsFull(db, o);
            v.Dupe = isMax ? "" : "가진 중복 " + JsNum.ToString(o.Dupe) + "개" + (full ? " · 중복을 다 모았습니다" : "");
            v.Msg = "";
            if (chk.Reason == "no_dupe" && !isMax)
            {
                v.Msg = "중복 필요 ";
                v.GoGacha = true;
            }
            else if (chk.Reason == "no_gold" && !isMax) v.Msg = "모자란 골드 " + F(chk.Lack);
            v.OneHidden = isMax;
            v.AllHidden = isMax;
            v.MaxHidden = !isMax;
            v.OneDisabled = !chk.Ok;
            v.AllDisabled = plan.Steps < 1;
            v.OneCost = F(chk.Cost);
            if (plan.Steps >= 1)
            {
                v.AllTo = "+" + JsNum.ToString(plan.To);
                v.AllGold = F(plan.Gold);
            }

            // 장비 칸 넷 (renderDetailEq)
            foreach (string p in RulesDb.Parts)
            {
                string w = GameRules.EquipWorn(save, id, p);
                EquipItem it = !string.IsNullOrEmpty(w) && save.Inv.Items.ContainsKey(w) ? save.Inv.Items[w] : null;
                bool better = GameRules.EquipBetter(db, save, id, p);
                string pn = MetaCards.PartName(ms.Cfg, p);
                var cell = new EquipCellView { Part = p, PartName = pn, Better = better };
                if (it != null)
                {
                    GradeLook ig = ms.Cfg.GradeOf(it.G);
                    cell.Uid = w;
                    cell.ItemId = it.Id;
                    cell.Grade = it.G;
                    cell.GradeColor = ig != null ? ig.Color : null;
                    cell.Gems = ig != null ? MetaCards.GemCount(ms.Cfg, it.G) : 0;
                    cell.Shape = MetaCards.EquipShape(ms.Cfg, it.Id);
                    cell.Enh = it.Enh > 0 ? "+" + JsNum.ToString(it.Enh) : null;
                }
                cell.Aria = pn + (it != null ? " " + MetaCards.EquipName(db, it.Id) + " +" + JsNum.ToString(it.Enh) : " 비어 있음") + (better ? ", 더 좋은 장비가 있습니다" : "");
                v.Equip.Add(cell);
            }
            return v;
        }
    }
}
