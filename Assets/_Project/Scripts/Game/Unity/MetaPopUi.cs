using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 판 사이 화면의 팝업 (HTML <c>openPop(title, body, buttons)</c>): 제목, 글 줄(골드 아이콘, 표, 장비 머리, 고르기, 팔 수, 장비 고르기, 강화 버튼, 상자 열기의 줄), 버튼.
    /// 모양은 <c>Art/UI/Styles/meta.uss</c>(.pd-pop …). 무엇을 보일지는 <see cref="MetaPop"/>(HTML과 같은 결과, 테스트).
    /// </summary>
    public static class MetaPopUi
    {
        /// <summary>
        /// <see cref="MetaSession.Pop"/>을 층(#meta-pop)에 그린다. 버튼을 누르면 <paramref name="act"/>(그 결과)를 부른다 (화면은 알림을 띄우고 다시 그린다).
        /// 판 사이 화면(MetaScreen)과 정산의 상자 열기(PinballScreen, U4-f6)가 같이 쓴다.
        /// </summary>
        public static void Render(VisualElement layer, MetaSession ms, Action<MetaResult> act)
        {
            MetaPop p = ms.Pop;
            layer.Clear();
            layer.EnableInClassList("hidden", p == null);
            if (p == null) return;
            VisualElement box = MetaUi.Box(layer, "", "pd-pop");
            MetaUi.Text(box, p.Title, "pd-pop-title", "pd-disp");
            if (p.Boxes.Count > 0)
            {
                // 정산의 상자 열기 (openBoxPicker): 상자마다 아이콘, 이름·가진 수, 1개·bulk개·전부 (가진 것이 없으면 흐리고 꺼짐)
                foreach (BoxRowView r in p.Boxes)
                {
                    VisualElement row = MetaUi.Box(box, "", "pd-boxrow", r.N != 0 ? "full" : "empty");
                    Paint.Icon(row, "box").pickingMode = PickingMode.Ignore;
                    VisualElement nm = MetaUi.Box(row, "", "pd-bname");
                    nm.pickingMode = PickingMode.Ignore;
                    MetaUi.Text(nm, r.Name, "pd-bname-b", "pd-disp");
                    MetaUi.Text(nm, r.Count, "pd-bname-s");
                    MetaUi.Box(row, "", "pd-grow");
                    for (int i = 0; i < r.Ns.Length; i++)
                    {
                        string bx = r.Box, n = r.Ns[i];
                        Button bb = MetaUi.Btn(row, r.Labels[i], () => act(ms.PickBox(bx, n, ms.Game.Rand)), "pd-meta-mini", "pd-boxbtn");
                        bb.SetEnabled(r.N != 0);
                    }
                }
            }
            int ti = 0;
            bool first = true;
            foreach (string line in p.Boxes.Count > 0 ? new List<string>() : p.Lines)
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
                        Button cb = MetaUi.Btn(chips, c.Label, () => act(ms.PopChip(key)), "pd-chipbtn");
                        cb.EnableInClassList("on", c.On);
                    }
                    continue;
                }
                if (p.Stepper != null && line == "－" + p.Stepper + "＋전부")
                {
                    VisualElement stp = MetaUi.Box(box, "", "pd-stepper");
                    MetaUi.Btn(stp, "－", () => act(ms.PopStep("-1")), "pd-meta-mini");
                    MetaUi.Text(stp, p.Stepper, "pd-step-k", "pd-disp");
                    MetaUi.Btn(stp, "＋", () => act(ms.PopStep("1")), "pd-meta-mini");
                    MetaUi.Btn(stp, "전부", () => act(ms.PopStep("all")), "pd-meta-mini");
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
                        Button ob = MetaUi.Btn(olist, "", () => act(ms.PopOption(key)), "pd-eqopt");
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
                        Button bb = MetaUi.Btn(eb, "", () => act(ms.PopEnh(t)), "pd-pop-btn", "pd-eqenh-btn");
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
                        if (r.Part != null) MetaUi.EquipIcon(tr, new EquipCellView { Part = r.Part, PartName = MetaCards.PartName(ms.Cfg, r.Part), GradeColor = r.Color, Shape = r.Shape });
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
                Button b = MetaUi.Btn(btns, p.Buttons[i].Label, () => act(ms.PopPress(k)), "pd-pop-btn");
                if (p.Buttons[i].Main) b.AddToClassList("main");
                b.SetEnabled(!p.Buttons[i].Disabled);
            }
        }
    }
}
