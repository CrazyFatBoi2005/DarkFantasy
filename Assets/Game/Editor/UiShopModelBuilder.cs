using System;
using System.IO;
using DarkFantasy.Equipment;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class UiShopModelBuilder
    {
        private const string Folder = "Assets/Game/Art/UI/OrbShopPreview";
        private const string Reference = "design/ui/necromancer-gift-review/offer-meshes.js";

        [MenuItem("Dark Fantasy/UI/Build Approved Orb Model Previews")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before authoring previews.");
            string source = File.ReadAllText(Reference);
            var offers = JArray.Parse(source.Substring(source.IndexOf('['), source.LastIndexOf(']') - source.IndexOf('[') + 1));
            if (offers.Count != 7) throw new InvalidOperationException("Expected the seven approved offer meshes.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var shader = Shader.Find("DarkFantasy/UI/OrbPreview");
            if (!shader) throw new InvalidOperationException("Orb preview shader is missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/OrbPreview.mat");
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, Folder + "/OrbPreview.mat"); }
            else { material.shader = shader; EditorUtility.SetDirty(material); }
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(NetworkEquipmentSetup.CatalogPath);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                for (int index = 0; index < offers.Count; index++)
                {
                    var definition = catalog.Item((ushort)(index + 1));
                    if (!definition) throw new InvalidOperationException("Missing offer definition " + (index + 1));
                    var root = new GameObject(definition.name + " preview"); SceneManager.MoveGameObjectToScene(root, scene);
                    int partIndex = 0;
                    foreach (var part in (JArray)offers[index])
                    {
                        var positions = part["p"].ToObject<float[]>(); var triangles = part["t"].ToObject<int[]>();
                        var tint = part["c"].ToObject<int[]>();
                        var vertices = new Vector3[positions.Length / 3]; var colors = new Color32[vertices.Length];
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            vertices[i] = new Vector3(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]) * .001f;
                            colors[i] = new Color32((byte)tint[0], (byte)tint[1], (byte)tint[2], 255);
                        }
                        var mesh = new Mesh { name = definition.name + " part " + partIndex, indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                        mesh.vertices = vertices; mesh.triangles = triangles; mesh.colors32 = colors; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                        string path = Folder + "/" + definition.name + "-" + partIndex++ + ".asset";
                        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(mesh); }
                        else AssetDatabase.CreateAsset(mesh, path);
                        var piece = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)); piece.transform.SetParent(root.transform, false);
                        piece.GetComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = piece.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                    }
                    var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + definition.name + ".prefab");
                    var serialized = new SerializedObject(definition); serialized.FindProperty("previewModel").objectReferenceValue = prefab;
                    serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(definition); UnityEngine.Object.DestroyImmediate(root);
                }
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Debug.Log("[UI] Saved seven approved browser mesh previews and their catalog references; gameplay data unchanged.");
        }
    }
}
