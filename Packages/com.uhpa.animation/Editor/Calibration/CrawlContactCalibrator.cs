using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEngine;

namespace UHPA.Editor.Calibration
{
    public sealed class CrawlContactCalibrationReport
    {
        /// <summary>x/y left/right palm, z/w left/right knee; model-root units.</summary>
        public Vector4 Depths { get; internal set; }
        /// <summary>Kneeling ankle heights (left, right) that keep the rotated foot mesh above the floor.</summary>
        public Vector2 AnkleHeights { get; internal set; }
        public int[] VertexCounts { get; } = new int[4];
        public List<string> Warnings { get; } = new List<string>();
        public bool Success => Depths.x > 0f && Depths.y > 0f && Depths.z > 0f && Depths.w > 0f;
    }

    /// <summary>
    /// Offline bind-pose mesh extents for crawl supports. Palm: wrist to the farthest palm-side
    /// vertex of the hand (and digits) along the palm normal the runtime bakes, so fists and thick
    /// fingers rest on the floor instead of sinking. Knee: knee joint to the farthest front-of-shin
    /// vertex in the upper shin, the side that lies on the floor when kneeling.
    /// </summary>
    public static class CrawlContactCalibrator
    {
        private const float UpperShinFraction = .4f;

        public static CrawlContactCalibrationReport Calibrate(GameObject modelRoot, RigDefinition definition)
        {
            if (modelRoot == null || definition == null)
                throw new ArgumentNullException(modelRoot == null ? nameof(modelRoot) : nameof(definition));
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(modelRoot))
                throw new InvalidOperationException("Crawl contact calibration requires an EditMode model instance.");
            UHPAAuthoring.ApplyReferencePose(modelRoot.transform, definition);
            var report = new CrawlContactCalibrationReport();
            var root = modelRoot.transform;
            var hands = new[] { Resolve(root, definition, BoneRole.LeftHand), Resolve(root, definition, BoneRole.RightHand) };
            var forearms = new[] { Resolve(root, definition, BoneRole.LeftLowerArm), Resolve(root, definition, BoneRole.RightLowerArm) };
            var knees = new[] { Resolve(root, definition, BoneRole.LeftLowerLeg), Resolve(root, definition, BoneRole.RightLowerLeg) };
            var feet = new[] { Resolve(root, definition, BoneRole.LeftFoot), Resolve(root, definition, BoneRole.RightFoot) };
            var thighs = new[] { Resolve(root, definition, BoneRole.LeftUpperLeg), Resolve(root, definition, BoneRole.RightUpperLeg) };
            if (hands.Concat(forearms).Concat(knees).Concat(feet).Concat(thighs).Any(t => t == null))
            {
                report.Warnings.Add("Both arm and leg chains must be mapped.");
                return report;
            }
            var palmNormals = new Vector3[2];
            for (int side = 0; side < 2; side++)
                palmNormals[side] = PalmNormal(root, definition, hands[side], forearms[side], side == 0 ? -1f : 1f);
            float scale = Mathf.Max(Mathf.Abs(root.lossyScale.x), Mathf.Max(Mathf.Abs(root.lossyScale.y), Mathf.Abs(root.lossyScale.z)));
            var depths = new float[4];
            var ankle = new float[2];
            var inverseRoot = Quaternion.Inverse(root.rotation);
            var kneel = Quaternion.Euler(UHPA.Gait.CrawlContact.KneelingFootPitchDegrees, 0f, 0f);
            var baked = new Mesh { name = "UHPA temporary crawl contact capture", hideFlags = HideFlags.HideAndDontSave };
            var vertices = new List<Vector3>();
            var weights = new List<BoneWeight>();
            try
            {
                foreach (var skin in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null) continue;
                    baked.Clear();
                    skin.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    weights.Clear();
                    skin.sharedMesh.GetBoneWeights(weights);
                    if (weights.Count != vertices.Count) { report.Warnings.Add(skin.name + ": missing skin weights; skipped."); continue; }
                    var bones = skin.bones;
                    for (int i = 0; i < vertices.Count; i++)
                    {
                        int dominant = DominantBone(weights[i]);
                        if (dominant < 0 || dominant >= bones.Length || bones[dominant] == null) continue;
                        var bone = bones[dominant];
                        var world = skin.transform.TransformPoint(vertices[i]);
                        if (!Finite(world)) continue;
                        for (int side = 0; side < 2; side++)
                        {
                            if (bone == hands[side] || bone.IsChildOf(hands[side]))
                            {
                                depths[side] = Mathf.Max(depths[side], Vector3.Dot(world - hands[side].position, palmNormals[side]));
                                report.VertexCounts[side]++;
                            }
                            if (bone == feet[side] || bone.IsChildOf(feet[side]))
                            {
                                // Lowest point of the foot rotated into the kneeling pose (root frame).
                                // Only the foot proper: shin vertices weighted to the foot bone sit above
                                // the ankle and would swing below the floor in this rotation.
                                Vector3 local = inverseRoot * (world - feet[side].position);
                                float shinLength = Vector3.Distance(knees[side].position, feet[side].position);
                                if (local.y <= .15f * shinLength)
                                    ankle[side] = Mathf.Max(ankle[side], -(kneel * local).y);
                            }
                            // The knee cap is often weighted to the thigh, the shin to the shin or even
                            // the foot: take any leg vertex inside the upper-shin window around the axis.
                            if (bone == knees[side] || bone == thighs[side] || bone == feet[side] || bone.IsChildOf(feet[side]))
                            {
                                Vector3 shin = feet[side].position - knees[side].position;
                                float length = shin.magnitude;
                                if (length <= 1e-6f) continue;
                                float along = Vector3.Dot(world - knees[side].position, shin / length);
                                if (along < -.1f * length || along > UpperShinFraction * length) continue;
                                // Stay near this leg's axis (excludes the other leg and clothing far off).
                                Vector3 radial = (world - knees[side].position) - shin / length * along;
                                if (radial.magnitude > .4f * length) continue;
                                Vector3 front = Vector3.ProjectOnPlane(root.forward, shin / length).normalized;
                                depths[2 + side] = Mathf.Max(depths[2 + side], Vector3.Dot(world - knees[side].position, front));
                                report.VertexCounts[2 + side]++;
                            }
                        }
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
            for (int i = 0; i < 4; i++)
                if (report.VertexCounts[i] == 0) report.Warnings.Add("No skinned vertices for crawl support " + i + ".");
            // Hands are anatomically mirrored; uneven skin weighting on one side would otherwise sink
            // that palm. Use the larger extent for both.
            float palm = Mathf.Max(depths[0], depths[1]);
            report.Depths = new Vector4(palm, palm, depths[2], depths[3]) / Mathf.Max(scale, 1e-6f);
            report.AnkleHeights = new Vector2(ankle[0], ankle[1]) / Mathf.Max(scale, 1e-6f);
            return report;
        }

        // Same rule the runtime bakes into UHPALimbData.PalmNormalLocal: digit geometry when available,
        // else the A-pose fallback (down, orthogonal to the forearm, facing medially).
        private static Vector3 PalmNormal(Transform root, RigDefinition definition, Transform hand, Transform forearm, float side)
        {
            Vector3 primary = hand.rotation * Vector3.up;
            var mapping = definition.Bones.FirstOrDefault(b => b.Role == (side < 0 ? BoneRole.LeftHand : BoneRole.RightHand));
            if (mapping != null) primary = hand.TransformDirection(mapping.PrimaryAxis);
            if (UHPALimbData.TryPalmGeometry(hand, hand.position - forearm.position, primary, side, out var palm, out _))
                return palm.normalized;
            Vector3 medial = root.rotation * new Vector3(-side, 0, 0);
            Vector3 along = (hand.position - forearm.position).normalized;
            Vector3 down = -root.up;
            Vector3 normal = down - along * Vector3.Dot(down, along);
            if (normal.sqrMagnitude < 1e-6f) normal = medial - along * Vector3.Dot(medial, along);
            normal.Normalize();
            if (Vector3.Dot(normal, medial) < -1e-5f) normal = -normal;
            return normal;
        }

        private static Transform Resolve(Transform root, RigDefinition definition, BoneRole role)
        {
            var bone = definition.Bones.FirstOrDefault(b => b.Role == role);
            return bone == null ? null : bone.Path.Length == 0 ? root : root.Find(bone.Path);
        }

        private static int DominantBone(BoneWeight weight)
        {
            float maximum = weight.weight0;
            int index = weight.boneIndex0;
            if (weight.weight1 > maximum) { maximum = weight.weight1; index = weight.boneIndex1; }
            if (weight.weight2 > maximum) { maximum = weight.weight2; index = weight.boneIndex2; }
            if (weight.weight3 > maximum) { maximum = weight.weight3; index = weight.boneIndex3; }
            return maximum > 0 ? index : -1;
        }

        private static bool Finite(Vector3 p) => !float.IsNaN(p.x) && !float.IsInfinity(p.x)
            && !float.IsNaN(p.y) && !float.IsInfinity(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.z);
    }
}
