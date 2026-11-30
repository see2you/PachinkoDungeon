using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// U2-a: Assets/_Project/Data/의 표를 PD.Data가 모두 읽고, 읽은 값이 HTML의 loadTables()와 같은지.
    /// 기준은 Tests/Golden/u2a_tables.json (Tools/golden/make_u2a.js가 HTML의 Build/data/와 rules.js로 만든 것).
    /// </summary>
    public class U2aTableTests
    {
        static JObject _g;
        static TableSet _set;

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u2a_tables.json");
                return _g;
            }
        }

        static TableSet Set
        {
            get
            {
                if (_set == null) _set = TableSet.LoadDirectory(TestPaths.DataDir);
                return _set;
            }
        }

        static List<string> GoldenNames()
        {
            var names = new List<string>();
            foreach (JToken t in (JArray)G["tables"]) names.Add((string)t["name"]);
            return names;
        }

        [Test]
        public void DataFolderHasSameTablesAsHtml()
        {
            var want = GoldenNames();
            var got = new List<string>();
            foreach (string f in Directory.GetFiles(TestPaths.DataDir, "*.json")) got.Add(Path.GetFileNameWithoutExtension(f));
            got.Sort(StringComparer.Ordinal);
            Assert.AreEqual((int)G["count"], want.Count);
            CollectionAssert.AreEqual(want, got);
        }

        [Test]
        public void LoadsAllTables()
        {
            Assert.AreEqual((int)G["count"], Set.Count);
            CollectionAssert.AreEqual(GoldenNames(), Set.Names);
        }

        [Test]
        public void EachTableSameAsHtml()
        {
            var fails = new List<string>();
            using (var sha = SHA256.Create())
            {
                foreach (JToken e in (JArray)G["tables"])
                {
                    string name = (string)e["name"];
                    JToken t = Set.Get(name);
                    string fileSha = TableFingerprint.Hex(sha.ComputeHash(File.ReadAllBytes(Path.Combine(TestPaths.DataDir, name + ".json"))));
                    if (fileSha != (string)e["fileSha256"]) fails.Add(name + ": 파일이 HTML의 Build/data와 다르다");
                    if (TableFingerprint.Of(t) != (string)e["fingerprint"]) fails.Add(name + ": 읽은 값이 HTML과 다르다");
                    string kind = t.Type == JTokenType.Array ? "array" : t.Type == JTokenType.Object ? "object" : "other";
                    if (kind != (string)e["kind"]) fails.Add(name + ": 모양 " + kind);
                    var keys = new List<string>();
                    if (t is JObject) foreach (var p in ((JObject)t).Properties()) keys.Add(p.Name);
                    keys.Sort(StringComparer.Ordinal);
                    if (string.Join(",", keys) != string.Join(",", ((JArray)e["keys"]).ToObject<string[]>())) fails.Add(name + ": 열쇠 " + string.Join(",", keys));
                    int rows = t["rows"] is JArray ? ((JArray)t["rows"]).Count : -1;
                    int cols = t["cols"] is JArray ? ((JArray)t["cols"]).Count : -1;
                    if (rows != (int)e["rows"]) fails.Add(name + ": rows " + rows);
                    if (cols != (int)e["cols"]) fails.Add(name + ": cols " + cols);
                    if (Leaves(t) != (int)e["leaves"]) fails.Add(name + ": 값 수 " + Leaves(t));
                }
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void ByKeySameAsHtml()
        {
            var fails = new List<string>();
            foreach (JToken e in (JArray)G["byKey"])
            {
                string table = (string)e["table"], field = (string)e["field"], key = (string)e["key"];
                var rows = Set.Get(table)[field] as JArray ?? new JArray();
                Dictionary<string, JObject> m = TableRows.ByKey(rows, key);
                var keys = new List<string>(m.Keys);
                keys.Sort(StringComparer.Ordinal);
                var o = new JObject();
                foreach (var kv in m) o[kv.Key] = kv.Value;
                string label = table + "." + field + " by " + key;
                if (string.Join("|", keys) != string.Join("|", ((JArray)e["keys"]).ToObject<string[]>())) fails.Add(label + ": 열쇠가 다르다 " + string.Join("|", keys));
                if (TableFingerprint.Of(o) != (string)e["fingerprint"]) fails.Add(label + ": 값이 다르다");
            }
            Assert.AreEqual(0, fails.Count, string.Join("\n", fails));
        }

        [Test]
        public void RowObjSameAsHtml()
        {
            var list = (JArray)G["rowObj"];
            Assert.Greater(list.Count, 0);
            foreach (JToken e in list)
            {
                string table = (string)e["table"];
                var cols = (JArray)Set.Get(table)["cols"];
                var rows = Set.Rows(table);
                var a = new JArray();
                foreach (JToken r in rows) a.Add(TableRows.RowObj(cols, (JArray)r));
                Assert.AreEqual((int)e["rows"], a.Count, table);
                Assert.AreEqual((string)e["fingerprint"], TableFingerprint.Of(a), table + "의 rowObj");
            }
        }

        [Test]
        public void AccessorsWork()
        {
            Assert.IsTrue(Set.Has("char"));
            Assert.IsFalse(Set.Has("no_such_table"));
            Assert.IsNull(Set.TryGet("no_such_table"));
            Assert.Throws<KeyNotFoundException>(delegate { Set.Get("no_such_table"); });
            Assert.Greater(Set.Rows("char").Count, 0);
            Assert.IsNotNull(Set.Value("cfg_pinball"));
            Assert.Throws<InvalidDataException>(delegate { Set.Rows("cfg_pinball"); });
        }

        [Test]
        public void BadJsonIsReported()
        {
            var texts = new[] { new KeyValuePair<string, string>("bad", "{\"a\": 1,") };
            var ex = Assert.Throws<InvalidDataException>(delegate { TableSet.FromJson(texts); });
            StringAssert.Contains("bad", ex.Message);
        }

        [Test]
        public void DateLikeStringStaysString()
        {
            JToken t = TableJson.Parse("{\"d\": \"2026-11-30T17:00:00\", \"x\": 1.0, \"n\": 3}");
            Assert.AreEqual(JTokenType.String, t["d"].Type);
            Assert.AreEqual("2026-11-30T17:00:00", (string)t["d"]);
            Assert.AreEqual(1.0, JsValue.ToNumber(t["x"]));
            Assert.AreEqual("1", JsValue.ToJsString(t["x"]));
            Assert.AreEqual("3", JsValue.ToJsString(t["n"]));
            Assert.AreEqual("undefined", JsValue.ToJsString(t["missing"]));
        }

        static int Leaves(JToken t)
        {
            var c = t as JContainer;
            if (c == null) return 1;
            int n = 0;
            if (c is JObject) foreach (var p in ((JObject)c).Properties()) n += Leaves(p.Value);
            else foreach (JToken x in c) n += Leaves(x);
            return n;
        }
    }
}
