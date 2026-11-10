using System;
using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class EquipmentArtBuilder
    {
        private const string Art = "Assets/Game/Art/UI/AshenEquipment/";
        private const string Prefab = Art + "EquipmentArtPreview.prefab";
        [MenuItem("Dark Fantasy/UI/Equipment Art/Build Assets and Prefab")]
        public static void Build()
        {
            string[] files = Directory.GetFiles(Art, "*.png");
            foreach (string file in files)
            {
                string path = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.spritePixelsPerUnit = 100;
                importer.wrapMode = TextureWrapMode.Clamp;
                string name = Path.GetFileNameWithoutExtension(file);
                int border = name == "panel" || name.StartsWith("slot-") ? 8 : name == "keycap" ? 6 : 0;
                importer.spriteBorder = new Vector4(border, border, border, border);
                importer.SaveAndReimport();
            }
            var go = new GameObject("Equipment Art Preview");
            // Keep disabled while wiring references; OnEnable must not observe an incomplete asset.
            go.SetActive(false);
            try
            {
                var view = go.AddComponent<EquipmentArtView>();
                var data = new SerializedObject(view);
                data.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(
                    "Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf");
                foreach (var entry in new[] { new[] { "panel", "panel" }, new[] { "slot", "slot-idle" },
                    new[] { "selectedSlot", "slot-selected" }, new[] { "lantern", "lantern-icon" } })
                    data.FindProperty(entry[0]).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Art + entry[1] + ".png");
                data.ApplyModifiedPropertiesWithoutUndo();
                go.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(go, Prefab);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            BuildCommonPanel();
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Equipment artwork: imported " + files.Length + " sprites and built 1 preview prefab.");
        }
        private static void BuildCommonPanel()
        {
            var root = new GameObject("Ashen Panel", typeof(RectTransform));
            root.SetActive(false);
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(238,330);
                var frame = new GameObject("Frame", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                frame.transform.SetParent(root.transform,false);
                var fr = (RectTransform)frame.transform;
                fr.sizeDelta = rect.sizeDelta;
                fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(.5f,1f);
                fr.anchoredPosition = Vector2.zero;
                var image = frame.GetComponent<UnityEngine.UI.Image>();
                image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "panel.png");
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.raycastTarget = false;
                var body = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
                body.transform.SetParent(root.transform,false);
                var br = (RectTransform)body.transform;
                br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
                br.offsetMin = br.offsetMax = Vector2.zero;
                var reveal = root.AddComponent<PixelPanelReveal>();
                var data = new SerializedObject(reveal);
                data.FindProperty("background").objectReferenceValue = fr;
                data.FindProperty("content").objectReferenceValue = body.GetComponent<CanvasGroup>();
                data.ApplyModifiedPropertiesWithoutUndo();
                root.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(root, Art + "AshenPanel.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        [MenuItem("Dark Fantasy/UI/Equipment Art/Add Preview to Current Scene")]
        public static void AddPreview()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EquipmentArtView>() != null) return;
            Build();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            Undo.RegisterCreatedObjectUndo(go, "Add equipment artwork preview");
            Selection.activeGameObject = go;
            Debug.Log("[DarkFantasy] Added 1 artwork preview. Enter Play Mode to view; scene not saved automatically.");
        }
        public static void BuildAndVerify()
        {
            Build();
            int count = 0;
            foreach (var file in Directory.GetFiles(Art, "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                if (importer.filterMode != FilterMode.Point || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)
                    throw new Exception("Invalid pixel art import: " + file);
                if (AssetDatabase.LoadAssetAtPath<Sprite>(file.Replace('\\', '/')) == null)
                    throw new Exception("Missing sprite: " + file);
                count++;
            }
            if (count < 10 || AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) == null)
                throw new Exception("Incomplete artwork output");
            Directory.CreateDirectory("output/equipment-art");
            File.WriteAllText("output/equipment-art/import-validation.txt", "PASS: " + count + " sprites, Point, no mipmaps, uncompressed; prefab exists. Runtime visual review pending.");
            Debug.Log("[DarkFantasy] Equipment artwork import verification PASS.");
        }
    }
}
