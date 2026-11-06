using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using UHPA.Anatomy;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEngine;

namespace UHPA.Editor.Calibration
{
    public sealed class SoleFootReport
    {
        public BoneRole Role { get; internal set; }
        public Vector3[] Points { get; internal set; } = Array.Empty<Vector3>();
        public int VertexCount { get; internal set; }
        public int SoleVertexCount { get; internal set; }
        public float SoleBandHeight { get; internal set; }
        public bool ToeFromJoint { get; internal set; }
        public Vector3 ToeTip { get; internal set; }
        public float LowestHeight { get; internal set; }
        public List<string> Warnings { get; } = new List<string>();
    }

    public sealed class SolePointCalibrationReport
    {
        public float BodyHeight { get; internal set; }
        public List<SoleFootReport> Feet { get; } = new List<SoleFootReport>();
        public List<string> Warnings { get; } = new List<string>();
        public bool Success => Feet.Count == 2 && Feet.All(foot => foot.Points.Length == 4);
    }

    /// <summary>Offline only. Applies the saved reference pose to a disposable model instance.</summary>
    public static class SolePointCalibrator
    {
        private const float SoleBandHeightFraction = .02f;
        // World-space numerical ties occur on flat soles after root rotation/skinning.
        private const float ProjectionTieTolerance = 1e-6f;
        private static readonly BoneRole[] FootRoles = { BoneRole.LeftFoot, BoneRole.RightFoot };

        public static SolePointCalibrationReport Calibrate(GameObject modelRoot, RigDefinition definition)
        {
            if (modelRoot == null || definition == null)
                throw new ArgumentNullException(modelRoot == null ? nameof(modelRoot) : nameof(definition));
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(modelRoot))
                throw new InvalidOperationException("Sole calibration requires an EditMode model instance, never a source asset.");
            UHPAAuthoring.ApplyReferencePose(modelRoot.transform, definition);
            var report = new SolePointCalibrationReport();
            var mapped = definition.Bones.Select(bone => Resolve(modelRoot.transform, definition, bone.Role))
                .Where(joint => joint != null).ToArray();
            if (mapped.Length > 0)
                report.BodyHeight = mapped.Max(joint => Vector3.Dot(joint.position - modelRoot.transform.position, modelRoot.transform.up)) -
                    mapped.Min(joint => Vector3.Dot(joint.position - modelRoot.transform.position, modelRoot.transform.up));
            float meshBottom = float.PositiveInfinity;
            float meshTop = float.NegativeInfinity;
            var feet = new Transform[2];
            var toes = new Transform[2];
            var lowerLegs = new Transform[2];
            var points = new[] { new List<Vector3>(), new List<Vector3>() };
            for (int side = 0; side < 2; side++)
            {
                feet[side] = Resolve(modelRoot.transform, definition, FootRoles[side]);
                lowerLegs[side] = Resolve(modelRoot.transform, definition,
                    side == 0 ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg);
                toes[side] = Resolve(modelRoot.transform, definition,
                    side == 0 ? BoneRole.LeftToes : BoneRole.RightToes);
            }

            bool useToesJoints = toes[0] != null && toes[1] != null;
            if (!useToesJoints && (toes[0] != null || toes[1] != null))
                report.Warnings.Add("Only one Toes role is mapped; both feet use the geometric ball rule.");
            if (useToesJoints)
            {
                float leftLength = Vector3.Distance(feet[0].position, toes[0].position);
                float rightLength = Vector3.Distance(feet[1].position, toes[1].position);
                if (Mathf.Min(leftLength, rightLength) <= ProjectionTieTolerance ||
                    Mathf.Max(leftLength, rightLength) > 1.15f * Mathf.Min(leftLength, rightLength))
                {
                    useToesJoints = false;
                    report.Warnings.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}: inconsistent Foot-Toes pair (Left={1:F6} m, Right={2:F6} m; more than 15%); both feet use geometry.",
                        modelRoot.name, leftLength, rightLength));
                }
            }
            var hips = Resolve(modelRoot.transform, definition, BoneRole.Hips);
            var midline = hips != null ? hips.position : feet[0] != null && feet[1] != null
                ? (feet[0].position + feet[1].position) * .5f : modelRoot.transform.position;
            var baked = new Mesh { name = "UHPA temporary sole capture", hideFlags = HideFlags.HideAndDontSave };
            var vertices = new List<Vector3>();
            var weights = new List<BoneWeight>();
            try
            {
                foreach (var skin in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null)
                        continue;
                    baked.Clear();
                    // Compensate renderer scale in the bake; TransformPoint then applies it once.
                    skin.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    weights.Clear();
                    // Editor access to weights does not require changing the source importer's
                    // Read/Write flag. The four-weight view always includes the dominant influence.
                    skin.sharedMesh.GetBoneWeights(weights);
                    if (weights.Count != vertices.Count)
                    {
                        report.Warnings.Add(skin.name + ": missing skin weights; renderer was skipped.");
                        continue;
                    }
                    foreach (var vertex in vertices)
                    {
                        float height = Vector3.Dot(skin.transform.TransformPoint(vertex) - modelRoot.transform.position, modelRoot.transform.up);
                        if (float.IsNaN(height) || float.IsInfinity(height))
                            continue;
                        meshBottom = Mathf.Min(meshBottom, height);
                        meshTop = Mathf.Max(meshTop, height);
                    }
                    var bones = skin.bones;
                    for (int i = 0; i < vertices.Count; i++)
                    {
                        int dominant = DominantBone(weights[i]);
                        if (dominant < 0 || dominant >= bones.Length || bones[dominant] == null)
                            continue;
                        if (!LegContains(bones[dominant], lowerLegs[0], feet[0]) &&
                            !LegContains(bones[dominant], lowerLegs[1], feet[1]))
                            continue;
                        var world = skin.transform.TransformPoint(vertices[i]);
                        // Skin weights define an anatomical candidate region, not the side.
                        // Imported soles can be weighted to the opposite leg or toe helpers.
                        int side = Vector3.Dot(world - midline, modelRoot.transform.right) <= 0 ? 0 : 1;
                        if (feet[side] == null)
                            continue;
                        var point = feet[side].InverseTransformPoint(world);
                        if (Finite(point))
                            points[side].Add(point);
                        else
                            report.Warnings.Add(skin.name + ": non-finite vertex was skipped.");
                    }
                }
                if (report.BodyHeight <= ProjectionTieTolerance)
                {
                    // Partial calibration fixtures may map only feet at equal height.
                    report.BodyHeight = meshTop - meshBottom;
                    report.Warnings.Add("Mapped skeleton has no height; using baked mesh height for the sole band.");
                }
                for (int side = 0; side < 2; side++)
                {
                    var footReport = Select(points[side], feet[side], useToesJoints ? toes[side] : null, modelRoot.transform, FootRoles[side], report.BodyHeight);
                    report.Feet.Add(footReport);
                    report.Warnings.AddRange(footReport.Warnings);
                }
                return report;
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        private static SoleFootReport Select(List<Vector3> points, Transform foot, Transform toes, Transform root, BoneRole role, float bodyHeight)
        {
            var report = new SoleFootReport { Role = role, VertexCount = points.Count };
            if (foot == null || points.Count < 4)
            {
                report.Warnings.Add(role + ": fewer than four weighted vertices, or foot mapping missing.");
                return report;
            }
            // Covectors include scale: dot(localPoint, axis) measures a world-space
            // coordinate even when the imported foot bone is rotated or scaled.
            var matrix = foot.localToWorldMatrix.transpose;
            var up = matrix.MultiplyVector(root.up);
            var forward = matrix.MultiplyVector(root.forward);
            var right = matrix.MultiplyVector(root.right);
            points.Sort((a, b) => Vector3.Dot(a, up).CompareTo(Vector3.Dot(b, up)));
            report.LowestHeight = Vector3.Dot(foot.TransformPoint(points[0]), root.up);
            float bottom = Vector3.Dot(points[0], up);
            report.SoleBandHeight = SoleBandHeightFraction * bodyHeight;
            // A percentile grows with the amount of shin/ankle geometry weighted to Foot.
            // A metric band stays tied to the contact surface rather than mesh tessellation.
            var sole = points.FindAll(point => Vector3.Dot(point, up) <= bottom + report.SoleBandHeight + ProjectionTieTolerance);
            report.SoleVertexCount = sole.Count;
            var localUp = foot.InverseTransformVector(root.up);
            Vector3 OnSole(Vector3 point) => point + localUp * (bottom - Vector3.Dot(point, up));
            var heel = OnSole(Extreme(sole, -forward, right, up));
            report.ToeTip = OnSole(Extreme(sole, forward, right, up));
            report.ToeFromJoint = toes != null;
            // Toe is the metatarsal pivot, not the end of the toe mesh.
            var toe = toes != null ? OnSole(foot.InverseTransformPoint(toes.position)) : report.ToeTip;
            var hull = FootprintHull(sole, right, forward);
            float ballForward = Vector3.Dot(toe, forward);
            Vector2 geometricCentre = default;
            if (toes == null)
            {
                float frontHalf = .5f * (Vector3.Dot(heel, forward) + Vector3.Dot(report.ToeTip, forward));
                if (!ForefootCentroid(hull, frontHalf, out geometricCentre))
                {
                    report.Warnings.Add(role + ": forefoot footprint is degenerate; no calibration was produced.");
                    return report;
                }
                ballForward = geometricCentre.y;
                // A widest-section argmax jumps between nearly equal width peaks.
                // The area centroid follows the whole forefoot continuously.
                report.Warnings.Add(role + ": paired Toes mapping unavailable or inconsistent; ball estimated from the forefoot area centroid.");
            }
            if (!CrossSection(hull, ballForward, out float lateralMinimum, out float lateralMaximum))
            {
                report.Warnings.Add(role + ": ball joint lies outside the sole footprint; no calibration was produced.");
                return report;
            }
            var localRight = foot.InverseTransformVector(root.right);
            var localForward = foot.InverseTransformVector(root.forward);
            Vector3 OnSection(float lateral) => localRight * lateral + localForward * ballForward + localUp * bottom;
            float medialSign = role == BoneRole.LeftFoot ? 1f : -1f;
            var inner = OnSection(medialSign > 0 ? lateralMaximum : lateralMinimum);
            var outer = OnSection(medialSign > 0 ? lateralMinimum : lateralMaximum);
            if (toes == null)
                toe = OnSection(geometricCentre.x);
            if (Vector3.Dot(toe - heel, forward) <= 1e-6f || Vector3.Dot(inner - outer, right) * medialSign <= 1e-6f)
            {
                report.Warnings.Add(role + ": sole region is degenerate; no calibration was produced.");
                return report;
            }
            report.Points = new[] { heel, toe, inner, outer };
            return report;
        }

        private static List<Vector2> FootprintHull(List<Vector3> points, Vector3 right, Vector3 forward)
        {
            var projected = points.Select(point => new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, forward)))
                .OrderBy(point => point.x).ThenBy(point => point.y).ToList();
            var hull = new List<Vector2>();
            foreach (var point in projected)
            {
                while (hull.Count >= 2 && Turn(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            int lowerCount = hull.Count;
            for (int i = projected.Count - 2; i >= 0; i--)
            {
                var point = projected[i];
                while (hull.Count > lowerCount && Turn(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            if (hull.Count > 1)
                hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static double Turn(Vector2 a, Vector2 b, Vector2 c) =>
            ((double)b.x - a.x) * ((double)c.y - a.y) - ((double)b.y - a.y) * ((double)c.x - a.x);

        private static bool ForefootCentroid(List<Vector2> hull, float frontHalf, out Vector2 centre)
        {
            var clipped = new List<Vector2>();
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i];
                var b = hull[(i + 1) % hull.Count];
                bool aInside = a.y >= frontHalf;
                bool bInside = b.y >= frontHalf;
                if (aInside)
                    clipped.Add(a);
                if (aInside != bInside)
                    clipped.Add(Vector2.Lerp(a, b, (frontHalf - a.y) / (b.y - a.y)));
            }
            centre = default;
            if (clipped.Count < 3)
                return false;
            var origin = clipped[0];
            double twiceArea = 0;
            double x = 0;
            double y = 0;
            for (int i = 0; i < clipped.Count; i++)
            {
                var a = clipped[i] - origin;
                var b = clipped[(i + 1) % clipped.Count] - origin;
                double cross = (double)a.x * b.y - (double)a.y * b.x;
                twiceArea += cross;
                x += (a.x + b.x) * cross;
                y += (a.y + b.y) * cross;
            }
            if (Math.Abs(twiceArea) <= ProjectionTieTolerance * ProjectionTieTolerance)
                return false;
            centre = origin + new Vector2((float)(x / (3 * twiceArea)), (float)(y / (3 * twiceArea)));
            return true;
        }

        private static bool CrossSection(List<Vector2> hull, float forward, out float minimum, out float maximum)
        {
            minimum = float.PositiveInfinity;
            maximum = float.NegativeInfinity;
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i];
                var b = hull[(i + 1) % hull.Count];
                if (forward < Mathf.Min(a.y, b.y) - ProjectionTieTolerance ||
                    forward > Mathf.Max(a.y, b.y) + ProjectionTieTolerance)
                    continue;
                if (Mathf.Abs(a.y - b.y) <= ProjectionTieTolerance)
                {
                    minimum = Mathf.Min(minimum, Mathf.Min(a.x, b.x));
                    maximum = Mathf.Max(maximum, Mathf.Max(a.x, b.x));
                }
                else
                {
                    float t = Mathf.Clamp01((forward - a.y) / (b.y - a.y));
                    float lateral = Mathf.Lerp(a.x, b.x, t);
                    minimum = Mathf.Min(minimum, lateral);
                    maximum = Mathf.Max(maximum, lateral);
                }
            }
            return maximum - minimum > ProjectionTieTolerance;
        }

        private static Vector3 Extreme(List<Vector3> points, Vector3 axis, Vector3 tieAxis, Vector3 up)
        {
            float maximum = points.Max(point => Vector3.Dot(point, axis));
            var tied = points.FindAll(point => maximum - Vector3.Dot(point, axis) <= ProjectionTieTolerance);
            // Choose one actual mesh vertex consistently on a flat edge. Without a
            // tie rule, tiny projection errors can switch heel corners by the full foot width.
            float tieMinimum = tied.Min(point => Vector3.Dot(point, tieAxis));
            tied.RemoveAll(point => Vector3.Dot(point, tieAxis) - tieMinimum > ProjectionTieTolerance);
            float lowest = tied.Min(point => Vector3.Dot(point, up));
            tied.RemoveAll(point => Vector3.Dot(point, up) - lowest > ProjectionTieTolerance);
            tied.Sort((a, b) =>
            {
                int order = a.x.CompareTo(b.x);
                if (order == 0)
                    order = a.y.CompareTo(b.y);
                return order != 0 ? order : a.z.CompareTo(b.z);
            });
            return tied[0];
        }

        private static bool LegContains(Transform bone, Transform lowerLeg, Transform foot)
        {
            var parent = lowerLeg != null ? lowerLeg : foot;
            return parent != null && (bone == parent || bone.IsChildOf(parent));
        }

        private static Transform Resolve(Transform root, RigDefinition definition, BoneRole role)
        {
            var bone = definition.Bones.FirstOrDefault(candidate => candidate.Role == role);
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

        private static bool Finite(Vector3 point) =>
            !float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
            !float.IsNaN(point.y) && !float.IsInfinity(point.y) &&
            !float.IsNaN(point.z) && !float.IsInfinity(point.z);
    }
}
