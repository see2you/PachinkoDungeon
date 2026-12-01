using System;
using System.Collections.Generic;
using PD.Core;

namespace PD.Game
{
    /// <summary>상태 표시에 넘기는 것 (HTML의 o: t 실제 시계(초), age 그 일 뒤의 시간(초), th 색 단(없으면 STEEL·HEAL), frac 남은 몫(모르면 1), reduce 움직임 줄이기).</summary>
    public sealed class FxStatusOpt
    {
        public double T, Age, Frac = 1;
        public FxTheme Th;
        public bool Reduce;
    }

    /// <summary>
    /// U4-d3b3: 전투 중 캐릭터에 남는 상태 표시 (HTML js/fx_status.js <c>FxStatus</c>: 보호막 shield, 막은 순간 shieldHit, 다 닳은 순간 shieldBreak, 회복 heal).
    /// 스킬이 나가는 순간의 이펙트와 달리 효과가 남은 동안 캐릭터에 붙어 있다. 글 그대로 옮겼다 (셈의 차례까지). x, yFoot: 캐릭터의 발 가운데, h: 캐릭터의 키 (판 좌표).
    /// </summary>
    public static class FxStatus
    {
        public static readonly FxTheme Steel = new FxTheme(new[] { 240, 248, 255 }, new[] { 160, 205, 255 }, new[] { 95, 150, 235 }, new[] { 50, 85, 190 }, null, "", 0);
        public static readonly FxTheme Heal = new FxTheme(new[] { 240, 255, 244 }, new[] { 170, 240, 190 }, new[] { 90, 210, 130 }, new[] { 30, 130, 80 }, null, "", 0);

        /// <summary>HTML <c>FxStatus.LEN</c>: 막은 순간 0.25초, 다 닳은 순간 0.45초, 회복 0.6초.</summary>
        public const double LenShieldHit = 0.25, LenShieldBreak = 0.45, LenHeal = 0.6;

        static string Rgba(int[] c, double a)
        {
            return DungeonFx.Rgba(c, a);
        }

        static double Clamp(double v)
        {
            return JsMath.Max(0, JsMath.Min(1, v));
        }

        static double EaseOut(double k)
        {
            return 1 - JsMath.Pow(1 - k, 3);
        }

        /// <summary>유리 하이라이트: 가운데가 두껍고 끝이 사라지는 면.</summary>
        static void Arc(CanvasRec ctx, double x, double y, double rx, double ry, double start, double sweep, double width, FxTheme th, double alpha)
        {
            if (alpha <= .01 || rx <= 0 || ry <= 0) return;
            var points = new List<double[]>();
            double count = JsMath.Max(12, Math.Ceiling(Math.Abs(sweep) * 12));
            for (int i = 0; i <= count; i++)
            {
                double k = i / count, ang = start + sweep * k;
                points.Add(new[] { JsMath.Cos(ang), JsMath.Sin(ang), width * JsMath.Sin(Math.PI * k) });
            }
            foreach (var L in new[] { new { s = 1.0, c = th.Deep, o = .74 }, new { s = .55, c = th.Mid, o = .91 }, new { s = .16, c = th.Core, o = .88 } })
            {
                ctx.BeginPath();
                foreach (double[] p in points) ctx.LineTo(x + p[0] * (rx + p[2] * L.s), y + p[1] * (ry + p[2] * L.s));
                for (int i = (int)count; i >= 0; i--)
                {
                    double[] p = points[i];
                    ctx.LineTo(x + p[0] * (rx - p[2] * L.s), y + p[1] * (ry - p[2] * L.s));
                }
                ctx.ClosePath();
                ctx.FillStyle = Rgba(L.c, alpha * L.o);
                ctx.Fill();
            }
        }

        static void Light(CanvasRec ctx, double x, double y, double r, FxTheme th, double alpha, double flat = 1)
        {
            if (alpha <= .01 || r <= 0) return;
            ctx.Save();
            ctx.Translate(x, y);
            ctx.Scale(1, flat);
            int g = ctx.CreateRadialGradient(0, 0, 0, 0, 0, r);
            ctx.AddColorStop(g, 0, Rgba(th.Hot, alpha));
            ctx.AddColorStop(g, .36, Rgba(th.Mid, alpha * .62));
            ctx.AddColorStop(g, 1, Rgba(th.Deep, 0));
            ctx.FillGradient(g);
            ctx.FillRect(-r, -r, r * 2, r * 2);
            ctx.Restore();
        }

        static void GlassEdge(CanvasRec ctx, double x, double y, double rx, double ry, double side, FxTheme th, double a)
        {
            ctx.Save();
            ctx.Translate(x, y);
            ctx.Scale(side, 1);
            int glass = ctx.CreateLinearGradient(rx * .50, -ry * .62, rx * 1.05, ry * .62);
            ctx.AddColorStop(glass, 0, Rgba(th.Mid, a * 0));
            ctx.AddColorStop(glass, .37, Rgba(th.Deep, a * .40));
            ctx.AddColorStop(glass, .61, Rgba(th.Mid, a * .47));
            ctx.AddColorStop(glass, .75, Rgba(th.Hot, a * .56));
            ctx.AddColorStop(glass, .88, Rgba(th.Core, a * .48));
            ctx.AddColorStop(glass, 1, Rgba(th.Hot, a * 0));
            ctx.BeginPath();
            ctx.MoveTo(rx * .21, -ry * .99);
            ctx.BezierCurveTo(rx * .97, -ry, rx * 1.15, -ry * .18, rx * .92, ry * .69);
            ctx.QuadraticCurveTo(rx * .83, ry * .87, rx * .58, ry * .92);
            ctx.BezierCurveTo(rx * .98, ry * .43, rx * .87, -ry * .62, rx * .21, -ry * .99);
            ctx.FillGradient(glass);
            ctx.Fill();
            Arc(ctx, 0, 0, rx, ry, -1.08, 1.76, JsMath.Max(1.25, rx * .11), th, a * .77);
            Arc(ctx, 0, 0, rx * .85, ry * .94, -.58, .60, JsMath.Max(.8, rx * .07), th, a * .54);
            ctx.Restore();
        }

        static void Spark(CanvasRec ctx, double x, double y, double r, double angle, FxTheme th, double a)
        {
            if (r <= 0 || a <= .01) return;
            ctx.Save();
            ctx.Translate(x, y);
            ctx.Rotate(angle);
            ctx.BeginPath();
            ctx.MoveTo(-r, 0);
            ctx.QuadraticCurveTo(0, -r * .07, 0, -r);
            ctx.QuadraticCurveTo(r * .08, 0, r, 0);
            ctx.QuadraticCurveTo(0, r * .08, 0, r);
            ctx.QuadraticCurveTo(-r * .07, 0, -r, 0);
            ctx.FillStyle = Rgba(th.Core, a);
            ctx.Fill();
            ctx.Restore();
        }

        /// <summary>HTML <c>FxStatus.shield</c>: 보호막이 남아 있는 동안 매 프레임 (캐릭터를 그린 뒤).</summary>
        public static void Shield(CanvasRec ctx, double x, double yFoot, double h, FxStatusOpt o)
        {
            if (!(h > 0)) return;
            o = o ?? new FxStatusOpt();
            FxTheme th = o.Th ?? Steel;
            double t = o.T, frac = Clamp(o.Frac);
            if (frac == 0) return;
            double a = .42 + .58 * frac, rx = h * .44, ry = h * .56, y = yFoot - h * .52;
            ctx.Save();
            ctx.Set("globalCompositeOperation", "source-over");
            GlassEdge(ctx, x, y + h * .10, rx * .97, ry * .80, -1, th, a * .50);
            GlassEdge(ctx, x, y, rx, ry, 1, th, a);
            ctx.Set("globalCompositeOperation", "lighter");
            Arc(ctx, x, y, rx, ry, Math.PI * 1.20, Math.PI * .46, h * .021, th, a * .56);
            double rail = yFoot + h * .015;
            Arc(ctx, x, rail, rx * .89, h * .092, .09, .94, h * .019, th, a * .59);
            Arc(ctx, x, rail, rx * .89, h * .092, Math.PI - 1.03, .94, h * .019, th, a * .49);
            if (!o.Reduce)
            {
                double angle = -.96 + (JsMath.Sin(t * 1.75) * .5 + .5) * 1.24;
                Spark(ctx, x + JsMath.Cos(angle) * rx, y + JsMath.Sin(angle) * ry, h * .042, .26, th, a * .79);
            }
            if (frac < .30)
            {
                double fade = (1 - frac / .30) * a;
                ctx.BeginPath();
                ctx.MoveTo(x + rx * .93, y - ry * .31);
                ctx.LineTo(x + rx * .76, y - ry * .13);
                ctx.LineTo(x + rx * .89, y + ry * .03);
                ctx.LineTo(x + rx * .72, y + ry * .17);
                ctx.MoveTo(x + rx * .76, y - ry * .13);
                ctx.LineTo(x + rx * .61, y - ry * .16);
                ctx.StrokeStyle = Rgba(th.Mid, fade * .70);
                ctx.LineWidth = h * .033;
                ctx.Stroke();
                ctx.StrokeStyle = Rgba(th.Hot, fade);
                ctx.LineWidth = h * .009;
                ctx.Stroke();
            }
            ctx.Restore();
        }

        /// <summary>HTML <c>FxStatus.shieldHit</c>: 보호막이 피해를 막은 순간부터 0.25초.</summary>
        public static void ShieldHit(CanvasRec ctx, double x, double yFoot, double h, FxStatusOpt o)
        {
            o = o ?? new FxStatusOpt();
            FxTheme th = o.Th ?? Steel;
            double k = Clamp(o.Age / .25);
            if (!(h > 0) || k >= 1) return;
            double edge = x + h * .42, y = yFoot - h * .57, fade = 1 - k;
            double e = o.Reduce ? .52 : EaseOut(k);
            ctx.Save();
            ctx.Set("globalCompositeOperation", "lighter");
            Light(ctx, edge + h * .06, y, h * (.17 + e * .15), th, fade * (o.Reduce ? .16 : .55));
            Arc(ctx, edge + h * .09, y, h * (.12 + e * .19), h * (.19 + e * .26), 1.81, 2.88, h * .034, th, fade * .88);
            if (!o.Reduce) Spark(ctx, edge, y, h * .095, -.43, th, fade);
            ctx.Restore();
        }

        /// <summary>HTML <c>FxStatus.shieldBreak</c>: 보호막이 다 닳은 순간부터 0.45초 (양쪽으로 갈라지는 막과 조각 열).</summary>
        public static void ShieldBreak(CanvasRec ctx, double x, double yFoot, double h, FxStatusOpt o)
        {
            o = o ?? new FxStatusOpt();
            FxTheme th = o.Th ?? Steel;
            double k = Clamp(o.Age / .45);
            if (!(h > 0) || k >= 1) return;
            double e = o.Reduce ? .22 : EaseOut(k), fade = JsMath.Pow(1 - k, 1.25);
            double y = yFoot - h * .56;
            ctx.Save();
            ctx.Set("globalCompositeOperation", "lighter");
            foreach (int side in new[] { -1, 1 })
            {
                double px = x + h * side * (.22 + e * .11);
                Light(ctx, px + h * side * .24, y, h * .35, th, fade * .23);
                Arc(ctx, px, y + e * h * .12, h * (.35 + e * .12), h * .51, side == 1 ? -.94 : 2.11, 1.88, h * .034, th, fade * .84);
            }
            if (!o.Reduce)
                for (int i = 0; i < 10; i++)
                {
                    double side = i % 2 != 0 ? 1 : -1, ang = -.93 + (i % 5) * .46;
                    double px = x + JsMath.Cos(ang) * side * h * (.41 + .39 * e);
                    double py = y + JsMath.Sin(ang) * h * (.38 + .28 * e) + h * .31 * k * k;
                    double r = h * (.045 + (i % 3) * .015) * (1 - k * .49);
                    ctx.Save();
                    ctx.Translate(px, py);
                    ctx.Rotate(ang * side + k * (side * 2.5));
                    ctx.BeginPath();
                    ctx.MoveTo(-r * .81, r * .91);
                    ctx.LineTo(-r * .38, -r * .77);
                    ctx.LineTo(r * .95, -r * .50);
                    ctx.LineTo(r * 1.17, r * .24);
                    ctx.ClosePath();
                    ctx.FillStyle = Rgba(th.Deep, fade * .77);
                    ctx.Fill();
                    ctx.BeginPath();
                    ctx.MoveTo(-r * .81, r * .91);
                    ctx.LineTo(-r * .38, -r * .77);
                    ctx.LineTo(r * .10, r * .05);
                    ctx.ClosePath();
                    ctx.FillStyle = Rgba(th.Mid, fade * .97);
                    ctx.Fill();
                    ctx.BeginPath();
                    ctx.MoveTo(-r * .38, -r * .77);
                    ctx.LineTo(r * .95, -r * .50);
                    ctx.LineTo(r * .10, r * .05);
                    ctx.ClosePath();
                    ctx.FillStyle = Rgba(th.Hot, fade * .90);
                    ctx.Fill();
                    ctx.StrokeStyle = Rgba(th.Core, fade * .75);
                    ctx.LineWidth = r * .13;
                    ctx.Stroke();
                    ctx.Restore();
                }
            ctx.Restore();
        }

        /// <summary>HTML <c>FxStatus.heal</c>: 회복을 받은 순간부터 0.6초 (발밑의 빛과 고리, 올라가는 잎).</summary>
        public static void HealFx(CanvasRec ctx, double x, double yFoot, double h, FxStatusOpt o)
        {
            o = o ?? new FxStatusOpt();
            FxTheme th = o.Th ?? Heal;
            double k = Clamp(o.Age / .6);
            if (!(h > 0) || k >= 1) return;
            double e = o.Reduce ? .72 : EaseOut(JsMath.Min(1, k * 1.6)), fade = JsMath.Min(1, (1 - k) / .40);
            double w = h * .37;
            ctx.Save();
            ctx.Set("globalCompositeOperation", "lighter");
            Light(ctx, x, yFoot + h * .018, w * 1.38, th, fade * .44, .23);
            Arc(ctx, x, yFoot, w + h * .08 * e, h * .11, .10, 2.94, h * .022, th, fade * .8);
            foreach (int side in new[] { -1, 1 })
            {
                double px = x + side * h * .12, py = yFoot - h * .32 * e;
                Arc(ctx, px, py, w * .84, h * .43 * e, side > 0 ? -.57 : 2.52, side > 0 ? .93 : 1.02, h * .022, th, fade * .58);
            }
            int n = o.Reduce ? 3 : 7;
            for (int i = 0; i < n; i++)
            {
                double side = i % 2 != 0 ? 1 : -1, drift = o.Reduce ? 0 : JsMath.Sin(i * 2.1 + k * 8) * h * .068;
                double px = x + side * (w * .96 + h * .025 * (i % 3)) + drift;
                double py = yFoot - h * (.12 + .74 * Clamp(k * 1.45 - i * .073));
                double r = h * (.034 + (i % 3) * .012);
                ctx.Save();
                ctx.Translate(px, py);
                ctx.Rotate(side * (.64 + i * .22));
                ctx.BeginPath();
                ctx.MoveTo(-r, r * .28);
                ctx.QuadraticCurveTo(-r * .22, -r, r, -r * .36);
                ctx.QuadraticCurveTo(r * .38, r * .61, -r, r * .28);
                ctx.FillStyle = Rgba(th.Mid, fade * .76);
                ctx.Fill();
                ctx.BeginPath();
                ctx.MoveTo(-r * .70, r * .16);
                ctx.QuadraticCurveTo(0, -r * .44, r * .69, -r * .31);
                ctx.StrokeStyle = Rgba(th.Core, fade * .90);
                ctx.LineWidth = JsMath.Max(.7, h * .01);
                ctx.Stroke();
                ctx.Restore();
            }
            ctx.Restore();
        }
    }
}
