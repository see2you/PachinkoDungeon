using System;
using System.Text;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 수의 표기 (HTML rules.js의 fmtNum, U4-a) ─────

        static readonly double[] FmtUnitValue = { 1e24, 1e20, 1e16, 1e12, 1e8, 1e4 };
        static readonly string[] FmtUnitName = { "자", "해", "경", "조", "억", "만" };

        /// <summary>
        /// 화면에 보이는 수 (HTML <c>fmtNum</c>, 큰 수의 규칙): 10만 미만은 세 자리마다 쉼표("99,999"),
        /// 그 위는 만·억·조·경·해·자 단위로 앞자리가 100 미만이면 소수 둘째(10 이상은 첫째)까지 버림("12.3만", "1.5억"), 100 이상이면 정수에 쉼표("1,234억").
        /// 음수는 앞에 '-', 소수는 버린다(<c>Math.floor(v + 1e-9)</c>). 셈의 차례와 글자는 HTML과 같다 (<c>toLocaleString('ko-KR')</c>은 <see cref="LocaleInt"/>).
        /// 확인: Tests/Golden/u4a_fmt.json.
        /// </summary>
        public static string FmtNum(double v)
        {
            if (double.IsNaN(v) || v == 0) v = 0;     // Number(v) || 0: NaN과 ±0은 0
            if (v < 0) return "-" + FmtNum(-v);
            v = Math.Floor(v + 1e-9);
            if (v < 100000) return LocaleInt(v);
            for (int i = 0; i < FmtUnitValue.Length; i++)
            {
                double u = FmtUnitValue[i];
                if (v < u) continue;
                double n = v / u;
                if (n >= 100) return LocaleInt(Math.Floor(n)) + FmtUnitName[i];
                double dec = n >= 10 ? 10 : 100, cut = Math.Floor(v / (u / dec)) / dec;
                return JsNum.ToString(cut) + FmtUnitName[i];
            }
            return JsNum.ToString(v);
        }

        /// <summary>
        /// 0 이상의 정수인 double을 JS <c>x.toLocaleString('ko-KR')</c>처럼: 세 자리마다 쉼표, 무한은 "∞".
        /// 2^53을 넘는 수는 V8(ICU)처럼 가장 짧은 십진 자릿수(<c>String(x)</c>의 자릿수) 뒤를 0으로 채운다 (예: 2^70 → "1,180,591,620,717,411,300,000").
        /// </summary>
        public static string LocaleInt(double x)
        {
            if (double.IsPositiveInfinity(x)) return "∞";
            string s = JsNum.ToString(x);
            int e = s.IndexOf('e');
            if (e >= 0)
            {
                // "d.ddde+N" → 자릿수 d ddd 뒤에 0을 채워 N + 1자리
                string mant = s.Substring(0, e).Replace(".", "");
                int exp = int.Parse(s.Substring(e + 2), System.Globalization.CultureInfo.InvariantCulture);
                s = mant.PadRight(exp + 1, '0');
            }
            var sb = new StringBuilder(s.Length + s.Length / 3);
            int head = s.Length % 3;
            if (head == 0) head = 3;
            sb.Append(s, 0, head);
            for (int i = head; i < s.Length; i += 3)
            {
                sb.Append(',');
                sb.Append(s, i, 3);
            }
            return sb.ToString();
        }
    }
}
