using System;
using System.Collections.Generic;
using PD.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// HTML 2D 캔버스에 부른 것(<see cref="Canvas2D"/>의 목록)을 이 요소 안에 그린다 (핀볼 판). 요소의 크기가 캔버스의 기기 픽셀 크기와 같다고 본다
    /// (HTML #board 352 × 447. 판 좌표를 가로세로 따로 늘리는 것은 목록 안의 setTransform이 한다).
    /// 변환(setTransform, translate, scale, save, restore), 길(moveTo, lineTo, arc, quadraticCurveTo, rect, closePath), fill, stroke, 점선, 잘라 내기(clip: 볼록한 다각형),
    /// 사제 배경(drawImage: 잘라 낸 모양의 그림 면), 글(fillText, strokeText: Label)을 옮긴다.
    /// 근사: 그라데이션은 칠하는 모양의 가운데에서 본 색 하나로 칠한다 (UI Toolkit의 Painter2D는 그라데이션 칠이 없다). clearRect는 매 장 처음에만 오므로 지우지 않는다.
    /// </summary>
    public sealed class Canvas2DView : VisualElement
    {
        // 글꼴의 위아래 (hhea, 1000 단위): Black Han Sans 790 / −210, Noto Sans KR 1160 / −288. 글의 기준선을 맞춘다
        const float DispAscent = 0.79f, DispDescent = 0.21f, BodyAscent = 1.16f, BodyDescent = 0.288f;

        /// <summary>사제 배경의 k번째 컷 (없으면 null: 그리지 않는다).</summary>
        public Func<int, Texture2D> Bg;

        struct M
        {
            public double A, B, C, D, E, F;
            public static M Identity { get { return new M { A = 1, D = 1 }; } }
            public Vector2 P(double x, double y) { return new Vector2((float)(A * x + C * y + E), (float)(B * x + D * y + F)); }
            public double Scale { get { return Math.Sqrt(Math.Abs(A * D - B * C)); } }
            public bool Inverse(out M inv)
            {
                double det = A * D - B * C;
                inv = Identity;
                if (Math.Abs(det) < 1e-12) return false;
                inv.A = D / det; inv.B = -B / det; inv.C = -C / det; inv.D = A / det;
                inv.E = -(inv.A * E + inv.C * F); inv.F = -(inv.B * E + inv.D * F);
                return true;
            }
        }

        struct State
        {
            public M Mx;
            public string Fill, Stroke, Font, Align, Cap, Join;
            public Grad2D FillGrad, StrokeGrad;
            public M FillGradM, StrokeGradM;
            public double Width, Alpha, DashOffset;
            public double[] Dash;
            public List<Vector2> Clip;
        }

        sealed class Sub
        {
            public readonly List<Vector2> Pts = new List<Vector2>();
            public bool Closed;
        }

        // 그릴 것 (Set에서 한 번 풀어 두고 generateVisualContent가 그린다)
        sealed class Prim
        {
            public int Kind;                    // 0 칠, 1 선, 2 그림
            public bool EvenOdd;                // 칠: 구멍이 있는 고리 (그라데이션의 띠)
            public readonly List<List<Vector2>> Polys = new List<List<Vector2>>();
            public Color Color;
            public float Width;
            public LineCap Cap;
            public LineJoin Join;
            public Texture2D Tex;
            public Rect ImgRect;                // 그림의 자리 (요소 좌표)
        }

        readonly List<Prim> _prims = new List<Prim>();
        readonly List<Label> _labels = new List<Label>();
        int _labelUsed;

        public Canvas2DView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>이번 장의 목록을 풀어 둔다 (글은 바로 놓고 길과 그림은 다시 그린다).</summary>
        public void Set(IList<Cmd2D> cmds)
        {
            _prims.Clear();
            _labelUsed = 0;
            Interpret(cmds);
            for (int i = _labelUsed; i < _labels.Count; i++) _labels[i].style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }

        // ───── 풀기 ─────

        void Interpret(IList<Cmd2D> cmds)
        {
            var st = new State { Mx = M.Identity, Fill = "#000000", Stroke = "#000000", Font = "10px body", Align = "start", Cap = "butt", Join = "miter", Width = 1, Alpha = 1 };
            var stack = new Stack<State>();
            var path = new List<Sub>();
            Sub cur = null;
            Vector2 last = Vector2.zero;
            string pendStroke = null;
            float pendWidth = 0;
            Color pendColor = Color.clear;
            foreach (Cmd2D c in cmds)
            {
                double[] a = c.A;
                switch (c.Op)
                {
                    case "set": SetProp(ref st, c); break;
                    case "save": stack.Push(Copy(st)); break;
                    case "restore": if (stack.Count > 0) st = stack.Pop(); break;
                    case "setTransform": st.Mx = new M { A = a[0], B = a[1], C = a[2], D = a[3], E = a[4], F = a[5] }; break;
                    case "translate": st.Mx.E += st.Mx.A * a[0] + st.Mx.C * a[1]; st.Mx.F += st.Mx.B * a[0] + st.Mx.D * a[1]; break;
                    case "scale": st.Mx.A *= a[0]; st.Mx.B *= a[0]; st.Mx.C *= a[1]; st.Mx.D *= a[1]; break;
                    case "setLineDash": st.Dash = a != null && a.Length > 0 ? (double[])a.Clone() : null; break;
                    case "beginPath": path = new List<Sub>(); cur = null; break;
                    case "moveTo":
                        cur = new Sub();
                        path.Add(cur);
                        last = st.Mx.P(a[0], a[1]);
                        cur.Pts.Add(last);
                        break;
                    case "lineTo":
                        last = st.Mx.P(a[0], a[1]);
                        if (cur == null) { cur = new Sub(); path.Add(cur); }
                        cur.Pts.Add(last);
                        break;
                    case "quadraticCurveTo":
                    {
                        Vector2 p0 = last, p1 = st.Mx.P(a[0], a[1]), p2 = st.Mx.P(a[2], a[3]);
                        if (cur == null) { cur = new Sub(); path.Add(cur); cur.Pts.Add(p1); p0 = p1; }
                        const int n = 8;
                        for (int i = 1; i <= n; i++)
                        {
                            float t = i / (float)n, u = 1 - t;
                            cur.Pts.Add(u * u * p0 + 2 * u * t * p1 + t * t * p2);
                        }
                        last = p2;
                        break;
                    }
                    case "arc":
                    {
                        double x = a[0], y = a[1], r = a[2], a0 = a[3], a1 = a[4];
                        bool ccw = c.V == "true";
                        double sweep;
                        if (!ccw) sweep = a1 - a0 >= 2 * Math.PI ? 2 * Math.PI : ((a1 - a0) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI);
                        else sweep = a0 - a1 >= 2 * Math.PI ? -2 * Math.PI : -(((a0 - a1) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI));
                        double rpx = r * st.Mx.Scale;
                        int n = Math.Max(3, Math.Min(160, (int)Math.Ceiling(Math.Abs(sweep) * Math.Max(rpx, 2) / 2.5)));
                        Vector2 start = st.Mx.P(x + r * Math.Cos(a0), y + r * Math.Sin(a0));
                        if (cur == null) { cur = new Sub(); path.Add(cur); }
                        cur.Pts.Add(start);
                        for (int i = 1; i <= n; i++)
                        {
                            double th = a0 + sweep * i / n;
                            cur.Pts.Add(st.Mx.P(x + r * Math.Cos(th), y + r * Math.Sin(th)));
                        }
                        last = cur.Pts[cur.Pts.Count - 1];
                        break;
                    }
                    case "rect":
                    {
                        var s = new Sub { Closed = true };
                        s.Pts.Add(st.Mx.P(a[0], a[1])); s.Pts.Add(st.Mx.P(a[0] + a[2], a[1])); s.Pts.Add(st.Mx.P(a[0] + a[2], a[1] + a[3])); s.Pts.Add(st.Mx.P(a[0], a[1] + a[3]));
                        path.Add(s);
                        cur = null;
                        last = s.Pts[0];
                        break;
                    }
                    case "closePath":
                        if (cur != null && cur.Pts.Count > 0)
                        {
                            cur.Closed = true;
                            last = cur.Pts[0];
                            cur = null;
                        }
                        break;
                    case "fill": FillPath(path, st); break;
                    case "stroke": StrokePath(path, st); break;
                    case "clip":
                        if (path.Count > 0 && path[0].Pts.Count >= 3) st.Clip = st.Clip != null ? ClipPoly(path[0].Pts, st.Clip) : new List<Vector2>(path[0].Pts);
                        break;
                    case "fillRect":
                    {
                        var s = new Sub { Closed = true };
                        s.Pts.Add(st.Mx.P(a[0], a[1])); s.Pts.Add(st.Mx.P(a[0] + a[2], a[1])); s.Pts.Add(st.Mx.P(a[0] + a[2], a[1] + a[3])); s.Pts.Add(st.Mx.P(a[0], a[1] + a[3]));
                        FillPath(new List<Sub> { s }, st);
                        break;
                    }
                    case "drawImage": Image(c, st); break;
                    case "strokeText":
                        pendStroke = c.S;
                        pendWidth = (float)st.Width;
                        pendColor = CssColor(st.Stroke, (float)st.Alpha);
                        break;
                    case "fillText":
                        Text(c, st, pendStroke == c.S ? pendWidth : 0, pendColor);
                        pendStroke = null;
                        break;
                }
            }
        }

        static State Copy(State s)
        {
            if (s.Clip != null) s.Clip = new List<Vector2>(s.Clip);
            return s;
        }

        static void SetProp(ref State st, Cmd2D c)
        {
            switch (c.S)
            {
                case "fillStyle": st.Fill = c.V; st.FillGrad = c.G; st.FillGradM = st.Mx; break;
                case "strokeStyle": st.Stroke = c.V; st.StrokeGrad = c.G; st.StrokeGradM = st.Mx; break;
                case "lineWidth": st.Width = c.A[0]; break;
                case "globalAlpha": st.Alpha = c.A[0]; break;
                case "lineDashOffset": st.DashOffset = c.A[0]; break;
                case "font": st.Font = c.V; break;
                case "textAlign": st.Align = c.V; break;
                case "lineCap": st.Cap = c.V; break;
                case "lineJoin": st.Join = c.V; break;
            }
        }

        // 그라데이션은 칠하는 모양의 가운데(요소 좌표)를 그라데이션의 좌표로 되돌려 그 자리의 색 하나로 칠한다 (근사)
        Color PaintColor(string css, Grad2D g, M gm, float alpha, List<List<Vector2>> polys)
        {
            if (g == null) return CssColor(css, alpha);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (List<Vector2> p in polys)
                foreach (Vector2 v in p) { x0 = Math.Min(x0, v.x); y0 = Math.Min(y0, v.y); x1 = Math.Max(x1, v.x); y1 = Math.Max(y1, v.y); }
            M inv;
            if (x0 > x1 || !gm.Inverse(out inv)) return CssColor(g.Colors.Count > 0 ? g.Colors[0] : "#000", alpha);
            Vector2 local = inv.P((x0 + x1) / 2, (y0 + y1) / 2);
            return GradColor(g, local.x, local.y, alpha);
        }

        static Color GradColor(Grad2D g, double x, double y, float alpha)
        {
            double t;
            double[] p = g.P;
            if (!g.Radial)
            {
                double dx = p[2] - p[0], dy = p[3] - p[1], len2 = dx * dx + dy * dy;
                t = len2 > 0 ? ((x - p[0]) * dx + (y - p[1]) * dy) / len2 : 0;
            }
            else
            {
                // 두 원 사이: 점이 t의 원 위에 있는 가장 큰 t (거칠게 0 ~ 1을 훑는다)
                t = 1;
                for (int i = 0; i <= 32; i++)
                {
                    double tt = i / 32.0, cx = p[0] + (p[3] - p[0]) * tt, cy = p[1] + (p[4] - p[1]) * tt, r = p[2] + (p[5] - p[2]) * tt;
                    if (Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) <= r) { t = tt; break; }
                }
            }
            t = Math.Max(0, Math.Min(1, t));
            if (g.Offsets.Count == 0) return Color.clear;
            int k = 0;
            while (k < g.Offsets.Count - 1 && g.Offsets[k + 1] < t) k++;
            Color c0 = CssColor(g.Colors[k], 1);
            if (k == g.Offsets.Count - 1 || t <= g.Offsets[k]) { c0.a *= alpha; return c0; }
            Color c1 = CssColor(g.Colors[k + 1], 1);
            double span = g.Offsets[k + 1] - g.Offsets[k];
            float u = span > 0 ? (float)((t - g.Offsets[k]) / span) : 0;
            Color c = Color.Lerp(c0, c1, u);
            c.a *= alpha;
            return c;
        }

        void FillPath(List<Sub> path, State st)
        {
            var prim = new Prim { Kind = 0 };
            foreach (Sub s in path)
            {
                if (s.Pts.Count < 3) continue;
                List<Vector2> poly = st.Clip != null ? ClipPoly(s.Pts, st.Clip) : new List<Vector2>(s.Pts);
                if (poly.Count >= 3) prim.Polys.Add(poly);
            }
            if (prim.Polys.Count == 0) return;
            if (st.FillGrad != null && prim.Polys.Count == 1 && GradBands(prim.Polys[0], st.FillGrad, st.Mx, (float)st.Alpha)) return;
            prim.Color = PaintColor(st.Fill, st.FillGrad, st.FillGradM, (float)st.Alpha, prim.Polys);
            if (prim.Color.a <= 0) return;
            _prims.Add(prim);
        }

        /// <summary>
        /// 큰 모양의 그라데이션 칠: 그라데이션을 띠 여럿으로 나눠 띠마다 그 가운데 색으로 칠한다 (선형은 줄에 수직인 띠, 원형은 고리).
        /// 작은 모양(못, 구슬)은 가운데 색 하나로 둔다 (false).
        /// </summary>
        bool GradBands(List<Vector2> poly, Grad2D g, M gm, float alpha)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (Vector2 v in poly) { x0 = Math.Min(x0, v.x); y0 = Math.Min(y0, v.y); x1 = Math.Max(x1, v.x); y1 = Math.Max(y1, v.y); }
            float size = Math.Max(x1 - x0, y1 - y0);
            if (size < 24 || g.Offsets.Count == 0) return false;
            double[] p = g.P;
            if (!g.Radial)
            {
                // 띠: t0 ~ t1 사이 (줄 p0 → p1에 수직). 끝 밖은 끝의 색
                double dx = p[2] - p[0], dy = p[3] - p[1], len = Math.Sqrt(dx * dx + dy * dy);
                if (len <= 0) return false;
                double nx = -dy / len * 1e5, ny = dx / len * 1e5;          // 줄에 수직, 아주 길게
                double lenPx = len * gm.Scale;
                int n = Math.Max(2, Math.Min(32, (int)Math.Ceiling(lenPx / 5)));
                for (int k = -1; k <= n; k++)
                {
                    double t0 = k < 0 ? -1e4 : (double)k / n, t1 = k == n ? 1e4 : (double)(k + 1) / n;
                    double tm = k < 0 ? 0 : k == n ? 1 : (t0 + t1) / 2;
                    double ax = p[0] + dx * t0, ay = p[1] + dy * t0, bx = p[0] + dx * t1, by = p[1] + dy * t1;
                    var band = new List<Vector2> { gm.P(ax - nx, ay - ny), gm.P(bx - nx, by - ny), gm.P(bx + nx, by + ny), gm.P(ax + nx, ay + ny) };
                    List<Vector2> part = ClipPoly(poly, band);
                    if (part.Count < 3) continue;
                    Color c = GradAt(g, tm, alpha);
                    if (c.a <= 0) continue;
                    var prim = new Prim { Kind = 0, Color = c };
                    prim.Polys.Add(part);
                    _prims.Add(prim);
                }
                return true;
            }
            // 원형: 원(t)의 가운데는 c0 → c1, 반지름은 r0 → r1. 원(0) 안은 처음 색, 원(1) 밖은 끝 색
            double r1px = Math.Max(p[2], p[5]) * gm.Scale;
            int m = Math.Max(2, Math.Min(32, (int)Math.Ceiling(r1px / 6)));
            if (!IsConvex(poly)) return false;
            Func<double, List<Vector2>> circle = t =>
            {
                double cx = p[0] + (p[3] - p[0]) * t, cy = p[1] + (p[4] - p[1]) * t, r = p[2] + (p[5] - p[2]) * t;
                double rpx = r * gm.Scale;
                int segs = Math.Max(12, Math.Min(96, (int)Math.Ceiling(rpx / 2)));
                var pts = new List<Vector2>(segs);
                for (int i = 0; i < segs; i++) { double th = 2 * Math.PI * i / segs; pts.Add(gm.P(cx + r * Math.Cos(th), cy + r * Math.Sin(th))); }
                return pts;
            };
            List<Vector2> outer = ClipPoly(circle(1), poly);
            Color cEnd = GradAt(g, 1, alpha);
            if (cEnd.a > 0)
            {
                var rest = new Prim { Kind = 0, Color = cEnd, EvenOdd = true };
                rest.Polys.Add(poly);
                if (outer.Count >= 3) rest.Polys.Add(outer);
                _prims.Add(rest);
            }
            List<Vector2> prev = outer;
            for (int k = m - 1; k >= 0; k--)
            {
                double t0 = (double)k / m, tm = (k + 0.5) / m;
                List<Vector2> inner = p[2] + (p[5] - p[2]) * t0 > 0 || k > 0 ? ClipPoly(circle(t0), poly) : new List<Vector2>();
                Color c = GradAt(g, tm, alpha);
                if (prev.Count >= 3 && c.a > 0)
                {
                    var ring = new Prim { Kind = 0, Color = c, EvenOdd = true };
                    ring.Polys.Add(prev);
                    if (inner.Count >= 3) ring.Polys.Add(inner);
                    _prims.Add(ring);
                }
                prev = inner;
            }
            Color c0 = GradAt(g, 0, alpha);
            if (prev.Count >= 3 && c0.a > 0)
            {
                var disk = new Prim { Kind = 0, Color = c0 };
                disk.Polys.Add(prev);
                _prims.Add(disk);
            }
            return true;
        }

        static bool IsConvex(List<Vector2> p)
        {
            int sign = 0;
            for (int i = 0; i < p.Count; i++)
            {
                float z = Side(p[i], p[(i + 1) % p.Count], p[(i + 2) % p.Count]);
                if (Math.Abs(z) < 1e-4f) continue;
                int sg = z > 0 ? 1 : -1;
                if (sign == 0) sign = sg;
                else if (sg != sign) return false;
            }
            return true;
        }

        static Color GradAt(Grad2D g, double t, float alpha)
        {
            t = Math.Max(0, Math.Min(1, t));
            int k = 0;
            while (k < g.Offsets.Count - 1 && g.Offsets[k + 1] < t) k++;
            Color c0 = CssColor(g.Colors[k], 1);
            if (k == g.Offsets.Count - 1 || t <= g.Offsets[k]) { c0.a *= alpha; return c0; }
            Color c1 = CssColor(g.Colors[k + 1], 1);
            double span = g.Offsets[k + 1] - g.Offsets[k];
            float u = span > 0 ? (float)((t - g.Offsets[k]) / span) : 0;
            Color c = Color.Lerp(c0, c1, u);
            c.a *= alpha;
            return c;
        }

        void StrokePath(List<Sub> path, State st)
        {
            var prim = new Prim { Kind = 1, Width = (float)(st.Width * st.Mx.Scale), Cap = st.Cap == "round" ? LineCap.Round : LineCap.Butt, Join = st.Join == "round" ? LineJoin.Round : st.Join == "bevel" ? LineJoin.Bevel : LineJoin.Miter };
            foreach (Sub s in path)
            {
                if (s.Pts.Count < 2) continue;
                var line = new List<Vector2>(s.Pts);
                if (s.Closed) line.Add(s.Pts[0]);
                List<List<Vector2>> parts = st.Dash != null ? Dash(line, st.Dash, st.DashOffset * st.Mx.Scale, st.Mx.Scale) : new List<List<Vector2>> { line };
                foreach (List<Vector2> part in parts)
                {
                    if (st.Clip == null) prim.Polys.Add(part);
                    else prim.Polys.AddRange(ClipLine(part, st.Clip));
                }
            }
            if (prim.Polys.Count == 0) return;
            prim.Color = PaintColor(st.Stroke, st.StrokeGrad, st.StrokeGradM, (float)st.Alpha, prim.Polys);
            if (prim.Color.a <= 0) return;
            _prims.Add(prim);
        }

        static List<List<Vector2>> Dash(List<Vector2> line, double[] dash, double offset, double scale)
        {
            var outp = new List<List<Vector2>>();
            double total = 0;
            foreach (double d in dash) total += d * scale;
            if (total <= 0) { outp.Add(line); return outp; }
            double pos = ((offset % total) + total) % total;
            int di = 0;
            double left = dash[0] * scale;
            while (pos > 0) { if (pos >= left) { pos -= left; di = (di + 1) % dash.Length; left = dash[di] * scale; } else { left -= pos; pos = 0; } }
            List<Vector2> curPart = di % 2 == 0 ? new List<Vector2> { line[0] } : null;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                double seg = Vector2.Distance(a, b), at = 0;
                while (seg - at > left)
                {
                    at += left;
                    Vector2 p = Vector2.Lerp(a, b, (float)(at / seg));
                    if (curPart != null) { curPart.Add(p); outp.Add(curPart); curPart = null; }
                    else curPart = new List<Vector2> { p };
                    di = (di + 1) % dash.Length;
                    left = dash[di] * scale;
                }
                left -= seg - at;
                if (curPart != null) curPart.Add(b);
            }
            if (curPart != null && curPart.Count >= 2) outp.Add(curPart);
            return outp;
        }

        // Sutherland–Hodgman: 볼록한 잘라 내기 모양으로 다각형을 자른다
        static List<Vector2> ClipPoly(List<Vector2> subject, List<Vector2> clip)
        {
            List<Vector2> output = new List<Vector2>(subject);
            float orient = Area(clip) >= 0 ? 1 : -1;
            for (int i = 0; i < clip.Count && output.Count > 0; i++)
            {
                Vector2 c0 = clip[i], c1 = clip[(i + 1) % clip.Count];
                var input = output;
                output = new List<Vector2>();
                for (int j = 0; j < input.Count; j++)
                {
                    Vector2 p = input[j], q = input[(j + 1) % input.Count];
                    bool pin = Side(c0, c1, p) * orient >= 0, qin = Side(c0, c1, q) * orient >= 0;
                    if (pin) output.Add(p);
                    if (pin != qin) output.Add(Cross(c0, c1, p, q));
                }
            }
            return output;
        }

        // 선을 볼록한 모양 안쪽 조각으로 (Cyrus–Beck)
        static List<List<Vector2>> ClipLine(List<Vector2> line, List<Vector2> clip)
        {
            var outp = new List<List<Vector2>>();
            float orient = Area(clip) >= 0 ? 1 : -1;
            List<Vector2> part = null;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float t0 = 0, t1 = 1;
                bool ok = true;
                for (int k = 0; k < clip.Count && ok; k++)
                {
                    Vector2 c0 = clip[k], c1 = clip[(k + 1) % clip.Count];
                    float sa = Side(c0, c1, a) * orient, sb = Side(c0, c1, b) * orient;
                    if (sa < 0 && sb < 0) ok = false;
                    else if (sa < 0) t0 = Math.Max(t0, sa / (sa - sb));
                    else if (sb < 0) t1 = Math.Min(t1, sa / (sa - sb));
                }
                if (!ok || t0 > t1) { if (part != null && part.Count >= 2) outp.Add(part); part = null; continue; }
                Vector2 pa = Vector2.Lerp(a, b, t0), pb = Vector2.Lerp(a, b, t1);
                if (part == null || t0 > 0) { if (part != null && part.Count >= 2) outp.Add(part); part = new List<Vector2> { pa }; }
                part.Add(pb);
                if (t1 < 1) { outp.Add(part); part = null; }
            }
            if (part != null && part.Count >= 2) outp.Add(part);
            return outp;
        }

        static float Area(List<Vector2> p)
        {
            float s = 0;
            for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count]; s += a.x * b.y - b.x * a.y; }
            return s;
        }

        static float Side(Vector2 a, Vector2 b, Vector2 p)
        {
            return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        }

        static Vector2 Cross(Vector2 a, Vector2 b, Vector2 p, Vector2 q)
        {
            float s1 = Side(a, b, p), s2 = Side(a, b, q);
            float t = s1 / (s1 - s2);
            return Vector2.Lerp(p, q, t);
        }

        void Image(Cmd2D c, State st)
        {
            if (Bg == null || c.S == null || !c.S.StartsWith("bg:", StringComparison.Ordinal)) return;
            Texture2D s = Bg(int.Parse(c.S.Substring(3), System.Globalization.CultureInfo.InvariantCulture));
            if (s == null) return;
            Vector2 p0 = st.Mx.P(c.A[0], c.A[1]), p1 = st.Mx.P(c.A[0] + c.A[2], c.A[1] + c.A[3]);
            var rect = new List<Vector2> { p0, new Vector2(p1.x, p0.y), p1, new Vector2(p0.x, p1.y) };
            List<Vector2> poly = st.Clip != null ? ClipPoly(rect, st.Clip) : rect;
            if (poly.Count < 3) return;
            var prim = new Prim { Kind = 2, Tex = s, ImgRect = new Rect(p0.x, p0.y, p1.x - p0.x, p1.y - p0.y), Color = new Color(1, 1, 1, (float)st.Alpha) };
            prim.Polys.Add(poly);
            _prims.Add(prim);
        }

        void Text(Cmd2D c, State st, float outline, Color outlineColor)
        {
            Label l;
            if (_labelUsed < _labels.Count) l = _labels[_labelUsed];
            else
            {
                l = new Label();
                l.AddToClassList("pd-dtext");
                l.pickingMode = PickingMode.Ignore;
                _labels.Add(l);
                Add(l);
            }
            _labelUsed++;
            float size = 10;
            string f = st.Font ?? "";
            int px = f.IndexOf("px", StringComparison.Ordinal);
            if (px > 0) size = (float)JsNum.Parse(f.Substring(0, px));
            bool disp = !f.EndsWith("body", StringComparison.Ordinal);
            float sx = (float)Math.Sqrt(st.Mx.A * st.Mx.A + st.Mx.B * st.Mx.B), sy = (float)Math.Sqrt(st.Mx.C * st.Mx.C + st.Mx.D * st.Mx.D);
            float fs = size * sy;
            float asc = (disp ? DispAscent : BodyAscent) * fs, h = (disp ? DispAscent + DispDescent : BodyAscent + BodyDescent) * fs;
            Vector2 at = st.Mx.P(c.A[0], c.A[1]);
            bool left = st.Align == "left" || st.Align == "start";
            const float Wide = 1000;
            l.text = c.S;
            l.EnableInClassList("disp", disp);
            l.EnableInClassList("body", !disp);
            l.style.display = fs > 0.5f ? DisplayStyle.Flex : DisplayStyle.None;
            l.style.fontSize = Math.Max(1, fs);
            l.style.color = CssColor(st.Fill, (float)st.Alpha);
            l.style.top = at.y - asc;
            l.style.height = h;
            l.style.left = at.x - Wide;
            l.style.width = Wide * 2;
            l.style.paddingLeft = left ? Wide : 0;
            l.style.unityTextAlign = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            l.style.scale = new Scale(new Vector2(sy > 0 ? sx / sy : 1, 1));
            l.style.unityTextOutlineWidth = outline > 0 ? outline / 2 * sy : 0;
            outlineColor.a *= (float)st.Alpha;
            l.style.unityTextOutlineColor = outlineColor;
        }

        // ───── 그리기 ─────

        void Draw(MeshGenerationContext mgc)
        {
            Painter2D p = mgc.painter2D;
            foreach (Prim prim in _prims)
            {
                if (prim.Kind == 0)
                {
                    p.fillColor = prim.Color;
                    p.BeginPath();
                    foreach (List<Vector2> poly in prim.Polys)
                    {
                        p.MoveTo(poly[0]);
                        for (int i = 1; i < poly.Count; i++) p.LineTo(poly[i]);
                        p.ClosePath();
                    }
                    p.Fill(prim.EvenOdd ? FillRule.OddEven : FillRule.NonZero);
                }
                else if (prim.Kind == 1)
                {
                    p.strokeColor = prim.Color;
                    p.lineWidth = Math.Max(0.5f, prim.Width);
                    p.lineCap = prim.Cap;
                    p.lineJoin = prim.Join;
                    p.BeginPath();
                    foreach (List<Vector2> line in prim.Polys)
                    {
                        p.MoveTo(line[0]);
                        for (int i = 1; i < line.Count; i++) p.LineTo(line[i]);
                    }
                    p.Stroke();
                }
                else DrawImage(mgc, prim);
            }
        }

        static void DrawImage(MeshGenerationContext mgc, Prim prim)
        {
            List<Vector2> poly = prim.Polys[0];
            Texture2D tex = prim.Tex;
            if (tex == null || poly.Count < 3) return;
            MeshWriteData mwd = mgc.Allocate(poly.Count, (poly.Count - 2) * 3, tex);
            var verts = new Vertex[poly.Count];
            Rect ir = prim.ImgRect;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 v = poly[i];
                float u = ir.width != 0 ? (v.x - ir.x) / ir.width : 0, w = ir.height != 0 ? (v.y - ir.y) / ir.height : 0;
                float tu = u, tv = 1 - w;                                         // 그림은 아래가 0
                verts[i] = new Vertex
                {
                    position = new Vector3(v.x, v.y, Vertex.nearZ),
                    tint = prim.Color,
                    uv = new Vector2(tu, tv)                              // 유니티 6.3은 그림 안의 자리를 스스로 옮긴다 (uvRegion은 쓰지 않는다)
                };
            }
            // UI Toolkit은 화면(아래로 +y)에서 시계 방향의 삼각형을 그린다. 넓이가 음이면 거꾸로 돈다
            bool cw = Area(poly) >= 0;
            var idx = new ushort[(poly.Count - 2) * 3];
            for (int i = 0; i < poly.Count - 2; i++)
            {
                idx[i * 3] = 0;
                idx[i * 3 + 1] = (ushort)(cw ? i + 1 : i + 2);
                idx[i * 3 + 2] = (ushort)(cw ? i + 2 : i + 1);
            }
            mwd.SetAllVertices(verts);
            mwd.SetAllIndices(idx);
        }

        // ───── 색 ─────

        static readonly Dictionary<string, Color> ColorCache = new Dictionary<string, Color>(StringComparer.Ordinal);

        /// <summary>CSS 색 (#rgb, #rrggbb, rgb(), rgba()) × globalAlpha.</summary>
        public static Color CssColor(string css, float alpha)
        {
            if (string.IsNullOrEmpty(css)) return new Color(0, 0, 0, 0);
            Color c;
            if (!ColorCache.TryGetValue(css, out c))
            {
                double[] v;
                try
                {
                    v = CssGradient.Color(css.Replace(" ", ""), out int _);
                }
                catch (FormatException)
                {
                    v = new double[] { 0, 0, 0, 1 };
                }
                c = new Color((float)v[0], (float)v[1], (float)v[2], (float)v[3]);
                ColorCache[css] = c;
            }
            c.a *= alpha;
            return c;
        }
    }
}
