using System;
using System.Collections.Generic;
using System.Globalization;
using PD.Core;

namespace PD.Game
{
    /// <summary>캐릭터 그림 한 칸의 크기 (화소)와 발 자리, 배율 1에서 화소 하나의 판 길이 (<see cref="SceneMesh.ArtOf"/>).</summary>
    public struct ArtFrame
    {
        public double W, H, PivotX, PivotY, UnitPerPx;
    }

    /// <summary>
    /// 캔버스에 적은 것(<see cref="CanvasRec"/>) 가운데 한 층을 삼각형으로 바꾼다 (UnityEngine을 쓰지 않는다. 유니티는 DungeonMeshLayer가 세계의 메시로 그린다).
    /// 던전 장면의 바닥 층(1: 벽, 타일 판, 횃불, 기운, 테두리, 그림자, 등급 고리와 빛)과 장면 위 층(2: 컷인의 띠)을 스프라이트의 뒤·앞에 그리려고 둔다.
    /// 좌표는 판 좌표(캔버스의 설계 좌표), 색은 sRGB 0 ~ 1과 알파 (곱하지 않은 알파). 섞는 법(보통·lighter)과 그림이 같은 것끼리 이어 <see cref="Runs"/>로 낸다 (차례대로 그린다).
    /// <para>되는 것: save·restore, translate·scale·rotate, globalAlpha, globalCompositeOperation(source-over, lighter), fillStyle·strokeStyle(#rgb, #rrggbb, #rrggbbaa, rgb(), rgba(),
    /// 그라데이션 grad:번호), 길(moveTo, lineTo, closePath, rect, arc, ellipse(기울기 포함), quadraticCurveTo, bezierCurveTo), fill, stroke, fillRect, strokeRect, clip(볼록한 길만),
    /// 선형 그라데이션(멈춤 사이를 넷으로 더 나눠 sRGB의 섞기에 가깝게), 같은 가운데의 원형 그라데이션(고리 64조각), 그림(drawImage: 그림자, 빛 알갱이 glow:, 속성 문양 motif:,
    /// U4-d3b의 파편 frag:, 불티 ember:, 빛기둥 pillar:, 돔 dome:), 캐릭터 그림('art|…', <see cref="ArtOf"/>가 있으면).</para>
    /// <para>근사: 볼록한 길은 부채꼴로, 볼록하지 않은 길(초승달, 물방울, 붓, 별)은 귀 자르기로 나눈다 (꼬인 길은 0이 아닌 감김과 다를 수 있다). 선의 이음은 뾰족(miter, 4배까지), 끝은 lineCap이 'round'면 반원, 아니면 자른 끝(butt): HTML의 이음은 둥글다.
    /// 반투명한 선이 겹치는 곳은 두 번 칠해진다 (캔버스는 한 번). shadowBlur는 가우스 흐림의 진하기를 넓이가 다른 옅은 띠 다섯으로 맞춘다 (<see cref="DevicePerUnit"/>). 안티에일리어싱 없음.</para>
    /// </summary>
    public sealed class SceneMesh
    {
        public struct Vtx
        {
            public double X, Y;
            public float R, G, B, A;
            public float U, V;
        }

        /// <summary>같은 섞는 법과 그림으로 잇달아 그리는 삼각형 (세 꼭짓점씩). Tex: ""(흰 그림), "img:shadow", "glow:r,g,b", "motif:…", "art:캐릭터".</summary>
        public sealed class Run
        {
            public bool Add;
            public string Tex = "";
            public readonly List<Vtx> Tris = new List<Vtx>();
        }

        public readonly List<Run> Runs = new List<Run>();

        /// <summary>판 좌표 1의 기기 화소 (shadowBlur는 기기 화소라 판 좌표로 바꿀 때 쓴다. HTML: 캔버스의 setTransform 배율).</summary>
        public double DevicePerUnit = 2;
        /// <summary>캐릭터 그림('art|id|x|y|배율|…')의 칸 (없으면 그리지 않는다: 바닥 층의 캐릭터는 스프라이트가 그린다).</summary>
        public Func<string, ArtFrame?> ArtOf;

        struct P
        {
            public double X, Y;
            public float U, V;

            public P(double x, double y)
            {
                X = x;
                Y = y;
                U = 0;
                V = 0;
            }
        }

        struct Col
        {
            public float R, G, B, A;
        }

        sealed class Grad
        {
            public bool Radial;
            public double X0, Y0, R0, X1, Y1, R1;
            public readonly List<KeyValuePair<double, Col>> Stops = new List<KeyValuePair<double, Col>>();
        }

        struct M
        {
            public double A, B, C, D, E, F;   // x' = A x + C y + E, y' = B x + D y + F
        }

        struct State
        {
            public M T;
            public Col Fill, Stroke, ShadowColor;
            public int FillGrad, StrokeGrad;
            public double LineWidth, Alpha, ShadowBlur;
            public bool Add, RoundCap, RoundJoin;
            public List<P> Clip;
        }

        readonly Dictionary<int, Grad> _grads = new Dictionary<int, Grad>();
        readonly List<List<P>> _path = new List<List<P>>();
        readonly List<bool> _closed = new List<bool>();
        State _st;

        /// <summary>모든 삼각형의 수 (확인용).</summary>
        public int TriangleCount
        {
            get
            {
                int n = 0;
                foreach (Run r in Runs) n += r.Tris.Count / 3;
                return n;
            }
        }

        /// <summary>목록에서 <paramref name="layer"/> 층의 그리기만 삼각형으로 (상태는 모든 층에서 따른다).</summary>
        public void Build(List<CanvasCmd> cmds, int layer)
        {
            Runs.Clear();
            _grads.Clear();
            _path.Clear();
            _closed.Clear();
            _st = new State { T = new M { A = 1, D = 1 }, Fill = Black, Stroke = Black, LineWidth = 1, Alpha = 1 };
            var stack = new Stack<State>();
            int cur = 0, grads = 0;
            foreach (CanvasCmd c in cmds)
            {
                double[] a = c.A;
                bool on = cur == layer;
                switch (c.Op)
                {
                    case "layer": cur = (int)a[0]; break;
                    case "save": stack.Push(_st); break;
                    case "restore": if (stack.Count > 0) _st = stack.Pop(); break;
                    case "translate": Translate(a[0], a[1]); break;
                    case "scale": ScaleT(a[0], a[1]); break;
                    case "rotate": Rotate(a[0]); break;
                    case "transform": TransformT(a[0], a[1], a[2], a[3], a[4], a[5]); break;
                    case "set": SetProp(c); break;
                    case "createLinearGradient": _grads[++grads] = new Grad { X0 = a[0], Y0 = a[1], X1 = a[2], Y1 = a[3] }; break;
                    case "createRadialGradient": _grads[++grads] = new Grad { Radial = true, X0 = a[0], Y0 = a[1], R0 = a[2], X1 = a[3], Y1 = a[4], R1 = a[5] }; break;
                    case "addColorStop":
                    {
                        Grad g;
                        if (_grads.TryGetValue((int)a[0], out g)) g.Stops.Add(new KeyValuePair<double, Col>(a[1], ParseColor(c.V)));
                        break;
                    }
                    case "beginPath": _path.Clear(); _closed.Clear(); break;
                    case "moveTo": NewSub(Tp(a[0], a[1])); break;
                    case "lineTo": LineTo(Tp(a[0], a[1])); break;
                    case "closePath": if (_closed.Count > 0) _closed[_closed.Count - 1] = true; break;
                    case "rect":
                        NewSub(Tp(a[0], a[1]));
                        LineTo(Tp(a[0] + a[2], a[1]));
                        LineTo(Tp(a[0] + a[2], a[1] + a[3]));
                        LineTo(Tp(a[0], a[1] + a[3]));
                        _closed[_closed.Count - 1] = true;
                        NewSub(Tp(a[0], a[1]));
                        break;
                    case "arc": Ellipse(a[0], a[1], a[2], a[2], a[3], a[4], 0); break;
                    case "ellipse": Ellipse(a[0], a[1], a[2], a[3], a[5], a[6], a[4]); break;
                    case "quadraticCurveTo": Quad(a[0], a[1], a[2], a[3]); break;
                    case "bezierCurveTo": Cubic(a[0], a[1], a[2], a[3], a[4], a[5]); break;
                    case "clip": ClipPath(); break;
                    case "fill": if (on) { if (c.S != null) Path2D(c.S, true); else FillPath(); } break;
                    case "stroke": if (on) { if (c.S != null) Path2D(c.S, false); else StrokePath(); } break;
                    case "fillRect": if (on) FillPoly(RectPoly(a[0], a[1], a[2], a[3])); break;
                    case "strokeRect": if (on) StrokePoly(RectPoly(a[0], a[1], a[2], a[3]), true); break;
                    case "drawImage": if (on) Image(c.S, a); break;
                    case "art": if (on && ArtOf != null) Art(c.S); break;
                }
            }
        }

        static readonly Col Black = new Col { A = 1 };

        // ───── 변환 ─────

        void Translate(double x, double y)
        {
            _st.T.E += _st.T.A * x + _st.T.C * y;
            _st.T.F += _st.T.B * x + _st.T.D * y;
        }

        void ScaleT(double x, double y)
        {
            _st.T.A *= x;
            _st.T.B *= x;
            _st.T.C *= y;
            _st.T.D *= y;
        }

        void Rotate(double r)
        {
            double cs = Math.Cos(r), sn = Math.Sin(r);
            M t = _st.T;
            _st.T.A = t.A * cs + t.C * sn;
            _st.T.B = t.B * cs + t.D * sn;
            _st.T.C = -t.A * sn + t.C * cs;
            _st.T.D = -t.B * sn + t.D * cs;
        }

        void TransformT(double a, double b, double c, double d, double e, double f)
        {
            M t = _st.T;
            _st.T.A = t.A * a + t.C * b;
            _st.T.B = t.B * a + t.D * b;
            _st.T.C = t.A * c + t.C * d;
            _st.T.D = t.B * c + t.D * d;
            _st.T.E = t.A * e + t.C * f + t.E;
            _st.T.F = t.B * e + t.D * f + t.F;
        }

        /// <summary>
        /// <c>ctx.fill(path)</c>, <c>ctx.stroke(path)</c>: 'path2d:SVG 길'(<see cref="CanvasRec.FillPath2D"/>)을 지금 변환으로 칠한다. 지금 길(beginPath부터 쌓은 것)은 그대로 둔다.
        /// </summary>
        void Path2D(string src, bool fill)
        {
            if (!src.StartsWith("path2d:", StringComparison.Ordinal)) return;
            var keep = new List<List<P>>(_path);
            var keepClosed = new List<bool>(_closed);
            _path.Clear();
            _closed.Clear();
            foreach (FxSprites.SubPath sp in FxSprites.SubPaths(src.Substring(7), 0, 0, 1))
            {
                if (sp.Pts.Count == 0) continue;
                NewSub(Tp(sp.Pts[0][0], sp.Pts[0][1]));
                for (int i = 1; i < sp.Pts.Count; i++) LineTo(Tp(sp.Pts[i][0], sp.Pts[i][1]));
                if (sp.Closed) _closed[_closed.Count - 1] = true;
            }
            if (fill) FillPath();
            else StrokePath();
            _path.Clear();
            _closed.Clear();
            _path.AddRange(keep);
            _closed.AddRange(keepClosed);
        }

        P Tp(double x, double y)
        {
            M t = _st.T;
            return new P(t.A * x + t.C * y + t.E, t.B * x + t.D * y + t.F);
        }

        /// <summary>기기 좌표 → 지금 변환의 사용자 좌표.</summary>
        static void Inv(M t, double x, double y, out double ux, out double uy)
        {
            double det = t.A * t.D - t.B * t.C;
            if (Math.Abs(det) < 1e-18) { ux = x; uy = y; return; }
            double dx = x - t.E, dy = y - t.F;
            ux = (t.D * dx - t.C * dy) / det;
            uy = (-t.B * dx + t.A * dy) / det;
        }

        double LineScale
        {
            get { return Math.Sqrt(Math.Abs(_st.T.A * _st.T.D - _st.T.B * _st.T.C)); }
        }

        // ───── 상태 ─────

        void SetProp(CanvasCmd c)
        {
            switch (c.S)
            {
                case "fillStyle": SetPaint(c.V, out _st.Fill, out _st.FillGrad); break;
                case "strokeStyle": SetPaint(c.V, out _st.Stroke, out _st.StrokeGrad); break;
                case "lineWidth": if (c.A != null && c.A[0] > 0) _st.LineWidth = c.A[0]; break;
                case "globalAlpha": if (c.A != null && c.A[0] >= 0 && c.A[0] <= 1) _st.Alpha = c.A[0]; break;
                case "shadowBlur": _st.ShadowBlur = c.A != null ? c.A[0] : 0; break;
                case "shadowColor": _st.ShadowColor = ParseColor(c.V); break;
                case "lineCap": _st.RoundCap = c.V == "round"; break;
                case "lineJoin": _st.RoundJoin = c.V == "round"; break;
                case "globalCompositeOperation":
                    if (c.V == "lighter") _st.Add = true;
                    else if (c.V == "source-over") _st.Add = false;
                    break;
            }
        }

        void SetPaint(string v, out Col col, out int grad)
        {
            grad = 0;
            col = Black;
            if (v != null && v.StartsWith("grad:", StringComparison.Ordinal)) grad = int.Parse(v.Substring(5), CultureInfo.InvariantCulture);
            else col = ParseColor(v);
        }

        /// <summary>CSS 색 (#rgb, #rrggbb, #rrggbbaa, rgb(), rgba()). 모르는 글이면 검정.</summary>
        static Col ParseColor(string s)
        {
            if (string.IsNullOrEmpty(s)) return Black;
            s = s.Trim();
            if (s[0] == '#')
            {
                string h = s.Substring(1);
                if (h.Length == 3) h = new string(new[] { h[0], h[0], h[1], h[1], h[2], h[2] });
                if (h.Length == 6 || h.Length == 8)
                {
                    int r = Convert.ToInt32(h.Substring(0, 2), 16), g = Convert.ToInt32(h.Substring(2, 2), 16), b = Convert.ToInt32(h.Substring(4, 2), 16);
                    int al = h.Length == 8 ? Convert.ToInt32(h.Substring(6, 2), 16) : 255;
                    return new Col { R = r / 255f, G = g / 255f, B = b / 255f, A = al / 255f };
                }
                return Black;
            }
            int open = s.IndexOf('('), close = s.LastIndexOf(')');
            if (open > 0 && close > open)
            {
                string[] p = s.Substring(open + 1, close - open - 1).Split(',');
                if (p.Length >= 3)
                {
                    double r = JsNum.Parse(p[0].Trim()), g = JsNum.Parse(p[1].Trim()), b = JsNum.Parse(p[2].Trim()), al = p.Length >= 4 ? JsNum.Parse(p[3].Trim()) : 1;
                    return new Col { R = (float)(Clamp(r, 0, 255) / 255), G = (float)(Clamp(g, 0, 255) / 255), B = (float)(Clamp(b, 0, 255) / 255), A = (float)Clamp(al, 0, 1) };
                }
            }
            return Black;
        }

        static double Clamp(double v, double lo, double hi)
        {
            return double.IsNaN(v) ? lo : v < lo ? lo : v > hi ? hi : v;
        }

        // ───── 길 ─────

        void NewSub(P p)
        {
            _path.Add(new List<P> { p });
            _closed.Add(false);
        }

        void LineTo(P p)
        {
            if (_path.Count == 0) NewSub(p);
            else _path[_path.Count - 1].Add(p);
        }

        List<P> Last
        {
            get { return _path.Count > 0 ? _path[_path.Count - 1] : null; }
        }

        /// <summary>캔버스의 arc·ellipse (시계 방향): 끝 − 처음이 2π 이상이면 온 둘레, 음수면 2π를 더한 만큼 (캔버스와 같다). rot는 타원의 기울기.</summary>
        void Ellipse(double cx, double cy, double rx, double ry, double a0, double a1, double rot)
        {
            double span = a1 - a0;
            bool full = Math.Abs(span) >= Math.PI * 2 - 1e-9;
            if (full) span = Math.PI * 2;
            else if (span < 0) span += Math.PI * 2;
            double rc = Math.Cos(rot), rs = Math.Sin(rot);
            double rDev = Math.Max(Math.Abs(rx), Math.Abs(ry)) * Math.Max(LineScale, Math.Max(Math.Abs(_st.T.A) + Math.Abs(_st.T.C), Math.Abs(_st.T.B) + Math.Abs(_st.T.D)));
            int n = (int)Math.Max(8, Math.Min(96, Math.Ceiling(Math.Abs(span) / (Math.PI * 2) * Math.Max(16, rDev * 1.6))));
            for (int i = 0; i <= n; i++)
            {
                if (full && i == n) break;
                double ang = a0 + span * i / n, ex = Math.Cos(ang) * rx, ey = Math.Sin(ang) * ry;
                P p = Tp(cx + rc * ex - rs * ey, cy + rs * ex + rc * ey);
                if (i == 0 && (Last == null || Last.Count == 0)) NewSub(p);
                else LineTo(p);
            }
            if (full && _closed.Count > 0) _closed[_closed.Count - 1] = true;
        }

        void Quad(double cpx, double cpy, double x, double y)
        {
            List<P> l = Last;
            if (l == null || l.Count == 0)
            {
                NewSub(Tp(cpx, cpy));
                l = Last;
            }
            P s = l[l.Count - 1], c = Tp(cpx, cpy), e = Tp(x, y);
            for (int i = 1; i <= 8; i++)
            {
                double t = i / 8.0, u = 1 - t;
                l.Add(new P(u * u * s.X + 2 * u * t * c.X + t * t * e.X, u * u * s.Y + 2 * u * t * c.Y + t * t * e.Y));
            }
        }

        void Cubic(double c1x, double c1y, double c2x, double c2y, double x, double y)
        {
            List<P> l = Last;
            if (l == null || l.Count == 0)
            {
                NewSub(Tp(c1x, c1y));
                l = Last;
            }
            P s = l[l.Count - 1], c1 = Tp(c1x, c1y), c2 = Tp(c2x, c2y), e = Tp(x, y);
            for (int i = 1; i <= 16; i++)
            {
                double t = i / 16.0, u = 1 - t;
                l.Add(new P(u * u * u * s.X + 3 * u * u * t * c1.X + 3 * u * t * t * c2.X + t * t * t * e.X, u * u * u * s.Y + 3 * u * u * t * c1.Y + 3 * u * t * t * c2.Y + t * t * t * e.Y));
            }
        }

        List<P> RectPoly(double x, double y, double w, double h)
        {
            return new List<P> { Tp(x, y), Tp(x + w, y), Tp(x + w, y + h), Tp(x, y + h) };
        }

        void ClipPath()
        {
            List<P> poly = null;
            foreach (List<P> sp in _path)
                if (sp.Count >= 3)
                {
                    poly = Dedup(sp);
                    break;
                }
            if (poly == null) { _st.Clip = new List<P>(); return; }
            _st.Clip = _st.Clip == null ? poly : ClipConvex(poly, _st.Clip);
        }

        /// <summary>잇달아 같은 점을 뺀다. <paramref name="closed"/>면 끝이 처음과 같을 때 끝도 뺀다 (열린 선은 처음으로 돌아오는 조각을 남긴다).</summary>
        static List<P> Dedup(List<P> sp, bool closed = true)
        {
            var o = new List<P>();
            foreach (P p in sp)
                if (o.Count == 0 || Math.Abs(o[o.Count - 1].X - p.X) > 1e-9 || Math.Abs(o[o.Count - 1].Y - p.Y) > 1e-9) o.Add(p);
            if (closed && o.Count > 1 && Math.Abs(o[0].X - o[o.Count - 1].X) <= 1e-9 && Math.Abs(o[0].Y - o[o.Count - 1].Y) <= 1e-9) o.RemoveAt(o.Count - 1);
            return o;
        }

        // ───── 내보내기 ─────

        List<Vtx> Out(string tex)
        {
            Run last = Runs.Count > 0 ? Runs[Runs.Count - 1] : null;
            if (last == null || last.Add != _st.Add || last.Tex != tex)
            {
                last = new Run { Add = _st.Add, Tex = tex };
                Runs.Add(last);
            }
            return last.Tris;
        }

        static void Add(List<Vtx> list, P p, Col c)
        {
            list.Add(new Vtx { X = p.X, Y = p.Y, R = c.R, G = c.G, B = c.B, A = c.A, U = p.U, V = p.V });
        }

        // ───── 칠하기 ─────

        void FillPath()
        {
            foreach (List<P> sp in _path)
                if (sp.Count >= 3) FillPoly(Dedup(sp));
        }

        void FillPoly(List<P> poly)
        {
            if (poly.Count < 3) return;
            if (!Convex(poly))
            {
                foreach (List<P> tri in Triangulate(poly)) FillConvex(tri);
                return;
            }
            FillConvex(poly);
        }

        /// <summary>볼록한 길 하나를 칠한다 (자르기, 그라데이션, 단색).</summary>
        void FillConvex(List<P> poly)
        {
            if (poly.Count < 3) return;
            if (_st.Clip != null) poly = ClipConvex(poly, _st.Clip);
            if (poly.Count < 3) return;
            Grad g;
            if (_st.FillGrad != 0 && _grads.TryGetValue(_st.FillGrad, out g) && g.Stops.Count > 0)
            {
                if (g.Radial) FillRadial(poly, g);
                else FillLinear(poly, g);
                return;
            }
            if (_st.FillGrad != 0) return;   // 멈춤이 없는 그라데이션은 칠하지 않는다 (캔버스: 투명)
            Fan(poly, _st.Fill, _st.Alpha);
        }

        void Fan(List<P> poly, Col col, double alpha)
        {
            var c = new Col { R = col.R, G = col.G, B = col.B, A = (float)(col.A * alpha) };
            if (c.A <= 0 || poly.Count < 3) return;
            List<Vtx> o = Out("");
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                Add(o, poly[0], c);
                Add(o, poly[i], c);
                Add(o, poly[i + 1], c);
            }
        }

        static List<KeyValuePair<double, Col>> Sorted(Grad g)
        {
            var s = new List<KeyValuePair<double, Col>>(g.Stops);
            var idx = new List<int>();
            for (int i = 0; i < s.Count; i++) idx.Add(i);
            idx.Sort((a, b) => s[a].Key != s[b].Key ? s[a].Key.CompareTo(s[b].Key) : a - b);   // 같은 자리의 멈춤은 넣은 차례 (캔버스와 같다)
            var o = new List<KeyValuePair<double, Col>>();
            foreach (int i in idx) o.Add(s[i]);
            return o;
        }

        static Col At(List<KeyValuePair<double, Col>> s, double t)
        {
            if (t <= s[0].Key) return s[0].Value;
            if (t >= s[s.Count - 1].Key) return s[s.Count - 1].Value;
            for (int i = 0; i + 1 < s.Count; i++)
            {
                double a = s[i].Key, b = s[i + 1].Key;
                if (t >= a && t <= b)
                {
                    double k = b > a ? (t - a) / (b - a) : 1;
                    Col x = s[i].Value, y = s[i + 1].Value;
                    return new Col { R = (float)(x.R + (y.R - x.R) * k), G = (float)(x.G + (y.G - x.G) * k), B = (float)(x.B + (y.B - x.B) * k), A = (float)(x.A + (y.A - x.A) * k) };
                }
            }
            return s[s.Count - 1].Value;
        }

        /// <summary>선형 그라데이션 (사용자 좌표에서 정한 것): 길을 멈춤의 줄(넷으로 더 나눔)로 잘라 조각마다 꼭짓점의 색을 준다.</summary>
        void FillLinear(List<P> poly, Grad g)
        {
            List<KeyValuePair<double, Col>> s = Sorted(g);
            double dx = g.X1 - g.X0, dy = g.Y1 - g.Y0, dd = dx * dx + dy * dy;
            if (dd <= 0) return;                     // 캔버스: 길이가 0인 선형 그라데이션은 칠하지 않는다
            M t = _st.T;
            Func<P, double> tOf = p =>
            {
                double ux, uy;
                Inv(t, p.X, p.Y, out ux, out uy);
                return ((ux - g.X0) * dx + (uy - g.Y0) * dy) / dd;
            };
            var cuts = new List<double>();
            for (int i = 0; i < s.Count; i++)
            {
                cuts.Add(s[i].Key);
                if (i + 1 < s.Count)
                    for (int k = 1; k < 4; k++) cuts.Add(s[i].Key + (s[i + 1].Key - s[i].Key) * k / 4);
            }
            List<Vtx> o = Out("");
            double lo = double.NegativeInfinity;
            for (int i = 0; i <= cuts.Count; i++)
            {
                double hi = i < cuts.Count ? cuts[i] : double.PositiveInfinity;
                if (hi <= lo) { lo = hi; continue; }
                List<P> piece = poly;
                double l0 = lo, h0 = hi;
                if (!double.IsNegativeInfinity(lo)) piece = HalfPlane(piece, p => tOf(p) - l0);
                if (!double.IsPositiveInfinity(hi)) piece = HalfPlane(piece, p => h0 - tOf(p));
                if (piece.Count >= 3)
                    for (int j = 1; j + 1 < piece.Count; j++)
                    {
                        AddG(o, piece[0], At(s, tOf(piece[0])));
                        AddG(o, piece[j], At(s, tOf(piece[j])));
                        AddG(o, piece[j + 1], At(s, tOf(piece[j + 1])));
                    }
                lo = hi;
            }
        }

        void AddG(List<Vtx> o, P p, Col c)
        {
            c.A = (float)(c.A * _st.Alpha);
            Add(o, p, c);
        }

        /// <summary>
        /// 원형 그라데이션 (사용자 좌표, 가운데가 다르면 바깥 원의 가운데로 근사): 안쪽 원판(첫 색), 고리(멈춤 사이, 64조각), 바깥(마지막 색, 투명이면 그리지 않는다).
        /// 사용자 좌표에서 만들어 지금 변환으로 옮긴다 (scale(1, 0.24)이면 납작한 타원).
        /// </summary>
        void FillRadial(List<P> poly, Grad g)
        {
            List<KeyValuePair<double, Col>> s = Sorted(g);
            double cx = g.X1, cy = g.Y1, r0 = g.R0, r1 = g.R1;
            if (r1 <= r0) return;
            const int N = 64;
            M t = _st.T;
            Func<double, Col> colAt = r => At(s, (r - r0) / (r1 - r0));
            Func<P, double> rOf = p =>
            {
                double ux, uy;
                Inv(t, p.X, p.Y, out ux, out uy);
                return Math.Sqrt((ux - cx) * (ux - cx) + (uy - cy) * (uy - cy));
            };
            List<Vtx> o = Out("");
            if (r0 > 0)
            {
                var disc = new List<P>();
                for (int i = 0; i < N; i++) disc.Add(Tp(cx + Math.Cos(i * Math.PI * 2 / N) * r0, cy + Math.Sin(i * Math.PI * 2 / N) * r0));
                if (Area(disc) < 0) disc.Reverse();
                List<P> d = ClipConvex(disc, poly);
                Fan(d, s[0].Value, _st.Alpha);
                o = Out("");
            }
            var radii = new List<double> { r0 };
            for (int i = 0; i < s.Count; i++)
            {
                double r = r0 + (r1 - r0) * Clamp(s[i].Key, 0, 1);
                if (r > radii[radii.Count - 1]) radii.Add(r);
            }
            if (radii[radii.Count - 1] < r1) radii.Add(r1);
            for (int ri = 0; ri + 1 < radii.Count; ri++)
            {
                double ra = radii[ri], rb = radii[ri + 1];
                for (int i = 0; i < N; i++)
                {
                    double t0 = i * Math.PI * 2 / N, t1 = (i + 1) * Math.PI * 2 / N;
                    var quad = new List<P>
                    {
                        Tp(cx + Math.Cos(t0) * ra, cy + Math.Sin(t0) * ra), Tp(cx + Math.Cos(t0) * rb, cy + Math.Sin(t0) * rb),
                        Tp(cx + Math.Cos(t1) * rb, cy + Math.Sin(t1) * rb), Tp(cx + Math.Cos(t1) * ra, cy + Math.Sin(t1) * ra),
                    };
                    List<P> q = ClipConvex(quad, poly);
                    if (q.Count < 3) continue;
                    for (int j = 1; j + 1 < q.Count; j++)
                    {
                        AddG(o, q[0], colAt(rOf(q[0])));
                        AddG(o, q[j], colAt(rOf(q[j])));
                        AddG(o, q[j + 1], colAt(rOf(q[j + 1])));
                    }
                }
            }
        }

        /// <summary>볼록하고 꼬이지 않은 길인가 (이웃한 변의 꺾임이 모두 같은 쪽, 한 바퀴만 돈다).</summary>
        static bool Convex(List<P> p)
        {
            int n = p.Count, sign = 0;
            if (n <= 3) return true;
            double turn = 0;
            for (int i = 0; i < n; i++)
            {
                P a = p[i], b = p[(i + 1) % n], c = p[(i + 2) % n];
                double x1 = b.X - a.X, y1 = b.Y - a.Y, x2 = c.X - b.X, y2 = c.Y - b.Y, cr = x1 * y2 - y1 * x2;
                if (Math.Abs(cr) > 1e-9 * (Math.Abs(x1) + Math.Abs(y1) + 1) * (Math.Abs(x2) + Math.Abs(y2) + 1))
                {
                    int sg = cr > 0 ? 1 : -1;
                    if (sign == 0) sign = sg;
                    else if (sg != sign) return false;
                }
                turn += Math.Atan2(cr, x1 * x2 + y1 * y2);
            }
            return Math.Abs(turn) < Math.PI * 2 + 0.5;
        }

        /// <summary>
        /// 볼록하지 않은 길을 삼각형으로 (귀 자르기). 꼬인 길(물방울의 끝처럼 변이 서로 지나는 것)은 지나는 점에서 고리들로 나눠 하나씩 자른다:
        /// 8자로 꼬인 길은 캔버스의 0이 아닌 감김과 같다 (두 번 감긴 곳은 두 번 칠해진다: 근사).
        /// </summary>
        static List<List<P>> Triangulate(List<P> poly)
        {
            var o = new List<List<P>>();
            if (EarClip(poly, o, false)) return o;
            o.Clear();
            foreach (List<P> loop in SplitLoops(poly, 0)) EarClip(loop, o, true);
            return o;
        }

        /// <summary>꼬인 길을 처음 만나는 두 변의 지나는 점에서 두 고리로 나눈다 (되풀이, 깊이 16까지).</summary>
        static List<List<P>> SplitLoops(List<P> poly, int depth)
        {
            var o = new List<List<P>>();
            int n = poly.Count;
            if (n >= 4 && depth < 16)
                for (int i = 0; i < n; i++)
                    for (int j = i + 2; j < n; j++)
                    {
                        if (i == 0 && j == n - 1) continue;           // 이웃한 변 (닫는 변)
                        P a = poly[i], b = poly[(i + 1) % n], c = poly[j], d = poly[(j + 1) % n];
                        double d1 = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X), d2 = (b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X);
                        double d3 = (d.X - c.X) * (a.Y - c.Y) - (d.Y - c.Y) * (a.X - c.X), d4 = (d.X - c.X) * (b.Y - c.Y) - (d.Y - c.Y) * (b.X - c.X);
                        if (!((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) || !((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) continue;
                        double t = d3 / (d3 - d4);
                        var x = new P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                        var l1 = new List<P>();
                        for (int k = 0; k <= i; k++) l1.Add(poly[k]);
                        l1.Add(x);
                        for (int k = j + 1; k < n; k++) l1.Add(poly[k]);
                        var l2 = new List<P> { x };
                        for (int k = i + 1; k <= j; k++) l2.Add(poly[k]);
                        o.AddRange(SplitLoops(l1, depth + 1));
                        o.AddRange(SplitLoops(l2, depth + 1));
                        return o;
                    }
            o.Add(poly);
            return o;
        }

        /// <summary>귀 자르기. 다 잘랐으면 참. <paramref name="fanRest"/>면 못 자른 나머지를 부채꼴로.</summary>
        static bool EarClip(List<P> poly, List<List<P>> o, bool fanRest)
        {
            if (poly.Count < 3) return true;
            var idx = new List<int>();
            for (int i = 0; i < poly.Count; i++) idx.Add(i);
            double orient = Area(poly) >= 0 ? 1 : -1;
            int guard = poly.Count * poly.Count + 10;
            while (idx.Count > 3 && guard-- > 0)
            {
                int n = idx.Count;
                bool cut = false;
                for (int i = 0; i < n; i++)
                {
                    P a = poly[idx[(i + n - 1) % n]], b = poly[idx[i]], c = poly[idx[(i + 1) % n]];
                    double cr = ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) * orient;
                    if (Math.Abs(cr) < 1e-12)
                    {
                        idx.RemoveAt(i);                       // 한 줄 위의 점: 넓이가 없는 귀
                        cut = true;
                        break;
                    }
                    if (cr < 0) continue;                      // 오목한 꼭짓점
                    bool inside = false;
                    for (int j = 0; j < n && !inside; j++)
                    {
                        int v = idx[j];
                        if (j == i || j == (i + n - 1) % n || j == (i + 1) % n) continue;
                        P q = poly[v];
                        if ((q.X == a.X && q.Y == a.Y) || (q.X == b.X && q.Y == b.Y) || (q.X == c.X && q.Y == c.Y)) continue;
                        double d1 = ((b.X - a.X) * (q.Y - a.Y) - (b.Y - a.Y) * (q.X - a.X)) * orient;
                        double d2 = ((c.X - b.X) * (q.Y - b.Y) - (c.Y - b.Y) * (q.X - b.X)) * orient;
                        double d3 = ((a.X - c.X) * (q.Y - c.Y) - (a.Y - c.Y) * (q.X - c.X)) * orient;
                        if (d1 >= 0 && d2 >= 0 && d3 >= 0) inside = true;
                    }
                    if (inside) continue;
                    o.Add(new List<P> { a, b, c });
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count > 3 && !fanRest) return false;
            if (idx.Count >= 3)
                for (int k = 1; k + 1 < idx.Count; k++) o.Add(new List<P> { poly[idx[0]], poly[idx[k]], poly[idx[k + 1]] });
            return true;
        }

        static double Area(List<P> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++)
            {
                P u = p[i], v = p[(i + 1) % p.Count];
                a += u.X * v.Y - v.X * u.Y;
            }
            return a / 2;
        }

        // ───── 선 ─────

        void StrokePath()
        {
            for (int i = 0; i < _path.Count; i++)
            {
                bool closed = _closed[i];
                List<P> sp = Dedup(_path[i], closed);
                if (sp.Count >= 2) StrokePoly(sp, closed);
            }
        }

        void StrokePoly(List<P> pts, bool closed)
        {
            pts = Dedup(pts, closed);
            if (pts.Count < 2) return;
            double lw = _st.LineWidth * LineScale;
            if (_st.ShadowBlur > 0 && _st.ShadowColor.A > 0) Glow(pts, closed, lw);
            Ribbon(pts, closed, lw, _st.Stroke, _st.Alpha);
        }

        /// <summary>
        /// 흐린 그림자(shadowBlur)의 근사: 캔버스는 선을 σ = shadowBlur / 2 (기기 화소)의 가우스로 흐려 밑에 그린다. 선에서 떨어진 거리 d의 진하기
        /// p(d) = ½[erf((d + w/2) / σ√2) − erf((d − w/2) / σ√2)]를 넓이가 다른 옅은 띠 다섯을 겹쳐 맞춘다 (바깥 띠부터 그 칸의 가운데에서 같게).
        /// </summary>
        void Glow(List<P> pts, bool closed, double lw)
        {
            double sigma = _st.ShadowBlur / 2 / Math.Max(1e-6, DevicePerUnit), hw = lw / 2;
            if (sigma <= 0) return;
            double[] edge = { 0.6, 1.3, 2.0, 2.8, 3.6 };           // 띠의 반폭 = hw + σ × edge
            int n = edge.Length;
            var a = new double[n];
            double keep = 1;                                       // 바깥 띠들이 남긴 (1 − 알파)의 곱
            for (int k = n - 1; k >= 0; k--)
            {
                double inner = k == 0 ? hw : hw + sigma * edge[k - 1], outer = hw + sigma * edge[k];
                double target = Profile((inner + outer) / 2, hw, sigma);
                double ak = 1 - (1 - target) / keep;
                a[k] = ak < 0 ? 0 : ak > 0.95 ? 0.95 : ak;
                keep *= 1 - a[k];
            }
            for (int k = n - 1; k >= 0; k--)
                if (a[k] > 0) Ribbon(pts, closed, 2 * (hw + sigma * edge[k]), _st.ShadowColor, _st.Alpha * a[k]);
        }

        static double Profile(double d, double hw, double sigma)
        {
            double s2 = sigma * Math.Sqrt(2);
            return 0.5 * (Erf((d + hw) / s2) - Erf((d - hw) / s2));
        }

        /// <summary>erf (Abramowitz–Stegun 7.1.26, 오차 1.5e-7).</summary>
        static double Erf(double x)
        {
            double sgn = x < 0 ? -1 : 1;
            x = Math.Abs(x);
            double t = 1 / (1 + 0.3275911 * x);
            double y = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
            return sgn * y;
        }

        /// <summary>폭 <paramref name="w"/>의 띠: 꼭짓점마다 두 옆을 뾰족하게 이어(4배까지) 조각이 겹치지 않게.</summary>
        void Ribbon(List<P> pts, bool closed, double w, Col col, double alpha)
        {
            var c = new Col { R = col.R, G = col.G, B = col.B, A = (float)(col.A * alpha) };
            if (c.A <= 0) return;
            List<Vtx> o = Out("");
            var pieces = RibbonQuads(pts, closed, w, _st.RoundJoin);
            if (_st.RoundCap && !closed && pts.Count >= 2)
            {
                pieces.Add(HalfDisc(pts[0], pts[1], w / 2));
                pieces.Add(HalfDisc(pts[pts.Count - 1], pts[pts.Count - 2], w / 2));
            }
            foreach (List<P> quad in pieces)
            {
                List<P> q = _st.Clip != null ? ClipConvex(quad, _st.Clip) : quad;
                if (q.Count < 3) continue;
                for (int k = 1; k + 1 < q.Count; k++)
                {
                    Add(o, q[0], c);
                    Add(o, q[k], c);
                    Add(o, q[k + 1], c);
                }
            }
        }

        /// <summary>둥근 끝 (lineCap 'round'): 끝점 <paramref name="end"/>에서 이웃 점의 반대쪽으로 반원 (12조각). 띠와 겹치지 않는다.</summary>
        static List<P> HalfDisc(P end, P next, double r)
        {
            double dx = end.X - next.X, dy = end.Y - next.Y, len = Math.Sqrt(dx * dx + dy * dy);
            var o = new List<P>();
            if (len < 1e-12 || r <= 0) return o;
            double a0 = Math.Atan2(dy, dx) - Math.PI / 2;
            for (int i = 0; i <= 12; i++)
            {
                double a = a0 + Math.PI * i / 12;
                o.Add(new P(end.X + Math.Cos(a) * r, end.Y + Math.Sin(a) * r));
            }
            return o;
        }

        /// <summary>
        /// 선의 조각마다의 사각형. 이음은 뾰족하게 (miter: 두 옆을 이어 4배까지) 또는 둥글게 (<paramref name="roundJoin"/>, lineJoin 'round': 꺾이는 안쪽은 뾰족하게 잇고
        /// 바깥쪽은 꼭짓점을 가운데로 한 부채꼴을 채운다). 조각들은 겹치지 않는다 (반투명 선이 겹친 곳만 진해지지 않게).
        /// </summary>
        static List<List<P>> RibbonQuads(List<P> pts, bool closed, double w, bool roundJoin = false)
        {
            var outp = new List<List<P>>();
            int n = pts.Count;
            if (n < 2) return outp;
            int segs = closed ? n : n - 1;
            var startL = new P[n];
            var startR = new P[n];
            var endL = new P[n];
            var endR = new P[n];
            double hw = w / 2;
            for (int i = 0; i < n; i++)
            {
                bool hasPrev = closed || i > 0, hasNext = closed || i < n - 1;
                P cur = pts[i];
                double nx = 0, ny = 0, px = 0, py = 0, qx = 0, qy = 0;
                if (hasPrev) Normal(pts[(i - 1 + n) % n], cur, out px, out py);
                if (hasNext) Normal(cur, pts[(i + 1) % n], out qx, out qy);
                if (hasPrev && hasNext)
                {
                    nx = px + qx;
                    ny = py + qy;
                    double len = Math.Sqrt(nx * nx + ny * ny);
                    if (len < 1e-9) { nx = qx; ny = qy; }
                    else
                    {
                        nx /= len;
                        ny /= len;
                        double cos = nx * qx + ny * qy, scale = cos > 0.25 ? 1 / cos : 4;
                        nx *= scale;
                        ny *= scale;
                    }
                }
                else if (hasPrev) { nx = px; ny = py; }
                else { nx = qx; ny = qy; }
                P l = new P(cur.X + nx * hw, cur.Y + ny * hw), r = new P(cur.X - nx * hw, cur.Y - ny * hw);
                startL[i] = endL[i] = l;
                startR[i] = endR[i] = r;
                if (!roundJoin || !hasPrev || !hasNext) continue;
                // 앞 조각의 방향 (−py, px)과 다음 조각의 방향 (−qy, qx)의 바깥곱: 양이면 +법선 쪽(L)으로 꺾인다 = L이 안쪽
                double cross = (-py) * qx - px * (-qy), dot = px * qx + py * qy;
                if (Math.Abs(cross) < 0.035 && dot > 0) continue;            // 거의 곧다 (2도 아래): 뾰족한 이음과 같다
                double side = cross > 0 ? -1 : 1;                            // 바깥쪽 법선의 부호
                P outPrev = new P(cur.X + side * px * hw, cur.Y + side * py * hw), outNext = new P(cur.X + side * qx * hw, cur.Y + side * qy * hw);
                P inner = side > 0 ? r : l;
                if (side > 0) { endL[i] = outPrev; startL[i] = outNext; }
                else { endR[i] = outPrev; startR[i] = outNext; }
                outp.Add(new List<P> { cur, inner, outPrev });
                outp.Add(new List<P> { cur, outNext, inner });
                double a0 = Math.Atan2(outPrev.Y - cur.Y, outPrev.X - cur.X), a1 = Math.Atan2(outNext.Y - cur.Y, outNext.X - cur.X), da = a1 - a0;
                while (da > Math.PI) da -= 2 * Math.PI;
                while (da < -Math.PI) da += 2 * Math.PI;
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(da) / (Math.PI / 12)));
                P prev = outPrev;
                for (int k = 1; k <= steps; k++)
                {
                    double an = a0 + da * k / steps;
                    P q = k == steps ? outNext : new P(cur.X + Math.Cos(an) * hw, cur.Y + Math.Sin(an) * hw);
                    outp.Add(new List<P> { cur, prev, q });
                    prev = q;
                }
            }
            for (int s = 0; s < segs; s++)
            {
                int i = s, j = (s + 1) % n;
                outp.Add(new List<P> { startL[i], endL[j], endR[j], startR[i] });
            }
            return outp;
        }

        static void Normal(P a, P b, out double nx, out double ny)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-12) { nx = 0; ny = 0; return; }
            nx = -dy / len;
            ny = dx / len;
        }

        // ───── 그림 ─────

        /// <summary>
        /// 그림: 그림자('img:shadow' 28 × 10, 'up:img:shadow…' 4배로 키운 112 × 40의 자리), 빛 알갱이('glow:…'), 속성 문양('motif:…'). 인자가 넷이면 그림 전체.
        /// 몬스터의 몸('codex:…', 'c16:…')과 얼굴('face:…')은 그리지 않는다 (스프라이트와 UI가 그린다).
        /// </summary>
        void Image(string src, double[] a)
        {
            if (src == null) return;
            string tex;
            double iw = 1, ih = 1;
            if (src == "img:shadow") { tex = "img:shadow"; iw = 28; ih = 10; }
            else if (src.StartsWith("up:img:shadow", StringComparison.Ordinal)) { tex = "img:shadow"; iw = 112; ih = 40; }
            else if (src.StartsWith("glow:", StringComparison.Ordinal) || src.StartsWith("motif:", StringComparison.Ordinal) || src.StartsWith("frag:", StringComparison.Ordinal)
                || src.StartsWith("ember:", StringComparison.Ordinal) || src.StartsWith("pillar:", StringComparison.Ordinal) || src.StartsWith("dome:", StringComparison.Ordinal)
                || src.StartsWith("seal:", StringComparison.Ordinal) || src.StartsWith("plate:", StringComparison.Ordinal) || src.StartsWith("lance:", StringComparison.Ordinal)
                || src.StartsWith("star:", StringComparison.Ordinal) || src.StartsWith("lens:", StringComparison.Ordinal)) tex = src;
            else return;
            double sx, sy, sw, sh, dx, dy, dw, dh;
            if (a.Length >= 8) { sx = a[0]; sy = a[1]; sw = a[2]; sh = a[3]; dx = a[4]; dy = a[5]; dw = a[6]; dh = a[7]; }
            else { sx = 0; sy = 0; sw = iw; sh = ih; dx = a[0]; dy = a[1]; dw = a[2]; dh = a[3]; }
            Quad(tex, dx, dy, dw, dh, (float)(sx / iw), (float)(sy / ih), (float)((sx + sw) / iw), (float)((sy + sh) / ih));
        }

        void Quad(string tex, double dx, double dy, double dw, double dh, float u0, float v0, float u1, float v1)
        {
            Func<double, double, float, float, P> V = (x, y, u, v) => { P p = Tp(x, y); p.U = u; p.V = v; return p; };
            var quad = new List<P> { V(dx, dy, u0, v0), V(dx + dw, dy, u1, v0), V(dx + dw, dy + dh, u1, v1), V(dx, dy + dh, u0, v1) };
            if (Area(quad) < 0) quad.Reverse();
            if (_st.Clip != null) quad = ClipConvex(quad, _st.Clip);
            var c = new Col { R = 1, G = 1, B = 1, A = (float)_st.Alpha };
            if (quad.Count < 3 || c.A <= 0) return;
            List<Vtx> o = Out(tex);
            for (int k = 1; k + 1 < quad.Count; k++)
            {
                Add(o, quad[0], c);
                Add(o, quad[k], c);
                Add(o, quad[k + 1], c);
            }
        }

        /// <summary>캐릭터 그림 ('art|id|발 x|발 y|배율|…'): 칸의 발 자리를 (x, y)에 두고 화소 하나를 배율 × UnitPerPx로. U, V는 칸 안의 0 ~ 1 (위가 0).</summary>
        void Art(string args)
        {
            string[] p = (args ?? "").Split('|');
            if (p.Length < 4) return;
            ArtFrame? f = ArtOf(p[0]);
            if (f == null) return;
            ArtFrame fr = f.Value;
            double x = JsNum.Parse(p[1]), y = JsNum.Parse(p[2]), k = JsNum.Parse(p[3]) * fr.UnitPerPx;
            Quad("art:" + p[0], x - fr.PivotX * k, y - fr.PivotY * k, fr.W * k, fr.H * k, 0, 0, 1, 1);
        }

        // ───── 볼록 자르기 (Sutherland–Hodgman) ─────

        /// <summary><paramref name="poly"/>를 볼록한 <paramref name="clip"/> 안으로 자른다 (U, V도 함께).</summary>
        static List<P> ClipConvex(List<P> poly, List<P> clip)
        {
            if (clip.Count < 3) return new List<P>();
            double area = 0;
            for (int i = 0; i < clip.Count; i++)
            {
                P a = clip[i], b = clip[(i + 1) % clip.Count];
                area += a.X * b.Y - b.X * a.Y;
            }
            double sign = area >= 0 ? 1 : -1;
            List<P> o = poly;
            for (int i = 0; i < clip.Count && o.Count > 0; i++)
            {
                P a = clip[i], b = clip[(i + 1) % clip.Count];
                double ex = b.X - a.X, ey = b.Y - a.Y;
                o = HalfPlane(o, p => sign * (ex * (p.Y - a.Y) - ey * (p.X - a.X)));
            }
            return o;
        }

        /// <summary>f(p) ≥ 0인 쪽만 남긴다.</summary>
        static List<P> HalfPlane(List<P> poly, Func<P, double> f)
        {
            var o = new List<P>();
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                P a = poly[i], b = poly[(i + 1) % n];
                double fa = f(a), fb = f(b);
                if (fa >= 0) o.Add(a);
                if ((fa >= 0) != (fb >= 0))
                {
                    double t = fa / (fa - fb);
                    o.Add(new P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t) { U = (float)(a.U + (b.U - a.U) * t), V = (float)(a.V + (b.V - a.V) * t) });
                }
            }
            return o;
        }
    }
}
