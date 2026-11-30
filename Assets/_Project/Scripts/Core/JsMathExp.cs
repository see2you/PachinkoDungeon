using System;

namespace PD.Core
{
    /// <summary>
    /// JS의 <c>Math.exp</c>, <c>Math.atan</c>, <c>Math.atan2</c>를 V8(node)과 비트까지 같게 한다 (U4-d3b: 이펙트의 파편이 <c>Math.exp(-drag × dt)</c>로 늦춰지고,
    /// 날아가는 것의 기울기가 <c>Math.atan2</c>다. 캔버스에 적는 수는 마지막 자리까지 HTML과 같아야 한다).
    /// V8이 쓰는 fdlibm(<c>src/base/ieee754.cc</c>의 exp, atan, atan2)을 사칙연산만으로 옮겼다 (<see cref="Sin"/>과 같은 방식).
    /// 확인: Tests/Golden/u4d3b_attack.json의 math (node가 낸 값).
    /// </summary>
    public static partial class JsMath
    {
        // ───── exp ─────

        static readonly double ExpOThreshold = H(0x40862E42, 0xFEFA39EF);   //  7.09782712893383973096e+02
        static readonly double ExpUThreshold = H(0xC0874910, 0xD52D3051);   // -7.45133219101941108420e+02
        static readonly double Ln2Hi = H(0x3FE62E42, 0xFEE00000);           //  6.93147180369123816490e-01
        static readonly double Ln2Lo = H(0x3DEA39EF, 0x35793C76);           //  1.90821492927058770002e-10
        static readonly double InvLn2 = H(0x3FF71547, 0x652B82FE);          //  1.44269504088896338700e+00
        static readonly double EP1 = H(0x3FC55555, 0x5555553E);             //  1.66666666666666019037e-01
        static readonly double EP2 = H(0xBF66C16C, 0x16BEBD93);             // -2.77777777770155933842e-03
        static readonly double EP3 = H(0x3F11566A, 0xAF25DE2C);             //  6.61375632143793436117e-05
        static readonly double EP4 = H(0xBEBBBD41, 0xC5D26BF1);             // -1.65339022054652515390e-06
        static readonly double EP5 = H(0x3E663769, 0x72BEA4D0);             //  4.13813679705723846039e-08
        static readonly double EConst = H(0x4005BF0A, 0x8B145769);          //  2.718281828459045
        static readonly double TwoM1000 = H(0x01700000, 0);                 //  2^-1000
        static readonly double Two1023 = H(0x7FE00000, 0);                  //  2^1023

        /// <summary>JS <c>Math.exp</c> (V8, fdlibm e_exp.c).</summary>
        public static double Exp(double x)
        {
            double y, hi = 0.0, lo = 0.0, c, t, twopk;
            int k = 0;
            uint hx = (uint)HighWord(x);
            int xsb = (int)((hx >> 31) & 1);
            hx &= 0x7FFFFFFF;
            if (hx >= 0x40862E42)                   // |x| ≥ 709.78...
            {
                if (hx >= 0x7FF00000)
                {
                    uint lx = LowWord(x);
                    if (((hx & 0xFFFFF) | lx) != 0) return x + x;   // NaN
                    return xsb == 0 ? x : 0.0;                       // exp(±inf) = {inf, 0}
                }
                if (x > ExpOThreshold) return double.PositiveInfinity;
                if (x < ExpUThreshold) return 0.0;
            }
            if (hx > 0x3FD62E42)                    // |x| > 0.5 ln2
            {
                if (hx < 0x3FF0A2B2)                // |x| < 1.5 ln2
                {
                    if (x == 1.0) return EConst;
                    hi = x - (xsb == 0 ? Ln2Hi : -Ln2Hi);
                    lo = xsb == 0 ? Ln2Lo : -Ln2Lo;
                    k = 1 - xsb - xsb;
                }
                else
                {
                    k = (int)(InvLn2 * x + (xsb == 0 ? 0.5 : -0.5));   // C의 (int)는 0 쪽으로 자른다
                    t = k;
                    hi = x - t * Ln2Hi;
                    lo = t * Ln2Lo;
                }
                x = hi - lo;
            }
            else if (hx < 0x3E300000)               // |x| < 2^-28
            {
                if (Huge + x > 1.0) return 1.0 + x;
            }
            else k = 0;
            t = x * x;
            if (k >= -1021) twopk = FromWords(0x3FF00000 + (k << 20), 0);
            else twopk = FromWords(0x3FF00000 + ((k + 1000) << 20), 0);
            c = x - t * (EP1 + t * (EP2 + t * (EP3 + t * (EP4 + t * EP5))));
            if (k == 0) return 1.0 - ((x * c) / (c - 2.0) - x);
            y = 1.0 - ((lo - (x * c) / (2.0 - c)) - hi);
            if (k >= -1021)
            {
                if (k == 1024) return y * 2.0 * Two1023;
                return y * twopk;
            }
            return y * twopk * TwoM1000;
        }

        // ───── atan, atan2 ─────

        static readonly double[] AtanHi =
        {
            H(0x3FDDAC67, 0x0561BB4F),   // atan(0.5)hi
            H(0x3FE921FB, 0x54442D18),   // atan(1.0)hi
            H(0x3FEF730B, 0xD281F69B),   // atan(1.5)hi
            H(0x3FF921FB, 0x54442D18),   // atan(inf)hi
        };

        static readonly double[] AtanLo =
        {
            H(0x3C7A2B7F, 0x222F65E2),
            H(0x3C81A626, 0x33145C07),
            H(0x3C700788, 0x7AF0CBBD),
            H(0x3C91A626, 0x33145C07),
        };

        static readonly double[] AT =
        {
            H(0x3FD55555, 0x5555550D),   //  3.33333333333329318027e-01
            H(0xBFC99999, 0x9998EBC4),   // -1.99999999998764832476e-01
            H(0x3FC24924, 0x920083FF),   //  1.42857142725034663711e-01
            H(0xBFBC71C6, 0xFE231671),   // -1.11111104054623557880e-01
            H(0x3FB745CD, 0xC54C206E),   //  9.09088713343650656196e-02
            H(0xBFB3B0F2, 0xAF749A6D),   // -7.69187620504482999495e-02
            H(0x3FB10D66, 0xA0D03D51),   //  6.66107313738753120669e-02
            H(0xBFADDE2D, 0x52DEFD9A),   // -5.83357013379057348645e-02
            H(0x3FA97B4B, 0x24760DEB),   //  4.97687799461593236017e-02
            H(0xBFA2B444, 0x2C6A6C2F),   // -3.65315727442169155270e-02
            H(0x3F90AD3A, 0xE322DA11),   //  1.62858201153657823623e-02
        };

        /// <summary>JS <c>Math.atan</c> (V8, fdlibm s_atan.c).</summary>
        public static double Atan(double x)
        {
            double w, s1, s2, z;
            int id;
            int hx = HighWord(x);
            int ix = hx & 0x7FFFFFFF;
            if (ix >= 0x44100000)                   // |x| ≥ 2^66
            {
                uint low = LowWord(x);
                if (ix > 0x7FF00000 || (ix == 0x7FF00000 && low != 0)) return x + x;   // NaN
                if (hx > 0) return AtanHi[3] + AtanLo[3];
                return -AtanHi[3] - AtanLo[3];
            }
            if (ix < 0x3FDC0000)                    // |x| < 0.4375
            {
                if (ix < 0x3E400000)                // |x| < 2^-27
                {
                    if (Huge + x > 1.0) return x;
                }
                id = -1;
            }
            else
            {
                x = Math.Abs(x);
                if (ix < 0x3FF30000)                // |x| < 1.1875
                {
                    if (ix < 0x3FE60000)            // 7/16 ≤ |x| < 11/16
                    {
                        id = 0;
                        x = (2.0 * x - 1.0) / (2.0 + x);
                    }
                    else                            // 11/16 ≤ |x| < 19/16
                    {
                        id = 1;
                        x = (x - 1.0) / (x + 1.0);
                    }
                }
                else
                {
                    if (ix < 0x40038000)            // |x| < 2.4375
                    {
                        id = 2;
                        x = (x - 1.5) / (1.0 + 1.5 * x);
                    }
                    else                            // 2.4375 ≤ |x| < 2^66
                    {
                        id = 3;
                        x = -1.0 / x;
                    }
                }
            }
            z = x * x;
            w = z * z;
            s1 = z * (AT[0] + w * (AT[2] + w * (AT[4] + w * (AT[6] + w * (AT[8] + w * AT[10])))));
            s2 = w * (AT[1] + w * (AT[3] + w * (AT[5] + w * (AT[7] + w * AT[9]))));
            if (id < 0) return x - x * (s1 + s2);
            z = AtanHi[id] - ((x * (s1 + s2) - AtanLo[id]) - x);
            return hx < 0 ? -z : z;
        }

        static readonly double PiO4 = H(0x3FE921FB, 0x54442D18);
        static readonly double PiO2 = H(0x3FF921FB, 0x54442D18);
        static readonly double PiA = H(0x400921FB, 0x54442D18);
        static readonly double PiLo = H(0x3CA1A626, 0x33145C07);
        const double Tiny = 1.0e-300;

        /// <summary>JS <c>Math.atan2(y, x)</c> (V8, fdlibm e_atan2.c).</summary>
        public static double Atan2(double y, double x)
        {
            double z;
            int k, m;
            int hx = HighWord(x), hy = HighWord(y);
            uint lx = LowWord(x), ly = LowWord(y);
            int ix = hx & 0x7FFFFFFF, iy = hy & 0x7FFFFFFF;
            if (double.IsNaN(x) || double.IsNaN(y)) return x + y;
            if (((hx - 0x3FF00000) | (int)lx) == 0) return Atan(y);      // x = 1.0
            m = ((hy >> 31) & 1) | ((hx >> 30) & 2);                     // 2 × sign(x) + sign(y)
            if ((iy | (int)ly) == 0)                                     // y = 0
            {
                switch (m)
                {
                    case 0:
                    case 1: return y;
                    case 2: return PiA + Tiny;
                    default: return -PiA - Tiny;
                }
            }
            if ((ix | (int)lx) == 0) return hy < 0 ? -PiO2 - Tiny : PiO2 + Tiny;   // x = 0
            if (ix == 0x7FF00000)                                        // x = ±inf
            {
                if (iy == 0x7FF00000)
                {
                    switch (m)
                    {
                        case 0: return PiO4 + Tiny;
                        case 1: return -PiO4 - Tiny;
                        case 2: return 3.0 * PiO4 + Tiny;
                        default: return -3.0 * PiO4 - Tiny;
                    }
                }
                switch (m)
                {
                    case 0: return 0.0;
                    case 1: return -0.0;
                    case 2: return PiA + Tiny;
                    default: return -PiA - Tiny;
                }
            }
            if (iy == 0x7FF00000) return hy < 0 ? -PiO2 - Tiny : PiO2 + Tiny;   // y = ±inf
            k = (iy - ix) >> 20;
            if (k > 60)                                                  // |y / x| > 2^60
            {
                z = PiO2 + 0.5 * PiLo;
                m &= 1;
            }
            else if (hx < 0 && k < -60) z = 0.0;                         // 0 > |y| / x > -2^-60
            else z = Atan(Math.Abs(y / x));
            switch (m)
            {
                case 0: return z;
                case 1: return -z;
                case 2: return PiA - (z - PiLo);
                default: return (z - PiLo) - PiA;
            }
        }
    }
}
