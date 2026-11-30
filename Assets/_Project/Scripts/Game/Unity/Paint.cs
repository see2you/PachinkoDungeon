using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PD.Game
{
    /// <summary>
    /// 코드로 그리는 것 (UI Toolkit의 Painter2D). HTML도 아이콘과 덱 무대의 타일을 캔버스 코드로 그린다.
    /// 아이콘은 HTML의 모양(캔버스 아이콘, 메뉴의 SVG)을 줄여 옮긴 임시 그림이다 (UI 키트의 그림이 오면 바꾼다).
    /// </summary>
    public static class Paint
    {
        /// <summary>"#rrggbb"를 색으로 (틀리면 흰색).</summary>
        public static Color Hex(string hex, float alpha = 1f)
        {
            if (hex == null || hex.Length != 7 || hex[0] != '#') return new Color(1f, 1f, 1f, alpha);
            int v;
            if (!int.TryParse(hex.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v)) return new Color(1f, 1f, 1f, alpha);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, alpha);
        }

        /// <summary>그리는 요소 하나 (이름은 USS의 #이름으로 자리를 잡는다).</summary>
        public static VisualElement Canvas(VisualElement parent, string name, Action<Painter2D, Rect> draw, params string[] classes)
        {
            var v = new VisualElement();
            v.name = name;
            foreach (string c in classes) v.AddToClassList(c);
            v.generateVisualContent += delegate (MeshGenerationContext ctx) { draw(ctx.painter2D, v.contentRect); };
            parent.Add(v);
            return v;
        }

        /// <summary>아이콘 (24 × 24 설계를 요소 크기에 맞춤).</summary>
        public static VisualElement Icon(VisualElement parent, string kind)
        {
            return Canvas(parent, "", delegate (Painter2D p, Rect r) { DrawIcon(p, r, kind); }, "pd-ico");
        }

        static Vector2 P(Rect r, float x, float y)
        {
            float s = Mathf.Min(r.width, r.height) / 24f;
            return new Vector2(r.x + (r.width - 24f * s) / 2f + x * s, r.y + (r.height - 24f * s) / 2f + y * s);
        }

        static float S(Rect r, float v)
        {
            return v * Mathf.Min(r.width, r.height) / 24f;
        }

        static void Circle(Painter2D p, Vector2 c, float rad)
        {
            p.BeginPath();
            p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
        }

        static void Poly(Painter2D p, Rect r, params float[] xy)
        {
            p.BeginPath();
            p.MoveTo(P(r, xy[0], xy[1]));
            for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(r, xy[i], xy[i + 1]));
            p.ClosePath();
        }

        static void Line(Painter2D p, Rect r, float x0, float y0, float x1, float y1)
        {
            p.BeginPath();
            p.MoveTo(P(r, x0, y0));
            p.LineTo(P(r, x1, y1));
            p.Stroke();
        }

        static readonly Color Cream = Hex("#f6ecd6"), Gold = Hex("#e6c272"), Gold2 = Hex("#b88a3a"), Ink = Hex("#0b1024");

        public static void DrawIcon(Painter2D p, Rect r, string kind)
        {
            p.lineWidth = S(r, 1.8f);
            switch (kind)
            {
                case "gold":     // 금화
                    p.fillColor = Gold;
                    Circle(p, P(r, 12, 12), S(r, 9.5f));
                    p.Fill();
                    p.strokeColor = Gold2;
                    p.lineWidth = S(r, 1.6f);
                    Circle(p, P(r, 12, 12), S(r, 6.5f));
                    p.Stroke();
                    break;
                case "box":      // 상자
                    p.fillColor = Hex("#8a5a2b");
                    Poly(p, r, 3, 9, 21, 9, 21, 20, 3, 20);
                    p.Fill();
                    p.fillColor = Hex("#a8713a");
                    Poly(p, r, 3, 5, 21, 5, 21, 10, 3, 10);
                    p.Fill();
                    p.strokeColor = Gold;
                    Line(p, r, 3, 10, 21, 10);
                    p.fillColor = Gold;
                    Poly(p, r, 10.5f, 8.5f, 13.5f, 8.5f, 13.5f, 13, 10.5f, 13);
                    p.Fill();
                    break;
                case "ticket":   // 뽑기권
                    p.fillColor = Hex("#ff7aa8");
                    Poly(p, r, 2, 7, 22, 7, 22, 10.5f, 20.5f, 12, 22, 13.5f, 22, 17, 2, 17, 2, 13.5f, 3.5f, 12, 2, 10.5f);
                    p.Fill();
                    p.strokeColor = Cream;
                    p.lineWidth = S(r, 1.2f);
                    Line(p, r, 8, 8.5f, 8, 15.5f);
                    break;
                case "ball":     // 구슬
                    p.fillColor = Hex("#dfe6f5");
                    Circle(p, P(r, 12, 12), S(r, 9f));
                    p.Fill();
                    p.fillColor = Color.white;
                    Circle(p, P(r, 9, 9), S(r, 3f));
                    p.Fill();
                    break;
                case "shield":   // 로고의 방패
                    p.fillColor = Hex("#2b3a78");
                    Poly(p, r, 12, 1, 22, 4, 21, 13, 12, 23, 3, 13, 2, 4);
                    p.Fill();
                    p.strokeColor = Gold;
                    p.Stroke();
                    p.fillColor = Hex("#5fe3ff");
                    Poly(p, r, 12, 7, 15, 12, 12, 17, 9, 12);
                    p.Fill();
                    break;
                case "chars":    // 사람 (M12 11a4 4 0 1 0 0-8 … M4 21v-2a8 6 0 0 1 16 0v2Z)
                    p.strokeColor = Cream;
                    Circle(p, P(r, 12, 7), S(r, 4f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(r, 4, 21));
                    p.LineTo(P(r, 4, 19));
                    p.BezierCurveTo(P(r, 4, 14.5f), P(r, 20, 14.5f), P(r, 20, 19));
                    p.LineTo(P(r, 20, 21));
                    p.ClosePath();
                    p.Stroke();
                    break;
                case "gacha":    // 별
                    p.strokeColor = Cream;
                    Poly(p, r, 12, 2, 14.9f, 8.6f, 22, 9.3f, 16.6f, 14, 18.2f, 21, 12, 17.3f, 5.8f, 21, 7.4f, 14, 2, 9.3f, 9.1f, 8.6f);
                    p.Stroke();
                    break;
                case "inv":      // 가방 (M8 7V4h8v3M3 7h18v14H3ZM3 12h18m-11 0v3h4v-3)
                    p.strokeColor = Cream;
                    Poly(p, r, 3, 7, 21, 7, 21, 21, 3, 21);
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(r, 8, 7));
                    p.LineTo(P(r, 8, 4));
                    p.LineTo(P(r, 16, 4));
                    p.LineTo(P(r, 16, 7));
                    p.Stroke();
                    Line(p, r, 3, 12, 21, 12);
                    Poly(p, r, 10, 12, 14, 12, 14, 15, 10, 15);
                    p.Stroke();
                    break;
                case "codex":    // 책
                    p.strokeColor = Cream;
                    p.BeginPath();
                    p.MoveTo(P(r, 12, 6));
                    p.BezierCurveTo(P(r, 9, 3), P(r, 6, 3), P(r, 3, 4));
                    p.LineTo(P(r, 3, 19));
                    p.BezierCurveTo(P(r, 6, 18), P(r, 9, 18), P(r, 12, 21));
                    p.BezierCurveTo(P(r, 15, 18), P(r, 18, 18), P(r, 21, 19));
                    p.LineTo(P(r, 21, 4));
                    p.BezierCurveTo(P(r, 18, 3), P(r, 15, 3), P(r, 12, 6));
                    p.ClosePath();
                    p.Stroke();
                    Line(p, r, 12, 6, 12, 21);
                    break;
                case "trophy":   // 도전 (트로피)
                    p.strokeColor = Cream;
                    p.BeginPath();
                    p.MoveTo(P(r, 6, 3));
                    p.LineTo(P(r, 18, 3));
                    p.LineTo(P(r, 18, 10));
                    p.BezierCurveTo(P(r, 18, 14), P(r, 6, 14), P(r, 6, 10));
                    p.ClosePath();
                    p.Stroke();
                    Line(p, r, 12, 14, 12, 18);
                    Line(p, r, 8, 21, 16, 21);
                    Line(p, r, 6, 5, 3, 5);
                    Line(p, r, 18, 5, 21, 5);
                    break;
                case "idle":     // 방치 보상 (선물)
                    p.fillColor = Hex("#c0465c");
                    Poly(p, r, 4, 10, 20, 10, 20, 21, 4, 21);
                    p.Fill();
                    p.fillColor = Gold;
                    Poly(p, r, 3, 7, 21, 7, 21, 11, 3, 11);
                    p.Fill();
                    Poly(p, r, 10.5f, 7, 13.5f, 7, 13.5f, 21, 10.5f, 21);
                    p.Fill();
                    break;
                case "mission":  // 미션 (체크 목록)
                    p.fillColor = Cream;
                    Poly(p, r, 5, 3, 19, 3, 19, 21, 5, 21);
                    p.Fill();
                    p.strokeColor = Hex("#2f8f5b");
                    p.lineWidth = S(r, 2f);
                    p.BeginPath();
                    p.MoveTo(P(r, 8, 9));
                    p.LineTo(P(r, 10, 11));
                    p.LineTo(P(r, 14, 7));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(r, 8, 16));
                    p.LineTo(P(r, 10, 18));
                    p.LineTo(P(r, 14, 14));
                    p.Stroke();
                    break;
                case "attend":   // 출석 (달력)
                    p.fillColor = Cream;
                    Poly(p, r, 3, 5, 21, 5, 21, 21, 3, 21);
                    p.Fill();
                    p.fillColor = Hex("#d9455f");
                    Poly(p, r, 3, 5, 21, 5, 21, 10, 3, 10);
                    p.Fill();
                    p.strokeColor = Hex("#d9455f");
                    Circle(p, P(r, 12, 15), S(r, 3f));
                    p.Stroke();
                    break;
            }
        }

        /// <summary>
        /// 덱 무대의 타일 판 (HTML <c>drawTiles</c>, <c>finishTile</c>): 판 좌표를 요소에 맞춰 그린다.
        /// HTML 캔버스는 cssW × cssH로 그린 뒤 CSS(object-fit: contain)로 칸에 맞춘다. 여기도 같게 줄여 가운데에 둔다.
        /// 그라데이션과 빛은 단색으로 줄였다.
        /// </summary>
        public static void Tiles(Painter2D p, Rect r, TileBoard b, LobbyView v)
        {
            float s = (float)Math.Min(r.width / b.CssW, r.height / b.CssH), ox = r.x + (r.width - (float)b.CssW * s) / 2f, oy = r.y + (r.height - (float)b.CssH * s) / 2f;
            float k = (float)b.K * s;
            Func<double, double, Vector2> at = delegate (double x, double y) { return new Vector2(ox + (float)x * k, oy + (float)y * k); };
            var marks = new string[TileBoard.Rows, TileBoard.Cols];
            foreach (SeatView seat in v.Seats)
                if (seat.HasSeat && seat.Id != null && seat.Row >= 0 && seat.Row < TileBoard.Rows && seat.Col >= 0 && seat.Col < TileBoard.Cols) marks[seat.Row, seat.Col] = seat.GradeColor;
            for (int row = 0; row < TileBoard.Rows; row++)
                for (int col = 0; col < TileBoard.Cols; col++)
                {
                    TilePoint t = b.TileOf(row, col);
                    double x = t.X, y = t.Y, w = b.W, h = b.H, sh = b.Shear, bottom = y + h, th = Math.Max(3, h * 0.09);
                    string g = marks[row, col];
                    // 면
                    p.fillColor = Hex("#1d4c64");
                    Quad(p, at(x, y), at(x + w, y), at(x + w - sh, bottom), at(x - sh, bottom));
                    p.Fill();
                    if (g != null)
                    {
                        p.fillColor = Hex(g, 0.28f);
                        Quad(p, at(x, y), at(x + w, y), at(x + w - sh, bottom), at(x - sh, bottom));
                        p.Fill();
                    }
                    // 두께 (아래의 어두운 띠)와 그 위의 밝은 선
                    double tt = (h - th) / h;
                    p.fillColor = Ink;
                    Quad(p, at(x - sh * tt, bottom - th), at(x + w - sh * tt, bottom - th), at(x + w - sh, bottom), at(x - sh, bottom));
                    p.Fill();
                    p.strokeColor = new Color(154f / 255f, 166f / 255f, 207f / 255f, 0.31f);
                    p.lineWidth = 1.5f * k;
                    p.BeginPath();
                    p.MoveTo(at(x - sh * tt, bottom - th - 1));
                    p.LineTo(at(x + w - sh * tt, bottom - th - 1));
                    p.Stroke();
                    // 이음새와 위의 밝은 선
                    p.strokeColor = Ink;
                    p.lineWidth = 2f * k;
                    Quad(p, at(x, y), at(x + w, y), at(x + w - sh, bottom), at(x - sh, bottom));
                    p.Stroke();
                    p.strokeColor = new Color(154f / 255f, 166f / 255f, 207f / 255f, 0.44f);
                    p.lineWidth = 1.6f * k;
                    p.BeginPath();
                    p.MoveTo(at(x + 3, y + 2));
                    p.LineTo(at(x + w - 3, y + 2));
                    p.Stroke();
                    // 덱 자리: 등급 색의 테두리
                    if (g != null)
                    {
                        p.strokeColor = Hex(g);
                        p.lineWidth = 2.5f * k;
                        Quad(p, at(x, y), at(x + w, y), at(x + w - sh, bottom), at(x - sh, bottom));
                        p.Stroke();
                    }
                }
        }

        static void Quad(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.LineTo(c);
            p.LineTo(d);
            p.ClosePath();
        }

        /// <summary>그림이 없는 캐릭터 (HTML: <c>c.arc(p.cx, p.cy - 50, 22, 0, TAU)</c>를 고유색으로).</summary>
        public static void Placeholder(Painter2D p, Rect r, TileBoard b, double cx, double cy, string color)
        {
            float s = (float)Math.Min(r.width / b.CssW, r.height / b.CssH), ox = r.x + (r.width - (float)b.CssW * s) / 2f, oy = r.y + (r.height - (float)b.CssH * s) / 2f;
            float k = (float)b.K * s;
            p.fillColor = Hex(color ?? "#e6c272");
            Circle(p, new Vector2(ox + (float)cx * k, oy + (float)(cy - 50) * k), 22f * k);
            p.Fill();
        }
    }
}
