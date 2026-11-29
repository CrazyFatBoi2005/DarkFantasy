using System;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    internal enum CastleSurface
    {
        Ashlar,
        Vault,
        Flagstone,
        HallPaving,
        Timber,
        Bedrock,
        Moat,
        Lake
    }

    internal static class CastleSurfaceMaterials
    {
        internal static Material Load(CastleSurface surface)
        {
            string path = $"Assets/Game/Art/Hub/CastleSurfaces/{surface}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            return material != null ? material : throw new InvalidOperationException($"Missing castle material at {path}.");
        }
    }
}
