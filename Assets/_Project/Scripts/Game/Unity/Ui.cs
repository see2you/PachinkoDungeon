using System;
using System.Collections;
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
        /// 화면이 보이지 않을 때의 확인 (임시, 2026-11-30 현의 플레이에서 로비가 보이지 않음): 두 프레임 뒤 패널·테마·크기·색·글꼴을 콘솔에 한 줄로 남긴다.
        /// 원인을 찾으면 뺀다.
        /// </summary>
        public static IEnumerator Probe(UIDocument doc, VisualElement frame, VisualElement box, Label text, string tag)
        {
            yield return null;
            yield return null;
            PanelSettings ps = doc.panelSettings;
            string s = "[PD] 화면 확인 " + tag + ": 화면 " + Screen.width + "x" + Screen.height
                + ", 패널설정 " + (ps != null ? ps.name : "없음")
                + ", 테마 " + (ps != null && ps.themeStyleSheet != null ? ps.themeStyleSheet.name : "없음")
                + ", 패널 " + (frame.panel != null ? "붙음" : "안 붙음")
                + ", 문서 " + doc.rootVisualElement.worldBound
                + ", 틀 " + frame.worldBound + " 바탕 " + frame.resolvedStyle.backgroundColor;
            if (box != null) s += ", 판 " + box.worldBound + " 바탕 " + box.resolvedStyle.backgroundColor;
            if (text != null)
            {
                FontDefinition f = text.resolvedStyle.unityFontDefinition;
                s += ", 글 '" + text.text + "' " + text.worldBound + " 색 " + text.resolvedStyle.color + " 글꼴 " + (f.font != null ? f.font.name : "Font 없음");
            }
            Debug.Log(s);
        }

        static void AddClasses(VisualElement v, string[] classes)
        {
            if (classes == null) return;
            foreach (string c in classes) v.AddToClassList(c);
        }
    }
}
