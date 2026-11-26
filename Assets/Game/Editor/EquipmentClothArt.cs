using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class EquipmentClothArt
    {
        private const string Path = "Assets/Game/Art/UI/AshenEquipment/Resources/UI/Cloth/Backing.png";
        private const string FontPath = "Assets/Game/Art/Fonts/Resources/Fonts/PTSerif-Equipment.ttf";
        private const string Characters = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 × .,:;!?+−-—–·/()[]<>«»%#…‹›•\"'_=&@*\\{}|~^$";
        static EquipmentClothArt() => EditorApplication.delayCall += Ensure;
        [MenuItem("Dark Fantasy/UI/Import Cloth Backing")]
        public static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (AssetImporter.GetAtPath(FontPath) is TrueTypeFontImporter font &&
                (font.fontTextureCase != FontTextureCase.CustomSet || font.fontSize != 48 || font.customCharacters != Characters))
            {
                font.fontTextureCase = FontTextureCase.CustomSet; font.fontSize = 48; font.customCharacters = Characters;
                font.SaveAndReimport();
                Debug.Log("[DarkFantasy] Imported 1 stable equipment serif atlas.");
            }
            if (!(AssetImporter.GetAtPath(Path) is TextureImporter importer)) return;
            var border = new Vector4(120, 180, 120, 180);
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border
                && importer.alphaIsTransparency && !importer.mipmapEnabled && importer.filterMode == FilterMode.Point
                && importer.maxTextureSize == 512 && importer.textureCompression == TextureImporterCompression.Uncompressed) return;
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100; importer.spriteBorder = border;
            importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Point;
            importer.maxTextureSize = 512; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            Debug.Log("[DarkFantasy] Imported 1 transparent PSX equipment cloth backing.");
        }
    }
}
