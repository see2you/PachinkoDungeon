using System;
using System.Collections.Generic;
using System.Numerics;

namespace PD.Core
{
    public static partial class JsNum
    {
        /// <summary>
        /// JS의 <c>Number(글)</c> (ECMAScript StringToNumber). <c>JSON.parse</c>가 수를 읽는 것도 이것과 같은 값이다.
        /// <para>
        /// 런타임의 <c>double.Parse</c>에 기대지 않는다. 유니티의 Mono(IL2CPP도 같은 BCL)는 <c>double.Parse</c>가 정확히 반올림하지 않아
        /// 표의 소수 18,659개 가운데 14개가 마지막 비트 하나 다르게 읽혔다 (예: <c>14.8441343181673</c>, <c>5084.805726795184</c>).
        /// .NET 8은 맞게 읽는다. 여기서는 십진수를 BigInteger의 분수로 정확히 두고 가장 가까운 double로(반이면 짝수 쪽) 반올림한다.
        /// </para>
        /// 받는 글: 앞뒤 빈칸(JS의 빈칸과 줄바꿈), 빈 글은 0, <c>[+-]</c> 십진수(<c>1</c>, <c>1.</c>, <c>.5</c>, <c>1e-7</c>), <c>[+-]Infinity</c>,
        /// <c>0x</c>·<c>0o</c>·<c>0b</c> 정수. 그 밖은 NaN.
        /// </summary>
        public static double Parse(string s)
        {
            if (s == null) return double.NaN;
            int a = 0, b = s.Length;
            while (a < b && IsJsSpace(s[a])) a++;
            while (b > a && IsJsSpace(s[b - 1])) b--;
            if (a == b) return 0;
            int i = a;
            char c0 = s[i];
            if (b - a > 2 && c0 == '0')
            {
                char x = s[i + 1];
                int radix = x == 'x' || x == 'X' ? 16 : x == 'o' || x == 'O' ? 8 : x == 'b' || x == 'B' ? 2 : 0;
                if (radix != 0) return ParseRadix(s, i + 2, b, radix);
            }
            bool neg = false;
            if (c0 == '+' || c0 == '-')
            {
                neg = c0 == '-';
                i++;
            }
            if (b - i == 8 && string.CompareOrdinal(s, i, "Infinity", 0, 8) == 0) return neg ? double.NegativeInfinity : double.PositiveInfinity;

            // 십진수: 자릿수(점 앞뒤), 지수
            int intStart = i;
            while (i < b && IsDigit(s[i])) i++;
            int intEnd = i;
            int fracStart = i, fracEnd = i;
            if (i < b && s[i] == '.')
            {
                i++;
                fracStart = i;
                while (i < b && IsDigit(s[i])) i++;
                fracEnd = i;
            }
            if (intEnd == intStart && fracEnd == fracStart) return double.NaN;   // 자릿수가 하나도 없다
            long exp = 0;
            if (i < b && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                bool eneg = false;
                if (i < b && (s[i] == '+' || s[i] == '-'))
                {
                    eneg = s[i] == '-';
                    i++;
                }
                int es = i;
                while (i < b && IsDigit(s[i]))
                {
                    if (exp < 1000000000L) exp = exp * 10 + (s[i] - '0');   // 그보다 크면 어차피 무한이나 0이다
                    i++;
                }
                if (i == es) return double.NaN;
                if (eneg) exp = -exp;
            }
            if (i != b) return double.NaN;
            return FromDecimal(neg, s, intStart, intEnd, fracStart, fracEnd, exp);
        }

        static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        /// <summary>JS의 StrWhiteSpaceChar: 빈칸(TAB, VT, FF, SP, NBSP, ZWNBSP, 유니코드 Zs)과 줄바꿈(LF, CR, LS, PS).</summary>
        static bool IsJsSpace(char c)
        {
            switch (c)
            {
                case '\t': case '\v': case '\f': case ' ': case '\u00A0': case '\uFEFF':
                case '\n': case '\r': case '\u2028': case '\u2029':
                    return true;
            }
            return c > 127 && char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.SpaceSeparator;
        }

        static double ParseRadix(string s, int i, int b, int radix)
        {
            if (i == b) return double.NaN;
            BigInteger v = BigInteger.Zero;
            for (; i < b; i++)
            {
                char c = s[i];
                int d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'z' ? c - 'a' + 10 : c >= 'A' && c <= 'Z' ? c - 'A' + 10 : 99;
                if (d >= radix) return double.NaN;
                v = v * radix + d;
            }
            return RoundRatio(false, v, BigInteger.One);
        }

        static readonly Dictionary<long, BigInteger> Pow10Cache = new Dictionary<long, BigInteger>();

        static BigInteger Pow10(long n)
        {
            lock (Pow10Cache)
            {
                BigInteger p;
                if (!Pow10Cache.TryGetValue(n, out p))
                {
                    p = BigInteger.Pow(10, (int)n);
                    Pow10Cache[n] = p;
                }
                return p;
            }
        }

        /// <summary>
        /// 자릿수(s의 [intStart, intEnd) 정수 부분과 [fracStart, fracEnd) 소수 부분) × 10^exp를 가장 가까운 double로.
        /// </summary>
        static double FromDecimal(bool neg, string s, int intStart, int intEnd, int fracStart, int fracEnd, long exp)
        {
            // 자릿수를 하나로 모으고 앞의 0, 뒤의 0을 뗀다
            var digits = new System.Text.StringBuilder(intEnd - intStart + fracEnd - fracStart);
            digits.Append(s, intStart, intEnd - intStart);
            digits.Append(s, fracStart, fracEnd - fracStart);
            long e10 = exp - (fracEnd - fracStart);
            int lo = 0, hi = digits.Length;
            while (lo < hi && digits[lo] == '0') lo++;
            while (hi > lo && digits[hi - 1] == '0')
            {
                hi--;
                e10++;
            }
            if (lo == hi) return neg ? -0.0 : 0.0;
            int nd = hi - lo;
            // 값은 [10^(nd+e10-1), 10^(nd+e10)) 안에 있다
            if (nd + e10 > 310) return neg ? double.NegativeInfinity : double.PositiveInfinity;
            if (nd + e10 <= -324) return neg ? -0.0 : 0.0;     // 10^-324 < 가장 작은 수의 반 (2.47e-324)
            if (nd <= 15 && e10 >= 0 && nd + e10 <= 15)
            {
                // 10^15보다 작은 정수: long으로 정확하고 double로도 정확하다
                long v = 0;
                for (int k = lo; k < hi; k++) v = v * 10 + (digits[k] - '0');
                for (long k = 0; k < e10; k++) v *= 10;
                return neg ? -(double)v : v;
            }
            // 자릿수를 18자리씩 정수로 (런타임의 BigInteger.Parse에도 기대지 않는다)
            BigInteger d = BigInteger.Zero;
            for (int k = lo; k < hi;)
            {
                int take = Math.Min(18, hi - k);
                long chunk = 0;
                for (int m = 0; m < take; m++) chunk = chunk * 10 + (digits[k + m] - '0');
                d = d * Pow10(take) + chunk;
                k += take;
            }
            if (e10 >= 0) return RoundRatio(neg, d * Pow10(e10), BigInteger.One);
            return RoundRatio(neg, d, Pow10(-e10));
        }

        static int BitLength(BigInteger x)
        {
            byte[] b = x.ToByteArray();   // 작은 쪽 먼저, 2의 보수 (양수라 맨 위에 0이 붙을 수 있다)
            int i = b.Length - 1;
            while (i > 0 && b[i] == 0) i--;
            int top = b[i], bits = 0;
            while (top != 0)
            {
                bits++;
                top >>= 1;
            }
            return i * 8 + bits;
        }

        static readonly BigInteger Two52 = BigInteger.One << 52;
        static readonly BigInteger Two53 = BigInteger.One << 53;

        /// <summary>num / den (둘 다 양수)를 가장 가까운 double로 (반이면 끝 비트가 짝수인 쪽, IEEE 754 기본 반올림).</summary>
        static double RoundRatio(bool neg, BigInteger num, BigInteger den)
        {
            if (num.IsZero) return neg ? -0.0 : 0.0;
            // q = floor(num × 2^s / den)가 [2^52, 2^53) 안에 들도록 s를 고른다
            int s = 53 - (BitLength(num) - BitLength(den));
            BigInteger q, r, dd;
            Divide(num, den, s, out q, out r, out dd);
            if (q >= Two53)
            {
                s--;
                Divide(num, den, s, out q, out r, out dd);
            }
            long e = 52 - (long)s;                       // 값 = (q / 2^52) × 2^e
            if (e < -1022)
            {
                // 아주 작은 수(subnormal): 값 = q × 2^-1074, q < 2^52
                Divide(num, den, 1074, out q, out r, out dd);
                q = RoundHalfEven(q, r, dd);
                double sub = BitConverter.Int64BitsToDouble((long)(ulong)q);   // q가 2^52가 되면 가장 작은 정상수의 비트와 같다
                return neg ? -sub : sub;
            }
            q = RoundHalfEven(q, r, dd);
            if (q == Two53)
            {
                q = Two52;
                e++;
            }
            if (e > 1023) return neg ? double.NegativeInfinity : double.PositiveInfinity;
            long bits = ((e + 1023) << 52) | (long)((ulong)q - (1UL << 52));
            double v = BitConverter.Int64BitsToDouble(bits);
            return neg ? -v : v;
        }

        static void Divide(BigInteger num, BigInteger den, int s, out BigInteger q, out BigInteger r, out BigInteger d)
        {
            BigInteger n = num;
            d = den;
            if (s >= 0) n = n << s;
            else d = d << -s;
            q = BigInteger.DivRem(n, d, out r);
        }

        static BigInteger RoundHalfEven(BigInteger q, BigInteger r, BigInteger d)
        {
            int cmp = (r << 1).CompareTo(d);
            if (cmp > 0 || (cmp == 0 && !q.IsEven)) return q + 1;
            return q;
        }
    }
}
