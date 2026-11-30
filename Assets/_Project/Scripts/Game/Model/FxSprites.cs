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
            return null;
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
