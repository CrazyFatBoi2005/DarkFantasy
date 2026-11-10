using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>Creates only local curtain assets. Does not alter scene, camera, or global rendering.</summary>
    public static class PortalCurtainBuilder
    {
        public const string MaterialPath = "Assets/Game/Art/PortalArrival/VFX/PortalCurtainR3.mat";
        public const string ShaderName = "DarkFantasy/Portal Dense Curtain R3";

        // Assign to a UV0 0..1 Quad in local XY, centred at half opening height.
        // Dimensions describe the clear aperture; no collider is needed for this visual.
        public static Material BuildMaterial(float clearWidth = 4.8f, float height = 5.55f, float springHeight = 3.15f)
        {
            if (clearWidth <= 0 || height <= 0 || springHeight < 0 || springHeight >= height)
                throw new ArgumentOutOfRangeException(nameof(clearWidth), "Positive aperture and spring below crown required.");
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("Import PortalCurtainR3.shader before building its material.");
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            AssetDatabase.Refresh();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "PortalCurtainR3" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.SetFloat("_Width", clearWidth);
            material.SetFloat("_Height", height);
            material.SetFloat("_SpringHeight", springHeight);
            material.SetFloat("_PreviewTime", -1);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
