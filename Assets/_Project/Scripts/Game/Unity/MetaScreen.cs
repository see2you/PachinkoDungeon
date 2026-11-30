using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PD.Data;

namespace PD.Game
{
    /// <summary>
    /// 판 사이 화면: 덱 편성(scr_deck), 캐릭터 목록(scr_char_list), 캐릭터 상세와 강화(scr_char_detail) (U4-f2), 뽑기(scr_gacha), 뽑기 결과(scr_gacha_result), 확률 보기 (U4-f3),
    /// 인벤토리(scr_inventory: 장비·상자 탭, 장비 상세, 상자 열기와 결과, 상자 확률, 일괄 판매) (U4-f4a).
    /// 로비 장면 안에서 로비 위를 덮는다 (HTML도 한 페이지에서 phase만 바꾼다). 로비로 돌아가면 덮개를 지우고 로비를 다시 그린다.
    /// 보이는 글과 버튼의 결과는 <see cref="MetaSession"/>, <see cref="DeckView"/>, <see cref="CharsView"/>, <see cref="DetailView"/>(HTML과 같은 결과, 테스트).
    /// 자리와 색은 <c>Art/UI/Styles/meta.uss</c> (HTML 빌드를 390 × 760으로 켜서 잰 값). 로비(LobbyScreen)가 메뉴를 누르면 붙인다.
    /// 끌기: 자리를 누른 채 다른 자리에서 떼면 옮긴다 (HTML은 끄는 동안 자리가 손가락을 따라온다. 여기는 뗀 자리만 본다). 길게 누르기: 0.52초.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MetaScreen : MonoBehaviour
    {
        const double ToastMs = 2200, PressMs = 520, ChgMs = 2000;
        static readonly string[] DeckSorts = { "cp", "grade", "role" };
        static readonly string[] DeckSortNames = { "전투력", "등급", "역할" };
        static readonly string[] CharSorts = { "grade", "enh", "cp", "new" };
        static readonly string[] CharSortNames = { "등급순", "강화순", "전투력순", "새로 얻은 순" };
        static readonly string[] Filters = { "", "guard", "attack", "support" };
        static readonly string[] FilterNames = { "전체", "방어", "공격", "지원" };

        GameSession _s;
        MetaSession _ms;
        ArtCatalog _art;
        Action _onLobby;
        VisualElement _root, _view, _dock, _fire, _popLayer;
        Label _gold, _box, _ticket, _fireSub, _fireLabel, _toast, _ballTxt;
        Button _soundBtn, _speedBtn;
        double _toastUntil = -1, _chgUntil = -1;
        int _dragFrom = -1;
        string _pressId;
        double _pressAt = -1;
        bool _pressFired;
        readonly HashSet<string> _chg = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>틀(frame)에 덮개를 붙이고 phase(deck, chars)를 연다. onLobby: 로비로 돌아갈 때 (로비를 다시 그린다).</summary>
        public void Open(VisualElement frame, GameSession s, ArtCatalog art, string phase, Action onLobby)
        {
            _s = s;
            _art = art;
            _onLobby = onLobby;
            _ms = MetaSession.Of(s);
            _ms.Clock = () => GameApp.NowMs;
            if (_root == null || _root.parent == null) Build(frame);
            _root.EnableInClassList("hidden", false);
            _ms.SetPhase(phase);
            Refresh();
        }

        void Update()
        {
            if (_root == null) return;
            double now = GameApp.NowMs;
            if (_toastUntil >= 0 && now > _toastUntil)
            {
                _toast.EnableInClassList("hidden", true);
                _toastUntil = -1;
            }
            if (_chgUntil >= 0 && now > _chgUntil)
            {
                _chgUntil = -1;
                _chg.Clear();
                if (_ms != null && _ms.Phase != "lobby") Refresh();
            }
            if (_pressId != null && _pressAt >= 0 && now - _pressAt >= PressMs && _ms.Phase == "deck")
            {
                string id = _pressId;
                _pressId = null;
                _pressAt = -1;
                _pressFired = true;
                Do(_ms.OpenDetail(id, "deck"));             // 길게 누르면 캐릭터 상세로
            }
        }

        // ───── 짓기 ─────

        void Build(VisualElement frame)
        {
            _root = MetaUi.Box(frame, "meta", "pd-abs", "pd-meta");
            MetaUi.Box(_root, "lobby-main", "pd-abs");
            _gold = Chip("gold");
            _box = Chip("box");
            _ticket = Chip("ticket");
            _view = new ScrollView();
            _view.name = "meta-view";
            _view.AddToClassList("pd-abs");
            _root.Add(_view);
            MetaUi.Box(_root, "ctrl-line", "pd-abs");

            _fire = MetaUi.Btn(_root, "", OnMain, "pd-abs");
            _fire.name = "fire";
            _fireSub = MetaUi.Text(_fire, "", "pd-disp");
            _fireSub.name = "fire-sub";
            _fireLabel = MetaUi.Text(_fire, "", "pd-disp");
            _fireLabel.name = "fire-label";

            _dock = MetaUi.Box(_root, "meta-dock", "pd-abs");

            _soundBtn = MetaUi.Btn(_root, "", () => { LobbyActions.ToggleSound(_s); Refresh(); }, "pd-abs", "pd-mini");
            _soundBtn.name = "sound-btn";
            _speedBtn = MetaUi.Btn(_root, "", () => { LobbyActions.CycleSpeed(_s); Refresh(); }, "pd-abs", "pd-mini", "pd-disp");
            _speedBtn.name = "speed-btn";
            VisualElement pill = MetaUi.Box(_root, "ball-pill", "pd-abs");
            Paint.Icon(pill, "ball");
            _ballTxt = MetaUi.Text(pill, "", "pd-disp");
            _ballTxt.name = "ball-txt";

            _toast = MetaUi.Text(_root, "", "pd-abs", "hidden");
            _toast.name = "toast";
            _popLayer = MetaUi.Box(_root, "meta-pop", "pd-abs", "hidden");
            _root.RegisterCallback<PointerUpEvent>(delegate { _dragFrom = -1; CancelPress(); });
        }

        Label Chip(string id)
        {
            VisualElement c = MetaUi.Box(_root, "chip-" + id, "pd-abs", "pd-chip");
            Paint.Icon(c, id);
            return MetaUi.Text(c, "", "pd-chip-val");
        }

        // ───── 채우기 ─────

        void Refresh()
        {
            if (_ms.Phase == "lobby")
            {
                Close();
                return;
            }
            LobbyView lv = LobbyView.From(_s);
            SetChip(_gold, lv.Gold, lv.GoldTight);
            SetChip(_box, lv.Box, lv.BoxTight);
            SetChip(_ticket, lv.Ticket, lv.TicketTight);
            _soundBtn.text = lv.SoundText;
            _speedBtn.text = lv.SpeedText;
            _ballTxt.text = lv.SideText;
            string[] main = _ms.MainText();
            _fireLabel.text = main[0];
            _fireSub.text = main[1];
            bool detail = _ms.Phase == "detail", gacha = _ms.Phase == "gacha" || _ms.Phase == "gres", inv = _ms.Phase == "inv";
            _fire.EnableInClassList("hidden", detail || gacha || inv);
            _dock.EnableInClassList("hidden", !detail && !gacha && !inv);
            _view.Clear();
            _dock.Clear();
            if (_ms.Phase == "deck") RenderDeck();
            else if (_ms.Phase == "chars") RenderChars();
            else if (detail) RenderDetail();
            else if (_ms.Phase == "gacha") RenderGacha();
            else if (_ms.Phase == "gres") RenderGres();
            else if (inv) RenderInv();
            RenderPop();
        }

        static void SetChip(Label l, string text, bool tight)
        {
            l.text = text;
            l.EnableInClassList("tight", tight);
        }

        void Close()
        {
            _popLayer.EnableInClassList("hidden", true);
            _root.EnableInClassList("hidden", true);
            if (_onLobby != null) _onLobby();
        }

        Label Title(string text)
        {
            return MetaUi.Text(_view, text, "pd-meta-title", "pd-disp");
        }

        static string CharColor(GameSession s, string id)
        {
            string c;
            return s.View.CharColor.TryGetValue(id, out c) ? c : null;
        }

        VisualElement CpLine(VisualElement parent, CpLineView cp)
        {
            VisualElement row = MetaUi.Box(parent, "", "pd-meta-cp");
            MetaUi.Text(row, "덱 전투력", "pd-cp-k");
            MetaUi.Text(row, cp.Cp, "pd-cp-v", "pd-disp");
            if (cp.Rec != null)
            {
                MetaUi.Text(row, "권장", "pd-cp-k");
                MetaUi.Text(row, cp.Rec, "pd-cp-v", "pd-disp");
                MetaUi.Text(row, cp.BandName, "pd-meta-band", cp.BandId);
            }
            return row;
        }

        // 덱 편성
        void RenderDeck()
        {
            DeckView v = DeckView.From(_ms);
            Title("덱 편성");
            MetaUi.Text(_view, v.Sub, "pd-meta-sub");
            CpLine(_view, v.Cp);
            VisualElement lineup = MetaUi.Box(_view, "", "pd-lineup");
            foreach (DeckSlotView sl in v.Slots)
            {
                int i = sl.Index;
                VisualElement b = MetaUi.Box(lineup, "", "pd-slot", sl.Id != null ? "filled" : "empty");
                MetaUi.Text(b, sl.Pos, "pd-slot-pos");
                if (sl.Id == null)
                {
                    MetaUi.Text(b, "비어 있음", "pd-slot-empty");
                    continue;
                }
                b.style.borderTopColor = Paint.Hex(sl.GradeColor);
                b.style.borderBottomColor = Paint.Hex(sl.GradeColor);
                b.style.borderLeftColor = Paint.Hex(sl.GradeColor);
                b.style.borderRightColor = Paint.Hex(sl.GradeColor);
                if (_dragFrom == i) b.AddToClassList("dragging");
                if (_chg.Contains(sl.Id)) b.AddToClassList("chg");
                MetaUi.Card(b, sl.Card, _art, sl.Name, CharColor(_s, sl.Id));
                MetaUi.Text(b, sl.Name, "pd-slot-nm");
                MetaUi.SkillIcon(b, "큰 스킬", 48f);
                if (_chg.Contains(sl.Id)) MetaUi.Text(b, "바뀜", "pd-chg-tag");
                b.RegisterCallback<PointerDownEvent>(delegate { _dragFrom = i; });
                b.RegisterCallback<PointerUpEvent>(delegate
                {
                    int from = _dragFrom;
                    _dragFrom = -1;
                    if (from < 0) return;
                    Do(from == i ? _ms.SlotTap(i) : _ms.Drag(from, i));   // 같은 자리에서 떼면 뺀다, 다른 자리에서 떼면 옮긴다
                });
            }
            VisualElement rb = MetaUi.Box(_view, "", "pd-rowbtns");
            MetaUi.Btn(rb, "추천 편성", () => Do(_ms.DeckAuto()), "pd-meta-mini");
            Button order = MetaUi.Btn(rb, "추천 순서", () => Do(_ms.DeckOrder()), "pd-meta-mini");
            order.SetEnabled(!v.OrderDisabled);
            Button eq = MetaUi.Btn(rb, "덱 추천 장착", () => DoChg(_ms.DeckEquip()), "pd-meta-mini");
            eq.SetEnabled(!v.EquipDisabled);
            VisualElement srow = MetaUi.Box(_view, "", "pd-sortrow");
            int si = Array.IndexOf(DeckSorts, v.Sort);
            MetaUi.Text(srow, "정렬", "pd-sortlbl");
            MetaUi.Btn(srow, (si >= 0 ? DeckSortNames[si] : v.Sort) + " ▾", () => { _ms.SetDeckSort(DeckSorts[(si + 1) % DeckSorts.Length]); Refresh(); }, "pd-sortsel");
            foreach (CharCardView c in v.Roster)
            {
                string id = c.Id;
                VisualElement row = MetaUi.Box(_view, "", "pd-hero");
                row.style.borderTopColor = Paint.Hex(c.GradeColor);
                row.style.borderBottomColor = Paint.Hex(c.GradeColor);
                row.style.borderLeftColor = Paint.Hex(c.GradeColor);
                row.style.borderRightColor = Paint.Hex(c.GradeColor);
                if (c.Pressed == true) row.AddToClassList("on");
                MetaUi.Card(row, c.Card, _art, c.Name, CharColor(_s, id));
                VisualElement who = MetaUi.Box(row, "", "pd-who");
                who.pickingMode = PickingMode.Ignore;
                VisualElement line1 = MetaUi.Box(who, "", "pd-who-line");
                line1.pickingMode = PickingMode.Ignore;
                MetaUi.Text(line1, c.Name, "pd-who-nm", "pd-disp");
                MetaUi.Text(line1, c.Enh, "pd-who-enh");
                VisualElement grow = MetaUi.Box(line1, "", "pd-grow");
                grow.pickingMode = PickingMode.Ignore;
                Label tag = MetaUi.Text(line1, c.GradeName, "pd-gtag");
                tag.style.backgroundColor = Paint.Hex(c.GradeColor);
                MetaUi.Text(line1, c.RoleName, "pd-who-role");
                VisualElement line2 = MetaUi.Box(who, "", "pd-who-line");
                line2.pickingMode = PickingMode.Ignore;
                MetaUi.Text(line2, c.Stat, "pd-who-stat");
                VisualElement grow2 = MetaUi.Box(line2, "", "pd-grow");
                grow2.pickingMode = PickingMode.Ignore;
                if (c.Badge != null) MetaUi.Text(line2, c.Badge, "pd-badge2", c.Badge == "덱" ? "deck" : "new");
                row.RegisterCallback<PointerDownEvent>(delegate { _pressFired = false; _pressId = id; _pressAt = GameApp.NowMs; });
                row.RegisterCallback<PointerCancelEvent>(delegate { CancelPress(); });
                row.RegisterCallback<PointerUpEvent>(delegate
                {
                    bool fired = _pressFired;
                    CancelPress();
                    _pressFired = false;
                    if (fired) return;
                    Do(_ms.RosterTap(id));
                });
            }
        }

        void CancelPress()
        {
            _pressId = null;
            _pressAt = -1;
        }

        // 캐릭터 목록
        void RenderChars()
        {
            CharsView v = CharsView.From(_ms);
            Title("캐릭터");
            VisualElement bar = MetaUi.Box(_view, "", "pd-charbar");
            for (int k = 0; k < Filters.Length; k++)
            {
                string f = Filters[k];
                Button b = MetaUi.Btn(bar, FilterNames[k], () => { _ms.SetCharFilter(f); Refresh(); }, "pd-fpill");
                b.EnableInClassList("on", v.Filter == f);
            }
            MetaUi.Box(bar, "", "pd-grow");
            int si = Array.IndexOf(CharSorts, v.Sort);
            MetaUi.Btn(bar, (si >= 0 ? CharSortNames[si] : v.Sort) + " ▾", () => { _ms.SetCharSort(CharSorts[(si + 1) % CharSorts.Length]); Refresh(); }, "pd-sortsel");
            MetaUi.Text(_view, v.Count, "pd-meta-sub");
            VisualElement grid = MetaUi.Box(_view, "", "pd-cgrid");
            foreach (CharCellView c in v.Cells)
            {
                string id = c.Id;
                Button cell = MetaUi.Btn(grid, "", () => Do(_ms.OpenDetail(id, "chars")), "pd-ccell");
                MetaUi.Card(cell, c.Card, _art, c.Name, CharColor(_s, id));
                VisualElement tags = MetaUi.Box(cell, "", "pd-ctags");
                tags.pickingMode = PickingMode.Ignore;
                if (c.New) MetaUi.Text(tags, "새로", "pd-ctag", "new");
                if (c.Up) MetaUi.Text(tags, "▲ 강화", "pd-ctag", "up");
                if (c.Seat > 0) MetaUi.Text(tags, "덱 " + c.Seat, "pd-ctag", "deck");
                MetaUi.Text(cell, c.Name, "pd-ccell-nm");
                MetaUi.Text(cell, c.RoleName, "pd-ccell-rl");
            }
            if (v.Unknown > 0)
            {
                MetaUi.Text(_view, "아직 못 만난 동료", "pd-meta-h3", "pd-disp");
                VisualElement unk = MetaUi.Box(_view, "", "pd-cgrid");
                for (int i = 0; i < v.Unknown; i++)
                {
                    VisualElement cell = MetaUi.Box(unk, "", "pd-ccell", "unk");
                    VisualElement q = MetaUi.Box(cell, "", "pd-gc", "m", "unk");
                    MetaUi.Text(q, "?", "pd-gface-glyph", "pd-disp");
                    MetaUi.Text(cell, "???", "pd-ccell-nm");
                }
            }
        }

        // 캐릭터 상세
        void RenderDetail()
        {
            DetailView v = DetailView.From(_ms);
            Color gcol = Paint.Hex(v.GradeColor);
            VisualElement top = MetaUi.Box(_view, "", "pd-detail-top");
            top.style.borderTopColor = gcol;
            top.style.borderBottomColor = gcol;
            top.style.borderLeftColor = gcol;
            top.style.borderRightColor = gcol;
            Texture2D tex = _art != null ? _art.Character(v.Id) : null;
            if (tex != null)
            {
                var img = new Image();
                img.image = tex;
                img.scaleMode = ScaleMode.ScaleToFit;
                img.pickingMode = PickingMode.Ignore;
                img.AddToClassList("pd-detail-spr");
                top.Add(img);
            }
            else
            {
                VisualElement ph = MetaUi.Box(top, "", "pd-detail-ph");
                ph.style.backgroundColor = Paint.Hex(CharColor(_s, v.Id) ?? "#596080");
                MetaUi.Text(ph, v.Name.Length > 0 ? v.Name.Substring(0, 1) : "?", "pd-gface-glyph", "pd-disp");
            }
            VisualElement id = MetaUi.Box(top, "", "pd-detail-id");
            MetaUi.Text(id, v.Name, "pd-detail-name", "pd-disp");
            VisualElement tags = MetaUi.Box(id, "", "pd-who-line");
            Label gt = MetaUi.Text(tags, v.GradeName, "pd-gtag");
            gt.style.backgroundColor = gcol;
            VisualElement gems = MetaUi.Box(tags, "", "pd-dgems");
            for (int i = 0; i < v.Gems; i++) MetaUi.Box(gems, "", "pd-gem").style.backgroundColor = gcol;
            MetaUi.Text(tags, v.Trait, "pd-detail-trait");
            MetaUi.Text(tags, v.Enh, "pd-detail-enh", v.EnhMax ? "max" : "plain", "pd-disp");
            if (!v.PrevHidden) MetaUi.Btn(top, "◀", () => Do(_ms.Step(-1)), "pd-detnav", "prev");
            if (!v.NextHidden) MetaUi.Btn(top, "▶", () => Do(_ms.Step(1)), "pd-detnav", "next");

            VisualElement stats = MetaUi.Box(_view, "", "pd-stats");
            foreach (StatRowView r in v.Stats)
            {
                VisualElement row = MetaUi.Box(stats, "", "pd-srow");
                MetaUi.Text(row, r.Label, "pd-srow-dt");
                VisualElement dd = MetaUi.Box(row, "", "pd-srow-dd");
                MetaUi.Text(dd, r.Now, "pd-srow-now");
                if (r.Next != null) MetaUi.Text(dd, "→ " + r.Next, "pd-srow-next");
                if (r.Equip != null) MetaUi.Text(row, r.Equip, "pd-srow-eq");
            }
            VisualElement eqrow = MetaUi.Box(_view, "", "pd-eqrow");
            foreach (EquipCellView e in v.Equip)
            {
                string part = e.Part;
                Button cell = MetaUi.Btn(eqrow, "", () => Do(_ms.EquipCell(part)), "pd-eqcell");
                if (_chg.Contains(e.Part)) cell.AddToClassList("chg");
                MetaUi.EquipIcon(cell, e);
                if (e.Better) MetaUi.Text(cell, "▲", "pd-better");
                MetaUi.Text(cell, e.PartName, "pd-eqcell-lbl");
            }
            VisualElement skills = MetaUi.Box(_view, "", "pd-skills");
            foreach (SkillLineView k in v.Skills)
            {
                VisualElement li = MetaUi.Box(skills, "", "pd-skill", k.Wait ? "wait" : "have");
                MetaUi.SkillIcon(li, k.KindName, 27f);
                VisualElement body = MetaUi.Box(li, "", "pd-skill-body");
                VisualElement l1 = MetaUi.Box(body, "", "pd-who-line");
                MetaUi.Text(l1, k.KindName, "pd-skill-kind");
                if (k.Wait) MetaUi.Text(l1, "스킬 설계서가 오면 붙습니다", "pd-skill-small");
                else
                {
                    MetaUi.Text(l1, k.Name, "pd-skill-name");
                    if (k.Cool != null) MetaUi.Text(l1, k.Cool, "pd-skill-small");
                    MetaUi.Text(body, k.Desc, "pd-skill-desc");
                }
            }
            VisualElement enh = MetaUi.Box(_view, "", "pd-enhbox");
            VisualElement el = MetaUi.Box(enh, "", "pd-who-line");
            MetaUi.Text(el, v.Dupe, "pd-enh-dupe");
            MetaUi.Box(el, "", "pd-grow");
            if (v.Msg.Length > 0) MetaUi.Text(el, v.Msg, "pd-enh-msg");
            if (v.GoGacha) MetaUi.Btn(el, "뽑기", () => { _ms.SetPhase("gacha"); Refresh(); }, "pd-enhgo");
            if (!v.MaxHidden)
            {
                VisualElement mx = MetaUi.Box(enh, "", "pd-enhmax");
                MetaUi.Text(mx, "♛ 최대 +99", "pd-enhmax-b", "pd-disp");
                MetaUi.Text(mx, "이제 같은 동료는 교환 티켓이 돼요", "pd-enhmax-s");
            }

            // 아래 고정 줄: ← 뒤로, ⌂ 로비, 일괄 장착, 일괄 강화, 강화
            MetaUi.Btn(_dock, "← 뒤로", () => Do(_ms.DetailBackPress()), "pd-dock-nav", "back");
            MetaUi.Btn(_dock, "⌂ 로비", () => { _ms.SetPhase("lobby"); Refresh(); }, "pd-dock-nav", "lobby");
            MetaUi.Btn(_dock, "일괄 장착", () => DoChg(_ms.EquipRecommend()), "pd-dock-act", "eqrec");
            if (!v.AllHidden)
            {
                Button all = MetaUi.Btn(_dock, "", () => Do(_ms.EnhAll()), "pd-dock-act", "enhall");
                MetaUi.Text(all, "일괄 강화", "pd-dock-b", "pd-disp");
                MetaUi.Text(all, v.AllTo != null ? v.AllTo + " · " + v.AllGold : "되는 단계 없음", "pd-dock-s");
                all.SetEnabled(!v.AllDisabled);
            }
            if (!v.OneHidden)
            {
                Button one = MetaUi.Btn(_dock, "", () => Do(_ms.EnhOne()), "pd-dock-act", "enhone");
                MetaUi.Text(one, "강화", "pd-dock-b", "pd-disp");
                VisualElement sl = MetaUi.Box(one, "", "pd-dock-cost");
                sl.pickingMode = PickingMode.Ignore;
                Paint.Icon(sl, "gold").pickingMode = PickingMode.Ignore;
                MetaUi.Text(sl, v.OneCost + " · 중복 1", "pd-dock-s");
                one.SetEnabled(!v.OneDisabled);
            }
        }

        // 뽑기
        void RenderGacha()
        {
            GachaView v = GachaView.From(_ms);
            Title("뽑기");
            VisualElement have = MetaUi.Box(_view, "", "pd-gacha-have");
            VisualElement t = MetaUi.Box(have, "", "pd-have");
            Paint.Icon(t, "ticket");
            MetaUi.Text(t, "뽑기권", "pd-have-k");
            MetaUi.Text(t, v.Ticket, "pd-have-v", "pd-disp");
            VisualElement x = MetaUi.Box(have, "", "pd-have");
            Paint.Icon(x, "ticket").AddToClassList("xticket");
            MetaUi.Text(x, "교환 티켓", "pd-have-k");
            MetaUi.Text(x, v.Xticket, "pd-have-v", "pd-disp");
            MetaUi.Box(have, "", "pd-grow");
            MetaUi.Btn(have, "확률 보기", () => Do(_ms.ShowRates()), "pd-meta-mini");
            if (v.Msg.Length > 0) MetaUi.Text(_view, v.Msg, "pd-gacha-msg");
            MetaUi.Text(_view, "나오는 캐릭터", "pd-meta-h3", "pd-disp");
            foreach (PoolRowView r in v.Pool)
            {
                VisualElement row = MetaUi.Box(_view, "", "pd-poolrow");
                Label tag = MetaUi.Text(row, r.GradeName, "pd-gtag", "pd-pool-tag");
                tag.style.backgroundColor = Paint.Hex(r.GradeColor);
                VisualElement faces = MetaUi.Box(row, "", "pd-poolfaces");
                foreach (PoolCharView c in r.Chars)
                {
                    VisualElement slot = MetaUi.Box(faces, "", "pd-pslot", c.NotYet ? "notyet" : "have");
                    MetaUi.Card(slot, c.Card, _art, c.Name, CharColor(_s, c.Id));
                }
            }
            DrawBar(v.Draw);
        }

        void RenderGres()
        {
            GresView v = GresView.From(_ms);
            Label title = Title(v.Title);
            title.style.color = Paint.Hex(v.TopColor);
            VisualElement grid = MetaUi.Box(_view, "", "pd-gres");
            foreach (GresCardView c in v.Cards)
            {
                VisualElement li = MetaUi.Box(grid, "", "pd-gres-li", c.Kind);
                MetaUi.Card(li, c.Card, _art, c.Name, CharColor(_s, c.Id), 59.6f, 79.5f);
                MetaUi.Text(li, c.Name, "pd-gres-name");
                MetaUi.Text(li, c.Tag, "pd-gres-kind", c.Kind);
            }
            MetaUi.Btn(_view, "덱 편성으로", () => { _ms.SetPhase("deck"); Refresh(); }, "pd-gres-deck", "pd-disp");
            DrawBar(v.Draw);
        }

        /// <summary>뽑기와 결과의 아래 줄: ← 뒤로, ⌂ 로비, [한 번에 1회], [한 번에 N회 뽑기] (버튼 안에 드는 뽑기권).</summary>
        void DrawBar(DrawControlsView d)
        {
            MetaUi.Btn(_dock, "← 뒤로", () => Do(_ms.Main()), "pd-dock-nav", "gback");
            MetaUi.Btn(_dock, "⌂ 로비", () => { _ms.SetPhase("lobby"); Refresh(); }, "pd-dock-nav", "globby");
            Button one = MetaUi.Btn(_dock, "", () => Do(_ms.DrawOne(_s.Rand)), "pd-draw", "one");
            MetaUi.Text(one, "한 번에", "pd-draw-s");
            MetaUi.Text(one, "1회", "pd-draw-b", "pd-disp");
            DrawCost(one, "1");
            one.SetEnabled(!d.OneDisabled);
            Button many = MetaUi.Btn(_dock, "", () => Do(_ms.DrawMany(_s.Rand)), "pd-draw", "many");
            MetaUi.Text(many, "한 번에", "pd-draw-s");
            MetaUi.Text(many, d.ManyText, "pd-draw-b", "pd-disp");
            DrawCost(many, d.ManyCost);
            many.SetEnabled(!d.ManyDisabled);
        }

        static void DrawCost(VisualElement parent, string n)
        {
            VisualElement c = MetaUi.Box(parent, "", "pd-draw-cost");
            c.pickingMode = PickingMode.Ignore;
            Paint.Icon(c, "ticket").pickingMode = PickingMode.Ignore;
            MetaUi.Text(c, n, "pd-draw-n");
        }

        // 인벤토리
        static readonly string[] InvSorts = { "grade", "part", "enh", "got" };
        static readonly string[] InvSortNames = { "등급", "파츠", "강화 단계", "얻은 순" };
        static readonly string[] AutoSellNames = { "꺼짐", "일반 이하", "고급 이하", "희귀 이하", "영웅 이하", "전설 이하" };

        void RenderInv()
        {
            InvView v = InvView.From(_ms);
            Title("인벤토리");
            VisualElement tabs = MetaUi.Box(_view, "", "pd-invtabs");
            MetaUi.Btn(tabs, "장비", () => { _ms.SetInvTab("equip"); Refresh(); }, "pd-invtab").EnableInClassList("on", v.Tab == "equip");
            MetaUi.Btn(tabs, "상자" + (v.TabBoxN.Length > 0 ? " " + v.TabBoxN : ""), () => { _ms.SetInvTab("box"); Refresh(); }, "pd-invtab").EnableInClassList("on", v.Tab == "box");
            if (v.Tab == "equip")
            {
                VisualElement row = MetaUi.Box(_view, "", "pd-sortrow");
                MetaUi.Text(row, v.Count, "pd-meta-sub");
                MetaUi.Box(row, "", "pd-grow");
                int si = Array.IndexOf(InvSorts, v.Sort);
                MetaUi.Btn(row, "정렬 " + (si >= 0 ? InvSortNames[si] : v.Sort) + " ▾", () => { _ms.SetInvSort(InvSorts[(si + 1) % InvSorts.Length]); Refresh(); }, "pd-sortsel");
                VisualElement chips = MetaUi.Box(_view, "", "pd-chips");
                foreach (string pt in new[] { "helm", "armor", "boots", "weapon" })
                {
                    string part = pt;
                    MetaUi.Btn(chips, MetaCards.PartName(_ms.Cfg, pt), () => { _ms.ToggleInvPart(part); Refresh(); }, "pd-chipbtn").EnableInClassList("on", v.FilterParts.Contains(pt));
                }
                for (int g = 1; g <= 6; g++)
                {
                    double grade = g;
                    GradeLook gl = _ms.Cfg.GradeOf(g);
                    Button b = MetaUi.Btn(chips, gl != null ? gl.Name : g.ToString(), () => { _ms.ToggleInvGrade(grade); Refresh(); }, "pd-chipbtn");
                    b.EnableInClassList("on", v.FilterGrades.Contains(g));
                }
                VisualElement grid = MetaUi.Box(_view, "", "pd-eqgrid");
                foreach (InvSlotView x in v.Slots)
                {
                    string key = x.Key;
                    Button b = MetaUi.Btn(grid, "", () => Do(_ms.InvSlot(key)), "pd-eqslot");
                    Color col = Paint.Hex(x.GradeColor);
                    b.style.borderTopColor = col;
                    b.style.borderBottomColor = col;
                    b.style.borderLeftColor = col;
                    b.style.borderRightColor = col;
                    MetaUi.EquipIcon(b, new EquipCellView { Part = x.Part, PartName = MetaCards.PartName(_ms.Cfg, x.Part), GradeColor = x.GradeColor, Gems = 0, Shape = x.Shape });
                    MetaUi.Text(b, x.Name, "pd-eqslot-name");
                    if (x.Count != null) MetaUi.Text(b, x.Count, "pd-eqslot-cnt", "pd-disp");
                    if (x.By != null) MetaUi.Face(MetaUi.Box(b, "", "pd-wface"), _art, x.By, _ms.NameOf(x.By), CharColor(_s, x.By), 20f, 20f);
                    if (x.Lock) MetaUi.Text(b, "잠금", "pd-eqslot-lock");
                    if (x.Fresh) MetaUi.Text(b, "새", "pd-eqslot-new");
                }
                if (v.Empty != null) MetaUi.Text(_view, v.Empty, "pd-gacha-msg");
                InvDock("일괄 판매", () => Do(_ms.OpenBulkSell()), false, "bulk");
            }
            else
            {
                foreach (BoxRowView r in v.Boxes)
                {
                    VisualElement row = MetaUi.Box(_view, "", "pd-boxrow", r.N != 0 ? "full" : "empty");
                    Paint.Icon(row, "box");
                    VisualElement nm = MetaUi.Box(row, "", "pd-bname");
                    MetaUi.Text(nm, r.Name, "pd-bname-b", "pd-disp");
                    MetaUi.Text(nm, r.Count, "pd-bname-s");
                    MetaUi.Box(row, "", "pd-grow");
                    for (int i = 0; i < 3; i++)
                    {
                        string bx = r.Box, n = r.Ns[i];
                        Button b = MetaUi.Btn(row, r.Labels[i], () => Do(_ms.OpenBox(bx, n, _s.Rand)), "pd-meta-mini", "pd-boxbtn");
                        b.SetEnabled(r.N != 0);
                    }
                }
                if (v.BoxNote.Length > 0) MetaUi.Text(_view, v.BoxNote, "pd-gacha-msg");
                VisualElement rb = MetaUi.Box(_view, "", "pd-rowbtns");
                MetaUi.Btn(rb, "확률 보기", () => Do(_ms.ShowBoxRates()), "pd-meta-mini");
                VisualElement auto = MetaUi.Box(_view, "", "pd-sortrow");
                MetaUi.Text(auto, "자동 판매", "pd-sortlbl");
                double cur = PD.Core.JsNum.Parse(v.AutoSell);
                int ai = cur >= 0 && cur < AutoSellNames.Length ? (int)cur : 0;
                MetaUi.Btn(auto, AutoSellNames[ai] + " ▾", () => Do(_ms.SetAutoSell((ai + 1) % AutoSellNames.Length)), "pd-sortsel");
                MetaUi.Text(_view, "자동 판매를 켜면 상자를 열 때 고른 등급 이하의 장비를 넣지 않고 바로 팝니다. 잠근 종류는 팔지 않습니다.", "pd-gacha-msg");
                InvDock("일괄 개봉", () => Do(_ms.OpenBox("all", "all", _s.Rand)), v.OpenAllDisabled, "openall");
            }
        }

        /// <summary>인벤토리의 아래 줄: ← 뒤로, ⌂ 로비, [일괄 판매] 또는 [일괄 개봉].</summary>
        void InvDock(string label, Action act, bool disabled, string cls)
        {
            MetaUi.Btn(_dock, "← 뒤로", () => Do(_ms.Main()), "pd-dock-nav", "gback");
            MetaUi.Btn(_dock, "⌂ 로비", () => { _ms.SetPhase("lobby"); Refresh(); }, "pd-dock-nav", "globby");
            Button b = MetaUi.Btn(_dock, label, act, "pd-invact", cls, "pd-disp");
            b.SetEnabled(!disabled);
        }

        // 팝업
        void RenderPop()
        {
            MetaPop p = _ms.Pop;
            _popLayer.Clear();
            _popLayer.EnableInClassList("hidden", p == null);
            if (p == null) return;
            VisualElement box = MetaUi.Box(_popLayer, "", "pd-pop");
            MetaUi.Text(box, p.Title, "pd-pop-title", "pd-disp");
            int ti = 0;
            bool first = true;
            foreach (string line in p.Lines)
            {
                if (first && p.Head != null)
                {
                    first = false;                                  // 장비 머리 (아이콘, 이름, 작은 글)
                    VisualElement head = MetaUi.Box(box, "", "pd-eqhead");
                    MetaUi.EquipIcon(head, p.Head.Icon);
                    VisualElement hx = MetaUi.Box(head, "", "pd-eqhead-tx");
                    MetaUi.Text(hx, p.Head.Name, "pd-eqhead-name", "pd-disp");
                    MetaUi.Text(hx, p.Head.Small, "pd-eqhead-small");
                    if (p.Head.Who != null) MetaUi.Text(hx, p.Head.Who, "pd-eqhead-small");
                    continue;
                }
                first = false;
                if (p.Chips.Count > 0 && (line.StartsWith(p.Chips[0].Label, StringComparison.Ordinal) || (p.Chips.Count > 6 && line.StartsWith(p.Chips[6].Label, StringComparison.Ordinal))))
                {
                    bool grades = line.StartsWith(p.Chips[0].Label, StringComparison.Ordinal);
                    VisualElement chips = MetaUi.Box(box, "", "pd-chips");
                    foreach (MetaChip c in p.Chips)
                    {
                        if ((c.Key[0] == 'g') != grades) continue;
                        string key = c.Key;
                        Button cb = MetaUi.Btn(chips, c.Label, () => Do(_ms.PopChip(key)), "pd-chipbtn");
                        cb.EnableInClassList("on", c.On);
                    }
                    continue;
                }
                if (p.Stepper != null && line == "－" + p.Stepper + "＋전부")
                {
                    VisualElement stp = MetaUi.Box(box, "", "pd-stepper");
                    MetaUi.Btn(stp, "－", () => Do(_ms.PopStep("-1")), "pd-meta-mini");
                    MetaUi.Text(stp, p.Stepper, "pd-step-k", "pd-disp");
                    MetaUi.Btn(stp, "＋", () => Do(_ms.PopStep("1")), "pd-meta-mini");
                    MetaUi.Btn(stp, "전부", () => Do(_ms.PopStep("all")), "pd-meta-mini");
                    continue;
                }
                if (line == MetaPop.TableMark && p.Options.Count > 0)
                {
                    var olist = new ScrollView();                   // 장비 고르기의 줄
                    olist.AddToClassList("pd-eqpick");
                    box.Add(olist);
                    foreach (EquipOptView o in p.Options)
                    {
                        string key = o.Key;
                        Button ob = MetaUi.Btn(olist, "", () => Do(_ms.PopOption(key)), "pd-eqopt");
                        ob.EnableInClassList("cur", o.Cur);
                        ob.EnableInClassList("sel", o.Sel);
                        if (o.WornColor != null)
                        {
                            Color wc = Paint.Hex(o.WornColor);
                            ob.style.borderLeftColor = wc;
                            ob.style.borderRightColor = wc;
                            ob.style.borderTopColor = wc;
                            ob.style.borderBottomColor = wc;
                        }
                        MetaUi.EquipIcon(ob, o.Icon);
                        VisualElement tx = MetaUi.Box(ob, "", "pd-eqtx");
                        tx.pickingMode = PickingMode.Ignore;
                        MetaUi.Text(tx, o.Name, "pd-eqtx-b");
                        MetaUi.Text(tx, o.Line, "pd-eqtx-s");
                        if (o.Owner != null) MetaUi.Text(tx, o.Owner, "pd-eqtx-owner");
                        MetaUi.Text(ob, o.Diff, "pd-eqdf", o.DiffKind);
                    }
                    continue;
                }
                if (p.EnhBtns.Count > 0 && line == p.Lines[p.Lines.Count - 1])
                {
                    VisualElement eb = MetaUi.Box(box, "", "pd-eqenh");    // 한꺼번에 강화 · 강화 (또는 최대 단계예요)
                    foreach (EnhBtnView b in p.EnhBtns)
                    {
                        string t = b.Times;
                        Button bb = MetaUi.Btn(eb, "", () => Do(_ms.PopEnh(t)), "pd-pop-btn", "pd-eqenh-btn");
                        bb.EnableInClassList("main", b.Main);
                        MetaUi.Text(bb, b.Label, "pd-dock-b", "pd-disp");
                        if (b.Small != null) MetaUi.Text(bb, b.Small, "pd-dock-s");
                        bb.SetEnabled(!b.Disabled);
                    }
                    continue;
                }
                if (line == MetaPop.TableMark)
                {
                    List<MetaPopRow> rows = p.Tables.Count > 0 ? p.Tables[ti++] : p.Table;
                    var table = new ScrollView();
                    table.AddToClassList("pd-pop-table");
                    box.Add(table);
                    foreach (MetaPopRow r in rows)
                    {
                        VisualElement tr = MetaUi.Box(table, "", "pd-pop-tr", r.GradeRow ? "grade" : "char");
                        if (r.Part != null) MetaUi.EquipIcon(tr, new EquipCellView { Part = r.Part, PartName = MetaCards.PartName(_ms.Cfg, r.Part), GradeColor = r.Color, Shape = r.Shape });
                        Label th = MetaUi.Text(tr, r.Label, r.GradeRow ? "pd-gtag" : "pd-pop-th", r.Dim ? "dim" : "plain");
                        if (r.GradeRow) th.style.backgroundColor = Paint.Hex(r.Color);
                        if (r.Sub != null) MetaUi.Text(tr, r.Sub, "pd-pop-sub");
                        MetaUi.Box(tr, "", "pd-grow");
                        MetaUi.Text(tr, r.Value, "pd-pop-td");
                    }
                    continue;
                }
                VisualElement row = MetaUi.Box(box, "", "pd-pop-line");
                int at = line.IndexOf(MetaPop.GoldIcon, StringComparison.Ordinal);
                if (at < 0)
                {
                    MetaUi.Text(row, line, "pd-pop-txt");
                    continue;
                }
                MetaUi.Text(row, line.Substring(0, at), "pd-pop-txt");
                Paint.Icon(row, "gold");
                MetaUi.Text(row, line.Substring(at + MetaPop.GoldIcon.Length), "pd-pop-txt");
            }
            VisualElement btns = MetaUi.Box(box, "", "pd-pop-btns");
            for (int i = 0; i < p.Buttons.Count; i++)
            {
                int k = i;
                Button b = MetaUi.Btn(btns, p.Buttons[i].Label, () => Do(_ms.PopPress(k)), "pd-pop-btn");
                if (p.Buttons[i].Main) b.AddToClassList("main");
                b.SetEnabled(!p.Buttons[i].Disabled);
            }
        }

        // ───── 버튼 ─────

        void OnMain()
        {
            Do(_ms.Main());
        }

        void Do(MetaResult r)
        {
            Toast(r.Toast);
            Refresh();
        }

        void DoChg(MetaResult r)
        {
            _chg.Clear();
            foreach (string c in r.Changed) _chg.Add(c);
            if (_chg.Count > 0) _chgUntil = GameApp.NowMs + ChgMs;
            Do(r);
        }

        void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toast.text = text;
            _toast.EnableInClassList("hidden", false);
            _toastUntil = GameApp.NowMs + ToastMs;
        }
    }
}
