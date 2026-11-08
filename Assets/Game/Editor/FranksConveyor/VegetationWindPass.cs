using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DarkFantasy.FranksConveyor;

namespace DarkFantasy.EditorTools
{
    public static class VegetationWindPass
    {
        const string Folder = "Assets/Game/Art/VegetationWind";
        public static VegetationWindController EnsureController(UnityEngine.SceneManagement.Scene scene)
        {
            var existing=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<VegetationWindController>(true)).FirstOrDefault();
            if(existing){if(!existing.enabled)existing.enabled=true;existing.Apply();return existing;}
            var root=new GameObject("FranksConveyor | Wind");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            Undo.RegisterCreatedObjectUndo(root,"Shared vegetation wind");
            var controller=Undo.AddComponent<VegetationWindController>(root);controller.Apply();EditorUtility.SetDirty(controller);return controller;
        }

        /// <summary>Call after environment generation. Only named Pine/Bush/Grass plants inside this scope.</summary>
        public static int Apply(Transform scope)
        {
            if (!scope) throw new ArgumentNullException(nameof(scope));
            var shader = Shader.Find("DarkFantasy/Vegetation Wind Lit");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Wind shader must import successfully first.");
            EnsureController(scope.gameObject.scene);
            var converted = new HashSet<Transform>();
            var materials = new Dictionary<Material, Material>();
            foreach (var t in scope.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name.ToLowerInvariant();
                if (!(name.Contains("pine_") || name.Contains("bush_") || name.Contains("grass_"))) continue;
                if (converted.Any(p => t.IsChildOf(p))) continue;
                var renderers = t.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length == 0) continue;
                // Reject unsupported materials rather than silently changing their appearance.
                if (renderers.Any(r => r.sharedMaterials.Any(m => m && m.shader != shader && m.shader.name != "Universal Render Pipeline/Lit")))
                { Debug.LogWarning("Wind skipped unsupported material on " + t.name); continue; }
                var existing = t.GetComponent<VegetationWind>();
                if (existing) existing.enabled = false; // restore unexpanded bounds before recomputing
                Bounds bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                foreach (var r in renderers)
                {
                    var array = r.sharedMaterials;
                    for (int i = 0; i < array.Length; ++i)
                    {
                        var source = array[i]; if (!source || source.shader == shader) continue;
                        if (!materials.TryGetValue(source, out var copy))
                        {
                            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
                            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Wind requires persisted source material: " + source.name);
                            string path = Folder + "/Wind_" + guid + ".mat";
                            copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                            if (!copy) { copy = new Material(source); AssetDatabase.CreateAsset(copy, path); }
                            else copy.CopyPropertiesFromMaterial(source);
                            copy.shader = shader; copy.name = source.name + " wind";
                            copy.SetShaderPassEnabled("MotionVectors", false);
                            EditorUtility.SetDirty(copy); materials.Add(source, copy);
                        }
                        array[i] = copy;
                    }
                    r.sharedMaterials = array;
                    // Static batching bakes object matrices and invalidates object-space wind conversion.
                    var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                }
                var wind = existing ? existing : t.gameObject.AddComponent<VegetationWind>();
                float h = bounds.size.y;
                bool tree=name.Contains("pine_");bool grass=name.Contains("grass_");
                float bend=tree?Mathf.Clamp(h*.19f,.6f,3.5f):grass?h*.35f:h*.23f;
                float lean=tree?h*.045f:grass?h*.10f:h*.065f;
                float flutter=tree?Mathf.Clamp(h*.012f,.035f,.18f):grass?h*.045f:h*.035f;
                wind.Configure(renderers,bounds,bend,flutter,lean,tree?1.65f:grass?1.5f:1.9f,tree?3.8f:grass?5.5f:4.3f);
                wind.enabled = true; EditorUtility.SetDirty(wind); converted.Add(t);
            }
            // Preserve bird motion; remove only reeds now animated by GPU from legacy transform sway.
            foreach (var old in scope.GetComponentsInChildren<FarmAmbientMotion>(true))
            {
                var serialized = new SerializedObject(old); var reeds = serialized.FindProperty("reeds");
                for (int i = reeds.arraySize - 1; i >= 0; --i)
                {
                    var t = reeds.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                    if (!t || !converted.Any(p => t == p || t.IsChildOf(p))) continue;
                    reeds.GetArrayElementAtIndex(i).objectReferenceValue = null; reeds.DeleteArrayElementAtIndex(i);
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets(); return converted.Count;
        }
    }
}
