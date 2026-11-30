using System;
using System.Numerics;
using System.Text;

namespace PD.Core
{
    /// <summary>
    /// JS의 수(number, 곧 double)를 다루는 규칙 몇 가지를 HTML과 똑같이 한다.
    /// HTML의 규칙 코드는 수를 글자로 바꿔 열쇠로 쓰거나(<c>byKey</c>, <c>grade + '_' + level</c>),
    /// <c>&gt;&gt;&gt; 0</c>, <c>| 0</c>으로 정수로 바꾼다. 유니티 쪽도 같은 글자와 같은 정수가 나와야 한다.
    /// 런타임(.NET, Mono, IL2CPP)마다 다른 <c>double.ToString</c>에 기대지 않으려고 글자 바꾸기는 직접 계산한다.
    /// </summary>
    public static partial class JsNum
    {
        const double TwoPow32 = 4294967296.0;

        /// <summary>ECMAScript ToUint32 (<c>x &gt;&gt;&gt; 0</c>).</summary>
        public static uint ToUint32(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return 0u;
            double t = Math.Truncate(x);
            double m = t % TwoPow32;          // fmod는 정확하다
            if (m < 0) m += TwoPow32;         // m은 (-2^32, 0) 안의 정수라 더해도 정확하다
            return (uint)m;
        }

        /// <summary>ECMAScript ToInt32 (<c>x | 0</c>).</summary>
        public static int ToInt32(double x)
        {
            return unchecked((int)ToUint32(x));
        }

        /// <summary>
        /// ECMAScript Number::toString (<c>String(x)</c>, <c>'' + x</c>). 가장 짧게, 같은 길이면 가장 가깝게, 그래도 둘이면 짝수 끝자리.
        /// V8과 같은 글자를 낸다 (테스트: <c>Tests/Golden/u2a_rng.json</c>의 <c>numToString</c>).
        /// </summary>
        public static string ToString(double x)
        {
            if (double.IsNaN(x)) return "NaN";
            if (x == 0) return "0";            // -0도 "0"
            if (double.IsPositiveInfinity(x)) return "Infinity";
            if (double.IsNegativeInfinity(x)) return "-Infinity";
            if (x < 0) return "-" + ToString(-x);

            string digits;
            int n;
            ShortestDigits(x, out digits, out n);
            return Format(digits, n);
        }

        /// <summary>
        /// 양의 유한 double의 가장 짧은 십진 자릿수. 값 = 0.d1d2...dk × 10^n.
        /// Steele &amp; White / Dragon4의 free-format을 BigInteger로 정확하게 한다 (V8의 bignum-dtoa와 같은 판단).
        /// </summary>
        static void ShortestDigits(double v, out string digits, out int n)
        {
            long bits = BitConverter.DoubleToInt64Bits(v);
            int biasedExp = (int)((bits >> 52) & 0x7FF);
            long frac = bits & 0xFFFFFFFFFFFFFL;
            long f;
            int e;
            if (biasedExp == 0) { f = frac; e = -1074; }
            else { f = frac | (1L << 52); e = biasedExp - 1075; }

            bool even = (f & 1) == 0;                       // 짝수면 경계가 반올림으로 v에 붙는다 (포함)
            bool lowerCloser = frac == 0 && biasedExp > 1;  // 2의 거듭제곱이면 아래 이웃이 더 가깝다

            BigInteger r, s, mPlus, mMinus;
            if (e >= 0)
            {
                BigInteger be = BigInteger.Pow(2, e);
                if (!lowerCloser) { r = f * be * 2; s = 2; mPlus = be; mMinus = be; }
                else { r = f * be * 4; s = 4; mPlus = be * 2; mMinus = be; }
            }
            else
            {
                if (!lowerCloser) { r = (BigInteger)f * 2; s = BigInteger.Pow(2, 1 - e); mPlus = 1; mMinus = 1; }
                else { r = (BigInteger)f * 4; s = BigInteger.Pow(2, 2 - e); mPlus = 2; mMinus = 1; }
            }

            // k를 어림하고 맞춘다: 10^(k-1) <= 위 경계 < 10^k (포함이면 <=를 따른다)
            int k = (int)Math.Ceiling(Math.Log10(v) - 1e-10);
            if (k >= 0) s *= BigInteger.Pow(10, k);
            else { BigInteger p = BigInteger.Pow(10, -k); r *= p; mPlus *= p; mMinus *= p; }
            while (true)
            {
                BigInteger hi = r + mPlus;
                int c = hi.CompareTo(s);
                if (even ? c >= 0 : c > 0) { s *= 10; k++; continue; }
                int c10 = (hi * 10).CompareTo(s);
                if (even ? c10 < 0 : c10 <= 0) { r *= 10; mPlus *= 10; mMinus *= 10; k--; continue; }
                break;
            }

            var sb = new StringBuilder(20);
            while (true)
            {
                r *= 10; mPlus *= 10; mMinus *= 10;
                BigInteger rem;
                int d = (int)BigInteger.DivRem(r, s, out rem);
                r = rem;
                int cLow = r.CompareTo(mMinus);
                int cHigh = (r + mPlus).CompareTo(s);
                bool low = even ? cLow <= 0 : cLow < 0;
                bool high = even ? cHigh >= 0 : cHigh > 0;
                if (!low && !high) { sb.Append((char)('0' + d)); continue; }
                if (low && !high) { }
                else if (high && !low) d++;
                else
                {
                    int c2 = (r * 2).CompareTo(s);
                    if (c2 > 0 || (c2 == 0 && (d & 1) == 1)) d++;
                }
                if (d == 10) { AppendWithCarry(sb, ref k); }
                else sb.Append((char)('0' + d));
                break;
            }
            // 끝의 0을 뗀다 (값은 그대로)
            int len = sb.Length;
            while (len > 1 && sb[len - 1] == '0') len--;
            digits = sb.ToString(0, len);
            n = k;
        }

        /// <summary>마지막 자리가 10이 된 때의 올림. 정상이면 일어나지 않지만 막아 둔다.</summary>
        static void AppendWithCarry(StringBuilder sb, ref int k)
        {
            int i = sb.Length - 1;
            while (i >= 0 && sb[i] == '9') { sb[i] = '0'; i--; }
            if (i < 0) { sb.Insert(0, '1'); k++; }
            else sb[i] = (char)(sb[i] + 1);
            sb.Append('0');
        }

        /// <summary>ECMAScript Number::toString의 모양 (값 = 0.digits × 10^n).</summary>
        static string Format(string digits, int n)
        {
            int k = digits.Length;
            if (k <= n && n <= 21) return digits + new string('0', n - k);
            if (0 < n && n <= 21) return digits.Substring(0, n) + "." + digits.Substring(n);
            if (-6 < n && n <= 0) return "0." + new string('0', -n) + digits;
            int exp = n - 1;
            string sign = exp < 0 ? "-" : "+";
            string tail = (exp < 0 ? -exp : exp).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (k == 1) return digits + "e" + sign + tail;
            return digits.Substring(0, 1) + "." + digits.Substring(1) + "e" + sign + tail;
        }
    }
}
