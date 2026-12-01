using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// U3-b: 표 검사와 원격 표.
    /// 표 검사(PD.Data.TableCheck)는 HTML <c>Rules.validate(createDb(t))</c>와 같은 글을 내야 한다: 기준은 Tests/Golden/u3b_validate.json (Tools/golden/make_u3b.js).
    /// 원격 표(TableManifest, TableCache, RemoteTables)는 C#만의 것이라 가짜 소스로 확인한다 (서버는 아직 없다).
    /// </summary>
    public class U3bTableTests
    {
        static Dictionary<string, JsNode> _base;
        static TableSet _baseSet;

        static TableSet BaseSet
        {
            get
            {
                if (_baseSet == null) _baseSet = TableSet.LoadDirectory(TestPaths.DataDir);
                return _baseSet;
            }
        }

        static Dictionary<string, JsNode> BaseNodes
        {
            get
            {
                if (_base == null) _base = TableCheck.ToNodes(BaseSet);
                return _base;
            }
        }

        static string ManifestPath
        {
            get { return Path.Combine(TestPaths.ProjectRoot, "Assets", "_Project", "Config", "tables_manifest.json"); }
        }

        /// <summary>값을 그대로 베낀다 (-0도 그대로).</summary>
        static JsNode Clone(JsNode v)
        {
            if (v.IsArray)
            {
                var a = JsNode.NewArray();
                foreach (JsNode x in v.Items) a.Add(Clone(x));
                return a;
            }
            if (v.IsObject)
            {
                var o = JsNode.NewObject();
                foreach (string k in v.Props.Keys()) o.Set(k, Clone(v.Props[k]));
                return o;
            }
            return v;
        }

        static JsNode Step(JsNode node, JToken key)
        {
            if (node.IsArray) return node.Items[(int)(long)key];
            return node.Get(JsValue.ToJsString(key));
        }

        /// <summary>make_u3b.js의 applyOp와 같다.</summary>
        static void Apply(Dictionary<string, JsNode> t, HashSet<string> own, JArray op)
        {
            string kind = (string)op[0], table = (string)op[1];
            if (kind == "drop")
            {
                t.Remove(table);
                return;
            }
            if (!own.Contains(table))
            {
                t[table] = Clone(t[table]);
                own.Add(table);
            }
            var p = (JArray)op[2];
            JsNode o = t[table];
            if (kind == "push")
            {
                foreach (JToken k in p) o = Step(o, k);
                o.Add(TableCheck.NodeOf(op[3]));
                return;
            }
            for (int i = 0; i < p.Count - 1; i++) o = Step(o, p[i]);
            JToken last = p[p.Count - 1];
            if (kind == "set")
            {
                if (o.IsArray) o.Items[(int)(long)last] = TableCheck.NodeOf(op[3]);
                else o.Set(JsValue.ToJsString(last), TableCheck.NodeOf(op[3]));
            }
            else if (kind == "del")
            {
                if (o.IsArray) o.Items.RemoveAt((int)(long)last);
                else o.Props.Remove(JsValue.ToJsString(last));
            }
            else throw new ArgumentException("모르는 일: " + kind);
        }

        static string Show(IList<string> list)
        {
            return list == null ? "throw" : "[" + list.Count + "] " + string.Join(" | ", list);
        }

        // ───── 표 검사가 HTML과 같은지 ─────

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void ValidateSameAsHtml()
        {
            JObject g = TestPaths.Golden("u3b_validate.json");
            var cases = (JArray)g["cases"];
            var bad = new List<string>();
            int thrown = 0, lines = 0;
            const int every = 3;                                   // 에디터에서는 세 판마다 하나 (TestBudget)
            for (int i = 0; i < cases.Count; i++)
            {
                if (!TestBudget.Take(i, every)) continue;
                var c = (JObject)cases[i];
                var t = new Dictionary<string, JsNode>(BaseNodes, StringComparer.Ordinal);
                var own = new HashSet<string>(StringComparer.Ordinal);
                foreach (JToken op in (JArray)c["ops"]) Apply(t, own, (JArray)op);
                List<string> want = null;
                if (c["out"].Type == JTokenType.Array)
                {
                    want = new List<string>();
                    foreach (JToken x in (JArray)c["out"]) want.Add((string)x);
                    lines += want.Count;
                }
                else thrown++;
                List<string> got;
                try
                {
                    got = TableCheck.Errors(t);
                }
                catch (TableShapeException)
                {
                    got = null;
                }
                string a = Show(want), b = Show(got);
                if (a != b) bad.Add("판 " + i + " " + OpsText((JArray)c["ops"]) + "\n  HTML: " + Cut(a) + "\n  C#:   " + Cut(b));
            }
            if (bad.Count > 0) Assert.Fail(bad.Count + "판이 HTML과 다르다 (" + cases.Count + "판 가운데). 처음 넷:\n" + string.Join("\n", bad.GetRange(0, Math.Min(4, bad.Count))));
            Assert.Greater(cases.Count, 300);
            Assert.Greater(thrown, TestBudget.Least(10, every), "멈추는 판이 너무 적다");
            Assert.Greater(lines, TestBudget.Least(500, every), "검사 글이 너무 적다");
            TestContext.WriteLine(cases.Count + "판, 멈춤 " + thrown + ", 검사 글 " + lines + "줄");
        }

        static string OpsText(JArray ops)
        {
            var a = new List<string>();
            foreach (JToken op in ops)
            {
                var parts = new List<string>();
                foreach (JToken x in (JArray)op) parts.Add(x.Type == JTokenType.Array ? "[…]" : JsValue.ToJsString(x));
                a.Add(string.Join(" ", parts));
            }
            return "{" + string.Join("; ", a) + "}";
        }

        static string Cut(string s)
        {
            return s.Length > 400 ? s.Substring(0, 400) + "…" : s;
        }

        [Test]
        public void CurrentTablesPass()
        {
            Assert.AreEqual(0, TableCheck.Errors(BaseSet).Count);
            string why;
            Assert.IsTrue(RemoteTables.Accept(BaseSet, out why), why);
        }

        // ───── 표 목록 ─────

        [Test]
        public void BundledManifestMatchesData()
        {
            string text = File.ReadAllText(ManifestPath, new UTF8Encoding(false));
            TableManifest m = TableManifest.Parse(text);
            TableManifest now = TableManifest.Of(BaseSet, m.Bundle, m.MinApp);
            Assert.AreEqual(now.ToJson(), text, "표가 바뀌었다: node Tools/tables/make_manifest.js 를 돌려 Assets/_Project/Config/tables_manifest.json을 다시 만든다");
            Assert.AreEqual(BaseSet.Count, m.Tables.Count);
            Assert.AreEqual(text, m.ToJson(), "읽고 다시 쓰면 같은 글");
        }

        [Test]
        public void ManifestRejectsBadShapes()
        {
            string fp = new string('a', 64);
            Func<string, bool> ok = json =>
            {
                try
                {
                    TableManifest.Parse(json);
                    return true;
                }
                catch (InvalidDataException)
                {
                    return false;
                }
            };
            Assert.IsTrue(ok("{\"format\":1,\"bundle\":3,\"min_app\":\"1.2.3\",\"tables\":{\"stage\":\"" + fp + "\"}}"));
            Assert.IsTrue(ok("{\"format\":1,\"bundle\":0,\"min_app\":\"1\",\"tables\":{}}"));
            foreach (string bad in new[]
            {
                "", "[]", "{\"format\":2,\"bundle\":1,\"min_app\":\"1\",\"tables\":{}}", "{\"format\":1,\"bundle\":-1,\"min_app\":\"1\",\"tables\":{}}",
                "{\"format\":1,\"bundle\":1.5,\"min_app\":\"1\",\"tables\":{}}", "{\"format\":1,\"bundle\":\"1\",\"min_app\":\"1\",\"tables\":{}}",
                "{\"format\":1,\"bundle\":1,\"min_app\":\"1.x\",\"tables\":{}}", "{\"format\":1,\"bundle\":1,\"min_app\":1,\"tables\":{}}",
                "{\"format\":1,\"bundle\":1,\"min_app\":\"1\",\"tables\":[]}", "{\"format\":1,\"bundle\":1,\"min_app\":\"1\",\"tables\":{\"../x\":\"" + fp + "\"}}",
                "{\"format\":1,\"bundle\":1,\"min_app\":\"1\",\"tables\":{\"Stage\":\"" + fp + "\"}}", "{\"format\":1,\"bundle\":1,\"min_app\":\"1\",\"tables\":{\"stage\":\"" + fp.ToUpperInvariant() + "\"}}",
                "{\"format\":1,\"bundle\":1,\"min_app\":\"1\",\"tables\":{\"stage\":\"abc\"}}",
            })
                Assert.IsFalse(ok(bad), bad);
        }

        [Test]
        public void AppVersionCompare()
        {
            Assert.AreEqual(0, AppVersion.Compare("1.0", "1"));
            Assert.AreEqual(0, AppVersion.Compare("1.0.0", "1.0"));
            Assert.Less(AppVersion.Compare("1.2.9", "1.2.10"), 0);
            Assert.Greater(AppVersion.Compare("2", "1.99.99"), 0);
            Assert.Less(AppVersion.Compare("0.9", "1.0"), 0);
            Assert.IsFalse(AppVersion.IsValid("1.0a"));
            Assert.IsFalse(AppVersion.IsValid("1..0"));
            Assert.IsFalse(AppVersion.IsValid(""));
            Assert.IsFalse(AppVersion.IsValid("1.2.3.4.5"));
            Assert.IsTrue(AppVersion.IsValid("1.2.3.4"));
            Assert.IsFalse(RemoteTableConfig.Parse(File.ReadAllText(Path.Combine(TestPaths.ProjectRoot, "Assets", "_Project", "Config", "remote_tables.json"))).Enabled, "서버가 없으니 주소는 비어 있다");
            Assert.IsTrue(RemoteTableConfig.Parse("{\"base_url\":\"https://x\"}").Enabled);
        }

        // ───── 원격 표 (가짜 소스) ─────

        /// <summary>앱의 표 하나를 고친 글.</summary>
        static string Edited(string table, Action<JsNode> edit)
        {
            JsNode n = Clone(BaseNodes[table]);
            edit(n);
            return JsJson.Stringify(n);
        }

        /// <summary>앱의 표에 몇 개를 바꾸고 뺀 묶음과 그 목록.</summary>
        static TableManifest Remote(long bundle, string minApp, IDictionary<string, string> changed, IEnumerable<string> removed, out Dictionary<string, string> texts)
        {
            texts = new Dictionary<string, string>(StringComparer.Ordinal);
            var gone = new HashSet<string>(removed ?? new string[0], StringComparer.Ordinal);
            foreach (string name in BaseSet.Names)
            {
                if (gone.Contains(name)) continue;
                string t;
                texts[name] = changed != null && changed.TryGetValue(name, out t) ? t : AppBundle.Text(name);
            }
            if (changed != null) foreach (var kv in changed) texts[kv.Key] = kv.Value;
            return TableManifest.Of(TableSet.FromJson(texts), bundle, minApp);
        }

        static TableBundle _app;

        static TableBundle AppBundle
        {
            get
            {
                if (_app == null) _app = TableBundle.FromDirectory(TestPaths.DataDir, ManifestPath);
                return _app;
            }
        }

        sealed class FakeSource : ITableSource
        {
            public string ManifestText;
            public Dictionary<string, string> Texts = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly List<string> Asked = new List<string>();
            public bool FailManifest;
            public string Corrupt;   // 이 표는 다른 글을 준다

            public Task<string> GetManifestAsync(CancellationToken ct)
            {
                if (FailManifest) throw new IOException("서버가 없다");
                return Task.FromResult(ManifestText);
            }

            public Task<string> GetTableAsync(string name, string fingerprint, CancellationToken ct)
            {
                Asked.Add(name);
                string t;
                if (!Texts.TryGetValue(name, out t)) throw new FileNotFoundException(name);
                if (name == Corrupt) t = t.Replace("1", "2");
                return Task.FromResult(t);
            }
        }

        static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "pd_tables_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        static TableUpdateResult Update(FakeSource src, TableCache cache, TableChoice cur, string app = "1.0")
        {
            return RemoteTables.UpdateAsync(src, AppBundle, cache, cur, app, CancellationToken.None).GetAwaiter().GetResult();
        }

        static double GrantAmount(TableSet t)
        {
            return JsValue.ToNumber(((JArray)t.Get("grant_start")["rows"])[0]["amount"]);
        }

        [Test]
        public void ChooseAndUpdate()
        {
            string dir = TempDir();
            try
            {
                var cache = new TableCache(dir);
                // 받아 둔 표가 없으면 앱의 표
                TableChoice cur = RemoteTables.Choose(AppBundle, cache, "1.0");
                Assert.AreEqual(TableOrigin.Bundled, cur.Origin);
                Assert.AreEqual(1, cur.Manifest.Bundle);
                Assert.AreEqual(10, GrantAmount(cur.Tables));
                // 원격 묶음 2: 시작 지급 10 → 12 (표 하나만 다르다)
                Dictionary<string, string> texts;
                string grant12 = Edited("grant_start", n => n.Get("rows").Items[0].Set("amount", JsNode.Num(12)));
                TableManifest m2 = Remote(2, "1.0", new Dictionary<string, string> { { "grant_start", grant12 } }, null, out texts);
                var src = new FakeSource { ManifestText = m2.ToJson(), Texts = texts };
                // 앱이 낮으면 받지 않는다
                TableUpdateResult r = Update(src, cache, cur, "0.9");
                Assert.AreEqual(TableUpdateStatus.NeedAppUpdate, r.Status);
                Assert.AreEqual(0, src.Asked.Count);
                // 받는다: 바뀐 표 하나만
                r = Update(src, cache, cur);
                Assert.AreEqual(TableUpdateStatus.Updated, r.Status, r.Note);
                Assert.AreEqual(new[] { "grant_start" }, src.Asked.ToArray());
                Assert.AreEqual(12, GrantAmount(r.Choice.Tables));
                Assert.AreEqual(2, cache.ReadManifest().Bundle);
                Assert.AreEqual(1, Directory.GetFiles(Path.Combine(dir, "t")).Length, "앱의 표와 같은 표는 따로 두지 않는다");
                // 다음에 켤 때: 받아 둔 표
                TableChoice next = RemoteTables.Choose(AppBundle, cache, "1.0");
                Assert.AreEqual(TableOrigin.Cached, next.Origin, next.Note);
                Assert.AreEqual(12, GrantAmount(next.Tables));
                Assert.AreEqual(m2.Tables.Count, next.Tables.Count);
                // 같은 묶음이면 할 일이 없다
                src.Asked.Clear();
                Assert.AreEqual(TableUpdateStatus.UpToDate, Update(src, cache, next).Status);
                Assert.AreEqual(0, src.Asked.Count);
                // 앱의 판이 받아 둔 표가 바라는 것보다 낮으면 앱의 표
                TableManifest m3;
                string grant13 = Edited("grant_start", n => n.Get("rows").Items[0].Set("amount", JsNode.Num(13)));
                m3 = Remote(3, "2.0", new Dictionary<string, string> { { "grant_start", grant13 } }, null, out texts);
                src = new FakeSource { ManifestText = m3.ToJson(), Texts = texts };
                Assert.AreEqual(TableUpdateStatus.Updated, Update(src, cache, next, "2.1").Status);
                Assert.AreEqual(TableOrigin.Bundled, RemoteTables.Choose(AppBundle, cache, "1.9").Origin);
                Assert.AreEqual(13, GrantAmount(RemoteTables.Choose(AppBundle, cache, "2.0").Tables));
                Assert.AreEqual(1, Directory.GetFiles(Path.Combine(dir, "t")).Length, "옛 묶음의 표 파일은 지운다");
                // 받아 둔 표 파일이 망가지면(지문이 다르면) 앱의 표
                string f = Directory.GetFiles(Path.Combine(dir, "t"))[0];
                File.WriteAllText(f, File.ReadAllText(f).Replace("13", "14"));
                TableChoice broken = RemoteTables.Choose(AppBundle, cache, "2.0");
                Assert.AreEqual(TableOrigin.Bundled, broken.Origin);
                StringAssert.Contains("지문", broken.Note);
                // 받아 둔 표의 묶음 판이 앱의 것과 같으면 앱의 표 (같은 판이면 앱이 먼저)
                Dictionary<string, string> same;
                TableManifest m1 = Remote(1, "1.0", new Dictionary<string, string> { { "grant_start", grant12 } }, null, out same);
                var cache1 = new TableCache(Path.Combine(dir, "same"));
                cache1.Commit(m1, new Dictionary<string, string> { { "grant_start", grant12 } });
                Assert.AreEqual(TableOrigin.Bundled, RemoteTables.Choose(AppBundle, cache1, "1.0").Origin);
                // 앱의 표가 받아 둔 표보다 새로우면(앱을 새로 냄) 앱의 표
                var newerApp = new TableBundle(TableManifest.Parse(AppBundle.Manifest.ToJson().Replace("\"bundle\":1,", "\"bundle\":5,")), AllTexts());
                Assert.AreEqual(TableOrigin.Bundled, RemoteTables.Choose(newerApp, cache, "9.0").Origin);
                cache.Clear();
                Assert.IsNull(cache.ReadManifest());
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        static Dictionary<string, string> AllTexts()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string n in BaseSet.Names) d[n] = AppBundle.Text(n);
            return d;
        }

        [Test]
        public void UpdateRejectsBadBundles()
        {
            string dir = TempDir();
            try
            {
                var cache = new TableCache(dir);
                TableChoice cur = RemoteTables.Choose(AppBundle, cache, "1.0");
                Dictionary<string, string> texts;
                // 1) 서버가 없다
                Assert.AreEqual(TableUpdateStatus.Failed, Update(new FakeSource { FailManifest = true }, cache, cur).Status);
                // 2) 목록이 망가졌다
                Assert.AreEqual(TableUpdateStatus.Failed, Update(new FakeSource { ManifestText = "{\"format\":1" }, cache, cur).Status);
                // 3) 받은 표의 지문이 목록과 다르다
                string grant12 = Edited("grant_start", n => n.Get("rows").Items[0].Set("amount", JsNode.Num(12)));
                TableManifest m = Remote(2, "1.0", new Dictionary<string, string> { { "grant_start", grant12 } }, null, out texts);
                TableUpdateResult r = Update(new FakeSource { ManifestText = m.ToJson(), Texts = texts, Corrupt = "grant_start" }, cache, cur);
                Assert.AreEqual(TableUpdateStatus.Failed, r.Status);
                StringAssert.Contains("지문", r.Note);
                // 4) 표 검사를 지나지 못한다 (뽑기 확률의 합이 100이 아님)
                string rate = Edited("rate_gacha_main", n => n.Get("rows").Items[0].Set("rate_pct", JsNode.Num(1)));
                m = Remote(2, "1.0", new Dictionary<string, string> { { "rate_gacha_main", rate } }, null, out texts);
                r = Update(new FakeSource { ManifestText = m.ToJson(), Texts = texts }, cache, cur);
                Assert.AreEqual(TableUpdateStatus.Failed, r.Status);
                StringAssert.Contains("rate_gacha_main: 확률의 합이 100이 아니다", r.Note);
                // 5) 꼭 있어야 할 표가 빠졌다 (HTML도 createDb에서 멈춘다)
                m = Remote(2, "1.0", null, new[] { "theme" }, out texts);
                Assert.AreEqual(TableUpdateStatus.Failed, Update(new FakeSource { ManifestText = m.ToJson(), Texts = texts }, cache, cur).Status);
                // 6) 소스가 표를 주지 못한다
                m = Remote(2, "1.0", new Dictionary<string, string> { { "grant_start", grant12 } }, null, out texts);
                texts.Remove("grant_start");
                Assert.AreEqual(TableUpdateStatus.Failed, Update(new FakeSource { ManifestText = m.ToJson(), Texts = texts }, cache, cur).Status);
                // 어느 경우에도 받아 둔 표는 생기지 않는다
                Assert.IsNull(cache.ReadManifest());
                Assert.AreEqual(TableOrigin.Bundled, RemoteTables.Choose(AppBundle, cache, "1.0").Origin);
                // 7) 새 표를 더하는 묶음 (앱에 없는 표)
                m = Remote(2, "1.0", new Dictionary<string, string> { { "zz_new", "{\"rows\":[1,2,3]}" } }, null, out texts);
                r = Update(new FakeSource { ManifestText = m.ToJson(), Texts = texts }, cache, cur);
                Assert.AreEqual(TableUpdateStatus.Updated, r.Status, r.Note);
                Assert.IsTrue(RemoteTables.Choose(AppBundle, cache, "1.0").Tables.Has("zz_new"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void CacheCommitIsAllOrNothing()
        {
            string dir = TempDir();
            try
            {
                var cache = new TableCache(dir);
                TableChoice cur = RemoteTables.Choose(AppBundle, cache, "1.0");
                Dictionary<string, string> texts;
                string grant12 = Edited("grant_start", n => n.Get("rows").Items[0].Set("amount", JsNode.Num(12)));
                TableManifest m2 = Remote(2, "1.0", new Dictionary<string, string> { { "grant_start", grant12 } }, null, out texts);
                Assert.AreEqual(TableUpdateStatus.Updated, Update(new FakeSource { ManifestText = m2.ToJson(), Texts = texts }, cache, cur).Status);
                // 묶음 3의 표 파일만 쓰고 목록을 바꾸기 전에 꺼졌다: 남은 .tmp와 새 표 파일이 있어도 목록은 묶음 2를 온전히 가리킨다
                string grant15 = Edited("grant_start", n => n.Get("rows").Items[0].Set("amount", JsNode.Num(15)));
                TableManifest m3 = Remote(3, "1.0", new Dictionary<string, string> { { "grant_start", grant15 } }, null, out texts);
                File.WriteAllText(cache.TablePath("grant_start", m3.Tables["grant_start"]), grant15);
                File.WriteAllText(cache.ManifestPath + ".tmp", m3.ToJson().Substring(0, 40));
                TableChoice c = RemoteTables.Choose(AppBundle, cache, "1.0");
                Assert.AreEqual(TableOrigin.Cached, c.Origin, c.Note);
                Assert.AreEqual(2, c.Manifest.Bundle);
                Assert.AreEqual(12, GrantAmount(c.Tables));
                // 다시 받으면 이미 있는 파일은 쓰지 않고 목록만 바꾼다
                var src = new FakeSource { ManifestText = m3.ToJson(), Texts = texts };
                TableUpdateResult r = Update(src, cache, c);
                Assert.AreEqual(TableUpdateStatus.Updated, r.Status, r.Note);
                Assert.AreEqual(0, r.Downloaded, "이미 받아 둔 표 파일(지문이 맞음)은 다시 받지 않는다");
                Assert.AreEqual(15, GrantAmount(RemoteTables.Choose(AppBundle, cache, "1.0").Tables));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
