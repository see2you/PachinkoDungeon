using System;

namespace PD.Core
{
    /// <summary>
    /// JS의 <c>Math.sin</c>, <c>Math.cos</c>, <c>Math.asin</c>, <c>Math.acos</c>, <c>Math.hypot</c>를 V8(node)과 비트까지 같게 한다.
    /// <para>
    /// 핀볼 판정(sim_core.js)은 이 함수들을 매 걸음 부르고, 구슬의 길은 마지막 자리 하나만 달라도 금방 갈라진다.
    /// C#의 <c>System.Math.Sin</c> 등은 런타임이 부르는 C 라이브러리(리눅스 glibc, 안드로이드 bionic, 윈도 CRT)에 따라 마지막 자리가 다르다
    /// (node와 glibc를 견주면 sin이 약 2.5%의 입력에서 다르다). 그래서 V8이 쓰는 fdlibm(<c>src/base/ieee754.cc</c>)을
    /// 더하기, 빼기, 곱하기, 나누기, 제곱근(IEEE 754가 정확히 정한 셈)만으로 옮겼다. 어느 런타임에서도 같은 비트가 나온다.
    /// <c>Math.hypot</c>은 V8의 builtin(math.tq)처럼 가장 큰 값으로 나눠 카한 합을 한다.
    /// </para>
    /// 확인: Tests/Golden/u2c_math.json (Tools/golden/make_u2c.js가 node로 낸 값과 한 비트도 다르지 않은지).
    /// </summary>
    public static partial class JsMath
    {
        static int HighWord(double x)
        {
            return (int)(BitConverter.DoubleToInt64Bits(x) >> 32);
        }

        static uint LowWord(double x)
        {
            return unchecked((uint)BitConverter.DoubleToInt64Bits(x));
        }

        static double FromWords(int hi, uint lo)
        {
            return BitConverter.Int64BitsToDouble(((long)hi << 32) | lo);
        }

        static double WithLowZero(double x)
        {
            return BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & unchecked((long)0xFFFFFFFF00000000UL));
        }

        static double H(uint hi, uint lo)
        {
            return BitConverter.Int64BitsToDouble((long)(((ulong)hi << 32) | lo));
        }

        /// <summary>C의 <c>scalbn(x, n)</c>: x × 2^n. 2의 거듭제곱을 곱하므로 정확하다 (넘치거나 아주 작아질 때만 반올림).</summary>
        static double Scalbn(double x, int n)
        {
            while (n > 1023)
            {
                x *= H(0x7FE00000, 0);   // 2^1023
                n -= 1023;
            }
            while (n < -1022)
            {
                x *= H(0x00100000, 0);   // 2^-1022
                n += 1022;
            }
            return x * BitConverter.Int64BitsToDouble((long)(n + 1023) << 52);
        }

        // ───── __kernel_sin, __kernel_cos (|x| ≤ π/4, y는 x의 꼬리) ─────

        static readonly double S1 = H(0xBFC55555, 0x55555549);   // -1.66666666666666324348e-01
        static readonly double S2 = H(0x3F811111, 0x1110F8A6);   //  8.33333333332248946124e-03
        static readonly double S3 = H(0xBF2A01A0, 0x19C161D5);   // -1.98412698298579493134e-04
        static readonly double S4 = H(0x3EC71DE3, 0x57B1FE7D);   //  2.75573137070700676789e-06
        static readonly double S5 = H(0xBE5AE5E6, 0x8A2B9CEB);   // -2.50507602534068634195e-08
        static readonly double S6 = H(0x3DE5D93A, 0x5ACFD57C);   //  1.58969099521155010221e-10

        static double KernelSin(double x, double y, int iy)
        {
            int ix = HighWord(x) & 0x7FFFFFFF;
            if (ix < 0x3E400000)                 // |x| < 2^-27
            {
                if ((int)x == 0) return x;
            }
            double z = x * x;
            double v = z * x;
            double r = S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)));
            if (iy == 0) return x + v * (S1 + z * r);
            return x - ((z * (0.5 * y - v * r) - y) - v * S1);
        }

        static readonly double C1 = H(0x3FA55555, 0x5555554C);   //  4.16666666666666019037e-02
        static readonly double C2 = H(0xBF56C16C, 0x16C15177);   // -1.38888888888741095749e-03
        static readonly double C3 = H(0x3EFA01A0, 0x19CB1590);   //  2.48015872894767294178e-05
        static readonly double C4 = H(0xBE927E4F, 0x809C52AD);   // -2.75573143513906633035e-07
        static readonly double C5 = H(0x3E21EE9E, 0xBDB4B1C4);   //  2.08757232129817482790e-09
        static readonly double C6 = H(0xBDA8FAE9, 0xBE8838D4);   // -1.13596475577881948265e-11

        static double KernelCos(double x, double y)
        {
            int ix = HighWord(x) & 0x7FFFFFFF;
            if (ix < 0x3E400000)                 // |x| < 2^-27
            {
                if ((int)x == 0) return 1.0;
            }
            double z = x * x;
            double r = z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
            if (ix < 0x3FD33333) return 1.0 - (0.5 * z - (z * r - x * y));   // |x| < 0.3
            double qx = ix > 0x3FE90000 ? 0.28125 : FromWords(ix - 0x00200000, 0);   // x/4
            double hz = 0.5 * z - qx;
            double a = 1.0 - qx;
            return a - (hz - (z * r - x * y));
        }

        // ───── __ieee754_rem_pio2: x를 π/2로 나눈 나머지 y[0] + y[1], 몫의 끝 비트 ─────

        static readonly int[] TwoOverPi =
        {
            0xA2F983, 0x6E4E44, 0x1529FC, 0x2757D1, 0xF534DD, 0xC0DB62, 0x95993C,
            0x439041, 0xFE5163, 0xABDEBB, 0xC561B7, 0x246E3A, 0x424DD2, 0xE00649,
            0x2EEA09, 0xD1921C, 0xFE1DEB, 0x1CB129, 0xA73EE8, 0x8235F5, 0x2EBB44,
            0x84E99C, 0x7026B4, 0x5F7E41, 0x3991D6, 0x398353, 0x39F49C, 0x845F8B,
            0xBDF928, 0x3B1FF8, 0x97FFDE, 0x05980F, 0xEF2F11, 0x8B5A0A, 0x6D1F6D,
            0x367ECF, 0x27CB09, 0xB74F46, 0x3F669E, 0x5FEA2D, 0x7527BA, 0xC7EBE5,
            0xF17B3D, 0x0739F7, 0x8A5292, 0xEA6BFB, 0x5FB11F, 0x8D5D08, 0x560330,
            0x46FC7B, 0x6BABF0, 0xCFBC20, 0x9AF436, 0x1DA9E3, 0x91615E, 0xE61B08,
            0x659985, 0x5F14A0, 0x68408D, 0xFFD880, 0x4D7327, 0x310606, 0x1556CA,
            0x73A8C9, 0x60E27B, 0xC08C6B,
        };

        static readonly int[] Npio2Hw =
        {
            0x3FF921FB, 0x400921FB, 0x4012D97C, 0x401921FB, 0x401F6A7A, 0x4022D97C,
            0x4025FDBB, 0x402921FB, 0x402C463A, 0x402F6A7A, 0x4031475C, 0x4032D97C,
            0x40346B9C, 0x4035FDBB, 0x40378FDB, 0x403921FB, 0x403AB41B, 0x403C463A,
            0x403DD85A, 0x403F6A7A, 0x40407E4C, 0x4041475C, 0x4042106C, 0x4042D97C,
            0x4043A28C, 0x40446B9C, 0x404534AC, 0x4045FDBB, 0x4046C6CB, 0x40478FDB,
            0x404858EB, 0x404921FB,
        };

        static readonly double Two24 = H(0x41700000, 0);              // 1.67772160000000000000e+07
        static readonly double InvPio2 = H(0x3FE45F30, 0x6DC9C883);    // 6.36619772367581382433e-01
        static readonly double Pio2_1 = H(0x3FF921FB, 0x54400000);     // 1.57079632673412561417e+00
        static readonly double Pio2_1t = H(0x3DD0B461, 0x1A626331);    // 6.07710050650619224932e-11
        static readonly double Pio2_2 = H(0x3DD0B461, 0x1A600000);     // 6.07710050630396597660e-11
        static readonly double Pio2_2t = H(0x3BA3198A, 0x2E037073);    // 2.02226624879595063154e-21
        static readonly double Pio2_3 = H(0x3BA3198A, 0x2E000000);     // 2.02226624871116645580e-21
        static readonly double Pio2_3t = H(0x397B839A, 0x252049C1);    // 8.47842766036889956997e-32

        static int RemPio2(double x, double[] y)
        {
            int hx = HighWord(x);
            int ix = hx & 0x7FFFFFFF;
            double z, w, t, r, fn;
            if (ix <= 0x3FE921FB)                // |x| ≤ π/4: 줄일 것이 없다
            {
                y[0] = x;
                y[1] = 0;
                return 0;
            }
            if (ix < 0x4002D97C)                 // |x| < 3π/4: n = ±1
            {
                if (hx > 0)
                {
                    z = x - Pio2_1;
                    if (ix != 0x3FF921FB)
                    {
                        y[0] = z - Pio2_1t;
                        y[1] = (z - y[0]) - Pio2_1t;
                    }
                    else                         // π/2 가까이: 33 + 33 + 53비트 π
                    {
                        z -= Pio2_2;
                        y[0] = z - Pio2_2t;
                        y[1] = (z - y[0]) - Pio2_2t;
                    }
                    return 1;
                }
                else
                {
                    z = x + Pio2_1;
                    if (ix != 0x3FF921FB)
                    {
                        y[0] = z + Pio2_1t;
                        y[1] = (z - y[0]) + Pio2_1t;
                    }
                    else
                    {
                        z += Pio2_2;
                        y[0] = z + Pio2_2t;
                        y[1] = (z - y[0]) + Pio2_2t;
                    }
                    return -1;
                }
            }
            if (ix <= 0x413921FB)                // |x| ≤ 2^19 × (π/2): 중간 크기
            {
                t = Math.Abs(x);
                int n = (int)(t * InvPio2 + 0.5);
                fn = n;
                r = t - fn * Pio2_1;
                w = fn * Pio2_1t;                // 첫 번째: 85비트
                if (n < 32 && ix != Npio2Hw[n - 1])
                {
                    y[0] = r - w;                // 빠른 확인: 지워짐이 없다
                }
                else
                {
                    int j = ix >> 20;
                    y[0] = r - w;
                    int high = HighWord(y[0]);
                    int i = j - ((high >> 20) & 0x7FF);
                    if (i > 16)                  // 두 번째: 118비트
                    {
                        t = r;
                        w = fn * Pio2_2;
                        r = t - w;
                        w = fn * Pio2_2t - ((t - r) - w);
                        y[0] = r - w;
                        high = HighWord(y[0]);
                        i = j - ((high >> 20) & 0x7FF);
                        if (i > 49)              // 세 번째: 151비트
                        {
                            t = r;
                            w = fn * Pio2_3;
                            r = t - w;
                            w = fn * Pio2_3t - ((t - r) - w);
                            y[0] = r - w;
                        }
                    }
                }
                y[1] = (r - y[0]) - w;
                if (hx < 0)
                {
                    y[0] = -y[0];
                    y[1] = -y[1];
                    return -n;
                }
                return n;
            }
            if (ix >= 0x7FF00000)                // 무한, NaN
            {
                y[0] = y[1] = x - x;
                return 0;
            }
            // 큰 수: z = scalbn(|x|, ilogb(x) - 23)
            uint low = LowWord(x);
            int e0 = (ix >> 20) - 1046;
            z = FromWords(ix - (int)((uint)e0 << 20), low);
            var tx = new double[3];
            for (int i = 0; i < 2; i++)
            {
                tx[i] = (int)z;
                z = (z - tx[i]) * Two24;
            }
            tx[2] = z;
            int nx = 3;
            while (tx[nx - 1] == 0.0) nx--;
            int nn = KernelRemPio2(tx, y, e0, nx);
            if (hx < 0)
            {
                y[0] = -y[0];
                y[1] = -y[1];
                return -nn;
            }
            return nn;
        }

        static readonly double[] PIo2 =
        {
            H(0x3FF921FB, 0x40000000), // 1.57079625129699707031e+00
            H(0x3E74442D, 0x00000000), // 7.54978941586159635335e-08
            H(0x3CF84698, 0x80000000), // 5.39030252995776476554e-15
            H(0x3B78CC51, 0x60000000), // 3.28200341580791294123e-22
            H(0x39F01B83, 0x80000000), // 1.27065575308067607349e-29
            H(0x387A2520, 0x40000000), // 1.22933308981111328932e-36
            H(0x36E38222, 0x80000000), // 2.73370053816464559624e-44
            H(0x3569F31D, 0x00000000), // 2.16741683877804819444e-51
        };

        static readonly double TwoN24 = H(0x3E700000, 0);   // 5.96046447753906250000e-08

        /// <summary>__kernel_rem_pio2 (prec 2, 2/π 표 <see cref="TwoOverPi"/>). 아주 큰 수에서만 온다.</summary>
        static int KernelRemPio2(double[] x, double[] y, int e0, int nx)
        {
            const int jk = 4;   // init_jk[2]
            const int jp = jk;
            var iq = new int[20];
            var f = new double[20];
            var fq = new double[20];
            var q = new double[20];
            double z, fw;
            int jz, jx, jv, q0, i, j, k, m, n, ih, carry;

            jx = nx - 1;
            jv = (e0 - 3) / 24;   // C의 정수 나눗셈 (0 쪽으로 자름)
            if (jv < 0) jv = 0;
            q0 = e0 - 24 * (jv + 1);

            j = jv - jx;
            m = jx + jk;
            for (i = 0; i <= m; i++, j++) f[i] = j < 0 ? 0.0 : TwoOverPi[j];

            for (i = 0; i <= jk; i++)
            {
                for (j = 0, fw = 0.0; j <= jx; j++) fw += x[j] * f[jx + i - j];
                q[i] = fw;
            }

            jz = jk;
            while (true)
            {
                // q[]를 거꾸로 iq[]에 나눠 담는다
                for (i = 0, j = jz, z = q[jz]; j > 0; i++, j--)
                {
                    fw = (int)(TwoN24 * z);
                    iq[i] = (int)(z - Two24 * fw);
                    z = q[j - 1] + fw;
                }

                z = Scalbn(z, q0);
                z -= 8.0 * Math.Floor(z * 0.125);
                n = (int)z;
                z -= n;
                ih = 0;
                if (q0 > 0)
                {
                    i = iq[jz - 1] >> (24 - q0);
                    n += i;
                    iq[jz - 1] -= i << (24 - q0);
                    ih = iq[jz - 1] >> (23 - q0);
                }
                else if (q0 == 0)
                {
                    ih = iq[jz - 1] >> 23;
                }
                else if (z >= 0.5)
                {
                    ih = 2;
                }

                if (ih > 0)
                {
                    n += 1;
                    carry = 0;
                    for (i = 0; i < jz; i++)
                    {
                        j = iq[i];
                        if (carry == 0)
                        {
                            if (j != 0)
                            {
                                carry = 1;
                                iq[i] = 0x1000000 - j;
                            }
                        }
                        else
                        {
                            iq[i] = 0xFFFFFF - j;
                        }
                    }
                    if (q0 > 0)
                    {
                        switch (q0)
                        {
                            case 1: iq[jz - 1] &= 0x7FFFFF; break;
                            case 2: iq[jz - 1] &= 0x3FFFFF; break;
                        }
                    }
                    if (ih == 2)
                    {
                        z = 1.0 - z;
                        if (carry != 0) z -= Scalbn(1.0, q0);
                    }
                }

                if (z == 0.0)
                {
                    j = 0;
                    for (i = jz - 1; i >= jk; i--) j |= iq[i];
                    if (j == 0)
                    {
                        for (k = 1; jk >= k && iq[jk - k] == 0; k++) { }
                        for (i = jz + 1; i <= jz + k; i++)
                        {
                            f[jx + i] = TwoOverPi[jv + i];
                            for (j = 0, fw = 0.0; j <= jx; j++) fw += x[j] * f[jx + i - j];
                            q[i] = fw;
                        }
                        jz += k;
                        continue;   // recompute
                    }
                }
                break;
            }

            if (z == 0.0)
            {
                jz -= 1;
                q0 -= 24;
                while (iq[jz] == 0)
                {
                    jz--;
                    q0 -= 24;
                }
            }
            else
            {
                z = Scalbn(z, -q0);
                if (z >= Two24)
                {
                    fw = (int)(TwoN24 * z);
                    iq[jz] = (int)(z - Two24 * fw);
                    jz += 1;
                    q0 += 24;
                    iq[jz] = (int)fw;
                }
                else
                {
                    iq[jz] = (int)z;
                }
            }

            fw = Scalbn(1.0, q0);
            for (i = jz; i >= 0; i--)
            {
                q[i] = fw * iq[i];
                fw *= TwoN24;
            }

            for (i = jz; i >= 0; i--)
            {
                for (fw = 0.0, k = 0; k <= jp && k <= jz - i; k++) fw += PIo2[k] * q[i + k];
                fq[jz - i] = fw;
            }

            fw = 0.0;
            for (i = jz; i >= 0; i--) fw += fq[i];
            y[0] = ih == 0 ? fw : -fw;
            fw = fq[0] - fw;
            for (i = 1; i <= jz; i++) fw += fq[i];
            y[1] = ih == 0 ? fw : -fw;
            return n & 7;
        }

        /// <summary>JS <c>Math.sin</c> (V8, fdlibm).</summary>
        public static double Sin(double x)
        {
            int ix = HighWord(x) & 0x7FFFFFFF;
            if (ix <= 0x3FE921FB) return KernelSin(x, 0.0, 0);
            if (ix >= 0x7FF00000) return x - x;
            var y = new double[2];
            int n = RemPio2(x, y);
            switch (n & 3)
            {
                case 0: return KernelSin(y[0], y[1], 1);
                case 1: return KernelCos(y[0], y[1]);
                case 2: return -KernelSin(y[0], y[1], 1);
                default: return -KernelCos(y[0], y[1]);
            }
        }

        /// <summary>JS <c>Math.cos</c> (V8, fdlibm).</summary>
        public static double Cos(double x)
        {
            int ix = HighWord(x) & 0x7FFFFFFF;
            if (ix <= 0x3FE921FB) return KernelCos(x, 0.0);
            if (ix >= 0x7FF00000) return x - x;
            var y = new double[2];
            int n = RemPio2(x, y);
            switch (n & 3)
            {
                case 0: return KernelCos(y[0], y[1]);
                case 1: return -KernelSin(y[0], y[1], 1);
                case 2: return -KernelCos(y[0], y[1]);
                default: return KernelSin(y[0], y[1], 1);
            }
        }

        static readonly double Pi = H(0x400921FB, 0x54442D18);         // 3.14159265358979311600e+00
        static readonly double Pio2Hi = H(0x3FF921FB, 0x54442D18);     // 1.57079632679489655800e+00
        static readonly double Pio2Lo = H(0x3C91A626, 0x33145C07);     // 6.12323399573676603587e-17
        static readonly double Pio4Hi = H(0x3FE921FB, 0x54442D18);     // 7.85398163397448278999e-01
        static readonly double PS0 = H(0x3FC55555, 0x55555555);        //  1.66666666666666657415e-01
        static readonly double PS1 = H(0xBFD4D612, 0x03EB6F7D);        // -3.25565818622400915405e-01
        static readonly double PS2 = H(0x3FC9C155, 0x0E884455);        //  2.01212532134862925881e-01
        static readonly double PS3 = H(0xBFA48228, 0xB5688F3B);        // -4.00555345006794114027e-02
        static readonly double PS4 = H(0x3F49EFE0, 0x7501B288);        //  7.91534994289814532176e-04
        static readonly double PS5 = H(0x3F023DE1, 0x0DFDF709);        //  3.47933107596021167570e-05
        static readonly double QS1 = H(0xC0033A27, 0x1C8A2D4B);        // -2.40339491173441421878e+00
        static readonly double QS2 = H(0x40002AE5, 0x9C598AC8);        //  2.02094576023350569471e+00
        static readonly double QS3 = H(0xBFE6066C, 0x1B8D0159);        // -6.88283971605453293030e-01
        static readonly double QS4 = H(0x3FB3B8C5, 0xB12E9282);        //  7.70381505559019352791e-02
        const double Huge = 1.000e+300;

        /// <summary>JS <c>Math.asin</c> (V8, fdlibm).</summary>
        public static double Asin(double x)
        {
            double t = 0, w, p, q, c, r, s;
            int hx = HighWord(x);
            int ix = hx & 0x7FFFFFFF;
            if (ix >= 0x3FF00000)                // |x| ≥ 1
            {
                uint lx = LowWord(x);
                if (((ix - 0x3FF00000) | (int)lx) == 0) return x * Pio2Hi + x * Pio2Lo;   // asin(±1) = ±π/2
                return (x - x) / (x - x);         // NaN
            }
            else if (ix < 0x3FE00000)            // |x| < 0.5
            {
                if (ix < 0x3E400000)             // |x| < 2^-27
                {
                    if (Huge + x > 1.0) return x;
                }
                else
                {
                    t = x * x;
                }
                p = t * (PS0 + t * (PS1 + t * (PS2 + t * (PS3 + t * (PS4 + t * PS5)))));
                q = 1.0 + t * (QS1 + t * (QS2 + t * (QS3 + t * QS4)));
                w = p / q;
                return x + x * w;
            }
            // 1 > |x| ≥ 0.5
            w = 1.0 - Math.Abs(x);
            t = w * 0.5;
            p = t * (PS0 + t * (PS1 + t * (PS2 + t * (PS3 + t * (PS4 + t * PS5)))));
            q = 1.0 + t * (QS1 + t * (QS2 + t * (QS3 + t * QS4)));
            s = Math.Sqrt(t);
            if (ix >= 0x3FEF3333)                // |x| > 0.975
            {
                w = p / q;
                t = Pio2Hi - (2.0 * (s + s * w) - Pio2Lo);
            }
            else
            {
                w = WithLowZero(s);
                c = (t - w * w) / (s + w);
                r = p / q;
                p = 2.0 * s * r - (Pio2Lo - 2.0 * c);
                q = Pio4Hi - 2.0 * w;
                t = Pio4Hi - (p - q);
            }
            return hx > 0 ? t : -t;
        }

        /// <summary>JS <c>Math.acos</c> (V8, fdlibm).</summary>
        public static double Acos(double x)
        {
            double z, p, q, r, w, s, c, df;
            int hx = HighWord(x);
            int ix = hx & 0x7FFFFFFF;
            if (ix >= 0x3FF00000)                // |x| ≥ 1
            {
                uint lx = LowWord(x);
                if (((ix - 0x3FF00000) | (int)lx) == 0)
                {
                    if (hx > 0) return 0.0;
                    return Pi + 2.0 * Pio2Lo;
                }
                return (x - x) / (x - x);
            }
            if (ix < 0x3FE00000)                 // |x| < 0.5
            {
                if (ix <= 0x3C600000) return Pio2Hi + Pio2Lo;   // |x| < 2^-57
                z = x * x;
                p = z * (PS0 + z * (PS1 + z * (PS2 + z * (PS3 + z * (PS4 + z * PS5)))));
                q = 1.0 + z * (QS1 + z * (QS2 + z * (QS3 + z * QS4)));
                r = p / q;
                return Pio2Hi - (x - (Pio2Lo - x * r));
            }
            else if (hx < 0)                     // x < -0.5
            {
                z = (1.0 + x) * 0.5;
                p = z * (PS0 + z * (PS1 + z * (PS2 + z * (PS3 + z * (PS4 + z * PS5)))));
                q = 1.0 + z * (QS1 + z * (QS2 + z * (QS3 + z * QS4)));
                s = Math.Sqrt(z);
                r = p / q;
                w = r * s - Pio2Lo;
                return Pi - 2.0 * (s + w);
            }
            else                                 // x > 0.5
            {
                z = (1.0 - x) * 0.5;
                s = Math.Sqrt(z);
                df = WithLowZero(s);
                c = (z - df * df) / (s + df);
                p = z * (PS0 + z * (PS1 + z * (PS2 + z * (PS3 + z * (PS4 + z * PS5)))));
                q = 1.0 + z * (QS1 + z * (QS2 + z * (QS3 + z * QS4)));
                r = p / q;
                w = r * s + c;
                return 2.0 * (df + w);
            }
        }

        /// <summary>
        /// JS <c>Math.hypot(a, b)</c> (V8 builtin): 무한이 있으면 무한, NaN이 있으면 NaN, 둘 다 0이면 0.
        /// 아니면 가장 큰 절댓값으로 나눈 제곱을 카한 합으로 더해 제곱근에 다시 곱한다.
        /// </summary>
        public static double Hypot(double a, double b)
        {
            bool nan = false;
            double max = 0, fa = 0, fb = 0;
            if (double.IsNaN(a)) nan = true;
            else
            {
                fa = Math.Abs(a);
                if (fa > max) max = fa;
            }
            if (double.IsNaN(b)) nan = true;
            else
            {
                fb = Math.Abs(b);
                if (fb > max) max = fb;
            }
            if (double.IsPositiveInfinity(max)) return double.PositiveInfinity;
            if (nan) return double.NaN;
            if (max == 0) return 0;
            double sum = 0, comp = 0;
            double n = fa / max;
            double summand = n * n - comp;
            double pre = sum + summand;
            comp = (pre - sum) - summand;
            sum = pre;
            n = fb / max;
            summand = n * n - comp;
            pre = sum + summand;
            comp = (pre - sum) - summand;
            sum = pre;
            return Math.Sqrt(sum) * max;
        }
    }
}
