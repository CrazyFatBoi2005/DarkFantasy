using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string DockFontPath = ConveyorArt + "Departure Mono Dock.asset";
        private const string HudTypeface = "Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf";

        private static TMP_FontAsset DockFont()
        {
            var saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DockFontPath);
            if (saved) return saved;

            // Departure Mono uses a 11.25-point native size. At 45 points each pixel
            // covers four texels, including the single-cell stems and apertures.
            var font = TMP_FontAsset.CreateFontAsset(Load<Font>(HudTypeface), 45, 2,
                GlyphRenderMode.RASTER, 512, 512, AtlasPopulationMode.Dynamic, false);
            var latin = Enumerable.Range(32, 95).Select(code => (char)code);
            var cyrillic = Enumerable.Range(0x410, 64).Select(code => (char)code);
            var signs = string.Concat(latin.Concat(cyrillic)) + "Ёё№←↑→↓↕—–«»‹›·…✧";
            if (!font.TryAddCharacters(signs, out var missing))
                throw new InvalidOperationException("Dock font atlas is missing glyphs: " + missing);

            font.name = "Departure Mono Dock";
            font.atlasTexture.filterMode = FilterMode.Point;
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, DockFontPath);
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssetIfDirty(font);
            return font;
        }

        private static void ApplyDockSignType(Transform bunker, Transform rails, Transform liftCall)
        {
            var font = DockFont();
            var previous = Load<TMP_FontAsset>(ConveyorArt + "ConveyorLabels.asset");
            foreach (var group in new[] { bunker, rails, liftCall })
            {
                foreach (var label in group.GetComponentsInChildren<TMP_Text>())
                {
                    if (label.font != previous) continue;
                    label.font = font;
                    label.fontSharedMaterial = font.material;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(label);
                }
            }

            var entrance = Require(bunker, RootName + "/" + Outfit + "/First turn intake arrow/Intake")
                .GetComponent<TMP_Text>();
            entrance.fontStyle = FontStyles.Normal;
            entrance.fontSize = 2.05f;
            entrance.characterSpacing = 3f;
            entrance.color = new Color32(241, 230, 204, 255);
            entrance.rectTransform.sizeDelta = new Vector2(1.14f, .22f);
            entrance.rectTransform.localPosition = new Vector3(0f, .09f, -.038f);
            entrance.verticalAlignment = VerticalAlignmentOptions.Geometry;
        }
    }
}
