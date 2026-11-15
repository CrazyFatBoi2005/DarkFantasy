using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Map
{
    // The owner's view uses the real rig's arm triangles; observers and shadows keep the full body.
    internal sealed class MapReadingBodyMask : IDisposable
    {
        private sealed class Entry
        {
            internal SkinnedMeshRenderer Renderer, Shadow;
            internal Mesh Original, Arms;
            internal ShadowCastingMode Casting;
            internal bool Applied;
        }
        private sealed class RigidEntry
        {
            internal MeshRenderer Renderer;
            internal ShadowCastingMode Casting;
            internal bool ForceOff, Applied;
        }
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<RigidEntry> rigidEntries = new List<RigidEntry>();
        internal bool Available => entries.Count > 0;
        internal MapReadingBodyMask(Animator animator)
        {
            var left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (!left || !right) return;
            // Watcher's floating skull and jaw are rigid meshes, outside the skinned body.
            foreach (var renderer in animator.GetComponentsInChildren<MeshRenderer>(true))
                if (!renderer.transform.IsChildOf(left) && !renderer.transform.IsChildOf(right))
                    rigidEntries.Add(new RigidEntry { Renderer = renderer });
            foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var weights = mesh.boneWeights;
                if (weights.Length != mesh.vertexCount) continue;
                var bones = renderer.bones;
                var armBones = new bool[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                    armBones[i] = bones[i] && (bones[i] == left || bones[i].IsChildOf(left) || bones[i] == right || bones[i].IsChildOf(right));
                var armVertices = new bool[weights.Length];
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    float armWeight = Weight(armBones, w.boneIndex0, w.weight0) + Weight(armBones, w.boneIndex1, w.weight1) +
                        Weight(armBones, w.boneIndex2, w.weight2) + Weight(armBones, w.boneIndex3, w.weight3);
                    armVertices[i] = armWeight >= .5f;
                }
                var arms = UnityEngine.Object.Instantiate(mesh);
                arms.name = mesh.name + " (map owner arms)";
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var original = mesh.GetTriangles(submesh);
                    var triangles = new List<int>(original.Length);
                    for (int i = 0; i < original.Length; i += 3)
                        if (armVertices[original[i]] && armVertices[original[i+1]] && armVertices[original[i+2]])
                        { triangles.Add(original[i]); triangles.Add(original[i+1]); triangles.Add(original[i+2]); }
                    arms.SetTriangles(triangles, submesh, false);
                }
                var entry = new Entry { Renderer = renderer, Original = mesh, Arms = arms, Casting = renderer.shadowCastingMode };
                if (entry.Casting != ShadowCastingMode.Off)
                {
                    var shadow = new GameObject("Reading owner full-body shadow");
                    shadow.transform.SetParent(renderer.transform, false);
                    shadow.layer = renderer.gameObject.layer;
                    entry.Shadow = shadow.AddComponent<SkinnedMeshRenderer>();
                    entry.Shadow.sharedMesh = mesh;
                    entry.Shadow.sharedMaterials = renderer.sharedMaterials;
                    entry.Shadow.bones = bones;
                    entry.Shadow.rootBone = renderer.rootBone;
                    entry.Shadow.localBounds = renderer.localBounds;
                    entry.Shadow.renderingLayerMask = renderer.renderingLayerMask;
                    entry.Shadow.forceRenderingOff = renderer.forceRenderingOff;
                    entry.Shadow.updateWhenOffscreen = true;
                    entry.Shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    entry.Shadow.enabled = false;
                }
                entries.Add(entry);
            }
        }
        private static float Weight(bool[] arms, int index, float value)
            => index >= 0 && index < arms.Length && arms[index] ? value : 0f;
        internal void SetEnabled(bool value)
        {
            foreach (var entry in rigidEntries)
            {
                if (!entry.Renderer) continue;
                if (value && !entry.Applied)
                {
                    entry.Casting = entry.Renderer.shadowCastingMode;
                    entry.ForceOff = entry.Renderer.forceRenderingOff;
                    if (entry.Casting == ShadowCastingMode.Off) entry.Renderer.forceRenderingOff = true;
                    else entry.Renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    entry.Applied = true;
                }
                else if (!value && entry.Applied)
                {
                    if (entry.Casting == ShadowCastingMode.Off && entry.Renderer.forceRenderingOff)
                        entry.Renderer.forceRenderingOff = entry.ForceOff;
                    else if (entry.Renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                        entry.Renderer.shadowCastingMode = entry.Casting;
                    entry.Applied = false;
                }
            }
            foreach (var entry in entries)
            {
                if (!entry.Renderer) continue;
                if (value)
                {
                    if (entry.Renderer.sharedMesh != entry.Original && entry.Renderer.sharedMesh != entry.Arms) continue;
                    entry.Renderer.sharedMesh = entry.Arms;
                    entry.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                    if (entry.Shadow)
                    { entry.Shadow.forceRenderingOff = entry.Renderer.forceRenderingOff; entry.Shadow.enabled = entry.Renderer.enabled; }
                    entry.Applied = true;
                }
                else if (entry.Applied)
                {
                    if (entry.Renderer.sharedMesh == entry.Arms) entry.Renderer.sharedMesh = entry.Original;
                    if (entry.Renderer.shadowCastingMode == ShadowCastingMode.Off) entry.Renderer.shadowCastingMode = entry.Casting;
                    if (entry.Shadow) entry.Shadow.enabled = false;
                    entry.Applied = false;
                }
            }
        }
        public void Dispose()
        {
            SetEnabled(false);
            foreach (var entry in entries)
            {
                if (entry.Arms) UnityEngine.Object.Destroy(entry.Arms);
                if (entry.Shadow) UnityEngine.Object.Destroy(entry.Shadow.gameObject);
            }
            entries.Clear();
            rigidEntries.Clear();
        }
    }
}