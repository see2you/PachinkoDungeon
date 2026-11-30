using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 지속 콘텐츠의 팝업을 그린다 (HTML의 <c>#pop</c>: 화면 전체 rgba(12,8,20,.72), 가운데 상자, 제목, 본문, 아래 버튼).
    /// 본문은 <see cref="ContentPop"/>의 Kind마다 (받은 보상, 방치 보상, 미션, 출석, 도감·업적). 모양은 <c>Art/UI/Styles/content.uss</c>(index.html의 값).
    /// 버튼과 본문의 단추는 <see cref="ContentLobby"/>의 일을 부른다 (규칙과 글은 모두 그쪽).
    /// </summary>
    public sealed class ContentPopView
    {
        readonly ContentLobby _m;
        readonly VisualElement _root, _box, _btns;
        readonly Label _title;
        readonly ScrollView _scroll;
        ContentPop _p;

        public ContentPopView(VisualElement frame, ContentLobby m)
        {
            _m = m;
            _root = Box(frame, "cc-pop", "pd-abs", "hidden");
            _box = Box(_root, "cc-pop-box");
            _title = Text(_box, "", "cc-pop-title", "pd-disp");
            _scroll = new ScrollView();
            _scroll.name = "cc-pop-body";
            _box.Add(_scroll);
            _btns = Box(_box, "cc-pop-btns");
            _scroll.RegisterCallback<PointerUpEvent>(OnBodyTap);
        }

        public bool Open
        {
            get { return _p != null; }
        }

        public void Show(ContentPop p)
        {
            _p = p;
            _title.text = p.Title;
            _scroll.Clear();
            _btns.Clear();
            _root.EnableInClassList("hidden", false);
            _root.EnableInClassList("claim-list", p.ClaimList);
            switch (p.Kind)
            {
                case "idle": Idle(p); break;
                case "mission": Mission(p); break;
                case "attend": Attend(p); break;
                case "codex": Codex(p); break;
                default: Rewards(_scroll, p); break;
            }
            foreach (ContentPopButton b in p.Buttons)
            {
                ContentPopButton bb = b;
                var el = new Button(delegate { _m.Click(bb); });
                el.text = b.Label;
                el.AddToClassList("cc-pop-btn");
                el.AddToClassList("pd-disp");
                if (b.Main) el.AddToClassList("main");
                el.SetEnabled(!b.Disabled);
                _btns.Add(el);
            }
        }

        public void Hide()
        {
            _p = null;
            _root.EnableInClassList("hidden", true);
        }

        /// <summary>출석: 팝업의 아무 곳이나 누르면 오늘 칸을 받는다 (버튼은 제 일을 한다).</summary>
        void OnBodyTap(PointerUpEvent e)
        {
            if (_p == null || _p.Kind != "attend" || !_p.Sticky || _p.Buttons.Count == 0) return;
            _m.Click(_p.Buttons[0]);
        }

        // ───── 짓기 ─────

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

        static void Line(VisualElement parent, string text, string cls)
        {
            if (string.IsNullOrEmpty(text)) return;
            Text(parent, text, cls);
        }

        static string IconOf(string ico)
        {
            if (ico != null && ico.StartsWith("box_", StringComparison.Ordinal)) return "box";
            return ico;
        }

        static void Rewards(VisualElement parent, ContentPop p)
        {
            if (p.Rows.Count > 0)
            {
                VisualElement list = Box(parent, "", "cc-rwlist");
                foreach (PopRewardRow r in p.Rows)
                {
                    VisualElement li = Box(list, "", "cc-rw");
                    Paint.Icon(li, IconOf(r.Ico)).pickingMode = PickingMode.Ignore;
                    Text(li, r.Name, "cc-rw-name");
                    Text(li, r.Value, "cc-rw-val", "pd-disp");
                }
            }
            else Line(parent, p.Line, "cc-popline");
        }

        void Idle(ContentPop p)
        {
            VisualElement bar = Box(_scroll, "", "cc-idlebar");
            VisualElement fill = Box(bar, "", "cc-idlebar-fill");
            fill.style.width = new Length((float)p.BarPct, LengthUnit.Percent);
            VisualElement row = Box(_scroll, "", "cc-popline-row");
            Text(row, p.TimeText, "cc-popline", "cc-b");
            Text(row, p.MaxText, "cc-popline");
            Rewards(_scroll, p);
            Line(_scroll, p.Note, "cc-popnote");
        }

        void Tabs(VisualElement parent, System.Collections.Generic.List<PopTab> tabs, string cls, Action<string> onTap)
        {
            VisualElement row = Box(parent, "", cls);
            foreach (PopTab t in tabs)
            {
                string key = t.Key;
                var b = new Button(delegate { onTap(key); });
                b.text = t.Label;
                b.AddToClassList("cc-tab");
                if (t.On) b.AddToClassList("on");
                if (t.Dot) Box(b, "", "cc-dot").pickingMode = PickingMode.Ignore;
                row.Add(b);
            }
        }

        void Mission(ContentPop p)
        {
            Tabs(_scroll, p.Tabs, "cc-mstabs", _m.MissionTab);
            Line(_scroll, p.Note, "cc-popnote");
            VisualElement tier = Box(_scroll, "", "cc-mstier");
            VisualElement bar = Box(tier, "", "cc-mstier-bar");
            Box(bar, "", "cc-mstier-fill").style.width = new Length((float)p.TierBarPct, LengthUnit.Percent);
            foreach (PopTier t in p.Tiers)
            {
                VisualElement anchor = Box(tier, "", "cc-tier-at");
                anchor.style.left = new Length((float)t.LeftPct, LengthUnit.Percent);
                double pt = t.Pt;
                var b = new Button(delegate { _m.MissionTier(pt); });
                b.text = "";
                b.AddToClassList("cc-tier");
                foreach (string c in t.Cls.Split(' ')) if (c.Length > 0) b.AddToClassList(c);
                Text(Box(b, "", "cc-tier-bx"), t.Mark, "cc-tier-mark");
                Text(b, PD.Core.JsNum.ToString(t.Pt), "cc-tier-pt");
                anchor.Add(b);
            }
            List(p);
        }

        void List(ContentPop p)
        {
            VisualElement list = Box(_scroll, "", "cc-list");
            foreach (PopListRow r in p.List)
            {
                VisualElement li = Box(list, "", "cc-li");
                VisualElement left = Box(li, "", "cc-li-text");
                Text(left, r.Name, "cc-li-name");
                Text(left, r.Small, "cc-li-small");
                if (!double.IsNaN(r.BarPct))
                {
                    VisualElement bar = Box(left, "", "cc-li-bar");
                    Box(bar, "", "cc-li-fill").style.width = new Length((float)r.BarPct, LengthUnit.Percent);
                }
                string arg = r.Arg;
                switch (r.Btn)
                {
                    case "done":
                    {
                        var b = new Button();
                        b.text = r.BtnText;
                        b.AddToClassList("cc-mini");
                        b.SetEnabled(false);
                        li.Add(b);
                        break;
                    }
                    case "claim":
                    {
                        Action fn = p.Kind == "mission" ? (Action)delegate { _m.MissionClaim(arg); } : delegate { _m.AchClaim(arg); };
                        var b = new Button(fn);
                        b.text = r.BtnText;
                        b.AddToClassList("cc-mini");
                        b.AddToClassList("done");
                        li.Add(b);
                        break;
                    }
                    case "go":
                    {
                        var b = new Button(delegate { _m.MissionGo(arg); });
                        b.text = r.BtnText;
                        b.AddToClassList("cc-mini");
                        li.Add(b);
                        break;
                    }
                    case "step":
                        Text(li, r.BtnText, "cc-mini", "cc-step");
                        break;
                }
            }
        }

        void Attend(ContentPop p)
        {
            VisualElement grid = Box(_scroll, "", "cc-atgrid");
            foreach (PopAttendCell c in p.Cells)
            {
                VisualElement cell = Box(grid, "", "cc-at");
                foreach (string k in c.Cls.Split(' ')) if (k.Length > 0) cell.AddToClassList(k);
                Text(cell, PD.Core.JsNum.ToString(c.Day) + "일째", "cc-at-day");
                Text(cell, c.Reward, "cc-at-rw");
                if (c.Cls.EndsWith("got", StringComparison.Ordinal)) Text(cell, "받음", "cc-at-got");
            }
            Line(_scroll, p.Note, "cc-popnote");
        }

        void Codex(ContentPop p)
        {
            Tabs(_scroll, p.Tabs, "cc-mstabs", _m.CodexTabClick);
            if (p.Groups.Count == 0)
            {
                Line(_scroll, p.Line, "cc-note");
                return;
            }
            Tabs(_scroll, p.Groups, "cc-achgroups", _m.AchGroupClick);
            List(p);
        }
    }
}
