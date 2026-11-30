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

        static void AddClasses(VisualElement v, string[] classes)
        {
            if (classes == null) return;
            foreach (string c in classes) v.AddToClassList(c);
        }
    }
}
