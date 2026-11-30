using System;

namespace PD.Core
{
    public static partial class JsMath
    {
        /// <summary>
        /// JS <c>Math.pow(x, y)</c> (<c>x ** y</c>)를 V8(node)과 비트까지 같게 한다.
        /// V8은 모든 기계에서 자기 안의 <c>v8::base::ieee754::pow</c>(fdlibm의 <c>__ieee754_pow</c>를 옮긴 것, 한 줄이 다르다. 아래)를 쓴다.
        /// C#의 <c>Math.Pow</c>는 런타임의 C 라이브러리에 따라 마지막 자리가 다르고(glibc와 node는 약 7%의 입력에서 다르다),
        /// fdlibm 그대로도 node와 약 2.4%에서 다르다. 그래서 V8의 것을 더하기, 빼기, 곱하기, 나누기, 제곱근만으로 옮겼다
        /// (node 22의 기계어를 읽어 식의 차례를 맞췄다).
        /// 규칙에서는 계정 레벨이 표의 마지막 줄을 넘었을 때의 보너스와 끝없는 탑의 500챕터 뒤 배율에 쓴다.
        /// 확인: Tests/Golden/u2d_rules.json의 pow (node가 낸 값과 한 비트도 다르지 않은지).
        /// </summary>
        public static double Pow(double x, double y)
        {
            int hx = HighWord(x), hy = HighWord(y);
            uint lx = LowWord(x), ly = LowWord(y);
            int ix = hx & 0x7fffffff, iy = hy & 0x7fffffff;

            // y가 ±0: x**0 = 1
            if ((iy | (int)ly) == 0) return 1.0;

            // ±NaN이 있으면 x + y
            if (ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0) || iy > 0x7ff00000 || (iy == 0x7ff00000 && ly != 0))
                return x + y;

            // x < 0일 때 y가 정수인가: 0 정수 아님, 1 홀수, 2 짝수
            int yisint = 0;
            if (hx < 0)
            {
                if (iy >= 0x43400000) yisint = 2;
                else if (iy >= 0x3ff00000)
                {
                    int k = (iy >> 20) - 0x3ff;
                    if (k > 20)
                    {
                        uint j = ly >> (52 - k);
                        if ((j << (52 - k)) == ly) yisint = 2 - (int)(j & 1);
                    }
                    else if (ly == 0)
                    {
                        int j = iy >> (20 - k);
                        if ((j << (20 - k)) == iy) yisint = 2 - (j & 1);
                    }
                }
            }

            // y의 특별한 값
            if (ly == 0)
            {
                if (iy == 0x7ff00000)
                {
                    // y가 ±무한
                    if (((ix - 0x3ff00000) | (int)lx) == 0) return y - y;   // (±1)**±무한은 NaN
                    if (ix >= 0x3ff00000) return hy >= 0 ? y : 0.0;      // |x| > 1
                    return hy < 0 ? -y : 0.0;                             // |x| < 1
                }
                if (iy == 0x3ff00000)
                {
                    // y가 ±1
                    return hy < 0 ? 1.0 / x : x;
                }
                if (hy == 0x40000000) return x * x;   // y가 2
                if (hy == 0x3fe00000)
                {
                    // y가 0.5
                    if (hx >= 0) return Math.Sqrt(x);
                }
            }

            double ax = Math.Abs(x);
            double z;
            // x의 특별한 값
            if (lx == 0)
            {
                if (ix == 0x7ff00000 || ix == 0 || ix == 0x3ff00000)
                {
                    z = ax;                       // x가 ±0, ±무한, ±1
                    if (hy < 0) z = 1.0 / z;
                    if (hx < 0)
                    {
                        if (((ix - 0x3ff00000) | yisint) == 0) z = (z - z) / (z - z);   // (-1)**정수 아님은 NaN
                        else if (yisint == 1) z = -z;
                    }
                    return z;
                }
            }

            int n = (hx >> 31) + 1;

            // (x<0)**(정수 아님)은 NaN
            if ((n | yisint) == 0) return (x - x) / (x - x);

            double s = 1.0;   // 결과의 부호
            if ((n | (yisint - 1)) == 0) s = -1.0;

            double t1, t2;
            if (iy > 0x41e00000)
            {
                // |y| > 2^31
                if (iy > 0x43f00000)
                {
                    // |y| > 2^64: 반드시 넘치거나 0이 된다
                    if (ix <= 0x3fefffff) return hy < 0 ? PwHuge * PwHuge : PwTiny * PwTiny;
                    if (ix >= 0x3ff00000) return hy > 0 ? PwHuge * PwHuge : PwTiny * PwTiny;
                }
                if (ix < 0x3fefffff) return hy < 0 ? s * PwHuge * PwHuge : s * PwTiny * PwTiny;
                if (ix > 0x3ff00000) return hy > 0 ? s * PwHuge * PwHuge : s * PwTiny * PwTiny;
                // |1 - x| ≤ 2^-20: log(x)를 x - x^2/2 + x^3/3 - x^4/4로
                double t = ax - 1.0;
                double w = (t * t) * (0.5 - t * (PwOneThird - t * 0.25));
                double u = PwIvln2H * t;
                double v = t * PwIvln2L - w * PwIvln2;
                t1 = WithLowZero(u + v);
                t2 = v - (t1 - u);
            }
            else
            {
                n = 0;
                // 아주 작은 수(비정규)
                if (ix < 0x00100000)
                {
                    ax *= PwTwo53;
                    n -= 53;
                    ix = HighWord(ax);
                }
                n += (ix >> 20) - 0x3ff;
                int j = ix & 0x000fffff;
                // 구간 정하기
                ix = j | 0x3ff00000;
                int k;
                if (j <= 0x3988E) k = 0;          // |x| < sqrt(3/2)
                else if (j < 0xBB67A) k = 1;      // |x| < sqrt(3)
                else
                {
                    k = 0;
                    n += 1;
                    ix -= 0x00100000;
                }
                ax = FromWords(ix, LowWord(ax));

                // ss = s_h + s_l = (x - 1)/(x + 1) 또는 (x - 1.5)/(x + 1.5)
                double bpk = k == 0 ? 1.0 : 1.5;
                double u = ax - bpk;
                double v = 1.0 / (ax + bpk);
                double ss = u * v;
                double s_h = WithLowZero(ss);
                // t_h = ax + bp[k]의 높은 쪽
                double t_h = FromWords(((ix >> 1) | 0x20000000) + 0x00080000 + (k << 18), 0);
                double t_l = ax - (t_h - bpk);
                double s_l = v * ((u - s_h * t_h) - s_h * t_l);
                // log(ax)
                double s2 = ss * ss;
                double r = s2 * s2 * (PwL1 + s2 * (PwL2 + s2 * (PwL3 + s2 * (PwL4 + s2 * (PwL5 + s2 * PwL6)))));
                r += s_l * (s_h + ss);
                s2 = s_h * s_h;
                t_h = WithLowZero(3.0 + s2 + r);
                t_l = r - ((t_h - 3.0) - s2);
                // u + v = ss*(1 + ...)
                u = s_h * t_h;
                v = s_l * t_h + t_l * ss;
                // 2/(3log2)*(ss + ...)
                double p_h0 = WithLowZero(u + v);
                double p_l0 = v - (p_h0 - u);
                double z_h = PwCpH * p_h0;
                double dpl = k == 0 ? 0.0 : PwDpL1;
                double dph = k == 0 ? 0.0 : PwDpH1;
                double z_l = PwCpL * p_h0 + p_l0 * PwCp + dpl;
                // log2(ax) = n + dp_h + z_h + z_l
                double t = n;
                t1 = WithLowZero(((z_h + z_l) + dph) + t);
                t2 = z_l - (((t1 - t) - dph) - z_h);
            }

            // y를 y1 + y2로 나눠 (y1 + y2)*(t1 + t2)
            double y1 = WithLowZero(y);
            double p_l = (y - y1) * t1 + y * t2;
            double p_h = y1 * t1;
            z = p_l + p_h;
            int jz = HighWord(z);
            int iz = (int)LowWord(z);
            if (jz >= 0x40900000)
            {
                // z ≥ 1024
                if (((jz - 0x40900000) | iz) != 0) return s * PwHuge * PwHuge;
                if (p_l + PwOvt > z - p_h) return s * PwHuge * PwHuge;
            }
            else if ((jz & 0x7fffffff) >= 0x4090cc00)
            {
                // z ≤ -1075
                if (((jz - unchecked((int)0xc090cc00)) | iz) != 0) return s * PwTiny * PwTiny;
                if (p_l <= z - p_h) return s * PwTiny * PwTiny;
            }

            // 2**(p_h + p_l)
            int i = jz & 0x7fffffff;
            int kk = (i >> 20) - 0x3ff;
            int nn = 0;
            if (i > 0x3fe00000)
            {
                // |z| > 0.5면 n = [z + 0.5]
                nn = jz + (0x00100000 >> (kk + 1));
                kk = ((nn & 0x7fffffff) >> 20) - 0x3ff;
                double tt = FromWords(nn & ~(0x000fffff >> kk), 0);
                nn = ((nn & 0x000fffff) | 0x00100000) >> (20 - kk);
                if (jz < 0) nn = -nn;
                p_h -= tt;
            }
            double t3 = WithLowZero(p_l + p_h);
            double u3 = t3 * PwLg2H;
            double v3 = (p_l - (t3 - p_h)) * PwLg2 + t3 * PwLg2L;
            z = u3 + v3;
            double w3 = v3 - (z - u3);
            double t4 = z * z;
            double t5 = z - t4 * (PwP1 + t4 * (PwP2 + t4 * (PwP3 + t4 * (PwP4 + t4 * PwP5))));
            // V8은 fdlibm의 r = (z*t1)/(t1 - two) - (w + z*w)를 r = Divide(z*t1, (t1 - two) - (w + z*w))로 적었다 (괄호가 옮겨졌다).
            // 그래서 fdlibm(자바의 StrictMath.pow 등)과 약 2.4%의 입력에서 끝자리가 다르다. node와 같게 V8의 식을 그대로 쓴다.
            double r3 = V8Divide(z * t5, (t5 - 2.0) - (w3 + z * w3));
            z = 1.0 - (r3 - z);
            int jr = HighWord(z);
            jr += (int)((uint)nn << 20);
            if ((jr >> 20) <= 0) z = ScalbnOnce(z, nn);   // 비정규 결과
            else z = FromWords(jr, LowWord(z));
            return s * z;
        }

        /// <summary>V8의 <c>base::Divide(x, y)</c>: y가 0이 아니면 x / y. 0이면 x가 0이나 NaN일 때 NaN, x ≥ 0이면 +무한, 아니면 -무한.</summary>
        static double V8Divide(double x, double y)
        {
            if (y != 0) return x / y;
            if (x == 0 || double.IsNaN(x)) return double.NaN;
            return x >= 0 ? double.PositiveInfinity : double.NegativeInfinity;
        }

        /// <summary>
        /// fdlibm의 <c>scalbn(x, n)</c>: x × 2^n을 한 번만 반올림한다 (결과가 비정규일 때 지수를 54 올려 놓고 2^-54를 곱한다).
        /// </summary>
        static double ScalbnOnce(double x, int n)
        {
            int hx = HighWord(x);
            uint lx = LowWord(x);
            int k = (hx & 0x7ff00000) >> 20;
            if (k == 0)
            {
                if ((lx | (uint)(hx & 0x7fffffff)) == 0) return x;   // ±0
                x *= PwTwo54;
                hx = HighWord(x);
                k = ((hx & 0x7ff00000) >> 20) - 54;
                if (n < -50000) return PwTiny * x;
            }
            if (k == 0x7ff) return x + x;   // NaN, 무한
            k = k + n;
            if (k > 0x7fe) return PwHuge * CopySign(PwHuge, x);
            if (k > 0) return FromWords((hx & unchecked((int)0x800fffff)) | (k << 20), LowWord(x));
            if (k <= -54)
            {
                if (n > 50000) return PwHuge * CopySign(PwHuge, x);
                return PwTiny * CopySign(PwTiny, x);
            }
            k += 54;
            x = FromWords((hx & unchecked((int)0x800fffff)) | (k << 20), LowWord(x));
            return x * PwTwom54;
        }

        static double CopySign(double mag, double sign)
        {
            long m = BitConverter.DoubleToInt64Bits(mag) & 0x7fffffffffffffffL;
            long s = BitConverter.DoubleToInt64Bits(sign) & unchecked((long)0x8000000000000000UL);
            return BitConverter.Int64BitsToDouble(m | s);
        }

        static readonly double PwDpH1 = H(0x3FE2B803, 0x40000000);     // 5.84962487220764160156e-01
        static readonly double PwDpL1 = H(0x3E4CFDEB, 0x43CFD006);     // 1.35003920212974897128e-08
        static readonly double PwTwo53 = H(0x43400000, 0);              // 9007199254740992
        static readonly double PwTwo54 = H(0x43500000, 0);
        static readonly double PwTwom54 = H(0x3C900000, 0);
        // 글로 적은 소수는 컴파일러가 읽는다 (mcs는 Mono의 double.Parse를 써 끝자리가 틀릴 수 있다). 그래서 비트로 적는다
        static readonly double PwHuge = H(0x7E37E43C, 0x8800759C);    // 1.0e300
        static readonly double PwTiny = H(0x01A56E1F, 0xC2F8F359);    // 1.0e-300
        static readonly double PwOneThird = H(0x3FD55555, 0x55555555); // 0.3333333333333333333333
        static readonly double PwL1 = H(0x3FE33333, 0x33333303);
        static readonly double PwL2 = H(0x3FDB6DB6, 0xDB6FABFF);
        static readonly double PwL3 = H(0x3FD55555, 0x518F264D);
        static readonly double PwL4 = H(0x3FD17460, 0xA91D4101);
        static readonly double PwL5 = H(0x3FCD864A, 0x93C9DB65);
        static readonly double PwL6 = H(0x3FCA7E28, 0x4A454EEF);
        static readonly double PwP1 = H(0x3FC55555, 0x5555553E);
        static readonly double PwP2 = H(0xBF66C16C, 0x16BEBD93);
        static readonly double PwP3 = H(0x3F11566A, 0xAF25DE2C);
        static readonly double PwP4 = H(0xBEBBBD41, 0xC5D26BF1);
        static readonly double PwP5 = H(0x3E663769, 0x72BEA4D0);
        static readonly double PwLg2 = H(0x3FE62E42, 0xFEFA39EF);
        static readonly double PwLg2H = H(0x3FE62E43, 0x00000000);
        static readonly double PwLg2L = H(0xBE205C61, 0x0CA86C39);
        static readonly double PwOvt = H(0x3C971547, 0x652B82FE);     // 8.0085662595372944372e-17
        static readonly double PwCp = H(0x3FEEC709, 0xDC3A03FD);
        static readonly double PwCpH = H(0x3FEEC709, 0xE0000000);
        static readonly double PwCpL = H(0xBE3E2FE0, 0x145B01F5);
        static readonly double PwIvln2 = H(0x3FF71547, 0x652B82FE);
        static readonly double PwIvln2H = H(0x3FF71547, 0x60000000);
        static readonly double PwIvln2L = H(0x3E54AE0B, 0xF85DDF44);
    }
}
