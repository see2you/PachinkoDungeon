using System;

namespace PD.Game
{
    /// <summary>
    /// CSS의 움직임과 맞춤 가운데 화면이 손으로 그리는 것 (UI Toolkit의 USS에는 @keyframes와 object-fit이 없다).
    /// 확인: Tests/Golden/u4c_intro.json의 anim (Chromium의 Web Animations로 때를 맞춰 읽은 값).
    /// </summary>
    public static class CssAnim
    {
        /// <summary>CSS <c>cubic-bezier(x1, y1, x2, y2)</c>: 진행 x(0..1)의 값 y. x에서 t를 찾고(뉴턴, 안 되면 반으로 나누기) y(t).</summary>
        public static double CubicBezier(double x1, double y1, double x2, double y2, double x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            double cx = 3 * x1, bx = 3 * (x2 - x1) - cx, ax = 1 - cx - bx;
            double cy = 3 * y1, by = 3 * (y2 - y1) - cy, ay = 1 - cy - by;
            double t = x;
            for (int i = 0; i < 8; i++)
            {
                double fx = ((ax * t + bx) * t + cx) * t - x;
                if (Math.Abs(fx) < 1e-12) return ((ay * t + by) * t + cy) * t;
                double d = (3 * ax * t + 2 * bx) * t + cx;
                if (Math.Abs(d) < 1e-9) break;
                t -= fx / d;
            }
            double lo = 0, hi = 1;
            t = x;
            for (int i = 0; i < 100; i++)
            {
                double fx = ((ax * t + bx) * t + cx) * t;
                if (Math.Abs(fx - x) < 1e-12) break;
                if (fx < x) lo = t;
                else hi = t;
                t = (lo + hi) / 2;
            }
            return ((ay * t + by) * t + cy) * t;
        }

        /// <summary>CSS <c>ease</c> = <c>cubic-bezier(.25, .1, .25, 1)</c> (animation-timing-function, transition의 기본).</summary>
        public static double Ease(double x)
        {
            return CubicBezier(0.25, 0.1, 0.25, 1, x);
        }

        /// <summary>로딩의 점 i (0, 1, 2)가 로딩을 켠 지 <paramref name="ms"/> 뒤에 보이는 것.</summary>
        public struct Dot
        {
            public double Opacity;
            /// <summary>위아래 (px, 위가 -).</summary>
            public double Y;
        }

        /// <summary>
        /// <c>#load .dots i { opacity: .3; animation: bob 1.1s infinite }</c>, 둘째 .15s · 셋째 .3s 늦춤,
        /// <c>@keyframes bob { 0%, 100% { opacity: .25; translateY(0) } 50% { opacity: 1; translateY(-5px) } }</c> (구간마다 ease).
        /// 늦추는 동안은 움직임이 없다 (opacity .3, 제자리).
        /// </summary>
        public static Dot LoadDot(int i, double ms)
        {
            double delay = i == 1 ? 150 : i == 2 ? 300 : 0, local = ms - delay;
            if (local < 0) return new Dot { Opacity = 0.3, Y = 0 };
            double f = local % 1100 / 1100;
            if (f < 0.5)
            {
                double e = Ease(f / 0.5);
                return new Dot { Opacity = 0.25 + (1 - 0.25) * e, Y = -5 * e };
            }
            else
            {
                double e = Ease((f - 0.5) / 0.5);
                return new Dot { Opacity = 1 + (0.25 - 1) * e, Y = -5 + 5 * e };
            }
        }

        /// <summary>
        /// 막대의 줄무늬 (<c>#load .lbar i</c>의 앞 겹)가 오른쪽으로 간 px: <c>animation: load-polish .8s linear infinite</c>,
        /// <c>@keyframes load-polish { to { background-position: 44px 0, 0 0 } }</c>.
        /// </summary>
        public static double Stripe(double ms)
        {
            if (ms < 0) return 0;
            return 44 * (ms % 800 / 800);
        }

        /// <summary>
        /// <c>object-fit: cover; object-position: px py</c>: 그림(iw × ih)을 상자(bw × bh)에 비율을 지켜 가득 채운 자리 [x, y, w, h].
        /// px, py는 0..1 (50% → 0.5). 인트로는 50% 23%, 로딩은 50% 50%.
        /// </summary>
        public static double[] Cover(double iw, double ih, double bw, double bh, double px, double py)
        {
            double s = Math.Max(bw / iw, bh / ih), w = iw * s, h = ih * s;
            return new[] { (bw - w) * px, (bh - h) * py, w, h };
        }
    }

    /// <summary>인트로와 로딩의 글 (HTML index.html의 <c>#intro</c>, <c>#load</c>). 확인: u4c_intro.json의 text.</summary>
    public static class IntroText
    {
        public const string Title1 = "모여라";
        /// <summary>둘째 줄 (복숭아색 <c>--intro-peach</c>).</summary>
        public const string Title2 = "용자들";
        public const string Sub = "용자를 모아, 구슬을 굴려라";
        public const string Tap = "화면을 누르면 시작";
        public const string Legal = "ⓒ 2026 · 18세 이용가";
        public const string LoadTitle = "불러오는 중";
        public const string Pct0 = "0%";

        /// <summary>
        /// 팁의 HTML(<c>innerHTML</c>)을 UI Toolkit의 글(rich text)로: <c>&lt;b&gt;…&lt;/b&gt;</c>는 굵고 금색(<c>#load .ltip b { color: #e6c272 }</c>).
        /// 다른 꺾쇠는 글자 그대로 둔다.
        /// </summary>
        public static string TipRich(string html)
        {
            var sb = new System.Text.StringBuilder();
            int i = 0;
            while (i < html.Length)
            {
                if (string.CompareOrdinal(html, i, "<b>", 0, 3) == 0)
                {
                    sb.Append("<b><color=#E6C272>");
                    i += 3;
                }
                else if (string.CompareOrdinal(html, i, "</b>", 0, 4) == 0)
                {
                    sb.Append("</color></b>");
                    i += 4;
                }
                else if (html[i] == '<')
                {
                    sb.Append("<noparse><</noparse>");
                    i++;
                }
                else
                {
                    sb.Append(html[i]);
                    i++;
                }
            }
            return sb.ToString();
        }
    }
}

namespace PD.Game
{
    /// <summary>
    /// 인트로와 로딩의 그라데이션과 배경 (HTML index.html의 CSS 글 그대로). 화면은 <see cref="CssGradient.Render"/>로 그림을 만들어 깐다.
    /// 확인: u4c_intro.json의 grad (Chromium이 같은 글로 그린 화소).
    /// </summary>
    public static class IntroArt
    {
        /// <summary><c>#intro .veil</c> (390 × 760). var(--intro-night)는 #171b40.</summary>
        public const string IntroVeil = "radial-gradient(ellipse at 15% 22%, #c8b5fb31, transparent 55%), linear-gradient(180deg, #222c6a26, transparent 24%, transparent 37%, #29254c85 53%, #171b40 76%, #202751 100%)";
        /// <summary><c>#load .veil</c> (390 × 760).</summary>
        public const string LoadVeil = "linear-gradient(180deg, rgba(5, 8, 22, .6), rgba(5, 8, 22, .95))";
        /// <summary><c>#intro .tap</c>의 바탕 (262 × 54).</summary>
        public const string Tap = "linear-gradient(180deg, #fff1c7, #ffd281)";
        /// <summary><c>#load .lbar i</c>의 뒤 겹 (막대 안쪽 318 × 10).</summary>
        public const string BarGold = "linear-gradient(180deg, #1d2a5e, #e6c272 46%, #b88a3a)";
        /// <summary><c>#load .lbar i</c>의 앞 겹 (<c>background-size: 44px 100%</c>: 44 × 10 조각이 가로로 되풀이).</summary>
        public const string BarStripe = "repeating-linear-gradient(118deg, transparent 0 9px, #f6ecd650 10px 12px, transparent 13px 20px)";
        /// <summary><c>#load .lbar i::after</c> (오른쪽 끝 9 × 10).</summary>
        public const string BarTip = "linear-gradient(90deg, transparent, #f6ecd6)";

        public const int FrameW = 390, FrameH = 760;
        public const int TapW = 262, TapH = 54;
        /// <summary>막대의 안쪽 (<c>.lbar</c> 322 × 14에서 테두리 2px를 뺀 것).</summary>
        public const int BarW = 318, BarH = 10;
        public const int StripeTile = 44;
        public const int TipW = 9;

        /// <summary><c>#intro .bg { object-position: 50% 23%; opacity: .92 }</c></summary>
        public const double IntroBgX = 0.5, IntroBgY = 0.23, IntroBgOpacity = 0.92;
        /// <summary><c>#load .bg { opacity: .3 }</c> (object-position은 기본 50% 50%).</summary>
        public const double LoadBgX = 0.5, LoadBgY = 0.5, LoadBgOpacity = 0.3;
    }
}
