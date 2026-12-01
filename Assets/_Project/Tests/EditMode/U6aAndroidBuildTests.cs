using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U6-a: Android 빌드 전 점검 (<see cref="AndroidBuildCheck"/>, 에디터 메뉴 PD/Build Android가 부른다).
    /// HTML에는 없는 것이라 기준 결과(Golden)가 아니라 08 2장 3·4번과 1장(원격 카탈로그)의 글이 기준이다.
    /// 1) 08대로인 설정은 APK·AAB 모두 멈춤·경고가 없다 2) 한 가지씩 어긋나게 하면 그 줄만 정한 무게(APK는 대개 경고, AAB는 멈춤)로 바뀐다
    /// 3) 저장소의 설정 파일이 점검의 기준과 같다 (패키지 이름, 장면 목록, 원격 카탈로그 켜짐).
    /// </summary>
    public class U6aAndroidBuildTests
    {
        const string Local = AndroidBuildCheck.LocalLoadPrefix + "/Android";

        /// <summary>08대로인 설정 (원격은 https CDN, 업로드 키 있음).</summary>
        static AndroidBuildFacts Good()
        {
            var f = new AndroidBuildFacts
            {
                ProductName = "MoyeoraYongsa",
                PackageName = "com.see2you.moyeorayongsa",
                BundleVersion = "1.0",
                VersionCode = 2,
                MinSdk = 26,
                TargetSdk = 0,
                ScriptingBackend = "IL2CPP",
                Arm64 = true,
                Orientation = "Portrait",
                ColorSpace = "Linear",
                InputSystemOnly = true,
                TextureFormats = new[] { "ASTC" },
                InsecureHttp = "NotAllowed",
                Scenes = new[] { "Assets/_Project/Scenes/Boot.unity", "Assets/_Project/Scenes/Lobby.unity", "Assets/_Project/Scenes/Dungeon.unity", "Assets/_Project/Scenes/Pinball.unity" },
                AddressablesFound = true,
                RemoteCatalog = true,
                RemoteCatalogLoadPath = "https://cdn.example.com/moyeora/Android",
                CustomKeystore = true,
                KeystorePath = "/Users/hyeon/keys/upload.keystore",
                KeystoreExists = true,
                KeystorePassSet = true,
                KeyAlias = "upload",
                KeyAliasPassSet = true,
                LastReleasedVersionCode = 1,
            };
            f.Groups.Add(new AddressablesGroupFact { Name = "Default Local Group", Entries = 3, LoadPath = Local });
            f.Groups.Add(new AddressablesGroupFact { Name = "Combat Sprites Remote", Entries = 114, LoadPath = "https://cdn.example.com/moyeora/Android" });
            return f;
        }

        static CheckFinding One(List<CheckFinding> list, string item)
        {
            List<CheckFinding> hit = list.Where(c => c.Item == item).ToList();
            Assert.AreEqual(1, hit.Count, "'" + item + "' 줄이 하나여야 한다:\n" + string.Join("\n", list));
            return hit[0];
        }

        /// <summary>f를 바꾸고 APK와 AAB에서 item 줄의 무게를 본다 (맞음이 아니면 내용에 mustContain이 있어야 한다). 나머지 줄은 Good()과 같아야 한다 (한 가지만 바뀐다).</summary>
        static void Expect(Action<AndroidBuildFacts> change, string item, CheckLevel apk, CheckLevel aab, string mustContain = null)
        {
            foreach (AndroidPackageKind kind in new[] { AndroidPackageKind.Apk, AndroidPackageKind.Aab })
            {
                List<CheckFinding> before = AndroidBuildCheck.Check(Good(), kind);
                AndroidBuildFacts f = Good();
                change(f);
                List<CheckFinding> after = AndroidBuildCheck.Check(f, kind);
                CheckLevel want = kind == AndroidPackageKind.Apk ? apk : aab;
                CheckFinding hit = One(after, item);
                Assert.AreEqual(want, hit.Level, kind + " " + hit);
                if (mustContain != null && want != CheckLevel.Ok) StringAssert.Contains(mustContain, hit.Message, kind + " " + hit);
                foreach (CheckFinding c in after.Where(c => c.Item != item))
                {
                    CheckFinding b = before.FirstOrDefault(x => x.Item == c.Item);
                    Assert.IsNotNull(b, kind + " 새 줄이 생겼다: " + c);
                    Assert.AreEqual(b.Level, c.Level, kind + " 다른 줄이 바뀌었다: " + c);
                }
                Assert.AreEqual(want != CheckLevel.Stop, AndroidBuildCheck.CanBuild(after), kind + " CanBuild");
            }
        }

        [Test]
        public void GoodSettingsPass()
        {
            foreach (AndroidPackageKind kind in new[] { AndroidPackageKind.Apk, AndroidPackageKind.Aab })
            {
                List<CheckFinding> list = AndroidBuildCheck.Check(Good(), kind);
                Console.WriteLine(AndroidBuildCheck.Report(list, kind));
                Assert.AreEqual(0, AndroidBuildCheck.Count(list, CheckLevel.Stop), kind.ToString());
                Assert.AreEqual(0, AndroidBuildCheck.Count(list, CheckLevel.Warn), kind.ToString());
                Assert.AreEqual(0, AndroidBuildCheck.Count(list, CheckLevel.Note), kind.ToString());
                Assert.IsTrue(AndroidBuildCheck.CanBuild(list));
                CollectionAssert.AreEqual(new[]
                {
                    "패키지 이름", "판 번호", "최소 API", "목표 API", "스크립트 백엔드", "CPU", "화면 방향", "색 공간", "입력", "그림 압축", "장면",
                    "원격 카탈로그", "원격 그룹 'Combat Sprites Remote'", "서명",
                }, list.Select(c => c.Item).ToArray(), kind.ToString());
            }
        }

        [Test]
        public void EachSettingAlone()
        {
            Expect(f => f.PackageName = "com.DefaultCompany.2D-URP", "패키지 이름", CheckLevel.Warn, CheckLevel.Stop, "com.see2you.moyeorayongsa");
            Expect(f => f.VersionCode = 0, "판 번호", CheckLevel.Stop, CheckLevel.Stop);
            Expect(f => f.BundleVersion = "", "판 번호", CheckLevel.Stop, CheckLevel.Stop);
            Expect(f => f.VersionCode = 1, "판 번호", CheckLevel.Ok, CheckLevel.Stop, "1번");
            Expect(f => { f.VersionCode = 1; f.LastReleasedVersionCode = 0; }, "판 번호", CheckLevel.Ok, CheckLevel.Ok);
            Expect(f => f.MinSdk = 25, "최소 API", CheckLevel.Warn, CheckLevel.Warn, "26");
            Expect(f => f.MinSdk = 28, "최소 API", CheckLevel.Ok, CheckLevel.Ok);
            Expect(f => f.TargetSdk = 34, "목표 API", CheckLevel.Warn, CheckLevel.Warn);
            Expect(f => f.ScriptingBackend = "Mono2x", "스크립트 백엔드", CheckLevel.Warn, CheckLevel.Stop);
            Expect(f => f.Arm64 = false, "CPU", CheckLevel.Warn, CheckLevel.Stop);
            Expect(f => f.Armv7 = true, "CPU", CheckLevel.Note, CheckLevel.Note, "ARMv7");
            Expect(f => f.X86_64 = true, "CPU", CheckLevel.Note, CheckLevel.Note, "x86_64");
            Expect(f => f.Orientation = "AutoRotation", "화면 방향", CheckLevel.Warn, CheckLevel.Warn);
            Expect(f => f.ColorSpace = "Gamma", "색 공간", CheckLevel.Warn, CheckLevel.Warn);
            Expect(f => f.InputSystemOnly = false, "입력", CheckLevel.Warn, CheckLevel.Warn);
            Expect(f => f.TextureFormats = new[] { "ETC2" }, "그림 압축", CheckLevel.Warn, CheckLevel.Warn, "ETC2");
            Expect(f => f.TextureFormats = new string[0], "그림 압축", CheckLevel.Warn, CheckLevel.Warn, "(없음)");
            Expect(f => f.TextureFormats = new[] { "ASTC", "ETC2" }, "그림 압축", CheckLevel.Ok, CheckLevel.Ok);
            Expect(f => f.Scenes = f.Scenes.Reverse().ToArray(), "장면", CheckLevel.Stop, CheckLevel.Stop, "PD/Build Scenes");
            Expect(f => f.Scenes = f.Scenes.Take(3).ToArray(), "장면", CheckLevel.Stop, CheckLevel.Stop);
            Expect(f => f.Scenes = new[] { "Assets/Scenes/SampleScene.unity" }.Concat(f.Scenes).ToArray(), "장면", CheckLevel.Stop, CheckLevel.Stop);
            Expect(f => f.Scenes = new string[0], "장면", CheckLevel.Stop, CheckLevel.Stop);
            Expect(f => f.RemoteCatalog = false, "원격 카탈로그", CheckLevel.Warn, CheckLevel.Stop, "08 1장");
            Expect(f => f.RemoteCatalogLoadPath = "<undefined>", "원격 카탈로그", CheckLevel.Warn, CheckLevel.Stop, "Remote.LoadPath");
            Expect(f => f.RemoteCatalogLoadPath = "http://192.168.0.5:52345", "원격 카탈로그", CheckLevel.Warn, CheckLevel.Stop, "개발용");
            Expect(f => { f.RemoteCatalogLoadPath = "http://192.168.0.5:52345"; f.InsecureHttp = "AlwaysAllowed"; }, "원격 카탈로그", CheckLevel.Note, CheckLevel.Stop, "개발용");
            Expect(f => f.RemoteCatalogLoadPath = "https://192.168.0.5:52345", "원격 카탈로그", CheckLevel.Note, CheckLevel.Stop, "개발용");
            Expect(f => f.RemoteCatalogLoadPath = "http://cdn.example.com/a", "원격 카탈로그", CheckLevel.Warn, CheckLevel.Warn, "http");
            Expect(f => { f.RemoteCatalogLoadPath = "http://cdn.example.com/a"; f.InsecureHttp = "AlwaysAllowed"; }, "원격 카탈로그", CheckLevel.Ok, CheckLevel.Warn);
            Expect(f => f.Groups[1].LoadPath = "<undefined>", "원격 그룹 'Combat Sprites Remote'", CheckLevel.Warn, CheckLevel.Stop, "114개");
            Expect(f => f.Groups[1].LoadPath = "ServerData/Android", "원격 그룹 'Combat Sprites Remote'", CheckLevel.Warn, CheckLevel.Stop, "나오지 않는다");
            Expect(f => f.Groups[1].LoadPath = "http://localhost:8080/Android", "원격 그룹 'Combat Sprites Remote'", CheckLevel.Warn, CheckLevel.Stop, "개발용");
            Expect(f => { f.Groups[1].LoadPath = "http://localhost:8080/Android"; f.InsecureHttp = "AlwaysAllowed"; }, "원격 그룹 'Combat Sprites Remote'", CheckLevel.Note, CheckLevel.Stop, "개발용");
            Expect(f => { f.Groups[1].LoadPath = "http://cdn.example.com/a"; f.InsecureHttp = "DevelopmentOnly"; }, "원격 그룹 'Combat Sprites Remote'", CheckLevel.Warn, CheckLevel.Warn, "http");
            Expect(f => { f.Groups[1].LoadPath = "http://cdn.example.com/a"; f.InsecureHttp = "AlwaysAllowed"; }, "원격 그룹 'Combat Sprites Remote'", CheckLevel.Ok, CheckLevel.Warn);
            Expect(f => f.KeystoreExists = false, "서명", CheckLevel.Ok, CheckLevel.Stop, "upload.keystore");
            Expect(f => f.KeystorePassSet = false, "서명", CheckLevel.Ok, CheckLevel.Stop, "암호");
            Expect(f => f.KeyAliasPassSet = false, "서명", CheckLevel.Ok, CheckLevel.Stop);
            Expect(f => f.KeyAlias = "", "서명", CheckLevel.Ok, CheckLevel.Stop);
            Expect(f => f.CustomKeystore = false, "서명", CheckLevel.Note, CheckLevel.Stop);
        }

        [Test]
        public void GroupsThatDoNotCount()
        {
            // 앱 안의 그룹, 빈 그룹, 빌드에 넣지 않는 그룹은 원격 줄을 만들지 않는다
            foreach (Action<AndroidBuildFacts> change in new Action<AndroidBuildFacts>[]
            {
                f => f.Groups[1].LoadPath = Local,
                f => { f.Groups[1].LoadPath = "<undefined>"; f.Groups[1].Entries = 0; },
                f => { f.Groups[1].LoadPath = "<undefined>"; f.Groups[1].IncludeInBuild = false; },
                f => f.Groups.RemoveAt(1),
            })
            {
                AndroidBuildFacts g = Good();
                change(g);
                List<CheckFinding> list = AndroidBuildCheck.Check(g, AndroidPackageKind.Aab);
                Assert.AreEqual(CheckLevel.Ok, One(list, "원격 그룹").Level);
                Assert.IsFalse(list.Any(c => c.Item.StartsWith("원격 그룹 '", StringComparison.Ordinal)), string.Join("\n", list));
                Assert.IsTrue(AndroidBuildCheck.CanBuild(list));
            }

            AndroidBuildFacts none = Good();
            none.AddressablesFound = false;
            List<CheckFinding> l2 = AndroidBuildCheck.Check(none, AndroidPackageKind.Apk);
            Assert.AreEqual(CheckLevel.Stop, One(l2, "Addressables").Level);
            Assert.IsFalse(l2.Any(c => c.Item.StartsWith("원격", StringComparison.Ordinal)));

            // APK의 개발용 http 주소는 Always allowed가 아니면 폰이 받지 못한다
            AndroidBuildFacts dev = Good();
            dev.Groups[1].LoadPath = "http://192.168.0.5:52345/Android";
            dev.InsecureHttp = "DevelopmentOnly";
            CheckFinding d = One(AndroidBuildCheck.Check(dev, AndroidPackageKind.Apk), "원격 그룹 'Combat Sprites Remote'");
            Assert.AreEqual(CheckLevel.Warn, d.Level);
            StringAssert.Contains("Hosting", d.Message);
            StringAssert.Contains("Allow downloads over HTTP가 'DevelopmentOnly'", d.Message);

            AndroidBuildFacts prof = Good();
            prof.ActiveBuildProfile = "Android Release";
            Assert.AreEqual(CheckLevel.Warn, One(AndroidBuildCheck.Check(prof, AndroidPackageKind.Apk), "빌드 프로필").Level);
        }

        /// <summary>2026-12-01 저장소의 설정과 같은 모양 (최소 API 25, 원격 주소가 &lt;undefined&gt;, 업로드 키 없음): APK는 경고와 함께 빌드하고 AAB는 멈춘다.</summary>
        [Test]
        public void TodaysShape()
        {
            AndroidBuildFacts f = Good();
            f.MinSdk = 25;
            f.VersionCode = 1;
            f.LastReleasedVersionCode = 0;
            f.RemoteCatalogLoadPath = "<undefined>";
            f.Groups[1].LoadPath = "<undefined>";
            f.CustomKeystore = false;
            f.KeystorePath = "";
            f.KeystoreExists = false;
            f.KeystorePassSet = false;
            f.KeyAlias = "";
            f.KeyAliasPassSet = false;

            List<CheckFinding> apk = AndroidBuildCheck.Check(f, AndroidPackageKind.Apk);
            List<CheckFinding> aab = AndroidBuildCheck.Check(f, AndroidPackageKind.Aab);
            Console.WriteLine(AndroidBuildCheck.Report(apk, AndroidPackageKind.Apk));
            Console.WriteLine(AndroidBuildCheck.Report(aab, AndroidPackageKind.Aab));
            Assert.IsTrue(AndroidBuildCheck.CanBuild(apk));
            CollectionAssert.AreEqual(new[] { "최소 API", "원격 카탈로그", "원격 그룹 'Combat Sprites Remote'" },
                apk.Where(c => c.Level == CheckLevel.Warn).Select(c => c.Item).ToArray());
            Assert.IsFalse(AndroidBuildCheck.CanBuild(aab));
            CollectionAssert.AreEqual(new[] { "원격 카탈로그", "원격 그룹 'Combat Sprites Remote'", "서명" },
                aab.Where(c => c.Level == CheckLevel.Stop).Select(c => c.Item).ToArray());
            Assert.AreEqual("APK (폰 시험): 빌드할 수 있다 · 경고 3 · 참고 1", AndroidBuildCheck.Verdict(apk, AndroidPackageKind.Apk));
            Assert.AreEqual("AAB (구글 플레이): 빌드하지 않는다 · 멈춤 3 · 경고 1", AndroidBuildCheck.Verdict(aab, AndroidPackageKind.Aab));

            // 콘솔의 차례: 멈춤 → 경고 → 참고 → 맞음, 같은 무게는 점검의 차례
            string[] lines = AndroidBuildCheck.Report(aab, AndroidPackageKind.Aab).Split('\n');
            StringAssert.StartsWith("[PD] Android 빌드 전 점검 · AAB (구글 플레이): 빌드하지 않는다", lines[0]);
            StringAssert.StartsWith("멈춤  원격 카탈로그: ", lines[1]);
            StringAssert.StartsWith("멈춤  원격 그룹 'Combat Sprites Remote': ", lines[2]);
            StringAssert.StartsWith("멈춤  서명: ", lines[3]);
            StringAssert.StartsWith("경고  최소 API: 25. 08은 26", lines[4]);
            StringAssert.StartsWith("맞음  패키지 이름: com.see2you.moyeorayongsa", lines[5]);
            Assert.AreEqual(aab.Count + 1, lines.Length);
            Assert.AreEqual("· 원격 카탈로그: " + aab[11].Message + "\n· 원격 그룹 'Combat Sprites Remote': " + aab[12].Message + "\n· 서명: " + aab[13].Message,
                AndroidBuildCheck.Lines(aab, CheckLevel.Stop));
        }

        [Test]
        public void LoadPaths()
        {
            var cases = new[]
            {
                new Case(AndroidBuildCheck.LocalLoadPrefix + "/Android", LoadPathKind.Local),
                new Case("https://cdn.example.com/moyeora/Android", LoadPathKind.Https),
                new Case("https://abc.client-api.unity3dusercontent.com/client_api/v1/environments/production/buckets/x/release_by_badge/latest/entry_by_path/content/?path=", LoadPathKind.Https),
                new Case("http://cdn.example.com/Android", LoadPathKind.Http),
                new Case("http://localhost:52345", LoadPathKind.Private),
                new Case("http://127.0.0.1:52345/Android", LoadPathKind.Private),
                new Case("http://10.0.0.7/Android", LoadPathKind.Private),
                new Case("http://192.168.0.5:52345", LoadPathKind.Private),
                new Case("https://172.16.0.1/a", LoadPathKind.Private),
                new Case("http://172.31.255.1/a", LoadPathKind.Private),
                new Case("http://172.15.0.1/a", LoadPathKind.Http),
                new Case("http://172.32.0.1/a", LoadPathKind.Http),
                new Case("http://169.254.1.1/a", LoadPathKind.Private),
                new Case("http://hyeon-mac.local:52345", LoadPathKind.Private),
                new Case("http://[PrivateIpAddress]:[HostingServicePort]", LoadPathKind.Invalid),
                new Case("<undefined>", LoadPathKind.Invalid),
                new Case("ServerData/Android", LoadPathKind.Invalid),
                new Case("/Users/hyeon/Documents/MoyeoraYongsa/ServerData/Android", LoadPathKind.Invalid),
                new Case("file:///sdcard/a", LoadPathKind.Invalid),
                new Case("ftp://cdn.example.com/a", LoadPathKind.Invalid),
                new Case("", LoadPathKind.Invalid),
                new Case(null, LoadPathKind.Invalid),
            };
            foreach (Case c in cases) Assert.AreEqual(c.Kind, AndroidBuildCheck.ClassifyLoadPath(c.Path), c.Path ?? "(null)");
        }

        [Test]
        public void NamesAndRecord()
        {
            AndroidBuildFacts f = Good();
            f.VersionCode = 3;
            var t = new DateTime(2026, 12, 1, 13, 5, 59);
            Assert.AreEqual("MoyeoraYongsa-1.0-3-20261201-1305.aab", AndroidBuildCheck.FileName(f, AndroidPackageKind.Aab, t));
            Assert.AreEqual("MoyeoraYongsa-1.0-3-20261201-1305.apk", AndroidBuildCheck.FileName(f, AndroidPackageKind.Apk, t));
            f.ProductName = "모여라 용자들";
            f.BundleVersion = "1.0 beta/2";
            Assert.AreEqual("_______-1.0_beta_2-3-20261201-1305.apk", AndroidBuildCheck.FileName(f, AndroidPackageKind.Apk, t));
            f.ProductName = null;
            f.BundleVersion = null;
            Assert.AreEqual("app-0-3-20261201-1305.apk", AndroidBuildCheck.FileName(f, AndroidPackageKind.Apk, t));

            AndroidBuildFacts g = Good();
            g.BundleVersion = "1.2-rc";
            g.VersionCode = 17;
            Assert.AreEqual("1.2-rc-17", AndroidBuildCheck.ReleaseFolderName(g));
            Assert.AreEqual(17, AndroidBuildCheck.LastVersionCode(new[] { AndroidBuildCheck.ReleaseFolderName(g) }));
            Assert.AreEqual(9, AndroidBuildCheck.LastVersionCode(new[] { "1.0-1", "1.0-9", "1.1-3", "README.md", "1.0-", "-", "abc-x", "", null, "1.0--2" }));
            Assert.AreEqual(0, AndroidBuildCheck.LastVersionCode(new string[0]));
            Assert.AreEqual(0, AndroidBuildCheck.LastVersionCode(null));

            Assert.AreEqual("0.0 MB", AndroidBuildCheck.Megabytes(0));
            Assert.AreEqual("122.5 MB", AndroidBuildCheck.Megabytes(128450560UL));
            Assert.AreEqual("59초", AndroidBuildCheck.Duration(TimeSpan.FromSeconds(59.4)));
            Assert.AreEqual("5분 3초", AndroidBuildCheck.Duration(TimeSpan.FromSeconds(303)));

            AndroidBuildFacts h = Good();
            h.MinSdk = 25;
            List<CheckFinding> findings = AndroidBuildCheck.Check(h, AndroidPackageKind.Aab);
            string note = AndroidBuildCheck.ReleaseNote(h, "MoyeoraYongsa-1.0-2-20261201-1305.aab", 128450560UL, TimeSpan.FromSeconds(303), t,
                "6000.3.29f1", "752f34f (refs/heads/main)", findings);
            Console.WriteLine(note);
            string[] lines = note.Split('\n');
            Assert.AreEqual("# 스토어 빌드 기록 (메뉴 PD/Build Android › AAB가 썼다)", lines[0]);
            Assert.AreEqual("때: 2026-12-01 13:05", lines[1]);
            Assert.AreEqual("파일: MoyeoraYongsa-1.0-2-20261201-1305.aab (122.5 MB, 5분 3초)", lines[2]);
            Assert.AreEqual("패키지: com.see2you.moyeorayongsa", lines[3]);
            Assert.AreEqual("판: 1.0 (2)", lines[4]);
            Assert.AreEqual("유니티: 6000.3.29f1", lines[5]);
            Assert.AreEqual("커밋: 752f34f (refs/heads/main)", lines[6]);
            StringAssert.StartsWith("addressables_content_state.bin: ", lines[7]);
            Assert.AreEqual("빌드할 때의 경고:", lines[8]);
            StringAssert.StartsWith("· 최소 API: 25. 08은 26", lines[9]);
            Assert.AreEqual("", lines[10]);
            Assert.AreEqual(11, lines.Length);
        }

        /// <summary>저장소의 설정 파일이 점검의 기준과 같은가: 패키지 이름(출시 뒤 못 바꾼다), 장면 목록(PD/Build Scenes가 쓴 것), 원격 카탈로그 켜짐(08 1장).</summary>
        [Test]
        public void RepoFilesMatchSpec()
        {
            string root = TestPaths.ProjectRoot;
            string ps = Read(root, "ProjectSettings", "ProjectSettings.asset");
            Match id = Regex.Match(ps, @"\n  applicationIdentifier:\n((?:    .+\n)+)");
            Assert.IsTrue(id.Success, "applicationIdentifier가 없다");
            Match android = Regex.Match(id.Groups[1].Value, @"    Android: (\S+)");
            Assert.AreEqual(AndroidBuildSpec.PackageName, android.Groups[1].Value);

            string ebs = Read(root, "ProjectSettings", "EditorBuildSettings.asset");
            var scenes = new List<string>();
            foreach (Match m in Regex.Matches(ebs, @"  - enabled: (\d)\n    path: (.+)\n"))
                if (m.Groups[1].Value == "1") scenes.Add(m.Groups[2].Value.Trim());
            CollectionAssert.AreEqual(AndroidBuildSpec.Scenes(), scenes);

            string aa = Read(root, "Assets", "AddressableAssetsData", "AddressableAssetSettings.asset");
            StringAssert.Contains("\n  m_BuildRemoteCatalog: 1\n", aa);
        }

        static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts)).Replace("\r\n", "\n");
        }

        struct Case
        {
            public string Path;
            public LoadPathKind Kind;

            public Case(string path, LoadPathKind kind)
            {
                Path = path;
                Kind = kind;
            }
        }
    }
}
