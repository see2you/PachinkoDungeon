using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace PD.SpriteArt
{
    [InitializeOnLoad]
    internal static class CombatSpriteImporter
    {
        private const string Root = "Assets/_Project/Art/";
        private const string GroupName = "Combat Sprites Remote";
        private const string Marker = "PD.CombatSpriteImporter.InitialImport";
        /// <summary>
        /// 전투 그림을 둘 곳 (2026-12-01 현의 폰 확인: 원격 주소(Remote.LoadPath)가 비어 있어 빌드에서 그림을 받지 못했다).
        /// 원격 주소가 정해질 때까지 앱 안(Local)에 넣는다. 원격 카탈로그(BuildRemoteCatalog)는 그대로 켜 둔다.
        /// 원격으로 돌리려면 이 둘을 "Remote.BuildPath", "Remote.LoadPath"로 바꾸고 Import를 다시 누른다 (그룹 이름은 그대로).
        /// </summary>
        internal const string BuildPathVar = "Local.BuildPath", LoadPathVar = "Local.LoadPath";
        static CombatSpriteImporter()
        {
            if (Application.isBatchMode || SessionState.GetBool(Marker, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (AddressableAssetSettingsDefaultObject.Settings?.FindGroup(GroupName) != null) return;
                SessionState.SetBool(Marker, true);
                Import();
            };
        }

        [MenuItem("Pachinko Dungeon/Art/Import Combat Sprites")]
        public static void Import()
        {
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            var group = settings.FindGroup(GroupName) ?? settings.CreateGroup(GroupName, false, false, true,
                null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var schema = group.GetSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, BuildPathVar);
            schema.LoadPath.SetVariableByName(settings, LoadPathVar);
            schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogetherByLabel;
            group.GetSchema<ContentUpdateGroupSchema>().StaticContent = false;
            settings.BuildRemoteCatalog = true;
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var count = 0;
            foreach (var file in Directory.GetFiles(Root + "Characters", "*.json", SearchOption.AllDirectories))
            {
                var path = file.Replace('\\', '/');
                var actor = JObject.Parse(File.ReadAllText(path));
                if (actor["id"] == null) continue;
                count += ImportActor(settings, group, factories, actor, Path.GetDirectoryName(path), "characters");
                Register(settings, group, path, "combat/characters/" + (string)actor["id"] + "/metadata", "combat_characters_" + (string)actor["id"]);
            }
            var monsterPath = Root + "Monsters/monsters.json";
            foreach (var actor in JObject.Parse(File.ReadAllText(monsterPath)).Properties())
                count += ImportActor(settings, group, factories, (JObject)actor.Value, Root + "Monsters", "monsters");
            Register(settings, group, monsterPath, "combat/monsters/metadata", "combat_monsters_metadata");
            EditorUtility.SetDirty(schema);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CombatSpriteImporter] Verified {count} sheets, {count * 8} sprites, remote Addressables group.");
        }

        /// <summary>
        /// 전투 그림의 그룹이 있으면 그 빌드·불러올 곳을 <see cref="BuildPathVar"/>·<see cref="LoadPathVar"/>로 맞춘다 (메뉴 PD/Build Scenes가 부른다).
        /// 그룹의 항목과 원격 카탈로그 설정은 건드리지 않는다. 바꾸었으면 true.
        /// </summary>
        internal static bool EnsureInApp()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var group = settings != null ? settings.FindGroup(GroupName) : null;
            var schema = group != null ? group.GetSchema<BundledAssetGroupSchema>() : null;
            if (schema == null) return false;
            if (schema.BuildPath.GetName(settings) == BuildPathVar && schema.LoadPath.GetName(settings) == LoadPathVar) return false;
            schema.BuildPath.SetVariableByName(settings, BuildPathVar);
            schema.LoadPath.SetVariableByName(settings, LoadPathVar);
            EditorUtility.SetDirty(schema);
            AssetDatabase.SaveAssets();
            Debug.Log("[PD] 전투 그림의 Addressables 그룹 '" + GroupName + "'을 앱 안(" + BuildPathVar + ", " + LoadPathVar + ")으로 옮겼다. 원격 카탈로그는 그대로 켜 둔다. 빌드할 때 Addressables를 다시 굽는다 (PD/Build Android는 스스로 굽는다).");
            return true;
        }

        private static int ImportActor(AddressableAssetSettings settings, AddressableAssetGroup group,
            SpriteDataProviderFactories factories, JObject actor, string folder, string kind)
        {
            var id = (string)actor["id"];
            var count = 0;
            foreach (var anim in ((JObject)actor["anims"]).Properties())
            {
                var info = anim.Value;
                var path = (folder + "/" + (string)info["file"]).Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as TextureImporter ?? throw new IOException(path);
                int w = (int)info["cell_w"], h = (int)info["cell_h"], frames = (int)info["frames"];
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                if (w < 1 || h < 1 || width % w != 0 || height % h != 0 || width / w * (height / h) != frames || frames != 8)
                    throw new InvalidDataException(path + " does not match its JSON grid.");
                var pivot = new Vector2((float)info["pivot_norm"][0], (float)info["pivot_norm"][1]);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = 100;
                var texture = new TextureImporterSettings();
                importer.ReadTextureSettings(texture);
                texture.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(texture);
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = Mathf.NextPowerOfTwo(Mathf.Max(width, height));
                EditorUtility.SetDirty(importer);
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                var old = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
                var slices = new SpriteRect[frames];
                for (int i = 0; i < frames; i++)
                {
                    var name = id + "_" + anim.Name + "_" + (i + 1).ToString("00");
                    slices[i] = new SpriteRect
                    {
                        name = name, spriteID = old.TryGetValue(name, out var guid) ? guid : GUID.Generate(),
                        rect = new Rect(i % (width / w) * w, height - (i / (width / w) + 1) * h, w, h),
                        alignment = SpriteAlignment.Custom, pivot = pivot
                    };
                }
                provider.SetSpriteRects(slices);
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                    .SetNameFileIdPairs(slices.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
                provider.Apply();
                importer.SaveAndReimport();
                var imported = AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Sprite>().ToArray();
                if (imported.Length != frames || imported.Any(s => s.pixelsPerUnit != 100 ||
                    s.rect.width != w || s.rect.height != h ||
                    Vector2.Distance(s.pivot, new Vector2(w * pivot.x, h * pivot.y)) > .1f))
                    throw new InvalidDataException("Unity import verification failed: " + path);
                Register(settings, group, path, $"combat/{kind}/{id}/{anim.Name}", $"combat_{kind}_{id}");
                count++;
            }
            return count;
        }

        private static void Register(AddressableAssetSettings settings, AddressableAssetGroup group,
            string path, string address, string label)
        {
            settings.AddLabel(label, false);
            var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group);
            entry.address = address;
            entry.SetLabel(label, true);
        }
    }
}
