using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmHenSetup
    {
        private const string Folder = "Assets/Game/Art/FarmLivestock/Generated/";
        private const string HenPath = Folder + "LivestockPart01.prefab";
        private const string SourceMesh = Folder + "LivestockPart01.asset";
        private const string SkinnedMesh = Folder + "FarmHenSkinned.asset";
        public const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";

        [MenuItem("Dark Fantasy/Franks Conveyor/Rig yard hens")]
        public static void Apply()
        {
            RigPrefab();
            var scene = EditorSceneManager.OpenScene(ScenePath);
            ConfigureYardRoutes(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the hen routes.");
            Debug.Log("[DarkFantasy] Rigged the shared hen and placed three grounded walking and pecking routes.");
        }

        internal static void ConfigureYardRoutes(Scene scene)
        {
            var hens = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<FarmHen>(true))
                .OrderBy(hen => hen.name, StringComparer.Ordinal).ToArray();
            if (hens.Length != 3) throw new InvalidOperationException("Expected all three placed yard hens.");
            var terrain = GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();

            var paths = new[]
            {
                new[] { new Vector2(-20.92f,77.35f), new Vector2(-19.83f,76.68f), new Vector2(-20.25f,75.56f), new Vector2(-21.19f,76.34f) },
                new[] { new Vector2(-23.45f,76.84f), new Vector2(-24.05f,76.14f), new Vector2(-23.96f,75.15f), new Vector2(-23.25f,75.82f) },
                new[] { new Vector2(-25.55f,77.47f), new Vector2(-26.57f,77.66f), new Vector2(-26.20f,76.35f), new Vector2(-25.35f,76.43f) }
            };
            Physics.SyncTransforms();
            for (int i = 0; i < hens.Length; i++)
            {
                var path = paths[i].Select(p => Ground(terrain, p)).ToArray();
                for (int n = 0; n < path.Length; n++)
                    ValidateLeg(terrain, path[n], path[(n + 1) % path.Length], i + 1);
                var hen = hens[i];
                hen.name = $"Hen {i + 1}";
                hen.SetRoute(path, i * 2.17f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(hen);
            }
        }

        internal static void RigPrefab()
        {
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(SourceMesh);
            var root = PrefabUtility.LoadPrefabContents(HenPath);
            try
            {
                var hen = root.GetComponent<FarmHen>();
                if (!hen) hen = root.AddComponent<FarmHen>();
                var torso = Bone(root.transform, "Body", Vector3.up * .21f);
                var neck = Bone(torso, "Neck", FarmHen.ModelForward * .028f + Vector3.up * .016f);
                var left = Bone(root.transform, "Left foot", -FarmHen.ModelRight * .072f);
                var right = Bone(root.transform, "Right foot", FarmHen.ModelRight * .074f + FarmHen.ModelForward * .035f);
                var bones = new[] { torso, neck, left, right };
                hen.SetRig(torso, neck, left, right);

                var existing = root.GetComponent<SkinnedMeshRenderer>();
                Material material;
                if (existing) material = existing.sharedMaterial;
                else
                {
                    var renderer = root.GetComponent<MeshRenderer>();
                    material = renderer.sharedMaterial;
                    Object.DestroyImmediate(renderer);
                    Object.DestroyImmediate(root.GetComponent<MeshFilter>());
                    existing = root.AddComponent<SkinnedMeshRenderer>();
                }
                var skinned = Object.Instantiate(source);
                skinned.name = "Farm hen skin";
                skinned.bindposes = bones.Select(bone => bone.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
                var vertices = skinned.vertices;
                skinned.boneWeights = vertices.Select(Weight).ToArray();
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(SkinnedMesh);
                if (!mesh)
                {
                    mesh = skinned;
                    AssetDatabase.CreateAsset(mesh, SkinnedMesh);
                }
                else
                {
                    EditorUtility.CopySerialized(skinned, mesh);
                    Object.DestroyImmediate(skinned);
                    EditorUtility.SetDirty(mesh);
                }
                existing.sharedMesh = mesh;
                existing.sharedMaterial = material;
                existing.rootBone = root.transform;
                existing.bones = bones;
                existing.localBounds = new Bounds(Vector3.up * .21f, new Vector3(.8f, .65f, .8f));
                if (!PrefabUtility.SaveAsPrefabAsset(root, HenPath))
                    throw new InvalidOperationException("Could not save the rigged hen.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static BoneWeight Weight(Vector3 point)
        {
            float forward = Vector3.Dot(point, FarmHen.ModelForward);
            float sideways = Vector3.Dot(point, FarmHen.ModelRight);
            float leg = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.073f, .124f, point.y));
            float neck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.218f, .332f, point.y))
                * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.016f, .085f, forward));
            var weight = new BoneWeight
            {
                boneIndex0 = 0, weight0 = 1f - leg - neck,
                boneIndex1 = sideways < 0f ? 2 : 3, weight1 = leg,
                boneIndex2 = 1, weight2 = neck
            };
            // Legacy BoneWeight expects descending influences.
            if (weight.weight1 > weight.weight0)
            {
                (weight.weight0, weight.weight1) = (weight.weight1, weight.weight0);
                (weight.boneIndex0, weight.boneIndex1) = (weight.boneIndex1, weight.boneIndex0);
            }
            if (weight.weight2 > weight.weight0)
            {
                (weight.weight2, weight.weight1, weight.weight0) = (weight.weight1, weight.weight0, weight.weight2);
                (weight.boneIndex2, weight.boneIndex1, weight.boneIndex0) = (weight.boneIndex1, weight.boneIndex0, weight.boneIndex2);
            }
            else if (weight.weight2 > weight.weight1)
            {
                (weight.weight2, weight.weight1) = (weight.weight1, weight.weight2);
                (weight.boneIndex2, weight.boneIndex1) = (weight.boneIndex1, weight.boneIndex2);
            }
            return weight;
        }

        private static Transform Bone(Transform parent, string name, Vector3 point)
        {
            var bone = parent.Find(name) ?? new GameObject(name).transform;
            bone.SetParent(parent, false);
            bone.localPosition = point;
            return bone;
        }

        private static Vector3 Ground(Collider terrain, Vector2 p)
        {
            if (!terrain.Raycast(new Ray(new Vector3(p.x, 30f, p.y), Vector3.down), out var hit, 60f))
                throw new InvalidOperationException($"No hen footing at {p}.");
            return hit.point + Vector3.up * .008f;
        }

        private static void ValidateLeg(Collider terrain, Vector3 from, Vector3 to, int index)
        {
            var delta = to - from;
            foreach (var hit in Physics.SphereCastAll(from + Vector3.up * .19f, .14f, delta.normalized, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider != terrain && !hit.collider.GetComponentInParent<FarmSheepActor>())
                    throw new InvalidOperationException($"Hen {index}'s route intersects {hit.collider.name}.");
            if (Mathf.Abs(from.y - to.y) > .08f)
                throw new InvalidOperationException($"Hen {index}'s route crosses uneven ground.");
        }
    }
}
