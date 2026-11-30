using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>
    /// 표 묶음. HTML의 <c>tools/build_data.js</c>의 <c>loadTables()</c>가 만드는 것(<c>{ 표 이름: 표 }</c>)과 같다.
    /// 표의 이름은 파일 이름에서 <c>.json</c>을 뗀 것이고(<c>Build/data/</c>와 같다), 차례는 이름의 순서(JS의 <c>sort()</c>, UTF-16 순)다.
    /// 값은 손대지 않고 그대로 둔다. 규칙이 쓰는 모양(HTML의 <c>createDb</c>)은 규칙을 옮길 때 그 위에 만든다.
    /// </summary>
    public sealed class TableSet
    {
        readonly Dictionary<string, JToken> _tables;
        readonly List<string> _names;

        TableSet(Dictionary<string, JToken> tables, List<string> names)
        {
            _tables = tables;
            _names = names;
        }

        /// <summary>표 이름들 (이름 순).</summary>
        public IReadOnlyList<string> Names
        {
            get { return _names; }
        }

        public int Count
        {
            get { return _names.Count; }
        }

        public bool Has(string name)
        {
            return _tables.ContainsKey(name);
        }

        /// <summary>표 하나. 없으면 예외 (HTML은 <c>t.이름</c>이 undefined가 되어 그 자리에서 멈춘다).</summary>
        public JToken Get(string name)
        {
            JToken t;
            if (!_tables.TryGetValue(name, out t)) throw new KeyNotFoundException("표가 없다: " + name);
            return t;
        }

        public JToken this[string name]
        {
            get { return Get(name); }
        }

        /// <summary>없으면 null (HTML의 <c>t.이름 ? … : 기본값</c>).</summary>
        public JToken TryGet(string name)
        {
            JToken t;
            return _tables.TryGetValue(name, out t) ? t : null;
        }

        /// <summary>표의 <c>rows</c> (HTML의 <c>t.이름.rows</c>).</summary>
        public JArray Rows(string name)
        {
            var a = Get(name)["rows"] as JArray;
            if (a == null) throw new InvalidDataException("표 " + name + "에 rows가 없다");
            return a;
        }

        /// <summary>표의 <c>value</c> (HTML의 <c>t.이름.value</c>).</summary>
        public JObject Value(string name)
        {
            var o = Get(name)["value"] as JObject;
            if (o == null) throw new InvalidDataException("표 " + name + "에 value가 없다");
            return o;
        }

        /// <summary>이름과 JSON 글의 짝들로 만든다. 앱에 넣은 기본 표, 원격에서 받은 표 모두 이 길로 들어온다.</summary>
        public static TableSet FromJson(IEnumerable<KeyValuePair<string, string>> texts)
        {
            var tables = new Dictionary<string, JToken>(StringComparer.Ordinal);
            foreach (var kv in texts)
            {
                if (string.IsNullOrEmpty(kv.Key)) throw new ArgumentException("표 이름이 비었다");
                if (tables.ContainsKey(kv.Key)) throw new ArgumentException("같은 이름의 표가 둘이다: " + kv.Key);
                JToken t;
                try
                {
                    t = TableJson.Parse(kv.Value);
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException("표 " + kv.Key + "를 읽지 못했다: " + ex.Message, ex);
                }
                tables.Add(kv.Key, t);
            }
            var names = new List<string>(tables.Keys);
            names.Sort(StringComparer.Ordinal);
            return new TableSet(tables, names);
        }

        /// <summary>
        /// 폴더의 <c>*.json</c>을 모두 읽는다 (HTML의 <c>loadTables()</c>와 같다). 에디터와 테스트에서 쓴다.
        /// 안드로이드에서는 앱 안의 파일을 이렇게 읽을 수 없으므로 PD.Game이 글을 모아 <see cref="FromJson"/>을 부른다.
        /// </summary>
        public static TableSet LoadDirectory(string dir)
        {
            if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("표 폴더가 없다: " + dir);
            var files = new List<string>(Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly));
            files.Sort(StringComparer.Ordinal);
            var texts = new List<KeyValuePair<string, string>>(files.Count);
            var utf8 = new UTF8Encoding(false, true);
            foreach (string f in files)
            {
                string fileName = Path.GetFileName(f);
                if (!fileName.EndsWith(".json", StringComparison.Ordinal)) continue;   // 대소문자가 다른 확장자는 HTML도 읽지 않는다
                string name = fileName.Substring(0, fileName.Length - 5);
                texts.Add(new KeyValuePair<string, string>(name, File.ReadAllText(f, utf8)));
            }
            return FromJson(texts);
        }
    }
}
