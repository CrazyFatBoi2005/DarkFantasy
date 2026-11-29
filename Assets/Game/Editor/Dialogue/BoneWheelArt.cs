using System;
using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class BoneWheelArt
    {
        private const string Library = "Assets/Game/Resources/UI/Library/";
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32[] AnswerColors =
        {
            new Color32(201, 163, 111, 255), new Color32(123, 196, 198, 255),
            new Color32(180, 150, 222, 255), new Color32(229, 136, 130, 255),
            new Color32(170, 189, 120, 255), new Color32(131, 166, 223, 255)
        };

        [MenuItem("Dark Fantasy/UI/Update Bone Seal Wheel")]
        public static void Build()
        {
            var track = LoadSprite("BoneWheelTrack", 256, TrackPixel);
            var arc = LoadSprite("BoneWheelArc", 256, ArcPixel);
            var seal = LoadSprite("BoneWheelSeal", 64, SealPixel);
            var spark = LoadSprite("BoneWheelSpark", 48, SparkPixel);
            UpdateSeal(seal);
            Edit("Dialogue/WheelSector", root => root.GetComponent<Image>().sprite = arc);
            Edit("Dialogue/WheelDisc", root =>
            {
                var style = new SerializedObject(root.GetComponent<UiWheelStyle>());
                var colors = style.FindProperty("colors");
                colors.arraySize = AnswerColors.Length;
                for (int i = 0; i < AnswerColors.Length; i++)
                    colors.GetArrayElementAtIndex(i).colorValue = AnswerColors[i];
                style.ApplyModifiedPropertiesWithoutUndo();

                var disc = root.transform.Find("Disc");
                var rim = UiPrefabLibrary.Require<Image>(disc, "Rim");
                rim.sprite = track;
                rim.color = Color.white;
                var pointer = UiPrefabLibrary.Require<Image>(root.transform, "Pointer");
                pointer.sprite = spark;
                pointer.color = Color.white;
                pointer.rectTransform.localRotation = Quaternion.identity;
                Center(pointer.rectTransform, 56f);
                pointer.rectTransform.anchorMin = pointer.rectTransform.anchorMax = new Vector2(.5f, .99f);

                for (int i = 0; i < 12; i++)
                {
                    var label = UiPrefabLibrary.Require<Text>(disc, "Label " + i);
                    label.rectTransform.sizeDelta = new Vector2(44, 22);
                    var token = FindOrAdd(disc, "Seal " + i);
                    Center(token, 44f);
                }
                var result = FindOrAdd(root.transform, "Result seal");
                Center(result, 96f);
                pointer.rectTransform.SetAsLastSibling();
                result.gameObject.SetActive(false);
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Bound four point-filtered sprites and the common bone seal to the shared wheel.");
        }

        private static RectTransform FindOrAdd(Transform parent, string name)
        {
            if (parent.Find(name) is RectTransform existing) return existing;
            var rect = UiPrefabLibrary.Instantiate("Dialogue/WheelSeal", parent);
            rect.name = name;
            return rect;
        }

        private static void UpdateSeal(Sprite sprite)
        {
            string path = Library + "Dialogue/WheelSeal.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                var root = UiPrefabLibrary.Instantiate("Icon", null);
                root.name = "WheelSeal";
                var number = UiPrefabLibrary.Instantiate("Text/Body26", root);
                number.name = "Number";
                UiLayout.Stretch(number);
                var label = number.GetComponent<Text>();
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 25;
                label.color = MenuUi.Background;
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
                Object.DestroyImmediate(root.gameObject);
            }
            Edit("Dialogue/WheelSeal", root =>
            {
                var image = root.GetComponent<Image>();
                image.sprite = sprite;
                image.color = Color.white;
                image.preserveAspect = true;
            });
        }

        private static void Center(RectTransform rect, float size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * size;
        }

        private static void Edit(string resource, Action<GameObject> change)
        {
            string path = Library + resource + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                change(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Sprite LoadSprite(string name, int side, Func<float, float, Color32> pixel)
        {
            string path = Library + "Art/" + name + ".png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
                var pixels = new Color32[side * side];
                for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                    pixels[y * side + x] = pixel((2f * x + 1) / side - 1, (2f * y + 1) / side - 1);
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.filterMode != FilterMode.Point
                || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color32 TrackPixel(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > .982f) return Clear;
            if (Mathf.Abs(r - .96f) < .007f) return new Color32(134, 121, 108, 210);
            if (Mathf.Abs(r - .665f) < .004f || Mathf.Abs(r - .766f) < .005f)
                return new Color32(89, 77, 80, 180);
            float diamond = Mathf.Abs(x) + Mathf.Abs(y);
            if (Mathf.Abs(diamond - .115f) < .009f || Mathf.Abs(r - .174f) < .005f)
                return new Color32(129, 108, 90, 205);
            float noise = Grain(x, y);
            return new Color32((byte)(25 + 7 * noise), (byte)(23 + 6 * noise), (byte)(29 + 6 * noise), 237);
        }

        private static Color32 ArcPixel(float x, float y)
        {
            float radius = Mathf.Sqrt(x * x + y * y);
            if (radius < .806f || radius > .934f) return Clear;
            float angle = Mathf.Atan2(y, x) / (Mathf.PI * 2f);
            float seam = Mathf.Repeat(angle * 57 + radius * .61f, 1f);
            float brightness = .79f + Grain(x, y) * .16f;
            if (seam < .045f) brightness *= .53f;
            if (radius > .92f) brightness = 1f;
            if (radius < .822f) brightness *= .66f;
            byte ink = (byte)(brightness * 255f);
            return new Color32(ink, ink, ink, 255);
        }

        private static Color32 SealPixel(float x, float y)
        {
            float side = Mathf.Max(Mathf.Abs(x + y * .105f) * .98f, Mathf.Abs(y) * .95f);
            float bevel = Mathf.Abs(x) * .55f + Mathf.Abs(y) * .63f;
            if (side > .86f || bevel > .96f) return Clear;
            if (side > .80f || bevel > .90f) return new Color32(86, 65, 53, 255);
            if (y < -.69f) return new Color32(135, 105, 80, 255);
            float lit = Mathf.Clamp01(.54f + .29f * y - .13f * x + Grain(x, y) * .22f);
            if (side > .765f || bevel > .862f) lit += .19f;
            bool fracture = x < -.50f && y < -.35f && Mathf.Abs(y + x * 1.06f + 1.18f) < .023f;
            if (fracture) lit *= .51f;
            return Color32.Lerp(new Color32(107, 77, 60, 255), new Color32(245, 221, 179, 255), lit);
        }

        private static Color32 SparkPixel(float x, float y)
        {
            float shard = Mathf.Abs(x) + Mathf.Abs(y) * .65f;
            if (shard < .16f) return new Color32(255, 243, 210, 255);
            if (shard < .27f) return new Color32(249, 203, 141, 255);
            float glow = Mathf.Clamp01(1f - new Vector2(x, y).magnitude);
            return new Color32(242, 180, 111, (byte)(glow * glow * 121));
        }

        private static float Grain(float x, float y)
            => Mathf.Repeat(Mathf.Sin(x * 1077.39f + y * 209.63f) * 4375.37f, 1f);
    }
}
