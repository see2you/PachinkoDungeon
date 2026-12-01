using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 캔버스 그리기의 글 (HTML fillText, strokeText)을 Label로 놓는다 (DungeonCanvasView, Canvas2DView).
    /// 바깥선(strokeText)은 같은 글을 바깥선 색으로 <see cref="TextStroke.Offsets"/>의 여덟 자리에 비껴 놓고 그 위에 글을 놓는다
    /// (HTML: 선의 가운데가 글자의 가장자리라 바깥으로 lineWidth / 2, 글자 자체는 fillText가 그대로 덮는다).
    /// USS의 글자 바깥선(-unity-text-outline)은 쓰지 않는다 (2026-12-01 폰 확인 고칠 것 4: 흐린 사본처럼 비치고 글자가 깎여 다른 글꼴처럼 보였다).
    /// 글 하나 = 칸 하나 (뒤의 여덟 + 앞의 하나). 칸은 프레임마다 처음부터 다시 쓰고 남는 칸은 숨긴다. 칸의 차례가 그리는 차례다.
    /// </summary>
    public sealed class CanvasLabels
    {
        sealed class Slot
        {
            public Label Front;
            public readonly Label[] Back = new Label[TextStroke.Directions];
        }

        readonly VisualElement _host;
        readonly List<Slot> _slots = new List<Slot>();
        int _used;

        public CanvasLabels(VisualElement host)
        {
            _host = host;
        }

        /// <summary>새 프레임.</summary>
        public void Begin()
        {
            _used = 0;
        }

        /// <summary>프레임의 끝: 쓰지 않은 칸을 숨긴다.</summary>
        public void End()
        {
            for (int i = _used; i < _slots.Count; i++)
            {
                Slot s = _slots[i];
                s.Front.style.display = DisplayStyle.None;
                foreach (Label b in s.Back) b.style.display = DisplayStyle.None;
            }
        }

        static Label Make(VisualElement host)
        {
            var l = new Label();
            l.AddToClassList("pd-dtext");
            l.pickingMode = PickingMode.Ignore;
            host.Add(l);
            return l;
        }

        /// <summary>
        /// 글 하나. 자리는 Label의 상자(left, top, width, height, 왼쪽·오른쪽 안 여백, 맞춤)와 가로 몫(scaleX)으로 준다.
        /// lineWidth(캔버스의 선 굵기)가 0보다 크면 바깥선을 그린다 (비낌 = lineWidth / 2 × strokeScale, 화면 px).
        /// </summary>
        public void Place(string text, bool disp, float fontSize, Color color, float left, float top, float width, float height,
            float padLeft, float padRight, TextAnchor anchor, float scaleX, double lineWidth, double strokeScale, Color strokeColor, bool visible)
        {
            Slot s;
            if (_used < _slots.Count) s = _slots[_used];
            else
            {
                s = new Slot();
                for (int k = 0; k < s.Back.Length; k++) s.Back[k] = Make(_host);   // 뒤 먼저 (앞의 글이 위에 오게)
                s.Front = Make(_host);
                _slots.Add(s);
            }
            _used++;
            double[][] off = visible ? TextStroke.Offsets(lineWidth, strokeScale) : new double[0][];
            for (int k = 0; k < s.Back.Length; k++)
            {
                Label b = s.Back[k];
                if (k >= off.Length)
                {
                    b.style.display = DisplayStyle.None;
                    continue;
                }
                Set(b, text, disp, fontSize, strokeColor, left, top, width, height, padLeft, padRight, anchor, scaleX, true);
                b.style.translate = new Translate((float)off[k][0], (float)off[k][1]);
            }
            Set(s.Front, text, disp, fontSize, color, left, top, width, height, padLeft, padRight, anchor, scaleX, visible);
        }

        static void Set(Label l, string text, bool disp, float fontSize, Color color, float left, float top, float width, float height,
            float padLeft, float padRight, TextAnchor anchor, float scaleX, bool visible)
        {
            l.text = text;
            l.EnableInClassList("disp", disp);
            l.EnableInClassList("body", !disp);
            l.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            l.style.fontSize = Mathf.Max(1, fontSize);
            l.style.color = color;
            l.style.left = left;
            l.style.top = top;
            l.style.width = width;
            l.style.height = height;
            l.style.paddingLeft = padLeft;
            l.style.paddingRight = padRight;
            l.style.unityTextAlign = anchor;
            l.style.scale = new Scale(new Vector2(scaleX, 1));
            l.style.unityTextOutlineWidth = 0;
        }
    }
}
