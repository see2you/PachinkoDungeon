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
            schema.BuildPath.SetVariableByName(settings, "Remote.BuildPath");
            schema.LoadPath.SetVariableByName(settings, "Remote.LoadPath");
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
