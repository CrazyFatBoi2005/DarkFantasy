using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Wardrobe
{
    /// <summary>
    /// Reuses the base skeleton without cloning bones or rewriting mesh bindposes. The garment
    /// must be authored against the same rest skeleton and coordinate system as the target.
    /// Bone names describe the order in sharedMesh.bindposes, not an alphabetic order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkinnedWardrobeBinding : MonoBehaviour
    {
        public SkinnedMeshRenderer Renderer;
        public string[] BoneNames = Array.Empty<string>();
        public string RootBoneName;

        public bool Bind(Transform modelRoot, out string error)
        {
            return Bind(modelRoot, null, out error);
        }

        internal bool Bind(Transform modelRoot, ICollection<Transform> excludedRoots, out string error)
        {
            error = string.Empty;
            var renderer = Renderer != null ? Renderer : GetComponent<SkinnedMeshRenderer>();
            if (modelRoot == null) return Fail("A model root is required.", out error);
            if (renderer == null || renderer.transform != transform)
                return Fail("A binding must describe the SkinnedMeshRenderer on its own object.", out error);
            Mesh mesh = renderer.sharedMesh;
            if (mesh == null) return Fail("The garment renderer has no mesh.", out error);
            Matrix4x4[] bindposes = mesh.bindposes;
            if (BoneNames == null || BoneNames.Length == 0 || BoneNames.Length != bindposes.Length)
                return Fail("Garment bone names must match the mesh bindpose count.", out error);
            if (!mesh.HasVertexAttribute(VertexAttribute.BlendWeight) || !mesh.HasVertexAttribute(VertexAttribute.BlendIndices))
                return Fail("The garment mesh has no skin weights.", out error);
            for (int i = 0; i < bindposes.Length; i++)
                for (int j = 0; j < 16; j++)
                    if (!Finite(bindposes[i][j])) return Fail("The garment has a non-finite bindpose.", out error);
            if (mesh.isReadable)
            {
                BoneWeight[] weights = mesh.boneWeights;
                if (weights.Length != mesh.vertexCount)
                    return Fail("Garment skin weights must cover every vertex.", out error);
                foreach (BoneWeight w in weights)
                {
                    if (!ValidWeight(w.boneIndex0, w.weight0) || !ValidWeight(w.boneIndex1, w.weight1)
                        || !ValidWeight(w.boneIndex2, w.weight2) || !ValidWeight(w.boneIndex3, w.weight3))
                        return Fail("The garment contains invalid skin weights or bone indices.", out error);
                    float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                    if (!Finite(total) || Mathf.Abs(total - 1f) > .01f)
                        return Fail("Garment vertex weights must sum to one.", out error);
                }
            }
            if (string.IsNullOrWhiteSpace(RootBoneName)) return Fail("The garment needs a root bone name.", out error);

            // Prefer actual base skin bones to incidental mesh objects with names such as Head.
            var skinBones = new HashSet<Transform>();
            foreach (var skin in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (Excluded(skin.transform, excludedRoots)) continue;
                foreach (Transform bone in skin.bones)
                    if (bone != null && bone.IsChildOf(modelRoot) && !Excluded(bone, excludedRoots)) skinBones.Add(bone);
                if (skin.rootBone != null && skin.rootBone.IsChildOf(modelRoot) && !Excluded(skin.rootBone, excludedRoots))
                    skinBones.Add(skin.rootBone);
            }
            Transform[] all = modelRoot.GetComponentsInChildren<Transform>(true);
            var result = new Transform[BoneNames.Length];
            var usedNames = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < BoneNames.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(BoneNames[i]) || !usedNames.Add(BoneNames[i]))
                    return Fail("Garment bone names must be nonempty and unique.", out error);
                if (!Resolve(BoneNames[i], skinBones, all, excludedRoots, out result[i], out error)) return false;
            }
            if (!Resolve(RootBoneName, skinBones, all, excludedRoots, out Transform rootBone, out error)) return false;
            renderer.bones = result;
            renderer.rootBone = rootBone;
            Renderer = renderer;
            return true;
        }

        private bool ValidWeight(int index, float weight)
        {
            return Finite(weight) && weight >= 0f && (weight == 0f || (index >= 0 && index < BoneNames.Length));
        }

        private bool Resolve(string name, IEnumerable<Transform> skinBones, Transform[] all,
            ICollection<Transform> excludedRoots, out Transform result, out string error)
        {
            result = null;
            error = string.Empty;
            foreach (Transform bone in skinBones)
            {
                if (!string.Equals(bone.name, name, StringComparison.Ordinal)) continue;
                if (result != null && result != bone) return Fail($"Model has duplicate required bone '{name}'.", out error);
                result = bone;
            }
            if (result != null) return true;
            foreach (Transform node in all)
            {
                if (Excluded(node, excludedRoots) || !string.Equals(node.name, name, StringComparison.Ordinal)) continue;
                if (result != null) return Fail($"Model has duplicate required bone '{name}'.", out error);
                result = node;
            }
            return result != null || Fail($"Model has no bone '{name}'.", out error);
        }

        private bool Excluded(Transform node, ICollection<Transform> excludedRoots)
        {
            if (node == transform || node.IsChildOf(transform)) return true;
            if (node.GetComponentInParent<WardrobeInstance>(true) != null) return true;
            if (excludedRoots != null)
                foreach (Transform root in excludedRoots)
                    if (root != null && node.IsChildOf(root)) return true;
            return false;
        }

        private static bool Fail(string message, out string error) { error = message; return false; }
        private static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
    }
}
