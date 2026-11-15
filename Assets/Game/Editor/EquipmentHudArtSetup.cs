using System;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Knowledge;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class EquipmentHudArtSetup
    {
        private const string AtlasPath = "Assets/Game/Art/UI/Resources/UI/AshenEquipmentAtlas.png";
        private static readonly string[] Names = { "Hood", "Coat", "Bracers", "Trousers", "Amulet", "Hand", "Torch" };

        [MenuItem("Dark Fantasy/UI/Import Ashen Equipment Art")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Import HUD art in Edit Mode.");
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing equipment atlas.");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            provider.GetDataProvider<ITextureDataProvider>().GetTextureActualWidthAndHeight(out int sourceWidth, out int sourceHeight);
            float width = sourceWidth / 4f, height = sourceHeight / 2f;
            var previous = provider.GetSpriteRects().ToDictionary(region => region.name);
            var regions = new SpriteRect[Names.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                float x = Mathf.Round((i % 4) * width), y = Mathf.Round((1 - i / 4) * height);
                float right = Mathf.Round((i % 4 + 1) * width), top = Mathf.Round((2 - i / 4) * height);
                regions[i] = new SpriteRect
                {
                    name = Names[i], spriteID = previous.TryGetValue(Names[i], out var old) ? old.spriteID : GUID.Generate(),
                    rect = new Rect(x, y, right - x, top - y), alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f
                };
            }
            provider.SetSpriteRects(regions);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                regions.Select(region => new SpriteNameFileIdPair(region.name, region.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(AtlasPath).OfType<Sprite>().ToArray();
            if (sprites.Length != Names.Length) throw new InvalidOperationException("Atlas must contain exactly seven sprites.");
            var torch = sprites.Single(sprite => sprite.name == "Torch");
            var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Torch.asset");
            if (definition == null) throw new InvalidOperationException("Missing existing torch definition.");
            int wired = 0;
            foreach (var path in new[] { "Assets/Game/Prefabs/Item_Torch.prefab", "Assets/Game/Prefabs/NetPlayer.prefab" })
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (var item in root.GetComponentsInChildren<HeldItem>(true))
                    {
                        var identity = item.GetComponent<ItemIdentity>();
                        if (identity == null || new SerializedObject(identity).FindProperty("definition").objectReferenceValue != definition) continue;
                        var presentation = item.GetComponent<ItemInventoryPresentation>();
                        if (presentation == null) { presentation = item.gameObject.AddComponent<ItemInventoryPresentation>(); changed = true; }
                        var serialized = new SerializedObject(presentation);
                        var icon = serialized.FindProperty("inventoryIcon");
                        if (icon.objectReferenceValue != torch)
                        {
                            icon.objectReferenceValue = torch;
                            serialized.ApplyModifiedPropertiesWithoutUndo(); changed = true;
                        }
                        wired++;
                    }
                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            if (wired == 0) throw new InvalidOperationException("No existing torch matched its definition; no guessed item metadata applied.");
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Imported " + sprites.Length + " equipment sprites and wired " + wired + " existing torch presentations. No items spawned.");
        }
    }
}