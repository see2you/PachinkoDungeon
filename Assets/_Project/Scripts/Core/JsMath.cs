using System;

namespace PD.Core
{
    /// <summary>
    /// JS의 <c>Math</c> 가운데 C#과 결과가 다른 것. 규칙을 옮길 때 JS의 <c>Math.round</c>는 반드시 이것으로 쓴다
    /// (C#의 <c>Math.Round</c>는 반을 짝수 쪽으로 보내 2.5가 2가 된다. JS는 3이다).
    /// </summary>
    public static partial class JsMath
    {
        /// <summary>
        /// JS <c>Math.round</c>: 가장 가까운 정수, 반은 +무한 쪽 (2.5 → 3, -2.5 → -2). -0.5 이상 0 미만은 -0.
        /// </summary>
        public static double Round(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) || x == 0) return x;
            if (x > 0 && x < 0.5) return 0.0;
            if (x < 0 && x >= -0.5) return -0.0;
            double f = Math.Floor(x);
            return x - f >= 0.5 ? f + 1 : f;   // x - floor(x)는 double로 정확하다
        }

        /// <summary>JS <c>Math.min(a, b)</c>. 하나라도 NaN이면 NaN.</summary>
        public static double Min(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            return a < b ? a : b;
        }

        /// <summary>JS <c>Math.max(a, b)</c>. 하나라도 NaN이면 NaN.</summary>
        public static double Max(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            return a > b ? a : b;
        }
    }
}
