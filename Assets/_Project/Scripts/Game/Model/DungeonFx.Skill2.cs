using System;
using System.Collections.Generic;
using PD.Core;

namespace PD.Game
{
    /// <summary>
    /// U4-d3b2b: 고유 큰 스킬 18 (HTML fx.js의 FX.rain, sigil, chain, quake, reap, sanctum, bladestorm, anthem, heavenlight, starfall, icewall, eclipse, fireflies, timberfall, anvil,
    /// volley, stormlance, petalbell)과 그 그리는 조각 (lanceInk, vialInk, vaporInk, rockFlank, alchBoom, 아군 방패 막 guardShell, crossInk, staffInk, crystalInk, starInk, logInk, boltInk).
    /// 글 그대로 옮겼다 (셈의 차례까지).
    /// </summary>
    public sealed partial class DungeonFx
    {
        readonly Dictionary<FxTheme, FxTheme> _alchemyRamps = new Dictionary<FxTheme, FxTheme>();

        FxEnemy Nearest(double x)
        {
            FxEnemy b = null;
            double d = 1e9;
            foreach (FxEnemy m in _enemies)
                if (m.Alive && Math.Abs(m.X - x) < d)
                {
                    d = Math.Abs(m.X - x);
                    b = m;
                }
            return b;
        }

        static string Cols4(FxTheme th)
        {
            return string.Join(",", th.Deep) + ";" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Core);
        }

        /// <summary>창 줄기 그림의 이름 (HTML lanceInk의 lanceSprites: 192 × 64, 붓 셋).</summary>
        public static string LanceName(FxTheme th) { return "lance:" + Cols4(th); }

        /// <summary>별 그림의 이름 (HTML starInk의 celestialStars: 96 × 96, 네 갈래).</summary>
        public static string StarName(FxTheme th) { return "star:" + Cols4(th); }

        /// <summary>방패 막 그림의 이름 (HTML guardLens(th): 448 × 256, 위의 곡면과 양쪽 유리 단면).</summary>
        public static string LensName(FxTheme th) { return "lens:" + Cols4(th); }

        /// <summary>HTML <c>alchemyRamp(th)</c>: hot과 mid를 바꾼 색 단 (같은 색 단에는 같은 것).</summary>
        FxTheme AlchemyRamp(FxTheme th)
        {
            FxTheme a;
            if (!_alchemyRamps.TryGetValue(th, out a)) _alchemyRamps[th] = a = new FxTheme(th.Core, th.Mid, th.Hot, th.Deep, th.Dark, th.Motif, th.Pg);
            return a;
        }

        void AlchBoom(SkillO o, double x, double y, double size, double pk, FxTheme pal)
        {
            double sc = o.Sc * size, n = o.N * pk;
            CloudFx(x, y - 8, 68 * sc, pal);
            Flash(x, y, 44 * sc, pal);
            DomeFx(x, Floor, 66 * sc, pal);
            RingFx(x, Floor, 14, 92 * sc, pal);
            Pool(x, 80 * sc, pal);
            Emit(JsMath.Round(n * 0.3), new EmitOpt { X = x, Y = y, Jx = 22, Jy = 14, Th = pal, Kind = "smoke", V = 70, G = -40, Life = 0.95, Size = 9 * sc, Drag = 1.6 });
            Emit(JsMath.Round(n * 0.3), new EmitOpt { X = x, Y = y, Th = pal, Kind = "bubble", A0 = -Math.PI / 2, Spread = 2.4, V = 130, G = -60, Life = 1.0, Size = 3.4, Drag = 1.4 });
            Emit(JsMath.Round(n * 0.25), new EmitOpt { X = x, Y = y, Th = pal, Kind = "spark", V = 300 * sc, Life = 0.3, Size = 2.6, Drag = 3 });
            Emit(JsMath.Round(n * 0.2), new EmitOpt { X = x, Y = y, Th = pal, Kind = "ember", V = 140, G = -60, Life = 0.75, Size = 3 });
            Shake(o.P.ShakePx * JsMath.Min(1, size), o.P.ShakeSec);
        }

        void LanceInk(double x, double y, double angle, double length, double width, FxTheme th, double a)
        {
            if (a <= .01 || length < 2) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(angle);
            c.GlobalAlpha = a;
            c.DrawImage(LanceName(th), -length, -width * 2.2, length, width * 4.4);
            c.Restore();
            Glow(x - JsMath.Cos(angle) * length * .18, y - JsMath.Sin(angle) * length * .18, width * 3, th.Mid, a * .35);
        }

        void VialInk(double x, double y, double rot, FxTheme th, double scale)
        {
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(rot);
            c.Scale(scale, scale);
            int glass = c.CreateLinearGradient(-8, -6, 8, 8);
            c.AddColorStop(glass, 0, Rgba(th.Core, .96));
            c.AddColorStop(glass, .27, Rgba(th.Hot, .96));
            c.AddColorStop(glass, .60, Rgba(th.Mid, .96));
            c.AddColorStop(glass, 1, Rgba(th.Deep, .96));
            c.BeginPath();
            c.MoveTo(-3, -11);
            c.LineTo(3, -11);
            c.LineTo(3, -5);
            c.BezierCurveTo(12, -1, 9, 10, 0, 10);
            c.BezierCurveTo(-9, 10, -12, -1, -3, -5);
            c.ClosePath();
            c.FillGradient(glass);
            c.Fill();
            c.StrokeStyle = Rgba(th.Deep, .96);
            c.LineWidth = 1.2;
            c.Stroke();
            Brush(-6, 2, -4, -4, -1, -6, .85, th, .96);
            c.Restore();
        }

        void VaporInk(double x, double y, double r, double phase, double count, FxTheme th, double a)
        {
            if (a <= .01 || r < 1) return;
            CanvasRec c = _ctx;
            for (int j = 0; j < count; j++)
            {
                double angle = j * TAU / count + phase, cx = x + JsMath.Cos(angle) * r * .66, cy = y + JsMath.Sin(angle) * r * .39;
                Glow(cx, cy, r * (.40 + j % 3 * .096), j % 2 != 0 ? th.Mid : th.Deep, a * .56, .67);
                c.Save();
                c.Translate(cx, cy);
                c.Rotate(angle * .33);
                Brush(-r * .43, 3, -r * .03, -r * .44, r * .39, -6, r * .085, th, a * .75);
                c.Restore();
            }
        }

        void RockFlank(double x, double y, double w, double h, double lean, FxTheme th, double a)
        {
            if (h < 2 || a <= .01) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.GlobalAlpha = a;
            c.BeginPath();
            c.MoveTo(-w * .63, 0);
            c.LineTo(-w * .44, -h * .52);
            c.LineTo(lean, -h);
            c.LineTo(w * .32, -h * .59);
            c.LineTo(w * .59, -h * .18);
            c.LineTo(w * .51, 0);
            c.ClosePath();
            c.FillStyle = Rgba(th.Deep, .98);
            c.Fill();
            c.BeginPath();
            c.MoveTo(lean, -h);
            c.LineTo(w * .32, -h * .59);
            c.LineTo(w * .15, -h * .21);
            c.LineTo(-w * .11, 0);
            c.ClosePath();
            c.FillStyle = Rgba(th.Mid, .89);
            c.Fill();
            c.BeginPath();
            c.MoveTo(lean, -h);
            c.LineTo(-w * .44, -h * .52);
            c.LineTo(-w * .27, -h * .16);
            c.LineTo(w * .15, -h * .21);
            c.ClosePath();
            c.FillStyle = Rgba(th.Hot, .83);
            c.Fill();
            Brush(lean, -h, -w * .42, -h * .46, -w * .27, -h * .16, JsMath.Max(1, w * .08), th, .94);
            Brush(-w * .26, -h * .17, w * .04, -h * .35, w * .47, -h * .21, JsMath.Max(1, w * .045), th, .69);
            c.Restore();
        }

        // ───── 아군 방패 막 (HTML guardFx, partyGuard, guardShell) ─────

        void GuardFx(double x, FxTheme th, double delay, double w, double hgt)
        {
            Tr(new TrItem { Type = "guard", X = x, Th = th, W = OrD(w, 104), Hh = OrD(hgt, 104), Dur = 0.55, Delay = delay });
        }

        void PartyGuard(FxTheme th, double delay)
        {
            double left = double.PositiveInfinity, right = double.NegativeInfinity;
            foreach (FxHero h in _heroes)
            {
                left = JsMath.Min(left, h.X);
                right = JsMath.Max(right, h.X);
            }
            left -= 32;
            right += 32;
            GuardFx((left + right) / 2, th, delay, right - left, 128);
        }

        void GuardShell(double x, double yFoot, double hgt, FxTheme th, double a, double open, double w)
        {
            if (a <= .01 || open <= 0) return;
            CanvasRec c = _ctx;
            double width = OrD(w, hgt) * (.51 + .49 * open), height = hgt * (.42 + .65 * open);
            c.Save();
            c.Set("globalCompositeOperation", "source-over");
            c.GlobalAlpha = a * JsMath.Min(1, open * 2.6);
            c.DrawImage(LensName(th), x - width / 2, yFoot - height, width, height);
            c.Restore();
            double flank = width * .42;
            Glow(x - flank, yFoot, width * .19, th.Mid, .38 * a * open, .23);
            Glow(x + flank, yFoot, width * .19, th.Mid, .38 * a * open, .23);
            Brush(x - width * .48, yFoot, x - width * .35, yFoot + 14, x - width * .18, yFoot + 5, 2.5, th, .58 * a * open);
            Brush(x + width * .18, yFoot + 5, x + width * .35, yFoot + 14, x + width * .48, yFoot, 2.5, th, .58 * a * open);
        }

        void SupportPillar(double x, double w, double h, FxTheme th)
        {
            Tr(new TrItem { Type = "supportPillar", X = x, W = w, Hh = h, Th = th, Dur = .5 });
        }

        void CrossInk(double x, double y, double r, FxTheme th, double a)
        {
            if (a <= .01) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Scale(r, r);
            c.BeginPath();
            c.MoveTo(0, -1.21); c.LineTo(.15, -.91); c.LineTo(.14, -.47);
            c.LineTo(.57, -.48); c.LineTo(.81, -.31); c.LineTo(.58, -.14);
            c.LineTo(.15, -.16); c.LineTo(.10, .80); c.LineTo(0, 1.31);
            c.LineTo(-.14, .80); c.LineTo(-.17, -.16); c.LineTo(-.58, -.14);
            c.LineTo(-.81, -.31); c.LineTo(-.58, -.48); c.LineTo(-.16, -.47); c.LineTo(-.15, -.91);
            c.ClosePath();
            int g = c.CreateLinearGradient(-.66, -.87, .69, .77);
            c.AddColorStop(g, 0, Rgba(th.Deep, a * .87));
            c.AddColorStop(g, .32, Rgba(th.Mid, a * .79));
            c.AddColorStop(g, .49, Rgba(th.Hot, a * .91));
            c.AddColorStop(g, .53, Rgba(th.Core, a * .94));
            c.AddColorStop(g, .62, Rgba(th.Hot, a * .86));
            c.AddColorStop(g, 1, Rgba(th.Deep, a * .45));
            c.Set("globalCompositeOperation", "source-over");
            c.FillGradient(g);
            c.Fill();
            c.Restore();
            Brush(x, y - r * 1.14, x + r * .015, y - r * .30, x, y + r * 1.20, r * .068, th, a);
            Brush(x - r * .75, y - r * .30, x, y - r * .34, x + r * .75, y - r * .30, r * .046, th, a * .93);
            Glow(x, y - r * .30, r * .72, th.Hot, a * .39);
        }

        void StaffInk(double x0, double x1, double y, double amp, double ph, FxTheme th, double a, double w)
        {
            if (a <= .01 || x1 - x0 < 1) return;
            CanvasRec c = _ctx;
            var pts = new List<double[]>();
            for (int i = 0; i <= 23; i++)
            {
                double q = i / 23.0;
                pts.Add(new[] { x0 + (x1 - x0) * q, y + JsMath.Sin(q * 6.2 - ph) * amp, JsMath.Sin(Math.PI * q) * w });
            }
            foreach (var L in new[] { new { s = 1.6, c = th.Deep, o = .68 }, new { s = .83, c = th.Mid, o = .78 }, new { s = .24, c = th.Core, o = .84 } })
            {
                c.BeginPath();
                foreach (double[] p in pts) c.LineTo(p[0], p[1] - p[2] * L.s);
                for (int i = pts.Count - 1; i >= 0; i--) c.LineTo(pts[i][0], pts[i][1] + pts[i][2] * L.s);
                c.ClosePath();
                c.FillStyle = Rgba(L.c, a * L.o);
                c.Fill();
            }
        }

        const string CrystalCut = "M-12 0 L-10 -67 L-4 -90 L2 -100 L9 -83 L12 -56 L10 0 Z";
        const string CrystalShade = "M2 -100 L9 -83 L12 -56 L10 0 L2 0 L3 -61 Z";
        const string CrystalLight = "M-10 -67 L-4 -90 L2 -100 L3 -61 L-4 -38 Z";
        const string AnvilBody = "M-26 -31 L15 -32 L34 -26 Q22 -16 10 -15 L9 -7 L17 -4 L15 2 L-19 2 L-19 -5 L-11 -8 L-12 -17 L-20 -17 L-31 -24 Z";

        void CrystalInk(double x, double y, double w, double h, double lean, FxTheme th, double a)
        {
            if (h < 2 || a <= .01) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Transform(w / 24, 0, -lean / 100, h / 100, 0, 0);
            int g = c.CreateLinearGradient(-12, -99, 14, -7);
            c.AddColorStop(g, 0, Rgba(th.Hot, a * .85));
            c.AddColorStop(g, .39, Rgba(th.Mid, a * .64));
            c.AddColorStop(g, .67, Rgba(th.Deep, a * .61));
            c.AddColorStop(g, 1, Rgba(th.Mid, a * .50));
            c.FillGradient(g);
            c.FillPath2D(CrystalCut);
            c.FillStyle = Rgba(th.Deep, a * .52);
            c.FillPath2D(CrystalShade);
            c.FillStyle = Rgba(th.Hot, a * .54);
            c.FillPath2D(CrystalLight);
            Brush(-10, -65, -7, -79, 2, -100, 1.15, th, a * .92);
            Brush(2, -100, 3, -66, 3, -10, .86, th, a * .84);
            Brush(-7, -33, -3, -40, 6, -49, 1.04, th, a * .64);
            c.Restore();
        }

        void StarInk(double x, double y, double r, double rot, FxTheme th, double a)
        {
            if (a <= .01 || r < 1) return;
            CanvasRec c = _ctx;
            Glow(x, y, r * 2.1, th.Mid, a * .47);
            c.Save();
            c.Translate(x, y);
            c.Rotate(rot);
            c.GlobalAlpha = a;
            c.DrawImage(StarName(th), -r, -r, 2 * r, 2 * r);
            c.Restore();
        }

        void LogInk(double x, double y, double len, double w, double ang, FxTheme th, double a)
        {
            if (a <= .01) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(ang);
            c.GlobalAlpha = a;
            int bark = c.CreateLinearGradient(0, -w * .58, 0, w * .55);
            c.AddColorStop(bark, 0, Rgba(th.Hot, .97));
            c.AddColorStop(bark, .24, Rgba(th.Mid, 1));
            c.AddColorStop(bark, .48, Rgba(th.Deep, 1));
            c.AddColorStop(bark, 1, Rgba(th.Dark, 1));
            c.BeginPath();
            c.MoveTo(-len * .50, -w * .32); c.LineTo(-len * .42, -w * .57); c.LineTo(-len * .14, -w * .48);
            c.LineTo(-len * .012, -w * .63); c.LineTo(len * .11, -w * .48); c.LineTo(len * .45, -w * .47);
            c.QuadraticCurveTo(len * .55, 0, len * .45, w * .48); c.LineTo(len * .10, w * .52);
            c.LineTo(-len * .19, w * .39); c.LineTo(-len * .42, w * .53); c.LineTo(-len * .50, w * .32); c.ClosePath();
            c.FillGradient(bark);
            c.Fill();
            c.StrokeStyle = Rgba(th.Dark, .94);
            c.LineWidth = 2;
            c.Stroke();
            for (int k = 0; k < 4; k++)
            {
                double yy = w * (-.41 + k * .24), bend = JsMath.Sin(k * 2.3) * w * .30;
                Brush(-len * .46, yy, -len * .04, yy + bend, len * .43, yy + w * .045, k % 2 != 0 ? 1.5 : 2.45, th, .44);
            }
            c.Save();
            c.Translate(len * .44, 0);
            c.Transform(1, .16, 0, 1, 0, 0);
            int cap = c.CreateLinearGradient(-w * .20, -w * .42, w * .24, w * .47);
            c.AddColorStop(cap, 0, Rgba(th.Core, 1));
            c.AddColorStop(cap, .44, Rgba(th.Hot, 1));
            c.AddColorStop(cap, 1, Rgba(th.Mid, 1));
            c.BeginPath();
            c.Ellipse(0, 0, w * .22, w * .46, 0, 0, TAU);
            c.FillGradient(cap);
            c.Fill();
            foreach (double r in new[] { .31, .19, .078 })
            {
                c.BeginPath();
                c.Ellipse(-w * .021, w * .036, w * r * .51, w * r, .16, .17, TAU - .16);
                c.StrokeStyle = Rgba(th.Deep, .68);
                c.LineWidth = JsMath.Max(.72, w * .048);
                c.Stroke();
            }
            c.Restore();
            Brush(-len * .37, -w * .49, -len * .12, -w * .43, len * .34, -w * .48, 1.6, th, .80);
            c.Restore();
        }

        void BoltInk(double x0, double y0, double x1, double y1, FxTheme th, double a, double seed)
        {
            if (a <= .01) return;
            CanvasRec c = _ctx;
            var pts = new List<double[]> { new[] { x0, y0 } };
            for (int k = 1; k < 8; k++)
            {
                double q = k / 8.0;
                pts.Add(new[] { x0 + (x1 - x0) * q + JsMath.Sin(seed * 7 + k * 3.1) * 16, y0 + (y1 - y0) * q + JsMath.Sin(k * 4.1 + seed) * 5 });
            }
            pts.Add(new[] { x1, y1 });
            foreach (var L in new[] { new { w = 9.0, c = th.Deep, o = .61 }, new { w = 4.3, c = th.Mid, o = .76 }, new { w = 1.45, c = th.Core, o = .91 } })
            {
                c.BeginPath();
                foreach (double[] p in pts) c.LineTo(p[0], p[1]);
                c.LineWidth = L.w;
                c.Set("lineJoin", "round");
                c.StrokeStyle = Rgba(L.c, a * L.o);
                c.Stroke();
            }
            foreach (int k in new[] { 2, 5 })
            {
                double x = pts[k][0], y = pts[k][1], dir = k == 2 ? -1 : 1;
                Brush(x, y, x + dir * 12, y + 14, x + dir * 27, y + 29, 2.2, th, a * .77);
            }
            Glow(x1, y1, 24, th.Hot, a * .54);
        }

        double HeroFloor(FxHero h)
        {
            return Floor + Z(OrD(h.Fy, 0));
        }

        FxHero SrcHero(SkillO o)
        {
            return o.I >= 0 && o.I < _heroes.Count && _heroes[o.I] != null ? _heroes[o.I] : _heroes[0];
        }

        // ───── 고유 큰 스킬 ─────

        /// <summary>HTML <c>FX.rain</c> (fin): 화살비와 돌풍.</summary>
        SkillParts Rain(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, N = JsMath.Round(12 + o.L * 5), seed = Rand.Next() * 9;
            var arr = new List<double[]>();
            for (int k = 0; k < N; k++)
            {
                double x = 212 + Rand.Next() * 212, t0 = 0.04 + Rand.Next() * 0.48, y = Floor - 2 - Rand.Next() * 6;
                arr.Add(new[] { x, t0, y });
            }
            var f = new SkillParts();
            foreach (double[] a0 in arr)
            {
                double[] a = a0;
                f.At(a[1] + 0.09, () =>
                {
                    RingFx(a[0], a[2], 4, 28 * sc, th, 0, 0.25);
                    Emit(4, new EmitOpt { X = a[0], Y = a[2], Th = th, Kind = "spark", A0 = -Math.PI / 2, Spread = 2.2, V = 240, Life = 0.3, Size = 2.4 });
                    Emit(2, new EmitOpt { X = a[0], Y = a[2], Th = th, Kind = "leaf", A0 = -Math.PI / 2, Spread = 2.6, V = 120, G = -40, Life = 0.7, Size = 3 });
                    FxEnemy m = Nearest(a[0]);
                    if (m != null && Math.Abs(m.X - a[0]) < m.W / 2 + 14) Tr(new TrItem { Type = "flash", X = a[0], Y = Floor - m.Lift - m.H * 0.5, R = 16 * sc, Th = th, Dur = 0.16, Seed = seed });
                });
            }
            f.At(0.62, () =>
            {
                Flash(RX, Floor - 50, 64 * sc, th);
                RingFx(RX, Floor, 30, 205, th);
                DomeFx(RX, Floor, 150 * JsMath.Min(1.2, sc), th);
                Pool(RX, 190, th);
                Impact(RX, Floor - 50, o, 0.6);
                Emit(JsMath.Round(o.N * 0.2), new EmitOpt { X = RX, Y = Floor - 60, Jx = 200, Jy = 80, Th = th, Kind = "streak", A0 = 0, Spread = 0.3, V = 380, Life = 0.4, Size = 3, Drag = 0.5 });
                ZoomPunch();
            });
            f.Draw = t => Add(() =>
            {
                CanvasRec c = _ctx;
                foreach (double[] a in arr)
                {
                    double tt = t - a[1];
                    if (tt < 0 || tt > 0.2) continue;
                    double p = JsMath.Min(1, tt / 0.09), hx = a[0] - 150 * (1 - p), hy = a[2] - 300 * (1 - p), al = tt < 0.09 ? 1 : 1 - (tt - 0.09) / 0.11;
                    LanceInk(hx, hy, JsMath.Atan2(2, 1), (72 + o.Grade * 7) * sc, (3.2 + o.Grade * .37) * sc, th, al);
                    Glow(hx, hy, 12 * sc, th.Core, al);
                }
                double sweep = SkillFade(t, .43, .83);
                for (int j = 0; j < o.Grade + 1; j++) Brush(118, Floor - 6 - j * 13, 227, Floor - 78 - j * 23, 432, Floor - 41 - j * 17, 5 * sc, th, sweep * .82);
                for (int k = 0; k < 7; k++)
                {
                    double yy = Floor - 16 - k * 26, ph = (t * 2.4 + k * 0.37 + seed) % 1, al = 0.4 * JsMath.Sin(Math.PI * ph) * JsMath.Min(1, t * 6) * JsMath.Max(0, 1 - (t - 0.55) / 0.2);
                    if (al <= 0) continue;
                    c.StrokeStyle = Rgba(th.Hot, al);
                    c.LineWidth = 2;
                    c.Set("lineCap", "round");
                    c.BeginPath();
                    c.MoveTo(190 + ph * 240, yy);
                    c.QuadraticCurveTo(230 + ph * 240, yy - 9, 280 + ph * 240, yy);
                    c.Stroke();
                }
            });
            return f;
        }

        /// <summary>HTML <c>FX.sigil</c> (orvin): 바닥의 마법진과 내리꽂는 빛기둥.</summary>
        SkillParts Sigil(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, R = 128 * JsMath.Min(1.2, sc);
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(0.3, () =>
            {
                PillarFx(RX, 60 * JsMath.Min(1.3, sc), 300, th);
                for (int k = 0; k < es.Count; k++)
                {
                    FxEnemy m = es[k];
                    PillarFx(m.X, 28 * sc, 240, th, 0.03 * k);
                    Flash(m.X, Floor - m.Lift - m.H / 2, 34 * sc, th, 0.03 * k);
                }
                Flash(RX, Floor - 70, 70 * sc, th);
                RingFx(RX, Floor, 40, 220, th);
                Impact(RX, Floor - 60, o, 0.7);
                Emit(JsMath.Round(o.N * 0.35), new EmitOpt { X = RX, Y = Floor - 10, Jx = 220, Th = th, Kind = "rune", A0 = -Math.PI / 2, Spread = 0.8, V = 170, G = -60, Life = 1.0, Size = 3.6, Drag = 1 });
                ZoomPunch();
            });
            if (o.L >= 2)
                f.At(0.52, () =>
                {
                    foreach (FxEnemy m in es) Flash(m.X, Floor - m.Lift - m.H / 2, 28 * sc, th);
                    DomeFx(RX, Floor, 150 * JsMath.Min(1.2, sc), th);
                    Impact(RX, Floor - 40, o, 0.3);
                });
            f.Under = t => Add(() =>
            {
                double a = t < 0.15 ? t / 0.15 : JsMath.Max(0, 1 - (t - 0.6) / 0.3), k = EaseOut(JsMath.Min(1, t / 0.2));
                SealInk(RX, Floor + 6, R * k * 1.12, .29, 6 + o.Grade * 2, seed - t * 1.1, th, a * .91);
                RuneRing(RX, Floor + 6, R * k, th.Hot, th.Mid, th.Core, a, t * 2 + seed, 0.3);
                RuneRing(RX, Floor + 6, R * 0.62 * k, th.Hot, th.Mid, th.Core, a * 0.8, -t * 3 + seed, 0.3);
                Glow(RX, Floor + 6, R * 1.1, th.Mid, 0.4 * a, 0.3);
            });
            f.Draw = t => Add(() =>
            {
                double gate = SkillFade(t, .27, .77);
                for (int j = 0; j < o.Grade + 2; j++)
                {
                    double offset = (j - (o.Grade + 1) / 2) * 25;
                    Brush(RX + offset * 1.65, Floor - 3, RX + offset * .56, Floor - 120, RX + offset * .85, Floor - 232, 6 * sc, th, gate * .88);
                }
                if (t < 0.3)
                {
                    double p = t / 0.3;
                    for (int k = 0; k < 10; k++)
                    {
                        double a = seed + k * TAU / 10, r = (1 - p) * 150 + 10;
                        Glow(RX + JsMath.Cos(a) * r * 1.2, Floor - 150 + JsMath.Sin(a) * r * 0.5 - 60 * p, 7, th.Hot, p);
                    }
                    Glow(RX, Floor - 230, (10 + 30 * p) * sc, th.Core, p);
                }
            });
            return f;
        }

        /// <summary>HTML <c>FX.chain</c> (rumi): 병 세 개가 차례로 터지고 한데 합쳐 폭발.</summary>
        SkillParts Chain(SkillO o)
        {
            FxTheme th = o.Th, alt = AlchemyRamp(th);
            double sc = o.Sc, ccx = o.Cx, ccy = o.Cy, T = 0.16;
            double[][] pts = { new double[] { 238, Floor - 24 }, new double[] { 304, Floor - 56 }, new double[] { 370, Floor - 40 } };
            var f = new SkillParts();
            for (int k0 = 0; k0 < pts.Length; k0++)
            {
                int k = k0;
                f.At(k * 0.11 + T, () => AlchBoom(o, pts[k][0], pts[k][1], 0.75, 0.3, k % 2 != 0 ? alt : th));
            }
            f.At(0.6, () =>
            {
                AlchBoom(o, RX - 6, Floor - 50, 1.35, 0.6, th);
                AlchBoom(o, RX + 30, Floor - 74, 0.95, 0.35, alt);
                ZoomPunch();
            });
            f.Draw = t =>
            {
                Add(() =>
                {
                    for (int j = 0; j < pts.Length; j++)
                    {
                        double x = pts[j][0], y = pts[j][1], start = T + j * .11, a = SkillFade(t, start, start + .44);
                        VaporInk(x, y - 14, 52 * sc, t * 2 + j, 4 + o.Grade, j % 2 != 0 ? alt : th, a);
                    }
                    double a2 = SkillFade(t, .6, .90);
                    if (a2 > 0)
                    {
                        VaporInk(RX - 34, Floor - 65, 89 * sc, t * 2, 4 + o.Grade, th, a2);
                        VaporInk(RX + 37, Floor - 82, 76 * sc, -t * 2, 4 + o.Grade, alt, a2 * .8);
                    }
                });
                for (int k = 0; k < pts.Length; k++)
                {
                    double tt = t - k * 0.11;
                    if (tt < 0 || tt >= T) continue;
                    double q = tt / T;
                    FxTheme pal = k % 2 != 0 ? alt : th;
                    double x = ccx + 20 + (pts[k][0] - ccx - 20) * q, y = ccy - 10 + (pts[k][1] - ccy + 10) * q - JsMath.Sin(q * Math.PI) * (80 + k * 14);
                    Add(() =>
                    {
                        Brush(x - 53 * sc, y + 20, x - 21, y - 14, x, y, (4 + o.Grade * .64) * sc, pal, .84);
                        Glow(x, y, 15, pal.Hot, 0.9);
                        Glow(x - 10, y + 5, 9, pal.Mid, 0.5);
                    });
                    VialInk(x, y, q * 9 + k, pal, 1.3 * sc);
                }
            };
            return f;
        }

        sealed class Spike
        {
            public double X, T, H, W, Lean;
        }

        void DrawSpikes(List<Spike> sp, SkillO o, FxTheme th, double t, double upSec, double downAt, double downSec)
        {
            foreach (Spike s in sp)
            {
                double tt = t - s.T;
                if (tt < 0) continue;
                double up = EaseOut(JsMath.Min(1, tt / upSec)), down = JsMath.Max(0, (tt - downAt) / downSec);
                if (down >= 1) continue;
                RockFlank(s.X, Floor + 2, s.W * (1 + o.Grade * .045), s.H * up * (1 - down), s.Lean, th, 1 - down);
                if (o.Grade >= 4) RockFlank(s.X + s.W * .60, Floor + 5, s.W * .53, s.H * up * (1 - down) * .65, -s.Lean, th, (1 - down) * .78);
            }
        }

        /// <summary>HTML <c>FX.quake</c> (dor): 땅을 가르는 지진과 치솟는 바위.</summary>
        SkillParts Quake(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, ccx = o.Cx, seed = Rand.Next() * 9;
            List<FxEnemy> es = RowEnemies();
            var sp = new List<Spike>();
            double[] xs = { 226, 250, 292, 318, 352, 380, 404 };
            for (int k = 0; k < xs.Length; k++) sp.Add(new Spike { X = xs[k], T = 0.16 + k * 0.03, H = (60 + (k % 3) * 28) * sc, W = (22 + (k % 2) * 8) * sc, Lean = JsMath.Sin(seed + k * 1.9) * 8 });
            var f = new SkillParts();
            f.At(0.08, () => { Flash(ccx + 30, Floor - 6, 44 * sc, th); RingFx(ccx + 30, Floor, 20, 260, th, 0, 0.5); Shake(o.P.ShakePx, o.P.ShakeSec + 0.1); });
            f.At(0.2, () =>
            {
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = RX, Y = Floor - 8, Jx = 210, Th = th, Kind = "rock", A0 = -Math.PI / 2, Spread = 1.2, V = 430, G = th.Pg, Life = 1.0, Size = 5, Drag = 0.5 });
                Emit(JsMath.Round(o.N * 0.25), new EmitOpt { X = RX, Y = Floor - 6, Jx = 220, Th = th, Kind = "smoke", Col = th.Deep, V = 60, G = -36, Life = 0.9, Size = 12 * sc });
                Emit(JsMath.Round(o.N * 0.25), new EmitOpt { X = RX, Y = Floor - 30, Jx = 200, Th = th, Kind = "spark", A0 = -Math.PI / 2, Spread = 2, V = 300, Life = 0.35, Size = 2.6 });
                Emit(JsMath.Round(o.N * 0.2), new EmitOpt { X = RX, Y = Floor - 20, Jx = 200, Th = th, Kind = "ember", A0 = -Math.PI / 2, Spread = 1.4, V = 160, G = -40, Life = 0.8, Size = 3 });
                foreach (FxEnemy m in es) Flash(m.X, Floor - m.Lift - m.H / 2, 36 * sc, th);
                Pool(RX, 210, th);
                ZoomPunch();
            });
            if (o.L >= 2)
                f.At(0.48, () =>
                {
                    DomeFx(RX, Floor, 150 * JsMath.Min(1.2, sc), th);
                    RingFx(RX, Floor, 40, 230, th);
                    Shake(o.P.ShakePx, 0.2);
                    Emit(JsMath.Round(o.N * 0.2), new EmitOpt { X = RX, Y = Floor - 8, Jx = 200, Th = th, Kind = "rock", A0 = -Math.PI / 2, Spread = 1.6, V = 300, G = th.Pg, Life = 0.9, Size = 4 });
                });
            f.Under = t => Add(() =>
            {
                Fissure(ccx + 30, 432, Floor + 3, th, JsMath.Min(1, t / 0.18), JsMath.Max(0, 1 - (t - 0.55) / 0.4), seed);
                for (int j = 0; j < o.Grade + 1; j++)
                {
                    double a = SkillFade(t, .14, .76), x = 204 + j * 34;
                    Brush(x, Floor - 8, x + 10, Floor + 33, x + 54, Floor + 16 + j % 2 * 14, 4 * sc, th, a * .83);
                }
                if (o.L >= 3) Fissure(200, 432, Floor + 12, th, JsMath.Min(1, (t - 0.1) / 0.18), JsMath.Max(0, 1 - (t - 0.55) / 0.4), seed + 4);
            });
            f.Draw = t =>
            {
                Add(() =>
                {
                    if (t < 0.16)
                    {
                        double q = JsMath.Min(1, t / 0.07);
                        Streak(ccx + 30, Floor - 96, ccx + 30, Floor - 96 + 94 * q, 16 * sc, th, 1 - JsMath.Max(0, (t - 0.08) / 0.08));
                    }
                });
                DrawSpikes(sp, o, th, t, 0.08, 0.4, 0.22);
            };
            return f;
        }

        /// <summary>HTML <c>FX.reap</c> (teo): 적의 줄을 한 바퀴 휩쓰는 금빛 낫질.</summary>
        SkillParts Reap(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, R = 118 * JsMath.Min(1.25, sc), cy = Floor - 34;
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(0.1, () =>
            {
                for (int k = 0; k < es.Count; k++) Flash(es[k].X, Floor - es[k].Lift - es[k].H / 2, 34 * sc, th, k * 0.03);
                Impact(RX, cy, o, 0.4);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = RX, Y = cy, Jx = 200, Jy = 30, Th = th, Kind = "straw", V = 220, G = -30, Life = 0.9, Size = 3.6, Drag = 1 });
            });
            f.At(0.34, () =>
            {
                foreach (FxEnemy m in es) Flash(m.X, Floor - m.Lift - m.H / 2, 30 * sc, th);
                Impact(RX, cy, o, 0.3);
            });
            f.At(0.52, () =>
            {
                DomeFx(RX, Floor, 150 * JsMath.Min(1.2, sc), th);
                RingFx(RX, Floor, 40, 220, th);
                Pool(RX, 200, th);
                for (int k = 0; k < es.Count; k++) PillarFx(es[k].X, 24 * sc, 170 * sc, th, k * 0.03);
                Impact(RX, Floor - 40, o, 0.5);
                ZoomPunch();
            });
            f.Under = t => Add(() =>
            {
                CanvasRec c = _ctx;
                c.Save();
                c.Translate(RX, cy);
                c.Scale(1, 0.36);
                ArcFx(0, 0, R, -0.2, -3.3, 60 * sc, th, t - 0.22, 0.18, seed + 2);
                c.Restore();
            });
            f.Draw = t => Add(() =>
            {
                CanvasRec c = _ctx;
                c.Save();
                c.Translate(RX, cy);
                c.Scale(1, 0.36);
                double a = SkillFade(t, .05, .55);
                for (int j = 0; j < 2 + o.Grade; j++)
                {
                    double r = R * (.74 + j * .095);
                    Brush(-r, 17, -r * .15, -r * 2.2, r * .91, -r * .16, 12 * sc, th, a * (.90 - j * .075));
                }
                ArcFx(0, 0, R, 3.35, -3.5, 64 * sc, th, t, 0.18, seed);
                if (o.L >= 3) ArcFx(0, 0, R * 1.3, 3.3, -3.4, 40 * sc, th, t - 0.05, 0.18, seed + 5, 0.5);
                c.Restore();
            });
            return f;
        }

        /// <summary>HTML <c>FX.sanctum</c> (taon): 하늘에서 빛의 십자가가 내리꽂혀 맨 앞의 적을 치고 아군을 금빛 막으로 감싼다.</summary>
        SkillParts Sanctum(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9;
            List<FxEnemy> es = RowEnemies();
            FxEnemy e0 = es.Count > 0 ? es[0] : null;
            double tx = e0 != null ? e0.X : RX;
            var f = new SkillParts();
            f.At(0.30, () =>
            {
                Flash(tx, Floor - 50, 70 * sc, th);
                PillarFx(tx, 46 * JsMath.Min(1.3, sc), 300, th);
                RingFx(tx, Floor, 30, 190 * JsMath.Min(1.2, sc), th);
                DomeFx(tx, Floor, 120 * JsMath.Min(1.2, sc), th);
                Impact(tx, Floor - 40, o, 0.9);
                ZoomPunch();
                Shake(o.P.ShakePx, o.P.ShakeSec);
            });
            f.At(0.46, () =>
            {
                PartyGuard(th, 0);
                for (int k = 0; k < _heroes.Count; k++) Pool(_heroes[k].X, 50 * sc, th, k * 0.04);
                Emit(JsMath.Round(o.N * 0.15), new EmitOpt { X = PartyX, Y = Floor - 60, Jx = 150, Jy = 80, Th = th, Kind = "shard", A0 = -Math.PI / 2, Spread = 1.6, V = 90, G = -40, Life = 0.9, Size = 3.6 });
            });
            f.Under = t => Add(() =>
            {
                double a = t < 0.12 ? t / 0.12 : JsMath.Max(0, 1 - (t - 0.6) / 0.25), k = EaseOut(JsMath.Min(1, t / 0.2));
                SealInk(PartyX, (Floor + PartyFy()) + 5, 120 * k, 0.3, 4 + o.Grade, seed + t * 0.6, th, a * 0.8);
                RuneRing(PartyX, (Floor + PartyFy()) + 5, 92 * k, th.Hot, th.Mid, th.Core, a * 0.8, -t * 1.6, 0.3);
            });
            f.Draw = t => Add(() =>
            {
                double drop = EaseOut(JsMath.Min(1, t / 0.3)), cy = Floor - 340 + drop * 270, a = t < 0.3 ? 1 : JsMath.Max(0, 1 - (t - 0.3) / 0.35);
                double scale = JsMath.Min(1.26, sc);
                double spread = 54 * scale, haloY = cy - 20;
                SealInk(tx, haloY, spread * 1.45, .36, 4 + o.Grade, seed + t * .9, th, a * .68);
                for (int j = 0; j < 1 + JsMath.Min(3, o.Grade); j++)
                {
                    double dx = (j - 1.5) * 14 * scale;
                    Brush(tx + dx, cy - 115, tx + dx * .62, cy - 36, tx + dx * .36, cy + 24, 4.2 * scale, th, a * .40);
                }
                CrossInk(tx, cy, 54 * scale, th, a);
                if (t < 0.3) Brush(tx, cy - 200, tx + 2, cy - 100, tx, cy - 30, 10 * sc * drop, th, 0.6 * drop);
            });
            return f;
        }

        sealed class Cut2
        {
            public double T, X, Y, Ang, Len;
        }

        /// <summary>HTML <c>FX.bladestorm</c> (kiki): 적 사이를 가르는 핏빛 칼바람. 마지막에 X자로 벤다.</summary>
        SkillParts Bladestorm(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, N = 4 + JsMath.Min(4, o.Grade);
            var cuts = new List<Cut2>();
            for (int k = 0; k < N; k++)
            {
                double ang = (k % 2 != 0 ? -1 : 1) * (0.35 + ((k * 0.37 + seed) % 0.5)), cx = RX - 70 + ((k * 53 + seed * 30) % 150), cy = Floor - 40 - ((k * 31) % 60);
                cuts.Add(new Cut2 { T = 0.04 + k * 0.055, X = cx, Y = cy, Ang = ang, Len = (110 + (k % 3) * 30) * JsMath.Min(1.25, sc) });
            }
            var f = new SkillParts();
            foreach (Cut2 c0 in cuts)
            {
                Cut2 c = c0;
                f.At(c.T + 0.03, () =>
                {
                    Flash(c.X, c.Y, 26 * sc, th);
                    Emit(JsMath.Round(o.N * 0.06), new EmitOpt { X = c.X, Y = c.Y, Th = th, Kind = "streak", A0 = c.Ang, Spread = 0.5, V = 380 * sc, Life = 0.25, Size = 3 });
                });
            }
            double tX = cuts[(int)N - 1].T + 0.1;
            f.At(tX, () =>
            {
                Flash(RX, Floor - 56, 80 * sc, th);
                Impact(RX, Floor - 56, o, 0.9);
                RingFx(RX, Floor - 56, 20, 170 * JsMath.Min(1.2, sc), th);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = RX, Y = Floor - 56, Jx = 60, Jy = 30, Th = th, Kind = "petal", V = 200 * sc, G = 60, Life = 0.9, Size = 4, Drag = 1.4 });
                ZoomPunch();
                Shake(o.P.ShakePx, o.P.ShakeSec);
            });
            f.Under = t =>
            {
                if (t > tX) Add(() => Fissure(RX - 130, RX + 120, Floor + 3, th, JsMath.Min(1, (t - tX) / 0.08), JsMath.Max(0, 1 - (t - tX - 0.15) / 0.3), seed));
            };
            f.Draw = t => Add(() =>
            {
                foreach (Cut2 c in cuts)
                {
                    double a = SkillFade(t, c.T, c.T + 0.2);
                    if (a <= 0) continue;
                    double dx = JsMath.Cos(c.Ang) * c.Len / 2, dy = JsMath.Sin(c.Ang) * c.Len / 2;
                    Brush(c.X - dx, c.Y - dy, c.X + dy * 0.18, c.Y - dx * 0.18, c.X + dx, c.Y + dy, 7 * sc, th, a * 0.95);
                    Brush(c.X - dx * .93, c.Y - dy * .93 + 13, c.X + dy * .24, c.Y - dx * .10 + 14, c.X + dx * .9, c.Y + dy * .9 + 6, 3.7 * sc, th, a * .69);
                    Glow(c.X, c.Y, 27 * sc, th.Deep, a * .54);
                }
                double x = SkillFade(t, tX - 0.05, tX + 0.3), L = 120 * JsMath.Min(1.3, sc), cx = RX, cy = Floor - 56;
                if (x > 0)
                {
                    for (int j = 0; j < o.Grade; j++)
                    {
                        double d = (j - (o.Grade - 1) / 2) * 8;
                        Brush(cx - L, cy - L * .72 + d, cx - 8, cy + d - 13, cx + L, cy + L * .72 + d, 5.5 * sc, th, x * .74);
                        Brush(cx - L, cy + L * .72 + d, cx + 8, cy + d + 8, cx + L, cy - L * .72 + d, 4.1 * sc, th, x * .66);
                    }
                    Brush(cx - L, cy - L * 0.8, cx - 8, cy - 4, cx + L, cy + L * 0.75, 15 * sc, th, x);
                    Brush(cx - L, cy + L * 0.75, cx + 8, cy - 4, cx + L, cy - L * 0.8, 15 * sc, th, x * 0.95);
                    Glow(cx, cy, 70 * sc, th.Hot, x * 0.7);
                    Glow(cx, cy, 26 * sc, th.Core, x);
                }
            });
            return f;
        }

        /// <summary>HTML <c>FX.anthem</c> (pip): 류트에서 오선의 물결이 흘러 아군을 감싸고 음표가 춤춘다.</summary>
        SkillParts Anthem(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9;
            FxHero src = SrcHero(o);
            var f = new SkillParts();
            f.At(0.06, () =>
            {
                Flash(src.X + 20, HeroFloor(src) - 60, 34 * sc, th);
                RingFx(src.X + 20, HeroFloor(src) - 60, 10, 90, th);
            });
            for (int k = 0; k < _heroes.Count; k++)
            {
                FxHero h = _heroes[k];
                f.At(0.18 + k * 0.08, () =>
                {
                    SupportPillar(h.X, 26 * sc, 170 * sc, th);
                    Flash(h.X + 18, HeroFloor(h) - 16, 18 * sc, th);
                    Emit(JsMath.Round(o.N / 7), new EmitOpt { X = h.X, Y = HeroFloor(h) - 50, Jx = 26, Jy = 40, Th = th, Kind = "note", A0 = -Math.PI / 2, Spread = 1.4, V = 110, G = -70, Life = 1.0, Size = 3.6 });
                });
            }
            f.At(0.55, () =>
            {
                RingFx(PartyX, (Floor + PartyFy()), 40, 180, th);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = PartyX, Y = (Floor + PartyFy()) - 120, Jx = 180, Jy = 60, Th = th, Kind = "note", A0 = -Math.PI / 2, Spread = 2.2, V = 80, G = -40, Life = 1.1, Size = 4 });
            });
            f.Under = t => Add(() =>
            {
                double a = t < 0.12 ? t / 0.12 : JsMath.Max(0, 1 - (t - 0.6) / 0.25);
                RuneRing(PartyX, (Floor + PartyFy()) + 4, 110 * EaseOut(JsMath.Min(1, t / 0.25)), th.Hot, th.Mid, th.Core, a * 0.8, t * 2 + seed, 0.3);
            });
            f.Draw = t => Add(() =>
            {
                double a = t < 0.1 ? t / 0.1 : JsMath.Max(0, 1 - (t - 0.55) / 0.25), reach = EaseOut(JsMath.Min(1, t / 0.35));
                double right = 24 + 190 * reach, phase = t * 5 + seed;
                for (int k = 0; k < 5; k++) StaffInk(17, right, Floor - 10 - k * 5.6, 5.2 * sc, phase, th, a * (.75 - k * .066), (1.32 + o.Grade * .16) * sc);
                for (int k = 0; k < o.Grade + 2; k++)
                {
                    double q = (k + .5) / (o.Grade + 2), px = 17 + (right - 17) * q, py = Floor - 105 - (k % 3) * 8 + JsMath.Sin(q * 6.2 - phase) * 8;
                    Glow(px, py, 9 * sc, th.Mid, a * .69);
                    Brush(px - 4, py + 4, px + 2, py + 8, px + 5, py + 2, 2.3 * sc, th, a * .87);
                    Brush(px + 4, py + 5, px + 3, py - 4, px + 6, py - 13, 1.1 * sc, th, a * .92);
                    Brush(px + 6, py - 13, px + 14, py - 10, px + 12, py - 5, 1.35 * sc, th, a * .84);
                }
                for (int k = 0; k < 10; k++)
                {
                    double ph = (k * 0.618 + seed) % 1, x = 24 + ph * 190, y = Floor - 40 - ((t * 160 + k * 21) % 150);
                    Glow(x, y, 6 + (k % 3) * 2, th.Hot, a * 0.8);
                }
            });
            return f;
        }

        /// <summary>HTML <c>FX.heavenlight</c> (mira): 하늘의 빛 고리에서 큰 빛이 쏟아져 아군 전체를 크게 회복한다.</summary>
        SkillParts Heavenlight(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, HY = Floor - 250;
            var f = new SkillParts();
            f.At(0.12, () => { Flash(PartyX, HY, 60 * sc, th); RingFx(PartyX, HY + 10, 20, 150, th); });
            f.At(0.30, () =>
            {
                SupportPillar(PartyX, 110 * JsMath.Min(1.2, sc), 300, th);
                Pool(PartyX, 150, th);
                for (int k = 0; k < _heroes.Count; k++) Flash(_heroes[k].X + 14, Floor - 7, 13 * sc, th, k * 0.03);
                Emit(JsMath.Round(o.N * 0.22), new EmitOpt { X = PartyX, Y = HY + 40, Jx = 180, Jy = 30, Th = th, Kind = "petal", A0 = Math.PI / 2, Spread = 0.8, V = 70, G = 50, Life = 1.2, Size = 4.4, Drag = 0.8 });
                Shake(o.P.ShakePx * 0.5, o.P.ShakeSec);
            });
            f.At(0.55, () => RingFx(PartyX, (Floor + PartyFy()), 30, 200, th));
            f.Under = t => Add(() =>
            {
                double a = t < 0.25 ? t / 0.25 : JsMath.Max(0, 1 - (t - 0.65) / 0.25);
                SealInk(PartyX, (Floor + PartyFy()) + 5, 135 * EaseOut(JsMath.Min(1, t / 0.3)), 0.3, 8 + o.Grade, seed + t * 0.5, th, a * 0.85);
            });
            f.Draw = t => Add(() =>
            {
                double a = t < 0.12 ? t / 0.12 : JsMath.Max(0, 1 - (t - 0.62) / 0.25), k = EaseOut(JsMath.Min(1, t / 0.25)), R = 95 * JsMath.Min(1.25, sc) * k;
                SealInk(PartyX, HY, R * 1.16, .38, 6 + o.Grade, seed + t * .47, th, a * .85);
                foreach (int side in new[] { -1, 1 }) Brush(PartyX - side * R, HY, PartyX, HY + side * R * .56, PartyX + side * R, HY, 4.5 * sc, th, a * .82);
                for (int j = 0; j < 6 + o.Grade; j++)
                {
                    double an = j * TAU / (6 + o.Grade) + t * 0.6 + seed, x0 = PartyX + JsMath.Cos(an) * R, y0 = HY + JsMath.Sin(an) * R * 0.3;
                    Brush(x0, y0, x0 + JsMath.Cos(an) * 8, (y0 + (Floor + PartyFy())) * 0.5, PartyX + JsMath.Cos(an) * R * 0.91, (Floor + PartyFy()) - 123, 2.2 * sc, th, a * (t > 0.25 ? 0.38 : 0.16));
                }
                double b = JsMath.Max(0, 1 - Math.Abs(t - 0.4) / 0.3);
                foreach (FxHero h in _heroes)
                {
                    Glow(h.X + 12, HeroFloor(h) - 3, 24 * sc, th.Mid, b * .41, .29);
                    Brush(h.X - 16, HeroFloor(h) - 9, h.X - 27, HeroFloor(h) - 33, h.X - 15, HeroFloor(h) - 59, 2.7 * sc, th, b * .64);
                }
                Glow(PartyX, HY, 50 * sc, th.Core, a * 0.8);
            });
            return f;
        }

        sealed class Fall
        {
            public double T, X, Sx;
        }

        /// <summary>HTML <c>FX.starfall</c> (nell): 하늘로 쏜 화살이 별이 되어 쏟아진다.</summary>
        SkillParts Starfall(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, N = 6 + o.Grade * 2;
            FxHero src = SrcHero(o);
            var fall = new List<Fall>();
            for (int k = 0; k < N; k++)
            {
                double x = RX - 110 + ((k * 61 + seed * 40) % 230);
                fall.Add(new Fall { T = 0.22 + k * (0.36 / N), X = x, Sx = x - 90 - (k % 3) * 20 });
            }
            var f = new SkillParts();
            f.At(0.04, () =>
            {
                Flash(src.X + 30, HeroFloor(src) - 80, 30 * sc, th);
                Emit(8, new EmitOpt { X = src.X + 30, Y = HeroFloor(src) - 80, Th = th, Kind = "spark", A0 = -1.2, Spread = 0.6, V = 300, Life = 0.3, Size = 2.4 });
            });
            foreach (Fall q0 in fall)
            {
                Fall q = q0;
                f.At(q.T + 0.12, () =>
                {
                    Flash(q.X, Floor - 20, 30 * sc, th);
                    Emit(JsMath.Round(o.N * 0.05), new EmitOpt { X = q.X, Y = Floor - 16, Th = th, Kind = "spark", A0 = -Math.PI / 2, Spread = 2.4, V = 260 * sc, Life = 0.3, Size = 2.4 });
                });
            }
            f.At(0.70, () =>
            {
                DomeFx(RX, Floor, 140 * JsMath.Min(1.2, sc), th);
                RingFx(RX, Floor, 30, 200, th);
                Impact(RX, Floor - 40, o, 0.7);
                Shake(o.P.ShakePx, o.P.ShakeSec);
            });
            f.Under = t => Add(() =>
            {
                foreach (Fall q in fall)
                {
                    double a = SkillFade(t, q.T + 0.12, q.T + 0.6);
                    if (a > 0) RuneRing(q.X, Floor + 3, 20 + (t - q.T) * 60, th.Hot, th.Mid, th.Core, a * 0.7, q.X, 0.3);
                }
            });
            f.Draw = t => Add(() =>
            {
                if (t < 0.2)
                {
                    double p = t / 0.2;
                    Brush(src.X + 30, HeroFloor(src) - 80, src.X + 60, HeroFloor(src) - 200 * p, src.X + 90, HeroFloor(src) - 80 - 300 * p, 4 * sc, th, 1 - p * 0.3);
                    StarInk(src.X + 90, HeroFloor(src) - 80 - 300 * p, 8 * sc, t * 8, th, 1);
                }
                for (int k = 0; k < fall.Count; k++)
                {
                    Fall q0 = fall[k];
                    double p = (t - q0.T) / 0.12;
                    if (p < 0 || p > 1.3) continue;
                    double q = JsMath.Min(1, p), x = q0.Sx + (q0.X - q0.Sx) * q, y = Floor - 320 + 300 * q, a = p > 1 ? 1 - (p - 1) / 0.3 : 1;
                    double len = (92 + (k % 4) * 11) * sc;
                    LanceInk(x, y, 1.00, len, (3.4 + o.Grade * .52) * sc, th, a);
                    Brush(x - 64, y - 125, x - 25, y - 48, x, y, 3.6 * sc, th, a * .77);
                    StarInk(x, y, (7 + (k % 3) * 2.4) * sc, t * 7 + k, th, a);
                }
                double sky = SkillFade(t, .10, .55);
                if (o.Grade >= 4 && sky > 0) SealInk(RX - 45, Floor - 224, 79 * sc, .35, o.Grade + 4, seed, th, sky * .62);
            });
            return f;
        }

        /// <summary>HTML <c>FX.icewall</c> (aila): 아군 앞에 얼음 결정의 성벽이 솟고 창끝의 냉기가 적을 얼린다.</summary>
        SkillParts Icewall(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, WX = 196, n = 4 + JsMath.Min(4, o.Grade);
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(0.10, () =>
            {
                Flash(WX, Floor - 40, 44 * sc, th);
                RingFx(WX, Floor, 20, 120, th);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = WX, Y = Floor - 20, Jx = 30, Jy = 10, Th = th, Kind = "shard", A0 = -Math.PI / 2, Spread = 2, V = 260 * sc, G = 300, Life = 0.7, Size = 3.4 });
                Shake(o.P.ShakePx * 0.6, o.P.ShakeSec);
            });
            f.At(0.32, () => PartyGuard(th, 0));
            f.At(0.50, () =>
            {
                for (int k = 0; k < es.Count; k++) Flash(es[k].X, Floor - es[k].Lift - es[k].H / 2, 34 * sc, th, k * 0.04);
                DomeFx(RX, Floor, 130 * JsMath.Min(1.2, sc), th);
                Impact(RX, Floor - 30, o, 0.6);
                Emit(JsMath.Round(o.N * 0.25), new EmitOpt { X = RX, Y = Floor - 50, Jx = 140, Jy = 60, Th = th, Kind = "shard", V = 100, G = -20, Life = 1.0, Size = 3 });
                ZoomPunch();
            });
            f.Under = t => Add(() =>
            {
                double a = t < 0.1 ? t / 0.1 : JsMath.Max(0, 1 - (t - 0.62) / 0.22), k = EaseOut(JsMath.Min(1, t / 0.18));
                Glow(WX, Floor + 2, 120 * k, th.Mid, 0.5 * a, 0.22);
                SealInk(RX, Floor + 5, 120 * EaseOut(JsMath.Min(1, JsMath.Max(0, t - 0.4) / 0.15)), 0.3, 6, seed - t, th, a * 0.7 * (t > 0.4 ? 1 : 0));
            });
            f.Draw = t =>
            {
                double a = t < 0.1 ? 1 : JsMath.Max(0, 1 - (t - 0.62) / 0.22), rise = EaseOut(JsMath.Min(1, t / 0.18));
                for (int k = 0; k < n; k++)
                {
                    double off = (k - (n - 1) / 2) * 13, hgt = (72 + ((k * 37 + seed * 20) % 55) - Math.Abs(off) * .66) * JsMath.Min(1.23, sc) * rise;
                    CrystalInk(WX + 10 + off * .71, Floor + 2, 21 * sc, hgt, ((k % 3) - 1) * 10, th, a);
                    if (o.Grade >= 4) CrystalInk(WX + 16 + off * .75, Floor + 4, 15 * sc, hgt * .54, ((k % 3) - 1) * 5, th, a * .72);
                }
                Add(() =>
                {
                    Glow(WX, Floor - 60, 70 * sc, th.Hot, 0.35 * a);
                    double s = SkillFade(t, 0.36, 0.62);
                    if (s > 0)
                    {
                        LanceInk(RX - 20, Floor - 50, 0, 150, 6.4 * sc, th, s);
                        for (int j = 0; j < o.Grade; j++) Brush(WX + 8, Floor - 14 - j * 7, WX + 62, Floor - 74 - j * 7, RX + 85, Floor - 26 - j * 11, 3.4 * sc, th, s * .57);
                    }
                });
            };
            return f;
        }

        /// <summary>HTML <c>FX.eclipse</c> (mora): 하늘에 검은 해가 걸리고 화면을 가로지르는 한 번의 큰 베기. 늦게 갈라지는 핏빛 금.</summary>
        SkillParts Eclipse(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, SY = Floor - 200, SX = RX - 10, T1 = 0.34;
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(T1, () =>
            {
                Flash(RX, Floor - 60, 90 * sc, th);
                ZoomPunch();
                Shake(o.P.ShakePx, o.P.ShakeSec);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = RX, Y = Floor - 60, Jx = 200, Jy = 10, Th = th, Kind = "streak", A0 = 0, Spread = 0.3, V = 500 * sc, Life = 0.3, Size = 3 });
            });
            f.At(T1 + 0.2, () =>
            {
                for (int k = 0; k < es.Count; k++) Flash(es[k].X, Floor - es[k].Lift - es[k].H / 2, 40 * sc, th, k * 0.04);
                DomeFx(RX, Floor, 150 * JsMath.Min(1.25, sc), th);
                RingFx(RX, Floor, 30, 230, th);
                Impact(RX, Floor - 50, o, 1);
                FlameSmoke(RX, Floor - 40, o);
            });
            f.Under = t => Add(() =>
            {
                if (t > T1) Fissure(_heroes[0].X + 30, 420, Floor + 3, th, JsMath.Min(1, (t - T1) / 0.1), JsMath.Max(0, 1 - (t - T1 - 0.25) / 0.3), seed);
            });
            f.Draw = t =>
            {
                CanvasRec c = _ctx;
                double sunA = t < 0.15 ? t / 0.15 : JsMath.Max(0, 1 - (t - 0.6) / 0.2), R = (28 + o.Grade * 1.3) * JsMath.Min(1.18, sc);
                if (sunA > 0)
                {
                    Add(() =>
                    {
                        Glow(SX, SY, R * 2.23, th.Mid, 0.52 * sunA);
                        Glow(SX, SY, R * 1.5, th.Hot, 0.6 * sunA);
                        for (int k = 0; k < 7 + o.Grade; k++)
                        {
                            double an = k * TAU / (7 + o.Grade) + t * 0.8 + seed;
                            Brush(SX + JsMath.Cos(an) * R * 1.05, SY + JsMath.Sin(an) * R * 1.05, SX + JsMath.Cos(an + 0.15) * R * 1.5, SY + JsMath.Sin(an + 0.15) * R * 1.5, SX + JsMath.Cos(an) * R * 2.1, SY + JsMath.Sin(an) * R * 2.1, 3 * sc, th, sunA * 0.7);
                        }
                    });
                    c.Save();
                    c.GlobalAlpha = sunA;
                    c.FillStyle = Rgba(th.Dark, 1);
                    c.BeginPath();
                    c.Arc(SX + 3, SY, R * 0.98, 0, TAU);
                    c.Fill();
                    c.Restore();
                    Add(() =>
                    {
                        Ring(SX, SY, R, R, 3.5, th.Mid, sunA * .67);
                        Brush(SX - R * .92, SY - R * .17, SX - R * .14, SY - R * 1.60, SX + R * .98, SY + R * .03, 2.9, th, sunA * .92);
                    });
                }
                Add(() =>
                {
                    double s = SkillFade(t, T1 - 0.06, T1 + 0.32), p = EaseOut(JsMath.Min(1, JsMath.Max(0, t - (T1 - 0.06)) / 0.1)), y = Floor - 60;
                    double x0 = _heroes[0].X + 26;
                    if (s > 0)
                    {
                        for (int j = 0; j < o.Grade; j++) Brush(x0, y + 13 + j * 5, x0 + 109, y - 31 - j * 2, x0 + 20 + (440 - x0) * p, y - 24, 4.2 * sc, th, s * .67);
                        Brush(x0, y + 12, x0 + 110, y - 6 * p, x0 + 20 + (440 - x0) * p, y - 22, 22 * sc, th, s);
                        Brush(x0, y + 10, x0 + 110, y - 4 * p, x0 + 20 + (440 - x0) * p, y - 18, 7 * sc, th, s);
                        Glow(RX, y - 10, 90 * sc, th.Hot, s * 0.6);
                    }
                    double cc = SkillFade(t, T1 + 0.16, T1 + 0.5);
                    if (cc > 0)
                        foreach (FxEnemy m in es)
                        {
                            double cx = m.X, cy = Floor - m.Lift - m.H / 2;
                            Brush(cx - 40, cy - 30, cx, cy - 2, cx + 40, cy + 30, 6 * sc, th, cc);
                            Brush(cx + 38, cy - 34, cx + 2, cy, cx - 38, cy + 34, 4 * sc, th, cc * 0.8);
                        }
                });
            };
            return f;
        }

        /// <summary>HTML <c>FX.fireflies</c> (lia): 등불에서 반딧불 떼가 날아올라 아군에게 내려앉는다.</summary>
        SkillParts Fireflies(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, N = 10 + o.Grade * 3;
            FxHero src = SrcHero(o);
            var f = new SkillParts();
            f.At(0.08, () => Flash(src.X + 12, HeroFloor(src) - 70, 24 * sc, th));
            for (int k = 0; k < _heroes.Count; k++)
            {
                FxHero h = _heroes[k];
                f.At(0.40 + k * 0.05, () => Flash(h.X + 15, HeroFloor(h) - 17, 12 * sc, th));
            }
            f.Under = t => Add(() =>
            {
                double a = JsMath.Max(0, 1 - Math.Abs(t - 0.45) / 0.35);
                foreach (FxHero h in _heroes) Glow(h.X, HeroFloor(h) + 2, 28 * sc, th.Mid, a * 0.5, 0.3);
            });
            f.Draw = t => Add(() =>
            {
                for (int k = 0; k < N; k++)
                {
                    FxHero h = _heroes[k % _heroes.Count];
                    double p = JsMath.Min(1, JsMath.Max(0, (t - 0.05 - (k % 5) * 0.03) / 0.4)), e = EaseOut(p);
                    double sx = src.X + 12, sy = Floor + Z(OrD(src.Fy, 0)) - 70, tx = h.X + JsMath.Sin(seed + k) * 14, ty = Floor + Z(OrD(h.Fy, 0)) - 40 - (k % 4) * 14, mx = (sx + tx) / 2 + JsMath.Sin(seed * 3 + k) * 40, my = Floor - 130 - (k % 3) * 20;
                    double x = (1 - e) * (1 - e) * sx + 2 * (1 - e) * e * mx + e * e * tx, y = (1 - e) * (1 - e) * sy + 2 * (1 - e) * e * my + e * e * ty, a = (p < 1 ? 1 : JsMath.Max(0, 1 - (t - 0.5) / 0.3)) * (.72 + .28 * JsMath.Sin(t * 12 + k));
                    double radius = (3.4 + (k % 3) * .71) * JsMath.Min(1.18, sc);
                    Glow(x, y, radius * 2.8, th.Mid, a * .62);
                    LeafInk(x - radius * .62, y, radius * 1.09, -.49, th, a * .66);
                    LeafInk(x + radius * .61, y, radius * .97, -2.63, th, a * .56);
                    Glow(x, y, radius, th.Core, a * .85);
                }
            });
            return f;
        }

        /// <summary>HTML <c>FX.timberfall</c> (bram): 큰 통나무가 쓰러지며 적을 내리찍는다.</summary>
        SkillParts Timberfall(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, T1 = 0.32;
            List<FxEnemy> es = RowEnemies();
            FxEnemy e0 = es.Count > 0 ? es[0] : null;
            double tx = e0 != null ? e0.X : RX;
            var f = new SkillParts();
            f.At(T1, () =>
            {
                Flash(tx, Floor - 20, 46 * sc, th);
                RingFx(tx, Floor, 20, 140 * JsMath.Min(1.2, sc), th);
                Impact(tx, Floor - 20, o, 0.6);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = tx, Y = Floor - 10, Jx = 60, Th = th, Kind = "leaf", A0 = -Math.PI / 2, Spread = 2, V = 220 * sc, G = 260, Life = 0.8, Size = 3.6 });
                Shake(o.P.ShakePx, o.P.ShakeSec);
                ZoomPunch();
            });
            f.Under = t =>
            {
                if (t > T1) Add(() => Fissure(tx - 80, tx + 80, Floor + 3, th, JsMath.Min(1, (t - T1) / 0.08), JsMath.Max(0, 1 - (t - T1 - 0.12) / 0.3), seed));
            };
            f.Draw = t =>
            {
                double p = JsMath.Min(1, t / T1), ang = -Math.PI / 2 + (Math.PI / 2) * p * p, a = t < T1 + 0.25 ? 1 : JsMath.Max(0, 1 - (t - T1 - 0.25) / 0.2), len = 150 * JsMath.Min(1.2, sc), px = tx - len * 0.55, py = Floor - 8;
                LogInk(px + JsMath.Cos(ang) * len / 2, py + JsMath.Sin(ang) * len / 2, len, 27 * JsMath.Min(1.18, sc), ang, th, a);
                Add(() =>
                {
                    double ff = SkillFade(t, T1, T1 + .27);
                    if (ff > 0)
                    {
                        Brush(tx - 66, Floor, tx, Floor + 22, tx + 86, Floor - 9, 4.3 * sc, th, ff * .77);
                        Glow(tx, Floor + 2, 61 * sc, th.Mid, ff * .47, .17);
                    }
                });
                if (t < T1) Add(() => Brush(px, py, px + JsMath.Cos(ang - 0.25) * len * 0.8, py + JsMath.Sin(ang - 0.25) * len * 0.8, px + JsMath.Cos(ang) * len, py + JsMath.Sin(ang) * len, 4 * sc, th, 0.4 * p));
            };
            return f;
        }

        /// <summary>HTML <c>FX.anvil</c> (goro): 모루를 내리쳐 불티를 뿌리고 아군에게 쇠의 막을 두른다.</summary>
        SkillParts Anvil(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc;
            Rand.Next();                                             // HTML seed = Math.random() * 9 (쓰지 않지만 난수는 쓴다)
            FxHero src = SrcHero(o);
            List<FxEnemy> es = RowEnemies();
            double AX = src.X + 34;
            var f = new SkillParts();
            f.At(0.18, () =>
            {
                Flash(AX, Floor - 20, 40 * sc, th);
                Emit(JsMath.Round(o.N * 0.5), new EmitOpt { X = AX, Y = Floor - 20, Th = th, Kind = "spark", A0 = -Math.PI / 2, Spread = 2.6, V = 380 * sc, G = 500, Life = 0.55, Size = 2.6, Drag = 1 });
                Shake(o.P.ShakePx * 0.7, o.P.ShakeSec);
            });
            f.At(0.36, () =>
            {
                PartyGuard(th, 0);
                if (es.Count > 0 && es[0] != null) Flash(es[0].X, Floor - 40, 30 * sc, th);
            });
            f.Under = t => Add(() =>
            {
                double a = JsMath.Max(0, 1 - Math.Abs(t - 0.3) / 0.3);
                Glow(AX, Floor + 2, 60 * sc, th.Mid, a * 0.6, 0.3);
            });
            f.Draw = t =>
            {
                CanvasRec c = _ctx;
                double a = t < 0.5 ? 1 : JsMath.Max(0, 1 - (t - 0.5) / 0.2);
                c.Save();
                c.Translate(AX, Floor - 3);
                c.GlobalAlpha = a;
                int metal = c.CreateLinearGradient(-27, -35, 29, 4);
                c.AddColorStop(metal, 0, Rgba(th.Hot, .95));
                c.AddColorStop(metal, .31, Rgba(th.Deep, .97));
                c.AddColorStop(metal, .70, Rgba(th.Dark, 1));
                c.AddColorStop(metal, 1, Rgba(th.Deep, .96));
                c.FillGradient(metal);
                c.FillPath2D(AnvilBody);
                c.StrokeStyle = Rgba(th.Dark, .97);
                c.LineWidth = 2;
                c.StrokePath2D(AnvilBody);
                c.BeginPath();
                c.MoveTo(-26, -31);
                c.LineTo(15, -32);
                c.LineTo(34, -26);
                c.LineTo(-14, -24);
                c.ClosePath();
                c.FillStyle = Rgba(th.Mid, .84);
                c.Fill();
                Brush(-30, -25, 0, -23, 32, -26, 1.7, th, .96);
                Brush(-17, -3, -.5, -4, 15, -3, 1.55, th, .75);
                c.Restore();
                Add(() =>
                {
                    double hp = t < 0.18 ? t / 0.18 : 1, hy = Floor - 90 + 64 * hp * hp;
                    Brush(AX + 30, hy - 30, AX + 14, hy - 12, AX, hy, 5 * sc, th, a * (t < 0.24 ? 1 : 0.3));
                    double pulse = SkillFade(t, .17, .40);
                    Glow(AX, Floor - 26, 35 * sc, th.Hot, pulse * .66);
                    for (int j = 0; j < 2 + JsMath.Min(2, o.Grade); j++)
                    {
                        double dx = (j - 1.5) * 15;
                        Brush(AX, Floor - 26, AX + dx, Floor - 66, AX + dx * 2.05, Floor - 43, 2.5 * sc, th, pulse * .71);
                    }
                });
            };
            return f;
        }

        sealed class Shot
        {
            public double T, Tx, Ty;
        }

        /// <summary>HTML <c>FX.volley</c> (hans): 석궁 볼트를 부채꼴로 연달아 쏜다.</summary>
        SkillParts Volley(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, N = 4 + o.Grade * 2;
            FxHero src = SrcHero(o);
            double sx = src.X + 30, sy = HeroFloor(src) - 64;
            var shots = new List<Shot>();
            for (int k = 0; k < N; k++)
            {
                double tx = RX - 70 + ((k * 47 + seed * 30) % 160), ty = Floor - 20 - (k % 3) * 22;
                shots.Add(new Shot { T = 0.06 + k * 0.045, Tx = tx, Ty = ty });
            }
            var f = new SkillParts();
            foreach (Shot s0 in shots)
            {
                Shot s = s0;
                f.At(s.T + 0.08, () =>
                {
                    Flash(s.Tx, s.Ty, 18 * sc, th);
                    Emit(JsMath.Round(o.N * 0.04), new EmitOpt { X = s.Tx, Y = s.Ty, Th = th, Kind = "spark", V = 220, Life = 0.25, Size = 2.2 });
                });
            }
            f.Draw = t => Add(() =>
            {
                CanvasRec c = _ctx;
                double echo = SkillFade(t, .065, .49), reach = EaseOut(JsMath.Min(1, t / .27));
                if (echo > 0)
                    for (int k = -1; k <= 1; k++)
                        Brush(sx + 16, sy + k * 3, sx + 60, sy + k * 10, sx + (34 + 89 * reach) * (1 - .11 * Math.Abs(k)), sy + k * (18 + 19 * reach), 2.2 * sc, th, echo * .71);
                foreach (Shot s in shots)
                {
                    double p = (t - s.T) / 0.08;
                    if (p < 0 || p > 1.6) continue;
                    double q = JsMath.Min(1, p), x = sx + (s.Tx - sx) * q, y = sy + (s.Ty - sy) * q, a = p > 1 ? 1 - (p - 1) / 0.6 : 1, ang = JsMath.Atan2(s.Ty - sy, s.Tx - sx);
                    if (p <= 1)
                    {
                        LanceInk(x, y, ang, 48 * sc, 3.4 * sc, th, .91);
                        c.Save();
                        c.Translate(x, y);
                        c.Rotate(ang);
                        Brush(-30, -6, -16, -2, -9, 0, 1.8, th, .76);
                        Brush(-30, 6, -16, 2, -9, 0, 1.8, th, .76);
                        c.Restore();
                    }
                    else
                    {
                        c.Save();
                        c.Set("globalCompositeOperation", "source-over");
                        c.Translate(s.Tx, s.Ty);
                        c.Rotate(ang);
                        c.GlobalAlpha = a;
                        c.BeginPath();
                        c.MoveTo(-18, -1.4); c.LineTo(-5, -1.6); c.LineTo(-6, -4);
                        c.LineTo(1, 0); c.LineTo(-6, 4); c.LineTo(-5, 1.6); c.LineTo(-18, 1.4); c.ClosePath();
                        c.FillStyle = Rgba(th.Deep, .97);
                        c.Fill();
                        c.StrokeStyle = Rgba(th.Hot, .74);
                        c.LineWidth = .9;
                        c.Stroke();
                        c.Restore();
                    }
                }
                Glow(sx, sy, 16 * sc, th.Hot, JsMath.Max(0, 1 - t / 0.6) * 0.6);
            });
            return f;
        }

        /// <summary>HTML <c>FX.stormlance</c> (karl): 창을 땅에 꽂아 번개의 벽을 세우고 번개가 적에게 떨어진다.</summary>
        SkillParts Stormlance(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, WX = 196;
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(0.12, () => { Flash(WX, Floor - 40, 34 * sc, th); RingFx(WX, Floor, 16, 100, th); Shake(o.P.ShakePx * 0.6, o.P.ShakeSec); });
            f.At(0.30, () => PartyGuard(th, 0));
            for (int k = 0; k < es.Count; k++)
            {
                FxEnemy m = es[k];
                f.At(0.36 + k * 0.08, () =>
                {
                    Flash(m.X, Floor - m.Lift - m.H / 2, 30 * sc, th);
                    Emit(JsMath.Round(o.N * 0.08), new EmitOpt { X = m.X, Y = Floor - 10, Th = th, Kind = "bolt", V = 160, Life = 0.4, Size = 3 });
                });
            }
            f.Under = t => Add(() =>
            {
                double a = t < 0.12 ? t / 0.12 : JsMath.Max(0, 1 - (t - 0.6) / 0.2);
                Glow(WX, Floor + 2, 80 * sc, th.Mid, a * 0.5, 0.25);
            });
            f.Draw = t => Add(() =>
            {
                double a = t < 0.12 ? t / 0.12 : JsMath.Max(0, 1 - (t - 0.6) / 0.2);
                Brush(WX + 4, Floor - 102, WX + 2, Floor - 50, WX, Floor + 2, 5.3 * sc, th, a);
                Brush(WX - 40, Floor - 4, WX + 1, Floor + 16, WX + 45, Floor - 6, 3.4 * sc, th, a * .78);
                for (int k = 0; k < 2 + JsMath.Min(2, o.Grade - 2); k++)
                {
                    double x = WX + (k - 1) * 10, fl = JsMath.Sin(t * 21 + k * 2 + seed);
                    BoltInk(x + fl * 3, Floor - 120 - k * 6, x - fl * 4, Floor, th, a * (0.5 + 0.5 * Math.Abs(fl)), seed + k + Math.Floor(t * 15));
                }
                for (int k = 0; k < es.Count; k++)
                {
                    FxEnemy m = es[k];
                    double b = SkillFade(t, 0.34 + k * 0.08, 0.5 + k * 0.08);
                    if (b > 0) BoltInk(m.X + 8, HudH + 20, m.X, Floor - m.Lift - m.H / 2, th, b, seed + k * 3 + Math.Floor(t * 18));
                }
            });
            return f;
        }

        /// <summary>HTML <c>FX.petalbell</c> (hana): 방울을 울리면 벚꽃잎이 소용돌이치며 아군을 감싼다.</summary>
        SkillParts Petalbell(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9;
            FxHero src = SrcHero(o);
            var f = new SkillParts();
            f.At(0.06, () => { Flash(src.X + 20, HeroFloor(src) - 80, 26 * sc, th); RingFx(src.X + 20, HeroFloor(src) - 80, 8, 70, th); });
            f.At(0.2, () => RingFx(src.X + 20, HeroFloor(src) - 80, 8, 110, th));
            for (int k = 0; k < _heroes.Count; k++)
            {
                FxHero h = _heroes[k];
                f.At(0.32 + k * 0.06, () =>
                {
                    Flash(h.X + 15, HeroFloor(h) - 12, 13 * sc, th);
                    Emit(JsMath.Round(o.N / 8), new EmitOpt { X = h.X, Y = HeroFloor(h) - 60, Jx = 30, Jy = 40, Th = th, Kind = "petal", V = 70, G = 40, Life = 1.0, Size = 3.6, Drag = 1 });
                });
            }
            f.Under = t => Add(() =>
            {
                double a = t < 0.1 ? t / 0.1 : JsMath.Max(0, 1 - (t - 0.6) / 0.2);
                RuneRing(PartyX, (Floor + PartyFy()) + 4, 96 * EaseOut(JsMath.Min(1, t / 0.25)), th.Hot, th.Mid, th.Core, a * 0.7, t * 2 + seed, 0.3);
            });
            f.Draw = t => Add(() =>
            {
                CanvasRec c = _ctx;
                double a = t < 0.1 ? t / 0.1 : JsMath.Max(0, 1 - (t - 0.6) / 0.2), N = 13 + JsMath.Min(3, o.Grade) * 3;
                for (int k = 0; k < N; k++)
                {
                    double an = seed + k * TAU / N + t * (3 + (k % 3)), r = (40 + (k % 4) * 18) * sc * EaseOut(JsMath.Min(1, t / 0.3)), x = PartyX + JsMath.Cos(an) * r * 1.4,
                        y = (Floor + PartyFy()) - 22 + JsMath.Sin(an) * r * .36 - (k % 4 == 0 ? 69 : 0);
                    c.Save();
                    c.Translate(x, y);
                    c.Rotate(an * 2);
                    c.GlobalAlpha = a * .82;
                    c.BeginPath();
                    c.MoveTo(0, 4.9);
                    c.BezierCurveTo(-4.4, 1.3, -6, -4.1, -1.6, -4.8);
                    c.LineTo(0, -3.1);
                    c.LineTo(1.6, -4.8);
                    c.BezierCurveTo(6, -4.1, 4.4, 1.3, 0, 4.9);
                    c.FillStyle = Rgba(th.Mid, 1);
                    c.Fill();
                    Brush(-.3, 3, -1.6, -.4, -1.7, -3.5, 1.05, th, .92);
                    c.Restore();
                }
                double ff = SkillFade(t, .03, .55);
                Brush(src.X - 15, HeroFloor(src) - 78, src.X + 22, HeroFloor(src) - 123, src.X + 57, HeroFloor(src) - 82, 3.6 * sc, th, ff * .78);
                Brush(19, Floor - 9, 103, Floor + 16, 192, Floor - 11, 3.3 * sc, th, a * .67);
            });
            return f;
        }

        // ───── 미리 그려 두는 그림 (lance, star, lens) ─────

        static void LanceSprite(CanvasRec ink, FxTheme th)
        {
            BrushOn(ink, 2, 35, 102, 23, 190, 32, 13, th, 1);
            BrushOn(ink, 52, 16, 144, 18, 190, 32, 5, th, .72);
            BrushOn(ink, 70, 48, 146, 45, 190, 32, 5, th, .65);
        }

        static void StarSprite(CanvasRec g, FxTheme th)
        {
            g.Translate(48, 48);
            for (int i = 0; i < 4; i++)
            {
                g.Save();
                g.Rotate(i * TAU / 4);
                g.BeginPath();
                g.MoveTo(0, -41);
                g.QuadraticCurveTo(6, -9, 16, 0);
                g.QuadraticCurveTo(4, 8, 0, 8);
                g.QuadraticCurveTo(-7, -2, 0, -41);
                int facet = g.CreateLinearGradient(-5, 0, 12, -36);
                g.AddColorStop(facet, 0, Rgba(th.Core, .97));
                g.AddColorStop(facet, .43, Rgba(th.Hot, .94));
                g.AddColorStop(facet, 1, Rgba(th.Mid, .42));
                g.FillGradient(facet);
                g.Fill();
                g.BeginPath();
                g.MoveTo(0, -40);
                g.LineTo(-3, -9);
                g.LineTo(0, 7);
                g.LineTo(4, -12);
                g.ClosePath();
                g.FillStyle = Rgba(th.Deep, .47);
                g.Fill();
                g.Restore();
            }
        }

        static void LensSprite(CanvasRec ink, FxTheme th)
        {
            ink.Scale(2, 2);
            int roof = ink.CreateLinearGradient(0, 4, 0, 49);
            ink.AddColorStop(roof, 0, Rgba(th.Core, .88));
            ink.AddColorStop(roof, .24, Rgba(th.Hot, .65));
            ink.AddColorStop(roof, .54, Rgba(th.Mid, .31));
            ink.AddColorStop(roof, 1, Rgba(th.Deep, 0));
            ink.BeginPath();
            ink.MoveTo(5, 93);
            ink.BezierCurveTo(14, 29, 60, 5, 112, 4);
            ink.BezierCurveTo(168, 4, 211, 26, 219, 89);
            ink.BezierCurveTo(201, 49, 163, 22, 111, 24);
            ink.BezierCurveTo(61, 23, 23, 53, 5, 93);
            ink.FillGradient(roof);
            ink.Fill();
            foreach (int direction in new[] { -1, 1 })
            {
                ink.Save();
                ink.Translate(112, 0);
                ink.Scale(direction, 1);
                int rim = ink.CreateLinearGradient(63, 28, 111, 108);
                ink.AddColorStop(rim, 0, Rgba(th.Mid, 0));
                ink.AddColorStop(rim, .44, Rgba(th.Deep, .52));
                ink.AddColorStop(rim, .68, Rgba(th.Mid, .57));
                ink.AddColorStop(rim, .81, Rgba(th.Hot, .77));
                ink.AddColorStop(rim, 1, Rgba(th.Mid, 0));
                ink.BeginPath();
                ink.MoveTo(48, 13);
                ink.BezierCurveTo(88, 22, 110, 51, 108, 91);
                ink.QuadraticCurveTo(106, 107, 96, 113);
                ink.BezierCurveTo(109, 65, 75, 34, 48, 13);
                ink.FillGradient(rim);
                ink.Fill();
                BrushOn(ink, 39, 13, 96, 27, 103, 82, 2.9, th, .82);
                BrushOn(ink, 101, 78, 99, 100, 90, 106, 2.5, th, .63);
                BrushOn(ink, 78, 31, 100, 46, 102, 63, 1.6, th, .62);
                BrushOn(ink, 96, 51, 90, 53, 88, 56, 1.3, th, .68);
                ink.Restore();
            }
        }
    }
}
