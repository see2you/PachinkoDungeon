using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PD.Game
{
    /// <summary>Android 빌드의 종류 (U6-a). APK는 폰에 바로 깔아 보는 것, AAB는 구글 플레이에 올리는 것.</summary>
    public enum AndroidPackageKind
    {
        Apk = 0,
        Aab = 1,
    }

    /// <summary>점검 한 줄의 무게. 멈춤이 하나라도 있으면 빌드하지 않는다.</summary>
    public enum CheckLevel
    {
        /// <summary>맞음.</summary>
        Ok = 0,
        /// <summary>참고 (빌드에는 상관없다).</summary>
        Note = 1,
        /// <summary>경고: 빌드는 하지만 08과 다르거나 폰에서 무엇이 빠진다.</summary>
        Warn = 2,
        /// <summary>멈춤: 빌드하지 않는다.</summary>
        Stop = 3,
    }

    /// <summary>점검 한 줄.</summary>
    public sealed class CheckFinding
    {
        public CheckLevel Level;
        /// <summary>무엇을 보았나 (예: "패키지 이름").</summary>
        public string Item;
        public string Message;

        public CheckFinding(CheckLevel level, string item, string message)
        {
            Level = level;
            Item = item;
            Message = message;
        }

        public override string ToString()
        {
            return AndroidBuildCheck.LevelName(Level) + "  " + Item + ": " + Message;
        }
    }

    /// <summary>Addressables 그룹 하나 (BundledAssetGroupSchema가 있는 것).</summary>
    public sealed class AddressablesGroupFact
    {
        public string Name;
        /// <summary>그룹에 든 항목 수.</summary>
        public int Entries;
        /// <summary>프로필을 풀어 쓴 불러올 주소 (예: <c>{UnityEngine.AddressableAssets.Addressables.RuntimePath}/Android</c>, <c>https://cdn…/Android</c>, <c>&lt;undefined&gt;</c>).</summary>
        public string LoadPath;
        public bool IncludeInBuild = true;
    }

    /// <summary>
    /// 빌드 전에 에디터가 읽어 넘기는 값 (에디터 메뉴 <c>PD/Build Android</c>가 PlayerSettings, EditorBuildSettings, Addressables 설정에서 읽는다).
    /// 이 클래스는 유니티를 모른다: 점검 규칙을 유니티 밖(dotnet)에서 테스트하려고.
    /// </summary>
    public sealed class AndroidBuildFacts
    {
        public string ProductName;
        public string PackageName;
        /// <summary>PlayerSettings.bundleVersion (사람이 보는 판, 예: 1.0).</summary>
        public string BundleVersion;
        /// <summary>PlayerSettings.Android.bundleVersionCode (구글 플레이가 보는 번호, 올릴 때마다 커야 한다).</summary>
        public int VersionCode;
        /// <summary>최소 API (AndroidSdkVersions의 수).</summary>
        public int MinSdk;
        /// <summary>목표 API. 0 = 자동 (설치된 가장 높은 것).</summary>
        public int TargetSdk;
        /// <summary>ScriptingImplementation 이름 (IL2CPP, Mono2x).</summary>
        public string ScriptingBackend;
        public bool Arm64, Armv7, X86_64;
        /// <summary>UIOrientation 이름 (Portrait …).</summary>
        public string Orientation;
        /// <summary>ColorSpace 이름 (Linear, Gamma).</summary>
        public string ColorSpace;
        /// <summary>입력이 Input System 하나뿐인가 (ENABLE_INPUT_SYSTEM이고 ENABLE_LEGACY_INPUT_MANAGER가 아님).</summary>
        public bool InputSystemOnly;
        /// <summary>PlayerSettings.Android.textureCompressionFormats의 이름들 (ASTC, ETC2 …).</summary>
        public string[] TextureFormats = new string[0];
        /// <summary>InsecureHttpOption 이름 (NotAllowed, DevelopmentOnly, AlwaysAllowed).</summary>
        public string InsecureHttp;
        /// <summary>빌드에 켜진 장면의 경로 (빌드 설정의 차례).</summary>
        public string[] Scenes = new string[0];
        /// <summary>켜진 빌드 프로필의 이름 (null = 클래식 플랫폼).</summary>
        public string ActiveBuildProfile;

        public bool AddressablesFound;
        public bool RemoteCatalog;
        /// <summary>원격 카탈로그를 불러올 주소 (프로필을 풀어 쓴 것).</summary>
        public string RemoteCatalogLoadPath;
        public List<AddressablesGroupFact> Groups = new List<AddressablesGroupFact>();

        /// <summary>업로드 키 (Player Settings › Publishing Settings).</summary>
        public bool CustomKeystore;
        public string KeystorePath;
        public bool KeystoreExists;
        public bool KeystorePassSet;
        public string KeyAlias;
        public bool KeyAliasPassSet;

        /// <summary>저장소의 <c>Release/Android/</c>에 남은 스토어 빌드 가운데 가장 큰 번호 (없으면 0).</summary>
        public int LastReleasedVersionCode;
    }

    /// <summary>
    /// 08(Direction/08_유니티_전환.md) 2장 3·4번과 유니티 구현 지침 U1이 정한 Android 값. 점검은 이것과 견준다.
    /// 이 값은 HTML에 없는 것이라 기준 결과(Golden)가 아니라 08의 글이 원본이다.
    /// </summary>
    public static class AndroidBuildSpec
    {
        /// <summary>패키지 이름 (08 2장 3번. 출시 뒤 바꿀 수 없다).</summary>
        public const string PackageName = "com.see2you.moyeorayongsa";
        /// <summary>최소 API (08 2장 3번 "Minimum API 26").</summary>
        public const int MinSdk = 26;
        /// <summary>목표 API (08 2장 3번 "Target API Automatic").</summary>
        public const int TargetSdkAuto = 0;
        public const string ScriptingBackend = "IL2CPP";
        public const string TextureFormat = "ASTC";
        public const string Orientation = "Portrait";
        public const string ColorSpace = "Linear";
        /// <summary>장면이 있는 곳 (PdSceneBuilder가 만든다).</summary>
        public const string ScenesDir = "Assets/_Project/Scenes";

        /// <summary>빌드 설정의 장면 목록이어야 할 것 (Boot가 0번, <see cref="SceneNames.All"/>의 차례).</summary>
        public static string[] Scenes()
        {
            var list = new string[SceneNames.All.Length];
            for (int i = 0; i < list.Length; i++) list[i] = ScenesDir + "/" + SceneNames.All[i] + ".unity";
            return list;
        }
    }

    /// <summary>불러올 주소의 종류.</summary>
    public enum LoadPathKind
    {
        /// <summary>앱 안 (StreamingAssets).</summary>
        Local,
        /// <summary>https 주소.</summary>
        Https,
        /// <summary>http 주소 (안드로이드는 기본으로 막는다).</summary>
        Http,
        /// <summary>http(s)이지만 이 컴퓨터나 집안 망의 주소 (localhost, 10.·192.168.·172.16 ~ 31.): 개발용.</summary>
        Private,
        /// <summary>폰이 받을 수 없는 것 (비었음, &lt;undefined&gt;, 맥의 폴더, 풀리지 않은 [변수]).</summary>
        Invalid,
    }

    /// <summary>
    /// Android 빌드 전 점검 (U6-a). 에디터 메뉴 <c>PD/Build Android</c>가 부르고, 멈춤이 있으면 빌드하지 않는다.
    /// 프로젝트 설정은 읽기만 한다 (지침 5장: 설정을 바꾸지 않는다. 다른 것은 경고로 알리고 현이 고른다).
    /// </summary>
    public static class AndroidBuildCheck
    {
        /// <summary>Addressables의 앱 안 주소의 머리 (Local.LoadPath 프로필 값 <c>{UnityEngine.AddressableAssets.Addressables.RuntimePath}/[BuildTarget]</c>).</summary>
        public const string LocalLoadPrefix = "{UnityEngine.AddressableAssets.Addressables.RuntimePath}";

        public static string KindName(AndroidPackageKind kind)
        {
            return kind == AndroidPackageKind.Aab ? "AAB (구글 플레이)" : "APK (폰 시험)";
        }

        public static string LevelName(CheckLevel level)
        {
            switch (level)
            {
                case CheckLevel.Stop: return "멈춤";
                case CheckLevel.Warn: return "경고";
                case CheckLevel.Note: return "참고";
                default: return "맞음";
            }
        }

        /// <summary>점검. 차례는 08 2장의 차례 (패키지 → 판 번호 → API → 코드 → 화면 → 장면 → Addressables → 서명).</summary>
        public static List<CheckFinding> Check(AndroidBuildFacts f, AndroidPackageKind kind)
        {
            if (f == null) throw new ArgumentNullException(nameof(f));
            bool store = kind == AndroidPackageKind.Aab;
            var list = new List<CheckFinding>();
            Action<CheckLevel, string, string> add = (l, item, msg) => list.Add(new CheckFinding(l, item, msg));

            // 패키지 이름
            if (f.PackageName == AndroidBuildSpec.PackageName) add(CheckLevel.Ok, "패키지 이름", f.PackageName);
            else add(store ? CheckLevel.Stop : CheckLevel.Warn, "패키지 이름",
                "'" + Show(f.PackageName) + "'. 08은 " + AndroidBuildSpec.PackageName + " (출시 뒤 바꿀 수 없다)");

            // 판과 번호
            string ver = Show(f.BundleVersion) + " (" + f.VersionCode.ToString(CultureInfo.InvariantCulture) + ")";
            if (string.IsNullOrEmpty(f.BundleVersion) || f.VersionCode < 1)
                add(CheckLevel.Stop, "판 번호", ver + ". Player Settings › Other › Version과 Bundle Version Code를 채운다");
            else if (store && f.LastReleasedVersionCode > 0 && f.VersionCode <= f.LastReleasedVersionCode)
                add(CheckLevel.Stop, "판 번호", ver + ". 앞서 낸 스토어 빌드가 " + f.LastReleasedVersionCode.ToString(CultureInfo.InvariantCulture)
                    + "번이다 (Release/Android). 구글 플레이는 같거나 작은 번호를 받지 않는다: Bundle Version Code를 올린다");
            else add(CheckLevel.Ok, "판 번호", ver);

            // API
            if (f.MinSdk >= AndroidBuildSpec.MinSdk) add(CheckLevel.Ok, "최소 API", f.MinSdk.ToString(CultureInfo.InvariantCulture));
            else add(CheckLevel.Warn, "최소 API", f.MinSdk.ToString(CultureInfo.InvariantCulture) + ". 08은 " + AndroidBuildSpec.MinSdk
                + " (현 확인 필요. 이 메뉴는 설정을 바꾸지 않는다)");
            if (f.TargetSdk == AndroidBuildSpec.TargetSdkAuto) add(CheckLevel.Ok, "목표 API", "자동 (설치된 가장 높은 것)");
            else add(CheckLevel.Warn, "목표 API", f.TargetSdk.ToString(CultureInfo.InvariantCulture) + ". 08은 자동(Automatic). 구글 플레이가 요구하는 목표 API보다 낮으면 올릴 수 없다");

            // 코드
            if (f.ScriptingBackend == AndroidBuildSpec.ScriptingBackend) add(CheckLevel.Ok, "스크립트 백엔드", f.ScriptingBackend);
            else add(store ? CheckLevel.Stop : CheckLevel.Warn, "스크립트 백엔드", Show(f.ScriptingBackend)
                + ". 08은 IL2CPP (구글 플레이는 64비트 ARM64가 있어야 하고 Mono는 ARM64를 만들지 못한다)");
            if (!f.Arm64) add(store ? CheckLevel.Stop : CheckLevel.Warn, "CPU", "ARM64가 꺼져 있다. 08은 ARM64 (구글 플레이는 64비트가 있어야 한다)");
            else if (f.Armv7 || f.X86_64)
                add(CheckLevel.Note, "CPU", "ARM64" + (f.Armv7 ? " + ARMv7" : "") + (f.X86_64 ? " + x86_64" : "") + ". 08은 ARM64만 (더한 것만큼 앱이 커진다)");
            else add(CheckLevel.Ok, "CPU", "ARM64");

            // 화면, 그림, 입력
            if (f.Orientation == AndroidBuildSpec.Orientation) add(CheckLevel.Ok, "화면 방향", "세로 (Portrait)");
            else add(CheckLevel.Warn, "화면 방향", Show(f.Orientation) + ". 08은 세로 고정 (Portrait)");
            if (f.ColorSpace == AndroidBuildSpec.ColorSpace) add(CheckLevel.Ok, "색 공간", "Linear");
            else add(CheckLevel.Warn, "색 공간", Show(f.ColorSpace) + ". 08은 Linear");
            if (f.InputSystemOnly) add(CheckLevel.Ok, "입력", "Input System");
            else add(CheckLevel.Warn, "입력", "Input System 하나가 아니다 (Player Settings › Active Input Handling). 08은 Input System");
            string fmts = f.TextureFormats == null || f.TextureFormats.Length == 0 ? "(없음)" : string.Join(", ", f.TextureFormats);
            if (Array.IndexOf(f.TextureFormats ?? new string[0], AndroidBuildSpec.TextureFormat) >= 0) add(CheckLevel.Ok, "그림 압축", fmts);
            else add(CheckLevel.Warn, "그림 압축", fmts + ". 08은 ASTC (Player Settings › Other › Texture Compression Formats. 현 확인 필요)");

            // 장면
            string[] want = AndroidBuildSpec.Scenes();
            string[] got = f.Scenes ?? new string[0];
            if (SameList(got, want)) add(CheckLevel.Ok, "장면", string.Join(" → ", SceneNames.All));
            else add(CheckLevel.Stop, "장면", "빌드 설정의 장면이 [" + string.Join(", ", got) + "]. Boot → Lobby → Dungeon → Pinball이어야 한다: 메뉴 PD/Build Scenes를 먼저 누른다");

            if (!string.IsNullOrEmpty(f.ActiveBuildProfile))
                add(CheckLevel.Warn, "빌드 프로필", "'" + f.ActiveBuildProfile + "'이 켜져 있다. 이 메뉴는 클래식 Android의 설정과 빌드 설정의 장면 목록으로 빌드한다 (프로필이 바꾼 값은 쓰지 않는다)");

            // Addressables
            CheckAddressables(f, store, add);

            // 서명
            if (store)
            {
                if (!f.CustomKeystore)
                    add(CheckLevel.Stop, "서명", "업로드 키가 없다. 구글 플레이에 올릴 AAB는 업로드 키로 서명한다: Player Settings › Publishing Settings › Keystore Manager에서 만든다 (현이 한다. 키 파일과 암호는 저장소에 넣지 않고 따로 보관한다)");
                else if (!f.KeystoreExists)
                    add(CheckLevel.Stop, "서명", "키 저장소 파일이 없다: '" + Show(f.KeystorePath) + "'");
                else if (!f.KeystorePassSet || string.IsNullOrEmpty(f.KeyAlias) || !f.KeyAliasPassSet)
                    add(CheckLevel.Stop, "서명", "키 저장소의 암호, 별칭, 별칭 암호를 Publishing Settings에 넣는다 (유니티를 다시 켜면 암호가 지워진다)");
                else add(CheckLevel.Ok, "서명", "업로드 키 '" + f.KeyAlias + "'");
            }
            else
            {
                if (f.CustomKeystore) add(CheckLevel.Ok, "서명", "업로드 키 '" + Show(f.KeyAlias) + "'");
                else add(CheckLevel.Note, "서명", "디버그 키 (폰에 깔아 보는 데는 된다. 구글 플레이에는 올리지 못한다)");
            }
            return list;
        }

        static void CheckAddressables(AndroidBuildFacts f, bool store, Action<CheckLevel, string, string> add)
        {
            if (!f.AddressablesFound)
            {
                add(CheckLevel.Stop, "Addressables", "설정이 없다 (Assets/AddressableAssetsData)");
                return;
            }

            CheckLevel hard = store ? CheckLevel.Stop : CheckLevel.Warn;
            if (!f.RemoteCatalog)
                add(hard, "원격 카탈로그", "꺼져 있다. 08 1장: 처음 내는 앱부터 켜 있어야 나중에 앱을 다시 내지 않고 그림과 표를 바꿀 수 있다");
            else
            {
                LoadPathKind k = ClassifyLoadPath(f.RemoteCatalogLoadPath);
                string what = "켜짐, 주소 '" + Show(f.RemoteCatalogLoadPath) + "'";
                switch (k)
                {
                    case LoadPathKind.Https:
                        add(CheckLevel.Ok, "원격 카탈로그", what);
                        break;
                    case LoadPathKind.Http:
                        Http(f, store, "원격 카탈로그", what, add);
                        break;
                    case LoadPathKind.Private:
                        if (store) add(CheckLevel.Stop, "원격 카탈로그", what + ". 개발용 주소다 (이 컴퓨터나 같은 망에서만 닿는다). 스토어 빌드는 CDN의 https 주소로 (현 확인 필요: 08 1장의 CCD 또는 다른 CDN)");
                        else DevAddress(f, "원격 카탈로그", what, add);
                        break;
                    default:
                        add(hard, "원격 카탈로그", what + ". 폰이 받을 수 없는 주소라 앱이 켤 때 새 카탈로그를 확인하지 못한다 (Addressables › Profiles의 Remote.LoadPath. 현 확인 필요: 08 2장 7번은 처음에 개발용 로컬 서버)");
                        break;
                }
            }

            int remote = 0;
            foreach (AddressablesGroupFact g in f.Groups)
            {
                if (g == null || !g.IncludeInBuild || g.Entries <= 0) continue;
                LoadPathKind k = ClassifyLoadPath(g.LoadPath);
                if (k == LoadPathKind.Local) continue;
                remote++;
                string item = "원격 그룹 '" + g.Name + "'";
                string what = g.Entries.ToString(CultureInfo.InvariantCulture) + "개, 주소 '" + Show(g.LoadPath) + "'";
                switch (k)
                {
                    case LoadPathKind.Https:
                        add(CheckLevel.Ok, item, what + ". ServerData/Android의 파일을 이 주소에 올려야 폰이 받는다");
                        break;
                    case LoadPathKind.Http:
                        Http(f, store, item, what, add);
                        break;
                    case LoadPathKind.Private:
                        if (store) add(CheckLevel.Stop, item, what + ". 개발용 주소다. 스토어 빌드는 CDN의 https 주소로 (현 확인 필요)");
                        else DevAddress(f, item, what, add);
                        break;
                    default:
                        add(hard, item, what + ". 폰이 이 그룹을 받을 수 없다: 이 그룹의 그림이 폰에서 나오지 않는다 (Addressables › Profiles의 Remote.LoadPath에 주소를 넣거나 그룹을 앱 안(Local)으로. 현 확인 필요)");
                        break;
                }
            }
            if (remote == 0) add(CheckLevel.Ok, "원격 그룹", "없음 (모두 앱 안)");
        }

        /// <summary>APK의 개발용 주소 (Addressables Hosting): 참고. http면 Allow downloads over HTTP가 Always allowed여야 한다 (아니면 경고).</summary>
        static void DevAddress(AndroidBuildFacts f, string item, string what, Action<CheckLevel, string, string> add)
        {
            const string dev = ". 개발용 주소: 폰과 이 컴퓨터가 같은 와이파이에 있고 Addressables Hosting이 켜져 있어야 한다";
            bool http = what.IndexOf("'http://", StringComparison.OrdinalIgnoreCase) >= 0;
            if (http && f.InsecureHttp != "AlwaysAllowed")
                add(CheckLevel.Warn, item, what + dev + ". 그리고 폰이 http로 받지 못한다: Player Settings › Other › Allow downloads over HTTP가 '" + Show(f.InsecureHttp)
                    + "' (이 메뉴의 APK는 개발 빌드가 아니라 Always allowed여야 한다)");
            else add(CheckLevel.Note, item, what + dev);
        }

        static void Http(AndroidBuildFacts f, bool store, string item, string what, Action<CheckLevel, string, string> add)
        {
            if (store) add(CheckLevel.Warn, item, what + ". https가 아니다 (스토어 빌드는 https를 쓴다)");
            else if (f.InsecureHttp != "AlwaysAllowed")
                add(CheckLevel.Warn, item, what + ". 폰이 http로 받지 못한다: Player Settings › Other › Allow downloads over HTTP가 '" + Show(f.InsecureHttp)
                    + "' (이 메뉴의 APK는 개발 빌드가 아니라 Always allowed여야 한다)");
            else add(CheckLevel.Ok, item, what);
        }

        /// <summary>불러올 주소를 가른다. 앱 안의 머리로 시작하면 Local, http(s)가 아니거나 풀리지 않은 변수([ ], &lt; &gt;)가 있으면 Invalid.</summary>
        public static LoadPathKind ClassifyLoadPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return LoadPathKind.Invalid;
            if (path.StartsWith(LocalLoadPrefix, StringComparison.Ordinal)) return LoadPathKind.Local;
            if (path.IndexOf('[') >= 0 || path.IndexOf(']') >= 0 || path.IndexOf('<') >= 0 || path.IndexOf('>') >= 0) return LoadPathKind.Invalid;
            Uri uri;
            if (!Uri.TryCreate(path, UriKind.Absolute, out uri)) return LoadPathKind.Invalid;
            bool https = uri.Scheme == "https", http = uri.Scheme == "http";
            if (!https && !http) return LoadPathKind.Invalid;
            if (string.IsNullOrEmpty(uri.Host)) return LoadPathKind.Invalid;
            if (IsPrivateHost(uri.Host)) return LoadPathKind.Private;
            return https ? LoadPathKind.Https : LoadPathKind.Http;
        }

        /// <summary>이 컴퓨터나 집안 망의 주소인가 (localhost, 127.·10.·192.168.·172.16 ~ 31.·169.254., .local).</summary>
        public static bool IsPrivateHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            string h = host.ToLowerInvariant();
            if (h == "localhost" || h.EndsWith(".local", StringComparison.Ordinal) || h == "[::1]" || h == "::1") return true;
            string[] p = h.Split('.');
            if (p.Length != 4) return false;
            var b = new int[4];
            for (int i = 0; i < 4; i++)
                if (!int.TryParse(p[i], NumberStyles.None, CultureInfo.InvariantCulture, out b[i]) || b[i] > 255) return false;
            if (b[0] == 127 || b[0] == 10) return true;
            if (b[0] == 192 && b[1] == 168) return true;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            if (b[0] == 169 && b[1] == 254) return true;
            return false;
        }

        public static bool CanBuild(IEnumerable<CheckFinding> list)
        {
            return Count(list, CheckLevel.Stop) == 0;
        }

        public static int Count(IEnumerable<CheckFinding> list, CheckLevel level)
        {
            int n = 0;
            foreach (CheckFinding c in list) if (c.Level == level) n++;
            return n;
        }

        /// <summary>한 무게의 줄만 (대화 상자에 넣는 것). 줄마다 "· 항목: 내용".</summary>
        public static string Lines(IEnumerable<CheckFinding> list, CheckLevel level)
        {
            var sb = new StringBuilder();
            foreach (CheckFinding c in list)
            {
                if (c.Level != level) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("· ").Append(c.Item).Append(": ").Append(c.Message);
            }
            return sb.ToString();
        }

        /// <summary>한 줄 판정 (예: "AAB (구글 플레이): 빌드하지 않는다 · 멈춤 3 · 경고 2").</summary>
        public static string Verdict(IEnumerable<CheckFinding> list, AndroidPackageKind kind)
        {
            int stop = Count(list, CheckLevel.Stop), warn = Count(list, CheckLevel.Warn), note = Count(list, CheckLevel.Note);
            var sb = new StringBuilder(KindName(kind)).Append(": ").Append(stop > 0 ? "빌드하지 않는다" : "빌드할 수 있다");
            if (stop > 0) sb.Append(" · 멈춤 ").Append(stop);
            if (warn > 0) sb.Append(" · 경고 ").Append(warn);
            if (note > 0) sb.Append(" · 참고 ").Append(note);
            return sb.ToString();
        }

        /// <summary>콘솔에 찍는 전체 (무거운 것부터, 같은 무게는 점검의 차례).</summary>
        public static string Report(IList<CheckFinding> list, AndroidPackageKind kind)
        {
            var sb = new StringBuilder("[PD] Android 빌드 전 점검 · ").Append(Verdict(list, kind));
            for (int level = (int)CheckLevel.Stop; level >= (int)CheckLevel.Ok; level--)
                foreach (CheckFinding c in list)
                    if ((int)c.Level == level) sb.Append('\n').Append(c.ToString());
            return sb.ToString();
        }

        /// <summary>파일 이름: <c>MoyeoraYongsa-1.0-1-20261201-1305.apk</c> (이름-판-번호-때). 같은 분에 두 번 만들면 덮어쓴다.</summary>
        public static string FileName(AndroidBuildFacts f, AndroidPackageKind kind, DateTime localTime)
        {
            return Safe(f.ProductName, "app") + "-" + Safe(f.BundleVersion, "0") + "-" + f.VersionCode.ToString(CultureInfo.InvariantCulture)
                + "-" + localTime.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + (kind == AndroidPackageKind.Aab ? ".aab" : ".apk");
        }

        /// <summary>스토어 빌드를 남기는 폴더 이름: <c>판-번호</c> (예: <c>1.0-1</c>). <see cref="LastVersionCode"/>가 마지막 '-' 뒤를 읽는다.</summary>
        public static string ReleaseFolderName(AndroidBuildFacts f)
        {
            return Safe(f.BundleVersion, "0") + "-" + f.VersionCode.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary><c>Release/Android/</c>의 폴더 이름들에서 가장 큰 번호 (읽을 수 없는 이름은 건너뛴다, 없으면 0).</summary>
        public static int LastVersionCode(IEnumerable<string> folderNames)
        {
            int best = 0;
            if (folderNames == null) return 0;
            foreach (string name in folderNames)
            {
                if (string.IsNullOrEmpty(name)) continue;
                int dash = name.LastIndexOf('-');
                if (dash < 0 || dash == name.Length - 1) continue;
                int code;
                if (int.TryParse(name.Substring(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out code) && code > best) best = code;
            }
            return best;
        }

        /// <summary>스토어 빌드 기록 (<c>Release/Android/판-번호/build.txt</c>). 콘텐츠 업데이트 때 어느 빌드의 Addressables 상태인지 알려고.</summary>
        public static string ReleaseNote(AndroidBuildFacts f, string fileName, ulong bytes, TimeSpan time, DateTime localTime,
            string unityVersion, string commit, IList<CheckFinding> findings)
        {
            var sb = new StringBuilder();
            sb.Append("# 스토어 빌드 기록 (메뉴 PD/Build Android › AAB가 썼다)\n");
            sb.Append("때: ").Append(localTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("파일: ").Append(fileName).Append(" (").Append(Megabytes(bytes)).Append(", ").Append(Duration(time)).Append(")\n");
            sb.Append("패키지: ").Append(Show(f.PackageName)).Append('\n');
            sb.Append("판: ").Append(Show(f.BundleVersion)).Append(" (").Append(f.VersionCode.ToString(CultureInfo.InvariantCulture)).Append(")\n");
            sb.Append("유니티: ").Append(Show(unityVersion)).Append('\n');
            sb.Append("커밋: ").Append(Show(commit)).Append('\n');
            sb.Append("addressables_content_state.bin: 이 빌드의 Addressables 상태. 이 판을 낸 뒤 그림·표를 바꾸는 콘텐츠 업데이트(Update a Previous Build)에 쓴다 (08 1장)\n");
            if (findings != null)
            {
                string warn = Lines(findings, CheckLevel.Warn);
                if (warn.Length > 0) sb.Append("빌드할 때의 경고:\n").Append(warn).Append('\n');
            }
            return sb.ToString();
        }

        public static string Megabytes(ulong bytes)
        {
            return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        public static string Duration(TimeSpan t)
        {
            int s = (int)Math.Round(t.TotalSeconds);
            if (s < 60) return s.ToString(CultureInfo.InvariantCulture) + "초";
            return (s / 60).ToString(CultureInfo.InvariantCulture) + "분 " + (s % 60).ToString(CultureInfo.InvariantCulture) + "초";
        }

        static bool SameList(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            return true;
        }

        static string Show(string s)
        {
            return string.IsNullOrEmpty(s) ? "(비었음)" : s;
        }

        /// <summary>파일 이름에 쓸 수 있는 글자만 (영문, 숫자, . _ -). 나머지는 _.</summary>
        static string Safe(string s, string empty)
        {
            if (string.IsNullOrEmpty(s)) return empty;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
                sb.Append((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-' ? c : '_');
            return sb.ToString();
        }
    }
}
