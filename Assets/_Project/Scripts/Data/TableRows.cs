using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using PD.Core;

namespace PD.Data
{
    /// <summary>
    /// 표의 줄을 다루는 HTML의 작은 함수들 (<c>js/rules.js</c> 맨 위의 <c>byKey</c>, <c>rowObj</c>).
    /// </summary>
    public static class TableRows
    {
        /// <summary>
        /// HTML의 <c>rowObj(cols, row)</c>: 열 이름과 값의 줄(배열)을 하나의 줄(객체)로.
        /// <c>cols</c>와 <c>rows</c>로 적은 표(<c>stage</c>, <c>chapter</c>, <c>dgn_*</c> 등)에 쓴다.
        /// 줄이 짧으면 남는 열은 JS처럼 undefined다 (여기서는 열이 없다).
        /// </summary>
        public static JObject RowObj(JArray cols, JArray row)
        {
            var o = new JObject();
            for (int i = 0; i < cols.Count; i++)
            {
                string key = JsValue.ToJsString(cols[i]);
                if (i < row.Count) o[key] = row[i];
                else o.Remove(key);
            }
            return o;
        }

        /// <summary>
        /// HTML의 <c>byKey(rows, key)</c>: 줄의 한 열 값을 열쇠로 삼은 사전. 열쇠는 JS처럼 글자로 바꾼다
        /// (수 1은 "1", 열이 없으면 "undefined"). 같은 열쇠면 뒤의 줄이 남는다.
        /// </summary>
        public static Dictionary<string, JObject> ByKey(JArray rows, string key)
        {
            var m = new Dictionary<string, JObject>(System.StringComparer.Ordinal);
            foreach (JToken t in rows)
            {
                var r = t as JObject;
                if (r == null) continue;
                m[JsValue.ToJsString(r[key])] = r;
            }
            return m;
        }
    }

    /// <summary>JSON 값을 JS의 <c>String(값)</c>과 같은 글자로 바꾼다.</summary>
    public static class JsValue
    {
        /// <summary>null(열이 없음)은 "undefined", JSON null은 "null".</summary>
        public static string ToJsString(JToken v)
        {
            if (v == null) return "undefined";
            switch (v.Type)
            {
                case JTokenType.Null: return "null";
                case JTokenType.Undefined: return "undefined";
                case JTokenType.Boolean: return (bool)v ? "true" : "false";
                case JTokenType.Integer:
                case JTokenType.Float:
                    return JsNum.ToString(ToNumber(v));
                case JTokenType.String: return (string)v;
                case JTokenType.Array:
                {
                    // Array.prototype.join(','): null과 undefined는 빈 글자
                    var sb = new StringBuilder();
                    var a = (JArray)v;
                    for (int i = 0; i < a.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        JToken x = a[i];
                        if (x == null || x.Type == JTokenType.Null || x.Type == JTokenType.Undefined) continue;
                        sb.Append(ToJsString(x));
                    }
                    return sb.ToString();
                }
                case JTokenType.Object: return "[object Object]";
                default: return v.ToString();
            }
        }

        /// <summary>JSON의 수를 JS의 number(double)로. 정수는 long으로 읽혀 있어도 double로 바꾼다.</summary>
        public static double ToNumber(JToken v)
        {
            var jv = v as JValue;
            if (jv == null) throw new System.InvalidCastException("수가 아니다: " + v.Type);
            object o = jv.Value;
            if (o is double) return (double)o;
            if (o is long) return (long)o;
            if (o is int) return (int)o;
            if (o is System.Numerics.BigInteger) return (double)(System.Numerics.BigInteger)o;
            if (o is decimal) return (double)(decimal)o;
            if (o is float) return (float)o;
            return System.Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
