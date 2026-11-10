using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
    public static class MagicalGlyphMeshBuilder
    {
        const string Root = "Assets/Game/Art/WayfindingGlyphsR4";
        [Serializable] sealed class Export { public GlyphData[] glyphs; }
        [Serializable] sealed class GlyphData
        { public string name, character; public float advance, minY, maxY; public Vector3[] vertices, normals; public Vector2[] uv; public int[] front, sides; }
        public static GameObject Build(Transform parent, Material face, Material sides, float width = 3.25f, string text = "Frank's Farm")
        {
            var data = JsonUtility.FromJson<Export>(File.ReadAllText(Root + "/FrankInscriptionMeshes.json"));
            if (data == null || data.glyphs == null || data.glyphs.Length < 90) throw new InvalidOperationException("Incomplete glyph export.");
            if (!AssetDatabase.IsValidFolder(Root + "/Meshes")) AssetDatabase.CreateFolder(Root, "Meshes");
            var library = data.glyphs.Select(g =>
            {
                string path = Root + "/Meshes/Glyph_" + g.name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool created = mesh == null;
                if (created) mesh = new Mesh { name = "Extruded Farm Inscription " + g.character };
                // Re-export must update geometry and layout together while existing prefab references keep their GUID.
                mesh.Clear();
                mesh.indexFormat = g.vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.vertices = g.vertices; mesh.normals = g.normals; mesh.uv = g.uv; mesh.subMeshCount = 2;
                mesh.SetTriangles(g.front, 0); mesh.SetTriangles(g.sides, 1); mesh.RecalculateBounds();
                if (created) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                return new MagicalGlyphLabel.Glyph { character = g.character, mesh = mesh, advance = g.advance, minY = g.minY, maxY = g.maxY };
            }).ToArray();
            var container = new GameObject("Volumetric inscription"); container.transform.SetParent(parent, false);
            container.AddComponent<MagicalGlyphLabel>().Configure(library, face, sides, width, text);
            AssetDatabase.SaveAssets(); return container;
        }
    }
}
