using System.Collections.Generic;
using System.Text;
using PD.Core;

namespace PD.Game
{
    /// <summary>캔버스에 부른 것 하나 (<see cref="Canvas2D"/>).</summary>
    public struct Cmd2D
    {
        /// <summary>이름 (beginPath, arc, …, 속성은 set).</summary>
        public string Op;
        /// <summary>속성의 이름 (Op가 set일 때) 또는 글 (fillText, strokeText).</summary>
        public string S;
        /// <summary>수 인자. 속성의 값이 수면 A[0]. setLineDash는 그 배열.</summary>
        public double[] A;
        /// <summary>속성의 값이 글이면 (색, 글꼴, 맞춤). 그라데이션이면 null이고 <see cref="G"/>.</summary>
        public string V;
        /// <summary>fillStyle·strokeStyle이 그라데이션이면 그것 (addColorStop도 이것을 가리킨다).</summary>
        public Grad2D G;
    }

    /// <summary>HTML 캔버스의 그라데이션 (createLinearGradient, createRadialGradient). 화면마다 1부터 번호를 붙인다.</summary>
    public sealed class Grad2D
    {
        public int Id;
        /// <summary>true면 원(radial): x0, y0, r0, x1, y1, r1. 아니면 선: x0, y0, x1, y1.</summary>
        public bool Radial;
        public double[] P;
        public readonly List<double> Offsets = new List<double>();
        public readonly List<string> Colors = new List<string>();

        public void AddColorStop(double offset, string color)
        {
            Offsets.Add(offset);
            Colors.Add(color);
            if (Owner != null) Owner.Push(new Cmd2D { Op = "addColorStop", A = new[] { (double)Id, offset }, V = color, G = this });
        }

        internal Canvas2D Owner;
    }

    /// <summary>
    /// HTML 2D 캔버스(핀볼 판 <c>ctx</c>)에 부르는 것을 차례대로 적는다. 그리는 코드(<see cref="PinballView"/>의 Draw)를 HTML에서 글 그대로 옮기고,
    /// 유니티 화면(Canvas2DView)이 이 목록을 그린다. 테스트는 <see cref="Log"/>(Tools/golden/make_u4e.js의 가짜 캔버스와 같은 글)를 기준 결과와 견준다:
    /// 이름|인자…(수는 String(수)), 속성은 set|이름|값, 그라데이션은 grad:번호, 사제 배경은 bg:번호, 배열은 쉼표로 잇는다.
    /// </summary>
    public sealed class Canvas2D
    {
        public readonly List<Cmd2D> Cmds = new List<Cmd2D>();
        int _grad;

        string _fillStyle = "#000000", _strokeStyle = "#000000", _font = "10px sans-serif", _textAlign = "start", _lineJoin = "miter", _lineCap = "butt";
        Grad2D _fillGrad, _strokeGrad;
        double _lineWidth = 1, _globalAlpha = 1, _lineDashOffset;

        public void Clear()
        {
            Cmds.Clear();
            _grad = 0;
        }

        internal void Push(Cmd2D c)
        {
            Cmds.Add(c);
        }

        void Op(string op, params double[] a)
        {
            Cmds.Add(new Cmd2D { Op = op, A = a });
        }

        void SetS(string prop, string v)
        {
            Cmds.Add(new Cmd2D { Op = "set", S = prop, V = v });
        }

        void SetN(string prop, double v)
        {
            Cmds.Add(new Cmd2D { Op = "set", S = prop, A = new[] { v } });
        }

        // ───── 속성 ─────

        public string FillStyle
        {
            get { return _fillStyle; }
            set { _fillStyle = value; _fillGrad = null; SetS("fillStyle", value); }
        }

        public Grad2D FillGrad
        {
            get { return _fillGrad; }
            set { _fillGrad = value; Cmds.Add(new Cmd2D { Op = "set", S = "fillStyle", G = value }); }
        }

        public string StrokeStyle
        {
            get { return _strokeStyle; }
            set { _strokeStyle = value; _strokeGrad = null; SetS("strokeStyle", value); }
        }

        public Grad2D StrokeGrad
        {
            get { return _strokeGrad; }
            set { _strokeGrad = value; Cmds.Add(new Cmd2D { Op = "set", S = "strokeStyle", G = value }); }
        }

        public double LineWidth
        {
            get { return _lineWidth; }
            set { _lineWidth = value; SetN("lineWidth", value); }
        }

        public double GlobalAlpha
        {
            get { return _globalAlpha; }
            set { _globalAlpha = value; SetN("globalAlpha", value); }
        }

        public double LineDashOffset
        {
            get { return _lineDashOffset; }
            set { _lineDashOffset = value; SetN("lineDashOffset", value); }
        }

        public string Font
        {
            get { return _font; }
            set { _font = value; SetS("font", value); }
        }

        public string TextAlign
        {
            get { return _textAlign; }
            set { _textAlign = value; SetS("textAlign", value); }
        }

        public string LineJoin
        {
            get { return _lineJoin; }
            set { _lineJoin = value; SetS("lineJoin", value); }
        }

        public string LineCap
        {
            get { return _lineCap; }
            set { _lineCap = value; SetS("lineCap", value); }
        }

        // ───── 변환과 상태 ─────

        public void Save() { Op("save"); }
        public void Restore() { Op("restore"); }
        public void Translate(double x, double y) { Op("translate", x, y); }
        public void Scale(double x, double y) { Op("scale", x, y); }
        public void SetTransform(double a, double b, double c, double d, double e, double f) { Op("setTransform", a, b, c, d, e, f); }
        public void Clip() { Op("clip"); }
        public void SetLineDash(params double[] seg) { Cmds.Add(new Cmd2D { Op = "setLineDash", A = seg }); }

        // ───── 길 ─────

        public void BeginPath() { Op("beginPath"); }
        public void ClosePath() { Op("closePath"); }
        public void MoveTo(double x, double y) { Op("moveTo", x, y); }
        public void LineTo(double x, double y) { Op("lineTo", x, y); }
        public void QuadraticCurveTo(double cx, double cy, double x, double y) { Op("quadraticCurveTo", cx, cy, x, y); }
        public void Arc(double x, double y, double r, double a0, double a1) { Op("arc", x, y, r, a0, a1); }

        /// <summary>반시계 (HTML의 여섯째 인자 true). 적을 때는 true로 쓴다.</summary>
        public void ArcCcw(double x, double y, double r, double a0, double a1) { Cmds.Add(new Cmd2D { Op = "arc", A = new[] { x, y, r, a0, a1 }, V = "true" }); }

        public void Rect(double x, double y, double w, double h) { Op("rect", x, y, w, h); }
        public void Fill() { Op("fill"); }
        public void Stroke() { Op("stroke"); }
        public void FillRect(double x, double y, double w, double h) { Op("fillRect", x, y, w, h); }
        public void ClearRect(double x, double y, double w, double h) { Op("clearRect", x, y, w, h); }

        // ───── 글과 그림 ─────

        public void FillText(string s, double x, double y) { Cmds.Add(new Cmd2D { Op = "fillText", S = s, A = new[] { x, y } }); }
        public void StrokeText(string s, double x, double y) { Cmds.Add(new Cmd2D { Op = "strokeText", S = s, A = new[] { x, y } }); }

        /// <summary>사제 배경의 k번째 컷(0부터)을 (x, y) w × h에.</summary>
        public void DrawBg(int k, double x, double y, double w, double h) { Cmds.Add(new Cmd2D { Op = "drawImage", S = "bg:" + k, A = new[] { x, y, w, h } }); }

        public Grad2D CreateLinearGradient(double x0, double y0, double x1, double y1)
        {
            var g = new Grad2D { Id = ++_grad, P = new[] { x0, y0, x1, y1 }, Owner = this };
            Cmds.Add(new Cmd2D { Op = "createLinearGradient", A = new[] { (double)g.Id, x0, y0, x1, y1 }, G = g });
            return g;
        }

        public Grad2D CreateRadialGradient(double x0, double y0, double r0, double x1, double y1, double r1)
        {
            var g = new Grad2D { Id = ++_grad, Radial = true, P = new[] { x0, y0, r0, x1, y1, r1 }, Owner = this };
            Cmds.Add(new Cmd2D { Op = "createRadialGradient", A = new[] { (double)g.Id, x0, y0, r0, x1, y1, r1 }, G = g });
            return g;
        }

        // ───── 견주기 ─────

        /// <summary>make_u4e.js의 가짜 캔버스와 같은 글 (한 줄에 하나, \n으로 잇는다).</summary>
        public string Log()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Cmds.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                Cmd2D c = Cmds[i];
                if (c.Op == "set")
                {
                    sb.Append("set|").Append(c.S).Append('|');
                    if (c.G != null) sb.Append("grad:").Append(c.G.Id);
                    else if (c.V != null) sb.Append(c.V);
                    else sb.Append(JsNum.ToString(c.A[0]));
                    continue;
                }
                sb.Append(c.Op);
                if (c.Op == "fillText" || c.Op == "strokeText" || c.Op == "drawImage") sb.Append('|').Append(c.S);
                if (c.Op == "setLineDash")
                {
                    sb.Append('|');
                    for (int j = 0; j < c.A.Length; j++) { if (j > 0) sb.Append(','); sb.Append(JsNum.ToString(c.A[j])); }
                    continue;
                }
                if (c.Op == "addColorStop")
                {
                    sb.Append('|').Append(JsNum.ToString(c.A[0])).Append('|').Append(JsNum.ToString(c.A[1])).Append('|').Append(c.V);
                    continue;
                }
                if (c.A != null) foreach (double a in c.A) sb.Append('|').Append(JsNum.ToString(a));
                if (c.Op == "arc" && c.V != null) sb.Append('|').Append(c.V);
            }
            return sb.ToString();
        }
    }
}
