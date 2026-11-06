using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEngine;

namespace UHPA.Editor.Calibration
{
    public sealed class ArmClearanceCalibrationReport
    {
        public ArmClearanceProfile Left { get; internal set; }
        public ArmClearanceProfile Right { get; internal set; }
        public List<string> Warnings { get; } = new List<string>();
        public bool Success => Left.IsCalibrated && Right.IsCalibrated;
    }

    /// <summary>Offline bind-pose envelope. Never called by runtime spawning.</summary>
    public static class ArmClearanceCalibrator
    {
        private const int BandCount = 8;

        public static ArmClearanceCalibrationReport Calibrate(GameObject modelRoot, RigDefinition definition)
        {
            if (modelRoot == null || definition == null)
                throw new ArgumentNullException(modelRoot == null ? nameof(modelRoot) : nameof(definition));
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(modelRoot))
                throw new InvalidOperationException("Arm calibration requires an EditMode model instance.");
            UHPAAuthoring.ApplyReferencePose(modelRoot.transform, definition);
            var report = new ArmClearanceCalibrationReport();
            var root = modelRoot.transform;
            var shoulders = new[] { Resolve(root, definition, BoneRole.LeftUpperArm), Resolve(root, definition, BoneRole.RightUpperArm) };
            var clavicles = new[] { Resolve(root, definition, BoneRole.LeftShoulder), Resolve(root, definition, BoneRole.RightShoulder) };
            var elbows = new[] { Resolve(root, definition, BoneRole.LeftLowerArm), Resolve(root, definition, BoneRole.RightLowerArm) };
            var hands = new[] { Resolve(root, definition, BoneRole.LeftHand), Resolve(root, definition, BoneRole.RightHand) };
            if (shoulders.Any(t => t == null) || elbows.Any(t => t == null) || hands.Any(t => t == null))
            {
                report.Warnings.Add("Both complete arm chains must be mapped.");
                return report;
            }
            // Rotation-only inverse retains metres at the bind scale, including scaled roots.
            var inverse = Quaternion.Inverse(root.rotation);
            Vector3 Metric(Vector3 world) => inverse * (world - root.position);
            float midline = Metric((shoulders[0].position + shoulders[1].position) * .5f).x;
            var heights = new float[2][];
            var lateral = new float[2][];
            var front = new float[2][];
            var back = new float[2][];
            var populated = new bool[2][];
            for (int side = 0; side < 2; side++)
            {
                float reach = Vector3.Distance(shoulders[side].position, elbows[side].position) + Vector3.Distance(elbows[side].position, hands[side].position);
                if (reach <= 1e-6f)
                {
                    report.Warnings.Add("Arm chain has zero reach.");
                    return report;
                }
                heights[side] = new float[BandCount]; lateral[side] = new float[BandCount];
                front[side] = new float[BandCount]; back[side] = new float[BandCount]; populated[side] = new bool[BandCount];
                for (int band = 0; band < BandCount; band++)
                {
                    heights[side][band] = Metric(shoulders[side].position).y - reach * (.15f + .85f * band / (BandCount - 1));
                    front[side][band] = float.NegativeInfinity;
                    back[side][band] = float.PositiveInfinity;
                }
            }
            var baked = new Mesh { name = "UHPA temporary arm capture", hideFlags = HideFlags.HideAndDontSave };
            var vertices = new List<Vector3>();
            try
            {
                foreach (var skin in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null) continue;
                    baked.Clear();
                    skin.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    // These arrays borrow mesh storage; retain all influences when finding
                    // the dominant bone instead of truncating to the legacy four-weight view.
                    var counts = skin.sharedMesh.GetBonesPerVertex();
                    var weights = skin.sharedMesh.GetAllBoneWeights();
                    if (counts.Length != vertices.Count)
                    {
                        report.Warnings.Add(skin.name + ": missing skin weights; renderer skipped.");
                        continue;
                    }
                    var bones = skin.bones;
                    var eligible = new bool[2][] { new bool[vertices.Count], new bool[vertices.Count] };
                    int weightOffset = 0;
                    for (int i = 0; i < vertices.Count; i++)
                    {
                        vertices[i] = Metric(skin.transform.TransformPoint(vertices[i]));
                        int dominant = -1;
                        float maximum = 0;
                        for (int influence = 0; influence < counts[i]; influence++)
                        {
                            var weight = weights[weightOffset++];
                            if (weight.weight > maximum)
                            {
                                maximum = weight.weight;
                                dominant = weight.boneIndex;
                            }
                        }
                        if (dominant < 0 || dominant >= bones.Length || bones[dominant] == null || !Finite(vertices[i])) continue;
                        for (int side = 0; side < 2; side++)
                        {
                            var joint = bones[dominant];
                            eligible[side][i] = joint != clavicles[side] && !InChain(joint, shoulders[side]) && !InChain(joint, elbows[side]) && !InChain(joint, hands[side]);
                            if (eligible[side][i]) Accumulate(vertices[i], side, midline, heights, lateral, front, back, populated);
                        }
                    }
                    // Clip surface triangles too: an eight-vertex box can span every band
                    // without containing a vertex at elbow height. Excluded arm vertices
                    // never contribute through an adjoining triangle.
                    var triangles = baked.triangles;
                    var polygon = new List<Vector3>(8);
                    for (int side = 0; side < 2; side++)
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                        if (!eligible[side][a] || !eligible[side][b] || !eligible[side][c]) continue;
                        float halfBand = (heights[side][0] - heights[side][BandCount - 1]) / (2 * (BandCount - 1));
                        for (int band = 0; band < BandCount; band++)
                        {
                            polygon.Clear(); polygon.Add(vertices[a]); polygon.Add(vertices[b]); polygon.Add(vertices[c]);
                            Clip(polygon, Vector3.up, heights[side][band] - halfBand);
                            // The first band's half-width must not reintroduce chest/shoulder blocks above the armpit.
                            Clip(polygon, Vector3.down, -Mathf.Min(heights[side][0], heights[side][band] + halfBand));
                            Clip(polygon, side == 0 ? Vector3.left : Vector3.right, side == 0 ? -midline : midline);
                            foreach (var point in polygon) Add(point, side, band, midline, lateral, front, back, populated);
                        }
                    }
                }
                for (int side = 0; side < 2; side++)
                {
                    if (!populated[side].Any(value => value))
                    {
                        report.Warnings.Add("No non-arm body surface was found for side " + side + ".");
                        return report;
                    }
                    for (int band = 0; band < BandCount; band++)
                    {
                        if (populated[side][band]) continue;
                        int nearest = Enumerable.Range(0, BandCount).Where(i => populated[side][i]).OrderBy(i => Math.Abs(i - band)).First();
                        lateral[side][band] = lateral[side][nearest]; front[side][band] = front[side][nearest]; back[side][band] = back[side][nearest];
                    }
                }
                report.Left = new ArmClearanceProfile(heights[0], lateral[0], front[0], back[0]);
                report.Right = new ArmClearanceProfile(heights[1], lateral[1], front[1], back[1]);
                return report;
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        private static void Accumulate(Vector3 point, int side, float midline, float[][] heights, float[][] lateral, float[][] front, float[][] back, bool[][] populated)
        {
            if ((point.x - midline) * (side == 0 ? -1 : 1) < 0 || point.y > heights[side][0]) return;
            float halfBand = (heights[side][0] - heights[side][BandCount - 1]) / (2 * (BandCount - 1));
            for (int band = 0; band < BandCount; band++)
                if (Mathf.Abs(point.y - heights[side][band]) <= halfBand + 1e-6f)
                    Add(point, side, band, midline, lateral, front, back, populated);
        }

        private static void Add(Vector3 point, int side, int band, float midline, float[][] lateral, float[][] front, float[][] back, bool[][] populated)
        {
            lateral[side][band] = Mathf.Max(lateral[side][band], (point.x - midline) * (side == 0 ? -1 : 1));
            front[side][band] = Mathf.Max(front[side][band], point.z);
            back[side][band] = Mathf.Min(back[side][band], point.z);
            populated[side][band] = true;
        }

        private static void Clip(List<Vector3> polygon, Vector3 normal, float minimum)
        {
            if (polygon.Count == 0) return;
            var clipped = new List<Vector3>(polygon.Count + 1);
            var previous = polygon[polygon.Count - 1];
            float previousDistance = Vector3.Dot(previous, normal) - minimum;
            foreach (var current in polygon)
            {
                float distance = Vector3.Dot(current, normal) - minimum;
                if ((distance >= 0) != (previousDistance >= 0))
                    clipped.Add(Vector3.LerpUnclamped(previous, current, previousDistance / (previousDistance - distance)));
                if (distance >= 0) clipped.Add(current);
                previous = current; previousDistance = distance;
            }
            polygon.Clear(); polygon.AddRange(clipped);
        }

        private static bool InChain(Transform joint, Transform arm) => joint == arm || joint.IsChildOf(arm);
        private static Transform Resolve(Transform root, RigDefinition definition, BoneRole role)
        {
            var bone = definition.Bones.FirstOrDefault(b => b.Role == role);
            return bone == null ? null : bone.Path.Length == 0 ? root : root.Find(bone.Path);
        }
        private static bool Finite(Vector3 p) => !float.IsNaN(p.x) && !float.IsInfinity(p.x) && !float.IsNaN(p.y) && !float.IsInfinity(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.z);
    }
}
