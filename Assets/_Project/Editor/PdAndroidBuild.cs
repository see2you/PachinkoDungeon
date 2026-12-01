using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PD.Game;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PD.EditorTools
{
    /// <summary>
    /// 에디터 메뉴 <c>PD/Build Android</c> (U6-a): 빌드 전 점검과 Android 빌드.
    /// <list type="bullet">
    /// <item><c>점검만</c>: 08 2장의 Android 값(패키지 이름, API, IL2CPP, ARM64, 세로, Linear, Input System, ASTC), 장면 목록, Addressables의 원격 주소, 서명을 보고 콘솔에 적는다. 아무것도 바꾸지 않는다.</item>
    /// <item><c>APK (폰 시험)</c>: 점검 → Addressables 빌드 → 플레이어 빌드 → <c>Builds/Android/이름-판-번호-때.apk</c>.</item>
    /// <item><c>AAB (구글 플레이)</c>: 같은 차례로 <c>.aab</c>. 끝나면 이 빌드의 Addressables 상태(<c>addressables_content_state.bin</c>)와 기록을
    /// <c>Release/Android/판-번호/</c>에 남긴다 (08 1장: 콘텐츠 업데이트에 쓴다. 현이 커밋한다).</item>
    /// </list>
    /// 프로젝트 설정(Player Settings, Addressables 프로필)은 바꾸지 않는다 (지침 5장). 다른 것은 경고나 멈춤으로 알린다.
    /// 빌드하는 동안만 바꿨다가 되돌리는 것: 사용자 빌드 설정의 "Build App Bundle"(AAB일 때),
    /// Addressables의 플레이어 빌드 훅(<c>AddressablesPlayerBuildProcessor.BuildAddressablesOverride</c>: 방금 만든 Addressables를 쓰게 해 두 번 빌드하지 않는다).
    /// 점검 규칙은 유니티를 모르는 <see cref="AndroidBuildCheck"/>에 있고 dotnet 테스트가 본다 (U6aAndroidBuildTests).
    /// </summary>
    public static class PdAndroidBuild
    {
        const string Menu = "PD/Build Android/";
        /// <summary>빌드가 나오는 곳 (.gitignore의 /Builds/).</summary>
        const string OutDir = "Builds/Android";
        /// <summary>스토어 빌드의 기록이 남는 곳 (저장소에 넣는다).</summary>
        const string ReleaseDir = "Release/Android";

        [MenuItem(Menu + "점검만", false, 0)]
        public static void CheckOnly()
        {
            AndroidBuildFacts facts = ReadFacts();
            List<CheckFinding> apk = AndroidBuildCheck.Check(facts, AndroidPackageKind.Apk);
            List<CheckFinding> aab = AndroidBuildCheck.Check(facts, AndroidPackageKind.Aab);
            Log(apk, AndroidPackageKind.Apk);
            Log(aab, AndroidPackageKind.Aab);
            EditorUtility.DisplayDialog("PD/Build Android", AndroidBuildCheck.Verdict(apk, AndroidPackageKind.Apk) + "\n"
                + AndroidBuildCheck.Verdict(aab, AndroidPackageKind.Aab) + "\n\n줄마다의 내용은 콘솔에 있다.", "확인");
        }

        [MenuItem(Menu + "APK (폰 시험)", false, 20)]
        public static void BuildApk()
        {
            Build(AndroidPackageKind.Apk);
        }

        [MenuItem(Menu + "AAB (구글 플레이)", false, 21)]
        public static void BuildAab()
        {
            Build(AndroidPackageKind.Aab);
        }

        [MenuItem(Menu + "점검만", true)]
        [MenuItem(Menu + "APK (폰 시험)", true)]
        [MenuItem(Menu + "AAB (구글 플레이)", true)]
        static bool CanUse()
        {
            return !EditorApplication.isPlaying && !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;
        }

        static void Build(AndroidPackageKind kind)
        {
            string title = "PD/Build Android · " + AndroidBuildCheck.KindName(kind);
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (EditorUtility.DisplayDialog(title, "지금 플랫폼이 Android가 아니다. Android로 바꿀까?\n그림을 다시 가져오느라 몇 분 걸린다. 다 바뀐 뒤 이 메뉴를 한 번 더 누른다.", "Android로 바꾸기", "그만"))
                    EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Android, BuildTarget.Android);
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // 1. 점검
            AndroidBuildFacts facts = ReadFacts();
            List<CheckFinding> findings = AndroidBuildCheck.Check(facts, kind);
            Log(findings, kind);
            if (!AndroidBuildCheck.CanBuild(findings))
            {
                EditorUtility.DisplayDialog(title, "빌드하지 않았다. 멈춤 " + AndroidBuildCheck.Count(findings, CheckLevel.Stop) + "개:\n\n"
                    + AndroidBuildCheck.Lines(findings, CheckLevel.Stop) + "\n\n전체는 콘솔에 있다.", "확인");
                return;
            }
            int warns = AndroidBuildCheck.Count(findings, CheckLevel.Warn);
            if (warns > 0 && !EditorUtility.DisplayDialog(title, "경고 " + warns + "개:\n\n" + AndroidBuildCheck.Lines(findings, CheckLevel.Warn)
                    + "\n\n그래도 빌드할까?", "빌드", "그만"))
                return;

            // 2. Addressables 먼저 (실패하면 플레이어를 빌드하지 않는다)
            AddressablesPlayerBuildResult content;
            AddressableAssetSettings.BuildPlayerContent(out content);
            if (content == null || !string.IsNullOrEmpty(content.Error))
            {
                string err = content == null ? "결과가 없다" : content.Error;
                Debug.LogError("[PD] Addressables 빌드 실패: " + err);
                EditorUtility.DisplayDialog(title, "Addressables 빌드가 실패해 플레이어를 빌드하지 않았다:\n\n" + err, "확인");
                return;
            }
            Debug.Log("[PD] Addressables 빌드: 위치 " + content.LocationCount + "개, " + content.Duration.ToString("0.0") + "초. 원격 그룹의 파일은 ServerData/Android에 있다.");

            // 3. 플레이어
            DateTime now = DateTime.Now;
            string fileName = AndroidBuildCheck.FileName(facts, kind, now);
            Directory.CreateDirectory(OutDir);
            string path = OutDir + "/" + fileName;
            var options = new BuildPlayerOptions
            {
                scenes = facts.Scenes,
                locationPathName = path,
                targetGroup = BuildTargetGroup.Android,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            bool oldAppBundle = EditorUserBuildSettings.buildAppBundle;
            Func<AddressableAssetSettings, AddressablesPlayerBuildResult> oldOverride = AddressablesPlayerBuildProcessor.BuildAddressablesOverride;
            BuildReport report;
            try
            {
                EditorUserBuildSettings.buildAppBundle = kind == AndroidPackageKind.Aab;
                AddressablesPlayerBuildProcessor.BuildAddressablesOverride = s => content;
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = oldAppBundle;
                AddressablesPlayerBuildProcessor.BuildAddressablesOverride = oldOverride;
            }

            BuildSummary sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                string why = "결과 " + sum.result + ", 오류 " + sum.totalErrors + "개";
                Debug.LogError("[PD] Android 빌드 실패: " + why + " (오류는 콘솔의 위 줄들)");
                EditorUtility.DisplayDialog(title, "빌드가 끝나지 않았다: " + why + ".\n오류는 콘솔에 있다.", "확인");
                return;
            }

            ulong bytes = File.Exists(path) ? (ulong)new FileInfo(path).Length : sum.totalSize;
            var done = new StringBuilder();
            done.Append("만들었다: ").Append(path).Append(" (").Append(AndroidBuildCheck.Megabytes(bytes)).Append(", ")
                .Append(AndroidBuildCheck.Duration(sum.totalTime)).Append(')');

            // 4. 스토어 빌드: Addressables 상태와 기록을 남긴다
            if (kind == AndroidPackageKind.Aab)
            {
                string dir = ReleaseDir + "/" + AndroidBuildCheck.ReleaseFolderName(facts);
                Directory.CreateDirectory(dir);
                string state = ContentUpdateScript.GetContentStateDataPath(false);
                if (!string.IsNullOrEmpty(state) && File.Exists(state))
                {
                    File.Copy(state, dir + "/addressables_content_state.bin", true);
                    done.Append("\n\n").Append(dir).Append("/에 이 빌드의 Addressables 상태와 기록을 남겼다. 커밋해 둔다 (콘텐츠 업데이트에 쓴다).");
                }
                else
                {
                    Debug.LogWarning("[PD] Addressables 상태 파일이 없다: " + state);
                    done.Append("\n\nAddressables 상태 파일(").Append(state).Append(")이 없어 남기지 못했다.");
                }
                File.WriteAllText(dir + "/build.txt",
                    AndroidBuildCheck.ReleaseNote(facts, fileName, bytes, sum.totalTime, now, Application.unityVersion, GitCommit(), findings),
                    new UTF8Encoding(false));
                done.Append("\nServerData/Android의 파일을 원격 주소에 올려야 폰이 원격 그룹을 받는다.");
            }

            Debug.Log("[PD] " + done.ToString().Replace("\n\n", " ").Replace('\n', ' '));
            EditorUtility.DisplayDialog(title, done.ToString(), "확인");
            EditorUtility.RevealInFinder(path);
        }

        /// <summary>지금의 설정을 읽는다 (바꾸지 않는다).</summary>
        static AndroidBuildFacts ReadFacts()
        {
            var f = new AndroidBuildFacts
            {
                ProductName = PlayerSettings.productName,
                PackageName = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                BundleVersion = PlayerSettings.bundleVersion,
                VersionCode = PlayerSettings.Android.bundleVersionCode,
                MinSdk = (int)PlayerSettings.Android.minSdkVersion,
                TargetSdk = (int)PlayerSettings.Android.targetSdkVersion,
                ScriptingBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android).ToString(),
                Orientation = PlayerSettings.defaultInterfaceOrientation.ToString(),
                ColorSpace = PlayerSettings.colorSpace.ToString(),
                InsecureHttp = PlayerSettings.insecureHttpOption.ToString(),
                CustomKeystore = PlayerSettings.Android.useCustomKeystore,
                KeystorePath = PlayerSettings.Android.keystoreName,
                KeystorePassSet = !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass),
                KeyAlias = PlayerSettings.Android.keyaliasName,
                KeyAliasPassSet = !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass),
            };
            f.KeystoreExists = !string.IsNullOrEmpty(f.KeystorePath) && File.Exists(f.KeystorePath);

            AndroidArchitecture arch = PlayerSettings.Android.targetArchitectures;
            f.Arm64 = (arch & AndroidArchitecture.ARM64) != 0;
            f.Armv7 = (arch & AndroidArchitecture.ARMv7) != 0;
            f.X86_64 = (arch & AndroidArchitecture.X86_64) != 0;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            f.InputSystemOnly = true;
#endif
            var formats = new List<string>();
            foreach (var t in PlayerSettings.Android.textureCompressionFormats) formats.Add(t.ToString());
            f.TextureFormats = formats.ToArray();

            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s != null && s.enabled) scenes.Add(s.path);
            f.Scenes = scenes.ToArray();

            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            f.ActiveBuildProfile = profile != null ? profile.name : null;

            AddressableAssetSettings aa = AddressableAssetSettingsDefaultObject.Settings;
            if (aa != null)
            {
                f.AddressablesFound = true;
                f.RemoteCatalog = aa.BuildRemoteCatalog;
                f.RemoteCatalogLoadPath = aa.RemoteCatalogLoadPath != null ? aa.RemoteCatalogLoadPath.GetValue(aa) : null;
                foreach (AddressableAssetGroup g in aa.groups)
                {
                    if (g == null) continue;
                    var b = g.GetSchema<BundledAssetGroupSchema>();
                    if (b == null) continue;
                    f.Groups.Add(new AddressablesGroupFact
                    {
                        Name = g.Name,
                        Entries = g.entries.Count,
                        LoadPath = b.LoadPath != null ? b.LoadPath.GetValue(aa) : null,
                        IncludeInBuild = b.IncludeInBuild,
                    });
                }
            }

            var released = new List<string>();
            if (Directory.Exists(ReleaseDir))
                foreach (string d in Directory.GetDirectories(ReleaseDir)) released.Add(Path.GetFileName(d));
            f.LastReleasedVersionCode = AndroidBuildCheck.LastVersionCode(released);
            return f;
        }

        static void Log(List<CheckFinding> findings, AndroidPackageKind kind)
        {
            string text = AndroidBuildCheck.Report(findings, kind);
            if (!AndroidBuildCheck.CanBuild(findings)) Debug.LogError(text);
            else if (AndroidBuildCheck.Count(findings, CheckLevel.Warn) > 0) Debug.LogWarning(text);
            else Debug.Log(text);
        }

        /// <summary>지금 커밋 (.git/HEAD를 읽는다. 못 읽으면 "?").</summary>
        static string GitCommit()
        {
            try
            {
                string head = File.ReadAllText(".git/HEAD").Trim();
                if (!head.StartsWith("ref: ", StringComparison.Ordinal)) return head;
                string refName = head.Substring(5).Trim();
                string refPath = ".git/" + refName;
                if (File.Exists(refPath)) return File.ReadAllText(refPath).Trim() + " (" + refName + ")";
                if (File.Exists(".git/packed-refs"))
                    foreach (string line in File.ReadAllLines(".git/packed-refs"))
                        if (line.EndsWith(" " + refName, StringComparison.Ordinal)) return line.Substring(0, line.IndexOf(' ')) + " (" + refName + ")";
                return "? (" + refName + ")";
            }
            catch (Exception)
            {
                return "?";
            }
        }
    }
}
