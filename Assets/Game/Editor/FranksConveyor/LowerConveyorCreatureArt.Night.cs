using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerConveyorCreatureArt
    {
        internal static void BakeNightSkins()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                BakeNightSkin(preview, "Cockatrice");
                BakeNightSkin(preview, BlinkDog);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void BakeNightSkin(Scene scene, string species)
        {
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + species + ".prefab");
            if (!original) return; // Place Imported Cargo also operates on partially available art.
            string name = species + "Night";
            var meshSource = Load<GameObject>(Folder + name + ".fbx");
            var replacement = meshSource.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var atlas = ImportAtlas(name);
            var originalMaterial = Load<Material>(Folder + species + ".mat");
            string matPath = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!material)
            {
                material = new Material(originalMaterial);
                AssetDatabase.CreateAsset(material, matPath);
            }
            else material.CopyPropertiesFromMaterial(originalMaterial);
            material.name = name;
            material.SetTexture("_BaseMap", atlas);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", atlas);
            if (species == BlinkDog) material.SetTexture("_EmissionMap", atlas);
            EditorUtility.SetDirty(material);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(original, scene);
            try
            {
                instance.name = name;
                var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                var bones = skin.bones.ToDictionary(bone => bone.name);
                // FBX optimization may choose a different bone index order for the edited skin.
                // Rebind each weight index to the inherited, animated bone by name.
                skin.bones = replacement.bones.Select(bone => bones[bone.name]).ToArray();
                skin.sharedMesh = replacement.sharedMesh;
                skin.sharedMaterials = new[] { material };
                var bounds = skin.localBounds;
                bounds.Encapsulate(replacement.localBounds);
                skin.localBounds = bounds;
                PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                if (species == BlinkDog)
                {
                    var marker = instance.transform.Find("InspectionPoint");
                    marker.localPosition += new Vector3(0, -.094f, -.035f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, Folder + name + ".prefab");
                if (!prefab) throw new InvalidOperationException("Could not save cargo variant " + name);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
