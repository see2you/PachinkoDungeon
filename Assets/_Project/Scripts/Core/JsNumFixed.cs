using System;
using System.Numerics;
using System.Text;

namespace PD.Core
{
    public static partial class JsNum
    {
        /// <summary>
        /// ECMAScript Number.prototype.toFixed (<c>x.toFixed(f)</c>, f는 0 ~ 100). 값을 정확한 분수로 두고
        /// "n / 10^f − x가 0에 가장 가까운 정수 n, 둘이면 큰 쪽"을 고른다 (그래서 1.005.toFixed(2)는 double 값대로 "1.00").
        /// |x| ≥ 10^21이면 <see cref="ToString(double)"/>, NaN은 "NaN". 음수는 '-'를 붙이고 -0은 '-'가 없다.
        /// 확인: Tests/Golden/u4b_lobby.json의 fixed (V8과 같은 글).
        /// </summary>
        public static string ToFixed(double x, int f)
        {
            if (f < 0 || f > 100) throw new ArgumentOutOfRangeException("f");
            if (double.IsNaN(x)) return "NaN";
            if (Math.Abs(x) >= 1e21) return ToString(x);   // 무한도 여기 (Infinity, -Infinity)
            string sign = "";
            if (x < 0)
            {
                sign = "-";
                x = -x;
            }
            // x = mant × 2^exp (정확히)
            long bits = BitConverter.DoubleToInt64Bits(x);
            int biasedExp = (int)((bits >> 52) & 0x7FF);
            long frac = bits & 0xFFFFFFFFFFFFFL;
            long mant = biasedExp == 0 ? frac : frac | (1L << 52);
            int exp = (biasedExp == 0 ? 1 : biasedExp) - 1075;
            BigInteger scaled = new BigInteger(mant) * BigInteger.Pow(10, f);   // x × 10^f × 2^-exp
            BigInteger n;
            if (exp >= 0) n = scaled << exp;
            else
            {
                // n = floor(x × 10^f + 1/2): 반이면 큰 쪽
                BigInteger den = BigInteger.One << (-exp);
                n = BigInteger.Divide(scaled * 2 + den, den * 2);
            }
            string m = n.IsZero ? "0" : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (f == 0) return sign + m;
            if (m.Length <= f) m = new string('0', f + 1 - m.Length) + m;
            var sb = new StringBuilder(sign.Length + m.Length + 1);
            sb.Append(sign);
            sb.Append(m, 0, m.Length - f);
            sb.Append('.');
            sb.Append(m, m.Length - f, f);
            return sb.ToString();
        }
    }
}
