using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 화면을 코드로 짓는 작은 도우미 (UI Toolkit). 모양은 <c>Art/UI/Styles/pd.uss</c>의 클래스(ui.css의 값)가 정한다.
    /// 테마(<c>pd_theme.tss</c>)는 PanelSettings(<c>Config/PD_PanelSettings.asset</c>)가 모든 화면에 붙인다.
    /// </summary>
    public static class Ui
    {
        /// <summary>문서를 비우고 화면(레터박스)과 390 × 760 틀을 만든다. 틀을 돌려준다.</summary>
        public static VisualElement Frame(UIDocument doc)
        {
            VisualElement root = doc.rootVisualElement;
            root.Clear();
            var screen = new VisualElement();
            screen.AddToClassList("pd-screen");
            var frame = new VisualElement();
            frame.AddToClassList("pd-frame");
            screen.Add(frame);
            root.Add(screen);
            return frame;
        }

        /// <summary>글 한 줄.</summary>
        public static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var l = new Label(text);
            AddClasses(l, classes);
            parent.Add(l);
            return l;
        }

        /// <summary>판 (.ui-panel).</summary>
        public static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var v = new VisualElement();
            AddClasses(v, classes);
            parent.Add(v);
            return v;
        }

        /// <summary>가로 줄.</summary>
        public static VisualElement Row(VisualElement parent)
        {
            return Box(parent, "pd-row");
        }

        /// <summary>버튼 (.ui-button). 글꼴은 --disp.</summary>
        public static Button Btn(VisualElement parent, string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick);
            b.text = text;
            b.AddToClassList("pd-button");
            b.AddToClassList("pd-disp");
            AddClasses(b, classes);
            parent.Add(b);
            return b;
        }

        /// <summary>가로 줄의 버튼 사이.</summary>
        public static void Gap(VisualElement row)
        {
            Box(row, "pd-gap");
        }

        /// <summary>
        /// 연속 진행 토글의 스위치 (HTML index.html <c>.cont .sw</c>와 손잡이 <c>.sw i</c>): 트랙(<c>.pd-sw</c>, 좁으면 <c>.narrow</c> 32px) 안에
        /// 손잡이(<c>.pd-sw-knob</c>)와 그 안의 표식 글(<c>.pd-sw-mark</c>, ○ · ✓)을 짓고 표식을 돌려준다. 켜짐은 버튼의 <c>.on</c>이 정한다 (pd.uss).
        /// </summary>
        public static Label Switch(VisualElement button, string trackName, string markName, bool narrow)
        {
            var sw = new VisualElement();
            sw.name = trackName;
            sw.pickingMode = PickingMode.Ignore;
            sw.AddToClassList("pd-sw");
            if (narrow) sw.AddToClassList("narrow");
            var knob = new VisualElement();
            knob.pickingMode = PickingMode.Ignore;
            knob.AddToClassList("pd-sw-knob");
            sw.Add(knob);
            var mark = new Label();
            mark.name = markName;
            mark.pickingMode = PickingMode.Ignore;
            mark.AddToClassList("pd-sw-mark");
            knob.Add(mark);
            button.Add(sw);
            return mark;
        }

        /// <summary>
        /// 모바일 게임처럼 넘기는 세로 목록 (2026-12-01 현의 폰 확인, 고칠 것 3). 화면의 모든 ScrollView는 이것으로 만든다 (new ScrollView를 쓰지 않는다).
        /// 손가락으로 끌어 넘기고 놓으면 관성으로 미끄러지다 멈추고, 끝에서 살짝 늘어났다 돌아온다 (Elastic). 가로 막대는 없다.
        /// 세로 막대는 화살표 없이 가늘게(pd.uss .pd-scroll) 넘기는 동안만 보였다가 <see cref="ScrollFeel.ShowMs"/> 뒤에 흐려진다.
        /// </summary>
        public static ScrollView Scroll()
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            MobileScroll(sv);
            return sv;
        }

        /// <summary><see cref="Scroll"/>의 설정을 이미 있는 ScrollView에 건다.</summary>
        public static void MobileScroll(ScrollView sv)
        {
            sv.AddToClassList(ScrollFeel.UssClass);
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic;
            sv.elasticity = ScrollFeel.Elasticity;
            sv.scrollDecelerationRate = ScrollFeel.DecelerationRate;
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.verticalScrollerVisibility = ScrollerVisibility.Auto;
            IVisualElementScheduledItem fade = null;
            sv.verticalScroller.valueChanged += _ =>
            {
                sv.AddToClassList(ScrollFeel.ShowingClass);
                if (fade == null) fade = sv.schedule.Execute(() => sv.RemoveFromClassList(ScrollFeel.ShowingClass)).StartingIn(ScrollFeel.ShowMs);
                else fade.ExecuteLater(ScrollFeel.ShowMs);
            };
        }

        static void AddClasses(VisualElement v, string[] classes)
        {
            if (classes == null) return;
            foreach (string c in classes) v.AddToClassList(c);
        }
    }
}
