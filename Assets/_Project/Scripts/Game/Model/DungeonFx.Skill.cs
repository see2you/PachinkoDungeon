using System;
using System.Collections.Generic;
using PD.Core;
using PD.Data;

namespace PD.Game
{
    /// <summary>스킬의 이펙트를 부를 때 넘기는 것 (HTML <c>Fx.playSkill(q)</c>의 q = meta(h) + big: i, grade, id, role, color, ranged, big).</summary>
    public sealed class FxSkillQ
    {
        public int I;
        public double Grade;
        public string Id = "", Role = "", Color;
        public bool Ranged, Big = true;
    }

    /// <summary>
    /// U4-d3b2: 스킬과 큰 스킬의 이펙트 (HTML fx.js <c>playSkill</c>, <c>skillAccent</c>, <c>impact</c>, <c>shake</c>, <c>zoomPunch</c>, 잠깐 나오는 것을 만드는 flash·ringFx·domeFx·pillarFx·pool·cloudFx,
    /// 스킬의 그리는 조각과 FX). 실제 시계로 나온다 (배속과 상관없이 제 길이: K-15). 넷을 넘으면 가장 오래된 것을 바로 지운다.
    /// 이 파일: 틀과 역할의 FX 셋(crossfire 공격, bulwark 방어, grove 지원: 작은 스킬과 hero·rian·sena의 큰 스킬). 고유 큰 스킬 18은 DungeonFx.Skill2.cs.
    /// </summary>
    public sealed partial class DungeonFx
    {
        /// <summary>FX 하나에 넘기는 것 (HTML o: i, grade, th, P, sc, n, L, c, tgt, big).</summary>
        sealed class SkillO
        {
            public int I;
            public double Grade, Sc, N, L, Cx, Cy;
            public FxTheme Th;
            public FxGrade3 P;
            public FxEnemy Tgt;
            public bool Big;
        }

        /// <summary>FX가 돌려주는 것 (HTML { ev, draw, under }).</summary>
        sealed class SkillParts
        {
            public readonly List<KeyValuePair<double, Action>> Ev = new List<KeyValuePair<double, Action>>();
            public Action<double> Draw, Under;

            public void At(double t, Action fn)
            {
                Ev.Add(new KeyValuePair<double, Action>(t, fn));
            }
        }

        /// <summary>JS의 Math.imul 선형 합동 난수 (flameSmoke: 화면만 쓰는 파편이 다른 난수열을 쓰지 않게).</summary>
        sealed class ImulRandom : IRandom
        {
            double _seed;

            public ImulRandom(double seed)
            {
                _seed = seed;
            }

            public double Next()
            {
                int prod = unchecked(1664525 * JsNum.ToInt32(_seed));
                _seed = JsNum.ToUint32(prod + 1013904223.0);
                return _seed / 4294967296.0;
            }
        }

        const double PartyX = 104;
        static readonly Dictionary<string, string> RoleFx = new Dictionary<string, string>(StringComparer.Ordinal) { { "attack", "crossfire" }, { "guard", "bulwark" }, { "support", "grove" } };
        Dictionary<string, Func<SkillO, SkillParts>> _fxOf;

        /// <summary>HTML <c>FX</c>: 이름 → 만드는 함수 (fx_theme의 s3 21종과 역할의 FX 셋. 쓰지 않는 crescent·bash 등 8은 옮기지 않았다).</summary>
        Dictionary<string, Func<SkillO, SkillParts>> FxOf
        {
            get
            {
                if (_fxOf == null)
                    _fxOf = new Dictionary<string, Func<SkillO, SkillParts>>(StringComparer.Ordinal)
                    {
                        { "crossfire", Crossfire }, { "bulwark", Bulwark }, { "grove", Grove },
                        { "rain", Rain }, { "sigil", Sigil }, { "chain", Chain }, { "quake", Quake }, { "reap", Reap }, { "sanctum", Sanctum },
                        { "bladestorm", Bladestorm }, { "anthem", Anthem }, { "heavenlight", Heavenlight }, { "starfall", Starfall }, { "icewall", Icewall },
                        { "eclipse", Eclipse }, { "fireflies", Fireflies }, { "timberfall", Timberfall }, { "anvil", Anvil }, { "volley", Volley },
                        { "stormlance", Stormlance }, { "petalbell", Petalbell },
                    };
                return _fxOf;
            }
        }

        /// <summary>그 이름의 FX를 옮겼는가 (확인용).</summary>
        public bool HasFx(string name)
        {
            return FxOf.ContainsKey(name);
        }

        FxGrade3 GradeP(bool big, double grade)
        {
            Dictionary<int, FxGrade3> g = big ? _cfg.G3 : _cfg.G1;
            FxGrade3 p;
            if (grade == Math.Floor(grade) && g.TryGetValue((int)grade, out p) && p != null) return p;
            g.TryGetValue(1, out p);
            return p;
        }

        /// <summary>
        /// HTML <c>playSkill(q)</c>: 큰 스킬이면 그 캐릭터의 고유 FX(fx_theme.s3), 아니면 역할의 FX. 스킬 위에 속성 문양과 등급 수만큼의 고리(skillAccent).
        /// 스킬 이펙트가 넷 이상이면 가장 오래된 것을 'retiredSkill'로 바꿔 그리지 않고 0.1초 안에 끝낸다.
        /// </summary>
        public void PlaySkill(FxSkillQ q)
        {
            FxHero h = q.I >= 0 && q.I < _heroes.Count ? _heroes[q.I] : null;
            if (h == null) return;
            FxTheme th = Theme(q.Id, q.Color, q.Ranged);
            bool big = q.Big;
            FxGrade3 P = GradeP(big, q.Grade);
            string s3, name;
            if (big && _cfg.S3Of.TryGetValue(q.Id, out s3) && !string.IsNullOrEmpty(s3) && FxOf.ContainsKey(s3)) name = s3;
            else if (!RoleFx.TryGetValue(q.Role ?? "", out name)) name = "crossfire";
            var o = new SkillO { I = q.I, Grade = q.Grade, Th = th, P = P, Sc = P.Sc * (big ? _cfg.BigMult : 1), N = P.Parts, L = P.L, Cx = h.X, Cy = Floor + Z(OrD(h.Fy, 0)) - 46, Tgt = FrontEnemy(), Big = big };
            SkillParts f = FxOf[name](o);
            var live = _fx.FindAll(x => x.Layer == "skill");
            if (live.Count >= _cfg.LimitSkillFx)
            {
                FxItem old = live[0];
                old.Layer = "retiredSkill";
                old.Draw = old.Under = null;
                old.Dur = JsMath.Min(old.Dur, Real - old.T0 + 0.1);
            }
            string id = q.Id;
            MakeFx(new FxItem
            {
                Clock = "real", Layer = "skill", Dur = P.Dur + 0.45, Main = P.Dur, Th = th, Tint = P.Tint, Dim = P.Dim,
                Draw = t =>
                {
                    SkillAccent(id, o, t);
                    f.Draw?.Invoke(t);
                },
                Under = f.Under,
            }, f.Ev.ToArray());
        }

        /// <summary>HTML <c>skillAccent(id, o, t)</c>: 스킬 위에 속성 문양이 떠오르고 등급 수만큼 고리가 돈다.</summary>
        void SkillAccent(string id, SkillO o, double t)
        {
            if (!SkillMotif.ContainsKey(id) || t >= o.P.Dur) return;
            CanvasRec c = _ctx;
            double p = t / o.P.Dur, rise = EaseOut(JsMath.Min(1, p * 4));
            double alpha = rise * (1 - p) * 0.84;
            bool support = id == "sena" || id == "lia" || (id == "mira" && !o.Big) || (id == "pip" && o.Big);
            double tx, ty;
            if (support) { tx = o.Cx; ty = o.Cy; }
            else Ec(o.Tgt, out tx, out ty);
            double x = support || !o.Big ? tx : RX;
            double y = ty - (o.Big ? 74 : 40);
            double radius = (o.Big ? 44 : 33) * o.Sc * (0.68 + 0.32 * rise);
            double rot = p * 0.65;
            Add(() =>
            {
                Glow(x, y, radius * 1.8, o.Th.Deep, alpha * 0.58);
                DrawMotif(id, o.Th, x, y, radius, alpha, 0);
                for (int band = 1; band < o.Grade; band++)
                {
                    double r = radius * (0.73 + band * 0.16), angle = rot - band * 1.84;
                    c.BeginPath();
                    c.Ellipse(x, y, r * 1.47, r * 0.62, -0.29, angle, angle + 0.62 + band * 0.12);
                    c.StrokeStyle = Rgba(o.Th.Mid, alpha * 0.37);
                    c.LineWidth = 4;
                    c.Stroke();
                    c.StrokeStyle = Rgba(band > 2 ? o.Th.Core : o.Th.Hot, alpha * 0.69);
                    c.LineWidth = 0.9;
                    c.Stroke();
                    if (band >= 3)
                    {
                        double px = x + JsMath.Cos(angle + 0.6) * r * 1.35;
                        double py = y + JsMath.Sin(angle + 0.6) * r * 0.62;
                        DrawMotif(id, o.Th, px, py, 7 + band, alpha * 0.66, -rot);
                    }
                }
            });
        }

        // ───── 흔들림, 당겨 보기, 공통 충격 ─────

        void Shake(double amp, double sec)
        {
            if (amp == 0 || double.IsNaN(amp)) return;
            if (amp >= ShakeAmp || Real > ShakeUntil)
            {
                ShakeAmp = amp;
                ShakeUntil = Real + sec;
            }
        }

        void ZoomPunch()
        {
            ZoomUntil = Real + 0.16;
        }

        /// <summary>HTML <c>impact(x, y, o, k)</c>: 공통 충격 (불티, 불똥, 속성 파편, 흔들림).</summary>
        void Impact(double x, double y, SkillO o, double k)
        {
            k = OrD(k, 1);
            FxTheme th = o.Th;
            double n = JsMath.Round(o.N * k);
            Emit(JsMath.Round(n * 0.42), new EmitOpt { X = x, Y = y, Th = th, Kind = "ember", V = 150 * o.Sc, G = th.Pg < 0 ? th.Pg * 0.5 : -30, Life = 0.8, Size = 3.2, Drag = 1.8 });
            Emit(JsMath.Round(n * 0.33), new EmitOpt { X = x, Y = y, Th = th, Kind = "spark", V = 340 * o.Sc, Life = 0.32, Size = 2.6, Drag = 3 });
            Emit(JsMath.Round(n * 0.25), new EmitOpt { X = x, Y = y, Th = th, Kind = th.Motif, V = 160 * o.Sc, G = th.Pg, Life = 0.9, Size = 3.8, Drag = 1.2 });
            Shake(o.P.ShakePx * JsMath.Min(1, k + 0.3), o.P.ShakeSec);
        }

        // ───── 잠깐 나오는 것을 만든다 (HTML flash, ringFx, domeFx, pillarFx, pool, cloudFx) ─────

        void Flash(double x, double y, double r, FxTheme th, double delay = double.NaN, string clock = null)
        {
            Tr(new TrItem { Type = "flash", X = x, Y = y, R = r, Th = th, Dur = 0.24, Delay = delay, Clock = clock, Seed = Rand.Next() * 9 });
        }

        void RingFx(double x, double y, double r0, double r1, FxTheme th, double delay = double.NaN, double dur = double.NaN)
        {
            Tr(new TrItem { Type = "ring", X = x, Y = y, R0 = r0, R1 = r1, Th = th, Dur = OrD(dur, 0.4), Delay = delay });
        }

        void DomeFx(double x, double y, double rx, FxTheme th, double delay = double.NaN)
        {
            Tr(new TrItem { Type = "dome", X = x, Y = y, Rx = rx, Th = th, Dur = 0.42, Delay = delay });
        }

        void PillarFx(double x, double w, double h, FxTheme th, double delay = double.NaN)
        {
            Tr(new TrItem { Type = "pillar", X = x, W = w, Hh = h, Th = th, Dur = 0.5, Delay = delay });
        }

        void Pool(double x, double r, FxTheme th, double delay = double.NaN)
        {
            Tr(new TrItem { Type = "pool", X = x, R = r, Th = th, Dur = 0.7, Delay = delay });
        }

        void CloudFx(double x, double y, double r, FxTheme th, double delay = double.NaN)
        {
            Tr(new TrItem { Type = "cloud", X = x, Y = y, R = r, Th = th, Dur = 0.6, Delay = delay, Seed = Rand.Next() * 9 });
        }

        // ───── 스킬의 그리는 조각 (HTML 시안에서 옮긴 것) ─────

        static double SkillFade(double t, double start, double end)
        {
            return t < start || t >= end ? 0 : JsMath.Min(1, (t - start) * 35) * (1 - (t - start) / (end - start));
        }

        /// <summary>HTML <c>flameSmoke(x, y, o)</c>: 불꽃의 연기 (난수는 Math.imul 선형 합동, 씨앗 = round(S.real × 1000 + x × 11 + y)).</summary>
        void FlameSmoke(double x, double y, SkillO o)
        {
            var random = new ImulRandom(JsMath.Round(Real * 1000 + x * 11 + y));
            Emit(JsMath.Round(o.N * 0.16), new EmitOpt { X = x, Y = y, Jx = 42, Jy = 16, Th = o.Th, Col = o.Th.Deep, Kind = "smoke", A0 = -Math.PI / 2, Spread = 1.8, V = 62, G = -30, Life = 0.9, Size = 13, Drag = 1.4 }, random);
        }

        /// <summary>문양 고리 그림의 이름 (HTML sealInk의 sealSprites: 256 × 256, 붓 두 획 × count를 돌려 가며).</summary>
        public static string SealName(double count, FxTheme th)
        {
            return "seal:" + JsNum.ToString(count) + ":" + string.Join(",", th.Deep) + ";" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Core);
        }

        /// <summary>방패 판 그림의 이름 (HTML shieldPlate(th): 320 × 320, 판금과 광택).</summary>
        public static string PlateName(FxTheme th)
        {
            return "plate:" + string.Join(",", th.Deep) + ";" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Core);
        }

        void SealInk(double x, double y, double r, double flat, double count, double rot, FxTheme th, double a)
        {
            if (a <= .01 || r < 2) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Scale(1, flat);
            c.Rotate(rot);
            c.GlobalAlpha = a;
            double radius = r * 128 / 118;
            c.DrawImage(SealName(count, th), -radius, -radius, radius * 2, radius * 2);
            c.Restore();
        }

        void LeafInk(double x, double y, double r, double angle, FxTheme th, double a)
        {
            if (a <= .01 || r < 1) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(angle);
            Brush(-r, 0, 0, -r * .65, r, -r * .28, r * .31, th, a);
            Brush(-r * .68, -r * .11, 0, -r * .43, r * .68, -r * .24, r * .075, th, a * .88);
            c.Restore();
        }

        void Shield(double x, double y, double r, FxTheme th, double a, double crack)
        {
            if (a <= .01 || r < 1) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Set("globalCompositeOperation", "source-over");
            c.GlobalAlpha = a;
            c.DrawImage(PlateName(th), x - r * 160 / 118, y - r * 148 / 118, r * 320 / 118, r * 320 / 118);
            c.Restore();
            Add(() =>
            {
                Glow(x, y - r * .23, r * .91, th.Mid, a * .34);
                if (crack > .01)
                {
                    c.Save();
                    c.Translate(x, y);
                    c.Scale(r, r);
                    c.BeginPath();
                    c.MoveTo(.66, -.50); c.LineTo(.43, -.34); c.LineTo(.51, -.16); c.LineTo(.23, -.04); c.LineTo(.37, .16); c.LineTo(.10, .32);
                    c.MoveTo(.50, -.15); c.LineTo(.61, .01); c.LineTo(.50, .22);
                    c.MoveTo(.24, -.05); c.LineTo(.07, -.11); c.LineTo(-.11, .04);
                    c.StrokeStyle = Rgba(th.Mid, a * crack * .78);
                    c.LineWidth = .077;
                    c.Stroke();
                    c.StrokeStyle = Rgba(th.Core, a * crack * .92);
                    c.LineWidth = .018;
                    c.Stroke();
                    c.Restore();
                }
            });
        }

        void ShieldFoot(double x, double r, FxTheme th, double a)
        {
            if (a <= .01 || r < 1) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Set("globalCompositeOperation", "source-over");
            Glow(x, Floor + 2, r * 1.18, th.Deep, a * .63, .19);
            c.Restore();
            Glow(x, Floor, r * .73, th.Mid, a * .65, .16);
            Brush(x - r, Floor + 1, x, Floor + 12, x + r, Floor + 1, 2.4, th, a * .8);
        }

        /// <summary>HTML <c>fissure(...)</c>: 바닥을 가르는 빛나는 균열.</summary>
        void Fissure(double x0, double x1, double y, FxTheme th, double prog, double a, double seed)
        {
            if (a <= 0.01 || prog <= 0) return;
            CanvasRec c = _ctx;
            double xe = x0 + (x1 - x0) * prog;
            var pts = new List<double[]>();
            for (double x = x0; x <= xe; x += 14) pts.Add(new[] { x, y + JsMath.Sin(x * 0.31 + seed) * 3 + JsMath.Sin(x * 0.77 + seed * 2) * 2 });
            if (pts.Count < 2) return;
            foreach (var pass in new[] { new { w = 7.0, c = th.Mid, a = 0.5 }, new { w = 2.2, c = th.Core, a = 1.0 } })
            {
                c.StrokeStyle = Rgba(pass.c, pass.a * a);
                c.LineWidth = pass.w;
                c.Set("lineJoin", "round");
                c.BeginPath();
                for (int k = 0; k < pts.Count; k++)
                {
                    if (k != 0) c.LineTo(pts[k][0], pts[k][1]);
                    else c.MoveTo(pts[k][0], pts[k][1]);
                }
                c.Stroke();
            }
            for (int k = 0; k < pts.Count; k += 2) Glow(pts[k][0], pts[k][1], 16, th.Mid, 0.4 * a, 0.5);
        }

        // ───── 역할의 FX (작은 스킬, hero·rian·sena의 큰 스킬) ─────

        /// <summary>HTML <c>FX.crossfire</c>: 엇갈린 두 번의 베기와 솟구치는 불기둥.</summary>
        SkillParts Crossfire(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, cx = RX, cy = Floor - 58, R = 88 * JsMath.Min(1.3, sc), seed = Rand.Next() * 9;
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(0.10, () => { Flash(cx - 24, cy, 58 * sc, th); Impact(cx - 24, cy, o, 0.45); });
            f.At(0.26, () => { Flash(cx + 24, cy, 58 * sc, th); Impact(cx + 24, cy, o, 0.45); ZoomPunch(); });
            f.At(0.42, () =>
            {
                DomeFx(cx, Floor, 150 * JsMath.Min(1.2, sc), th);
                RingFx(cx, Floor, 40, 215, th);
                Pool(cx, 200, th);
                for (int k = 0; k < es.Count; k++) PillarFx(es[k].X, 30 * sc, 190 * sc, th, k * 0.04);
                Impact(cx, Floor - 40, o, 0.8);
                FlameSmoke(cx, Floor - 40, o);
            });
            f.Under = t =>
            {
                if (t > 0.38) Add(() => Fissure(200, 430, Floor + 3, th, JsMath.Min(1, (t - 0.38) / 0.1), JsMath.Max(0, 1 - (t - 0.55) / 0.5), seed));
            };
            f.Draw = t => Add(() =>
            {
                double left = SkillFade(t, .035, .51), right = SkillFade(t, .16, .70);
                for (int k = 0; k < 2 + o.Grade; k++)
                {
                    double shift = (k - (o.Grade + 1) / 2) * 12;
                    Brush(cx - 144, cy + 65 + shift, cx - 51, cy - 14 + shift, cx + 102, cy - 121 + shift * .5, (12 - k * .8) * sc, th, left * (.88 - k * .056));
                    Brush(cx - 108, cy - 118 + shift * .5, cx + 14, cy + 7 + shift, cx + 142, cy + 60 + shift, (13 - k * .8) * sc, th, right * (.92 - k * .06));
                }
                ArcFx(cx, cy, R, -2.6, 3.3, 56 * JsMath.Min(1.35, sc), th, t, 0.15, seed);
                ArcFx(cx, cy, R, -0.55, -3.3, 56 * JsMath.Min(1.35, sc), th, t - 0.16, 0.15, seed + 2);
                if (o.L >= 3) ArcFx(cx, cy, R * 1.3, -2.4, 3.0, 34 * sc, th, t - 0.06, 0.15, seed + 5, 0.45);
            });
            return f;
        }

        /// <summary>HTML <c>FX.bulwark</c>: 땅을 내리쳐 달리는 충격 전선, 아군에게 방패.</summary>
        SkillParts Bulwark(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, ccx = o.Cx, seed = Rand.Next() * 9;
            List<FxEnemy> es = RowEnemies();
            var f = new SkillParts();
            f.At(0.06, () =>
            {
                Flash(ccx + 24, Floor - 8, 50 * sc, th);
                RingFx(ccx + 20, Floor, 20, 300, th, 0, 0.55);
                Pool(ccx + 20, 120, th);
                Emit(JsMath.Round(o.N * 0.3), new EmitOpt { X = ccx + 24, Y = Floor - 6, Th = th, Kind = "spark", A0 = -0.5, Spread = 1.6, V = 380, Life = 0.35, Size = 2.8 });
                Shake(o.P.ShakePx, o.P.ShakeSec);
                for (int k = 0; k < _heroes.Count; k++) DomeFx(_heroes[k].X, Floor, 30, th, 0.05 + k * 0.05);   // 사건 때의 heroes
            });
            foreach (FxEnemy m in es)
            {
                FxEnemy e = m;
                f.At(0.16 + (e.X - 200) / 900, () =>
                {
                    PillarFx(e.X, 22 * sc, (120 + e.H) * sc, th);
                    Flash(e.X, Floor - e.Lift - e.H / 2, 34 * sc, th);
                    Impact(e.X, Floor - 20, o, 0.3);
                });
            }
            if (o.L >= 3)
                f.At(0.5, () =>
                {
                    RingFx(RX, Floor, 30, 200, th);
                    foreach (FxEnemy m in es) Flash(m.X, Floor - m.Lift - m.H / 2, 26 * sc, th);
                    Impact(RX, Floor - 30, o, 0.3);
                    ZoomPunch();
                });
            f.Under = t => Add(() =>
            {
                double a = JsMath.Min(1, t / .10) * JsMath.Max(0, 1 - (t - .35) / .4);
                ShieldFoot(111, 132, th, a);
                if (o.Grade >= 3) ShieldFoot(RX, 142, th, a * .46);
            });
            f.Draw = t =>
            {
                double open = EaseOut(JsMath.Min(1, t / .14)), fade = JsMath.Max(0, 1 - (JsMath.Max(0, t - .34)) / .37), a = fade * open;
                double pulse = t < .06 ? 0 : JsMath.Max(0, 1 - (t - .06) / .23), size = JsMath.Min(1.23, sc);
                int count = o.Grade >= 5 ? 5 : o.Grade >= 3 ? 4 : 3;
                for (int k = 0; k < count; k++)
                {
                    double x = 39 + k * 35, r = (54 + 7 * (k % 2) + 3 * o.Grade) * size * open;
                    Shield(x, Floor - r * .96, r, th, a * (k == count - 1 ? .95 : .53), pulse * .74);
                }
                double r2 = (62 + 4 * o.Grade) * size * open;
                Shield(ccx + 49, Floor - r2 * .97, r2, th, a * .94, pulse);
                Add(() =>
                {
                    double p = JsMath.Min(1, JsMath.Max(0, (t - .06) / .34)), x = ccx + 30 + (430 - ccx - 30) * p;
                    if (p > 0 && p < 1)
                    {
                        for (int j = 0; j < 3 + o.Grade; j++)
                        {
                            double h = (46 + j * 11 + JsMath.Sin(seed + j * 2) * 18) * size * (1 - p * .45);
                            Brush(x - j * 13 - 45, Floor + 2, x - j * 9, Floor - h * .23, x - j * 13 + 12, Floor - h, 7 * size, th, (1 - p * .5) * (.9 - j * .065));
                        }
                        Glow(x, Floor - 13, 59 * size, th.Mid, .63 * (1 - p));
                    }
                    for (int j = 0; j < o.Grade; j++)
                    {
                        double yy = Floor - 24 - j * 16;
                        Brush(29, yy + 12, 112, yy - 9, 207 + j * 12, yy + 1, 3.4, th, a * .53);
                    }
                });
            };
            return f;
        }

        /// <summary>HTML <c>FX.grove</c>: 아군 전체에 피어나는 숲의 빛.</summary>
        SkillParts Grove(SkillO o)
        {
            FxTheme th = o.Th;
            double sc = o.Sc, seed = Rand.Next() * 9, PX = 104;
            List<FxHero> hs = _heroes;
            var f = new SkillParts();
            f.At(0.08, () => { Pool(PX, 150, th); DomeFx(PX, Floor, 112 * JsMath.Min(1.15, sc), th, 0.1); });
            for (int k = 0; k < hs.Count; k++)
            {
                FxHero h = hs[k];
                f.At(0.14 + k * 0.07, () =>
                {
                    PillarFx(h.X, 32 * sc, 190 * sc, th);
                    Flash(h.X, Floor - 50, 26 * sc, th);
                    Emit(JsMath.Round(o.N / 6), new EmitOpt { X = h.X, Y = Floor - 30, Jx = 30, Jy = 60, Th = th, Kind = "leaf", A0 = -Math.PI / 2, Spread = 1.4, V = 130, G = -80, Life = 1.1, Size = 4 });
                    Emit(JsMath.Round(o.N / 8), new EmitOpt { X = h.X, Y = Floor - 20, Jx = 30, Th = th, Kind = "ember", A0 = -Math.PI / 2, Spread = 0.7, V = 110, G = -110, Life = 1.0, Size = 2.8 });
                });
            }
            f.At(0.5, () =>
            {
                RingFx(PX, Floor, 30, 170, th);
                Emit(JsMath.Round(o.N / 3), new EmitOpt { X = PX, Y = Floor - 150, Jx = 190, Jy = 60, Th = th, Kind = "leaf", A0 = Math.PI / 2, Spread = 0.9, V = 60, G = 40, Life = 1.2, Size = 4, Drag = 0.8 });
            });
            f.Under = t => Add(() =>
            {
                double a = t < 0.12 ? t / 0.12 : JsMath.Max(0, 1 - (t - 0.6) / 0.3), k = EaseOut(JsMath.Min(1, t / 0.2));
                SealInk(PX, Floor + 5, 122 * k, .33, 7 + o.Grade, seed - t * .8, th, a * .88);
                RuneRing(PX, Floor + 5, 105 * k, th.Hot, th.Mid, th.Core, a, t * 1.5 + seed, 0.3);
                RuneRing(PX, Floor + 5, 70 * k, th.Hot, th.Mid, th.Core, a * 0.7, -t * 2, 0.3);
            });
            f.Draw = t => Add(() =>
            {
                double a = JsMath.Max(0, 1 - Math.Abs(t - 0.38) / 0.4);
                for (int j = 0; j < o.Grade + 4; j++)
                {
                    double x = 23 + j * 158 / (o.Grade + 3), lean = JsMath.Sin(seed + j * 2.4) * 46, top = Floor - 82 - (j % 4) * 27 * sc;
                    Brush(x, Floor + 2, x - lean * .42, (top + Floor) * .52, x + lean, top, 7.5 * sc, th, a * .88);
                    LeafInk(x + lean, top, 14 * sc, lean * .035, th, a);
                    LeafInk(x - lean * .15, (top + Floor) * .54, 10 * sc, -lean * .041, th, a * .76);
                }
                for (int k = 0; k < 16; k++)
                {
                    double xx = 24 + ((k * 37 + seed * 50) % 170), yy = Floor - ((t * 150 + k * 23) % 170);
                    Glow(xx, yy, 5 + (k % 3) * 2, th.Hot, a * 0.8);
                }
            });
            return f;
        }

        // ───── 미리 그려 두는 그림 (FxSprites가 부른다) ─────

        /// <summary>'seal:…', 'plate:…' 그림을 HTML과 같은 그리는 코드로 만든다 (CanvasRec → SceneMesh → MeshRaster, 2 × 2 표본). 모르면 null.</summary>
        public static byte[] SpriteBitmap(string name, out int w, out int h)
        {
            w = h = 0;
            var rec = new CanvasRec();
            if (name.StartsWith("seal:", StringComparison.Ordinal))
            {
                string rest = name.Substring(5);
                int at = rest.IndexOf(':');
                if (at < 0) return null;
                double count = JsNum.Parse(rest.Substring(0, at));
                FxTheme th = ThemeOfCols(rest.Substring(at + 1));
                if (th == null || double.IsNaN(count)) return null;
                w = h = 256;
                const double unit = 118;
                rec.Translate(128, 128);
                for (int j = 0; j < count; j++)
                {
                    rec.Save();
                    rec.Rotate(j * TAU / count);
                    BrushOn(rec, unit * .55, 0, unit * .77, -unit * .34, unit, 0, unit * .037, th, 1);
                    BrushOn(rec, unit * .55, 0, unit * .77, unit * .34, unit, 0, unit * .032, th, .78);
                    rec.Restore();
                }
            }
            else if (name.StartsWith("plate:", StringComparison.Ordinal))
            {
                FxTheme th = ThemeOfCols(name.Substring(6));
                if (th == null) return null;
                w = h = 320;
                ShieldPlate(rec, th);
            }
            else if (name.StartsWith("lance:", StringComparison.Ordinal) || name.StartsWith("star:", StringComparison.Ordinal) || name.StartsWith("lens:", StringComparison.Ordinal))
            {
                int at = name.IndexOf(':');
                string kind = name.Substring(0, at);
                FxTheme th = ThemeOfCols(name.Substring(at + 1));
                if (th == null) return null;
                if (kind == "lance")
                {
                    w = 192;
                    h = 64;
                    LanceSprite(rec, th);
                }
                else if (kind == "star")
                {
                    w = h = 96;
                    StarSprite(rec, th);
                }
                else
                {
                    w = 448;
                    h = 256;
                    LensSprite(rec, th);
                }
            }
            else return null;
            var mesh = new SceneMesh { DevicePerUnit = 1 };
            mesh.Build(rec.Cmds, 0);
            return MeshRaster.Render(mesh, w, h, 2);
        }

        /// <summary>'deep;mid;hot;core' → 색 단 (dark는 없다).</summary>
        static FxTheme ThemeOfCols(string s)
        {
            string[] p = s.Split(';');
            if (p.Length != 4) return null;
            var c = new int[4][];
            for (int i = 0; i < 4; i++)
            {
                string[] q = p[i].Split(',');
                if (q.Length != 3) return null;
                c[i] = new[] { int.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture), int.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture) };
            }
            return new FxTheme(c[3], c[2], c[1], c[0], null, "", 0);
        }

        /// <summary>HTML <c>shieldPlate(th)</c>: 320 × 320, (160, 148)로 옮기고 118배, 방패꼴의 판금(그라데이션)과 법랑, 가운데 보석, 징 다섯, 윗줄의 광택.</summary>
        static void ShieldPlate(CanvasRec g, FxTheme th)
        {
            g.Translate(160, 148);
            g.Scale(118, 118);
            double[][] shell = { new[] { 0, -1.0 }, new[] { .77, -.68 }, new[] { .74, .21 }, new[] { .49, .67 }, new[] { 0, 1.0 }, new[] { -.49, .67 }, new[] { -.74, .21 }, new[] { -.77, -.68 } };
            Action<double, double, double> outline = (scale, dx, dy) =>
            {
                g.BeginPath();
                foreach (double[] p in shell) g.LineTo(p[0] * scale + dx, p[1] * scale + dy);
                g.ClosePath();
            };
            Action<string> fill = color => { g.FillStyle = color; g.Fill(); };
            outline(1, -.13, .12);
            fill(Rgba(th.Deep, 1));
            g.StrokeStyle = Rgba(th.Deep, 1);
            g.LineWidth = .08;
            g.Stroke();
            int metal = g.CreateLinearGradient(-.72, -.8, .62, .86);
            g.AddColorStop(metal, 0, Rgba(th.Core, .96));
            g.AddColorStop(metal, .25, Rgba(th.Hot, .88));
            g.AddColorStop(metal, .43, Rgba(th.Mid, .92));
            g.AddColorStop(metal, .72, Rgba(th.Deep, .98));
            g.AddColorStop(metal, 1, Rgba(th.Mid, .84));
            outline(1, 0, 0);
            g.FillGradient(metal);
            g.Fill();
            outline(.83, 0, 0);
            fill(Rgba(th.Deep, .95));
            int enamel = g.CreateLinearGradient(-.54, -.64, .26, .69);
            g.AddColorStop(enamel, 0, Rgba(th.Hot, .94));
            g.AddColorStop(enamel, .34, Rgba(th.Mid, .85));
            g.AddColorStop(enamel, .64, Rgba(th.Deep, .91));
            g.AddColorStop(enamel, 1, Rgba(th.Mid, .64));
            outline(.74, 0, 0);
            g.FillGradient(enamel);
            g.Fill();
            g.BeginPath();
            g.MoveTo(0, -.74); g.LineTo(.57, -.50); g.LineTo(.54, .15); g.LineTo(0, .74); g.ClosePath();
            fill(Rgba(th.Deep, .53));
            g.BeginPath();
            g.MoveTo(0, -.44); g.LineTo(.32, -.20); g.LineTo(.23, .18); g.LineTo(0, .42); g.LineTo(-.23, .18); g.LineTo(-.32, -.20); g.ClosePath();
            g.FillGradient(metal);
            g.Fill();
            g.StrokeStyle = Rgba(th.Hot, .96);
            g.LineWidth = .025;
            g.Stroke();
            g.BeginPath();
            g.MoveTo(-.16, -.04); g.LineTo(0, -.21); g.LineTo(.16, -.04); g.LineTo(0, .15); g.ClosePath();
            fill(Rgba(th.Core, .94));
            foreach (double[] p in new[] { new[] { -.58, -.50 }, new[] { .58, -.50 }, new[] { -.52, .26 }, new[] { .52, .26 }, new[] { 0, .80 } })
            {
                g.BeginPath();
                g.Arc(p[0], p[1], .047, 0, TAU);
                fill(Rgba(th.Deep, 1));
                g.BeginPath();
                g.Arc(p[0] - .008, p[1] - .013, .026, 0, TAU);
                fill(Rgba(th.Core, .91));
            }
            g.BeginPath();
            g.MoveTo(-.77, -.67); g.LineTo(0, -.99); g.LineTo(.76, -.67); g.LineTo(.74, .20);
            g.StrokeStyle = Rgba(th.Core, .94);
            g.LineWidth = .022;
            g.Stroke();
        }
    }
}
