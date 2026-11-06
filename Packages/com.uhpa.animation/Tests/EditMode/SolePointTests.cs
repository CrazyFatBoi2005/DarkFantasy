using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Editor.Calibration;
using UHPA.Locomotion;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class SolePointTests
    {
        [Test]
        public void SolePointsRoundTripAndCopiesDoNotAliasCallerStorage()
        {
            var source = Points();
            var original = Bone().WithSolePoints(source);
            var copy = original.Copy();
            var restored = JsonUtility.FromJson<BoneDefinition>(JsonUtility.ToJson(original));
            source[0] = Vector3.one * 100;
            Assert.That(original.SolePoints, Is.EqualTo(Points()));
            Assert.That(copy.SolePoints, Is.EqualTo(Points()));
            Assert.That(restored.SolePoints, Is.EqualTo(Points()));
            Assert.That(original.WithSupportOffset(Vector3.down).SolePoints, Is.EqualTo(Points()));
            Assert.That(original.WithSolePoints(Array.Empty<Vector3>()).SolePoints, Is.Empty);
            Assert.That(original.SolePoints, Is.EqualTo(Points()));
            Assert.That(original.SolePoints, Is.Not.InstanceOf<Vector3[]>());
            var collection = original.SolePoints as IList<Vector3>;
            if (collection != null)
                Assert.Throws<NotSupportedException>(() => collection[0] = Vector3.zero);
        }

        [Test]
        public void OldSerializedBoneHasNoSoleCalibration()
        {
            var restored = JsonUtility.FromJson<BoneDefinition>("{\"role\":15,\"path\":\"Foot\"}");
            Assert.That(restored.SolePoints, Is.Empty);
            Assert.That(restored.Copy().SolePoints, Is.Empty);
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void SolePointCountMustBeEmptyOrFour(int count)
        {
            Assert.Throws<ArgumentException>(() => Bone().WithSolePoints(new Vector3[count]));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void SolePointsRejectNonFiniteCoordinates(float invalid)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                var points = Points();
                var point = points[2];
                point[axis] = invalid;
                points[2] = point;
                Assert.Throws<ArgumentException>(() => Bone().WithSolePoints(points));
            }
        }

        [TestCase(.01f)]
        [TestCase(1f)]
        [TestCase(2.5f)]
        public void UncalibratedFallbackUsesBodyHeightAndBoneLocalScale(float scale)
        {
            using (var fixture = new HumanoidTestRig())
            {
                fixture.Root.transform.localScale *= scale;
                var measurements = HumanoidMeasurements.Capture(fixture.Binding);
                using (var baked = UHPARigData.Bake(measurements))
                {
                    foreach (var role in new[] { BoneRole.LeftFoot, BoneRole.RightFoot })
                    {
                        var foot = fixture.Binding[role];
                        var mapping = fixture.Definition.Bones.Single(b => b.Role == role);
                        var actual = baked.Bones[(int)role];
                        float length = .15f * measurements.Height;
                        float innerSign = role == BoneRole.LeftFoot ? 1 : -1;
                        Assert.That(actual.HasSole, Is.Zero);
                        Near(foot.TransformVector((Vector3)actual.SoleHeel - mapping.SupportOffset), -fixture.Root.transform.forward * length * .5f);
                        Near(foot.TransformVector((Vector3)actual.SoleToe - mapping.SupportOffset), fixture.Root.transform.forward * length * .5f);
                        Near(foot.TransformVector((Vector3)actual.SoleInner - mapping.SupportOffset), fixture.Root.transform.right * length * .25f * innerSign);
                        Near(foot.TransformVector((Vector3)actual.SoleOuter - mapping.SupportOffset), -fixture.Root.transform.right * length * .25f * innerSign);
                    }
                    Assert.That(baked.Bones[(int)BoneRole.Head].HasSole, Is.Zero);
                }
            }
        }

        [Test]
        public void CalibratedBakePreservesAllFourBoneLocalPoints()
        {
            using (var fixture = new HumanoidTestRig())
            {
                fixture.Definition.Configure(fixture.Definition.Bones.Select(b =>
                    b.Role == BoneRole.LeftFoot ? b.WithSolePoints(Points()) : b.Copy()), "sole-bake");
                using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
                {
                    var foot = baked.Bones[(int)BoneRole.LeftFoot];
                    Assert.That(foot.HasSole, Is.EqualTo(1));
                    Near((Vector3)foot.SoleHeel, Points()[0]);
                    Near((Vector3)foot.SoleToe, Points()[1]);
                    Near((Vector3)foot.SoleInner, Points()[2]);
                    Near((Vector3)foot.SoleOuter, Points()[3]);
                    Assert.That(baked.Bones[(int)BoneRole.RightFoot].HasSole, Is.Zero);
                }
            }
        }

        [TestCase(false, 1f, false, false, 0)]
        [TestCase(true, 1f, false, false, 0)]
        [TestCase(false, .01f, false, false, 0)]
        [TestCase(true, 2f, false, false, 0)]
        [TestCase(false, 1f, true, false, 0)]
        [TestCase(true, .01f, true, false, 0)]
        [TestCase(true, 2f, true, false, 0)]
        [TestCase(false, 1f, true, true, 0)]
        [TestCase(true, .01f, true, true, 0)]
        [TestCase(true, 2f, true, true, 0)]
        [TestCase(false, 1f, true, true, 1)]
        [TestCase(false, 1f, true, true, 2)]
        public void TwoBoneSkinnedSolesCalibrateInBoneSpace(bool unreadable, float scale, bool boxSole, bool hasToes, int toesMode)
        {
            var root = new GameObject("Owned sole fixture");
            var definition = ScriptableObject.CreateInstance<RigDefinition>();
            var mesh = new Mesh { name = "Owned two-foot box soles" };
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(3, 7, -4), Quaternion.Euler(17, 39, -8));
                var bones = new Transform[hasToes ? 8 : 2];
                var mappings = new List<BoneDefinition>();
                var vertices = new List<Vector3>();
                var weights = new List<BoneWeight>();
                var expected = new Vector3[2][];
                for (int side = 0; side < 2; side++)
                {
                    var role = side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot;
                    bones[side] = new GameObject(role.ToString()).transform;
                    bones[side].SetParent(root.transform, false);
                    bones[side].localPosition = new Vector3(side == 0 ? -.2f : .2f, .1f, 0);
                    bones[side].localRotation = Quaternion.Euler(11, 27, 51);
                    string footPath = role.ToString();
                    if (hasToes)
                    {
                        var lowerRole = side == 0 ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg;
                        var lower = new GameObject(lowerRole.ToString()).transform;
                        lower.SetParent(root.transform, false);
                        lower.localPosition = bones[side].localPosition + Vector3.up * .5f;
                        bones[side].SetParent(lower, true);
                        bones[side + 6] = lower;
                        mappings.Add(new BoneDefinition(lowerRole, lowerRole.ToString(), lower.localPosition, lower.localRotation));
                        footPath = lowerRole + "/" + role;
                    }
                    mappings.Add(new BoneDefinition(role, footPath, bones[side].localPosition, bones[side].localRotation));
                    float inner = side == 0 ? .05f : -.05f;
                    var sole = new[]
                    {
                        new Vector3(0, -.1f, -.15f), new Vector3(0, -.1f, .1f),
                        new Vector3(inner, -.1f, .1f), new Vector3(-inner, -.1f, .1f)
                    };
                    var tip = new Vector3(0, -.1f, .15f);
                    if (boxSole)
                    {
                        // Flat heel/toe edges have two equally valid extrema. Calibration
                        // must pick the same corner after moving/rotating the whole actor.
                        sole = new[]
                        {
                            new Vector3(-.05f, -.1f, -.15f), new Vector3(0, -.1f, .15f),
                            new Vector3(inner, -.1f, .15f), new Vector3(-inner, -.1f, .15f)
                        };
                    }
                    if (hasToes)
                    {
                        var toesRole = side == 0 ? BoneRole.LeftToes : BoneRole.RightToes;
                        var toes = new GameObject(toesRole.ToString()).transform;
                        toes.SetParent(bones[side], false);
                        toes.localPosition = bones[side].InverseTransformVector(root.transform.TransformVector(new Vector3(0, -.02f, toesMode == 2 && side == 1 ? .175f : .075f)));
                        bones[side + 2] = toes;
                        if (toesMode != 1 || side == 0)
                            mappings.Add(new BoneDefinition(toesRole, footPath + "/" + toesRole, toes.localPosition, toes.localRotation));
                        var helper = new GameObject("Unmapped toe deformation helper").transform;
                        helper.SetParent(toes, false);
                        bones[side + 4] = helper;
                        if (toesMode == 0)
                        {
                            sole[1] = new Vector3(0, -.1f, .075f);
                            sole[2] = new Vector3(inner, -.1f, .075f);
                            sole[3] = new Vector3(-inner, -.1f, .075f);
                        }
                    }

                    // Collinear extra edge vertices make a box-like prism; the four unique extrema stay unambiguous.
                    var rim = boxSole
                        ? new[]
                        {
                            new Vector3(-.05f, -.1f, -.15f), new Vector3(.05f, -.1f, -.15f),
                            new Vector3(-.05f, -.1f, .15f), new Vector3(.05f, -.1f, .15f),
                            new Vector3(-.04f, -.1f, -.12f), new Vector3(.04f, -.1f, -.12f)
                        }
                        : new[] { sole[0], tip, sole[2], sole[3], new Vector3(-.04f, -.1f, -.12f), new Vector3(.04f, -.1f, -.12f) };
                    foreach (float lift in new[] { 0f, .08f })
                        foreach (var p in rim)
                        {
                            vertices.Add(root.transform.InverseTransformPoint(bones[side].position) + p + Vector3.up * lift);
                            int boneIndex = side;
                            if (hasToes)
                                boneIndex = p.z > 0 ? side + 4 : side + 6;
                            else if (boxSole && p.z > 0)
                                boneIndex = 1 - side; // Deliberately wrong-side weights: side comes from the body midline.
                            weights.Add(new BoneWeight { boneIndex0 = boneIndex, weight0 = 1 });
                        }
                    if (hasToes)
                    {
                        // A few ankle vertices weighted to Foot must not become the heel
                        // merely because they extend behind the real contact surface.
                        vertices.Add(root.transform.InverseTransformPoint(bones[side].position) + new Vector3(0, -.04f, -.6f));
                        weights.Add(new BoneWeight { boneIndex0 = side + 6, weight0 = 1 });
                    }
                    if (!hasToes || toesMode != 0)
                    {
                        // Independent polygon-moment values for the known forefoot shapes.
                        float ballForward = boxSole ? .075f : 41f / 636f;
                        float halfWidth = boxSole ? .05f : 677f / 13992f;
                        sole[1] = new Vector3(0, -.1f, ballForward);
                        sole[2] = new Vector3(side == 0 ? halfWidth : -halfWidth, -.1f, ballForward);
                        sole[3] = new Vector3(side == 0 ? -halfWidth : halfWidth, -.1f, ballForward);
                    }
                    expected[side] = sole.Select(p => bones[side].InverseTransformVector(root.transform.TransformVector(p))).ToArray();
                }
                mesh.SetVertices(vertices);
                mesh.boneWeights = weights.ToArray();
                mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
                mesh.triangles = new[] { 0, 1, 2, 12, 13, 14 };
                mesh.RecalculateBounds();
                var skin = root.AddComponent<SkinnedMeshRenderer>();
                skin.bones = bones;
                skin.rootBone = root.transform;
                skin.sharedMesh = mesh;
                definition.Configure(mappings, "synthetic-two-foot");
                root.transform.localScale = Vector3.one * scale;
                if (unreadable)
                    mesh.UploadMeshData(true);
                string before = JsonUtility.ToJson(definition);
                var report = SolePointCalibrator.Calibrate(root, definition);
                Assert.That(report.Success, Is.True, string.Join("; ", report.Warnings));
                Assert.That(report.Feet.Count, Is.EqualTo(2));
                if (toesMode == 2)
                    Assert.That(report.Warnings.Any(warning => warning.Contains(root.name) && warning.Contains("Left=") && warning.Contains("Right=")), Is.True);
                for (int side = 0; side < 2; side++)
                {
                    var role = side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot;
                    var foot = report.Feet.Single(f => f.Role == role);
                    Assert.That(foot.VertexCount, Is.EqualTo(hasToes ? 13 : 12));
                    Assert.That(foot.ToeFromJoint, Is.EqualTo(hasToes && toesMode == 0));
                    Assert.That(foot.SoleVertexCount, Is.EqualTo(6));
                    Assert.That(foot.Points.Length, Is.EqualTo(4));
                    for (int point = 0; point < 4; point++)
                        Assert.That(Vector3.Distance(foot.Points[point], expected[side][point]), Is.LessThan(1e-3f), role + " point " + point);
                }
                root.transform.SetPositionAndRotation(new Vector3(-4, 3, 5), Quaternion.Euler(-9, 71, 16));
                var moved = SolePointCalibrator.Calibrate(root, definition);
                Assert.That(moved.Success, Is.True, string.Join("; ", moved.Warnings));
                foreach (var first in report.Feet)
                {
                    var next = moved.Feet.Single(foot => foot.Role == first.Role);
                    for (int point = 0; point < 4; point++)
                        Assert.That(Vector3.Distance(first.Points[point], next.Points[point]), Is.LessThan(1e-3f),
                            first.Role + " point " + point + " changed after actor transform");
                }
                Assert.That(JsonUtility.ToJson(definition), Is.EqualTo(before));
                Assert.That(mesh.isReadable, Is.EqualTo(!unreadable));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(definition);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        private static BoneDefinition Bone() => new BoneDefinition(BoneRole.LeftFoot, "Foot", Vector3.zero, Quaternion.identity);
        private static Vector3[] Points() => new[]
        {
            new Vector3(0, -.1f, -.15f), new Vector3(0, -.1f, .15f),
            new Vector3(.05f, -.1f, .1f), new Vector3(-.05f, -.1f, .1f)
        };
        private static void Near(Vector3 actual, Vector3 expected) => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-4f));
    }
}
