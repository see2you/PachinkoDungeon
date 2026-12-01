using System;
using System.Collections.Generic;
using System.Globalization;
using PD.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// HTML의 던전 캔버스(<c>#dun</c>, 판 좌표 432 × 674에서 가장자리 13을 뺀 406 × 648)를 이 요소의 크기에 늘려 그린다 (HTML도 가로세로를 따로 늘린다).
    /// <see cref="CanvasRec"/>의 목록을 그대로 따라: 길(사각형, 둥근 사각형, 원, 부채꼴)은 Painter2D, 글은 Label, 얼굴은 Image, 구슬 아이콘은 Painter2D.
    /// 근사: clip은 잘라 낼 상자(둘레의 사각형)로만 자른다. 글의 테두리(strokeText)는 같은 글을 여덟 방향에 비껴 놓는다 (<see cref="CanvasLabels"/>).
    /// HTML과 다른 것 (2026-12-01 현의 폰 확인, 고칠 것 4. <see cref="CanvasMap"/>): 원은 가로세로 같은 배율로 둥글게, 룰렛의 바퀴(같은 배율 구역)는 통째로 같은 배율로.
    /// 층 0만 그린다 (<see cref="CanvasRec.Layer"/>): 장면의 바닥 층(1)과 컷인의 띠(2)는 DungeonMeshLayer가 스프라이트의 뒤와 위에 메시로 그린다 (상태(변환·save·restore)는 모든 층에서 따른다).
    /// </summary>
    public sealed class DungeonCanvasView : VisualElement
    {
        const float Edge = (float)CanvasMap.Edge, DesignW = (float)CanvasMap.DesignW, DesignH = (float)CanvasMap.DesignH;
        // 글꼴의 위아래 (hhea, 1000 단위): Black Han Sans 790 / −210, Noto Sans KR 1160 / −288. 글의 기준선을 맞춘다
        const float DispAscent = 0.79f, DispDescent = 0.21f, BodyAscent = 1.16f, BodyDescent = 0.288f;

        readonly CanvasLabels _texts;
        readonly CanvasMap _map = new CanvasMap(DesignW, DesignH);
        readonly List<Image> _faces = new List<Image>();
        List<CanvasCmd> _cmds = new List<CanvasCmd>();
        int _faceUsed;

        /// <summary>얼굴 그림 (캐릭터 ID → 그림). 없으면 빈 칸.</summary>
        public Func<string, Sprite> Face;

        public DungeonCanvasView()
        {
            pickingMode = PickingMode.Ignore;
            _texts = new CanvasLabels(this);
            generateVisualContent += Paint;
        }

        /// <summary>그리기 한 번의 시작: 요소의 크기와 같은 배율 구역을 처음으로.</summary>
        void ResetMap()
        {
            _map.Width = contentRect.width;
            _map.Height = contentRect.height;
            _map.End();
        }

        float Sx
        {
            get { return contentRect.width / DesignW; }
        }

        float Sy
        {
            get { return contentRect.height / DesignH; }
        }

        /// <summary>판 좌표 → 이 요소 안의 자리.</summary>
        public Vector2 ToLocal(double x, double y)
        {
            return new Vector2((float)(x - Edge) * Sx, (float)(y - Edge) * Sy);
        }

        /// <summary>이번 프레임의 그리기 (session.Canvas.Cmds). 글과 얼굴은 바로 놓고 길은 다시 그린다.</summary>
        public void Show(List<CanvasCmd> cmds)
        {
            _cmds = new List<CanvasCmd>(cmds);
            PlaceTexts();
            MarkDirtyRepaint();
        }

        struct State
        {
            public float Tx, Ty, S;          // 판 좌표의 옮김과 크기 (translate, scale. 같은 배율만)
            public string Fill, Stroke, Font, Align;
            public float LineWidth, Alpha;
            public Rect Clip;
            public bool HasClip;
        }

        State Initial()
        {
            return new State { S = 1, Fill = "#000000", Stroke = "#000000", Font = "10px disp", Align = "start", LineWidth = 1, Alpha = 1 };
        }

        // ───── 길 (Painter2D) ─────

        /// <summary>캔버스의 바탕 (HTML: --cave-2에서 --cave로 가는 세로 그라데이션). 장면 자리(y 206 ~ 522)는 비워 카메라의 그림이 보이게 한다. 위·아래 칸의 가운데 색.</summary>
        static readonly Color TopBg = new Color(31 / 255f, 44 / 255f, 98 / 255f, 1), BottomBg = new Color(20 / 255f, 29 / 255f, 64 / 255f, 1);

        void Background(Painter2D p)
        {
            foreach (var band in new[] { new { y0 = 13.0, y1 = 206.0, c = TopBg }, new { y0 = 522.0, y1 = 661.0, c = BottomBg } })
            {
                Vector2 a = ToLocal(13, band.y0), b = ToLocal(419, band.y1);
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(new Vector2(b.x, a.y));
                p.LineTo(b);
                p.LineTo(new Vector2(a.x, b.y));
                p.ClosePath();
                p.fillColor = band.c;
                p.Fill();
            }
        }

        void Paint(MeshGenerationContext mgc)
        {
            Painter2D p = mgc.painter2D;
            ResetMap();
            Background(p);
            var st = Initial();
            var stack = new Stack<State>();
            var path = new List<CanvasCmd>();
            Rect pathBox = Rect.zero;
            bool boxSet = false;
            int layer = 0;
            foreach (CanvasCmd c in _cmds)
            {
                if (c.Op == "layer") { layer = (int)c.A[0]; continue; }
                if (Uniform(c, st)) continue;
                if (layer != 0 && Drawing(c.Op)) continue;          // 바닥 층(1)과 컷인의 띠(2)는 DungeonMeshLayer가 그린다
                switch (c.Op)
                {
                    case "set": Set(ref st, c); break;
                    case "save": stack.Push(st); break;
                    case "restore": if (stack.Count > 0) st = stack.Pop(); break;
                    case "translate": st.Tx += (float)c.A[0] * st.S; st.Ty += (float)c.A[1] * st.S; break;
                    case "scale": st.S *= (float)c.A[0]; break;
                    case "beginPath": path.Clear(); boxSet = false; break;
                    case "moveTo":
                    case "lineTo":
                    case "quadraticCurveTo":
                    case "arc":
                    case "rect":
                    case "closePath":
                        path.Add(c);
                        Grow(ref pathBox, ref boxSet, c, st);
                        break;
                    case "clip":
                        st.Clip = st.HasClip ? Intersect(st.Clip, pathBox) : pathBox;
                        st.HasClip = boxSet;
                        break;
                    case "fill": Draw(p, path, st, true); break;
                    case "stroke": Draw(p, path, st, false); break;
                    case "fillRect": FillRect(p, c, st); break;
                    case "strokeRect": StrokeRect(p, c, st); break;
                    case "icon": Ball(p, c, st); break;
                }
            }
        }

        /// <summary>같은 배율 구역의 시작과 끝 (<see cref="CanvasRec.UniformBegin"/>). 맞으면 true.</summary>
        bool Uniform(CanvasCmd c, State st)
        {
            if (c.Op == "uniform")
            {
                _map.Begin(st.Tx + c.A[0] * st.S, st.Ty + c.A[1] * st.S);
                return true;
            }
            if (c.Op == "uniformEnd")
            {
                _map.End();
                return true;
            }
            return false;
        }

        /// <summary>그리는 일 (층을 가린다). 상태(save, restore, translate, set, 길, clip)는 모든 층에서 따른다.</summary>
        static bool Drawing(string op)
        {
            switch (op)
            {
                case "fill":
                case "stroke":
                case "fillRect":
                case "strokeRect":
                case "fillText":
                case "strokeText":
                case "drawImage":
                case "icon":
                    return true;
                default:
                    return false;
            }
        }

        static void Set(ref State st, CanvasCmd c)
        {
            switch (c.S)
            {
                case "fillStyle": st.Fill = c.V; break;
                case "strokeStyle": st.Stroke = c.V; break;
                case "font": st.Font = c.V; break;
                case "textAlign": st.Align = c.V; break;
                case "lineWidth": st.LineWidth = (float)c.A[0]; break;
                case "globalAlpha": st.Alpha = (float)c.A[0]; break;
            }
        }

        Vector2 P(State st, double x, double y)
        {
            double px, py;
            _map.Map(st.Tx + x * st.S, st.Ty + y * st.S, out px, out py);
            return new Vector2((float)px, (float)py);
        }

        /// <summary>원 위의 점 (가운데·반지름은 판 좌표): 화면에서 둥글다 (<see cref="CanvasMap.ArcPoint"/>).</summary>
        Vector2 ArcP(State st, double cx, double cy, double r, double a)
        {
            double px, py;
            _map.ArcPoint(st.Tx + cx * st.S, st.Ty + cy * st.S, r * st.S, a, out px, out py);
            return new Vector2((float)px, (float)py);
        }

        float LineScale(State st)
        {
            return (float)_map.LineScale * st.S;
        }

        void Grow(ref Rect box, ref bool set, CanvasCmd c, State st)
        {
            if (c.A == null || c.A.Length < 2) return;
            Vector2 a, b;
            if (c.Op == "arc")
            {
                double r = c.A[2];
                a = ArcP(st, c.A[0], c.A[1], r, Math.PI) + ArcP(st, c.A[0], c.A[1], r, -Math.PI / 2) - P(st, c.A[0], c.A[1]);
                b = ArcP(st, c.A[0], c.A[1], r, 0) + ArcP(st, c.A[0], c.A[1], r, Math.PI / 2) - P(st, c.A[0], c.A[1]);
            }
            else if (c.Op == "rect")
            {
                a = P(st, c.A[0], c.A[1]);
                b = P(st, c.A[0] + c.A[2], c.A[1] + c.A[3]);
            }
            else
            {
                a = P(st, c.A[c.A.Length - 2], c.A[c.A.Length - 1]);
                b = a;
            }
            Rect r2 = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (!set)
            {
                box = r2;
                set = true;
            }
            else box = Rect.MinMaxRect(Mathf.Min(box.xMin, r2.xMin), Mathf.Min(box.yMin, r2.yMin), Mathf.Max(box.xMax, r2.xMax), Mathf.Max(box.yMax, r2.yMax));
        }

        static Rect Intersect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return Rect.MinMaxRect(x0, y0, Mathf.Max(x0, x1), Mathf.Max(y0, y1));
        }

        void Draw(Painter2D p, List<CanvasCmd> path, State st, bool fill)
        {
            if (path.Count == 0) return;
            Color col = CssColor(fill ? st.Fill : st.Stroke, st.Alpha);
            if (col.a <= 0) return;
            p.BeginPath();
            float sAvg = LineScale(st);
            bool started = false;
            foreach (CanvasCmd c in path)
            {
                switch (c.Op)
                {
                    case "moveTo": p.MoveTo(P(st, c.A[0], c.A[1])); started = true; break;
                    case "lineTo":
                        if (started) p.LineTo(P(st, c.A[0], c.A[1]));
                        else p.MoveTo(P(st, c.A[0], c.A[1]));
                        started = true;
                        break;
                    case "quadraticCurveTo": p.QuadraticCurveTo(P(st, c.A[0], c.A[1]), P(st, c.A[2], c.A[3])); break;
                    case "closePath": p.ClosePath(); break;
                    case "rect":
                        started = true;
                        p.MoveTo(P(st, c.A[0], c.A[1]));
                        p.LineTo(P(st, c.A[0] + c.A[2], c.A[1]));
                        p.LineTo(P(st, c.A[0] + c.A[2], c.A[1] + c.A[3]));
                        p.LineTo(P(st, c.A[0], c.A[1] + c.A[3]));
                        p.ClosePath();
                        break;
                    case "arc":
                        // 둘레를 짧은 선으로. 반지름은 가로세로 같은 배율이라 원은 둥글다 (HTML은 가로세로를 따로 늘려 타원: CanvasMap)
                        double a0 = c.A[3], a1 = c.A[4];
                        int n = Mathf.Max(8, (int)(Math.Abs(a1 - a0) / (Math.PI * 2) * 48));
                        for (int i = 0; i <= n; i++)
                        {
                            double a = a0 + (a1 - a0) * i / n;
                            Vector2 q = ArcP(st, c.A[0], c.A[1], c.A[2], a);
                            if (!started) p.MoveTo(q);
                            else p.LineTo(q);
                            started = true;
                        }
                        break;
                }
            }
            if (fill)
            {
                p.fillColor = col;
                p.Fill();
            }
            else
            {
                p.strokeColor = col;
                p.lineWidth = st.LineWidth * sAvg;
                p.Stroke();
            }
        }

        void FillRect(Painter2D p, CanvasCmd c, State st)
        {
            Vector2 a = P(st, c.A[0], c.A[1]), b = P(st, c.A[0] + c.A[2], c.A[1] + c.A[3]);
            Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (st.HasClip) r = Intersect(r, st.Clip);
            if (r.width <= 0 || r.height <= 0) return;
            Color col = CssColor(st.Fill, st.Alpha);
            if (col.a <= 0) return;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.fillColor = col;
            p.Fill();
        }

        void StrokeRect(Painter2D p, CanvasCmd c, State st)
        {
            Vector2 a = P(st, c.A[0], c.A[1]), b = P(st, c.A[0] + c.A[2], c.A[1] + c.A[3]);
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(b);
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.strokeColor = CssColor(st.Stroke, st.Alpha);
            p.lineWidth = st.LineWidth * LineScale(st);
            p.Stroke();
        }

        /// <summary>구슬 아이콘 (HTML drawIcon의 'ball': 크림에서 금색으로 가는 공과 잉크색 테두리). 그라데이션 대신 두 겹.</summary>
        void Ball(Painter2D p, CanvasCmd c, State st)
        {
            if (c.S != "ball") return;
            double x = c.A[0], y = c.A[1], u = c.A[2] / 24;
            Circle(p, st, x, y, 9.5 * u, CssColor(DungeonSession.Torch, st.Alpha), CssColor(DungeonSession.Ink, st.Alpha), (float)(2 * u));
            Circle(p, st, x - 2.2 * u, y - 2.2 * u, 5.2 * u, CssColor(DungeonSession.Cream, st.Alpha), new Color(0, 0, 0, 0), 0);
            Circle(p, st, x - 3 * u, y - 3 * u, 2 * u, CssColor("#ffffff", st.Alpha), new Color(0, 0, 0, 0), 0);
        }

        void Circle(Painter2D p, State st, double x, double y, double r, Color fill, Color stroke, float width)
        {
            p.BeginPath();
            for (int i = 0; i <= 32; i++)
            {
                double a = Math.PI * 2 * i / 32;
                Vector2 q = ArcP(st, x, y, r, a);
                if (i == 0) p.MoveTo(q);
                else p.LineTo(q);
            }
            p.ClosePath();
            p.fillColor = fill;
            p.Fill();
            if (width > 0)
            {
                p.strokeColor = stroke;
                p.lineWidth = width * LineScale(st);
                p.Stroke();
            }
        }

        // ───── 글과 얼굴 ─────

        void PlaceTexts()
        {
            ResetMap();
            _texts.Begin();
            _faceUsed = 0;
            var st = Initial();
            var stack = new Stack<State>();
            Rect pathBox = Rect.zero;
            bool boxSet = false;
            string pendingStroke = null;
            float pendingWidth = 0;
            Color pendingColor = Color.clear;
            if (contentRect.width <= 0 || contentRect.height <= 0) { _texts.End(); return; }   // 아직 배치 전 (다음 프레임에 놓는다)
            int layer = 0;
            foreach (CanvasCmd c in _cmds)
            {
                if (c.Op == "layer") { layer = (int)c.A[0]; continue; }
                if (Uniform(c, st)) continue;
                if (layer != 0 && Drawing(c.Op)) continue;
                switch (c.Op)
                {
                    case "set": Set(ref st, c); break;
                    case "save": stack.Push(st); break;
                    case "restore": if (stack.Count > 0) st = stack.Pop(); break;
                    case "translate": st.Tx += (float)c.A[0] * st.S; st.Ty += (float)c.A[1] * st.S; break;
                    case "scale": st.S *= (float)c.A[0]; break;
                    case "beginPath": boxSet = false; break;
                    case "moveTo":
                    case "lineTo":
                    case "quadraticCurveTo":
                    case "arc":
                    case "rect":
                        Grow(ref pathBox, ref boxSet, c, st);
                        break;
                    case "clip":
                        st.Clip = st.HasClip ? Intersect(st.Clip, pathBox) : pathBox;
                        st.HasClip = boxSet;
                        break;
                    case "strokeText":
                        pendingStroke = c.S;
                        pendingWidth = st.LineWidth;
                        pendingColor = CssColor(st.Stroke, st.Alpha);
                        break;
                    case "fillText":
                        bool outline = pendingStroke == c.S;
                        Text(c, st, outline ? pendingWidth : 0, pendingColor);
                        pendingStroke = null;
                        break;
                    case "drawImage":
                        FaceAt(c, st);
                        break;
                }
            }
            _texts.End();
            _map.End();
            for (int i = _faceUsed; i < _faces.Count; i++) _faces[i].style.display = DisplayStyle.None;
        }

        void Text(CanvasCmd c, State st, float outline, Color outlineColor)
        {
            float size = 10;
            string f = st.Font ?? "";
            int px = f.IndexOf("px", StringComparison.Ordinal);
            if (px > 0)
            {
                int sp = f.LastIndexOf(' ', px - 1);              // '900 23.5px disp'처럼 굵기가 앞에 있으면 건너뛴다
                size = (float)JsNum.Parse(f.Substring(sp + 1, px - sp - 1));
            }
            bool disp = !f.EndsWith("body", StringComparison.Ordinal);
            float sy = Sy * st.S;
            float fs = size * sy;
            float asc = (disp ? DispAscent : BodyAscent) * fs, h = ((disp ? DispAscent + DispDescent : BodyAscent + BodyDescent)) * fs;
            Vector2 at = P(st, c.A[0], c.A[1]);
            bool left = st.Align == "left" || st.Align == "start", right = st.Align == "right" || st.Align == "end";
            const float Wide = 1000;
            bool hidden = st.HasClip && (at.y < st.Clip.yMin - fs || at.y > st.Clip.yMax + fs);
            // 가운데 맞춤은 글의 가운데가, 왼쪽 맞춤은 글의 시작이 상자의 가운데에 오게 두어 가로 배율(HTML의 늘림, 같은 배율 구역은 1)을 그 자리에서 건다
            _texts.Place(c.S, disp, fs, CssColor(st.Fill, st.Alpha), at.x - Wide, at.y - asc, Wide * 2, h, left ? Wide : 0, right ? Wide : 0,
                left ? TextAnchor.MiddleLeft : right ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter, (float)_map.TextScaleX,
                outline, sy, outlineColor, !hidden);
        }

        void FaceAt(CanvasCmd c, State st)
        {
            Image img;
            if (_faceUsed < _faces.Count) img = _faces[_faceUsed];
            else
            {
                img = new Image { scaleMode = ScaleMode.ScaleAndCrop };
                img.pickingMode = PickingMode.Ignore;
                img.style.position = Position.Absolute;
                _faces.Add(img);
                Add(img);
            }
            _faceUsed++;
            string id = c.S.StartsWith("face:", StringComparison.Ordinal) ? c.S.Substring(5) : c.S;
            Sprite s = Face != null ? Face(id) : null;
            Vector2 a = P(st, c.A[0], c.A[1]), b = P(st, c.A[0] + c.A[2], c.A[1] + c.A[3]);
            img.sprite = s;
            img.style.display = s != null ? DisplayStyle.Flex : DisplayStyle.None;
            img.style.left = a.x;
            img.style.top = a.y;
            img.style.width = b.x - a.x;
            img.style.height = b.y - a.y;
            img.style.opacity = st.Alpha;
        }

        // ───── 색 ─────

        static readonly Dictionary<string, Color> ColorCache = new Dictionary<string, Color>(StringComparer.Ordinal);

        /// <summary>CSS 색 (#rgb, #rrggbb, #rrggbbaa, rgb(), rgba()) × globalAlpha.</summary>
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
