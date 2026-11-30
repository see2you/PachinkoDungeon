using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>
    /// 표의 지문: 읽은 값 전체를 언어와 상관없는 한 가지 글로 펴서 SHA-256을 낸다.
    /// HTML 쪽(<c>Tools/golden/make_u2a.js</c>)이 <c>JSON.parse</c>한 값에서 같은 방법으로 낸 지문과 같으면 값이 모두 같다.
    /// 원격 표를 받았을 때 앱의 표와 같은지 볼 때도 쓴다.
    /// <para>펴는 법 (판 1):</para>
    /// <list type="bullet">
    /// <item>null <c>n</c>, true <c>t</c>, false <c>f</c></item>
    /// <item>수 <c>d</c> + double(JS number)의 64비트를 16자리 소문자 16진수로 (큰 쪽 먼저)</item>
    /// <item>글 <c>s</c> + UTF-16 길이 + <c>:</c> + 글</item>
    /// <item>배열 <c>[</c> 값들 <c>]</c></item>
    /// <item>객체 <c>{</c> 열쇠를 UTF-16 순으로 늘어놓고 (열쇠를 글로 편 것 + 값) <c>}</c></item>
    /// </list>
    /// 다 편 글을 UTF-8로 바꿔 SHA-256, 소문자 16진수.
    /// </summary>
    public static class TableFingerprint
    {
        public static string Of(JToken t)
        {
            var sb = new StringBuilder(4096);
            Write(sb, t);
            byte[] bytes = new UTF8Encoding(false, false).GetBytes(sb.ToString());
            using (var sha = SHA256.Create())
            {
                return Hex(sha.ComputeHash(bytes));
            }
        }

        static void Write(StringBuilder sb, JToken t)
        {
            switch (t.Type)
            {
                case JTokenType.Null:
                    sb.Append('n');
                    return;
                case JTokenType.Boolean:
                    sb.Append((bool)t ? 't' : 'f');
                    return;
                case JTokenType.Integer:
                case JTokenType.Float:
                    sb.Append('d');
                    sb.Append(BitConverter.DoubleToInt64Bits(JsValue.ToNumber(t)).ToString("x16"));
                    return;
                case JTokenType.String:
                    WriteString(sb, (string)t);
                    return;
                case JTokenType.Array:
                    sb.Append('[');
                    foreach (JToken x in (JArray)t) Write(sb, x);
                    sb.Append(']');
                    return;
                case JTokenType.Object:
                {
                    var o = (JObject)t;
                    var keys = new List<string>();
                    foreach (var p in o.Properties()) keys.Add(p.Name);
                    keys.Sort(StringComparer.Ordinal);
                    sb.Append('{');
                    foreach (string k in keys)
                    {
                        WriteString(sb, k);
                        Write(sb, o[k]);
                    }
                    sb.Append('}');
                    return;
                }
                default:
                    throw new NotSupportedException("표에 올 수 없는 값: " + t.Type);
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('s');
            sb.Append(s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.Append(':');
            sb.Append(s);
        }

        /// <summary>바이트를 소문자 16진수로.</summary>
        public static string Hex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
