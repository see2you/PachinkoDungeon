using System;
using System.Collections.Generic;
using System.Globalization;

namespace PD.Game
{
    /// <summary>
    /// HTML fx.js가 미리 그려 두고 찍는 작은 그림을 같은 모양으로 만든다 (RGBA, 곱하지 않은 알파, 첫 줄이 위). 유니티는 이것으로 Texture2D를 만든다.
    /// <list type="bullet">
    /// <item>'glow:r,g,b' (glowSpr): 64 × 64, 가운데 (32, 32)에서 반지름 32까지 0 · 0.25 · 0.6 · 1에 알파 1 · 0.55 · 0.14 · 0인 원형 그라데이션.</item>
    /// <item>'motif:id:deep;mid;hot;core' (motifSprite): 96 × 96, (48, 48)로 옮기고 1.45배, 속성 문양(SKILL_MOTIF)을 굵기 8 · 4.7 · 2.5 · 0.95의 선으로 (둥근 이음과 끝),
    /// 알파 0.44 · 0.68 · 0.92 · 0.94. 선은 4 × 4 표본으로 덮인 몫을 셈한다.</item>
    /// <item>U4-d3b 'pillar:r,g,b' (pillarSpr): 32 × 128, 가로 그라데이션(가장자리 0, 가운데 1)에 세로 그라데이션(위 0, 0.45에 0.55, 아래 1)을 곱한 알파.</item>
    /// <item>'frag:kind:deep;mid;hot;core' (fragmentSprite): 64 × 64, (32, 32)로 옮기고 1.8배, fragmentInk의 길을 면(알파 0.96, 0이 아닌 감김)과 선(알파 0.92, 둥근 이음과 끝)으로.</item>
    /// <item>'ember:mid;core' (drawEmber의 그림): 48 × 48에 lighter로 glowSpr(mid)를 0.85로 전체에, glowSpr(core)를 (15, 15, 18, 18)에.</item>
    /// <item>U4-d3b2 'seal:count:deep;mid;hot;core'(sealInk의 문양 고리), 'plate:deep;mid;hot;core'(shieldPlate의 방패 판), U4-d3b2b 'lance:…'(lanceInk의 창 줄기 192 × 64), 'star:…'(starInk의 별 96 × 96), 'lens:…'(guardLens의 방패 막 448 × 256): HTML과 같은 그리는 코드로 (<see cref="DungeonFx.SpriteBitmap"/>).</item>
    /// <item>'dome:mid;hot;core' (dome의 그림): 256 × 128, (128, 128)에서 반지름 38.4 ~ 128의 원형 그라데이션 (mid 0.05, 0.72에 mid 0.2, 0.93에 hot 0.75, 1에 core 0).</item>
    /// </list>
    /// </summary>
    public static class FxSprites
    {
        /// <summary>이름의 그림. 모르는 이름이면 null.</summary>
        public static byte[] Bitmap(string name, out int w, out int h)
        {
            w = h = 0;
            if (name == null) return null;
            if (name.StartsWith("glow:", StringComparison.Ordinal))
            {
                int[] c = Ints(name.Substring(5));
                if (c == null) return null;
                w = h = 64;
                return Glow(c);
            }
            if (name.StartsWith("motif:", StringComparison.Ordinal))
            {
                string rest = name.Substring(6);
                int at = rest.IndexOf(':');
                if (at < 0) return null;
                string id = rest.Substring(0, at);
                string[] cols = rest.Substring(at + 1).Split(';');
                string path;
                if (cols.Length != 4 || !DungeonFx.SkillMotif.TryGetValue(id, out path)) return null;
                w = h = 96;
                return Motif(path, Ints(cols[0]), Ints(cols[1]), Ints(cols[2]), Ints(cols[3]));
            }
            if (name.StartsWith("seal:", StringComparison.Ordinal) || name.StartsWith("plate:", StringComparison.Ordinal) || name.StartsWith("lance:", StringComparison.Ordinal)
                || name.StartsWith("star:", StringComparison.Ordinal) || name.StartsWith("lens:", StringComparison.Ordinal)) return DungeonFx.SpriteBitmap(name, out w, out h);
            if (name.StartsWith("pillar:", StringComparison.Ordinal))
            {
                int[] c = Ints(name.Substring(7));
                if (c == null) return null;
                w = 32;
                h = 128;
                return Pillar(c);
            }
            if (name.StartsWith("frag:", StringComparison.Ordinal))
            {
                string rest = name.Substring(5);
                int at = rest.IndexOf(':');
                if (at < 0) return null;
                string kind = rest.Substring(0, at);
                int[][] cols = Cols(rest.Substring(at + 1), 4);
                if (cols == null || !FragInk.ContainsKey(kind)) return null;
                w = h = 64;
                return Frag(kind, cols[0], cols[1], cols[2], cols[3]);
            }
            if (name.StartsWith("ember:", StringComparison.Ordinal))
            {
                int[][] cols = Cols(name.Substring(6), 2);
                if (cols == null) return null;
                w = h = 48;
                return Ember(cols[0], cols[1]);
            }
            if (name.StartsWith("dome:", StringComparison.Ordinal))
            {
                int[][] cols = Cols(name.Substring(5), 3);
                if (cols == null) return null;
                w = 256;
                h = 128;
                return Dome(cols[0], cols[1], cols[2]);
            }
            return null;
        }

        static int[][] Cols(string s, int n)
        {
            string[] p = s.Split(';');
            if (p.Length != n) return null;
            var o = new int[n][];
            for (int i = 0; i < n; i++)
                if ((o[i] = Ints(p[i])) == null) return null;
            return o;
        }

        static int[] Ints(string s)
        {
            string[] p = s.Split(',');
            if (p.Length != 3) return null;
            var o = new int[3];
            for (int i = 0; i < 3; i++) o[i] = int.Parse(p[i].Trim(), CultureInfo.InvariantCulture);
            return o;
        }

        static byte B(double v)
        {
            return (byte)Math.Max(0, Math.Min(255, Math.Round(v)));
        }

        /// <summary>HTML glowSpr(c).</summary>
        public static byte[] Glow(int[] c)
        {
            var px = new byte[64 * 64 * 4];
            double[] at = { 0, 0.25, 0.6, 1 }, al = { 1, 0.55, 0.14, 0 };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    double dx = x + 0.5 - 32, dy = y + 0.5 - 32, t = Math.Sqrt(dx * dx + dy * dy) / 32, a = 0;
                    if (t >= 1) a = 0;
                    else
                        for (int k = 0; k + 1 < at.Length; k++)
                            if (t >= at[k] && t <= at[k + 1]) { a = al[k] + (al[k + 1] - al[k]) * (t - at[k]) / (at[k + 1] - at[k]); break; }
                    int i = (y * 64 + x) * 4;
                    px[i] = (byte)c[0];
                    px[i + 1] = (byte)c[1];
                    px[i + 2] = (byte)c[2];
                    px[i + 3] = B(a * 255);
                }
            return px;
        }

        /// <summary>HTML motifSprite(id, th): SVG 길(M L H V Q T C Z, 절대 좌표)을 네 겹의 선으로.</summary>
        public static byte[] Motif(string svg, int[] deep, int[] mid, int[] hot, int[] core)
        {
            const int N = 96, SS = 4;
            var rgb = new double[N * N * 3];
            var alpha = new double[N * N];
            List<double[]> segs = Segments(svg, 48, 48, 1.45);
            var layers = new[] { new { w = 8.0, c = deep, a = 0.44 }, new { w = 4.7, c = mid, a = 0.68 }, new { w = 2.5, c = hot, a = 0.92 }, new { w = 0.95, c = core, a = 0.94 } };
            var hit = new bool[N * SS * N * SS];
            foreach (var L in layers)
            {
                Array.Clear(hit, 0, hit.Length);
                double hw = L.w * 1.45 / 2, hw2 = hw * hw;
                foreach (double[] s in segs)
                {
                    int x0 = Math.Max(0, (int)Math.Floor((Math.Min(s[0], s[2]) - hw) * SS)), x1 = Math.Min(N * SS - 1, (int)Math.Ceiling((Math.Max(s[0], s[2]) + hw) * SS));
                    int y0 = Math.Max(0, (int)Math.Floor((Math.Min(s[1], s[3]) - hw) * SS)), y1 = Math.Min(N * SS - 1, (int)Math.Ceiling((Math.Max(s[1], s[3]) + hw) * SS));
                    double ex = s[2] - s[0], ey = s[3] - s[1], ee = ex * ex + ey * ey;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int k = y * N * SS + x;
                            if (hit[k]) continue;
                            double px = (x + 0.5) / SS, py = (y + 0.5) / SS, t = ee > 0 ? ((px - s[0]) * ex + (py - s[1]) * ey) / ee : 0;
                            t = t < 0 ? 0 : t > 1 ? 1 : t;
                            double qx = s[0] + ex * t - px, qy = s[1] + ey * t - py;
                            if (qx * qx + qy * qy <= hw2) hit[k] = true;
                        }
                }
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int cnt = 0;
                        for (int sy = 0; sy < SS; sy++)
                            for (int sx = 0; sx < SS; sx++)
                                if (hit[(y * SS + sy) * N * SS + x * SS + sx]) cnt++;
                        if (cnt == 0) continue;
                        double a = L.a * cnt / (SS * SS);
                        int i = y * N + x;
                        double ad = alpha[i], ao = a + ad * (1 - a);
                        for (int ch = 0; ch < 3; ch++) rgb[i * 3 + ch] = ao > 0 ? (L.c[ch] * a + rgb[i * 3 + ch] * ad * (1 - a)) / ao : 0;
                        alpha[i] = ao;
                    }
            }
            var px8 = new byte[N * N * 4];
            for (int i = 0; i < N * N; i++)
            {
                px8[i * 4] = B(rgb[i * 3]);
                px8[i * 4 + 1] = B(rgb[i * 3 + 1]);
                px8[i * 4 + 2] = B(rgb[i * 3 + 2]);
                px8[i * 4 + 3] = B(alpha[i] * 255);
            }
            return px8;
        }

        // ───── U4-d3b: 빛기둥, 파편, 불티, 돔 ─────

        /// <summary>선형 그라데이션의 알파 (멈춤 사이를 곧게).</summary>
        static double Ramp(double t, double[] at, double[] al)
        {
            if (t <= at[0]) return al[0];
            for (int k = 0; k + 1 < at.Length; k++)
                if (t <= at[k + 1]) return al[k] + (al[k + 1] - al[k]) * (t - at[k]) / (at[k + 1] - at[k]);
            return al[al.Length - 1];
        }

        static double GlowAlpha(double t)
        {
            return t >= 1 ? 0 : Ramp(t, new[] { 0, 0.25, 0.6, 1 }, new[] { 1, 0.55, 0.14, 0 });
        }

        /// <summary>HTML pillarSpr(c).</summary>
        public static byte[] Pillar(int[] c)
        {
            var px = new byte[32 * 128 * 4];
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 32; x++)
                {
                    double ah = Ramp((x + 0.5) / 32, new[] { 0, 0.5, 1 }, new[] { 0, 1.0, 0 }), av = Ramp((y + 0.5) / 128, new[] { 0, 0.45, 1 }, new[] { 0, 0.55, 1 });
                    int i = (y * 32 + x) * 4;
                    px[i] = (byte)c[0];
                    px[i + 1] = (byte)c[1];
                    px[i + 2] = (byte)c[2];
                    px[i + 3] = B(Math.Round(ah * 255) * av);
                }
            return px;
        }

        /// <summary>HTML drawEmber의 그림: lighter로 더한다 (곱한 알파로 더하고 1에서 자른 뒤 다시 나눈다).</summary>
        public static byte[] Ember(int[] mid, int[] core)
        {
            var px = new byte[48 * 48 * 4];
            for (int y = 0; y < 48; y++)
                for (int x = 0; x < 48; x++)
                {
                    double dx = x + 0.5 - 24, dy = y + 0.5 - 24, d = Math.Sqrt(dx * dx + dy * dy);
                    double a1 = GlowAlpha(d / 24) * 0.85, a2 = x >= 15 && x < 33 && y >= 15 && y < 33 ? GlowAlpha(d / 9) : 0;
                    double a = Math.Min(1, a1 + a2);
                    int i = (y * 48 + x) * 4;
                    for (int ch = 0; ch < 3; ch++) px[i + ch] = a > 0 ? B(Math.Min(255, mid[ch] * a1 + core[ch] * a2) / a) : (byte)0;
                    px[i + 3] = B(a * 255);
                }
            return px;
        }

        /// <summary>HTML dome의 그림 (곱하지 않은 색과 알파를 따로 잇는다: 캔버스 그라데이션).</summary>
        public static byte[] Dome(int[] mid, int[] hot, int[] core)
        {
            var px = new byte[256 * 128 * 4];
            double[] at = { 0, 0.72, 0.93, 1 }, al = { 0.05, 0.2, 0.75, 0 };
            int[][] col = { mid, mid, hot, core };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 256; x++)
                {
                    double dx = x + 0.5 - 128, dy = y + 0.5 - 128, t = (Math.Sqrt(dx * dx + dy * dy) - 38.4) / (128 - 38.4);
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    int k = 0;
                    while (k + 2 < at.Length && t > at[k + 1]) k++;
                    double f = at[k + 1] > at[k] ? (t - at[k]) / (at[k + 1] - at[k]) : 0;
                    int i = (y * 256 + x) * 4;
                    for (int ch = 0; ch < 3; ch++) px[i + ch] = B(col[k][ch] + (col[k + 1][ch] - col[k][ch]) * f);
                    px[i + 3] = B((al[k] + (al[k + 1] - al[k]) * f) * 255);
                }
            return px;
        }

        /// <summary>HTML fragmentInk (작은 파편의 면과 선: SVG 길, 색 단의 이름, 선이면 굵기).</summary>
        public static readonly Dictionary<string, string[][]> FragInk = new Dictionary<string, string[][]>(StringComparer.Ordinal)
        {
            { "rock", new[] { new[] { "M-10 -2 L-4 -10 L7 -7 L11 1 L5 9 L-6 8 Z", "deep" }, new[] { "M-10 -2 L-4 -10 L7 -7 L2 -1 L-3 4 Z", "mid" }, new[] { "M7 -7 L11 1 L5 9 L2 -1 Z", "hot" },
                new[] { "M-10 -2 L-4 -10 L7 -7 M2 -1 L7 -7", "core", "1.2" } } },
            { "shard", new[] { new[] { "M-14 2 L-4 -6 L4 -9 L13 -2 L8 4 L0 6 Z", "deep" }, new[] { "M-14 2 L-4 -6 L4 -9 L3 -2 L0 6 Z", "mid" }, new[] { "M4 -9 L13 -2 L8 4 L3 -2 Z", "hot" },
                new[] { "M-13 2 L-4 -6 L4 -9 L13 -2 M-4 -6 L3 -2 L8 4", "core", "1.15" } } },
            { "rune", new[] { new[] { "M9 -3 A10 10 0 1 1 6 -8 M2 5 Q-5 5 -3 -1 Q-1 -7 4 -5 M0 -7 L0 7", "mid", "3.4" }, new[] { "M9 -3 A10 10 0 1 1 6 -8 M2 5 Q-5 5 -3 -1 Q-1 -7 4 -5 M0 -7 L0 7", "hot", "1.65" },
                new[] { "M-6 -7 Q2 -12 7 -7 M-5 6 Q-1 9 4 6", "core", ".9" } } },
            { "straw", new[] { new[] { "M-15 4 Q-2 -9 14 -1 Q1 -2 -15 4 Z", "deep" }, new[] { "M-15 4 Q-2 -6 14 -1 Q1 -1 -15 4 Z", "mid" }, new[] { "M-12 3 Q-2 -4 12 -1 Q3 -1 -12 3 Z", "hot" },
                new[] { "M-8 1.8 Q0 -2 8 -.8", "core", ".8" } } },
        };

        /// <summary>HTML fragmentSprite(kind, th): 면은 0이 아닌 감김으로 칠하고 선은 둥근 이음과 끝 (4 × 4 표본).</summary>
        public static byte[] Frag(string kind, int[] deep, int[] mid, int[] hot, int[] core)
        {
            const int N = 64, SS = 4;
            const double K = 1.8;
            var rgb = new double[N * N * 3];
            var alpha = new double[N * N];
            var hit = new bool[N * SS * N * SS];
            foreach (string[] ink in FragInk[kind])
            {
                int[] col = ink[1] == "deep" ? deep : ink[1] == "mid" ? mid : ink[1] == "hot" ? hot : core;
                List<SubPath> subs = SubPaths(ink[0], 32, 32, K);
                Array.Clear(hit, 0, hit.Length);
                double a0;
                if (ink.Length > 2)
                {
                    a0 = 0.92;
                    double hw = double.Parse(ink[2], CultureInfo.InvariantCulture) * K / 2, hw2 = hw * hw;
                    foreach (SubPath sp in subs)
                    {
                        int n = sp.Pts.Count;
                        for (int i = 0; i + 1 < n || (sp.Closed && i < n && n > 1); i++)
                        {
                            double[] p = sp.Pts[i], q = sp.Pts[(i + 1) % n];
                            int x0 = Math.Max(0, (int)Math.Floor((Math.Min(p[0], q[0]) - hw) * SS)), x1 = Math.Min(N * SS - 1, (int)Math.Ceiling((Math.Max(p[0], q[0]) + hw) * SS));
                            int y0 = Math.Max(0, (int)Math.Floor((Math.Min(p[1], q[1]) - hw) * SS)), y1 = Math.Min(N * SS - 1, (int)Math.Ceiling((Math.Max(p[1], q[1]) + hw) * SS));
                            double ex = q[0] - p[0], ey = q[1] - p[1], ee = ex * ex + ey * ey;
                            for (int y = y0; y <= y1; y++)
                                for (int x = x0; x <= x1; x++)
                                {
                                    int k = y * N * SS + x;
                                    if (hit[k]) continue;
                                    double px = (x + 0.5) / SS, py = (y + 0.5) / SS, t = ee > 0 ? ((px - p[0]) * ex + (py - p[1]) * ey) / ee : 0;
                                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                                    double qx = p[0] + ex * t - px, qy = p[1] + ey * t - py;
                                    if (qx * qx + qy * qy <= hw2) hit[k] = true;
                                }
                        }
                    }
                }
                else
                {
                    a0 = 0.96;
                    for (int y = 0; y < N * SS; y++)
                        for (int x = 0; x < N * SS; x++)
                        {
                            double px = (x + 0.5) / SS, py = (y + 0.5) / SS;
                            int wind = 0;
                            foreach (SubPath sp in subs)
                            {
                                int n = sp.Pts.Count;
                                for (int i = 0; i < n; i++)
                                {
                                    double[] p = sp.Pts[i], q = sp.Pts[(i + 1) % n];
                                    if (p[1] <= py)
                                    {
                                        if (q[1] > py && (q[0] - p[0]) * (py - p[1]) - (px - p[0]) * (q[1] - p[1]) > 0) wind++;
                                    }
                                    else if (q[1] <= py && (q[0] - p[0]) * (py - p[1]) - (px - p[0]) * (q[1] - p[1]) < 0) wind--;
                                }
                            }
                            if (wind != 0) hit[y * N * SS + x] = true;
                        }
                }
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int cnt = 0;
                        for (int sy = 0; sy < SS; sy++)
                            for (int sx = 0; sx < SS; sx++)
                                if (hit[(y * SS + sy) * N * SS + x * SS + sx]) cnt++;
                        if (cnt == 0) continue;
                        double a = a0 * cnt / (SS * SS);
                        int i = y * N + x;
                        double ad = alpha[i], ao = a + ad * (1 - a);
                        for (int ch = 0; ch < 3; ch++) rgb[i * 3 + ch] = ao > 0 ? (col[ch] * a + rgb[i * 3 + ch] * ad * (1 - a)) / ao : 0;
                        alpha[i] = ao;
                    }
            }
            var px8 = new byte[N * N * 4];
            for (int i = 0; i < N * N; i++)
            {
                px8[i * 4] = B(rgb[i * 3]);
                px8[i * 4 + 1] = B(rgb[i * 3 + 1]);
                px8[i * 4 + 2] = B(rgb[i * 3 + 2]);
                px8[i * 4 + 3] = B(alpha[i] * 255);
            }
            return px8;
        }

        /// <summary>SVG 길의 조각 하나 (점들과 Z로 닫혔는가).</summary>
        public sealed class SubPath
        {
            public readonly List<double[]> Pts = new List<double[]>();
            public bool Closed;
        }

        /// <summary>SVG 길(M L H V Q T C A Z, 절대 좌표) → 조각들. (ox, oy)로 옮기고 k배. 곡선과 호는 짧은 선으로.</summary>
        public static List<SubPath> SubPaths(string svg, double ox, double oy, double k)
        {
            var subs = new List<SubPath>();
            SubPath cur = null;
            var tok = Tokens(svg);
            int i = 0;
            double cx = 0, cy = 0, sx = 0, sy = 0, lqx = double.NaN, lqy = double.NaN;
            char cmd = 'M';
            Action<double, double> pt = (x, y) =>
            {
                if (cur == null)
                {
                    cur = new SubPath();
                    subs.Add(cur);
                    cur.Pts.Add(new[] { ox + cx * k, oy + cy * k });
                }
                cur.Pts.Add(new[] { ox + x * k, oy + y * k });
                cx = x;
                cy = y;
            };
            Func<double> num = () => double.Parse(tok[i++], CultureInfo.InvariantCulture);
            while (i < tok.Count)
            {
                if (char.IsLetter(tok[i][0])) cmd = tok[i++][0];
                bool quad = false;
                switch (cmd)
                {
                    case 'M':
                        cx = num();
                        cy = num();
                        sx = cx;
                        sy = cy;
                        cur = new SubPath();
                        subs.Add(cur);
                        cur.Pts.Add(new[] { ox + cx * k, oy + cy * k });
                        cmd = 'L';
                        break;
                    case 'L': { double x = num(), y = num(); pt(x, y); break; }
                    case 'H': pt(num(), cy); break;
                    case 'V': pt(cx, num()); break;
                    case 'Z':
                        if (cur != null) cur.Closed = true;
                        cx = sx;
                        cy = sy;
                        cur = null;
                        break;
                    case 'Q':
                    case 'T':
                    {
                        double qx, qy;
                        if (cmd == 'Q') { qx = num(); qy = num(); }
                        else if (!double.IsNaN(lqx)) { qx = 2 * cx - lqx; qy = 2 * cy - lqy; }
                        else { qx = cx; qy = cy; }
                        double x = num(), y = num(), x0 = cx, y0 = cy;
                        for (int s = 1; s <= 12; s++)
                        {
                            double t = s / 12.0, u = 1 - t;
                            pt(u * u * x0 + 2 * u * t * qx + t * t * x, u * u * y0 + 2 * u * t * qy + t * t * y);
                        }
                        lqx = qx;
                        lqy = qy;
                        quad = true;
                        break;
                    }
                    case 'C':
                    {
                        double ax = num(), ay = num(), bx = num(), by = num(), x = num(), y = num(), x0 = cx, y0 = cy;
                        for (int s = 1; s <= 16; s++)
                        {
                            double t = s / 16.0, u = 1 - t;
                            pt(u * u * u * x0 + 3 * u * u * t * ax + 3 * u * t * t * bx + t * t * t * x, u * u * u * y0 + 3 * u * u * t * ay + 3 * u * t * t * by + t * t * t * y);
                        }
                        break;
                    }
                    case 'A':
                    {
                        double rx = Math.Abs(num()), ry = Math.Abs(num()), phi = num() * Math.PI / 180, fa = num(), fs = num(), x = num(), y = num();
                        ArcTo(cx, cy, rx, ry, phi, fa != 0, fs != 0, x, y, pt);
                        break;
                    }
                    default: i++; break;
                }
                if (!quad) { lqx = double.NaN; lqy = double.NaN; }
            }
            return subs;
        }

        /// <summary>SVG의 호 (끝점 → 가운데, SVG 1.1 F.6.5). 24조각.</summary>
        static void ArcTo(double x1, double y1, double rx, double ry, double phi, bool large, bool sweep, double x2, double y2, Action<double, double> pt)
        {
            if (rx == 0 || ry == 0) { pt(x2, y2); return; }
            double cs = Math.Cos(phi), sn = Math.Sin(phi), dx = (x1 - x2) / 2, dy = (y1 - y2) / 2;
            double x1p = cs * dx + sn * dy, y1p = -sn * dx + cs * dy;
            double lam = x1p * x1p / (rx * rx) + y1p * y1p / (ry * ry);
            if (lam > 1) { rx *= Math.Sqrt(lam); ry *= Math.Sqrt(lam); }
            double num = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p, den = rx * rx * y1p * y1p + ry * ry * x1p * x1p;
            double co = Math.Sqrt(Math.Max(0, num / den)) * (large == sweep ? -1 : 1);
            double cxp = co * rx * y1p / ry, cyp = -co * ry * x1p / rx;
            double ccx = cs * cxp - sn * cyp + (x1 + x2) / 2, ccy = sn * cxp + cs * cyp + (y1 + y2) / 2;
            Func<double, double, double, double, double> ang = (ux, uy, vx, vy) =>
            {
                double a = Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
                return a;
            };
            double t1 = ang(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry), dt = ang((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);
            if (!sweep && dt > 0) dt -= 2 * Math.PI;
            else if (sweep && dt < 0) dt += 2 * Math.PI;
            for (int s = 1; s <= 24; s++)
            {
                double a = t1 + dt * s / 24, ex = rx * Math.Cos(a), ey = ry * Math.Sin(a);
                pt(cs * ex - sn * ey + ccx, sn * ex + cs * ey + ccy);
            }
        }

        /// <summary>SVG 길 → 선분 (x0, y0, x1, y1) 목록. (ox, oy)로 옮기고 k배. 곡선은 짧은 선으로.</summary>
        public static List<double[]> Segments(string svg, double ox, double oy, double k)
        {
            var segs = new List<double[]>();
            var tok = Tokens(svg);
            int i = 0;
            double cx = 0, cy = 0, sx = 0, sy = 0, lqx = double.NaN, lqy = double.NaN;
            char cmd = 'M';
            Action<double, double> line = (x, y) =>
            {
                segs.Add(new[] { ox + cx * k, oy + cy * k, ox + x * k, oy + y * k });
                cx = x;
                cy = y;
            };
            Func<double> num = () => double.Parse(tok[i++], CultureInfo.InvariantCulture);
            while (i < tok.Count)
            {
                if (char.IsLetter(tok[i][0])) cmd = tok[i++][0];
                bool quad = false;
                switch (cmd)
                {
                    case 'M': cx = num(); cy = num(); sx = cx; sy = cy; cmd = 'L'; break;
                    case 'L': { double x = num(), y = num(); line(x, y); break; }
                    case 'H': line(num(), cy); break;
                    case 'V': line(cx, num()); break;
                    case 'Z': line(sx, sy); break;
                    case 'Q':
                    case 'T':
                    {
                        double qx, qy;
                        if (cmd == 'Q') { qx = num(); qy = num(); }
                        else if (!double.IsNaN(lqx)) { qx = 2 * cx - lqx; qy = 2 * cy - lqy; }
                        else { qx = cx; qy = cy; }
                        double x = num(), y = num(), x0 = cx, y0 = cy;
                        for (int s = 1; s <= 12; s++)
                        {
                            double t = s / 12.0, u = 1 - t;
                            line(u * u * x0 + 2 * u * t * qx + t * t * x, u * u * y0 + 2 * u * t * qy + t * t * y);
                        }
                        lqx = qx;
                        lqy = qy;
                        quad = true;
                        break;
                    }
                    case 'C':
                    {
                        double ax = num(), ay = num(), bx = num(), by = num(), x = num(), y = num(), x0 = cx, y0 = cy;
                        for (int s = 1; s <= 16; s++)
                        {
                            double t = s / 16.0, u = 1 - t;
                            line(u * u * u * x0 + 3 * u * u * t * ax + 3 * u * t * t * bx + t * t * t * x, u * u * u * y0 + 3 * u * u * t * ay + 3 * u * t * t * by + t * t * t * y);
                        }
                        break;
                    }
                    default: i++; break;
                }
                if (!quad) { lqx = double.NaN; lqy = double.NaN; }
            }
            return segs;
        }

        static List<string> Tokens(string s)
        {
            var o = new List<string>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || c == ',') { i++; continue; }
                if (char.IsLetter(c)) { o.Add(c.ToString()); i++; continue; }
                int j = i;
                if (s[j] == '-' || s[j] == '+') j++;
                while (j < s.Length && (char.IsDigit(s[j]) || s[j] == '.')) j++;
                o.Add(s.Substring(i, j - i));
                i = j;
            }
            return o;
        }
    }
}
