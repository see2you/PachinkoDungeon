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

        int _grads;

        /// <summary>새 프레임: 적은 것과 그라데이션의 번호를 비운다 (HTML의 가짜 캔버스도 프레임마다 1부터 센다).</summary>
        public void Clear()
        {
            Cmds.Clear();
            _grads = 0;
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

        /// <summary>그 밖의 속성 (shadowBlur, shadowColor, imageSmoothingEnabled 등). 글 값.</summary>
        public void Set(string name, string v)
        {
            SetS(name, v);
        }

        /// <summary>그 밖의 속성. 수 값.</summary>
        public void Set(string name, double v)
        {
            Cmds.Add(new CanvasCmd { Op = "set", S = name, A = new[] { v } });
        }

        /// <summary>그라데이션 칠하기 (HTML <c>c.fillStyle = g</c>): 'set|fillStyle|grad:번호'.</summary>
        public void FillGradient(int id)
        {
            _fill = "grad:" + id;
            SetS("fillStyle", _fill);
        }

        /// <summary><c>ctx.createLinearGradient(x0, y0, x1, y1)</c>. 돌려준 번호로 <see cref="AddColorStop"/>, <see cref="FillGradient"/>.</summary>
        public int CreateLinearGradient(double x0, double y0, double x1, double y1)
        {
            Op("createLinearGradient", x0, y0, x1, y1);
            return ++_grads;
        }

        /// <summary><c>ctx.createRadialGradient(x0, y0, r0, x1, y1, r1)</c>.</summary>
        public int CreateRadialGradient(double x0, double y0, double r0, double x1, double y1, double r1)
        {
            Op("createRadialGradient", x0, y0, r0, x1, y1, r1);
            return ++_grads;
        }

        public void AddColorStop(int id, double offset, string color)
        {
            Cmds.Add(new CanvasCmd { Op = "addColorStop", A = new[] { (double)id, offset }, V = color });
        }

        /// <summary>
        /// 그리는 층 (적지 않는다): 0 위(UI가 그린다), 1 장면의 바닥(스프라이트보다 뒤. 유니티는 세계의 메시로 그린다). 처음은 0.
        /// </summary>
        public void Layer(int layer)
        {
            Cmds.Add(new CanvasCmd { Op = "layer", A = new[] { (double)layer } });
        }

        /// <summary>
        /// 같은 배율 구역의 시작 (적지 않는다: HTML에 없다). 화면은 (cx, cy)를 가운데로 가로세로를 같은 배율로 그린다 (<see cref="CanvasMap"/>).
        /// 룰렛의 바퀴가 쓴다 (2026-12-01 현의 폰 확인, 고칠 것 4). <see cref="UniformEnd"/>까지.
        /// </summary>
        public void UniformBegin(double cx, double cy)
        {
            Cmds.Add(new CanvasCmd { Op = "uniform", A = new[] { cx, cy } });
        }

        /// <summary>같은 배율 구역의 끝 (적지 않는다).</summary>
        public void UniformEnd()
        {
            Cmds.Add(new CanvasCmd { Op = "uniformEnd", A = new double[0] });
        }

        /// <summary>HTML에 없는 유니티의 나눔 (층, 같은 배율 구역): <see cref="Log"/>에 적지 않는다.</summary>
        public static bool UnityOnly(string op)
        {
            return op == "layer" || op == "uniform" || op == "uniformEnd";
        }

        /// <summary>
        /// 캔버스 밖의 그림을 부른 자리 (HTML의 <c>Art.draw(c, …)</c>, <c>Art.light(c, …)</c>): 'art|인자…'. 수는 String(수), 참거짓은 true·false.
        /// 화면은 그리지 않는다 (유니티의 스프라이트가 따로 그린다).
        /// </summary>
        public void Mark(string name, params object[] args)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < args.Length; i++)
            {
                if (i > 0) sb.Append('|');
                object a = args[i];
                if (a is double d) sb.Append(JsNum.ToString(d));
                else if (a is int n) sb.Append(JsNum.ToString(n));
                else if (a is bool b) sb.Append(b ? "true" : "false");
                else sb.Append(Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture));
            }
            Cmds.Add(new CanvasCmd { Op = name, S = sb.ToString() });
        }

        // ───── 길 ─────

        public void BeginPath() { Op("beginPath"); }
        public void ClosePath() { Op("closePath"); }
        public void MoveTo(double x, double y) { Op("moveTo", x, y); }
        public void LineTo(double x, double y) { Op("lineTo", x, y); }
        public void QuadraticCurveTo(double cpx, double cpy, double x, double y) { Op("quadraticCurveTo", cpx, cpy, x, y); }
        public void BezierCurveTo(double c1x, double c1y, double c2x, double c2y, double x, double y) { Op("bezierCurveTo", c1x, c1y, c2x, c2y, x, y); }
        public void Arc(double x, double y, double r, double a0, double a1) { Op("arc", x, y, r, a0, a1); }
        public void Ellipse(double x, double y, double rx, double ry, double rot, double a0, double a1) { Op("ellipse", x, y, rx, ry, rot, a0, a1); }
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
        public void Rotate(double a) { Op("rotate", a); }
        /// <summary><c>ctx.transform(a, b, c, d, e, f)</c>: 지금 변환에 곱한다.</summary>
        public void Transform(double a, double b, double c, double d, double e, double f) { Op("transform", a, b, c, d, e, f); }

        /// <summary><c>ctx.fill(new Path2D(svg))</c>: 'fill|path2d:svg' (지금 길은 그대로 둔다).</summary>
        public void FillPath2D(string svg) { Cmds.Add(new CanvasCmd { Op = "fill", S = "path2d:" + svg }); }

        /// <summary><c>ctx.stroke(new Path2D(svg))</c>: 'stroke|path2d:svg'.</summary>
        public void StrokePath2D(string svg) { Cmds.Add(new CanvasCmd { Op = "stroke", S = "path2d:" + svg }); }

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

        /// <summary>그림 (HTML <c>ctx.drawImage(img, sx, sy, sw, sh, dx, dy, dw, dh)</c>). 그림의 이름: 'img:shadow', 'codex:종', 'c16:…'(빛깔을 입힌 칸), 'up:…'(4배로 키운 것).</summary>
        public void DrawImage(string img, double sx, double sy, double sw, double sh, double dx, double dy, double dw, double dh)
        {
            Cmds.Add(new CanvasCmd { Op = "drawImage", S = img, A = new[] { sx, sy, sw, sh, dx, dy, dw, dh } });
        }

        /// <summary>그림 (HTML <c>ctx.drawImage(img, dx, dy, dw, dh)</c>: 그림 전체). 'glow:r,g,b'(빛 알갱이), 'motif:…'(속성 문양).</summary>
        public void DrawImage(string img, double dx, double dy, double dw, double dh)
        {
            Cmds.Add(new CanvasCmd { Op = "drawImage", S = img, A = new[] { dx, dy, dw, dh } });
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
            bool first = true;
            for (int i = 0; i < Cmds.Count; i++)
            {
                CanvasCmd c = Cmds[i];
                if (UnityOnly(c.Op)) continue;          // 층과 같은 배율 구역은 유니티의 나눔이라 HTML에 없다
                if (!first) sb.Append('\n');
                first = false;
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
                if (c.Op == "addColorStop")
                {
                    sb.Append('|').Append(JsNum.ToString(c.A[0])).Append('|').Append(JsNum.ToString(c.A[1])).Append('|').Append(c.V);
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
