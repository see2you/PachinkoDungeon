using System;
using System.Collections.Generic;
using System.Text;
using PD.Core;

namespace PD.Game
{
    /// <summary>캔버스에 부른 것 하나 (<see cref="CanvasRec"/>).</summary>
    public struct CanvasCmd
    {
        /// <summary>이름 (beginPath, moveTo, …, fillText, 속성은 set).</summary>
        public string Op;
        /// <summary>속성의 이름 (Op가 set일 때) 또는 글·그림의 이름 (fillText, strokeText, measureText, icon, drawImage).</summary>
        public string S;
        /// <summary>수 인자 (x, y, …). 속성의 값이 수면 A[0].</summary>
        public double[] A;
        /// <summary>속성의 값이 글이면 (색, 글꼴, 맞춤).</summary>
        public string V;
    }

    /// <summary>
    /// HTML의 2D 캔버스(던전 화면 <c>dctx</c>)에 부르는 것을 차례대로 적는다. 그리는 코드(<see cref="DungeonSession"/>의 Draw)를 HTML에서 글 그대로 옮기고,
    /// 유니티 화면(DungeonCanvasView)이 이 목록을 Painter2D와 글로 그린다.
    /// 테스트는 <see cref="Log"/>(JS의 가짜 캔버스와 같은 글: 이름|인자…, 속성은 set|이름|값, 수는 String(수))를 기준 결과와 견준다.
    /// </summary>
    public sealed class CanvasRec
    {
        public readonly List<CanvasCmd> Cmds = new List<CanvasCmd>();
        string _font = "10px sans-serif", _fill = "#000000", _stroke = "#000000", _align = "start";
        double _lineWidth = 1, _alpha = 1;

        /// <summary>글의 폭 (글꼴, 글). 없으면 <see cref="DefaultMeasure"/>.</summary>
        public Func<string, string, double> Measure = DefaultMeasure;

        public void Clear()
        {
            Cmds.Clear();
        }

        // ───── 속성 ─────

        public string Font
        {
            get { return _font; }
            set { _font = value; SetS("font", value); }
        }

        public string FillStyle
        {
            get { return _fill; }
            set { _fill = value; SetS("fillStyle", value); }
        }

        public string StrokeStyle
        {
            get { return _stroke; }
            set { _stroke = value; SetS("strokeStyle", value); }
        }

        public string TextAlign
        {
            get { return _align; }
            set { _align = value; SetS("textAlign", value); }
        }

        public double LineWidth
        {
            get { return _lineWidth; }
            set { _lineWidth = value; Cmds.Add(new CanvasCmd { Op = "set", S = "lineWidth", A = new[] { value } }); }
        }

        public double GlobalAlpha
        {
            get { return _alpha; }
            set { _alpha = value; Cmds.Add(new CanvasCmd { Op = "set", S = "globalAlpha", A = new[] { value } }); }
        }

        void SetS(string name, string v)
        {
            Cmds.Add(new CanvasCmd { Op = "set", S = name, V = v });
        }

        // ───── 길 ─────

        public void BeginPath() { Op("beginPath"); }
        public void ClosePath() { Op("closePath"); }
        public void MoveTo(double x, double y) { Op("moveTo", x, y); }
        public void LineTo(double x, double y) { Op("lineTo", x, y); }
        public void QuadraticCurveTo(double cpx, double cpy, double x, double y) { Op("quadraticCurveTo", cpx, cpy, x, y); }
        public void Arc(double x, double y, double r, double a0, double a1) { Op("arc", x, y, r, a0, a1); }
        public void Rect(double x, double y, double w, double h) { Op("rect", x, y, w, h); }
        public void Fill() { Op("fill"); }
        public void Stroke() { Op("stroke"); }
        public void Clip() { Op("clip"); }
        public void FillRect(double x, double y, double w, double h) { Op("fillRect", x, y, w, h); }
        public void StrokeRect(double x, double y, double w, double h) { Op("strokeRect", x, y, w, h); }
        public void Save() { Op("save"); }
        public void Restore() { Op("restore"); }
        public void Translate(double x, double y) { Op("translate", x, y); }
        public void Scale(double x, double y) { Op("scale", x, y); }

        // ───── 글과 그림 ─────

        public void FillText(string text, double x, double y) { Cmds.Add(new CanvasCmd { Op = "fillText", S = text, A = new[] { x, y } }); }
        public void StrokeText(string text, double x, double y) { Cmds.Add(new CanvasCmd { Op = "strokeText", S = text, A = new[] { x, y } }); }

        /// <summary><c>ctx.measureText(text).width</c> (지금 글꼴).</summary>
        public double MeasureText(string text)
        {
            Cmds.Add(new CanvasCmd { Op = "measureText", S = text, V = _font });
            return Measure(_font, text);
        }

        /// <summary>얼굴 그림 (HTML <c>c.drawImage(faceCanvas(id), x, y, w, h)</c>).</summary>
        public void DrawFace(string id, double x, double y, double w, double h)
        {
            Cmds.Add(new CanvasCmd { Op = "drawImage", S = "face:" + id, A = new[] { x, y, w, h } });
        }

        /// <summary>재화 아이콘 (HTML <c>drawIcon(c, kind, x, y, s)</c>).</summary>
        public void Icon(string kind, double x, double y, double s)
        {
            Cmds.Add(new CanvasCmd { Op = "icon", S = kind, A = new[] { x, y, s } });
        }

        void Op(string name, params double[] a)
        {
            Cmds.Add(new CanvasCmd { Op = name, A = a });
        }

        /// <summary>JS의 가짜 캔버스와 같은 글 (줄마다 하나).</summary>
        public string Log()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Cmds.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                CanvasCmd c = Cmds[i];
                if (c.Op == "set")
                {
                    sb.Append("set|").Append(c.S).Append('|');
                    if (c.V != null) sb.Append(c.V);
                    else sb.Append(JsNum.ToString(c.A[0]));
                    continue;
                }
                sb.Append(c.Op);
                if (c.Op == "measureText")
                {
                    sb.Append('|').Append(c.S).Append('|').Append(c.V);
                    continue;
                }
                if (c.S != null) sb.Append('|').Append(c.S);
                if (c.A != null)
                    foreach (double v in c.A) sb.Append('|').Append(JsNum.ToString(v));
            }
            return sb.ToString();
        }

        /// <summary>
        /// HTML이 재는 글 폭: 구슬 수(<c>fmt(n)</c>: 숫자와 쉼표)를 Black Han Sans 30px로 (drawBallPanel). Chromium이 잰 한 글자의 폭을 float로 더한다
        /// (확인: u4d_dungeon.json의 measure). 다른 글꼴·글자는 크기 × 0.6.
        /// </summary>
        public static double DefaultMeasure(string font, string text)
        {
            double size = 10;
            int px = font.IndexOf("px", StringComparison.Ordinal);
            if (px > 0) size = JsNum.Parse(font.Substring(0, px));
            bool disp30 = font == "30px disp";
            float w = 0;
            foreach (char ch in text)
            {
                float a = disp30 && ch >= '0' && ch <= '9' ? 17.999984741210938f : disp30 && ch == ',' ? 8.099990844726562f : (float)(size * 0.6);
                w = (float)(w + a);                  // 한 번 더할 때마다 float로 (런타임이 double로 셈해도 같게)
            }
            return w;
        }
    }
}
