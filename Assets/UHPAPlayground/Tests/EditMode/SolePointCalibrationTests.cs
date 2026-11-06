using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Diagnostics;
using UHPA.Editor.Calibration;
using UHPA.Editor.Tools;
using UHPA.Locomotion;
using UnityEditor;
using UnityEngine;

namespace UHPA.Playground.Tests
{
    public sealed class SolePointCalibrationTests
    {
        private const string Generated = "Assets/UHPAPlayground/Tests/Generated";
        private const string Profiles = "Assets/UHPAPlayground/Data/Profiles/";

        [TestCase("GloomSprout")]
        [TestCase("zombie-rigged")]
        [TestCase("IndependentMannequin")]
        public void LabSolesMatchIndependentBindPoseMeshAndSaveOnlyThrowawayRevision(string body)
        {
            if (!AssetDatabase.IsValidFolder(Generated))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            string path = Generated + "/Sole-" + body + "-" + Guid.NewGuid().ToString("N") + ".asset";
            var original = AssetDatabase.LoadAssetAtPath<RigDefinition>(Profiles + body + "-candidate.asset");
            var record = AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(Profiles + body + "-candidate.review.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab");
            Assert.That(original, Is.Not.Null);
            Assert.That(record, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            string originalJson = JsonUtility.ToJson(original);
            var candidate = TestAuthoringCandidates.CreateFresh(record.SourceAssetPath, original);
            GameObject actor = null;
            try
            {
                AssetDatabase.CreateAsset(candidate, path);
                int revision = candidate.Revision;
                var operation = UHPAAuthoring.CalibrateSolePoints(record.SourceAssetPath, path);
                Assert.That(operation.Success, Is.True, string.Join("; ", operation.Diagnostics));
                Assert.That(candidate.Revision, Is.EqualTo(revision + 1));
                actor = UnityEngine.Object.Instantiate(prefab, new Vector3(5, 3, -7), Quaternion.Euler(0, 31, 0));
                var visual = actor.transform.Find("Visual");
                Assert.That(visual, Is.Not.Null);
                UHPAAuthoring.ApplyReferencePose(visual, candidate);
                Assert.That(RigBinder.TryBind(visual, candidate, out var binding, out _), Is.True);
                float height = HumanoidMeasurements.Capture(binding).Height;
                var limits = AssetDatabase.LoadAssetAtPath<RigQualityLimits>(Profiles + "QualityLimits-v1.asset");
                float tolerance = (limits != null ? limits.RelativeContactError : .01f) * height;
                var report = SolePointCalibrator.Calibrate(visual.gameObject, candidate);
                float stature = MeasureMeshStature(visual, binding);
                WriteFootDiagnostics(body, visual, binding, height, stature, report);
                Assert.That(report.Success, Is.True, string.Join("; ", report.Warnings));
                var lengths = new[] { BoneRole.LeftFoot, BoneRole.RightFoot }.Select(role =>
                {
                    var points = candidate.Bones.Single(bone => bone.Role == role).SolePoints;
                    return binding[role].TransformVector(points[1] - points[0]).magnitude;
                }).ToArray();
                // Lead decision 2026-11-06: generated meshes (zombie ~11%) are not mirror-symmetric; each foot uses
                // its own points in gait, so 15% guards against a wrong-side landmark without demanding symmetry.
                Assert.That(Mathf.Max(lengths) / Mathf.Min(lengths), Is.LessThanOrEqualTo(1.15f),
                    body + " left/right heel-to-ball lengths must differ by at most 15% of the shorter foot");
                bool useToesJoints = binding[BoneRole.LeftToes] != null && binding[BoneRole.RightToes] != null;
                if (useToesJoints)
                {
                    float left = Vector3.Distance(binding[BoneRole.LeftFoot].position, binding[BoneRole.LeftToes].position);
                    float right = Vector3.Distance(binding[BoneRole.RightFoot].position, binding[BoneRole.RightToes].position);
                    useToesJoints = Mathf.Max(left, right) <= 1.15f * Mathf.Min(left, right);
                }
                foreach (var role in new[] { BoneRole.LeftFoot, BoneRole.RightFoot })
                {
                    var foot = binding[role];
                    var points = candidate.Bones.Single(b => b.Role == role).SolePoints;
                    var captured = report.Feet.Single(f => f.Role == role);
                    Assert.That(points.Count, Is.EqualTo(4));
                    Assert.That(captured.VertexCount, Is.GreaterThan(0));
                    var world = points.Select(foot.TransformPoint).ToArray();
                    var selected = CaptureFootVertices(visual, binding, role);
                    Assert.That(selected.Count, Is.GreaterThan(0), body + " " + role);
                    float lowest = selected.Min(p => Vector3.Dot(p, visual.up));
                    for (int i = 0; i < world.Length; i++)
                    {
                        float distance = Mathf.Abs(Vector3.Dot(world[i], visual.up) - lowest);
                        Assert.That(distance, Is.LessThanOrEqualTo(tolerance), body + " " + role + " point " + i);
                        Assert.That(distance, Is.LessThan(1e-3f), body + " " + role + " point " + i + " must lie on the sole plane");
                        Assert.That(Vector3.Distance(points[i], captured.Points[i]), Is.LessThan(1e-3f));
                    }
                    Assert.That(Vector3.Dot(world[1] - world[0], visual.forward), Is.GreaterThan(0), body + " heel must be behind toe");
                    float heelToToe = Vector3.Distance(world[1], world[0]);
                    Assert.That(heelToToe, Is.InRange(.10f * stature, .25f * stature),
                        body + " " + role + " heel-to-ball length must use bind-pose mesh stature");
                    float innerSign = role == BoneRole.LeftFoot ? 1 : -1;
                    Assert.That(Vector3.Dot(world[2] - world[3], visual.right) * innerSign, Is.GreaterThan(0), body + " medial/lateral order");
                    var toesRole = role == BoneRole.LeftFoot ? BoneRole.LeftToes : BoneRole.RightToes;
                    Assert.That(captured.ToeFromJoint, Is.EqualTo(useToesJoints), body + " must use one ball rule for both feet");
                    if (useToesJoints)
                    {
                        var ball = ProjectToPlane(binding[toesRole].position, visual.up, lowest);
                        Assert.That(Vector3.Distance(world[1], ball), Is.LessThan(1e-3f), body + " " + role + " Toe must use the metatarsal joint");
                    }
                    var sole = selected.Where(p => Vector3.Dot(p, visual.up) <= lowest + .02f * height + 1e-6f).ToArray();
                    float minForward = sole.Min(p => Vector3.Dot(p, visual.forward));
                    Assert.That(Mathf.Abs(Vector3.Dot(world[0], visual.forward) - minForward), Is.LessThan(1e-3f),
                        body + " " + role + " heel must be the rearmost sole-band point");
                    float frontHalf = Vector3.Dot((world[0] + world[1]) * .5f, visual.forward);
                    Assert.That(Vector3.Dot(world[2], visual.forward), Is.GreaterThanOrEqualTo(frontHalf - 1e-3f));
                    Assert.That(Vector3.Dot(world[3], visual.forward), Is.GreaterThanOrEqualTo(frontHalf - 1e-3f));
                }
                Assert.That(JsonUtility.ToJson(original), Is.EqualTo(originalJson));
                Assert.That(AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(System.IO.Path.ChangeExtension(path, "review.asset")), Is.Null,
                    "Calibration must require a fresh explicit probe before acceptance.");
            }
            finally
            {
                if (actor != null)
                    UnityEngine.Object.DestroyImmediate(actor);
                AssetDatabase.DeleteAsset(System.IO.Path.ChangeExtension(path, "review.asset"));
                AssetDatabase.DeleteAsset(path);
                if (candidate != null && !EditorUtility.IsPersistent(candidate))
                    UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        [TestCase("GloomSprout")]
        [TestCase("zombie-rigged")]
        [TestCase("IndependentMannequin")]
        public void PrintLabSolePointDiagnostics(string body)
        {
            var original = AssetDatabase.LoadAssetAtPath<RigDefinition>(Profiles + body + "-candidate.asset");
            var record = AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(Profiles + body + "-candidate.review.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab");
            Assert.That(record, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            var candidate = TestAuthoringCandidates.CreateFresh(record.SourceAssetPath, original);
            GameObject actor = null;
            try
            {
                actor = UnityEngine.Object.Instantiate(prefab);
                var visual = actor.transform.Find("Visual");
                Assert.That(visual, Is.Not.Null);
                UHPAAuthoring.ApplyReferencePose(visual, candidate);
                Assert.That(RigBinder.TryBind(visual, candidate, out var binding, out _), Is.True);
                float height = HumanoidMeasurements.Capture(binding).Height;
                var report = SolePointCalibrator.Calibrate(visual.gameObject, candidate);
                // This diagnostic intentionally emits every foot before quality assertions
                // in the separate lab test can stop at the first failing body or side.
                float stature = MeasureMeshStature(visual, binding);
                WriteFootDiagnostics(body, visual, binding, height, stature, report);
                Assert.That(report.Success, Is.True, string.Join("; ", report.Warnings));
            }
            finally
            {
                if (actor != null)
                    UnityEngine.Object.DestroyImmediate(actor);
                UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        [Test]
        public void SoleCalibrationPreservesPinnedFootAndRequiresNewProbes()
        {
            if (!AssetDatabase.IsValidFolder(Generated))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            string path = Generated + "/Sole-Pinned-" + Guid.NewGuid().ToString("N") + ".asset";
            var original = AssetDatabase.LoadAssetAtPath<RigDefinition>(Profiles + "GloomSprout-candidate.asset");
            var candidate = TestAuthoringCandidates.CreateFresh("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", original);
            string acceptedPath = null;
            try
            {
                AssetDatabase.CreateAsset(candidate, path);
                candidate.PinRole(BoneRole.LeftFoot, true);
                string pinned = JsonUtility.ToJson(candidate.Bones.Single(b => b.Role == BoneRole.LeftFoot));
                var probes = UHPAAuthoring.RunProbes("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", path, new RigProbeSettings());
                Assert.That(probes.Passed, Is.True, string.Join("; ", probes.Diagnostics));
                var result = UHPAAuthoring.CalibrateSolePoints("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", path);
                Assert.That(result.Success, Is.True, string.Join("; ", result.Diagnostics));
                Assert.That(JsonUtility.ToJson(candidate.Bones.Single(b => b.Role == BoneRole.LeftFoot)), Is.EqualTo(pinned));
                Assert.That(candidate.Bones.Single(b => b.Role == BoneRole.RightFoot).SolePoints.Count, Is.EqualTo(4));
                var acceptance = UHPAAuthoring.Accept(path, "Pre-calibration probes must be stale");
                if (acceptance.Success)
                    acceptedPath = acceptance.ReportPaths[0];
                Assert.That(acceptance.Success, Is.False, "Sole calibration must invalidate the persisted probe revision/digest.");
            }
            finally
            {
                if (acceptedPath != null)
                    AssetDatabase.DeleteAsset(acceptedPath);
                AssetDatabase.DeleteAsset(System.IO.Path.ChangeExtension(path, "review.asset"));
                AssetDatabase.DeleteAsset(path);
                if (candidate != null && !EditorUtility.IsPersistent(candidate))
                    UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        private static void WriteFootDiagnostics(string body, Transform root, RigBinding binding, float height, float stature,
            SolePointCalibrationReport report)
        {
            foreach (var warning in report.Warnings)
                TestContext.WriteLine("[UHPA sole warning] " + warning);
            if (report.Success)
            {
                var lengths = report.Feet.Select(foot => binding[foot.Role].TransformVector(foot.Points[1] - foot.Points[0]).magnitude).ToArray();
                TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "[UHPA sole] {0}: L/R difference={1:F3}% of shorter foot, pairedJointRule={2}",
                    body, (Mathf.Max(lengths) / Mathf.Min(lengths) - 1) * 100,
                    report.Feet.All(foot => foot.ToeFromJoint)));
            }
            foreach (var captured in report.Feet)
            {
                var samples = CaptureFootSamples(root, binding, captured.Role);
                if (samples.Count == 0 || captured.Points.Length != 4)
                {
                    TestContext.WriteLine(body + " " + captured.Role + ": no usable sole; " + string.Join("; ", captured.Warnings));
                    continue;
                }
                var foot = binding[captured.Role];
                var points = captured.Points.Select(foot.TransformPoint).ToArray();
                float lowest = samples.Min(sample => Vector3.Dot(sample.World, root.up));
                var ordered = samples.OrderBy(sample => Vector3.Dot(sample.World, root.up)).ToArray();
                float oldCutoff = Vector3.Dot(ordered[Mathf.Max(0, Mathf.CeilToInt(ordered.Length * .1f) - 1)].World, root.up);
                var oldSole = ordered.Where(sample => Vector3.Dot(sample.World, root.up) <= oldCutoff + 1e-6f).ToArray();
                var oldHeel = LegacyExtreme(oldSole, -root.forward, root.right, root.up);
                var oldTip = LegacyExtreme(oldSole, root.forward, root.right, root.up);
                var band = samples.Where(sample => Vector3.Dot(sample.World, root.up) <= lowest + .02f * height + 1e-6f).ToArray();
                var tip = band.OrderByDescending(sample => Vector3.Dot(sample.World, root.forward)).First();
                float length = Vector3.Distance(points[0], points[1]);
                var toesRole = captured.Role == BoneRole.LeftFoot ? BoneRole.LeftToes : BoneRole.RightToes;
                string ball = captured.ToeFromJoint
                    ? MetricPoint(root, ProjectToPlane(binding[toesRole].position, root.up, lowest))
                    : "paired Toes unavailable/inconsistent (forefoot area estimate)";
                TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "[UHPA sole] {0}/{1}: jointSpan={2:F6} m, meshStature={3:F6} m, heel-to-ball={4:F6} m " +
                    "({5:F6} jointSpan, {6:F6} stature), statureBounds=[{7:F6}, {8:F6}] m, vertices={9}, band={10}, " +
                    "bandHeight={11:F6} m, old10%={12}, oldBandHeight={13:F6} m, oldHeelToTip={14:F6} m",
                    body, captured.Role, height, stature, length, length / height, length / stature,
                    .10f * stature, .25f * stature, samples.Count, band.Length,
                    .02f * height, oldSole.Length, oldCutoff - lowest, Vector3.Distance(oldHeel.World, oldTip.World)));
                TestContext.WriteLine("  root-metric Heel=" + MetricPoint(root, points[0]) + " Toe(ball)=" + MetricPoint(root, points[1]) +
                    " Inner=" + MetricPoint(root, points[2]) + " Outer=" + MetricPoint(root, points[3]) + " projected Toes=" + ball);
                TestContext.WriteLine("  oldHeel=" + oldHeel.Identity + " " + MetricPoint(root, oldHeel.World) +
                    "; oldTip=" + oldTip.Identity + " " + MetricPoint(root, oldTip.World) +
                    "; bandTip=" + tip.Identity + " " + MetricPoint(root, tip.World));
            }
        }

        private static float MeasureMeshStature(Transform root, RigBinding binding)
        {
            var left = CaptureFootVertices(root, binding, BoneRole.LeftFoot);
            var right = CaptureFootVertices(root, binding, BoneRole.RightFoot);
            Assert.That(left, Is.Not.Empty, "Left sole must have weighted mesh vertices.");
            Assert.That(right, Is.Not.Empty, "Right sole must have weighted mesh vertices.");
            float bottom = left.Concat(right).Min(point => Vector3.Dot(point - root.position, root.up));
            float top = float.NegativeInfinity;
            var vertices = new List<Vector3>();
            var baked = new Mesh();
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null)
                        continue;
                    baked.Clear();
                    skin.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    foreach (var vertex in vertices)
                    {
                        float height = Vector3.Dot(skin.transform.TransformPoint(vertex) - root.position, root.up);
                        top = Mathf.Max(top, height);
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
            float stature = top - bottom;
            Assert.That(float.IsNaN(stature) || float.IsInfinity(stature), Is.False, "Mesh stature must be finite.");
            Assert.That(stature, Is.GreaterThan(0), "Mesh stature must be positive.");
            return stature;
        }

        private static FootVertex LegacyExtreme(FootVertex[] points, Vector3 axis, Vector3 tieAxis, Vector3 up)
        {
            float maximum = points.Max(point => Vector3.Dot(point.World, axis));
            var tied = points.Where(point => maximum - Vector3.Dot(point.World, axis) <= 1e-6f).ToArray();
            float tieMinimum = tied.Min(point => Vector3.Dot(point.World, tieAxis));
            tied = tied.Where(point => Vector3.Dot(point.World, tieAxis) - tieMinimum <= 1e-6f).ToArray();
            return tied.OrderBy(point => Vector3.Dot(point.World, up)).First();
        }

        private static Vector3 ProjectToPlane(Vector3 point, Vector3 up, float height) =>
            point - up * (Vector3.Dot(point, up) - height);

        private static string MetricPoint(Transform root, Vector3 world)
        {
            var point = Quaternion.Inverse(root.rotation) * (world - root.position);
            return string.Format(CultureInfo.InvariantCulture, "({0:F6}, {1:F6}, {2:F6})", point.x, point.y, point.z);
        }

        private sealed class FootVertex
        {
            internal Vector3 World;
            internal string Identity;
        }

        private static List<Vector3> CaptureFootVertices(Transform root, RigBinding rig, BoneRole role) =>
            CaptureFootSamples(root, rig, role).Select(sample => sample.World).ToList();

        private static List<FootVertex> CaptureFootSamples(Transform root, RigBinding rig, BoneRole role)
        {
            var result = new List<FootVertex>();
            var vertices = new List<Vector3>();
            var baked = new Mesh();
            var hips = rig[BoneRole.Hips];
            var midline = hips != null ? hips.position : (rig[BoneRole.LeftFoot].position + rig[BoneRole.RightFoot].position) * .5f;
            bool IsLeg(Transform bone, BoneRole lower, BoneRole foot)
            {
                var parent = rig[lower] != null ? rig[lower] : rig[foot];
                return parent != null && (bone == parent || bone.IsChildOf(parent));
            }
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null)
                        continue;
                    baked.Clear();
                    // Compensated bake vertices need the full renderer transform, including scale.
                    skin.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    var counts = skin.sharedMesh.GetBonesPerVertex();
                    var weights = skin.sharedMesh.GetAllBoneWeights();
                    Assert.That(counts.Length, Is.EqualTo(vertices.Count));
                    var bones = skin.bones;
                    int offset = 0;
                    for (int vertex = 0; vertex < vertices.Count; vertex++)
                    {
                        int dominant = -1;
                        float maximum = 0;
                        for (int influence = 0; influence < counts[vertex]; influence++)
                        {
                            var weight = weights[offset++];
                            if (weight.weight > maximum)
                            {
                                dominant = weight.boneIndex;
                                maximum = weight.weight;
                            }
                        }
                        if (dominant < 0 || dominant >= bones.Length || bones[dominant] == null)
                            continue;
                        var joint = bones[dominant];
                        if (!IsLeg(joint, BoneRole.LeftLowerLeg, BoneRole.LeftFoot) &&
                            !IsLeg(joint, BoneRole.RightLowerLeg, BoneRole.RightFoot))
                            continue;
                        var world = skin.transform.TransformPoint(vertices[vertex]);
                        bool leftSide = Vector3.Dot(world - midline, root.right) <= 0;
                        if (leftSide != (role == BoneRole.LeftFoot))
                            continue;
                        result.Add(new FootVertex
                        {
                            World = world,
                            Identity = AnimationUtility.CalculateTransformPath(skin.transform, root) + ":vertex=" + vertex +
                                ":dominant=" + AnimationUtility.CalculateTransformPath(joint, root) + ":spatialSide=" + role
                        });
                    }
                    // These arrays borrow mesh storage and must not be disposed by the reader.
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
            return result;
        }
    }
}
