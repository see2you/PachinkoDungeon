using System;
using System.Collections.Generic;
using System.Globalization;
using PD.Core;

namespace PD.Game
{
    /// <summary>
    /// CSS 그라데이션을 화소로 (UI Toolkit의 USS에는 그라데이션이 없어서 그림을 만들어 바탕에 깐다).
    /// HTML의 CSS 글을 그대로 받는다: <c>linear-gradient(각도deg, …)</c>, <c>repeating-linear-gradient(…)</c>, <c>radial-gradient(ellipse at x% y%, …)</c>와
    /// 그 겹(쉼표, 앞의 것이 위). 색은 <c>#rgb</c>·<c>#rgba</c>·<c>#rrggbb</c>·<c>#rrggbbaa</c>·<c>rgb()</c>·<c>rgba()</c>·<c>transparent</c>,
    /// 자리는 %와 px (자리 둘을 적은 멈춤도). CSS Images 3대로: 멈춤의 자리 고치기, 미리 곱한 알파로 섞기(premultiplied sRGB),
    /// 선형은 화소의 가운데를 그라데이션 줄에 내린 자리, 타원은 farthest-corner (farthest-side의 비율로 가장 먼 모서리를 지난다).
    /// 확인: Tests/Golden/u4c_intro.json의 grad (Chromium이 그린 화소. 디더링이 있어 ±3까지 같다고 본다).
    /// </summary>
    public sealed class CssGradient
    {
        enum Kind
        {
            Linear,
            RepeatingLinear,
            Radial,
        }

        struct Stop
        {
            public double R, G, B, A;       // 미리 곱한 0..1
            public double Pos;              // 줄 위의 px (고친 뒤)
            public double Raw;              // 적힌 값 (없으면 NaN)
            public bool Pct;
        }

        Kind _kind;
        double _angle;                      // deg (0 = 위로, 시계 방향)
        double _cx = 0.5, _cy = 0.5;        // 타원의 가운데 (상자의 비율)
        readonly List<Stop> _stops = new List<Stop>();
        Stop[] _res;                        // 고친 멈춤 (상자 크기마다 한 번)
        int _resW = -1, _resH = -1;

        /// <summary>겹을 모두 그려 RGBA32 (위 줄부터, 미리 곱하지 않은 알파). <paramref name="w"/> × <paramref name="h"/> 상자의 화소 가운데에서 잰다.</summary>
        public static byte[] Render(string css, int w, int h)
        {
            List<CssGradient> layers = ParseLayers(css);
            var px = new byte[w * h * 4];
            var c = new double[4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int i = layers.Count - 1; i >= 0; i--)      // 뒤의 겹부터: 위의 겹을 덮는다
                    {
                        layers[i].Sample(x + 0.5, y + 0.5, w, h, c);
                        double k = 1 - c[3];
                        r = c[0] + r * k;
                        g = c[1] + g * k;
                        b = c[2] + b * k;
                        a = c[3] + a * k;
                    }
                    int o = (y * w + x) * 4;
                    px[o] = Byte(a > 0 ? r / a : 0);
                    px[o + 1] = Byte(a > 0 ? g / a : 0);
                    px[o + 2] = Byte(a > 0 ? b / a : 0);
                    px[o + 3] = Byte(a);
                }
            return px;
        }

        static byte Byte(double v)
        {
            double x = Math.Round(v * 255, MidpointRounding.AwayFromZero);
            return (byte)(x < 0 ? 0 : x > 255 ? 255 : x);
        }

        /// <summary>쉼표로 나뉜 겹 (괄호 안의 쉼표는 나누지 않는다).</summary>
        public static List<CssGradient> ParseLayers(string css)
        {
            var list = new List<CssGradient>();
            foreach (string part in SplitTop(css)) list.Add(Parse(part));
            return list;
        }

        /// <summary>그라데이션 하나.</summary>
        public static CssGradient Parse(string css)
        {
            string s = css.Trim();
            int open = s.IndexOf('(');
            if (open < 0 || !s.EndsWith(")", StringComparison.Ordinal)) throw new FormatException("그라데이션이 아니다: " + css);
            string fn = s.Substring(0, open).Trim();
            List<string> args = SplitTop(s.Substring(open + 1, s.Length - open - 2));
            var g = new CssGradient();
            int first = 0;
            if (fn == "linear-gradient" || fn == "repeating-linear-gradient")
            {
                g._kind = fn == "linear-gradient" ? Kind.Linear : Kind.RepeatingLinear;
                g._angle = 180;                                    // 기본: to bottom
                string a0 = args[0].Trim();
                if (a0.EndsWith("deg", StringComparison.Ordinal))
                {
                    g._angle = Num(a0.Substring(0, a0.Length - 3));
                    first = 1;
                }
                else if (a0.StartsWith("to ", StringComparison.Ordinal))
                {
                    switch (a0)
                    {
                        case "to top": g._angle = 0; break;
                        case "to right": g._angle = 90; break;
                        case "to bottom": g._angle = 180; break;
                        case "to left": g._angle = 270; break;
                        default: throw new FormatException("모르는 방향: " + a0);
                    }
                    first = 1;
                }
            }
            else if (fn == "radial-gradient")
            {
                g._kind = Kind.Radial;
                string a0 = args[0].Trim();
                string[] t = a0.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length == 4 && t[0] == "ellipse" && t[1] == "at" && t[2].EndsWith("%", StringComparison.Ordinal) && t[3].EndsWith("%", StringComparison.Ordinal))
                {
                    g._cx = Num(t[2].Substring(0, t[2].Length - 1)) / 100;
                    g._cy = Num(t[3].Substring(0, t[3].Length - 1)) / 100;
                    first = 1;
                }
                else if (a0 == "ellipse") first = 1;
                else if (LooksLikeColor(a0)) first = 0;
                else throw new FormatException("이 모양의 원형 그라데이션은 아직 모른다: " + a0);
            }
            else throw new FormatException("모르는 그라데이션: " + fn);

            for (int i = first; i < args.Count; i++) g.AddStop(args[i].Trim());
            if (g._stops.Count < 2) throw new FormatException("멈춤이 둘보다 적다: " + css);
            return g;
        }

        void AddStop(string arg)
        {
            int end;
            double[] col = Color(arg, out end);
            string rest = arg.Substring(end).Trim();
            string[] pos = rest.Length == 0 ? new string[0] : rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (pos.Length > 2) throw new FormatException("멈춤의 자리가 셋 이상이다: " + arg);
            var s = new Stop { R = col[0] * col[3], G = col[1] * col[3], B = col[2] * col[3], A = col[3], Raw = double.NaN };
            if (pos.Length == 0)
            {
                _stops.Add(s);
                return;
            }
            foreach (string p in pos)
            {
                Stop t = s;
                if (p.EndsWith("%", StringComparison.Ordinal))
                {
                    t.Raw = Num(p.Substring(0, p.Length - 1)) / 100;
                    t.Pct = true;
                }
                else if (p.EndsWith("px", StringComparison.Ordinal)) t.Raw = Num(p.Substring(0, p.Length - 2));
                else if (p == "0") t.Raw = 0;
                else throw new FormatException("모르는 자리: " + p);
                _stops.Add(t);
            }
        }

        /// <summary>줄의 길이 <paramref name="len"/>(px)에서 멈춤의 자리를 고친다 (CSS Images 3 §3.5.3).</summary>
        Stop[] Resolve(double len)
        {
            int n = _stops.Count;
            var s = _stops.ToArray();
            var known = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (double.IsNaN(s[i].Raw)) continue;
                s[i].Pos = s[i].Pct ? s[i].Raw * len : s[i].Raw;
                known[i] = true;
            }
            if (!known[0])
            {
                s[0].Pos = 0;
                known[0] = true;
            }
            if (!known[n - 1])
            {
                s[n - 1].Pos = len;
                known[n - 1] = true;
            }
            double max = s[0].Pos;
            for (int i = 1; i < n; i++)
            {
                if (!known[i]) continue;
                if (s[i].Pos < max) s[i].Pos = max;
                max = s[i].Pos;
            }
            for (int i = 1; i < n; i++)
            {
                if (known[i]) continue;
                int j = i;
                while (!known[j]) j++;
                double a = s[i - 1].Pos, b = s[j].Pos;
                for (int k = i; k < j; k++) s[k].Pos = a + (b - a) * (k - i + 1) / (j - i + 1);
                i = j;
            }
            return s;
        }

        /// <summary>점 (x, y)의 색 (미리 곱한 RGBA 0..1)을 <paramref name="o"/>에.</summary>
        void Sample(double x, double y, int w, int h, double[] o)
        {
            double len, p;
            if (_kind == Kind.Radial)
            {
                double cx = _cx * w, cy = _cy * h;
                double sx = Math.Max(cx, w - cx), sy = Math.Max(cy, h - cy);       // farthest-side의 비율
                double k = Math.Sqrt(2);                                         // 가장 먼 모서리 (sx, sy)를 지나게: (sx / (k sx))² + (sy / (k sy))² = 1
                double rx = sx * k, ry = sy * k;
                len = rx;
                double dx = (x - cx) / rx, dy = (y - cy) / ry;
                p = Math.Sqrt(dx * dx + dy * dy) * rx;
            }
            else
            {
                double t = _angle * Math.PI / 180, sn = Math.Sin(t), cs = Math.Cos(t);
                len = Math.Abs(w * sn) + Math.Abs(h * cs);
                p = (x - w / 2.0) * sn - (y - h / 2.0) * cs + len / 2;
            }
            if (_res == null || _resW != w || _resH != h)
            {
                _res = Resolve(len);
                _resW = w;
                _resH = h;
            }
            Stop[] s = _res;
            int n = s.Length;
            if (_kind == Kind.RepeatingLinear)
            {
                double period = s[n - 1].Pos - s[0].Pos;
                if (period > 0)
                {
                    double m = (p - s[0].Pos) % period;
                    if (m < 0) m += period;
                    p = s[0].Pos + m;
                }
            }
            if (p <= s[0].Pos)
            {
                Put(o, s[0]);
                return;
            }
            if (p >= s[n - 1].Pos)
            {
                Put(o, s[n - 1]);
                return;
            }
            int i = 0;
            while (i + 1 < n && s[i + 1].Pos <= p) i++;
            Stop a = s[i], b = s[i + 1];
            double f = (p - a.Pos) / (b.Pos - a.Pos);
            o[0] = a.R + (b.R - a.R) * f;
            o[1] = a.G + (b.G - a.G) * f;
            o[2] = a.B + (b.B - a.B) * f;
            o[3] = a.A + (b.A - a.A) * f;
        }

        static void Put(double[] o, Stop s)
        {
            o[0] = s.R;
            o[1] = s.G;
            o[2] = s.B;
            o[3] = s.A;
        }

        static bool LooksLikeColor(string s)
        {
            return s.StartsWith("#", StringComparison.Ordinal) || s.StartsWith("rgb", StringComparison.Ordinal) || s.StartsWith("transparent", StringComparison.Ordinal);
        }

        /// <summary>글 앞의 색 하나: [r, g, b (0..1), a (0..1)]. <paramref name="end"/>는 색 다음 글자의 자리.</summary>
        public static double[] Color(string s, out int end)
        {
            if (s.StartsWith("transparent", StringComparison.Ordinal))
            {
                end = "transparent".Length;
                return new double[] { 0, 0, 0, 0 };
            }
            if (s.StartsWith("#", StringComparison.Ordinal))
            {
                int i = 1;
                while (i < s.Length && Uri.IsHexDigit(s[i])) i++;
                end = i;
                string hex = s.Substring(1, i - 1);
                if (hex.Length == 3 || hex.Length == 4)
                {
                    var e = new System.Text.StringBuilder();
                    foreach (char ch in hex) e.Append(ch).Append(ch);
                    hex = e.ToString();
                }
                if (hex.Length != 6 && hex.Length != 8) throw new FormatException("모르는 색: " + s);
                double a = hex.Length == 8 ? Hex(hex, 6) / 255.0 : 1;
                return new[] { Hex(hex, 0) / 255.0, Hex(hex, 2) / 255.0, Hex(hex, 4) / 255.0, a };
            }
            if (s.StartsWith("rgb", StringComparison.Ordinal))
            {
                int open = s.IndexOf('('), close = s.IndexOf(')');
                if (open < 0 || close < open) throw new FormatException("모르는 색: " + s);
                end = close + 1;
                string[] p = s.Substring(open + 1, close - open - 1).Split(',');
                if (p.Length != 3 && p.Length != 4) throw new FormatException("모르는 색: " + s);
                double a = p.Length == 4 ? Num(p[3]) : 1;
                return new[] { Num(p[0]) / 255, Num(p[1]) / 255, Num(p[2]) / 255, Math.Max(0, Math.Min(1, a)) };
            }
            throw new FormatException("모르는 색: " + s);
        }

        static int Hex(string s, int at)
        {
            return int.Parse(s.Substring(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        static double Num(string s)
        {
            return JsNum.Parse(s.Trim());
        }

        static List<string> SplitTop(string s)
        {
            var list = new List<string>();
            int depth = 0, from = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '(') depth++;
                else if (c == ')') depth--;
                else if (c == ',' && depth == 0)
                {
                    list.Add(s.Substring(from, i - from).Trim());
                    from = i + 1;
                }
            }
            list.Add(s.Substring(from).Trim());
            return list;
        }
    }
}
