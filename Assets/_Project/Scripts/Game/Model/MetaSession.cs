using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Content;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>팝업 (HTML <c>openPop(title, body, buttons)</c>): 제목, 글 줄, 버튼. 글 줄의 <see cref="GoldIcon"/>는 골드 아이콘 자리.</summary>
    public sealed class MetaPop
    {
        public const string GoldIcon = "[gold]";
        /// <summary>글 줄 가운데 표가 들어가는 자리 (<see cref="Table"/>).</summary>
        public const string TableMark = "[table]";
        /// <summary>무엇을 묻는가 (확인을 누르면 할 일): enhAll, rates.</summary>
        public string Kind;
        public string Title;
        public List<string> Lines = new List<string>();
        public List<MetaPopButton> Buttons = new List<MetaPopButton>();
        /// <summary>표 (확률 보기). 없으면 비었다.</summary>
        public List<MetaPopRow> Table = new List<MetaPopRow>();
        /// <summary>표의 글 전부 (HTML table의 textContent).</summary>
        public string TableText = "";
    }

    public sealed class MetaPopButton
    {
        public string Label;
        public bool Main;
        public bool Disabled;
        /// <summary>누르면 할 일 (없으면 닫기만).</summary>
        public string Act;
    }

    /// <summary>버튼을 누른 결과 (화면이 할 것).</summary>
    public sealed class MetaResult
    {
        /// <summary>띄울 한 줄 (HTML <c>toast</c>). 없으면 null.</summary>
        public string Toast;
        /// <summary>"바뀜"을 2초 띄울 캐릭터(덱 추천 장착) 또는 파츠(일괄 장착).</summary>
        public List<string> Changed = new List<string>();
        /// <summary>강화를 했다 (단계 수: 연출).</summary>
        public double Enhanced;
        /// <summary>장면을 바꿀 곳 (로비 밖으로 나갈 때). 없으면 null.</summary>
        public string Scene;
    }

    /// <summary>
    /// 판 사이 화면의 흐름 (HTML game.js의 phase 가운데 lobby, deck, chars, detail과 그 버튼: <c>renderDeck</c> 위아래의 <c>slotRemove</c>, <c>rosterTap</c>,
    /// <c>bindDeck</c>, <c>deckEquip</c>, <c>openDetail</c>, <c>bindDetail</c>, <c>stepDetail</c>, <c>bindDetailEq</c>의 일괄 장착, <c>mainAction</c>).
    /// 규칙은 PD.Core(<see cref="GameRules"/>)를 부르고 글은 HTML과 같다. UnityEngine을 쓰지 않는다.
    /// 강화는 지속 콘텐츠(cc)의 미션·업적 수를 센다 (<c>Content.bump(DB, save, 'enh', n)</c>, <c>achAdd</c>: U5-a의 <see cref="ContentRules"/>).
    /// 확인: Tests/EditMode/U4f2MetaTests (Tests/Golden/u4f2_meta.json).
    /// </summary>
    public sealed class MetaSession
    {
        public const string ToastLast = "한 명은 있어야 합니다.";
        public const string ToastFull = "자리가 찼습니다. 먼저 한 명을 빼 주세요.";
        public const string ToastSameAuto = "지금 덱이 추천 편성과 같습니다.";
        public const string ToastBestEquip = "이미 가장 좋은 장비예요";

        public readonly GameSession Game;
        public readonly MetaCfg Cfg;
        /// <summary>지속 콘텐츠의 표 (미션·업적을 센다).</summary>
        public readonly ContentDb Content;
        /// <summary>lobby, deck, chars, detail, gacha, gres.</summary>
        public string Phase = "lobby";
        public string DeckSort = "cp";
        public string CharSort = "grade", CharFilter = "";
        public string DetailId;
        public string DetailBack = "chars";
        /// <summary>상세에서 넘기는 차례 (들어올 때 목록의 정렬과 걸러 보기로 정하고 넘기는 동안 고정, H-2, H-4).</summary>
        public List<string> DetailOrder = new List<string>();
        /// <summary>열린 팝업 (없으면 null).</summary>
        public MetaPop Pop;
        /// <summary>마지막 뽑기의 결과 (뽑기 결과 화면).</summary>
        public List<GrantResult> LastDraw;
        /// <summary>뽑기를 처리하고 연출하는 동안 (HTML gachaBusy). 유니티는 결과를 바로 보여 주어 늘 false다.</summary>
        public bool GachaBusy;
        /// <summary>지금 시각 (저장을 쓴 때). 화면이 넣는다.</summary>
        public Func<double> Clock = delegate { return 0; };
        /// <summary>스킬 아이콘 그림이 게임 파일 안에 있는가 (HTML <c>PD_SPRITES['skill/icon_' + id + '.png']</c>). 있으면 정렬하지 않고 차례 그대로 둔다.</summary>
        public Func<string, bool> HasSkillIcon = delegate { return true; };

        public MetaSession(GameSession game)
        {
            Game = game;
            Cfg = MetaJson.CfgFromTables(game.Tables.Tables);
            Content = ContentJson.DbFromTables(game.Tables.Tables, game.Db);
        }

        static MetaSession _shared;

        /// <summary>켠 동안 하나 (HTML의 deckSort, charSort, charFilter는 화면을 오가도 남는다).</summary>
        public static MetaSession Of(GameSession game)
        {
            if (_shared == null || _shared.Game != game) _shared = new MetaSession(game);
            return _shared;
        }

        RulesDb Db
        {
            get { return Game.Db; }
        }

        SaveState Save
        {
            get { return Game.Save; }
        }

        void Flush()
        {
            Game.SaveNow(Clock());
        }

        // ───── 목록 ─────

        double Cp(string id)
        {
            return GameRules.OwnedCp(Db, Save, id);
        }

        double Grade(string id)
        {
            return Db.CharOf[id].Grade;
        }

        double RoleSort(string id)
        {
            double v;
            string r = Db.CharOf[id].Role;
            return r != null && Cfg.RoleSort.TryGetValue(r, out v) ? v : double.NaN;
        }

        double EnhOf(string id)
        {
            return Save.Chars.ContainsKey(id) ? Save.Chars[id].Enh : 0;
        }

        static double Or(double a, Func<double> b)
        {
            return a != 0 && !double.IsNaN(a) ? a : b();
        }

        /// <summary>덱 편성의 정렬 (SORTS): cp, grade, role. 모르는 이름이면 cp.</summary>
        double DeckCmp(string key, string a, string b)
        {
            if (key == "grade") return Or(Grade(b) - Grade(a), () => Cp(b) - Cp(a));
            if (key == "role") return Or(RoleSort(a) - RoleSort(b), () => Cp(b) - Cp(a));
            return Cp(b) - Cp(a);
        }

        /// <summary>캐릭터 목록의 정렬 (CSORTS): grade(등급 → 강화 → 전투력), enh, cp, new. 모르는 이름이면 grade.</summary>
        double CharCmp(string key, string a, string b)
        {
            if (key == "enh") return Or(EnhOf(b) - EnhOf(a), () => Grade(b) - Grade(a));
            if (key == "cp") return Cp(b) - Cp(a);
            if (key == "new") return Or((Save.NewChars.ContainsKey(b) ? 1 : 0) - (Save.NewChars.ContainsKey(a) ? 1 : 0), () => CharCmp("grade", a, b));
            return Or(Grade(b) - Grade(a), () => Or(EnhOf(b) - EnhOf(a), () => Cp(b) - Cp(a)));
        }

        /// <summary>ownedIds(sortKey): 가진 캐릭터 (표에 있고 체력이 있는 것).</summary>
        public List<string> OwnedIds(string sortKey)
        {
            var ids = new List<string>();
            foreach (string id in Save.Chars.Keys()) if (MetaCards.Listed(Db, id)) ids.Add(id);
            JsSort.Sort(ids, (a, b) => DeckCmp(sortKey, a, b));
            return ids;
        }

        /// <summary>걸러 보기 (역할).</summary>
        public bool Pass(string id)
        {
            return string.IsNullOrEmpty(CharFilter) || Db.CharOf[id].Role == CharFilter;
        }

        /// <summary>listOrder(): 캐릭터 목록의 지금 정렬과 걸러 보기.</summary>
        public List<string> ListOrder()
        {
            var ids = new List<string>();
            foreach (string id in Save.Chars.Keys()) if (MetaCards.Listed(Db, id) && Pass(id)) ids.Add(id);
            string key = CharSort;
            JsSort.Sort(ids, (a, b) => CharCmp(key, a, b));
            return ids;
        }

        /// <summary>selStage().recCp: 다음에 깰 스테이지의 권장 전투력.</summary>
        public double SelStageRec()
        {
            return GameRules.StageDef(Db, GameRules.NextStageId(Db, Save)).RecCp;
        }

        /// <summary>스킬 줄의 정렬 열쇠: 아이콘 파일 이름의 _s(n) (그림이 게임 파일 안에 있으면 이름이 없어 9).</summary>
        public double SkillOrderKey(string skillId)
        {
            if (HasSkillIcon(skillId)) return 9;
            int i = skillId.LastIndexOf("_s", StringComparison.Ordinal);
            if (i >= 0 && i + 3 == skillId.Length && skillId[i + 2] >= '0' && skillId[i + 2] <= '9') return skillId[i + 2] - '0';
            return 9;
        }

        // ───── 큰 버튼 (renderMain) ─────

        /// <summary>큰 버튼의 글 (로비 밖): 덱·캐릭터는 "로비 / 돌아가기", 상세는 "뒤로 / 덱 편성|캐릭터".</summary>
        public string[] MainText()
        {
            if (Phase == "detail") return new[] { "뒤로", DetailBack == "deck" ? "덱 편성" : "캐릭터" };
            if (Phase == "gres") return new[] { "닫기", "뽑기로" };
            return new[] { "로비", "돌아가기" };
        }

        // ───── 화면 바꾸기 ─────

        public void SetPhase(string p)
        {
            Phase = p;
            Pop = null;
            if (p == "gacha" && !(Save.Flag.Get("gacha_tip", 0) != 0 && !double.IsNaN(Save.Flag.Get("gacha_tip", 0))))
            {
                Save.Flag["gacha_tip"] = 1;                     // 뽑기 화면에 한 번 들어가면 말풍선이 사라진다
                Flush();
            }
        }

        /// <summary>큰 버튼 (mainAction): 상세면 들어온 곳으로, 아니면 로비로.</summary>
        public MetaResult Main()
        {
            if (Pop != null) return new MetaResult();
            if (Phase == "detail") SetPhase(DetailBack);
            else if (Phase == "gres") SetPhase("gacha");
            else SetPhase("lobby");
            return new MetaResult();
        }

        // ───── 덱 편성 ─────

        /// <summary>자리를 눌러 뺀다. 마지막 한 명은 빼지 못한다 (D-11, 예외 2).</summary>
        public MetaResult SlotRemove(string id)
        {
            var res = new MetaResult();
            OkReason r = GameRules.DeckRemove(Db, Save, id);
            if (r.Ok) Flush();
            else if (r.Reason == "last") res.Toast = ToastLast;
            return res;
        }

        /// <summary>자리 i를 누른다 (키보드로 누른 것, 끌지 않고 뗀 것).</summary>
        public MetaResult SlotTap(int i)
        {
            if (i < 0 || i >= Save.Deck.Count) return new MetaResult();
            return SlotRemove(Save.Deck[i]);
        }

        /// <summary>가진 캐릭터를 누른다: 덱에 있으면 빼고, 없으면 넣는다 (자리가 차면 알림).</summary>
        public MetaResult RosterTap(string id)
        {
            if (Save.Deck.Contains(id)) return SlotRemove(id);
            var res = new MetaResult();
            OkReason r = GameRules.DeckAdd(Db, Save, id);
            if (!r.Ok)
            {
                if (r.Reason == "full") res.Toast = ToastFull;
                return res;
            }
            Flush();
            return res;
        }

        /// <summary>자리를 끌어 놓는다 (from 자리를 to 자리로).</summary>
        public MetaResult Drag(int from, int to)
        {
            if (GameRules.DeckMove(Db, Save, from, to).Ok) Flush();
            return new MetaResult();
        }

        /// <summary>추천 편성 (D-8).</summary>
        public MetaResult DeckAuto()
        {
            var res = new MetaResult();
            if (GameRules.DeckAuto(Db, Save)) Flush();
            else res.Toast = ToastSameAuto;
            return res;
        }

        /// <summary>추천 순서 (D-6).</summary>
        public MetaResult DeckOrder()
        {
            GameRules.DeckResetOrder(Db, Save);
            Flush();
            return new MetaResult();
        }

        public void SetDeckSort(string v)
        {
            DeckSort = v;
        }

        List<string> Snap(string id)
        {
            var list = new List<string>();
            foreach (string p in RulesDb.Parts)
            {
                string w = GameRules.EquipWorn(Save, id, p);
                EquipItem it = !string.IsNullOrEmpty(w) && Save.Inv.Items.ContainsKey(w) ? Save.Inv.Items[w] : null;
                list.Add(it != null ? it.Id + "+" + JsNum.ToString(it.Enh) : "");
            }
            return list;
        }

        /// <summary>덱 추천 장착 (A-2, A-4): 확인 없이 끼고, 바뀐 카드에 "바뀜"을 2초 띄운다.</summary>
        public MetaResult DeckEquip()
        {
            var res = new MetaResult();
            var before = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string id in Save.Deck) before[id] = Snap(id);
            double cp0 = GameRules.DeckCp(Db, Save);
            OkChanged r = GameRules.RecommendDeckEquip(Db, Save);
            var afterIds = new List<string>();
            var after = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string id in Save.Deck)
            {
                if (!after.ContainsKey(id)) afterIds.Add(id);
                after[id] = Snap(id);
            }
            int cells = 0;
            foreach (string id in afterIds)
            {
                int k = 0;
                List<string> a = after[id], b;
                before.TryGetValue(id, out b);
                for (int i = 0; i < a.Count; i++) if (b == null || a[i] != b[i]) k++;
                if (k > 0)
                {
                    cells += k;
                    res.Changed.Add(id);
                }
            }
            if (cells == 0)
            {
                if (r.Changed.Count > 0) Flush();
                res.Toast = ToastBestEquip;
                return res;
            }
            GameRules.DeckRefresh(Db, Save);
            Flush();
            res.Toast = "장비 " + cells + "칸이 바뀌었어요 · 덱 전투력 " + GameRules.FmtNum(cp0) + " → " + GameRules.FmtNum(GameRules.DeckCp(Db, Save));
            return res;
        }

        // ───── 캐릭터 목록 ─────

        public void SetCharFilter(string f)
        {
            CharFilter = f ?? "";
        }

        public void SetCharSort(string v)
        {
            CharSort = v;
        }

        // ───── 캐릭터 상세 ─────

        /// <summary>상세로 간다 (목록의 칸을 누름: back chars, 덱의 가진 캐릭터를 길게 누름: back deck).</summary>
        public MetaResult OpenDetail(string id, string back)
        {
            DetailId = id;
            DetailBack = back ?? "chars";
            DetailOrder = ListOrder();
            if (DetailOrder.IndexOf(id) < 0) DetailOrder = new List<string>();   // 걸러 보기 밖(덱에서 들어옴)은 넘기지 않는다
            if (Save.NewChars.ContainsKey(id))
            {
                Save.NewChars.Remove(id);
                Flush();
            }
            SetPhase("detail");
            return new MetaResult();
        }

        /// <summary>이전(-1)·다음(+1) 캐릭터 (H-3: 끝이면 돌지 않는다).</summary>
        public MetaResult Step(int d)
        {
            int i = DetailOrder.IndexOf(DetailId);
            if (i < 0 || i + d < 0 || i + d >= DetailOrder.Count) return new MetaResult();
            string nx = DetailOrder[i + d];
            DetailId = nx;
            if (Save.NewChars.ContainsKey(nx))
            {
                Save.NewChars.Remove(nx);
                Flush();
            }
            return new MetaResult();
        }

        MetaResult EnhDone(double steps)
        {
            ContentRules.Bump(Content, Save, "enh", steps);              // 미션과 업적: 강화의 단계 수
            ContentRules.AchAdd(Content, Save, "ach_char_enh_sum", steps);
            GameRules.DeckRefresh(Db, Save);                    // 능력치가 바뀌었으니 추천 순서를 다시 본다 (02 예외 10)
            Flush();
            return new MetaResult { Enhanced = steps };
        }

        /// <summary>강화 (E-1).</summary>
        public MetaResult EnhOne()
        {
            if (GameRules.EnhOnce(Db, Save, DetailId).Ok) return EnhDone(1);
            return new MetaResult();
        }

        /// <summary>일괄 강화: 오를 단계와 드는 골드를 팝업으로 보여 주고 한 번 더 확인받는다 (E-4, pop_enh_confirm).</summary>
        public MetaResult EnhAll()
        {
            EnhBulkPlan p = GameRules.EnhBulkPlanOf(Db, Save, DetailId);
            if (p.Steps < 1) return new MetaResult();
            double acc = GameRules.AccMult(Db, Save);
            EqMultiplier em = GameRules.EqMult(Db, Save, DetailId);
            CharStats a = GameRules.CharStats(Db, DetailId, p.From, acc, em), b = GameRules.CharStats(Db, DetailId, p.To, acc, em);
            var pop = new MetaPop { Kind = "enhAll", Title = "한꺼번에 강화" };
            pop.Lines.Add("+" + JsNum.ToString(p.From) + " → +" + JsNum.ToString(p.To));
            pop.Lines.Add("중복 " + JsNum.ToString(p.Steps) + "개 · " + MetaPop.GoldIcon + " " + GameRules.FmtNum(p.Gold));
            pop.Lines.Add("체력 " + GameRules.FmtNum(a.Hp) + " → " + GameRules.FmtNum(b.Hp) + " · 공격 " + DetailView.Num1(a.Atk) + " → " + DetailView.Num1(b.Atk));
            pop.Buttons.Add(new MetaPopButton { Label = "취소" });
            pop.Buttons.Add(new MetaPopButton { Label = "강화", Main = true, Act = "enhAll" });
            Pop = pop;
            return new MetaResult();
        }

        /// <summary>팝업의 버튼 i를 누른다 (닫고 할 일을 한다).</summary>
        public MetaResult PopPress(int i)
        {
            MetaPop pop = Pop;
            if (pop == null || i < 0 || i >= pop.Buttons.Count || pop.Buttons[i].Disabled) return new MetaResult();
            Pop = null;
            string act = pop.Buttons[i].Act;
            if (act == "enhAll")
            {
                EnhBulkPlan r = GameRules.EnhBulk(Db, Save, DetailId);
                if (r.Ok) return EnhDone(r.Steps);
            }
            return new MetaResult();
        }

        /// <summary>팝업의 큰(main) 버튼 또는 아닌 버튼을 누른다.</summary>
        public MetaResult PopChoose(bool main)
        {
            if (Pop == null) return new MetaResult();
            for (int i = 0; i < Pop.Buttons.Count; i++) if (Pop.Buttons[i].Main == main) return PopPress(i);
            return new MetaResult();
        }

        /// <summary>일괄 장착 (04 A-1, A-3, A-4): 다른 캐릭터가 낀 것은 빼 오지 않는다.</summary>
        public MetaResult EquipRecommend()
        {
            var res = new MetaResult();
            OkChanged r = GameRules.RecommendEquip(Db, Save, DetailId);
            if (r.Changed.Count == 0)
            {
                res.Toast = ToastBestEquip;
                return res;
            }
            GameRules.DeckRefresh(Db, Save);
            Flush();
            var names = new List<string>();
            foreach (string p in r.Changed)
            {
                names.Add(MetaCards.PartName(Cfg, p));
                res.Changed.Add(p);
            }
            res.Toast = string.Join(" · ", names) + " 바뀜";
            return res;
        }

        // ───── 뽑기 ─────

        /// <summary>뽑는다 (HTML <c>doDraw(want)</c>): 결과를 먼저 저장하고 결과 화면으로 (G-5). 뽑기권이 모자라면 아무것도 하지 않는다.</summary>
        public MetaResult Draw(double want, IRandom rand)
        {
            if (GachaBusy) return new MetaResult();
            GachaResult r = GameRules.GachaDraw(Db, Save, want, rand);
            if (!r.Ok) return new MetaResult();
            ContentRules.Bump(Content, Save, "gacha", r.Results.Count);   // 미션과 업적: 뽑은 캐릭터 수
            ContentRules.AchAdd(Content, Save, "ach_gacha", r.Results.Count);
            Flush();
            LastDraw = r.Results;
            SetPhase("gres");
            return new MetaResult();
        }

        /// <summary>1회 뽑기.</summary>
        public MetaResult DrawOne(IRandom rand)
        {
            return Draw(1, rand);
        }

        /// <summary>가진 만큼 뽑기 (최대 draw_max).</summary>
        public MetaResult DrawMany(IRandom rand)
        {
            return Draw(GameRules.DrawCount(Db, Save), rand);
        }

        /// <summary>확률 보기.</summary>
        public MetaResult ShowRates()
        {
            Pop = MetaRates.Pop(this);
            return new MetaResult();
        }

        /// <summary>상세의 [← 뒤로]: 들어온 곳으로.</summary>
        public MetaResult DetailBackPress()
        {
            SetPhase(DetailBack);
            return new MetaResult();
        }
    }
}
