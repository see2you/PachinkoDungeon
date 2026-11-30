using System;
using System.Collections.Generic;
using PD.Core;
using PD.Core.Pinball;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>
    /// 핀볼 판 그리기 (HTML game.js의 draw()와 도우미 rr, star, drawIcon, inked, strokePts, archPath, 아치의 등, pinFrameLight, lampOn, pinBgFrame을 글 그대로).
    /// <see cref="Canvas"/>에 적고 화면(Canvas2DView)이 그린다. reduceMotion은 false로 옮겼다 (유니티에는 움직임 줄이기 설정이 없다).
    /// </summary>
    public sealed partial class PinballView
    {
        public static readonly string[] PinFeverColors = { "#ff719e", "#ffc477", "#fff0ac", "#70f3e0", "#a48cff" };
        public static readonly string[] PinSpinColors = { "#8795ff", "#63e5ff", "#c698ff", "#eff4ff", "#5f99ff" };
        static readonly string[] RailFever = { "#ff6c9a", "#ffc372", "#fff3bf", "#6af1e9", "#b997ff" };
        static readonly string[] RailSpin = { "#4960c9", "#5fe3ff", "#b985ff", "#f6ecd6", "#5fe3ff" };

        readonly List<PinPoint> _lamps = new List<PinPoint>();

        // 아치 돌 위의 등. 왼쪽 벽 아래에서 시작해 아치를 넘어 오른쪽 벽 아래로 이어진다.
        void BuildLamps()
        {
            double g = FP / 2, seg = (H - R) / WALL_N, st = Math.PI / ARCH_N;
            for (int k = 0; k < WALL_N; k++) _lamps.Add(new PinPoint(-g, H - (k + 0.5) * seg));
            for (int k = ARCH_N - 1; k >= 0; k--)
            {
                if (k == (ARCH_N - 1) / 2) continue;
                double th = (k + 0.5) * st;
                _lamps.Add(new PinPoint(CX + (R + g) * JsMath.Cos(th), R - (R + g) * JsMath.Sin(th)));
            }
            for (int k = WALL_N - 1; k >= 0; k--) _lamps.Add(new PinPoint(W + g, H - (k + 0.5) * seg));
        }

        public IList<PinPoint> Lamps
        {
            get { return _lamps; }
        }

        Grad2D PinFrameLight(bool fever, double t)
        {
            Canvas2D ctx = Canvas;
            string[] colors = fever ? PinFeverColors : PinSpinColors;
            double shift = JsMath.Sin(t * (fever ? 2.3 : 3.6)) * W * .24;
            Grad2D gradient = ctx.CreateLinearGradient(shift, -TOP, W + shift, H);
            for (int i = 0; i < colors.Length; i++) gradient.AddColorStop((double)i / (colors.Length - 1), colors[i]);
            return gradient;
        }

        bool LampOn(int i, double t, bool fever)
        {
            if (t < Fx.WinUntil) return Math.Floor(t * 10) % 2 == 0;
            if (fever) return (i + Math.Floor(t * 5)) % 4 != 0;
            if (Board.Led.Spinning) return ((i - Math.Floor(t * 8)) % 6 + 6) % 6 < 3;
            return (i + Math.Floor(t * 1.4)) % 2 == 0;
        }

        /// <summary>HTML pinBgFrame: 지금 시각에 맞는 사제 배경 컷 (0부터). 그림이 없으면 -1.</summary>
        public int BgFrame(double nowMs)
        {
            if (BgCount <= 0) return -1;
            return (int)(Math.Floor(nowMs / 1000 * _cfg.BgFps) % BgCount);
        }

        // ───── 도우미 ─────

        static void Rr(Canvas2D c, double x, double y, double w, double h, double r)
        {
            c.BeginPath(); c.MoveTo(x + r, y); c.LineTo(x + w - r, y); c.QuadraticCurveTo(x + w, y, x + w, y + r);
            c.LineTo(x + w, y + h - r); c.QuadraticCurveTo(x + w, y + h, x + w - r, y + h); c.LineTo(x + r, y + h);
            c.QuadraticCurveTo(x, y + h, x, y + h - r); c.LineTo(x, y + r); c.QuadraticCurveTo(x, y, x + r, y); c.ClosePath();
        }

        static void Star(Canvas2D c, double x, double y, double ro, double ri)
        {
            c.BeginPath();
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + (i * Math.PI) / 5, rad = i % 2 != 0 ? ri : ro;
                c.LineTo(x + JsMath.Cos(a) * rad, y + JsMath.Sin(a) * rad);
            }
            c.ClosePath();
        }

        /// <summary>재화 아이콘 (HTML drawIcon의 gold, exp, box, ticket, 그 밖은 구슬). s는 한 변 크기.</summary>
        public static void DrawIcon(Canvas2D c, string kind, double x, double y, double s)
        {
            double u = s / 24;
            c.Save(); c.Translate(x, y); c.LineJoin = "round"; c.LineCap = "round";
            c.StrokeStyle = Ink; c.LineWidth = 2 * u;
            if (kind == "gold")
            {
                c.BeginPath(); c.Arc(0, 0, 10 * u, 0, TAU); c.FillStyle = Torch; c.Fill(); c.Stroke();
                c.BeginPath(); c.Arc(0, 0, 5.8 * u, 0, TAU); c.LineWidth = 1.8 * u; c.StrokeStyle = "#d98a10"; c.Stroke();
                c.BeginPath(); c.Arc(0, 0, 7.6 * u, Math.PI * 1.1, Math.PI * 1.5); c.LineWidth = 1.5 * u; c.StrokeStyle = "#fff6cf"; c.Stroke();
            }
            else if (kind == "exp")
            {
                c.BeginPath(); c.MoveTo(0, -10.5 * u); c.LineTo(8.5 * u, -4 * u); c.LineTo(8.5 * u, 4 * u); c.LineTo(0, 10.5 * u); c.LineTo(-8.5 * u, 4 * u); c.LineTo(-8.5 * u, -4 * u); c.ClosePath();
                c.FillStyle = Aqua; c.Fill(); c.Stroke();
                c.BeginPath(); c.MoveTo(-8.5 * u, -4 * u); c.LineTo(0, -0.5 * u); c.LineTo(8.5 * u, -4 * u); c.MoveTo(0, -0.5 * u); c.LineTo(0, 10.5 * u);
                c.LineWidth = 1.3 * u; c.StrokeStyle = "rgba(255,255,255,.7)"; c.Stroke();
            }
            else if (kind == "box")
            {
                Rr(c, -10 * u, -2 * u, 20 * u, 11.5 * u, 2.5 * u); c.FillStyle = "#b8632a"; c.Fill(); c.Stroke();
                c.BeginPath(); c.MoveTo(-10 * u, -2 * u); c.LineTo(-10 * u, -4.5 * u); c.QuadraticCurveTo(-10 * u, -10 * u, -4.5 * u, -10 * u); c.LineTo(4.5 * u, -10 * u); c.QuadraticCurveTo(10 * u, -10 * u, 10 * u, -4.5 * u); c.LineTo(10 * u, -2 * u); c.ClosePath();
                c.FillStyle = "#dd8a48"; c.Fill(); c.Stroke();
                Rr(c, -2.6 * u, -5 * u, 5.2 * u, 6.6 * u, 1.2 * u); c.FillStyle = Torch; c.Fill(); c.LineWidth = 1.5 * u; c.Stroke();
            }
            else if (kind == "ticket")
            {
                c.BeginPath(); c.MoveTo(-10 * u, -6.5 * u); c.LineTo(10 * u, -6.5 * u); c.LineTo(10 * u, -2.4 * u); c.ArcCcw(10 * u, 0, 2.4 * u, -Math.PI / 2, Math.PI / 2);
                c.LineTo(10 * u, 6.5 * u); c.LineTo(-10 * u, 6.5 * u); c.LineTo(-10 * u, 2.4 * u); c.ArcCcw(-10 * u, 0, 2.4 * u, Math.PI / 2, -Math.PI / 2); c.ClosePath();
                c.FillStyle = Rose; c.Fill(); c.Stroke();
                Star(c, 0, 0.3 * u, 4.4 * u, 1.9 * u); c.FillStyle = Cream; c.Fill();
            }
            else
            {
                Grad2D g = c.CreateRadialGradient(-3 * u, -3 * u, 1 * u, 0, 0, 10 * u);
                g.AddColorStop(0, "#ffffff"); g.AddColorStop(0.35, Cream); g.AddColorStop(1, Torch);
                c.BeginPath(); c.Arc(0, 0, 9.5 * u, 0, TAU); c.FillGrad = g; c.Fill(); c.Stroke();
            }
            c.Restore();
        }

        void Inked(string text, double x, double y, double size, string fill, double ow)
        {
            Canvas2D ctx = Canvas;
            ctx.Font = JsNum.ToString(size) + "px " + FontDisp;
            if (ow != 0)
            {
                ctx.LineWidth = ow; ctx.StrokeStyle = Ink; ctx.StrokeText(text, x, y);
            }
            ctx.FillStyle = fill; ctx.FillText(text, x, y);
        }

        void StrokePts(IList<PinPoint> pts, double w, string color)
        {
            Canvas2D ctx = Canvas;
            ctx.BeginPath(); ctx.MoveTo(pts[0].X, pts[0].Y);
            for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i].X, pts[i].Y);
            ctx.LineWidth = w; ctx.StrokeStyle = color; ctx.Stroke();
        }

        void ArchPath(double g, double bottom)
        {
            Canvas2D ctx = Canvas;
            ctx.BeginPath(); ctx.MoveTo(-g, bottom); ctx.LineTo(-g, R); ctx.Arc(CX, R, R + g, Math.PI, 0); ctx.LineTo(W + g, bottom); ctx.ClosePath();
        }

        static string Fixed(double v, int d)
        {
            return JsNum.ToFixed(v, d);
        }

        // ───── 판 그리기 (HTML draw) ─────

        /// <summary>판 한 장을 <see cref="Canvas"/>에 적는다. nowMs: 화면 시각 (사제 배경의 컷, 바깥 레일의 빛).</summary>
        public void DrawBoard(double nowMs)
        {
            Canvas2D ctx = Canvas;
            ctx.Clear();
            PinballSim sim = Board.Sim;
            PinballLed led = Board.Led;
            double sx = CanvasW / VW, sy = CanvasH / VH, t = sim.T;
            bool fever = Board.FeverLeft > 0;
            bool spinning = led.Spinning;
            ctx.SetTransform(1, 0, 0, 1, 0, 0);
            ctx.ClearRect(0, 0, CanvasW, CanvasH);
            ctx.SetTransform(sx, 0, 0, sy, FP * sx, TOP * sy);
            ctx.TextAlign = "center"; ctx.LineJoin = "round"; ctx.LineCap = "round";

            // 돌 아치와 받침
            ArchPath(FP - 1.5, H + BASE - 1.5);
            Grad2D g = ctx.CreateLinearGradient(0, -TOP, 0, H);
            // 금속 띠: 크림 → 금 → 짙은 금 → 금
            g.AddColorStop(0, "#f6ecd6"); g.AddColorStop(0.22, "#e6c272"); g.AddColorStop(0.66, "#b88a3a"); g.AddColorStop(1, "#e6c272");
            ctx.FillGrad = g; ctx.Fill();
            // 피버와 추첨의 조명: 안쪽 아치 띠에 흐른다
            if (fever || spinning)
            {
                string[] cols = fever ? RailFever : RailSpin;
                double span = W + FP * 2, ph = ((nowMs / 1000) / (fever ? 1.7 : 1.05)) % 1;
                Grad2D lg0 = ctx.CreateLinearGradient(-FP - ph * span, 0, -FP - ph * span + span * 2, 0);
                for (int r2 = 0; r2 < 2; r2++) for (int c = 0; c < cols.Length; c++) lg0.AddColorStop((double)(r2 * cols.Length + c) / (cols.Length * 2), cols[c]);
                lg0.AddColorStop(1, cols[0]);
                ctx.GlobalAlpha = 0.72; ctx.FillGrad = lg0; ctx.Fill(); ctx.GlobalAlpha = 1;
            }
            ctx.LineWidth = 3; ctx.StrokeStyle = Ink; ctx.Stroke();
            ArchPath(1.5, H + 1.5); ctx.LineWidth = 2; ctx.StrokeStyle = "#121a3a"; ctx.Stroke();
            double st = Math.PI / ARCH_N, seg = (H - R) / WALL_N;
            ctx.BeginPath();
            for (int k = 1; k < ARCH_N; k++)
            {
                double c = JsMath.Cos(k * st), sn = JsMath.Sin(k * st);
                ctx.MoveTo(CX + (R + 3) * c, R - (R + 3) * sn); ctx.LineTo(CX + (R + FP - 5) * c, R - (R + FP - 5) * sn);
            }
            for (int k = 0; k <= WALL_N; k++)
            {
                double y = R + k * seg;
                ctx.MoveTo(-FP + 5, y); ctx.LineTo(-3, y); ctx.MoveTo(W + 3, y); ctx.LineTo(W + FP - 5, y);
            }
            ctx.LineWidth = 2; ctx.StrokeStyle = Shade; ctx.Stroke();

            // 판 안쪽
            ctx.Save();
            ArchPath(0, H);
            g = ctx.CreateLinearGradient(0, 0, 0, H); g.AddColorStop(0, "#22306a"); g.AddColorStop(1, "#0b1024");
            ctx.FillGrad = g; ctx.Fill(); ctx.Clip();
            // 배경은 판의 가로 확대를 상쇄해 원본 이미지 비율과 가운데 정렬을 유지한다
            int bgF = BgFrame(nowMs);
            if (bgF >= 0)
            {
                double imageWidth = H * (sy / sx) * (BgW / BgH);
                ctx.DrawBg(bgF, CX - imageWidth / 2, 0, imageWidth, H);
                double dim = _cfg.BgDim;
                if (dim > 0) { ctx.FillStyle = "rgba(8,6,20," + JsNum.ToString(dim) + ")"; ctx.FillRect(0, 0, W, H); }
            }
            g = ctx.CreateRadialGradient(CX, 30, 10, CX, 30, 280);
            g.AddColorStop(0, "rgba(255,200,58,.2)"); g.AddColorStop(1, "rgba(255,200,58,0)");
            ctx.FillGrad = g; ctx.FillRect(0, 0, W, 320);
            ctx.BeginPath();
            {
                int j = 0;
                for (double y = 24; y < _cfg.SlotTop; j++, y += 32)
                {
                    ctx.MoveTo(0, y); ctx.LineTo(W, y);
                    for (double x = j % 2 != 0 ? 40 : 0; x <= W; x += 80) { ctx.MoveTo(x, y); ctx.LineTo(x, y + 32); }
                }
            }
            ctx.LineWidth = 1; ctx.StrokeStyle = "rgba(255,243,214,.045)"; ctx.Stroke();

            // 바닥 칸
            int n = _cfg.Slots.Count;
            double sw = W / n, top = _cfg.SlotTop;
            for (int i = 0; i < n; i++)
            {
                SlotDef def = _cfg.Slots[i];
                double x0 = i * sw, mid = x0 + sw / 2;
                string bas = def.Kind == "gold" ? Torch : def.Kind == "exp" ? Aqua : Rose;
                // 파인 주머니: 금 테두리 안이 위에서 아래로 어두움 → 칸의 색 → 남색
                Rr(ctx, x0 + 2, top + 1, sw - 4, H - top - 1, 7);
                Grad2D pg = ctx.CreateLinearGradient(0, top, 0, H); pg.AddColorStop(0, fever ? "#f6ecd6" : "#e6c272"); pg.AddColorStop(0.34, "#b88a3a"); pg.AddColorStop(1, "#0b1024"); ctx.FillGrad = pg; ctx.Fill();
                Rr(ctx, x0 + 5, top + 4, sw - 10, H - top - 6, 5);
                pg = ctx.CreateLinearGradient(0, top, 0, H); pg.AddColorStop(0, "#0b1024"); pg.AddColorStop(0.67, "rgba(27,18,38,.6)"); pg.AddColorStop(1, "#121a3a"); ctx.FillGrad = pg; ctx.Fill();
                ctx.GlobalAlpha = fever && def.Kind != "mystery" ? 0.5 : 0.3; ctx.FillStyle = bas; ctx.Fill(); ctx.GlobalAlpha = 1; ctx.LineWidth = 2; ctx.StrokeStyle = Ink; ctx.Stroke();
                double age = i < Fx.SlotHit.Length ? t - Fx.SlotHit[i] : double.NaN;
                if (age < 0.25) { ctx.GlobalAlpha = 0.65 * (1 - age / 0.25); ctx.FillStyle = Cream; ctx.FillRect(x0, top, sw, H - top); }
                ctx.GlobalAlpha = 1;
                ctx.FillStyle = bas; ctx.FillRect(x0 + 6, top, sw - 12, 3);
                if (def.Kind == "mystery")
                {
                    double pulse = 1 + 0.06 * JsMath.Sin(t * 4);
                    Inked("?", mid, top + 54, JsMath.Round(44 * pulse), Rose, 5);
                }
                else
                {
                    DrawIcon(ctx, def.Kind, mid, top + 21, 21);
                    double sv = GameRules.ScaleReward(_db, def.Kind, def.Amount * ShotMultNow, BallMult()) * (fever ? _cfg.FeverMult : 1);   // 발사 배수를 곱한 값 (W-8). 네 자리까지는 쉼표 없이
                    Inked(sv < 10000 ? JsNum.ToString(sv) : GameRules.FmtNum(sv), mid, top + 58, sv >= 1000 ? 19 : 23, fever ? Ember : Cream, 4);
                }
            }

            // 핀
            double pinR = _cfg.PinR;
            foreach (PinballPin p in sim.Pins)
            {
                double age = t - p.Hit;
                bool hot = age < 0.14;
                if (hot)
                {
                    ctx.BeginPath(); ctx.Arc(p.X, p.Y, pinR + 2 + age * 60, 0, TAU); ctx.LineWidth = 1.5;
                    ctx.StrokeStyle = "rgba(255,243,214," + Fixed(0.6 * (1 - age / 0.14), 2) + ")"; ctx.Stroke();
                }
                ctx.BeginPath(); ctx.Arc(p.X + 1.2, p.Y + 1.8, pinR + 0.6, 0, TAU); ctx.FillStyle = "rgba(0,0,0,.45)"; ctx.Fill();   // 못의 그림자
                ctx.BeginPath(); ctx.Arc(p.X, p.Y, pinR + 1.2, 0, TAU); ctx.FillStyle = Ink; ctx.Fill();
                if (hot) ctx.FillStyle = Cream;
                else
                {
                    Grad2D pg2 = ctx.CreateRadialGradient(p.X - 1.2, p.Y - 1.4, 0.3, p.X, p.Y, pinR);
                    pg2.AddColorStop(0, "#f6ecd6"); pg2.AddColorStop(0.45, "#e6c272"); pg2.AddColorStop(1, "#b88a3a"); ctx.FillGrad = pg2;
                }
                ctx.BeginPath(); ctx.Arc(p.X, p.Y, pinR, 0, TAU); ctx.Fill();
                ctx.BeginPath(); ctx.Arc(p.X - 1.2, p.Y - 1.2, 1.3, 0, TAU); ctx.FillStyle = "rgba(255,255,255,.75)"; ctx.Fill();
            }

            // 칸막이
            for (int k = 1; k < n; k++)
            {
                var post = new[] { new PinPoint(k * sw, top + 4), new PinPoint(k * sw, H + 6) };
                StrokePts(post, 9, Ink); StrokePts(post, 6, Stone);
            }

            // 흔들 날개
            PinballSwing wing = sim.Swing;
            SwingDef wc = _cfg.Swing;
            bool wFlash = t - wing.Hit < 0.1;
            ctx.LineWidth = 1.5; ctx.StrokeStyle = "rgba(255,243,214,.16)";
            ctx.BeginPath(); ctx.Arc(wc.X, wc.Y, wc.Half + 5, -wc.Amp, wc.Amp); ctx.Stroke();
            ctx.BeginPath(); ctx.Arc(wc.X, wc.Y, wc.Half + 5, Math.PI - wc.Amp, Math.PI + wc.Amp); ctx.Stroke();
            var blade = new[] { new PinPoint(wing.X1, wing.Y1), new PinPoint(wing.X2, wing.Y2) };
            StrokePts(blade, wc.R * 2 + 3.5, Ink); StrokePts(blade, wc.R * 2, wFlash ? Cream : Torch);
            ctx.BeginPath(); ctx.Arc(wc.X, wc.Y, 3.4, 0, TAU); ctx.FillStyle = Ink; ctx.Fill();
            ctx.BeginPath(); ctx.Arc(wc.X, wc.Y, 1.6, 0, TAU); ctx.FillStyle = Cream; ctx.Fill();

            // 상자 표적
            foreach (PinballBumper bp in sim.Bumpers)
            {
                bool alive = bp.Hp > 0;
                double age = t - bp.Hit, br = _cfg.BumperR;
                bool flash = age < 0.12;
                ctx.Save(); ctx.Translate(bp.X, bp.Y);
                if (alive)
                {
                    if (flash) { double k = 1 + 0.14 * (1 - age / 0.12); ctx.Scale(k, k); }
                    ctx.BeginPath(); ctx.Arc(0, 0, br, 0, TAU); ctx.FillStyle = flash ? Cream : "#4a2f6e"; ctx.Fill();
                    ctx.LineWidth = 2.5; ctx.StrokeStyle = Ink; ctx.Stroke();
                    ctx.BeginPath(); ctx.Arc(0, 0, br - 4, 0, TAU); ctx.LineWidth = 4; ctx.StrokeStyle = "rgba(27,18,38,.55)"; ctx.Stroke();
                    double done = (_cfg.BumperHP - bp.Hp) / _cfg.BumperHP;
                    if (done > 0) { ctx.BeginPath(); ctx.Arc(0, 0, br - 4, -Math.PI / 2, -Math.PI / 2 + TAU * done); ctx.LineWidth = 4; ctx.LineCap = "butt"; ctx.StrokeStyle = Torch; ctx.Stroke(); ctx.LineCap = "round"; }
                    DrawIcon(ctx, "box", 0, 0.5, 19);
                }
                else
                {
                    ctx.SetLineDash(4, 5); ctx.BeginPath(); ctx.Arc(0, 0, br, 0, TAU); ctx.LineWidth = 2; ctx.StrokeStyle = Dim; ctx.Stroke(); ctx.SetLineDash();
                    ctx.Font = "12px " + FontBody; ctx.FillStyle = Dim; ctx.FillText(Fixed(JsMath.Max(0, bp.DownUntil - t), 1) + "초", 0, 4);
                }
                ctx.Restore();
            }

            // 고리: 그릇 바닥에 붙어 있다
            RingDef rg = _cfg.Ring;
            double rx = rg.X, rAge = t - Fx.RingHit;
            if (rAge < 0.3) { ctx.BeginPath(); ctx.Arc(rx, rg.Y, rg.R + rAge * 90, 0, TAU); ctx.LineWidth = 3; ctx.StrokeStyle = "rgba(255,111,181," + Fixed(0.8 * (1 - rAge / 0.3), 2) + ")"; ctx.Stroke(); }
            ctx.BeginPath(); ctx.Arc(rx, rg.Y, rg.R, 0, TAU); ctx.FillStyle = Ink; ctx.Fill();
            ctx.LineWidth = 7; ctx.StrokeStyle = Ink; ctx.Stroke();
            ctx.LineWidth = 4; ctx.StrokeStyle = Rose; ctx.Stroke();
            double spin = t * 3;
            ctx.LineWidth = 2; ctx.StrokeStyle = "rgba(255,111,181,.7)";
            ctx.BeginPath(); ctx.Arc(rx, rg.Y, 9, spin, spin + 2.2); ctx.Stroke();
            ctx.BeginPath(); ctx.Arc(rx, rg.Y, 5, spin + 2.6, spin + 4.8); ctx.Stroke();
            DrawIcon(ctx, "ticket", rx, rg.Y - rg.R - 15 + JsMath.Sin(t * 2.4) * 2.5, 22);

            // 지붕, 그릇, 벽 턱
            var guides = new List<List<PinPoint>> { sim.RoofPts, sim.BowlPts };
            guides.AddRange(sim.LedgePts);
            foreach (List<PinPoint> pts in guides) { StrokePts(pts, _cfg.GuideR * 2 + 3.5, Ink); StrokePts(pts, _cfg.GuideR * 2, Stone); }

            // 발사 관과 반원 범퍼 (오른쪽 아래 → 오른쪽 위의 출구 → 상단 가운데)
            LaunchDef la = _cfg.Launch;
            double[][] rl = la.Rail;
            DeflectorDef df = la.Deflector;
            ctx.Save(); ctx.LineCap = "round"; ctx.LineJoin = "round";
            ctx.BeginPath(); ctx.MoveTo(rl[0][0], rl[0][1]); ctx.LineTo(rl[1][0], rl[1][1]); ctx.QuadraticCurveTo(rl[2][0], rl[2][1], rl[3][0], rl[3][1]);
            ctx.StrokeStyle = Ink; ctx.LineWidth = la.Tube * 1.23; ctx.Stroke();
            ctx.StrokeStyle = "#e6c272"; ctx.LineWidth = la.Tube; ctx.Stroke();
            ctx.StrokeStyle = "#192446"; ctx.LineWidth = la.Tube * 0.8; ctx.Stroke();
            ctx.Restore();
            double sAge = t - Fx.SpawnAt;
            Grad2D lg = ctx.CreateRadialGradient(rl[0][0] - 3, rl[0][1] - 3, 1, rl[0][0], rl[0][1], 9); lg.AddColorStop(0, "#f6ecd6"); lg.AddColorStop(0.45, "#ffd36a"); lg.AddColorStop(1, "#b88a3a");
            ctx.BeginPath(); ctx.Arc(rl[0][0], rl[0][1], 9, 0, TAU); ctx.FillGrad = lg; ctx.Fill(); ctx.LineWidth = 1.2; ctx.StrokeStyle = Ink; ctx.Stroke();
            if (sAge < 0.12) { ctx.BeginPath(); ctx.Arc(rl[0][0], rl[0][1], 9 + 10 * (sAge / 0.12), 0, TAU); ctx.LineWidth = 2; ctx.StrokeStyle = "rgba(255,243,214," + Fixed(0.7 * (1 - sAge / 0.12), 2) + ")"; ctx.Stroke(); }
            ctx.BeginPath(); ctx.Arc(df.X, df.Y, df.R, 0, Math.PI); ctx.ClosePath();
            double dAge = t - Fx.DeflAt;
            ctx.FillStyle = dAge < 0.12 ? "#3aa7c9" : "#14516b"; ctx.Fill(); ctx.LineWidth = 4.9; ctx.StrokeStyle = Ink; ctx.Stroke(); ctx.LineWidth = 2.2; ctx.StrokeStyle = "#e6c272"; ctx.Stroke();

            // 구슬
            foreach (PinBall b in sim.Balls)
            {
                if (b.Rail == null)
                {
                    ctx.BeginPath(); ctx.MoveTo(b.X - b.Vx * 0.022, b.Y - b.Vy * 0.022); ctx.LineTo(b.X, b.Y);
                    ctx.LineWidth = b.R * 1.5; ctx.StrokeStyle = "rgba(255,200,58,.22)"; ctx.Stroke();
                }
                DrawIcon(ctx, "ball", b.X, b.Y, b.R * 2 * (24.0 / 19));
            }
            foreach (PinballShot q in Board.Queue)
            {
                PinPoint lp = Board.LaunchPos(q, t);
                DrawIcon(ctx, "ball", lp.X, lp.Y, _cfg.BallR * 2 * (24.0 / 19));   // 관 안의 구슬
            }

            // 불티
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                double age = t - p.Born;
                if (age > p.Life) { Particles.RemoveAt(i); continue; }
                ctx.GlobalAlpha = 1 - age / p.Life; ctx.FillStyle = p.Color;
                ctx.BeginPath(); ctx.Arc(p.X + p.Vx * age, p.Y + p.Vy * age + 350 * age * age, p.R, 0, TAU); ctx.Fill();
            }
            ctx.GlobalAlpha = 1;

            // 보상 글자
            for (int i = Floaters.Count - 1; i >= 0; i--)
            {
                Floater f = Floaters[i];
                double age = t - f.Born;
                if (age > 0.9) { Floaters.RemoveAt(i); continue; }
                ctx.GlobalAlpha = age > 0.6 ? 1 - (age - 0.6) / 0.3 : 1;
                Inked(f.Text, JsMath.Min(W - 34, JsMath.Max(34, f.X)), f.Y - age * 38, 17, f.Color, 4);
            }
            ctx.GlobalAlpha = 1;

            // 큰 알림
            if (Fx.Banner != null)
            {
                double age = t - Fx.Banner.Born;
                if (age > 1.3) Fx.Banner = null;
                else
                {
                    double k = JsMath.Min(1, age / 0.18), sc = 0.5 + 0.5 * k + 0.18 * JsMath.Sin(k * Math.PI);
                    ctx.Save(); ctx.Translate(CX, 452); ctx.Scale(sc, sc);
                    ctx.GlobalAlpha = age > 1 ? 1 - (age - 1) / 0.3 : 1;
                    Inked(Fx.Banner.Text, 0, 0, 46, Fx.Banner.Color, 9);
                    ctx.Restore(); ctx.GlobalAlpha = 1;
                }
            }

            ctx.Restore();

            // 둘레만 비춰 구슬과 목표물은 계속 또렷하게 보이게 한다
            if (fever || spinning)
            {
                ctx.Save();
                Grad2D light = PinFrameLight(fever, t);
                ArchPath(FP / 2, H + BASE / 2);
                ctx.StrokeGrad = light; ctx.LineWidth = fever ? 8 : 5;
                ctx.GlobalAlpha = .82 + .15 * JsMath.Sin(t * Math.PI * (fever ? 2 : 2.9));
                ctx.Stroke();
                if (spinning)
                {
                    ArchPath(FP / 2, H + BASE / 2);
                    ctx.SetLineDash(22, 38); ctx.LineDashOffset = -t * 132;
                    ctx.GlobalAlpha = .9; ctx.StrokeStyle = "#eaf7ff"; ctx.LineWidth = 2.5; ctx.Stroke();
                }
                ctx.Restore();
            }

            ArchPath(0, H); ctx.LineWidth = 3; ctx.StrokeStyle = Ink; ctx.Stroke();
            ArchPath(4, H); ctx.LineWidth = 1.2; ctx.StrokeStyle = "rgba(246,236,214,.55)"; ctx.Stroke();   // 안쪽 선

            // 쐐기돌과 등
            ctx.BeginPath(); ctx.Arc(CX, R, R + FP + 3, -7 * st, -6 * st); ctx.ArcCcw(CX, R, R - 1.5, -6 * st, -7 * st); ctx.ClosePath();
            ctx.FillStyle = Torch; ctx.Fill(); ctx.LineWidth = 3; ctx.StrokeStyle = Ink; ctx.Stroke();
            DrawIcon(ctx, "ball", CX, -FP / 2 - 1, 13);
            for (int i = 0; i < _lamps.Count; i++)
            {
                PinPoint l = _lamps[i];
                bool on = LampOn(i, t, fever);
                string[] colors = fever ? PinFeverColors : spinning ? PinSpinColors : null;
                string tone = colors != null ? colors[i % colors.Length] : Torch;
                if (on)
                {
                    ctx.BeginPath(); ctx.Arc(l.X, l.Y, 6.5, 0, TAU);
                    ctx.GlobalAlpha = .34; ctx.FillStyle = tone; ctx.Fill(); ctx.GlobalAlpha = 1;
                }
                ctx.BeginPath(); ctx.Arc(l.X, l.Y, 3.4, 0, TAU); ctx.FillStyle = on ? tone : "#8a6a3a"; ctx.Fill();
                ctx.LineWidth = 1.5; ctx.StrokeStyle = Ink; ctx.Stroke();
            }
        }
    }
}
