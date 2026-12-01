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
using PD.Game;
using PD.Save;

namespace PD.Tests
{
    /// <summary>
    /// U4-a: 켜기 (PD.Game의 <see cref="GameBoot"/>, <see cref="SaveClock"/>). HTML game.js의 앞머리(표 검사)와 <c>start()</c>의 저장 부분
    /// (<c>save = readSave() || Rules.newSave(DB)</c>, 저장이 없으면 바로 쓰기)이 같은 결과를 내는지.
    /// 기준은 Tests/Golden/u4a_boot.json (Tools/golden/make_u4a.js). 저장 글은 u3a_save.json의 v0 판에서 되살린다.
    /// </summary>
    public class U4aBootTests
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        static TableBundle _app;

        static string ManifestPath
        {
            get { return Path.Combine(TestPaths.ProjectRoot, "Assets", "_Project", "Config", "tables_manifest.json"); }
        }

        static TableBundle App
        {
            get
            {
                if (_app == null) _app = TableBundle.FromDirectory(TestPaths.DataDir, ManifestPath);
                return _app;
            }
        }

        static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "pd_u4a_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        static string Sha(string s)
        {
            using (var h = SHA256.Create())
            {
                var sb = new StringBuilder();
                foreach (byte b in h.ComputeHash(Utf8.GetBytes(s))) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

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

        /// <summary>파일에 쓰고 다시 읽어 같은 글인가 (UTF-8로 쓸 수 없는 글, 맨 앞의 U+FEFF는 파일로 옮길 수 없다).</summary>
        static bool FileCanHold(string raw)
        {
            if (raw.Length > 0 && raw[0] == '﻿') return false;
            var strict = new UTF8Encoding(false, true);
            try
            {
                return strict.GetString(strict.GetBytes(raw)) == raw;
            }
            catch (EncoderFallbackException)
            {
                return false;
            }
        }

        [Test]
#if UNITY_EDITOR
        [Timeout(600000)]                                          // 유니티 Test Runner의 기본 시간 제한(180초)을 넘지 않게 (TestBudget으로 줄였지만 느린 기기를 위해)
#endif
        public void BootSaveSameAsHtml()
        {
            JObject g = TestPaths.Golden("u4a_boot.json"), u3a = TestPaths.Golden("u3a_save.json");
            var cases = (JArray)u3a["cases"];
            var bases = (JArray)u3a["bases"];
            int n = 0, skipped = 0, bad = 0, loaded = 0, flushed = 0, idx = 0;
            const int every = 5;                                   // 에디터에서는 다섯 판마다 하나 (TestBudget: 판마다 표를 모두 읽어 켠다)
            string dir = TempDir();
            try
            {
                foreach (JObject b in (JArray)g["boot"])
                {
                    if (!TestBudget.Take(idx++, every)) continue;
                    var c = (JObject)cases[(int)(long)b["u3a"]];
                    string raw = c["rawP"] == null ? null : Unpatch((string)bases[(int)(long)c["rawP"][0]], (JArray)c["rawP"], 1);
                    if (raw != null && !FileCanHold(raw))
                    {
                        skipped++;
                        continue;
                    }
                    string sub = Path.Combine(dir, "c" + n);
                    Directory.CreateDirectory(sub);
                    string main = Path.Combine(sub, SaveStore.FileName);
                    if (raw != null) File.WriteAllText(main, raw, Utf8);
                    var rand = new CountingRandom((uint)(long)b["seed"]);
                    BootResult r = GameBoot.Start(new BootInput { App = App, SaveDir = sub, AppVersion = "1.0", Rand = rand }, 0);
                    n++;
                    var why = new List<string>();
                    if (!r.Ok) why.Add("열지 못함: " + string.Join(" / ", r.Fatal));
                    else
                    {
                        string json = SaveJson.Stringify(r.Session.Save);
                        bool isLoaded = r.Session.Loaded.Source != SaveSource.New;
                        if (isLoaded) loaded++;
                        if (r.FlushedOnStart) flushed++;
                        if (isLoaded != ((long)b["loaded"] == 1)) why.Add("읽힘 " + isLoaded);
                        if (r.FlushedOnStart != ((long)b["flush"] == 1)) why.Add("바로 씀 " + r.FlushedOnStart);
                        if (rand.Count != (int)(long)b["draws"]) why.Add("난수 " + rand.Count + " (HTML " + (long)b["draws"] + ")");
                        if (Sha(json) != (string)b["sha"]) why.Add("저장 글이 다름");
                        string onDisk = File.Exists(main) ? File.ReadAllText(main, Utf8) : null;
                        if (r.FlushedOnStart ? onDisk != json : onDisk != raw) why.Add("파일이 다름");
                    }
                    if (why.Count == 0) continue;
                    bad++;
                    if (bad <= 10) Console.WriteLine("u3a " + (long)b["u3a"] + ": " + string.Join(", ", why));
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
            Console.WriteLine("저장 글 " + n + "개 (읽힘 " + loaded + ", 바로 씀 " + flushed + "), 파일로 옮길 수 없어 뺀 글 " + skipped + "개" + TestBudget.Note(every));
            Assert.That(n, Is.GreaterThan(TestBudget.Least(200, every)));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void BootFatalSameAsHtml()
        {
            JObject g = TestPaths.Golden("u4a_boot.json");
            foreach (JObject f in (JArray)g["fatal"])
            {
                var texts = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string name in App.Manifest.Tables.Keys) texts[name] = App.Text(name);
                foreach (var kv in (JObject)f["over"]) texts[kv.Key] = (string)kv.Value;
                var app = new TableBundle(App.Manifest, texts);
                string dir = TempDir();
                try
                {
                    BootResult r = GameBoot.Start(new BootInput { App = app, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(1) }, 0);
                    Assert.IsFalse(r.Ok, (string)f["label"]);
                    var want = new List<string>();
                    foreach (JToken e in (JArray)f["errors"]) want.Add((string)e);
                    CollectionAssert.AreEqual(want, r.Fatal, (string)f["label"]);
                    Assert.IsFalse(File.Exists(Path.Combine(dir, SaveStore.FileName)), "열지 않으면 저장을 쓰지 않는다");
                }
                finally
                {
                    Directory.Delete(dir, true);
                }
            }
            Assert.AreEqual("표에 틀린 곳이 있습니다", BootResult.FatalTitle);
        }

        [Test]
        public void BootUsesCachedTablesAndSavesOnce()
        {
            string dir = TempDir();
            try
            {
                // 받아 둔 표: 시작 지급 뽑기권 12장 (묶음 2)
                string cacheDir = Path.Combine(dir, "tables");
                string grant12 = App.Text("grant_start").Replace("\"amount\": 10", "\"amount\": 12");
                Assert.AreNotEqual(App.Text("grant_start"), grant12);
                var texts = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string name in App.Manifest.Tables.Keys) texts[name] = name == "grant_start" ? grant12 : App.Text(name);
                TableManifest m2 = TableManifest.Of(TableSet.FromJson(texts), 2, "1.0");
                new TableCache(cacheDir).Commit(m2, new Dictionary<string, string> { { "grant_start", grant12 } });

                BootResult r1 = GameBoot.Start(new BootInput { App = App, CacheDir = cacheDir, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(3) }, 5);
                Assert.IsTrue(r1.Ok);
                Assert.AreEqual(TableOrigin.Cached, r1.Session.Tables.Origin);
                Assert.AreEqual(12, r1.Session.Save.Cur.Ticket, "받아 둔 표의 시작 지급");
                Assert.AreEqual(SaveSource.New, r1.Session.Loaded.Source);
                Assert.IsTrue(r1.FlushedOnStart, "새 저장은 그 자리에서 쓴다");
                Assert.AreEqual(5, r1.Session.Saver.LastSaveAt);
                string first = File.ReadAllText(Path.Combine(dir, SaveStore.FileName), Utf8);
                Assert.AreEqual(SaveJson.Stringify(r1.Session.Save), first);

                // 다시 켜면 저장 파일을 읽고 쓰지 않는다 (시작 지급은 한 번)
                BootResult r2 = GameBoot.Start(new BootInput { App = App, CacheDir = cacheDir, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(4) }, 0);
                Assert.AreEqual(SaveSource.Main, r2.Session.Loaded.Source);
                Assert.IsFalse(r2.FlushedOnStart);
                Assert.AreEqual(first, SaveJson.Stringify(r2.Session.Save));

                // 앱의 판이 받아 둔 표가 바라는 것보다 낮으면 앱의 표
                new TableCache(cacheDir).Commit(TableManifest.Of(TableSet.FromJson(texts), 3, "2.0"), new Dictionary<string, string> { { "grant_start", grant12 } });
                BootResult r3 = GameBoot.Start(new BootInput { App = App, CacheDir = cacheDir, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(5) }, 0);
                Assert.AreEqual(TableOrigin.Bundled, r3.Session.Tables.Origin);

                // 읽지 못하는 저장: 새 저장으로 시작하고, 본 파일은 남겨 두고 바로 쓰지 않는다 (HTML: localStorage에 글이 있으면 flushSave를 부르지 않는다)
                File.WriteAllText(Path.Combine(dir, SaveStore.FileName), "{\"v\":1", Utf8);
                File.Delete(Path.Combine(dir, SaveStore.FileName + ".bak"));
                BootResult r4 = GameBoot.Start(new BootInput { App = App, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(6) }, 0);
                Assert.AreEqual(SaveSource.New, r4.Session.Loaded.Source);
                Assert.IsTrue(r4.Session.Loaded.KeptBad);
                Assert.IsFalse(r4.FlushedOnStart);
                Assert.AreEqual("{\"v\":1", File.ReadAllText(Path.Combine(dir, SaveStore.FileName), Utf8));
                Assert.AreEqual("{\"v\":1", File.ReadAllText(Path.Combine(dir, "pd.save.bad.json"), Utf8));

                // 빈 저장 파일은 없는 것과 같다 (HTML: !localStorage.getItem(KEY)가 참)
                File.WriteAllText(Path.Combine(dir, SaveStore.FileName), "", Utf8);
                BootResult r5 = GameBoot.Start(new BootInput { App = App, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(7) }, 0);
                Assert.IsTrue(r5.FlushedOnStart);
                Assert.AreEqual(SaveJson.Stringify(r5.Session.Save), File.ReadAllText(Path.Combine(dir, SaveStore.FileName), Utf8));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void BootBuildsRulesDungeonPinball()
        {
            string dir = TempDir();
            try
            {
                // 받아 둔 표의 폴더가 아직 없으면 (처음 켤 때) 앱의 표
                BootResult r = GameBoot.Start(new BootInput { App = App, CacheDir = Path.Combine(dir, "tables"), SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(1) }, 0);
                Assert.IsTrue(r.Ok);
                Assert.IsNull(r.Fatal);
                Assert.IsTrue(r.FlushedOnStart);
                Assert.AreEqual(TableOrigin.Bundled, r.Session.Tables.Origin);
                Assert.IsNotNull(r.Session.Db);
                Assert.IsNotNull(r.Session.Dungeon);
                Assert.IsNotNull(r.Session.Pinball);
                Assert.AreEqual(10, r.Session.Save.Cur.Ticket, "시작 지급 뽑기권 10장");
                CollectionAssert.AreEqual(new[] { "hero" }, r.Session.Save.Deck);
                Assert.AreEqual("1-1", GameRules.StageLabel(r.Session.Db, GameRules.NextStageId(r.Session.Db, r.Session.Save)));
                Assert.AreEqual(2, r.Notes.Count);
                CollectionAssert.AreEqual(new[] { "Boot", "Lobby", "Dungeon", "Pinball" }, SceneNames.All);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void SaveClockSameTimingAsHtml()
        {
            int writes = 0;
            bool fail = false;
            var c = new SaveClock(delegate
            {
                if (fail) throw new IOException("디스크가 찼다");
                writes++;
            });
            Assert.IsFalse(c.Dirty);
            Assert.IsFalse(c.Tick(5000), "바뀐 것이 없으면 쓰지 않는다");
            c.Touch();
            Assert.IsTrue(c.Tick(1000.5), "처음은 lastSaveAt 0에서 1초가 넘으면");
            Assert.AreEqual(1, writes);
            c.Touch();
            Assert.IsFalse(c.Tick(1500));
            Assert.IsFalse(c.Tick(2000.5), "1000은 넘어야 한다 (now - lastSaveAt > 1000)");
            Assert.IsTrue(c.Tick(2000.6));
            Assert.AreEqual(2, writes);
            Assert.IsFalse(c.FlushIfDirty(2100), "화면을 떠날 때 바뀐 것이 없으면 쓰지 않는다");
            c.Touch();
            Assert.IsTrue(c.FlushIfDirty(2100), "화면을 떠날 때는 1초를 기다리지 않는다");
            Assert.AreEqual(3, writes);
            c.Flush(2200);                         // 바로 쓰기 (뽑기, 강화 등)
            Assert.AreEqual(4, writes);
            Assert.AreEqual(2200, c.LastSaveAt);
            fail = true;
            c.Touch();
            c.Flush(2300);
            Assert.IsFalse(c.StorageOk, "쓰기에 실패하면 멈추지 않고 storageOk를 내린다");
            Assert.IsFalse(c.Dirty);
            Assert.IsInstanceOf<IOException>(c.LastError);
            Assert.AreEqual(4, c.Writes);
        }
    }
}
