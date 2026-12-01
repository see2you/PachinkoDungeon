using System;
using System.Collections.Generic;
using PD.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PD.EditorTools
{
    /// <summary>
    /// 에디터 메뉴 <c>PD/Build Scenes</c>: 장면 넷(Boot → Lobby → Dungeon, Pinball)과 그것이 쓰는 asset을 만든다 (U4-a).
    /// 장면 파일과 asset은 손으로 쓰지 않고 이 메뉴가 만든다 (유니티 구현 지침 0장). 여러 번 눌러도 같은 것이 나온다 (장면은 새로 만들어 덮어쓴다).
    /// <list type="number">
    /// <item><c>Config/PD_PanelSettings.asset</c>: UI Toolkit의 패널. 테마 <c>Art/UI/Styles/pd_theme.tss</c>, 390 × 760을 화면 안에 맞춤 (Scale With Screen Size, Expand: 남는 곳은 레터박스).</item>
    /// <item><c>Config/TableBundle.asset</c>: <c>Data/*.json</c> 전부와 표 목록, 원격 표의 설정 (표를 더하거나 빼면 다시 누른다).</item>
    /// <item>전투 그림의 Addressables 그룹(Combat Sprites Remote)을 앱 안(Local.BuildPath·Local.LoadPath)으로 둔다 (원격 카탈로그 설정은 그대로. 원격 주소가 정해질 때까지).</item>
    /// <item><c>Config/ArtCatalog.asset</c>: <c>Art/Characters/*.png</c> (바로 아래의 것만. 메뉴 <c>PD/Import Design Art</c>가 만든 것. 없으면 로비는 HTML처럼 동그라미를 그린다)와
    /// <c>Art/UI/PinballBg/frame_*.png</c> (같은 메뉴가 만든 사제 배경 컷. 인트로·로딩의 배경, U4-c).</item>
    /// <item><c>Scenes/Boot.unity</c>, <c>Lobby.unity</c>, <c>Dungeon.unity</c>, <c>Pinball.unity</c>: 카메라 하나와 UI(UIDocument + 화면 스크립트).</item>
    /// <item>빌드 설정의 장면 목록을 이 넷으로 바꾼다 (Boot가 0번. 템플릿의 SampleScene은 목록에서만 뺀다).</item>
    /// </list>
    /// </summary>
    public static class PdSceneBuilder
    {
        const string Root = "Assets/_Project";
        const string ScenesDir = Root + "/Scenes";
        const string ConfigDir = Root + "/Config";
        const string DataDir = Root + "/Data";
        const string ThemePath = Root + "/Art/UI/Styles/pd_theme.tss";
        const string PanelPath = ConfigDir + "/PD_PanelSettings.asset";
        const string BundlePath = ConfigDir + "/TableBundle.asset";
        const string ArtPath = ConfigDir + "/ArtCatalog.asset";
        const string CharArtDir = Root + "/Art/Characters";
        const string PinballBgDir = Root + "/Art/UI/PinballBg";
        const string ManifestPath = ConfigDir + "/tables_manifest.json";
        const string RemotePath = ConfigDir + "/remote_tables.json";

        /// <summary>틀의 크기 (Direction/08 2장 4번: 390 × 760 비율, HTML의 모바일 틀).</summary>
        static readonly Vector2Int FrameSize = new Vector2Int(390, 760);

        /// <summary>카메라의 바탕 (ui.css --bg #0b1024).</summary>
        static readonly Color Bg = new Color(11f / 255f, 16f / 255f, 36f / 255f, 1f);

        [MenuItem("PD/Build Scenes")]
        public static void BuildScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                PD.SpriteArt.CombatSpriteImporter.EnsureInApp();   // 전투 그림을 앱 안(Local)으로: 원격 주소가 정해질 때까지 (폰 고칠 것 1)
                PanelSettings panel = BuildPanelSettings();
                TableBundleAsset bundle = BuildTableBundle();
                ArtCatalog art = BuildArtCatalog();
                AssetDatabase.SaveAssets();
                if (!AssetDatabase.IsValidFolder(ScenesDir)) AssetDatabase.CreateFolder(Root, "Scenes");

                var list = new List<EditorBuildSettingsScene>();
                foreach (string name in SceneNames.All)
                {
                    string path = ScenesDir + "/" + name + ".unity";
                    BuildScene(name, path, panel, bundle, art);
                    list.Add(new EditorBuildSettingsScene(path, true));
                }
                EditorBuildSettings.scenes = list.ToArray();
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(ScenesDir + "/" + SceneNames.Boot + ".unity");
                Debug.Log("[PD] 장면 " + list.Count + "개를 만들었다 (" + string.Join(", ", SceneNames.All) + "). 표 " + bundle.Count + "개, 캐릭터 그림 " + art.CharacterCount + "개, 사제 배경 " + art.PinballBgCount + "컷. Boot 장면을 열었다. 플레이를 누르면 인트로부터 돈다.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("PD/Build Scenes", "장면을 만들지 못했다: " + e.Message, "확인");
            }
        }

        static PanelSettings BuildPanelSettings()
        {
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null) throw new InvalidOperationException("테마가 없다: " + ThemePath + " (git pull 뒤 유니티가 가져왔는지 본다)");
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                // 파일은 있는데 PanelSettings로 읽히지 않으면 (유니티 6.3에서 다른 판의 파일) 지우고 새로 만든다
                if (AssetDatabase.LoadMainAssetAtPath(PanelPath) != null || System.IO.File.Exists(PanelPath))
                {
                    Debug.Log("[PD] PanelSettings를 읽지 못해 새로 만든다: " + PanelPath + " (원래 형식: " + AssetDatabase.GetMainAssetTypeAtPath(PanelPath) + ")");
                    AssetDatabase.DeleteAsset(PanelPath);
                }
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = FrameSize;
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
            return panel;
        }

        static TableBundleAsset BuildTableBundle()
        {
            var manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);
            if (manifest == null) throw new InvalidOperationException("표 목록이 없다: " + ManifestPath);
            var remote = AssetDatabase.LoadAssetAtPath<TextAsset>(RemotePath);
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:TextAsset", new[] { DataDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                // Data 바로 아래의 .json만 (표 이름 = 파일 이름)
                if (p.EndsWith(".json", StringComparison.Ordinal) && p.LastIndexOf('/') == DataDir.Length) paths.Add(p);
            }
            paths.Sort(StringComparer.Ordinal);
            var tables = new List<TextAsset>();
            foreach (string p in paths) tables.Add(AssetDatabase.LoadAssetAtPath<TextAsset>(p));
            var bundle = AssetDatabase.LoadAssetAtPath<TableBundleAsset>(BundlePath);
            if (bundle == null)
            {
                bundle = ScriptableObject.CreateInstance<TableBundleAsset>();
                AssetDatabase.CreateAsset(bundle, BundlePath);
            }
            bundle.Set(manifest, remote, tables);
            EditorUtility.SetDirty(bundle);
            bundle.ToBundle();                       // 목록과 표가 어긋나면 여기서 멈춘다
            return bundle;
        }

        static List<Texture2D> Textures(string dir)
        {
            var list = new List<Texture2D>();
            if (!AssetDatabase.IsValidFolder(dir)) return list;
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                // 이 폴더 바로 아래의 그림만 (FindAssets는 아래 폴더까지 찾는다: Art/Characters/<id>/의 전투 시트 84장이 로비 장면에 딸려 들어가지 않게)
                if (p.LastIndexOf('/') == dir.Length) paths.Add(p);
            }
            paths.Sort(StringComparer.Ordinal);
            foreach (string p in paths)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (t != null) list.Add(t);
            }
            return list;
        }

        static ArtCatalog BuildArtCatalog()
        {
            List<Texture2D> chars = Textures(CharArtDir);
            List<Texture2D> bg = Textures(PinballBgDir);
            var art = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<ArtCatalog>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }
            art.Set(chars, bg);
            EditorUtility.SetDirty(art);
            return art;
        }

        static void BuildScene(string name, string path, PanelSettings panel, TableBundleAsset bundle, ArtCatalog art)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera");
            cam.tag = "MainCamera";
            cam.transform.position = new Vector3(0f, 0f, -10f);
            Camera c = cam.AddComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = 5f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Bg;
            cam.AddComponent<AudioListener>();

            var ui = new GameObject("UI");
            var doc = ui.AddComponent<UIDocument>();
            // 새 장면을 열 때 쓰지 않는 에셋이 내려가 panel 참조가 null이 된다 (유니티 6.3) → 장면마다 다시 읽는다
            if (panel == null) panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            doc.panelSettings = panel;
            // 유니티 6.3: 편집 모드에서 속성 대입만으로는 장면에 저장되지 않아 (m_PanelSettings: 0) 직렬화 칸에도 직접 넣는다
            var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = panel;
            so.ApplyModifiedPropertiesWithoutUndo();
            // 그림 목록과 표 묶음도 새 장면을 열 때 내려가면 다시 읽는다 (패널과 같은 까닭)
            if (art == null) art = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtPath);
            if (bundle == null) bundle = AssetDatabase.LoadAssetAtPath<TableBundleAsset>(BundlePath);
            if (name == SceneNames.Boot)
            {
                BootScreen boot = ui.AddComponent<BootScreen>();
                boot.SetTables(bundle);
                boot.SetArt(art);
            }
            else if (name == SceneNames.Lobby) ui.AddComponent<LobbyScreen>().SetArt(art);
            else if (name == SceneNames.Dungeon) ui.AddComponent<DungeonScreen>().SetArt(art);   // 전투 그림을 못 불러오면 대신할 로비의 그림 (폰 고칠 것 1)
            else if (name == SceneNames.Pinball) ui.AddComponent<PinballScreen>().SetArt(art);   // 판의 사제 배경 (U4-e)
            else throw new InvalidOperationException("모르는 장면: " + name);

            if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("장면을 저장하지 못했다: " + path);
        }
    }
}
