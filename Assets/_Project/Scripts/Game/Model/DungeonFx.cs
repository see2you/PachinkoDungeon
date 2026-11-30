using System;
using System.Collections.Generic;
using PD.Core;
using PD.Data;

namespace PD.Game
{
    /// <summary>속성의 색 단 (HTML fx.js <c>TH</c>: core, hot, mid, deep, dark와 파편 모양, 파편의 중력).</summary>
    public sealed class FxTheme
    {
        public int[] Core, Hot, Mid, Deep, Dark;
        public string Motif;
        public double Pg;

        public FxTheme(int[] core, int[] hot, int[] mid, int[] deep, int[] dark, string motif, double pg)
        {
            Core = core; Hot = hot; Mid = mid; Deep = deep; Dark = dark; Motif = motif; Pg = pg;
        }
    }

    /// <summary>컷인을 부를 때 넘기는 것 (HTML <c>Fx.startCut(q)</c>의 q: i, grade, id, role, color, ranged, name, skill, dur, font, face).</summary>
    public sealed class CutQ
    {
        public int I;
        public int Grade;
        public string Id = "", Role = "", Color = "", Name = "", Skill = "", Font = "";
        public bool Ranged;
        public double Dur;
        /// <summary>얼굴을 그린다 (HTML q.face(ctx, x, yb, k)): 캔버스, 발의 x, 띠 아래 y, 배율.</summary>
        public Action<CanvasRec, double, double, double> Face;
    }

    /// <summary>
    /// 던전의 이펙트 (HTML js/fx.js). U4-d3a: 시계(tick·reset), 속성의 색 단(theme), 큰 스킬의 컷인(startCut·endCut·drawCut·drawCutin)과
    /// 그 그리는 조각(rgba, easeOut, add, glow, runeRing, drawMotif, streak). U4-d3b1(DungeonFx.Battle.cs): 기본 공격(attack)과 적의 공격(enemyAttack), 파편(emit·stepParts·drawParts),
    /// 잠깐 나오는 것(tr·drawTr), 흔들림·당겨 보기(sceneTransform), drawBack·drawFront, casting, releaseBattle·clearAttacks. 스킬의 이펙트(playSkill, FX 21종, skillAccent)는 U4-d3b2.
    /// 빛 알갱이(glowSpr)와 속성 문양(motifSprite)은 HTML이 미리 그려 두고 찍는 그림이라 'glow:r,g,b', 'motif:…'이라는 이름으로 적는다 (<see cref="FxSprites"/>가 같은 그림을 만든다).
    /// 확인: Tests/Golden/u4d3_fx.json (fx.js를 node로 돌린 것).
    /// </summary>
    public sealed partial class DungeonFx
    {
        public const double W = 432, H = 674, Floor = 468, HudH = 200;
        const double TAU = Math.PI * 2;

        static int[] C(int r, int g, int b) { return new[] { r, g, b }; }

        /// <summary>HTML fx.js의 TH (시안에서 옮긴 색 단, 21종의 속성).</summary>
        public static readonly Dictionary<string, FxTheme> TH = new Dictionary<string, FxTheme>(StringComparer.Ordinal)
        {
            { "flame", new FxTheme(C(255, 246, 208), C(255, 210, 74), C(255, 138, 31), C(224, 52, 26), C(90, 36, 24), "tongue", -140) },
            { "steel", new FxTheme(C(240, 248, 255), C(160, 205, 255), C(95, 150, 235), C(50, 85, 190), C(30, 44, 90), "shard", 520) },
            { "wind", new FxTheme(C(244, 255, 224), C(201, 245, 138), C(127, 212, 90), C(47, 154, 85), C(24, 70, 50), "streak", 0) },
            { "arcane", new FxTheme(C(245, 235, 255), C(205, 170, 255), C(150, 100, 255), C(85, 45, 200), C(44, 26, 96), "rune", -40) },
            { "bloom", new FxTheme(C(255, 255, 230), C(230, 255, 154), C(159, 224, 106), C(63, 174, 106), C(28, 80, 56), "leaf", -60) },
            { "alchemy", new FxTheme(C(255, 240, 250), C(255, 179, 224), C(255, 95, 176), C(176, 42, 138), C(80, 24, 70), "bubble", -90) },
            { "alchemyAlt", new FxTheme(C(240, 255, 250), C(170, 255, 235), C(95, 227, 208), C(30, 150, 140), C(20, 70, 70), "bubble", -90) },
            { "earth", new FxTheme(C(255, 243, 208), C(255, 208, 138), C(217, 154, 74), C(138, 90, 42), C(60, 40, 24), "rock", 700) },
            { "harvest", new FxTheme(C(255, 251, 224), C(255, 230, 128), C(255, 201, 58), C(217, 138, 26), C(96, 60, 16), "straw", 260) },
            { "holy", new FxTheme(C(255, 253, 240), C(255, 232, 154), C(255, 206, 74), C(200, 140, 30), C(90, 60, 16), "shard", 300) },
            { "crimson", new FxTheme(C(255, 240, 240), C(255, 154, 154), C(255, 77, 94), C(176, 30, 58), C(74, 14, 26), "streak", 0) },
            { "melody", new FxTheme(C(240, 255, 252), C(168, 245, 230), C(82, 217, 192), C(30, 154, 140), C(16, 74, 68), "note", -80) },
            { "radiance", new FxTheme(C(255, 255, 255), C(255, 246, 200), C(255, 226, 122), C(224, 168, 58), C(106, 74, 26), "rune", -50) },
            { "star", new FxTheme(C(255, 255, 255), C(221, 232, 255), C(169, 190, 255), C(94, 111, 214), C(36, 40, 96), "streak", 0) },
            { "frost", new FxTheme(C(244, 255, 255), C(198, 246, 255), C(127, 226, 245), C(42, 156, 200), C(16, 60, 84), "shard", 420) },
            { "eclipse", new FxTheme(C(255, 240, 224), C(255, 184, 106), C(216, 80, 58), C(90, 24, 70), C(26, 8, 20), "tongue", -120) },
            { "firefly", new FxTheme(C(255, 255, 232), C(240, 255, 154), C(200, 240, 90), C(122, 168, 42), C(44, 64, 20), "ember", -40) },
            { "timber", new FxTheme(C(255, 244, 224), C(240, 200, 144), C(192, 138, 78), C(122, 78, 38), C(56, 36, 20), "rock", 650) },
            { "forge", new FxTheme(C(255, 255, 255), C(255, 224, 138), C(255, 154, 42), C(208, 64, 26), C(80, 24, 12), "shard", 500) },
            { "hunt", new FxTheme(C(248, 244, 232), C(216, 208, 176), C(168, 152, 104), C(94, 80, 48), C(44, 38, 24), "streak", 0) },
            { "storm", new FxTheme(C(255, 255, 255), C(224, 232, 255), C(156, 176, 255), C(90, 90, 224), C(30, 30, 90), "bolt", 0) },
            { "sakura", new FxTheme(C(255, 248, 252), C(255, 214, 232), C(255, 160, 200), C(208, 90, 150), C(80, 30, 60), "petal", 40) },
        };

        /// <summary>HTML fx.js의 SKILL_MOTIF (캐릭터마다 속성 문양의 SVG 길, 설계 단위).</summary>
        public static readonly Dictionary<string, string> SkillMotif = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "rian", "M0 -24 L19 -14 L19 4 Q15 17 0 24 Q-15 17 -19 4 L-19 -14 Z M-11 -2 L0 8 L11 -2 M0 -15 V16" },
            { "fin", "M-28 11 Q2 -23 26 -3 Q31 7 13 12 M-22 19 Q-4 0 15 0 M-13 -4 Q2 -18 18 -15" },
            { "orvin", "M0 -25 L21 0 L0 25 L-21 0 Z M-14 -14 H14 V14 H-14 Z M0 -9 L8 0 L0 9 L-8 0 Z" },
            { "sena", "M-15 18 Q-25 -12 21 -22 Q22 14 -15 18 Z M-19 23 Q-3 0 11 -13 M-6 9 L-10 -2 M1 1 L13 -1" },
            { "rumi", "M-7 -23 H8 M-5 -23 V-8 C-32 16 -10 24 0 24 C12 24 29 13 6 -8 V-23 M-15 9 Q-6 3 0 9 T15 9 M7 -3 L15 -12" },
            { "dor", "M-24 16 L-17 -4 L-7 0 L1 -24 L12 -11 L18 -14 L25 16 Z M1 -24 L6 4 L25 16 M-17 -4 L-12 12 L6 4" },
            { "teo", "M-23 22 L13 -18 M-14 13 Q-26 1 -16 -8 Q-8 -2 -14 13 M-7 5 Q7 13 17 1 Q3 -4 -7 5 M1 -4 Q-4 -20 5 -24 Q12 -18 1 -4 M9 -12 Q23 -6 26 -17 Q16 -23 9 -12" },
            { "taon", "M-21 -14 L0 -24 L21 -14 V7 L0 24 L-21 7 Z M-4 -15 H4 V-5 H14 V3 H4 V15 H-4 V3 H-14 V-5 H-4 Z" },
            { "kiki", "M-25 17 Q-3 0 12 -24 Q15 -7 -12 13 L-18 23 Z M25 17 Q3 0 -12 -24 Q-15 -7 12 13 L18 23 Z" },
            { "pip", "M-25 -4 Q0 -12 25 -4 M-25 3 Q0 -5 25 3 M-25 10 Q0 2 25 10 M-13 13 C-25 15 -24 24 -14 21 L-10 18 V-14 L14 -20 V11 C2 11 0 21 10 20 L14 16" },
            { "mira", "M0 -26 Q3 -4 23 0 Q3 4 0 26 Q-3 4 -23 0 Q-3 -4 0 -26 Z M-19 -12 Q0 -27 19 -12 M-19 12 Q0 27 19 12" },
            { "nell", "M-23 16 L18 -18 L12 2 L18 -18 L-3 -11 M-13 -4 L-10 3 L-3 6 L-10 9 L-13 16 L-16 9 L-23 6 L-16 3 Z M8 8 L14 14 L8 20 L2 14 Z" },
            { "aila", "M0 -25 V25 M-22 -13 L22 13 M-22 13 L22 -13 M-6 -19 L0 -13 L6 -19 M-6 19 L0 13 L6 19 M-19 -3 L-12 -7 L-13 -15 M19 3 L12 7 L13 15 M-19 3 L-12 7 L-13 15 M19 -3 L12 -7 L13 -15" },
            { "mora", "M12 -22 Q-28 -24 -23 8 Q-16 36 22 13 Q-4 18 -8 1 Q-10 -14 12 -22 Z M15 -13 L22 -5 L15 3 L8 -5 Z" },
            { "lia", "M-12 -16 H12 L17 15 L0 23 L-17 15 Z M-19 -16 H19 M-11 16 V-15 M11 16 V-15 M0 -9 Q15 4 0 12 Q-8 8 0 -9 Z M-6 -17 Q-6 -28 6 -23 L6 -17" },
            { "bram", "M-21 16 L-9 -19 L7 -24 L23 -9 L11 20 L-4 25 Z M-21 16 L-4 9 L7 -24 M-4 9 L11 20 M-13 2 L-5 -13 M7 6 L12 -7" },
            { "goro", "M-26 -15 H20 L12 -5 H5 L2 8 H14 V17 H-18 V8 H-7 L-11 -5 H-18 Z M5 -22 L13 -28 M20 -19 L27 -23" },
            { "hans", "M-24 -10 L0 4 L24 -10 M-24 -1 L0 13 L24 -1 M-18 11 L0 22 L18 11 M0 -21 L7 -14 L0 -7 L-7 -14 Z" },
            { "karl", "M7 -25 L-16 4 L-2 2 L-9 26 L19 -7 L4 -4 Z M-20 -18 L-24 -9 L-16 -11 M21 12 L26 9 L21 20" },
            { "hana", "M0 1 C-18 -6 -13 -24 -4 -18 L0 -23 L4 -18 C13 -24 18 -6 0 1 C9 -14 26 -9 20 0 L25 3 L19 6 C18 19 5 15 0 1 C12 16 4 27 -3 21 L-8 24 L-8 18 C-22 16 -15 4 0 1 C-13 15 -24 10 -21 2 L-26 -2 L-20 -5 C-20 -17 -6 -14 0 1 Z" },
        };

        sealed class Cut
        {
            public CutQ Q;
            public int Grade;
            public double T0, Dur, Seed;
            public FxTheme Th;
        }

        readonly FxCfg _cfg;
        Cut _cut;
        CanvasRec _ctx;

        /// <summary>HTML <c>S.real</c>(실제 시계), <c>S.game</c>(전투 시계), <c>S.flashUntil</c>.</summary>
        public double Real, Game, FlashUntil;
        /// <summary>컷인의 띠를 그리는 층 (CanvasRec.Layer). 이름 글은 층 0.</summary>
        public int CutLayer = 2;

        public DungeonFx(FxCfg cfg)
        {
            _cfg = cfg ?? new FxCfg();
        }

        public bool Cutting
        {
            get { return _cut != null; }
        }

        // ───── 시계 ─────

        /// <summary>HTML <c>reset()</c> (새 판): 이펙트, 잠깐 나오는 것, 파편, 컷인을 비우고 흔들림·당겨 보기·번쩍임을 끈다 (흔들림의 세기와 peak는 그대로).</summary>
        public void Reset()
        {
            _fx.Clear();
            _tr.Clear();
            _parts.Clear();
            _cut = null;
            ShakeUntil = 0;
            ZoomUntil = 0;
            FlashUntil = 0;
        }

        /// <summary>HTML <c>tick(dtReal, bt, dtBattle)</c>: 실제 시계를 보내고 전투 시계를 bt로, 파편을 걷게 한다 (전투 시계를 따르는 파편은 dtBattle만큼).</summary>
        public void Tick(double dtReal, double bt, double dtBattle)
        {
            Real += dtReal;
            Game = bt;
            StepParts(dtReal, dtBattle);
        }

        // ───── 속성 ─────

        /// <summary>HTML <c>hexRgb(hex)</c> = parseInt(String(hex).replace('#', ''), 16)의 세 바이트 (첫 '#'만 뺀다. 16진이 아니면 NaN → 0).</summary>
        static int[] HexRgb(string hex)
        {
            string s = hex ?? "";
            int at = s.IndexOf('#');
            if (at >= 0) s = s.Remove(at, 1);
            s = s.TrimStart();
            double v = 0;
            int n = 0;
            foreach (char ch in s)
            {
                int d = ch >= '0' && ch <= '9' ? ch - '0' : ch >= 'a' && ch <= 'f' ? ch - 'a' + 10 : ch >= 'A' && ch <= 'F' ? ch - 'A' + 10 : -1;
                if (d < 0) break;
                v = v * 16 + d;
                n++;
            }
            int iv = n == 0 ? 0 : JsNum.ToInt32(v);
            return new[] { (iv >> 16) & 255, (iv >> 8) & 255, iv & 255 };
        }

        static int[] Mix(int[] a, int[] b, double t)
        {
            var o = new int[3];
            for (int k = 0; k < 3; k++) o[k] = (int)JsMath.Round(a[k] + (b[k] - a[k]) * t);
            return o;
        }

        /// <summary>HTML <c>themeFromColor(hex, ranged)</c>: 속성이 없는 캐릭터의 색 단을 고유색에서.</summary>
        public static FxTheme ThemeFromColor(string hex, bool ranged)
        {
            int[] c = HexRgb(string.IsNullOrEmpty(hex) ? "#ffd24a" : hex);
            return new FxTheme(Mix(c, C(255, 255, 255), 0.8), Mix(c, C(255, 255, 255), 0.4), c, Mix(c, C(40, 20, 60), 0.45), Mix(c, C(20, 12, 30), 0.78), ranged ? "streak" : "shard", ranged ? 0 : 420);
        }

        /// <summary>HTML <c>theme(id, color, ranged)</c>.</summary>
        public FxTheme Theme(string id, string color, bool ranged)
        {
            string name;
            FxTheme th;
            if (_cfg.ThemeOf.TryGetValue(id, out name) && !string.IsNullOrEmpty(name) && TH.TryGetValue(name, out th)) return th;
            return ThemeFromColor(color, ranged);
        }

        FxGrade3 G3(int g)
        {
            FxGrade3 p;
            if (_cfg.G3.TryGetValue(g, out p)) return p;
            _cfg.G3.TryGetValue(1, out p);
            return p;
        }

        // ───── 그리는 조각 ─────

        /// <summary>HTML <c>rgba(c, a)</c>: 알파를 0 ~ 1로 자르고 toFixed(3).</summary>
        public static string Rgba(int[] c, double a)
        {
            return "rgba(" + c[0] + "," + c[1] + "," + c[2] + "," + JsNum.ToFixed(JsMath.Max(0, JsMath.Min(1, a)), 3) + ")";
        }

        static double EaseOut(double x)
        {
            return 1 - JsMath.Pow(1 - x, 3);
        }

        void Add(Action fn)
        {
            _ctx.Save();
            _ctx.Set("globalCompositeOperation", "lighter");
            fn();
            _ctx.Restore();
        }

        /// <summary>빛 알갱이 그림의 이름 (HTML glowSpr(c): 64 × 64, 가운데에서 0 · 0.25 · 0.6 · 1에 알파 1 · 0.55 · 0.14 · 0).</summary>
        public static string GlowName(int[] c)
        {
            return "glow:" + c[0] + "," + c[1] + "," + c[2];
        }

        void Glow(double x, double y, double r, int[] c, double a, double sy = 0)
        {
            if (a <= 0.004 || r <= 0.5) return;
            double k = sy != 0 && !double.IsNaN(sy) ? sy : 1;
            _ctx.GlobalAlpha = JsMath.Min(1, a);
            _ctx.DrawImage(GlowName(c), x - r, y - r * k, r * 2, r * 2 * k);
            _ctx.GlobalAlpha = 1;
        }

        void RuneRing(double x, double y, double r, int[] hot, int[] mid, int[] core, double a, double rot, double flat)
        {
            if (a <= 0.01 || r <= 1) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Scale(1, flat != 0 && !double.IsNaN(flat) ? flat : 1);
            c.Rotate(rot);
            c.StrokeStyle = Rgba(hot, a);
            c.LineWidth = 2;
            c.BeginPath();
            c.Arc(0, 0, r, 0, TAU);
            c.Stroke();
            c.StrokeStyle = Rgba(mid, a * 0.85);
            c.LineWidth = 1.2;
            c.BeginPath();
            c.Arc(0, 0, r * 0.82, 0, TAU);
            c.Stroke();
            for (int k = 0; k < 12; k++)
            {
                double an = k * TAU / 12;
                c.BeginPath();
                c.MoveTo(JsMath.Cos(an) * r * 0.82, JsMath.Sin(an) * r * 0.82);
                c.LineTo(JsMath.Cos(an) * r, JsMath.Sin(an) * r);
                c.Stroke();
            }
            c.StrokeStyle = Rgba(core, a * 0.9);
            c.LineWidth = 1.4;
            foreach (double off in new[] { -Math.PI / 2, Math.PI / 2 })
            {
                c.BeginPath();
                for (int k = 0; k <= 3; k++)
                {
                    double an = k * TAU / 3 + off, px = JsMath.Cos(an) * r * 0.8, py = JsMath.Sin(an) * r * 0.8;
                    if (k != 0) c.LineTo(px, py);
                    else c.MoveTo(px, py);
                }
                c.Stroke();
            }
            c.Restore();
        }

        /// <summary>속성 문양 그림의 이름 (HTML motifSprite(id, th): 96 × 96, 가운데로 옮기고 1.45배, 굵기 8 · 4.7 · 2.5 · 0.95의 deep · mid · hot · core 선).</summary>
        public static string MotifName(string id, FxTheme th)
        {
            return "motif:" + id + ":" + string.Join(",", th.Deep) + ";" + string.Join(",", th.Mid) + ";" + string.Join(",", th.Hot) + ";" + string.Join(",", th.Core);
        }

        void DrawMotif(string id, FxTheme th, double x, double y, double radius, double alpha, double angle)
        {
            if (!SkillMotif.ContainsKey(id) || alpha <= 0.01 || radius < 1) return;
            CanvasRec c = _ctx;
            c.Save();
            c.Translate(x, y);
            c.Rotate(angle);
            c.GlobalAlpha = alpha;
            c.DrawImage(MotifName(id, th), -radius, -radius, radius * 2, radius * 2);
            c.Restore();
        }

        void Streak(double x0, double y0, double x1, double y1, double w, FxTheme th, double a)
        {
            if (a <= 0.01) return;
            CanvasRec c = _ctx;
            double dx = x1 - x0, dy = y1 - y0, L = JsMath.Hypot(dx, dy);
            if (L == 0 || double.IsNaN(L)) L = 1;
            double nx = -dy / L * w / 2, ny = dx / L * w / 2, tx = dx / L, ty = dy / L;
            int g = c.CreateLinearGradient(x0, y0, x1, y1);
            c.AddColorStop(g, 0, Rgba(th.Deep, 0));
            c.AddColorStop(g, 0.36, Rgba(th.Deep, a * 0.62));
            c.AddColorStop(g, 0.69, Rgba(th.Mid, a * 0.86));
            c.AddColorStop(g, 0.92, Rgba(th.Hot, a * 0.93));
            c.AddColorStop(g, 1, Rgba(th.Core, a));
            c.FillGradient(g);
            c.BeginPath();
            c.MoveTo(x0, y0);
            c.QuadraticCurveTo(x1 - dx * 0.31 + nx * 0.2, y1 - dy * 0.31 + ny * 0.2, x1 + nx, y1 + ny);
            c.LineTo(x1 + tx * w * 0.8, y1 + ty * w * 0.8);
            c.LineTo(x1 - nx, y1 - ny);
            c.QuadraticCurveTo(x1 - dx * 0.31 - nx * 0.2, y1 - dy * 0.31 - ny * 0.2, x0, y0);
            c.Fill();
            c.BeginPath();
            c.MoveTo(x1 - dx * 0.48, y1 - dy * 0.48);
            c.LineTo(x1 + tx * w * 0.55, y1 + ty * w * 0.55);
            c.StrokeStyle = Rgba(th.Core, a * 0.82);
            c.LineWidth = JsMath.Max(0.75, w * 0.12);
            c.Stroke();
        }

        // ───── 컷인 ─────

        /// <summary>HTML <c>startCut(q)</c>: seed는 연출의 난수.</summary>
        public void StartCut(CutQ q, IRandom rand)
        {
            _cut = new Cut { Q = q, Grade = q.Grade, T0 = Real, Dur = q.Dur, Seed = rand.Next() * 9, Th = Theme(q.Id, q.Color, q.Ranged) };
        }

        public void EndCut()
        {
            _cut = null;
        }

        /// <summary>HTML <c>drawCutin(c)</c>: 컷인과 스킬의 흰 번쩍임. 장면 위, 아래 덮개(drawOverlays) 아래에 그린다.</summary>
        public void DrawCutin(CanvasRec c)
        {
            _ctx = c;
            DrawCut();
            if (Real < FlashUntil)
            {
                c.Layer(CutLayer);
                c.FillStyle = "rgba(255,255,255," + JsNum.ToFixed(0.7 * (FlashUntil - Real) / 0.12, 3) + ")";
                c.FillRect(0, HudH, W, H - HudH);
                c.Layer(0);
            }
        }

        void Edge(double dy, int[] col, double lw, double a, double y0, double y1, double slope, double outK)
        {
            CanvasRec c = _ctx;
            c.StrokeStyle = Rgba(col, a * (1 - outK));
            c.LineWidth = lw;
            c.BeginPath();
            c.MoveTo(-4, y0 + slope + dy);
            c.LineTo(W + 4, y0 - slope + dy);
            c.Stroke();
            c.BeginPath();
            c.MoveTo(-4, y1 + slope - dy);
            c.LineTo(W + 4, y1 - slope - dy);
            c.Stroke();
        }

        /// <summary>HTML <c>drawCut()</c>: ① 어두워짐 (신화는 배경과 빛살) ② 띠 ③ 속도선 ④ 알갱이 ⑤ 얼굴 뒤 문양 ⑥ 얼굴 ⑦ 테두리 ⑧ 이름 ⑨ 퇴장.</summary>
        void DrawCut()
        {
            Cut Cc = _cut;
            if (Cc == null) return;
            CanvasRec c = _ctx;
            double t = Real - Cc.T0, D = Cc.Dur;
            int g = Cc.Grade;
            FxTheme th = Cc.Th;
            int[] gold = C(255, 214, 110), white = C(255, 255, 255);
            CutQ q = Cc.Q;
            FxGrade3 P = G3(g);
            double inK = EaseOut(JsMath.Min(1, t / 0.2)), outT = D - 0.13, outK = t > outT ? JsMath.Min(1, (t - outT) / 0.13) : 0, tm = t;
            double bh = P.Band, cy = _cfg.CutCy, slope = _cfg.CutSlope;
            c.Layer(CutLayer);
            c.Save();
            c.FillStyle = "rgba(8,5,16," + JsNum.ToFixed(0.62 * JsMath.Min(1, t / 0.08) * (1 - outK), 3) + ")";
            c.FillRect(0, HudH, W, H - HudH);
            if (g == 6)
            {
                c.Save();
                c.GlobalAlpha = (1 - outK) * JsMath.Min(1, t / 0.12);
                int bg0 = c.CreateRadialGradient(150, cy, 10, 150, cy, 430);
                c.AddColorStop(bg0, 0, Rgba(th.Mid, 0.85));
                c.AddColorStop(bg0, 0.5, Rgba(th.Deep, 0.82));
                c.AddColorStop(bg0, 1, Rgba(th.Dark, 0.95));
                c.FillGradient(bg0);
                c.FillRect(0, HudH, W, H - HudH);
                c.Set("globalCompositeOperation", "lighter");
                for (int k = 0; k < 14; k++)
                {
                    double a = k * TAU / 14 + tm * 0.35;
                    c.FillStyle = Rgba(th.Hot, 0.09 + 0.05 * (k % 2));
                    c.BeginPath();
                    c.MoveTo(150, cy);
                    c.LineTo(150 + JsMath.Cos(a) * 720, cy + JsMath.Sin(a) * 720);
                    c.LineTo(150 + JsMath.Cos(a + 0.09) * 720, cy + JsMath.Sin(a + 0.09) * 720);
                    c.Fill();
                }
                c.Restore();
            }
            double open = EaseOut(JsMath.Min(1, t / 0.1)), hh = bh * open * (1 - outK), y0 = cy - hh / 2, y1 = cy + hh / 2;
            if (hh > 2)
            {
                c.Save();
                c.BeginPath();
                c.MoveTo(0, y0 + slope);
                c.LineTo(W, y0 - slope);
                c.LineTo(W, y1 - slope);
                c.LineTo(0, y1 + slope);
                c.ClosePath();
                c.Clip();
                int bg = c.CreateLinearGradient(0, 0, W, 0);
                if (g >= 5)
                {
                    c.AddColorStop(bg, 0, Rgba(th.Dark, 0.97));
                    c.AddColorStop(bg, 0.45, Rgba(th.Deep, 0.96));
                    c.AddColorStop(bg, 0.8, Rgba(th.Mid, 0.96));
                    c.AddColorStop(bg, 1, Rgba(th.Hot, 0.96));
                }
                else
                {
                    c.AddColorStop(bg, 0, "rgba(20,13,30,0.97)");
                    c.AddColorStop(bg, 0.5, Rgba(th.Dark, 0.97));
                    c.AddColorStop(bg, 1, Rgba(g >= 3 ? th.Mid : th.Deep, 0.96));
                }
                c.FillGradient(bg);
                c.FillRect(0, y0 - slope, W, hh + slope * 2);
                if (g >= 3)
                {
                    c.FillStyle = Rgba(th.Hot, 0.2);
                    c.BeginPath();
                    c.MoveTo(W * 0.35, y1 + slope);
                    c.LineTo(W, y1 - slope - bh * 0.36);
                    c.LineTo(W, y1 - slope);
                    c.LineTo(0, y1 + slope);
                    c.Fill();
                }
                c.Set("globalCompositeOperation", "lighter");
                if (g >= 2)
                {
                    int N = 4 + g * 3;
                    for (int k = 0; k < N; k++)
                    {
                        double yy = y0 + ((k * 0.618 + Cc.Seed) % 1) * hh, sp = 700 + (k % 4) * 260, len = 60 + (k % 5) * 30, x = W + len - ((tm * sp + k * 173) % (W + len * 2));
                        c.FillStyle = Rgba(k % 3 != 0 ? th.Hot : th.Core, 0.10 + 0.07 * (k % 3));
                        c.FillRect(x, yy, len, 1 + (k % 3));
                    }
                }
                double fxX = 92 - (1 - inK) * 170 + t * 7, fyB = y1 + slope * 0.4 + 10;
                Glow(fxX + 10, cy, bh * 0.9, th.Mid, 0.55);
                if (g >= 3) DrawMotif(q.Id, th, W - 86, cy, bh * 0.56, 0.31, 0);
                if (g >= 4)
                {
                    RuneRing(fxX + 6, cy - 6, bh * 0.46, gold, th.Hot, white, 0.75, tm * 0.9, 1);
                    if (g >= 5) RuneRing(fxX + 6, cy - 6, bh * 0.62, th.Hot, th.Mid, th.Core, 0.5, -tm * 0.6, 1);
                }
                if (g >= 3)
                {
                    int N = (g - 2) * 7;
                    for (int k = 0; k < N; k++)
                    {
                        double u = (k * 0.37 + Cc.Seed) % 1, x = W - ((tm * (90 + (k % 5) * 40) + u * W * 1.3) % (W + 40)), yy = y0 + ((k * 0.73 + Cc.Seed * 2) % 1) * hh;
                        Glow(x, yy, 3 + (k % 3) * 2, k % 2 != 0 ? th.Hot : th.Core, 0.7);
                    }
                }
                c.Set("globalCompositeOperation", "source-over");
                c.GlobalAlpha = 1;
                q.Face?.Invoke(c, fxX, fyB, bh / 172);
                c.Restore();
                if (g >= 4)
                {
                    Edge(0, gold, g >= 5 ? 4 : 3, 1, y0, y1, slope, outK);
                    Edge(6, white, 1.2, 0.8, y0, y1, slope, outK);
                    if (g >= 5) Edge(-5, th.Hot, 1.5, 0.8, y0, y1, slope, outK);
                }
                else Edge(0, th.Hot, g >= 2 ? 2.5 : 2, 1, y0, y1, slope, outK);
                if (g == 6)
                    Add(() =>
                    {
                        double gx = (t * 620) % (W + 80) - 40;
                        Glow(gx, y0 + slope - (gx / W) * slope * 2, 26, white, 0.9);
                        Glow(W - gx, y1 + slope - ((W - gx) / W) * slope * 2, 26, white, 0.9);
                    });
                double nt = t - 0.12;
                if (nt > 0 && hh > bh * 0.6)
                {
                    double k = EaseOut(JsMath.Min(1, nt / 0.14)), s = 1 + 0.55 * (1 - k);
                    string font = string.IsNullOrEmpty(q.Font) ? "sans-serif" : q.Font;
                    c.Layer(0);                                   // 이름 글은 위 층 (유니티의 UI 글)
                    c.Save();
                    c.GlobalAlpha = JsMath.Min(1, nt / 0.06) * (1 - outK);
                    c.Translate(W - 20, cy + 4);
                    c.Scale(s, s);
                    c.TextAlign = "right";
                    c.Set("lineJoin", "round");
                    if (g == 6)
                    {
                        c.Font = "900 34px " + font;
                        c.FillStyle = Rgba(th.Core, 0.22);
                        c.FillText(q.Name, -8 + (1 - k) * 40, -12);
                    }
                    c.Font = "900 " + JsNum.ToString(22 + g * 1.5) + "px " + font;
                    c.LineWidth = 6;
                    c.StrokeStyle = "#150d20";
                    c.StrokeText(q.Name, 0, -8);
                    c.FillStyle = "#fff6e0";
                    c.FillText(q.Name, 0, -8);
                    if (!string.IsNullOrEmpty(q.Skill))
                    {
                        c.Font = "800 14px " + font;
                        c.LineWidth = 4;
                        c.StrokeText(q.Skill, 0, 14);
                        c.FillStyle = Rgba(th.Hot, 1);
                        c.FillText(q.Skill, 0, 14);
                    }
                    c.Restore();
                    c.Layer(CutLayer);
                }
            }
            if (g == 6 && t < 0.12)
            {
                c.FillStyle = "rgba(255,255,255," + JsNum.ToFixed(0.8 * (1 - t / 0.12), 3) + ")";
                c.FillRect(0, HudH, W, H - HudH);
            }
            if (outK > 0)
                Add(() =>
                {
                    Streak(-20, cy + slope + 2, W * (0.25 + outK), cy + slope - slope * 2 * (0.25 + outK), 10 * (1 - outK) + 3, th, 1);
                    Glow(W * outK, cy, 60, th.Core, 0.8 * (1 - outK));
                });
            c.Restore();
            c.Layer(0);
        }

        // ───── 등급의 빛 (HTML art.js light + kit.js Kit.light) ─────

        /// <summary>
        /// HTML <c>Art.light(ctx, x, y, scale, t, grade, color, alpha)</c>: 전설(4)부터 발밑의 빛 (캐릭터를 그리기 전). kit.js의 <c>Kit.light(ctx, t, grade - 1, col)</c>:
        /// 납작한 둥근 빛(lighter), 고리 둘, 오르는 알갱이 일곱, 신화는 머리 위 빛과 고리 둘. 숨쉬기 2.4초.
        /// </summary>
        public static void ArtLight(CanvasRec c, double x, double y, double scale, double t, double grade, string color, double alpha)
        {
            if (grade < 4 || string.IsNullOrEmpty(color)) return;
            c.Save();
            c.Translate(x, y);
            c.Scale(scale, scale);
            c.GlobalAlpha = alpha;
            KitLight(c, t, grade - 1, color);
            c.Restore();
        }

        static void KitLight(CanvasRec c, double t, double grade, string col)
        {
            if (grade < 3) return;
            double pulse = 0.82 + 0.18 * JsMath.Sin(t * TAU / 2.4);
            c.Save();
            c.Set("globalCompositeOperation", "lighter");
            int g = c.CreateRadialGradient(4, 0, 4, 4, 0, 70);
            c.AddColorStop(g, 0, col + "aa");
            c.AddColorStop(g, 0.6, col + "44");
            c.AddColorStop(g, 1, col + "00");
            c.Save();
            c.Scale(1, 0.24);
            c.GlobalAlpha = pulse * (grade >= 4 ? 1 : 0.8);
            c.FillGradient(g);
            c.FillRect(-70, -76, 148, 152);
            c.Restore();
            c.GlobalAlpha = pulse;
            c.StrokeStyle = col;
            c.LineWidth = 2.4;
            c.BeginPath();
            c.Ellipse(4, 1, 56, 11, 0, 0, TAU);
            c.Stroke();
            if (grade >= 4)
            {
                c.LineWidth = 1.4;
                c.GlobalAlpha = pulse * 0.7;
                c.BeginPath();
                c.Ellipse(4, 1, 68, 14, 0, 0, TAU);
                c.Stroke();
                for (int i = 0; i < 7; i++)
                {
                    double u = (t * 0.32 + i / 7.0) % 1, x = -46 + ((i * 53) % 100), y = -u * 250;
                    c.GlobalAlpha = (1 - u) * 0.85;
                    c.FillStyle = col;
                    c.BeginPath();
                    c.Arc(x, y, 2.4 - u, 0, TAU);
                    c.Fill();
                }
            }
            if (grade >= 5)
            {
                g = c.CreateRadialGradient(4, -210, 20, 4, -210, 190);
                c.AddColorStop(g, 0, col + "66");
                c.AddColorStop(g, 1, col + "00");
                c.GlobalAlpha = pulse * 0.9;
                c.FillGradient(g);
                c.FillRect(-190, -400, 390, 400);
                c.GlobalAlpha = pulse * 0.55;
                c.StrokeStyle = col;
                c.LineWidth = 3;
                c.BeginPath();
                c.Arc(4, -296, 62, 0, TAU);
                c.Stroke();
                c.LineWidth = 1.2;
                c.BeginPath();
                c.Arc(4, -296, 72, 0, TAU);
                c.Stroke();
            }
            c.Restore();
        }
    }
}
