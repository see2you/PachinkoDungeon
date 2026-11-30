using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PD.Core;
using PD.Core.Rules;
using PD.Data;
using PD.Save;

namespace PD.Tests
{
    /// <summary>
    /// U3-a: 저장 읽기와 쓰기. HTML <c>rules.js</c>의 <c>loadSave</c>(+ <c>loadInv</c>, <c>loadItems</c>)와 <c>JSON.stringify(save)</c>가 C#과 같은 결과를 내는지.
    /// 기준은 Tests/Golden/u3a_save.json (Tools/golden/make_u3a.js가 HTML 코드로 돌린 것).
    /// 그리고 저장 파일(PD.Save.SaveStore)과 버전 올리기(SaveMigrator)는 C#만의 것이라 여기서 따로 확인한다.
    /// </summary>
    public class U3aSaveTests
    {
        static JObject _g;
        static readonly Dictionary<string, RulesDb> Dbs = new Dictionary<string, RulesDb>();

        static JObject G
        {
            get
            {
                if (_g == null) _g = TestPaths.Golden("u3a_save.json");
                return _g;
            }
        }

        /// <summary>판(v0 ~ v3)의 표. 바꾼 표는 기준 파일에 적힌 글을 쓴다.</summary>
        static RulesDb DbOf(string variant)
        {
            RulesDb db;
            if (Dbs.TryGetValue(variant, out db)) return db;
            var v = (JObject)G["tables"][variant];
            var over = v["over"] as JObject;
            var gone = new HashSet<string>();
            foreach (JToken r in (JArray)v["removed"]) gone.Add((string)r);
            var files = new List<string>(Directory.GetFiles(TestPaths.DataDir, "*.json"));
            files.Sort(StringComparer.Ordinal);
            var texts = new List<KeyValuePair<string, string>>();
            foreach (string f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (gone.Contains(name)) continue;
                JToken o = over != null ? over[name] : null;
                texts.Add(new KeyValuePair<string, string>(name, o != null ? (string)o : File.ReadAllText(f, new UTF8Encoding(false, true))));
            }
            db = RulesJson.DbFromTables(TableSet.FromJson(texts));
            Dbs[variant] = db;
            return db;
        }

        /// <summary>make_u3a.js의 patch()를 되돌린다: a의 앞 p글자 + 가운데 + a의 뒤 q글자.</summary>
        static string Unpatch(string a, JArray p, int from)
        {
            int pre = (int)(long)p[from], suf = (int)(long)p[from + 1];
            return a.Substring(0, pre) + (string)p[from + 2] + a.Substring(a.Length - suf);
        }

        sealed class CountingRandom : IRandom
        {
            readonly Lcg _r;
            public int Count;

            public CountingRandom(uint seed)
            {
                _r = new Lcg(seed);
            }

            public double Next()
            {
                Count++;
                return _r.Next();
            }
        }

        // ───── make_u3a.js의 dump()와 같은 글 (make_u2d.js의 dump와 같다) ─────

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string B(bool x)
        {
            return x ? "1" : "0";
        }

        static string Dump(SaveState s)
        {
            var L = new List<string>();
            L.Add("v=" + S(s.V));
            var cur = new List<string>();
            var curKeys = new JsDict<double>();   // JS의 Object.keys(s.cur): 번호 꼴의 열쇠가 맨 앞
            foreach (string k in RulesDb.CurIds) curKeys[k] = s.Cur.Get(k);
            foreach (string k in s.Cur.Extra.Keys()) curKeys[k] = s.Cur.Extra[k];
            foreach (string k in curKeys.Keys()) cur.Add(k + ":" + S(curKeys[k]));
            L.Add("cur=" + string.Join(",", cur));
            L.Add("bm=" + S(s.BallMult) + " fl=" + S(s.FeverLeft));
            var chars = new List<string>();
            foreach (string id in s.Chars.Keys())
            {
                OwnedChar o = s.Chars[id];
                var eq = new List<string>();
                foreach (string p in o.Eq.Keys()) eq.Add(p + "=" + o.Eq[p]);
                chars.Add(id + ":" + S(o.Enh) + ":" + S(o.Dupe) + ":" + string.Join("/", eq));
            }
            L.Add("chars=" + string.Join(",", chars));
            L.Add("new=" + string.Join(",", s.NewChars.Keys()));
            L.Add("deck=" + string.Join(",", s.Deck) + " manual=" + B(s.DeckManual));
            L.Add("stage=" + S(s.Stage.ClearId) + ":" + S(s.Stage.FailCnt));
            var xc = new List<string>();
            foreach (string g in s.Gacha.Xconv.Keys()) xc.Add(g + "=" + S(s.Gacha.Xconv[g]));
            L.Add("gacha=" + S(s.Gacha.DrawCnt) + ":" + string.Join("/", xc));
            L.Add("flag=" + string.Join(",", s.Flag.Keys()));
            string burst = double.IsNaN(s.Set.Burst) ? "undefined" : S(s.Set.Burst);   // bursts가 비면 HTML은 undefined
            L.Add("set=" + string.Join(",", new[] { B(s.Set.Sound), S(s.Set.Speed), burst, S(s.Set.AutoAdvance), S(s.Set.ShotMult) }));
            InventoryState inv = s.Inv;
            var bx = new List<string>();
            foreach (string k in inv.Boxes.Keys()) bx.Add(k + "=" + S(inv.Boxes[k]));
            L.Add("boxes=" + string.Join(",", bx));
            var st = new List<string>();
            foreach (string id in inv.Stacks.Keys())
            {
                EquipStack t = inv.Stacks[id];
                st.Add(string.Join(":", new[] { id, S(t.N), S(t.G), S(t.Lock), S(t.Fresh), S(t.Got) }));
            }
            L.Add("stacks=" + string.Join(",", st));
            var it = new List<string>();
            foreach (string u in inv.Items.Keys())
            {
                EquipItem t = inv.Items[u];
                it.Add(string.Join(":", new[] { u, t.Id, t.Part, S(t.G), S(t.Enh), t.By, S(t.Lock), S(t.Got) }));
            }
            L.Add("items=" + string.Join(",", it));
            L.Add("inv=" + string.Join(",", new[] { S(inv.Useq), S(inv.Seq), S(inv.AutoSell), inv.Sort }));
            return string.Join("\n", L);
        }

        static string Hash16(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static string Short(string s)
        {
            if (s == null) return "null";
            return s.Length > 300 ? s.Substring(0, 300) + "…(" + s.Length + "자)" : s;
        }

        /// <summary>두 글이 처음 다른 자리의 앞뒤.</summary>
        static string Diff(string want, string got)
        {
            if (want == null || got == null) return "기대 " + Short(want) + " / 나옴 " + Short(got);
            int i = 0;
            while (i < want.Length && i < got.Length && want[i] == got[i]) i++;
            int a = Math.Max(0, i - 80);
            return i + "번째 글자부터 다름\n  기대: " + want.Substring(a, Math.Min(want.Length - a, 160)) + "\n  나옴: " + got.Substring(a, Math.Min(got.Length - a, 160));
        }

        // ───── HTML과 같은지 ─────

        [Test]
        public void NewSaveJsonSameAsHtml()
        {
            int n = 0;
            foreach (JToken f in (JArray)G["fresh"])
            {
                RulesDb db = DbOf((string)f["t"]);
                SaveState s = GameRules.NewSave(db, new Lcg((uint)(long)f["seed"]));
                string want = (string)f["json"];
                string got = SaveJson.Stringify(s);
                Assert.AreEqual(want, got, (string)f["t"] + " 씨앗 " + f["seed"] + ": " + Diff(want, got));
                n++;
            }
            Assert.AreEqual(12, n);
        }

        static IEnumerable<TestCaseData> Variants()
        {
            foreach (string v in new[] { "v0", "v1", "v2", "v3" }) yield return new TestCaseData(v).SetName("U3aLoadSave_" + v);
        }

        [TestCaseSource("Variants")]
        public void LoadSaveSameAsHtml(string variant)
        {
            RulesDb db = DbOf(variant);
            var bases = (JArray)G["bases"];
            var bad = new List<string>();
            int n = 0, loaded = 0, again = 0;
            var cases = (JArray)G["cases"];
            for (int i = 0; i < cases.Count; i++)
            {
                var c = (JObject)cases[i];
                if ((string)c["t"] != variant) continue;
                n++;
                string raw = null;
                var rp = c["rawP"] as JArray;
                if (rp != null) raw = Unpatch((string)bases[(int)(long)rp[0]], rp, 1);
                var jp = c["jsonP"] as JArray;
                string want = jp != null ? Unpatch(raw ?? "", jp, 0) : null;
                var rand = new CountingRandom((uint)(long)c["seed"]);
                SaveState s = GameRules.LoadSave(db, raw, rand);
                string got = s != null ? SaveJson.Stringify(s) : null;
                string tag = "읽기 " + i + " (" + variant + ", 씨앗 " + c["seed"] + ") 저장 글 " + Short(raw) + "\n";
                if (want != got)
                {
                    bad.Add(tag + "JSON: " + Diff(want, got));
                    continue;
                }
                if (rand.Count != (int)(long)c["draws"]) bad.Add(tag + "난수를 부른 수: 기대 " + c["draws"] + " / 나옴 " + rand.Count);
                if (s == null) continue;
                loaded++;
                string dh = Hash16(Dump(s));
                if (dh != (string)c["dump"]) bad.Add(tag + "dump 지문이 다르다 (NaN, 무한, -0, undefined 중 하나):\n" + Dump(s));
                // 쓴 글을 다시 읽기 (같은 난수를 이어 쓴다)
                SaveState s2 = GameRules.LoadSave(db, got, rand);
                string got2 = s2 != null ? SaveJson.Stringify(s2) : null;
                JToken ag = c["again"];
                string want2 = ag == null ? got : ag.Type == JTokenType.Null ? null : Unpatch(got, (JArray)ag, 0);
                if (ag != null) again++;
                if (want2 != got2) bad.Add(tag + "다시 읽기: " + Diff(want2, got2));
            }
            if (bad.Count > 0) Assert.Fail(bad.Count + "개가 HTML과 다르다 (" + n + "개 가운데). 처음 셋:\n" + string.Join("\n\n", bad.GetRange(0, Math.Min(3, bad.Count))));
            Assert.Greater(n, 40, "기준 파일의 경우가 너무 적다");
            Assert.Greater(loaded, n / 2, "읽힌 저장이 너무 적다");
            TestContext.WriteLine(variant + ": " + n + "개, 읽힘 " + loaded + ", 다시 읽으면 다름 " + again);
        }

        [Test]
        public void JsonRoundTripSameAsV8()
        {
            var bad = new List<string>();
            int n = 0;
            foreach (JToken e in (JArray)G["json"])
            {
                string text = (string)e["text"];
                string want = e["same"] != null ? text : e["out"].Type == JTokenType.Null ? null : (string)e["out"];
                JsNode v;
                string got = JsJson.TryParse(text, out v) ? JsJson.Stringify(v) : null;
                if (want != got) bad.Add(Short(text) + "\n  " + Diff(want, got));
                n++;
            }
            if (bad.Count > 0) Assert.Fail(bad.Count + "개가 V8의 JSON.stringify(JSON.parse(글))과 다르다:\n" + string.Join("\n", bad.GetRange(0, Math.Min(5, bad.Count))));
            Assert.Greater(n, 80);
        }

        // ───── JS의 값처럼 (Number, String, for-in) ─────

        [Test]
        public void JsNodeCoercionLikeJs()
        {
            Func<string, JsNode> P = JsJson.Parse;
            // Number(v)
            Assert.IsNaN(JsNode.Undefined.ToNumber());
            Assert.AreEqual(0, P("null").ToNumber());
            Assert.AreEqual(1, P("true").ToNumber());
            Assert.AreEqual(0, P("\"\"").ToNumber());
            Assert.AreEqual(7, P("\" 7 \"").ToNumber());
            Assert.AreEqual(31, P("\"0x1f\"").ToNumber());
            Assert.AreEqual(0, P("[]").ToNumber());
            Assert.AreEqual(5, P("[5]").ToNumber());
            Assert.AreEqual(5, P("[[\"5\"]]").ToNumber());
            Assert.AreEqual(0, P("[null]").ToNumber());
            Assert.IsNaN(P("[1,2]").ToNumber());
            Assert.IsNaN(P("{}").ToNumber());
            Assert.IsTrue(double.IsPositiveInfinity(P("1e400").ToNumber()));
            Assert.Less(BitConverter.DoubleToInt64Bits(P("-0").ToNumber()), 0L, "-0은 -0");
            // String(v), 열쇠
            Assert.AreEqual("1,,x,2", P("[1,null,\"x\",[2]]").ToJsString());
            Assert.AreEqual("[object Object]", P("{\"a\":1}").ToJsString());
            Assert.AreEqual("1e+21", P("1e21").ToJsString());
            // 참거짓
            Assert.IsFalse(P("-0").Truthy());
            Assert.IsFalse(P("\"\"").Truthy());
            Assert.IsTrue(P("\"0\"").Truthy());
            Assert.IsTrue(P("[]").Truthy());
            Assert.IsTrue(P("{}").Truthy());
            // for-in과 o[k]
            Assert.AreEqual(new[] { "1", "2", "10", "b", "a" }, P("{\"b\":1,\"10\":1,\"a\":1,\"2\":1,\"1\":1}").ForInKeys().ToArray());
            Assert.AreEqual(new[] { "0", "1", "2" }, P("\"abc\"").ForInKeys().ToArray());
            Assert.AreEqual(new string[0], P("5").ForInKeys().ToArray());
            Assert.AreEqual("b", P("\"abc\"").Get("1").StringValue);
            Assert.AreEqual(3, P("[1,2,3]").Get("length").NumberValue);
            Assert.IsTrue(P("[1,2,3]").Get("3").IsUndefined);
            Assert.IsTrue(P("5").Get("x").IsUndefined);
            // 같은 열쇠는 뒤의 값, 자리는 앞
            Assert.AreEqual("{\"x\":3,\"y\":2}", JsJson.Stringify(P("{\"x\":1,\"y\":2,\"x\":3}")));
            // JSON.parse(JSON.stringify(v))로 베끼기: -0은 0
            Assert.AreEqual("{\"a\":0,\"b\":[null]}", JsJson.Stringify(P("{\"a\":-0,\"b\":[1e400]}").JsonClone()));
            Assert.AreEqual(0L, BitConverter.DoubleToInt64Bits(P("[-0]").JsonClone().Items[0].NumberValue), "베끼면 -0은 +0");
        }

        // ───── 버전 올리기 (C#만의 것) ─────

        static JsNode V1Save()
        {
            return JsJson.Parse(SaveJson.Stringify(GameRules.NewSave(DbOf("v0"), new Lcg(5))));
        }

        [Test]
        public void MigratorRunsStepsInOrder()
        {
            var log = new List<string>();
            var steps = new Dictionary<int, SaveMigration>
            {
                { 1, s => { log.Add("1→2 v=" + s.Get("v").ToJsString()); s.Set("gold2", s.Get("cur").Get("gold")); return s; } },
                { 2, s => { log.Add("2→3 v=" + s.Get("v").ToJsString()); s.Get("cur").Set("gold", JsNode.Num(s.Get("gold2").ToNumber() + 1)); return s; } },
            };
            var m = new SaveMigrator(3, steps);
            JsNode v1 = V1Save();
            string before = JsJson.Stringify(v1);
            int applied;
            JsNode up = m.Migrate(v1, out applied);
            Assert.AreEqual(2, applied);
            Assert.AreEqual(new[] { "1→2 v=1", "2→3 v=2" }, log.ToArray());
            Assert.AreEqual(3, up.Get("v").NumberValue);
            Assert.AreEqual(1, up.Get("cur").Get("gold").NumberValue);
            Assert.AreEqual(before, JsJson.Stringify(v1), "받은 값을 고치면 안 된다");
            // v2에서 시작하면 2→3만
            log.Clear();
            JsNode v2 = V1Save();
            v2.Set("v", JsNode.Num(2));
            v2.Set("gold2", JsNode.Num(10));
            up = m.Migrate(v2, out applied);
            Assert.AreEqual(1, applied);
            Assert.AreEqual(11, up.Get("cur").Get("gold").NumberValue);
            // 지금 버전이거나 높거나 1보다 낮으면 그대로 (LoadSave가 판단한다)
            foreach (string v in new[] { "3", "4", "0", "\"x\"" })
            {
                JsNode s = V1Save();
                s.Set("v", JsJson.Parse(v));
                Assert.AreSame(s, m.Migrate(s, out applied), "v=" + v);
                Assert.AreEqual(0, applied);
            }
            // 이을 코드가 없거나, 정수가 아닌 버전이거나, 코드가 null이면 null
            Assert.IsNull(new SaveMigrator(3, new Dictionary<int, SaveMigration> { { 1, s => s } }).Migrate(V1Save(), out applied));
            JsNode half = V1Save();
            half.Set("v", JsNode.Num(1.5));
            Assert.IsNull(m.Migrate(half, out applied));
            Assert.IsNull(new SaveMigrator(2, new Dictionary<int, SaveMigration> { { 1, s => null } }).Migrate(V1Save(), out applied));
            // 지금 게임: 버전 1, 옮기는 코드 없음 → 아무것도 하지 않는다 (HTML과 같다)
            Assert.AreEqual(1, RulesDb.SaveVersion);
            JsNode cur = V1Save();
            Assert.AreSame(cur, SaveMigrator.Default.Migrate(cur, out applied));
        }

        // ───── 저장 파일 (C#만의 것) ─────

        static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "pd_save_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        [Test]
        public void StoreWritesAndReadsBack()
        {
            RulesDb db = DbOf("v0");
            string dir = TempDir();
            try
            {
                var store = new SaveStore(dir);
                Assert.IsFalse(store.Exists);
                SaveLoadResult r = store.Load(db, new Lcg(1));
                Assert.AreEqual(SaveSource.New, r.Source);
                Assert.AreEqual(SaveJson.Stringify(GameRules.NewSave(db, new Lcg(1))), SaveJson.Stringify(r.Save));
                Assert.IsFalse(r.KeptBad);
                // 한 판 쯤 돌린 저장을 쓰고 다시 읽으면 같은 글
                SaveState s = r.Save;
                s.Cur.Gold = 123456.5;
                s.Cur.Ticket = 20;
                GameRules.GachaDraw(db, s, 10, new Lcg(2));
                GameRules.AddBoxes(db, s, 12, new Lcg(3));
                GameRules.OpenBoxes(db, s, "all", 0, new Lcg(4));
                GameRules.RecommendDeckEquip(db, s);
                s.Flag["한글_키"] = 1;
                s.Cc = JsJson.Parse("{\"ms\":{\"10\":1,\"2\":[1,{\"a\":\"\\u2028\"}]},\"t\":1764500000000}");
                string json = store.Write(s);
                Assert.IsTrue(store.Exists);
                Assert.IsFalse(File.Exists(store.TempPath));
                Assert.AreEqual(json, File.ReadAllText(store.MainPath, new UTF8Encoding(false)));
                byte[] head = File.ReadAllBytes(store.MainPath);
                Assert.AreEqual((byte)'{', head[0], "BOM 없이 쓴다");
                r = store.Load(db, new Lcg(9));
                Assert.AreEqual(SaveSource.Main, r.Source);
                Assert.AreEqual(json, SaveJson.Stringify(r.Save));
                // 두 번째 쓰기: 앞의 본 파일이 .bak로
                r.Save.Cur.Gold = 1;
                string json2 = store.Write(r.Save);
                Assert.AreEqual(json, File.ReadAllText(store.BackupPath));
                Assert.AreEqual(json2, File.ReadAllText(store.MainPath));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void StoreRecoversFromBrokenOrMissingMain()
        {
            RulesDb db = DbOf("v0");
            string dir = TempDir();
            try
            {
                var store = new SaveStore(dir);
                SaveState a = GameRules.NewSave(db, new Lcg(1));
                a.Cur.Gold = 111;
                string ja = store.Write(a);
                SaveState b = GameRules.LoadSave(db, ja, new Lcg(1));
                b.Cur.Gold = 222;
                string jb = store.Write(b);
                // 1) 본 파일이 반쯤 쓰였다(JSON이 아님) → .bak(앞의 저장), 본 파일은 bad로 남긴다
                File.WriteAllText(store.MainPath, jb.Substring(0, jb.Length / 2));
                SaveLoadResult r = store.Load(db, new Lcg(1));
                Assert.AreEqual(SaveSource.Recovered, r.Source);
                Assert.AreEqual(111, r.Save.Cur.Gold);
                Assert.IsTrue(r.KeptBad);
                Assert.AreEqual(jb.Substring(0, jb.Length / 2), File.ReadAllText(store.BadPath));
                // 2) 본 파일이 없고 .tmp가 다 쓰인 새 저장(바꾸는 사이에 끊김) → .tmp
                File.Delete(store.MainPath);
                File.WriteAllText(store.TempPath, jb);
                r = store.Load(db, new Lcg(1));
                Assert.AreEqual(SaveSource.Recovered, r.Source);
                Assert.AreEqual(222, r.Save.Cur.Gold);
                // 3) 본 파일이 없고 .tmp가 반쯤 → .bak
                File.WriteAllText(store.TempPath, jb.Substring(0, 10));
                r = store.Load(db, new Lcg(1));
                Assert.AreEqual(111, r.Save.Cur.Gold);
                // 4) 본 파일은 JSON인데 버전이 높다(앱을 되돌림) → HTML처럼 새로 시작, .bak를 쓰지 않는다
                File.Delete(store.TempPath);
                File.WriteAllText(store.MainPath, jb.Replace("\"v\":1,", "\"v\":2,"));
                r = store.Load(db, new Lcg(1));
                Assert.AreEqual(SaveSource.New, r.Source);
                Assert.IsTrue(r.KeptBad);
                Assert.AreEqual(0, r.Save.Cur.Gold);
                // 5) 아무것도 없으면 새로
                foreach (string f in Directory.GetFiles(dir)) File.Delete(f);
                r = store.Load(db, new Lcg(1));
                Assert.AreEqual(SaveSource.New, r.Source);
                Assert.IsFalse(r.KeptBad);
                // 6) 버전 0은 없다 (HTML도 1보다 낮으면 읽지 않는다)
                File.WriteAllText(store.MainPath, ja.Replace("\"v\":1,", "\"v\":0,"));
                Assert.AreEqual(SaveSource.New, store.Load(db, new Lcg(1)).Source);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
