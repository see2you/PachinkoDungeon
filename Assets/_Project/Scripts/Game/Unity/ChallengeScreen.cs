using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 도전 화면·반복 던전·끝없는 탑 (U5-c1): 로비 위에 덮는 판 (HTML의 viewChallenge, viewRd, viewTower와 큰 버튼).
    /// 보이는 글과 단추의 일은 <see cref="ChallengeView"/>(테스트), 모양은 <c>content.uss</c>의 #ch-…(index.html의 .chcard, .rdparts, .rdtiers, .rdsel, .towerfloor 값).
    /// 카드의 그림(sprites/challenge/card_*.webp)은 아직 가져오지 않아 빈 자리. 출격·도전(던전에 들어가기)은 U5-c2.
    /// </summary>
    public sealed class ChallengeScreen
    {
        readonly ChallengeView _v;
        readonly VisualElement _root, _head, _body;
        readonly Label _title, _right, _mainLabel, _mainSub;
        readonly Button _back;

        public ChallengeScreen(VisualElement frame, ChallengeView v)
        {
            _v = v;
            _root = Box(frame, "ch-screen", "pd-abs", "hidden");
            _head = Box(_root, "ch-head");
            _back = new Button(delegate { _v.SetPhase("challenge"); });
            _back.name = "ch-back";
            _back.text = "← 도전";
            _back.AddToClassList("cc-mini");
            _head.Add(_back);
            _title = Text(_head, "", "ch-title", "pd-disp");
            _right = Text(_head, "", "ch-right");
            var scroll = new ScrollView();
            scroll.name = "ch-body";
            _root.Add(scroll);
            _body = scroll;
            var main = new Button(delegate { _v.Back(); });
            main.name = "ch-main";
            main.text = "";
            main.AddToClassList("pd-disp");
            _mainSub = Text(main, "", "ch-main-sub");
            _mainLabel = Text(main, "", "ch-main-label");
            _root.Add(main);
        }

        public bool Visible { get; private set; }

        /// <summary>화면이 바뀜 (<see cref="ChallengeView.OnPhase"/>): lobby면 닫는다.</summary>
        public void OnPhase(string p)
        {
            Visible = p == "challenge" || p == "rd" || p == "tower";
            _root.EnableInClassList("hidden", !Visible);
        }

        /// <summary>그린 뒤 (<see cref="ChallengeView.Dom"/>가 끝난 때) 판을 다시 짓는다.</summary>
        public void Redraw()
        {
            if (!Visible) return;
            _body.Clear();
            string[] main = _v.MainLabel();
            _mainLabel.text = main[0];
            _mainSub.text = main[1];
            switch (_v.Phase)
            {
                case "rd": Rd(); break;
                case "tower": Tower(); break;
                default: Cards(); break;
            }
        }

        static VisualElement Box(VisualElement parent, string name, params string[] classes)
        {
            var v = new VisualElement();
            if (!string.IsNullOrEmpty(name)) v.name = name;
            foreach (string c in classes) v.AddToClassList(c);
            parent.Add(v);
            return v;
        }

        static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var l = new Label(text);
            foreach (string c in classes) l.AddToClassList(c);
            l.pickingMode = PickingMode.Ignore;
            parent.Add(l);
            return l;
        }

        static Button Btn(VisualElement parent, string text, Action fn, params string[] classes)
        {
            var b = new Button(fn);
            b.text = text;
            foreach (string c in classes) b.AddToClassList(c);
            parent.Add(b);
            return b;
        }

        void Cards()
        {
            _back.EnableInClassList("hidden", true);
            _title.text = "도전";
            _right.text = "";
            foreach (ChallengeCard c in _v.Cards)
            {
                string id = c.Id;
                Button b = Btn(_body, "", delegate { _v.Card(id); }, "ch-card");
                if (c.Locked) b.AddToClassList("locked");
                Box(b, "", "ch-card-img").pickingMode = PickingMode.Ignore;
                VisualElement col = Box(b, "", "ch-card-text");
                col.pickingMode = PickingMode.Ignore;
                Text(col, c.Name, "ch-card-name", "pd-disp");
                Text(col, c.Desc, "ch-card-desc");
                Text(col, c.Tag, "ch-card-tag");
                if (c.Dot) Box(b, "", "cc-dot", "cc-dot-icon").pickingMode = PickingMode.Ignore;
            }
        }

        void Sel(string first)
        {
            VisualElement sel = Box(_body, "", "ch-sel");
            VisualElement cp = Box(sel, "", "ch-sel-cp");
            Text(cp, "권장 " + _v.RecText, "ch-sel-txt");
            Text(cp, "내 덱 " + _v.MyCpText, "ch-sel-txt");
            Label band = Text(cp, _v.BandName ?? "", "ch-band");
            if (!string.IsNullOrEmpty(_v.BandId)) band.AddToClassList("band-" + _v.BandId);
            Text(sel, first, "ch-sel-txt");
        }

        void Rd()
        {
            _back.EnableInClassList("hidden", false);
            _title.text = _v.RdTitle;
            _right.text = _v.RdLeft;
            if (_v.RdEquip)
            {
                VisualElement parts = Box(_body, "", "ch-parts");
                foreach (string p in PD.Core.Rules.RulesDb.Parts)
                {
                    string pp = p;
                    Button b = Btn(parts, ResultView.DefaultPartName[p], delegate { _v.Part(pp); }, "ch-part");
                    if (_v.RdPart == p) b.AddToClassList("on");
                }
            }
            var list = new ScrollView();
            list.AddToClassList("ch-tiers");
            _body.Add(list);
            foreach (RdTierItem t in _v.Tiers)
            {
                double tier = t.Tier;
                Button b = Btn(list, "", delegate { _v.Tier(tier); }, "ch-tier");
                if (t.Lock) b.AddToClassList("lock");
                if (t.Sel) b.AddToClassList("sel");
                b.SetEnabled(!t.Lock);
                Text(b, t.Text, "ch-tier-txt");
                Text(b, t.Small, "ch-tier-small");
            }
            Sel("보상: " + _v.RewardText);
            Text(_body.Q(null, "ch-sel"), "방 셋: " + _v.RoomsText, "ch-sel-txt");
            VisualElement row = Box(_body, "", "ch-row");
            Button sweep = Btn(row, "소탕\n" + _v.RdSweepSub, delegate { _v.Sweep(false); }, "cc-pop-btn", "ch-grow");
            sweep.SetEnabled(!_v.RdSweepOff);
            Button go = Btn(row, "출격\n" + _v.RdGoSub, delegate { _v.RdGo(); }, "cc-pop-btn", "main", "ch-grow");
            go.SetEnabled(!_v.RdGoOff);
            VisualElement row2 = Box(_body, "", "ch-row");
            Btn(row2, "모두 소탕", delegate { _v.Sweep(true); }, "cc-mini").SetEnabled(!_v.RdSweepOff);
            Text(_body, _v.RdNote, "cc-note");
        }

        void Tower()
        {
            _back.EnableInClassList("hidden", false);
            _title.text = "끝없는 탑";
            _right.text = _v.TowerBest;
            VisualElement floor = Box(_body, "", "ch-floor");
            if (_v.TowerNone)
            {
                Text(floor, "더 오를 층이 없습니다.", "ch-floor-sub");
            }
            else
            {
                Text(floor, _v.TowerFloorText, "ch-floor-big", "pd-disp");
                Text(floor, _v.TowerFloorSub, "ch-floor-sub");
                Sel("첫 클리어 보상: " + _v.RewardText);
            }
            VisualElement row = Box(_body, "", "ch-row");
            Button go = Btn(row, _v.TowerNone ? "도전" : _v.TowerGoText, delegate { _v.TowerGo(); }, "cc-pop-btn", "main", "ch-grow");
            go.SetEnabled(!_v.TowerGoOff);
            Text(_body, "횟수 제한이 없고, 진 층은 다시 도전합니다. 깬 층의 보상은 처음 한 번만 받습니다.", "cc-note");
        }
    }
}
