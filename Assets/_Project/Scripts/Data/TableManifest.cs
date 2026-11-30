using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using PD.Core;

namespace PD.Data
{
    /// <summary>
    /// 표 묶음의 목록 (원격 표, Direction/08 1장). 앱에 든 표에도 하나(<c>Assets/_Project/Config/tables_manifest.json</c>), 원격에도 하나 있다.
    /// <code>{"format":1,"bundle":1,"min_app":"1.0","tables":{"account_level":"&lt;지문&gt;", …}}</code>
    /// <list type="bullet">
    /// <item><c>bundle</c>: 묶음 판 번호. 클수록 새것이다. 앱에 든 묶음보다 큰 원격 묶음만 받는다.</item>
    /// <item><c>min_app</c>: 이 묶음을 쓰는 데 필요한 앱의 가장 낮은 판 (예: 새 표가 새 코드를 바라면). 앱이 낮으면 받지도 쓰지도 않는다.</item>
    /// <item><c>tables</c>: 표 이름(파일 이름에서 <c>.json</c>을 뗀 것) → <see cref="TableFingerprint"/>. 목록에 없는 표는 그 묶음에 없는 것이다.</item>
    /// </list>
    /// 글로 쓸 때는 표 이름의 순서(UTF-16), 빈칸 없이 쓴다 (같은 목록이면 같은 글).
    /// </summary>
    public sealed class TableManifest
    {
        public const int Format = 1;

        public long Bundle;
        public string MinApp = "0";
        public readonly SortedDictionary<string, string> Tables = new SortedDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>표 묶음에서 목록을 만든다 (지문을 낸다).</summary>
        public static TableManifest Of(TableSet t, long bundle, string minApp)
        {
            var m = new TableManifest { Bundle = bundle, MinApp = minApp };
            if (bundle < 0) throw new ArgumentException("bundle은 0 이상이다");
            if (!AppVersion.IsValid(minApp)) throw new ArgumentException("min_app이 판의 꼴이 아니다: " + minApp);
            foreach (string name in t.Names)
            {
                if (!IsName(name)) throw new ArgumentException("표 이름이 목록에 쓸 수 없는 꼴이다: " + name);
                m.Tables[name] = TableFingerprint.Of(t.Get(name));
            }
            return m;
        }

        /// <summary>목록의 글을 읽는다. 꼴이 틀리면 <see cref="InvalidDataException"/>.</summary>
        public static TableManifest Parse(string json)
        {
            JToken root;
            try
            {
                root = TableJson.Parse(json);
            }
            catch (Exception e)
            {
                throw new InvalidDataException("표 목록이 JSON이 아니다: " + e.Message, e);
            }
            var o = root as JObject;
            if (o == null) throw new InvalidDataException("표 목록이 객체가 아니다");
            JToken f = o["format"], b = o["bundle"], a = o["min_app"], t = o["tables"];
            if (!IsNumber(f) || JsValue.ToNumber(f) != Format) throw new InvalidDataException("표 목록의 format이 " + Format + "이 아니다");
            if (!IsNumber(b)) throw new InvalidDataException("표 목록의 bundle이 수가 아니다");
            double bn = JsValue.ToNumber(b);
            if (!(bn >= 0) || bn != Math.Floor(bn) || bn > 9007199254740991) throw new InvalidDataException("표 목록의 bundle이 0 이상의 정수가 아니다");
            if (a == null || a.Type != JTokenType.String || !AppVersion.IsValid((string)a)) throw new InvalidDataException("표 목록의 min_app이 판의 꼴이 아니다");
            var tables = t as JObject;
            if (tables == null) throw new InvalidDataException("표 목록의 tables가 객체가 아니다");
            var m = new TableManifest { Bundle = (long)bn, MinApp = (string)a };
            foreach (JProperty p in tables.Properties())
            {
                if (!IsName(p.Name)) throw new InvalidDataException("표 이름이 틀렸다: " + p.Name);
                if (p.Value.Type != JTokenType.String || !IsFingerprint((string)p.Value)) throw new InvalidDataException("표 " + p.Name + "의 지문이 틀렸다");
                m.Tables[p.Name] = (string)p.Value;
            }
            return m;
        }

        /// <summary>목록의 글 (이름 순, 빈칸 없음).</summary>
        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"format\":").Append(Format).Append(",\"bundle\":").Append(JsNum.ToString(Bundle)).Append(",\"min_app\":");
            JsJson.Quote(sb, MinApp);
            sb.Append(",\"tables\":{");
            bool first = true;
            foreach (var kv in Tables)
            {
                if (!first) sb.Append(',');
                first = false;
                JsJson.Quote(sb, kv.Key);
                sb.Append(':');
                JsJson.Quote(sb, kv.Value);
            }
            sb.Append("}}");
            return sb.ToString();
        }

        /// <summary>표 이름: 영문 소문자, 숫자, 밑줄 (파일 이름으로 쓰므로 그 밖은 받지 않는다).</summary>
        public static bool IsName(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 64) return false;
            foreach (char c in s)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }

        /// <summary>지문: 소문자 16진수 64자리 (SHA-256).</summary>
        public static bool IsFingerprint(string s)
        {
            if (s == null || s.Length != 64) return false;
            foreach (char c in s)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        static bool IsNumber(JToken v)
        {
            return v != null && (v.Type == JTokenType.Integer || v.Type == JTokenType.Float);
        }
    }

    /// <summary>앱의 판 (유니티 <c>Application.version</c>, 예 "1.0", "1.2.10"). 점으로 나눈 수들을 앞에서부터 견준다 (없는 자리는 0).</summary>
    public static class AppVersion
    {
        /// <summary>0 이상의 정수(아홉 자리까지) 1 ~ 4개를 점으로 이은 꼴.</summary>
        public static bool IsValid(string v)
        {
            if (string.IsNullOrEmpty(v)) return false;
            string[] parts = v.Split('.');
            if (parts.Length > 4) return false;
            foreach (string p in parts)
            {
                if (p.Length == 0 || p.Length > 9) return false;
                foreach (char c in p) if (c < '0' || c > '9') return false;
            }
            return true;
        }

        /// <summary>a가 b보다 낮으면 음수, 같으면 0, 높으면 양수. 꼴이 틀리면 <see cref="ArgumentException"/>.</summary>
        public static int Compare(string a, string b)
        {
            if (!IsValid(a)) throw new ArgumentException("판의 꼴이 아니다: " + a);
            if (!IsValid(b)) throw new ArgumentException("판의 꼴이 아니다: " + b);
            string[] x = a.Split('.'), y = b.Split('.');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                long p = i < x.Length ? long.Parse(x[i], System.Globalization.CultureInfo.InvariantCulture) : 0;
                long q = i < y.Length ? long.Parse(y[i], System.Globalization.CultureInfo.InvariantCulture) : 0;
                if (p != q) return p < q ? -1 : 1;
            }
            return 0;
        }
    }
}
