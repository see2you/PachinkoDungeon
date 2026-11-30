using System;
using System.Collections.Generic;
using PD.Core;

namespace PD.Game
{
    /// <summary>이펙트가 아는 캐릭터 하나 (HTML game.js startRun의 <c>fxHeroes</c>: { i, x: heroX(i), fy: heroY(i) − FLOOR, grade }).</summary>
    public sealed class FxHero
    {
        public int I;
        public double X, Fy, Grade;
    }

    /// <summary>이펙트가 아는 적 하나 (HTML drawScene의 <c>Fx.sync</c>: { x, w, h, lift, alive, kb: −9, ref, shown }).</summary>
    public sealed class FxEnemy
    {
        public double X, W, H, Lift;
        public bool Alive;
        /// <summary>맞을 적을 묶는 열쇠 (HTML: run.mobs의 그 적). 같은 것이면 같은 적이다.</summary>
        public object Ref;
        /// <summary>화면에 보이는가 (살아 있거나 쓰러져 흐려지는 동안). 아니면 그 적에 묶인 공격 이펙트도 사라진다.</summary>
        public bool Shown = true;
    }

    /// <summary>기본 공격의 모습 (HTML game.js <c>atkSpec(id)</c>: id, sprite, trailOff, type, base, th, from, pre, hit, tv, arc, aoe, rate, animLen, lead).</summary>
    public sealed class FxAtk
    {
        public string Id = "", Type = "", Base = "";
        public bool Sprite, TrailOff, Aoe;
        public FxTheme Th;
        /// <summary>이펙트를 붙이는 자리 (발에서, 판 좌표). null이면 HTML의 [24, −56].</summary>
        public double[] From;
        public double Pre, Hit, Tv, Arc, Rate, AnimLen, Lead;
    }

    public sealed partial class DungeonFx
    {
        const double RX = 312;

        /// <summary>이펙트가 쓰는 화면의 난수 (HTML fx.js의 Math.random: 공격의 seed, 파편, 흔들림). 세션의 화면 난수와 같은 것을 준다.</summary>
        public IRandom Rand;
        /// <summary>HTML <c>S.shake</c>, <c>S.zoomUntil</c>, <c>S.peak</c>.</summary>
        public double ShakeAmp, ShakeUntil, ZoomUntil, Peak;

        sealed class FxEv
        {
            public double T;
            public Action Fn;
            public bool Done;
        }

#pragma warning disable CS0649   // 스킬의 이펙트(U4-d3b2)가 채우는 칸: 바닥(under), 어둡게(dim)·번짐(tint), 돔·고리·빛기둥의 크기, 늦게 나오기(delay)
        /// <summary>HTML <c>S.fx</c>의 하나 (makeFx).</summary>
        sealed class FxItem
        {
            public string Clock = "real", Layer = "";
            public double T0, Dur, Main = double.NaN, Tint, Dim;
            public FxTheme Th;
            public readonly List<FxEv> Ev = new List<FxEv>();
            public Action<double> Draw, Under;
        }

        /// <summary>HTML <c>S.tr</c>의 하나 (tr: 섬광, 바닥 고리, 돔, 빛기둥, 구름, 바닥 빛).</summary>
        sealed class TrItem
        {
            public string Type = "", Clock;
            public double X, Y, R, R0, R1, Rx, W, Hh, Dur, Delay, T0, Seed;
            public FxTheme Th;
        }

#pragma warning restore CS0649

        /// <summary>HTML <c>S.parts</c>의 하나 (파편).</summary>
        sealed class Part
        {
            public double X, Y, Vx, Vy, G, Drag, Life, Age, Size, Rot, Vr, Wob;
            public FxTheme Th;
            public int[] Col;
            public string Kind = "", Clock = "";
        }

        /// <summary>공격 이펙트가 묶인 적 (HTML attack의 tgt).</summary>
        sealed class TargetRef
        {
            public object V;
        }

        /// <summary>HTML <c>emit(n, o)</c>의 o. NaN·null은 JS의 없는 값.</summary>
        sealed class EmitOpt
        {
            public double X, Y, Jx = double.NaN, Jy = double.NaN, A0 = double.NaN, Spread = double.NaN, V = double.NaN, G = double.NaN, Drag = double.NaN, Life = double.NaN, Size = double.NaN;
            public FxTheme Th;
            public int[] Col;
            public string Kind, Clock;
        }

        readonly List<FxItem> _fx = new List<FxItem>();
        readonly List<TrItem> _tr = new List<TrItem>();
        readonly List<Part> _parts = new List<Part>();
        List<FxHero> _heroes = new List<FxHero>();
        List<FxEnemy> _enemies = new List<FxEnemy>();
        string _eventClock = "real";

        static readonly FxEnemy NoEnemy = new FxEnemy { X = RX, W = 40, H = 46, Lift = 0, Alive = false };
        /// <summary>HTML <c>ENEMY_INK</c> (적의 공격: 각진 붉은 빗금).</summary>
        static readonly FxTheme EnemyInk = new FxTheme(C(255, 216, 191), C(255, 111, 87), C(234, 58, 59), C(118, 27, 45), null, "", 0);
        static readonly HashSet<string> AddK = new HashSet<string>(StringComparer.Ordinal) { "ember", "spark", "tongue", "rune", "streak", "bolt" };

        /// <summary>파편의 수 (확인용).</summary>
        public int PartCount
        {
            get { return _parts.Count; }
        }

        /// <summary>이펙트의 수 (확인용, HTML stats().fx).</summary>
        public int FxCount
        {
            get { return _fx.Count; }
        }

        // ───── 작은 것 ─────

        double Clk(string c)
        {
            return c == "game" ? Game : Real;
        }

        static void Ec(FxEnemy e, out double x, out double y)
        {
            x = e.X;
            y = Floor - e.Lift - e.H / 2;
        }

        FxEnemy FrontEnemy()
        {
            foreach (FxEnemy e in _enemies)
                if (e.Alive) return e;
            return NoEnemy;
        }

        List<FxEnemy> RowEnemies()
        {
            var o = new List<FxEnemy>();
            foreach (FxEnemy e in _enemies)
                if (e.Alive) o.Add(e);
            return o;
        }

        static double Z(double v)
        {
            return double.IsNaN(v) ? 0 : v;
        }

        static double OrD(double v, double d)
        {
            return v != 0 && !double.IsNaN(v) ? v : d;
        }

        static double Sign(double v)
        {
            return v > 0 ? 1 : v < 0 ? -1 : v;
        }

        double FrontHeroX()
        {
            double x = -1e9;
            foreach (FxHero hh in _heroes)
                if (hh != null && hh.X > x) x = hh.X;
            return x;
        }

        /// <summary>HTML <c>PARTY_FY()</c>: 타일 판의 줄 높이의 평균.</summary>
        double PartyFy()
        {
            if (_heroes.Count == 0) return 0;
            double s = 0;
            foreach (FxHero h in _heroes) s += Z(h.Fy);
            return s / _heroes.Count;
        }

        /// <summary>HTML <c>sync(hs, es)</c>: 그릴 때마다 게임이 넘겨 준다 (자리와 크기만 쓴다).</summary>
        public void Sync(List<FxHero> heroes, List<FxEnemy> enemies)
        {
            _heroes = heroes ?? new List<FxHero>();
            _enemies = enemies ?? new List<FxEnemy>();
        }

        /// <summary>HTML <c>clearAttacks()</c> (방이 바뀜): 기본 공격의 이펙트를 지운다.</summary>
        public void ClearAttacks()
        {
            _fx.RemoveAll(f => f.Layer == "atk");
        }

        /// <summary>
        /// HTML <c>releaseBattle()</c>: 전투가 끝나 전투 시계가 멈추면 그 시계를 따르던 섬광과 파편이 그 자리에 멈춰 남지 않게 남은 시간을 실제 시계로 옮기고,
        /// 아직 휘두르던 기본 공격은 지운다.
        /// </summary>
        public void ReleaseBattle()
        {
            ClearAttacks();
            foreach (TrItem o in _tr)
                if (o.Clock == "game")
                {
                    o.T0 = Real - (Game - o.T0);
                    o.Clock = "real";
                }
            foreach (Part p in _parts)
                if (p.Clock == "game") p.Clock = "real";
        }

        /// <summary>HTML <c>casting()</c>: 스킬의 이펙트가 한창인가 (등급의 빛을 0.35로 낮춘다).</summary>
        public bool Casting()
        {
            foreach (FxItem f in _fx)
                if (f.Layer == "skill" && Real - f.T0 < f.Main) return true;
            return false;
        }

        // ───── 파편 (HTML emit, stepParts, drawParts) ─────

        void Emit(double n, EmitOpt o, IRandom own = null)
        {
            IRandom random = own ?? Rand;
            for (int k = 0; k < n; k++)
            {
                if (_parts.Count >= _cfg.LimitParts) _parts.RemoveAt(0);
                double a = Z(o.A0) + (double.IsNaN(o.Spread) ? random.Next() * TAU : (random.Next() - 0.5) * o.Spread), v = OrD(o.V, 120) * (0.35 + random.Next() * 0.9);
                _parts.Add(new Part
                {
                    X = o.X + (random.Next() - 0.5) * Z(OrD(o.Jx, 0)), Y = o.Y + (random.Next() - 0.5) * Z(OrD(o.Jy, 0)), Vx = JsMath.Cos(a) * v, Vy = JsMath.Sin(a) * v, G = OrD(o.G, 0),
                    Drag = double.IsNaN(o.Drag) ? 1.6 : o.Drag, Life = OrD(o.Life, 0.5) * (0.6 + random.Next() * 0.7), Age = 0, Size = OrD(o.Size, 3) * (0.6 + random.Next() * 0.8),
                    Th = o.Th, Col = o.Col, Kind = string.IsNullOrEmpty(o.Kind) ? "ember" : o.Kind, Rot = random.Next() * TAU, Vr = (random.Next() - 0.5) * 12, Wob = random.Next() * TAU,
                    Clock = string.IsNullOrEmpty(o.Clock) ? _eventClock : o.Clock,
                });
            }
            if (_parts.Count > Peak) Peak = _parts.Count;
        }

        void StepParts(double dtR, double dtG)
        {
            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                Part p = _parts[i];
                double dt = p.Clock == "game" ? dtG : dtR;
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    _parts.RemoveAt(i);
                    continue;
                }
                double d = JsMath.Exp(-p.Drag * dt);
                p.Vx *= d;
                p.Vy = p.Vy * d + p.G * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Rot += p.Vr * dt;
                if (p.Kind == "ember" || p.Kind == "leaf" || p.Kind == "bubble" || p.Kind == "tongue") p.X += JsMath.Sin(p.Age * 7 + p.Wob) * 18 * dt;
                if ((p.Kind == "rock" || p.Kind == "shard") && p.Y > Floor + 2 && p.Vy > 0)
                {
                    p.Y = Floor + 2;
                    p.Vy *= -0.35;
                    p.Vx *= 0.6;
                }
            }
        }

        /// <summary>작은 파편 그림의 이름 (HTML fragmentSprite(kind, th): 64 × 64, 가운데로 옮기고 1.8배, fragmentInk의 면과 선).</summary>
        public static string FragName(string kind, FxTheme th)
        {
            return "frag:" + kind + ":" + string.Join(",", th.Deep) + ";" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Core);
        }

        /// <summary>불티 그림의 이름 (HTML drawEmber의 emberSprites: 48 × 48에 lighter로 glowSpr(mid) 0.85와 가운데 18 × 18의 glowSpr(core)).</summary>
        public static string EmberName(FxTheme th)
        {
            return "ember:" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Core);
        }

        /// <summary>빛기둥 그림의 이름 (HTML pillarSpr(c): 32 × 128, 가로로 가운데가 밝고 아래가 밝다).</summary>
        public static string PillarName(int[] c)
        {
            return "pillar:" + c[0] + "," + c[1] + "," + c[2];
        }

        /// <summary>돔 그림의 이름 (HTML dome의 domeSprites: 256 × 128, 아래 가운데에서 반지름 128의 원형 그라데이션).</summary>
        public static string DomeName(FxTheme th)
        {
            return "dome:" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Core);
        }

        void DrawParts(string pass)
        {
            CanvasRec c = _ctx;
            foreach (Part p in _parts)
            {
                bool isAdd = AddK.Contains(p.Kind);
                if ((pass == "add") != isAdd) continue;
                double f = 1 - p.Age / p.Life;
                FxTheme th = p.Th;
                switch (p.Kind)
                {
                    case "rock":
                    case "shard":
                    case "rune":
                    case "straw":
                    {
                        double span = p.Size * (p.Kind == "straw" ? 4.9 : 3.3);
                        c.Save();
                        c.Translate(p.X, p.Y);
                        c.Rotate(p.Rot);
                        c.GlobalAlpha = JsMath.Min(1, f * (p.Kind == "rune" ? 1 : 2));
                        c.DrawImage(FragName(p.Kind, th), -span, -span, span * 2, span * 2);
                        c.Restore();
                        break;
                    }
                    case "ember":
                    {
                        double r = p.Size * 2.8 * (.45 + .55 * f);
                        c.GlobalAlpha = f;
                        c.DrawImage(EmberName(th), p.X - r, p.Y - r, r * 2, r * 2);
                        c.GlobalAlpha = 1;
                        break;
                    }
                    case "spark":
                        c.StrokeStyle = Rgba(th.Hot, f);
                        c.LineWidth = JsMath.Max(0.8, p.Size * 0.55 * f);
                        c.Set("lineCap", "round");
                        c.BeginPath();
                        c.MoveTo(p.X - p.Vx * 0.04, p.Y - p.Vy * 0.04);
                        c.LineTo(p.X, p.Y);
                        c.Stroke();
                        break;
                    case "tongue":
                    {
                        double L = p.Size * 5 * f + 2;
                        Teardrop(p.X, p.Y, p.X + JsMath.Sin(p.Age * 11 + p.Wob) * L * 0.35, p.Y - L, p.Size * 1.1 * f + 0.5, th, f);
                        Glow(p.X, p.Y, p.Size * 1.8, th.Hot, 0.5 * f);
                        break;
                    }
                    case "streak":
                        c.StrokeStyle = Rgba(th.Hot, 0.8 * f);
                        c.LineWidth = 1.4;
                        c.Set("lineCap", "round");
                        c.BeginPath();
                        c.MoveTo(p.X - p.Size * 5, p.Y);
                        c.LineTo(p.X + p.Size * 2, p.Y);
                        c.Stroke();
                        break;
                    case "smoke":
                    {
                        double r = p.Size * (1.6 + 2.6 * (1 - f));
                        c.GlobalAlpha = 0.42 * f;
                        c.DrawImage(GlowName(p.Col ?? th.Mid), p.X - r, p.Y - r, r * 2, r * 2);
                        c.GlobalAlpha = 1;
                        break;
                    }
                    case "leaf":
                        c.Save();
                        c.Translate(p.X, p.Y);
                        c.Rotate(p.Rot);
                        c.GlobalAlpha = JsMath.Min(1, f * 2);
                        c.FillStyle = Rgba(th.Mid, 1);
                        c.BeginPath();
                        c.Ellipse(0, 0, p.Size * 1.7, p.Size * 0.75, 0, 0, TAU);
                        c.Fill();
                        c.StrokeStyle = Rgba(th.Core, 0.9);
                        c.LineWidth = 0.9;
                        c.BeginPath();
                        c.MoveTo(-p.Size * 1.5, 0);
                        c.LineTo(p.Size * 1.5, 0);
                        c.Stroke();
                        c.Restore();
                        break;
                    case "note":
                        c.Save();
                        c.Translate(p.X, p.Y);
                        c.Rotate(JsMath.Sin(p.Age * 6 + p.Wob) * 0.3);
                        c.GlobalAlpha = JsMath.Min(1, f * 2);
                        c.FillStyle = Rgba(th.Hot, 1);
                        c.BeginPath();
                        c.Ellipse(0, 0, p.Size * 0.9, p.Size * 0.65, -0.4, 0, TAU);
                        c.Fill();
                        c.FillRect(p.Size * 0.6, -p.Size * 2.6, 1.4, p.Size * 2.6);
                        c.FillRect(p.Size * 0.6, -p.Size * 2.6, p.Size * 1.2, 1.4);
                        c.Restore();
                        break;
                    case "petal":
                        c.Save();
                        c.Translate(p.X, p.Y);
                        c.Rotate(p.Rot);
                        c.GlobalAlpha = JsMath.Min(1, f * 2);
                        c.FillStyle = Rgba(th.Mid, 1);
                        c.BeginPath();
                        c.MoveTo(0, -p.Size * 1.4);
                        c.QuadraticCurveTo(p.Size * 1.1, 0, 0, p.Size * 1.4);
                        c.QuadraticCurveTo(-p.Size * 1.1, 0, 0, -p.Size * 1.4);
                        c.Fill();
                        c.FillStyle = Rgba(th.Core, 0.8);
                        c.FillRect(-0.6, -p.Size, 1.2, p.Size);
                        c.Restore();
                        break;
                    case "bolt":
                    {
                        c.StrokeStyle = Rgba(th.Hot, f);
                        c.LineWidth = 1.6;
                        c.BeginPath();
                        double s0 = p.Size * 2;
                        c.MoveTo(p.X, p.Y - s0);
                        c.LineTo(p.X + s0 * 0.4, p.Y - s0 * 0.2);
                        c.LineTo(p.X - s0 * 0.2, p.Y + s0 * 0.1);
                        c.LineTo(p.X + s0 * 0.3, p.Y + s0);
                        c.Stroke();
                        Glow(p.X, p.Y, p.Size * 2, th.Mid, 0.4 * f);
                        break;
                    }
                    case "bubble":
                        c.GlobalAlpha = JsMath.Min(1, f * 2);
                        c.StrokeStyle = Rgba(th.Hot, 1);
                        c.LineWidth = 1.3;
                        c.BeginPath();
                        c.Arc(p.X, p.Y, p.Size * (1.2 + 0.5 * (1 - f)), 0, TAU);
                        c.Stroke();
                        c.FillStyle = Rgba(th.Core, 0.9);
                        c.FillRect(p.X - p.Size * 0.5, p.Y - p.Size * 0.6, 1.5, 1.5);
                        c.GlobalAlpha = 1;
                        break;
                }
            }
        }

        // ───── 잠깐 나왔다 사라지는 것 (HTML tr, drawTr) ─────

        void Tr(TrItem o)
        {
            o.T0 = Clk(o.Clock ?? "real") + Z(o.Delay);
            _tr.Add(o);
        }

        void DrawTr(bool under, bool attackPass)
        {
            for (int k = _tr.Count - 1; k >= 0; k--)
            {
                if (k >= _tr.Count) continue;
                TrItem o = _tr[k];
                double t = Clk(o.Clock ?? "real") - o.T0;
                if (t < 0) continue;
                if (t >= o.Dur)
                {
                    if (!under) _tr.RemoveAt(k);
                    continue;
                }
                if ((o.Type == "pool" || o.Type == "supportPillar") != under || (o.Clock == "game") != attackPass) continue;
                double p = t / o.Dur;
                FxTheme th = o.Th;
                switch (o.Type)
                {
                    case "flash":
                    {
                        double gk = EaseOut(JsMath.Min(1, p * 3)), r = o.R * (0.5 + 0.7 * gk), a = 1 - p;
                        Glow(o.X, o.Y, JsMath.Min(attackPass ? 22 : double.PositiveInfinity, r * 1.7), th.Mid, 0.39 * a);
                        if (o.R >= 24)
                            for (int j = 0; j < 8; j++)
                            {
                                double an = o.Seed + j * TAU / 8 + JsMath.Sin(o.Seed * 5 + j) * 0.25, L = o.R * (1.0 + 0.9 * Math.Abs(JsMath.Sin(o.Seed * 3 + j * 2.1))) * gk;
                                Teardrop(o.X + JsMath.Cos(an) * r * 0.2, o.Y + JsMath.Sin(an) * r * 0.2, o.X + JsMath.Cos(an) * L, o.Y + JsMath.Sin(an) * L - L * 0.12, o.R * 0.13, th, a * 0.69);
                            }
                        Starburst(o.X, o.Y, r * 0.8, 9, th, a * 0.88, o.Seed);
                        Glow(o.X, o.Y, r * 0.31, th.Core, a * 0.84);
                        break;
                    }
                    case "ring":
                    {
                        double rx = o.R0 + (o.R1 - o.R0) * EaseOut(p), ry = rx * 0.26, lw = 6 * (1 - p) + 1;
                        Ring(o.X, o.Y, rx, ry, lw * 1.8, th.Mid, 0.5 * (1 - p));
                        Ring(o.X, o.Y, rx, ry, lw * 0.6, th.Core, 1 - p);
                        break;
                    }
                    case "guard":
                    {
                        // 아군 방패 막 (스킬 아트 16차 4번). Hh = HTML의 o.hgt
                        double open = EaseOut(JsMath.Min(1, t / 0.12)), a = t < 0.3 ? 1 : JsMath.Max(0, 1 - (t - 0.3) / 0.2);
                        GuardShell(o.X, Floor + PartyFy(), o.Hh, th, a, open, o.W);
                        break;
                    }
                    case "supportPillar":
                    {
                        double h = o.Hh * EaseOut(JsMath.Min(1, t / .10));
                        Pillar(o.X, Floor + PartyFy() + 2, o.W, h, th, .47 * (1 - p * p));
                        break;
                    }
                    case "dome":
                    {
                        double rx = o.Rx * (0.5 + 0.5 * EaseOut(p)), a = JsMath.Pow(1 - p, 1.2);
                        Dome(o.X, o.Y, rx, rx * 0.8, th, a);
                        Ring(o.X, o.Y, rx, rx * 0.2, 2, th.Hot, 0.6 * a);
                        break;
                    }
                    case "pillar":
                    {
                        double h = JsMath.Min(262, o.Hh) * EaseOut(JsMath.Min(1, t / 0.07)), w = o.W * (1 - 0.5 * p);
                        Pillar(o.X, Floor + 4, w * 1.7, h, th, 1 - p * p);
                        Glow(o.X, Floor, o.W * 1.6, th.Hot, 0.7 * (1 - p), 0.35);
                        break;
                    }
                    case "cloud":
                    {
                        double a = JsMath.Pow(1 - p, 1.3), gk = 0.6 + 0.6 * EaseOut(p);
                        for (int j = 0; j < 6; j++)
                        {
                            double an = o.Seed + j * 1.05, d = o.R * 0.5 * gk;
                            Glow(o.X + JsMath.Cos(an) * d, o.Y + JsMath.Sin(an) * d * 0.6 - p * 14, o.R * (0.55 + 0.12 * (j % 3)) * gk, j % 2 != 0 ? th.Mid : th.Deep, 0.55 * a);
                        }
                        Glow(o.X, o.Y - p * 10, o.R * 0.6 * gk, th.Hot, 0.6 * a);
                        break;
                    }
                    case "pool":
                        Glow(o.X, Floor + 3, o.R, th.Mid, 0.55 * (1 - p), 0.22);
                        Glow(o.X, Floor + 3, o.R * 0.5, th.Hot, 0.5 * (1 - p), 0.22);
                        break;
                }
            }
        }

        // ───── 이펙트 (HTML makeFx, runFx) ─────

        FxItem MakeFx(FxItem o, params KeyValuePair<double, Action>[] ev)
        {
            o.T0 = Clk(o.Clock);
            foreach (var e in ev) o.Ev.Add(new FxEv { T = e.Key, Fn = e.Value });
            _fx.Add(o);
            return o;
        }

        void RunFx(Func<FxItem, bool> layerTest, bool under)
        {
            for (int k = _fx.Count - 1; k >= 0; k--)
            {
                if (k >= _fx.Count) continue;
                FxItem f = _fx[k];
                if (!layerTest(f)) continue;
                double t = Clk(f.Clock) - f.T0;
                if (!under)
                {
                    foreach (FxEv e in f.Ev)
                        if (!e.Done && t >= e.T)
                        {
                            e.Done = true;
                            _eventClock = f.Clock ?? "real";
                            try { e.Fn(); }
                            finally { _eventClock = "real"; }
                        }
                    if (t >= f.Dur)
                    {
                        _fx.RemoveAt(k);
                        continue;
                    }
                }
                Action<double> fn = under ? f.Under : f.Draw;
                if (fn != null && t < f.Dur && t >= 0)
                {
                    _ctx.Save();
                    fn(JsMath.Max(0, t));
                    _ctx.Restore();
                }
            }
        }

        // ───── 장면에 그리기 (HTML sceneTransform, drawBack, drawFront) ─────

        /// <summary>HTML <c>sceneTransform(c)</c>: 스킬의 흔들림(난수 둘)과 당겨 보기 (장면의 겹에만. 위쪽 정보는 움직이지 않는다).</summary>
        public void SceneTransform(CanvasRec c)
        {
            SceneDx = SceneDy = 0;
            SceneZoom = 1;
            if (Real < ShakeUntil)
            {
                SceneDx = (Rand.Next() - 0.5) * 2 * ShakeAmp;
                SceneDy = (Rand.Next() - 0.5) * 2 * ShakeAmp;
                c.Translate(SceneDx, SceneDy);
            }
            if (Real < ZoomUntil)
            {
                double z = 1 + 0.035 * ((ZoomUntil - Real) / 0.16);
                SceneZoom = z;
                c.Translate(W / 2, Floor - 40);
                c.Scale(z, z);
                c.Translate(-W / 2, -(Floor - 40));
            }
        }

        /// <summary>이번 프레임의 sceneTransform: 옮김(판 좌표)과 (W/2, FLOOR − 40)을 가운데로 한 배율. 스프라이트도 같이 옮긴다.</summary>
        public double SceneDx, SceneDy, SceneZoom = 1;

        /// <summary>HTML <c>drawBack(c)</c>: 어둡게 하는 막과 화면 번짐(스킬), 바닥 이펙트. 캐릭터를 그리기 전 (스프라이트 뒤의 층).</summary>
        public void DrawBack(CanvasRec c)
        {
            _ctx = c;
            double dim = 0;
            var tints = new List<KeyValuePair<FxTheme, double>>();
            foreach (FxItem f in _fx)
            {
                if (f.Layer != "skill") continue;
                double t = Real - f.T0;
                if (t >= f.Main) continue;
                double q = 1 - t / f.Main;
                if (f.Dim != 0 && !double.IsNaN(f.Dim)) dim = JsMath.Max(dim, f.Dim * JsMath.Min(1, q * 2.5));
                if (f.Tint != 0 && !double.IsNaN(f.Tint)) tints.Add(new KeyValuePair<FxTheme, double>(f.Th, f.Tint * Math.Sqrt(q)));
            }
            if (dim != 0 && !double.IsNaN(dim))
            {
                c.FillStyle = "rgba(8,4,16," + JsNum.ToFixed(dim, 3) + ")";
                c.FillRect(-10, HudH, W + 20, H);
            }
            if (tints.Count > 0)
                Add(() =>
                {
                    foreach (var tt in tints)
                    {
                        c.FillStyle = Rgba(tt.Key.Mid, tt.Value * 0.3);
                        c.FillRect(-10, HudH, W + 20, H);
                        Glow(300, Floor - 60, 300, tt.Key.Mid, tt.Value * 1.3);
                    }
                });
            Add(() => DrawTr(true, false));
            RunFx(f => f.Layer == "skill", true);
        }

        /// <summary>HTML <c>drawFront(c)</c>: 공격 이펙트, 공격의 섬광(전투 시계), 스킬의 이펙트, 섬광, 파편 (스프라이트 앞의 층).</summary>
        public void DrawFront(CanvasRec c)
        {
            _ctx = c;
            RunFx(f => f.Layer == "atk", false);
            Add(() => DrawTr(false, true));
            RunFx(f => f.Layer == "skill" || f.Layer == "mark", false);
            Add(() => DrawTr(false, false));
            DrawParts("norm");
            Add(() => DrawParts("add"));
        }

        // ───── 기본 공격과 적의 공격 (HTML attack, enemyAttack) ─────

        /// <summary>
        /// HTML <c>attack(h, A, t0, crit)</c>: 기본 공격의 이펙트 (전투 시계). 공격 동작을 시작할 때(onWindup, t0 = h.windB) 부른다.
        /// 맞거나(근접) 손을 떠나는(원거리) 때 hit까지는 맨 앞의 적을 따르고 그 뒤로는 그 적에 묶는다. 묶인 적이 화면에서 사라지면 이펙트도 끝난다.
        /// </summary>
        public void Attack(FxHero h, FxAtk A, double t0, bool crit)
        {
            FxTheme th = A.Th;
            double seed = Rand.Next() * 9, HIT = A.Hit, hitAt = HIT + Z(OrD(A.Tv, 0)), D = hitAt + 0.24;
            Func<double[]> from = () => new[] { h.X + (A.From != null ? A.From[0] : 24), Floor + Z(OrD(h.Fy, 0)) + (A.From != null ? A.From[1] : -56) };
            var tgt = new TargetRef();
            Func<FxEnemy> locked = () =>
            {
                if (tgt.V == null) return null;
                foreach (FxEnemy m in _enemies)
                    if (ReferenceEquals(m.Ref, tgt.V)) return m.Shown == false ? null : m;
                return null;
            };
            Action lockOn = () =>
            {
                if (tgt.V != null) return;
                FxEnemy e = FrontEnemy();
                if (e.Alive) tgt.V = e.Ref;
            };
            Action land = () =>
            {
                FxEnemy e = locked();
                if (e == null) return;
                double tox, toy;
                Ec(e, out tox, out toy);
                double ex = e.X - e.W / 2 + 6;
                foreach (FxEnemy m in A.Aoe ? RowEnemies() : new List<FxEnemy> { e })
                {
                    double mx, my;
                    Ec(m, out mx, out my);
                    Emit(crit ? 6 : 4, new EmitOpt { X = mx - (A.Type == "melee" ? m.W * 0.3 : 0), Y = my, Th = th, Kind = "spark", V = 170, Life = 0.22, Size = 2, Clock = "game" });
                    Emit(2, new EmitOpt { X = mx, Y = my, Th = th, Kind = th.Motif, V = 90, G = th.Pg, Life = 0.45, Size = 2.6, Clock = "game" });
                }
                Tr(new TrItem { Type = "flash", X = A.Type == "melee" ? ex + 4 : tox, Y = toy, R = crit ? 20 : 13, Th = th, Dur = 0.16, Clock = "game", Seed = seed });
                if (A.Base == "flask") Emit(4, new EmitOpt { X = tox, Y = toy, Th = th, Kind = "smoke", V = 40, G = -30, Life = 0.4, Size = 6, Clock = "game" });
                if (A.Base == "pouch")
                {
                    Emit(6, new EmitOpt { X = tox, Y = toy, Th = th, Kind = "smoke", Col = th.Hot, V = 60, G = -20, Life = 0.45, Size = 5, Clock = "game" });
                    Emit(3, new EmitOpt { X = tox, Y = toy, Th = th, Kind = "leaf", V = 80, G = -40, Life = 0.5, Size = 2.4, Clock = "game" });
                }
                if (A.Base == "smash") Emit(4, new EmitOpt { X = ex + 6, Y = Floor - 4, Th = th, Kind = "rock", A0 = -Math.PI / 2, Spread = 1.6, V = 200, G = th.Pg, Life = 0.5, Size = 2.6, Clock = "game" });
            };
            FxItem f = null;
            f = MakeFx(new FxItem { Clock = "game", Layer = "atk", Dur = D, Draw = t => AttackDraw(t, h, A, f, th, seed, HIT, hitAt, D, from, tgt, locked, lockOn) },
                new KeyValuePair<double, Action>(HIT, lockOn), new KeyValuePair<double, Action>(hitAt, land));
            f.T0 = t0;
        }

        void AttackDraw(double t, FxHero h, FxAtk A, FxItem f, FxTheme th, double seed, double HIT, double hitAt, double D, Func<double[]> from, TargetRef tgt, Func<FxEnemy> locked, Action lockOn)
        {
            FxEnemy e;
            if (t < HIT)
            {
                e = FrontEnemy();
                if (!e.Alive) return;
                tgt.V = e.Ref;
            }
            else
            {
                lockOn();
                e = locked();
                if (e == null)
                {
                    f.Dur = 0;
                    return;
                }
            }
            CanvasRec c = _ctx;
            double tox, toy;
            Ec(e, out tox, out toy);
            double ex = e.X - e.W / 2 + 6;
            double[] p0 = from();
            double fx0 = p0[0], fy0 = p0[1];
            bool fly = t >= HIT && t < hitAt;
            double q = fly ? (t - HIT) / A.Tv : 0;
            FxEnemy target = e;
            Add(() =>
            {
                if (A.Type == "ranged" && !A.Sprite && t > HIT - 0.1 && t < HIT) Glow(fx0, fy0, 6 + 40 * (t - HIT + 0.1), th.Hot, 0.8);
                if (A.Type == "ranged" && A.Base != "smite" && fly)
                {
                    double dx = tox - fx0, dy = toy - fy0, arc = A.Base == "pouch" || A.Base == "flask" ? OrD(A.Arc, 46) : 0;
                    AttackDetail(A.Id, A, th, fx0 + dx * q, fy0 + dy * q - JsMath.Sin(q * Math.PI) * arc, JsMath.Atan2(dy - Math.PI * arc * JsMath.Cos(q * Math.PI), dx), 0.83, true);
                }
                else if (t >= hitAt)
                {
                    double qq = (t - hitAt) / (D - hitAt);
                    AttackDetail(A.Id, A, th, A.Type == "melee" ? ex + 4 : tox, toy, -0.31, JsMath.Pow(1 - qq, 2) * 0.86, false);
                }
                if (!A.TrailOff)
                    switch (A.Base)
                    {
                        case "slash":
                            ArcFx(ex + 4, toy - 4, 26, -2.0, 2.7, 15, th, t - (HIT - 0.06), 0.06, seed);
                            break;
                        case "thrust":
                            if (t > HIT - 0.05)
                            {
                                double tt = t - (HIT - 0.05), k = JsMath.Min(1, tt / 0.05), al = tt < 0.05 ? 1 : JsMath.Max(0, 1 - (tt - 0.05) / 0.16), y = toy - 6;
                                double sx = JsMath.Max(h.X + 30, JsMath.Min(FrontHeroX() + 24, ex - 50));
                                Streak(sx, y, sx + (ex + 10 - sx) * k, y, 6, th, al);
                                Streak(sx + 10, y, sx + 10 + (ex - sx - 10) * k, y - 5, 2.5, th, al * 0.6);
                                Glow(ex + 6, y, 14, th.Core, al * (tt > 0.05 ? 0.9 : 0));
                            }
                            break;
                        case "prong":
                            if (t > HIT - 0.05)
                            {
                                double tt = t - (HIT - 0.05), k = JsMath.Min(1, tt / 0.05), al = tt < 0.05 ? 1 : JsMath.Max(0, 1 - (tt - 0.05) / 0.16);
                                for (int j = -1; j <= 1; j++) Streak(ex - 46 + 10 * k, toy + j * 6, ex - 46 + 54 * k, toy + j * 6, j != 0 ? 3 : 4.5, th, al);
                            }
                            break;
                        case "smash":
                            if (t > HIT - 0.07 && t < HIT + 0.08)
                            {
                                double k = JsMath.Min(1, (t - HIT + 0.07) / 0.07);
                                Streak(ex + 6, toy - 60, ex + 6, toy - 60 + 74 * k, 10, th, 1 - JsMath.Max(0, (t - HIT) / 0.08));
                            }
                            if (t > HIT)
                            {
                                double p = (t - HIT) / 0.24;
                                Ring(ex + 6, Floor - 2, 10 + 22 * p, 3 + 4 * p, 2, th.Hot, 1 - p);
                            }
                            break;
                        case "hit":
                            if (t >= HIT)
                            {
                                double p = (t - HIT) / 0.24;
                                Glow(ex + 4, toy, 10 + 10 * p, th.Hot, 0.8 * (1 - p));
                            }
                            break;
                        case "arrow":
                        case "bolt":
                            if (fly)
                            {
                                double x = fx0 + (tox - fx0) * q, y = fy0 + (toy - fy0) * q;
                                Streak(x - 34, y - (toy - fy0) * 0.1, x, y, 4, th, 1);
                                Glow(x, y, 8, th.Core, 1);
                            }
                            else if (t >= hitAt)
                            {
                                double k = (t - hitAt) / (D - hitAt);
                                Streak(tox - 14, toy, tox + 14 * (1 - k), toy, 3, th, 1 - k);
                                Streak(tox, toy + 12, tox, toy - 12 * (1 - k), 3, th, 1 - k);
                            }
                            break;
                        case "orb":
                            if (fly)
                            {
                                double x = fx0 + (tox - fx0) * q, y = fy0 + (toy - fy0) * q;
                                for (int j = 1; j < 4; j++) Glow(x - j * 9, y - j * 2, 9 - j * 2, th.Mid, 0.5 - j * 0.1);
                                Glow(x, y, 12, th.Mid, 1);
                                Glow(x, y, 5, th.Core, 1);
                            }
                            else if (t >= hitAt)
                            {
                                double k = (t - hitAt) / (D - hitAt);
                                foreach (FxEnemy m in A.Aoe ? RowEnemies() : new List<FxEnemy> { target })
                                {
                                    double mx, my;
                                    Ec(m, out mx, out my);
                                    RuneRing(mx, my, 6 + 14 * k, th.Hot, th.Mid, th.Core, 1 - k, t * 8, 1);
                                }
                            }
                            break;
                        case "twin":
                        {
                            double pre = OrD(A.Pre, 0.10), a1 = t - (pre - 0.05), a2 = t - (HIT - 0.05);
                            ArcFx(ex + 2, toy - 2, 22, -1.7, 2.3, 11, th, a1, 0.05, seed);
                            ArcFx(ex + 6, toy - 6, 26, 1.7, -2.4, 13, th, a2, 0.05, seed + 3);
                            break;
                        }
                        case "great":
                            ArcFx(ex + 10, toy - 8, 40, -2.3, 3.0, 22, th, t - (HIT - 0.07), 0.07, seed);
                            break;
                        case "lance":
                            if (t > HIT - 0.05)
                            {
                                double tt = t - (HIT - 0.05), k = JsMath.Min(1, tt / 0.05), al = tt < 0.05 ? 1 : JsMath.Max(0, 1 - (tt - 0.05) / 0.18), y = toy - 6;
                                double sx = JsMath.Max(h.X + 30, JsMath.Min(FrontHeroX() + 24, ex - 50)), x1 = sx + (ex + 14 - sx) * k;
                                Streak(sx, y, x1, y, 7, th, al);
                                for (int j = 0; j < 4; j++)
                                {
                                    double bx = sx + 12 + j * 22;
                                    if (bx < x1)
                                    {
                                        c.StrokeStyle = Rgba(th.Hot, al);
                                        c.LineWidth = 1.5;
                                        c.BeginPath();
                                        c.MoveTo(bx, y - 10);
                                        c.LineTo(bx + 6, y - 2);
                                        c.LineTo(bx + 1, y + 2);
                                        c.LineTo(bx + 8, y + 11);
                                        c.Stroke();
                                    }
                                }
                            }
                            break;
                        case "sound":
                            if (t >= HIT && t < hitAt + 0.12)
                            {
                                double k0 = JsMath.Min(1, (t - HIT) / A.Tv);
                                for (int j = 0; j < 3; j++)
                                {
                                    double qq = k0 - j * 0.18;
                                    if (qq <= 0 || qq > 1) continue;
                                    double x = fx0 + (tox - fx0) * qq, y = fy0 + (toy - fy0) * qq;
                                    c.StrokeStyle = Rgba(j != 0 ? th.Mid : th.Hot, 1 - qq * 0.5);
                                    c.LineWidth = 2.5 - j * 0.5;
                                    c.BeginPath();
                                    c.Arc(x - 8, y, 10 + j * 3, -0.9, 0.9);
                                    c.Stroke();
                                }
                            }
                            break;
                        case "smite":
                            if (t >= HIT - 0.06 && t < D)
                            {
                                double k = JsMath.Min(1, (t - HIT + 0.06) / 0.1), al = t < hitAt + 0.05 ? 1 : JsMath.Max(0, 1 - (t - hitAt - 0.05) / 0.15);
                                Pillar(tox, Floor + 2, 22, 160 * k, th, al);
                                Glow(fx0, fy0, 14, th.Core, t < HIT ? 1 : 0.5 * al);
                            }
                            break;
                        case "pouch":
                        case "flask":
                            if (fly)
                            {
                                double x = fx0 + (tox - fx0) * q, y = fy0 + (toy - fy0) * q - JsMath.Sin(q * Math.PI) * OrD(A.Arc, 46);
                                Glow(x, y, 9, th.Hot, 0.9);
                                Glow(x - 6, y + 3, 6, th.Mid, 0.5);
                            }
                            else if (t >= hitAt)
                            {
                                double k = (t - hitAt) / (D - hitAt);
                                Glow(tox, toy, 16 + 16 * k, th.Mid, 0.8 * (1 - k));
                            }
                            break;
                    }
            });
            if (A.TrailOff && A.Base == "smash" && t > HIT)
            {
                double pp = (t - HIT) / 0.24;
                Add(() => Ring(ex + 6, Floor - 2, 10 + 22 * pp, 3 + 4 * pp, 2, th.Hot, 1 - pp));
            }
            if ((A.Base == "pouch" || A.Base == "flask") && fly)
            {
                double x = fx0 + (tox - fx0) * q, y = fy0 + (toy - fy0) * q - JsMath.Sin(q * Math.PI) * OrD(A.Arc, 46);
                if (A.Base == "flask") Flask(x, y, q * 9, th, 1.0);
                else
                {
                    c.Save();
                    c.Translate(x, y);
                    c.Rotate(q * 7);
                    c.FillStyle = "#8a6a3a";
                    c.StrokeStyle = "#1b1226";
                    c.LineWidth = 1.5;
                    c.BeginPath();
                    c.Ellipse(0, 1, 6, 5, 0, 0, TAU);
                    c.Fill();
                    c.Stroke();
                    c.FillStyle = Rgba(th.Mid, 1);
                    c.FillRect(-2, -6, 4, 3);
                    c.Restore();
                }
            }
        }

        /// <summary>HTML <c>enemyAttack(h)</c>: 적의 공격 (각진 붉은 빗금, 전투 시계 0.22초).</summary>
        public void EnemyAttack(FxHero h)
        {
            MakeFx(new FxItem
            {
                Clock = "game", Layer = "atk", Dur = 0.22,
                Draw = t =>
                {
                    CanvasRec c = _ctx;
                    double p = t / 0.22, x = h.X + 6, y = Floor + Z(OrD(h.Fy, 0)) - 50;
                    int g = c.CreateLinearGradient(x - 18, y - 15, x + 18, y + 15);
                    c.AddColorStop(g, 0, Rgba(EnemyInk.Deep, 1));
                    c.AddColorStop(g, 0.51, Rgba(EnemyInk.Mid, 1));
                    c.AddColorStop(g, 1, Rgba(EnemyInk.Hot, 1));
                    c.Save();
                    for (int k = 0; k < 3; k++)
                    {
                        double dx = (k - 1) * 8, dy = (k - 1) * 6;
                        Brush(x + dx - 11, y + dy + 8, x + dx - 1, y + dy - 2, x + dx + 11, y + dy - 8, 2.8 * (1 - p * 0.5), EnemyInk, 1 - p);
                    }
                    c.GlobalAlpha = 1 - p;
                    c.FillGradient(g);
                    foreach (int sign in new[] { -1, 1 })
                    {
                        double xx = x + sign * (12 + p * 8), yy = y + sign * (12 + p * 5);
                        c.BeginPath();
                        c.MoveTo(xx - 3, yy - 2);
                        c.LineTo(xx + 2, yy - 3);
                        c.LineTo(xx + 3, yy + 2);
                        c.LineTo(xx - 2, yy + 3);
                        c.ClosePath();
                        c.Fill();
                        c.StrokeStyle = Rgba(EnemyInk.Core, 0.7);
                        c.LineWidth = 0.65;
                        c.Stroke();
                    }
                    c.Restore();
                },
            });
        }

        // ───── 그리는 조각 (HTML 시안에서 옮긴 것) ─────

        void Ring(double x, double y, double rx, double ry, double lw, int[] col, double a)
        {
            if (a <= 0.01) return;
            CanvasRec c = _ctx;
            c.StrokeStyle = Rgba(col, a);
            c.LineWidth = lw;
            c.BeginPath();
            c.Ellipse(x, y, rx, ry, 0, 0, TAU);
            c.Stroke();
        }

        void Starburst(double x, double y, double r, int n, FxTheme th, double a, double seed)
        {
            CanvasRec c = _ctx;
            c.BeginPath();
            for (int k = 0; k < n * 2; k++)
            {
                double an = ((double)k / (n * 2)) * TAU + seed, q = k % 2 != 0 ? r * 0.26 : r * (0.55 + 0.45 * Math.Abs(JsMath.Sin(seed * 7 + k * 3.1)));
                c.LineTo(x + JsMath.Cos(an) * q, y + JsMath.Sin(an) * q);
            }
            c.ClosePath();
            int g = c.CreateRadialGradient(x, y, 0, x, y, r);
            c.AddColorStop(g, 0, Rgba(th.Core, a));
            c.AddColorStop(g, 0.22, Rgba(th.Hot, a * 0.95));
            c.AddColorStop(g, 0.6, Rgba(th.Mid, a * 0.6));
            c.AddColorStop(g, 1, Rgba(th.Deep, 0));
            c.FillGradient(g);
            c.Fill();
        }

        void Pillar(double x, double yb, double w, double h, FxTheme th, double a)
        {
            if (a <= 0.01 || h <= 1) return;
            CanvasRec c = _ctx;
            double a1 = JsMath.Min(1, a);
            c.GlobalAlpha = a1;
            c.DrawImage(PillarName(th.Mid), x - w / 2, yb - h, w, h);
            c.GlobalAlpha = a1 * 0.75;
            c.DrawImage(PillarName(th.Hot), x - w * 0.26, yb - h * 0.9, w * 0.52, h * 0.9);
            c.GlobalAlpha = a1 * 0.55;
            c.DrawImage(PillarName(th.Core), x - w * 0.09, yb - h * 0.72, w * 0.18, h * 0.72);
            c.GlobalAlpha = 1;
        }

        void Dome(double x, double y, double rx, double ry, FxTheme th, double a)
        {
            if (a <= .01 || rx <= 0 || ry <= 0) return;
            CanvasRec c = _ctx;
            c.Save();
            c.GlobalAlpha = a;
            c.DrawImage(DomeName(th), x - rx, y - ry, rx * 2, ry);
            c.Restore();
        }

        void Flask(double x, double y, double rot, FxTheme th, double s)
        {
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(rot);
            c.Scale(s, s);
            c.LineWidth = 1.5;
            c.StrokeStyle = "#1b1226";
            c.FillStyle = "#f4ecff";
            c.FillRect(-2.5, -11, 5, 6);
            c.StrokeRect(-2.5, -11, 5, 6);
            c.FillStyle = Rgba(th.Mid, 1);
            c.BeginPath();
            c.Arc(0, 1, 6.5, 0, TAU);
            c.Fill();
            c.Stroke();
            c.FillStyle = Rgba(th.Core, 0.9);
            c.BeginPath();
            c.Arc(-2, -1.5, 2, 0, TAU);
            c.Fill();
            c.Restore();
        }

        /// <summary>HTML <c>teardrop(x0, y0, x1, y1, bw, th, a)</c>: 물방울 모양의 혀. (x0, y0)이 뿌리.</summary>
        void Teardrop(double x0, double y0, double x1, double y1, double bw, FxTheme th, double a)
        {
            CanvasRec c = _ctx;
            double dx = x1 - x0, dy = y1 - y0, L = OrD(JsMath.Hypot(dx, dy), 1), nx = -dy / L, ny = dx / L;
            double curl = JsMath.Min(L * 0.32, bw * 2.6);
            int g = c.CreateLinearGradient(x0, y0, x1, y1);
            c.AddColorStop(g, 0, Rgba(th.Hot, a));
            c.AddColorStop(g, 0.28, Rgba(th.Core, a * 0.79));
            c.AddColorStop(g, 0.6, Rgba(th.Mid, a * 0.74));
            c.AddColorStop(g, 1, Rgba(th.Deep, 0));
            c.FillGradient(g);
            c.BeginPath();
            c.MoveTo(x0 + nx * bw, y0 + ny * bw);
            c.BezierCurveTo(x0 + dx * 0.32 + nx * bw, y0 + dy * 0.32 + ny * bw, x1 - dx * 0.22 - nx * curl, y1 - dy * 0.22 - ny * curl, x1, y1);
            c.BezierCurveTo(x1 - dx * 0.48 - nx * curl, y1 - dy * 0.48 - ny * curl, x0 + dx * 0.18 - nx * bw * 1.3, y0 + dy * 0.18 - ny * bw * 1.3, x0 - nx * bw, y0 - ny * bw);
            c.ClosePath();
            c.Fill();
        }

        /// <summary>HTML <c>crescent(...)</c>: 초승달 몸통. len의 부호가 휘두르는 방향이다. 가장자리가 불규칙하게 일렁인다.</summary>
        void Crescent(double cx, double cy, double R, double ah, double len, double w, FxTheme th, double al, double seed, double time)
        {
            CanvasRec c = _ctx;
            const int N = 24;
            var outer = new List<double[]>();
            var inner = new List<double[]>();
            for (int i = 0; i <= N; i++)
            {
                double u = (double)i / N, a = ah - len * (1 - u), prof = JsMath.Pow(JsMath.Sin(Math.PI * JsMath.Min(1, u * 1.08)), 0.7) * (0.25 + 0.75 * u);
                double fl = 1 + 0.22 * JsMath.Sin(u * 19 + time * 26 + seed) + 0.12 * JsMath.Sin(u * 41 - time * 33 + seed * 2);
                double tooth = JsMath.Pow(0.5 + 0.5 * JsMath.Sin(u * 67 + seed), 3);
                double ro = R + w * (0.24 + 0.16 * tooth) * prof * fl;
                double ri = R - w * 0.65 * prof * (1 + 0.12 * JsMath.Sin(u * 32 - seed));
                outer.Add(new[] { cx + JsMath.Cos(a) * ro, cy + JsMath.Sin(a) * ro });
                inner.Add(new[] { cx + JsMath.Cos(a) * ri, cy + JsMath.Sin(a) * ri });
            }
            int g = c.CreateRadialGradient(cx, cy, JsMath.Max(1, R - w * 0.75), cx, cy, R + w * 0.35);
            c.AddColorStop(g, 0, Rgba(th.Deep, 0));
            c.AddColorStop(g, 0.29, Rgba(th.Deep, 0.88 * al));
            c.AddColorStop(g, 0.51, Rgba(th.Mid, 0.94 * al));
            c.AddColorStop(g, 0.65, Rgba(th.Hot, 0.96 * al));
            c.AddColorStop(g, 0.72, Rgba(th.Core, al));
            c.AddColorStop(g, 0.79, Rgba(th.Hot, 0.72 * al));
            c.AddColorStop(g, 0.91, Rgba(th.Mid, 0.28 * al));
            c.AddColorStop(g, 1, Rgba(th.Deep, 0));
            c.BeginPath();
            foreach (double[] pt in outer) c.LineTo(pt[0], pt[1]);
            for (int i = N; i >= 0; i--) c.LineTo(inner[i][0], inner[i][1]);
            c.ClosePath();
            c.Save();
            c.Set("globalCompositeOperation", "source-over");
            c.FillStyle = Rgba(th.Deep, 0.50 * al);
            c.Fill();
            c.Restore();
            c.FillGradient(g);
            c.Fill();
            c.Set("lineCap", "round");
            for (int strand = 0; strand < 3; strand++)
            {
                c.BeginPath();
                int first = 5 + strand * 3, last = 23 - strand * 2;
                for (int i = first; i <= last; i++)
                {
                    double u = (double)i / N, a = ah - len * (1 - u);
                    double r = R - strand * w * 0.10 + w * 0.035 * JsMath.Sin(u * 24 + seed + strand);
                    c.LineTo(cx + JsMath.Cos(a) * r, cy + JsMath.Sin(a) * r);
                }
                c.StrokeStyle = Rgba(strand != 0 ? th.Hot : th.Core, al * (strand != 0 ? 0.50 : 0.92));
                c.LineWidth = JsMath.Max(0.7, w * (strand != 0 ? 0.023 : 0.042));
                c.Stroke();
            }
        }

        void Tongues(double cx, double cy, double R, double ah, double len, double w, FxTheme th, double al, double seed, double time, double n)
        {
            for (int k = 0; k < n; k++)
            {
                double u = (k + 0.5) / n, a = ah - len * (1 - u), ph = seed + k * 1.7, L = w * (0.4 + 0.6 * Math.Abs(JsMath.Sin(time * 9 + ph))) * (0.4 + 0.6 * u), da = a - Sign(len) * 0.9;
                double bx = cx + JsMath.Cos(a) * (R + w * 0.12), by = cy + JsMath.Sin(a) * (R + w * 0.12);
                Teardrop(bx, by, bx + JsMath.Cos(da) * L, by + JsMath.Sin(da) * L - L * 0.25, w * 0.17, th, al * (0.45 + 0.55 * u));
            }
        }

        void FlameFilaments(double cx, double cy, double r, double head, double len, double w, FxTheme th, double alpha, double seed, double time)
        {
            CanvasRec c = _ctx;
            for (int band = 0; band < 3; band++)
            {
                double start = 0.15 + band * 0.20, span = 0.32 - band * 0.04;
                c.BeginPath();
                for (int j = 0; j <= 12; j++)
                {
                    double v = j / 12.0, u = start + v * span, angle = head - len * (1 - u);
                    double drift = JsMath.Sin(u * 42 + seed - time * 28) * 0.05;
                    double radius = r + w * (0.20 + band * 0.07 + 0.25 * JsMath.Sin(v * Math.PI) + drift);
                    c.LineTo(cx + JsMath.Cos(angle) * radius, cy + JsMath.Sin(angle) * radius);
                }
                c.StrokeStyle = Rgba(th.Deep, alpha * 0.68);
                c.LineWidth = 3.3;
                c.Stroke();
                c.StrokeStyle = Rgba(band == 1 ? th.Hot : th.Mid, alpha * 0.61);
                c.LineWidth = 1;
                c.Stroke();
            }
        }

        /// <summary>HTML <c>arcFx(...)</c>: 휘두르는 호 하나. T초 동안 휘두르고 0.38초 동안 꼬리가 따라오며 사라진다.</summary>
        void ArcFx(double cx, double cy, double R, double a0, double sweep, double w, FxTheme th, double t, double T, double seed, double alpha = double.NaN)
        {
            if (t < 0) return;
            double k = JsMath.Min(1, t / T), e = EaseOut(k), ah = a0 + sweep * e, sg = Sign(sweep);
            double len = Math.Abs(sweep) * e * 0.92, al = double.IsNaN(alpha) ? 1 : alpha;
            if (t > T)
            {
                double q = JsMath.Min(1, (t - T) / 0.38);
                len *= 1 - q * 0.7;
                al *= JsMath.Pow(1 - q, 0.8);
            }
            if (al <= 0.01 || len <= 0.03) return;
            for (int j = 0; j <= 7; j++)
            {
                double a = ah - sg * len * j / 7;
                Glow(cx + JsMath.Cos(a) * R, cy + JsMath.Sin(a) * R, w * (1.15 - 0.08 * j), th.Mid, 0.2 * al * (1 - j / 9.0));
            }
            Crescent(cx, cy, R, ah, sg * len, w, th, al, seed, t);
            if (w >= 24 && (ReferenceEquals(th, TH["flame"]) || ReferenceEquals(th, TH["eclipse"]))) FlameFilaments(cx, cy, R, ah, sg * len, w, th, al, seed, t);
            Tongues(cx, cy, R, ah, sg * len, w, th, al, seed, t, JsMath.Max(4, JsMath.Round(len * 4)));
            Glow(cx + JsMath.Cos(ah) * R, cy + JsMath.Sin(ah) * R, w * 0.8, th.Core, al * (t < T ? 1 : 0.4));
        }

        /// <summary>HTML <c>brush(...)</c>: 굵기가 달라지는 곡선 한 획. 베지어 중심선을 따라 외곽·주색·심을 채운다.</summary>
        void Brush(double ax, double ay, double bx, double by, double cx, double cy, double width, FxTheme th, double alpha)
        {
            BrushOn(_ctx, ax, ay, bx, by, cx, cy, width, th, alpha);
        }

        /// <summary>HTML <c>brush(..., ink)</c>: 다른 캔버스(미리 그려 두는 그림)에 그린다.</summary>
        static void BrushOn(CanvasRec c, double ax, double ay, double bx, double by, double cx, double cy, double width, FxTheme th, double alpha)
        {
            if (alpha <= .01 || width <= 0) return;
            var edges = new List<double[]>();
            for (int i = 0; i <= 9; i++)
            {
                double t = i / 9.0, u = 1 - t, x = u * u * ax + 2 * u * t * bx + t * t * cx, y = u * u * ay + 2 * u * t * by + t * t * cy;
                double dx = u * (bx - ax) + t * (cx - bx), dy = u * (by - ay) + t * (cy - by);
                double w = width * JsMath.Pow(JsMath.Sin(Math.PI * t), .72) / OrD(JsMath.Hypot(dx, dy), 1);
                edges.Add(new[] { x, y, -dy * w, dx * w });
            }
            var layers = new[] { new { f = 1.0, c = th.Deep, o = .82 }, new { f = .62, c = th.Mid, o = .84 }, new { f = .28, c = th.Hot, o = .88 }, new { f = .09, c = th.Core, o = .9 } };
            foreach (var L in layers)
            {
                c.BeginPath();
                foreach (double[] e in edges) c.LineTo(e[0] + e[2] * L.f, e[1] + e[3] * L.f);
                for (int i = edges.Count - 1; i >= 0; i--)
                {
                    double[] e = edges[i];
                    c.LineTo(e[0] - e[2] * L.f, e[1] - e[3] * L.f);
                }
                c.ClosePath();
                c.FillStyle = Rgba(L.c, alpha * L.o);
                c.Fill();
            }
        }

        void AttackDetail(string id, FxAtk A, FxTheme th, double x, double y, double angle, double alpha, bool travel)
        {
            if (alpha <= 0.01) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(angle);
            if (travel && A.Base == "arrow")
            {
                Streak(-20, 0, 0, 0, 3, th, alpha);
                c.BeginPath();
                c.MoveTo(-6, -3.5);
                c.LineTo(1, 0);
                c.LineTo(-6, 3.5);
                c.StrokeStyle = Rgba(th.Hot, alpha);
                c.LineWidth = 1.15;
                c.Stroke();
            }
            else
            {
                double r = travel ? 9 : 16;
                Ring(0, 0, r, r * 0.59, 2.2, th.Deep, alpha * 0.65);
                Ring(0, 0, r, r * 0.59, 0.85, th.Hot, alpha * 0.70);
                DrawMotif(id, th, 0, 0, r, alpha, 0);
            }
            c.Restore();
        }
    }
}
