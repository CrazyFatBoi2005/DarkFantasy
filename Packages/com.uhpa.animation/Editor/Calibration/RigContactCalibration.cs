using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UnityEngine;

namespace UHPA.Editor.Calibration
{
    [Serializable]
    public sealed class RigGeometryCalibrationReport
    {
        public bool Success;
        public string HeadSource;
        public List<string> Diagnostics = new List<string>();
        public List<BoneDefinition> Bones = new List<BoneDefinition>();
    }
    public static class RigContactCalibration
    {
        public static RigGeometryCalibrationReport Calibrate(RigBinding rig)
        {
            var report = new RigGeometryCalibrationReport();
            var headPoints = new List<Vector3>();
            var allPoints = new List<Vector3>();
            var footPoints = new Dictionary<BoneRole, List<Vector3>>
            {
                { BoneRole.LeftFoot, new List<Vector3>() }, { BoneRole.RightFoot, new List<Vector3>() }
            };
            var head = rig[BoneRole.Head];
            var neck = rig[BoneRole.Neck] != null ? rig[BoneRole.Neck] : rig[BoneRole.Spine];
            var up = (head.position - neck.position).normalized;
            bool regionEstimate = false;
            var baked = new Mesh();
            try
            {
                foreach (var skin in rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null)
                        continue;
                    baked.Clear();
                    skin.BakeMesh(baked, true);
                    var vertices = baked.vertices;
                    var weights = skin.sharedMesh.isReadable ? skin.sharedMesh.boneWeights : Array.Empty<BoneWeight>();
                    var headIndices = skin.bones.Select(b => b != null && (b == head || b.IsChildOf(head))).ToArray();
                    var footIndices = footPoints.Keys.ToDictionary(role => role, role => skin.bones.Select(b => b != null && (b == rig[role] || b.IsChildOf(rig[role]))).ToArray());
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var point = skin.transform.TransformPoint(vertices[i]);
                        allPoints.Add(point);
                        if (weights.Length == vertices.Length)
                        {
                            if (IncludedWeight(weights[i], headIndices) > .5f)
                                headPoints.Add(point);
                            foreach (var role in footPoints.Keys)
                                if (IncludedWeight(weights[i], footIndices[role]) > .5f)
                                    footPoints[role].Add(point);
                        }
                        else
                        {
                            // Read-only meshes still bake on the CPU. The conservative neck-plane region needs visual review.
                            regionEstimate = true;
                            if (Vector3.Dot(point - neck.position, up) >= 0)
                                headPoints.Add(point);
                        }
                    }
                }
                if (headPoints.Count == 0 || allPoints.Count == 0)
                {
                    report.Diagnostics.Add("No measurable head region. Assign a reviewed collision sphere explicitly.");
                    return report;
                }
                var bounds = new Bounds(headPoints[0], Vector3.zero);
                foreach (var point in headPoints)
                    bounds.Encapsulate(point);
                var center = bounds.center;
                float radius = headPoints.Max(point => Vector3.Distance(center, point));
                float scale = Mathf.Max(head.lossyScale.x, Mathf.Max(head.lossyScale.y, head.lossyScale.z));
                report.HeadSource = regionEstimate ? "baked neck-plane region; manual visual review required" : "baked vertices selected by skin weights";
                var limbAxes = new Dictionary<BoneRole, BoneDefinition>();
                var chains = new[]
                {
                    new[] { BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand },
                    new[] { BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand },
                    new[] { BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot },
                    new[] { BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot }
                };
                foreach (var chain in chains)
                {
                    var upper = rig[chain[0]];
                    var middle = rig[chain[1]];
                    var end = rig[chain[2]];
                    if (upper == null || middle == null || end == null)
                        continue;
                    var direction = end.position - upper.position;
                    var pole = Vector3.ProjectOnPlane(middle.position - upper.position, direction);
                    float length = Vector3.Distance(upper.position, middle.position) + Vector3.Distance(middle.position, end.position);
                    if (pole.magnitude < length * .02f)
                    {
                        bool leg = chain[0] == BoneRole.LeftUpperLeg || chain[0] == BoneRole.RightUpperLeg;
                        var fallback = leg ? rig.Root.forward : rig.Root.right * (chain[0] == BoneRole.LeftUpperArm ? -1 : 1);
                        pole = Vector3.ProjectOnPlane(fallback, direction);
                        if (pole.sqrMagnitude < 1e-8f)
                            pole = Vector3.ProjectOnPlane(rig.Root.up, direction);
                        report.Diagnostics.Add("Nearly straight " + chain[0] + ": geometric bend is ambiguous; fallback must pass probes and visual review.");
                    }
                    pole.Normalize();
                    for (int i = 0; i < 2; i++)
                    {
                        var bone = rig.Definition.Bones.First(b => b.Role == chain[i]);
                        var joint = rig[chain[i]];
                        limbAxes[chain[i]] = bone.WithAxes(joint.InverseTransformDirection(rig[chain[i + 1]].position - joint.position), joint.InverseTransformDirection(pole));
                    }
                }
                foreach (var bone in rig.Definition.Bones)
                {
                    var result = limbAxes.TryGetValue(bone.Role, out var calibratedAxes) ? calibratedAxes : bone.Copy();
                    if (bone.Role == BoneRole.Head)
                        result = result.WithPhysicsSphere(head.InverseTransformPoint(center), radius / scale);
                    if (footPoints.TryGetValue(bone.Role, out var points))
                    {
                        float bottom = points.Count > 0 ? points.Min(p => p.y) : allPoints.Min(p => p.y);
                        result = result.WithSupportOffset(rig[bone.Role].InverseTransformVector(Vector3.down * Mathf.Max(0, rig[bone.Role].position.y - bottom)));
                    }
                    report.Bones.Add(result);
                }
                report.Success = true;
                if (regionEstimate)
                    report.Diagnostics.Add("Mesh weights are unavailable at authoring time; head uses a conservative geometric region, not an assumed tiny sphere.");
                return report;
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }
        private static float IncludedWeight(BoneWeight weights, bool[] included)
        {
            bool Has(int index) => index >= 0 && index < included.Length && included[index];
            return (Has(weights.boneIndex0) ? weights.weight0 : 0) + (Has(weights.boneIndex1) ? weights.weight1 : 0) +
                (Has(weights.boneIndex2) ? weights.weight2 : 0) + (Has(weights.boneIndex3) ? weights.weight3 : 0);
        }
    }
}
