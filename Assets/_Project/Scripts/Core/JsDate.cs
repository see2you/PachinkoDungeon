using System;

namespace PD.Core
{
    /// <summary>
    /// JS <c>Date</c>의 지역 시각 가운데 지속 콘텐츠가 쓰는 둘: <c>new Date(t).getTimezoneOffset()</c>과
    /// <c>new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()</c>(그날 지역 0시). 시간대는 부르는 쪽이 준다.
    /// <para>
    /// JS의 시각 값은 ±8.64e15밀리초 안의 정수다 (TimeClip: 소수는 버리고 밖이면 NaN). <see cref="DateTime"/>은 1 ~ 9999년만 되므로
    /// 그 밖의 시각은 가장 가까운 끝의 시간대 차로 셈한다 (게임에서는 오지 않는 값).
    /// 지역 0시가 없는 날(서머타임이 0시에 시작)과 두 번 있는 날은 ECMAScript(2023)의 규칙대로: 없는 때는 바뀌기 전의 차로, 두 번이면 앞의 것.
    /// </para>
    /// </summary>
    public static class JsDate
    {
        public const double MaxTime = 8.64e15;
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static readonly double MinMs = (DateTime.MinValue.Ticks - Epoch.Ticks) / (double)TimeSpan.TicksPerMillisecond;
        static readonly double MaxMs = (DateTime.MaxValue.Ticks - Epoch.Ticks) / (double)TimeSpan.TicksPerMillisecond;

        /// <summary>TimeClip: NaN이거나 ±8.64e15 밖이면 NaN, 아니면 0 쪽으로 자른 정수 (-0은 +0).</summary>
        public static double TimeClip(double t)
        {
            if (double.IsNaN(t) || double.IsInfinity(t) || Math.Abs(t) > MaxTime) return double.NaN;
            return Math.Truncate(t) + 0.0;
        }

        static DateTime UtcOf(double t)
        {
            if (t <= MinMs) return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
            if (t >= MaxMs) return DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
            return Epoch.AddTicks((long)t * TimeSpan.TicksPerMillisecond);
        }

        /// <summary><c>new Date(t).getTimezoneOffset()</c>: (UTC − 지역)의 분. 서울은 -540.</summary>
        public static double TimezoneOffset(TimeZoneInfo zone, double t)
        {
            t = TimeClip(t);
            if (double.IsNaN(t)) return double.NaN;
            return -zone.GetUtcOffset(UtcOf(t)).TotalMinutes;
        }

        /// <summary>시각 t의 지역 날짜의 0시 (<c>new Date(y, m, d).getTime()</c>).</summary>
        public static double LocalMidnight(TimeZoneInfo zone, double t)
        {
            t = TimeClip(t);
            if (double.IsNaN(t)) return double.NaN;
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(UtcOf(t), zone);
            var mid = new DateTime(local.Year, local.Month, local.Day, 0, 0, 0, DateTimeKind.Unspecified);
            return LocalToUtc(zone, mid);
        }

        /// <summary>지역 시각(Unspecified) → JS 시각 값.</summary>
        public static double LocalToUtc(TimeZoneInfo zone, DateTime local)
        {
            TimeSpan off;
            if (zone.IsInvalidTime(local)) off = zone.GetUtcOffset(local.AddDays(-1));   // 없는 때: 바뀌기 전의 차 (바뀐 뒤의 시각이 된다)
            else if (zone.IsAmbiguousTime(local))
            {
                off = TimeSpan.MinValue;
                foreach (TimeSpan x in zone.GetAmbiguousTimeOffsets(local)) if (x > off) off = x;   // 두 번이면 앞의 것 (차가 큰 쪽)
            }
            else off = zone.GetUtcOffset(local);
            return (local.Ticks - Epoch.Ticks) / (double)TimeSpan.TicksPerMillisecond - off.TotalMilliseconds;
        }
    }
}
