using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class EquipmentCathedralArt
    {
        private const string Root = "Assets/Game/Art/UI/AshenEquipment/Resources/UI/Cathedral/";
        static EquipmentCathedralArt() => EditorApplication.delayCall += Ensure;
        [MenuItem("Dark Fantasy/UI/Import Cathedral Frames")]
        public static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            int changed = 0;
            foreach (string name in new[] { "Slot", "Panel", "Arch", "Outer" })
            {
                if (!(AssetImporter.GetAtPath(Root + name + ".png") is TextureImporter importer)) continue;
                var border = name == "Slot" ? new Vector4(230, 230, 230, 230)
                    : name == "Panel" ? new Vector4(170, 240, 170, 240)
                    : name == "Outer" ? new Vector4(160, 100, 160, 100) : Vector4.zero;
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border
                    && importer.alphaIsTransparency && !importer.mipmapEnabled && importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100; importer.spriteBorder = border;
                importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport(); changed++;
            }
            if (changed > 0) Debug.Log("[DarkFantasy] Cathedral UI: imported " + changed + " transparent decorative frames.");
        }
    }
}
