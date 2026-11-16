using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Baked;
using UHPA.Editor.Calibration;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class ArmClearanceTests
    {
        [TestCase(.32f, true)]
        [TestCase(.38f, true)]
        [TestCase(.9f, false)]
        public void TunicExcludesShoulderAndArmVerticesAndRespectsPoseLimit(float halfWidth, bool attainable)
        {
            using (var rig = new HumanoidTestRig())
            {
                var mesh = new Mesh { name = "Owned synthetic tunic" };
                try
                {
                    var root = rig.Root.transform;
                    var descendant = new GameObject("Unmapped hand deformation bone").transform;
                    descendant.SetParent(rig.Binding[BoneRole.LeftHand], false);
                    var leftShoulder = new GameObject("Mapped left shoulder").transform;
                    var rightShoulder = new GameObject("Mapped right shoulder").transform;
                    leftShoulder.SetParent(root, false); rightShoulder.SetParent(root, false);
                    leftShoulder.localPosition = new Vector3(-.15f, 1.5f, 0);
                    rightShoulder.localPosition = new Vector3(.15f, 1.5f, 0);
                    rig.Definition.Configure(rig.Definition.Bones.Concat(new[]
                    {
                        new BoneDefinition(BoneRole.LeftShoulder, leftShoulder.name, leftShoulder.localPosition, leftShoulder.localRotation),
                        new BoneDefinition(BoneRole.RightShoulder, rightShoulder.name, rightShoulder.localPosition, rightShoulder.localRotation)
                    }), "shoulder-exclusion-fixture");
                    var bones = new[] { rig.Binding[BoneRole.Hips], descendant, rig.Binding[BoneRole.RightHand], leftShoulder, rightShoulder };
                    var vertices = new List<Vector3>();
                    var weights = new List<BoneWeight>();
                    // Eight rings make the independent expected bound exact in every band.
                    for (int band = 0; band < 8; band++)
                        foreach (float x in new[] { -halfWidth, halfWidth })
                            foreach (float z in new[] { -.25f, .25f })
                            {
                                vertices.Add(new Vector3(x, 1.5f - band * .11f, z));
                                weights.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1 });
                            }
                    // Arm geometry is wider than the tunic, but must not influence its own side.
                    vertices.Add(new Vector3(-2, 1.2f, 0));
                    vertices.Add(new Vector3(2, 1.2f, 0));
                    weights.Add(new BoneWeight { boneIndex0 = 1, weight0 = 1 });
                    weights.Add(new BoneWeight { boneIndex0 = 2, weight0 = 1 });
                    // Clavicle/shoulder skin is arm geometry even when it is not a child of UpperArm.
                    vertices.Add(new Vector3(-2, 1.2f, .1f));
                    vertices.Add(new Vector3(2, 1.2f, .1f));
                    weights.Add(new BoneWeight { boneIndex0 = 3, weight0 = 1 });
                    weights.Add(new BoneWeight { boneIndex0 = 4, weight0 = 1 });
                    // Hips-weighted chest patches lie inside the first band's nominal half-width,
                    // but above the armpit. Both vertex and triangle paths must discard them.
                    float armReach = HumanoidMeasurements.Capture(rig.Binding).LeftArm.Reach;
                    float aboveArmpit = 1.5f - .15f * armReach + .25f * .85f * armReach / 7;
                    int aboveArmpitStart = vertices.Count;
                    foreach (float side in new[] { -1f, 1f })
                        foreach (var point in new[] { new Vector3(side * 2, aboveArmpit, -.05f),
                            new Vector3(side * 1.95f, aboveArmpit, .05f), new Vector3(side * 2, aboveArmpit, .1f) })
                        {
                            vertices.Add(point);
                            weights.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1 });
                        }
                    mesh.SetVertices(vertices);
                    mesh.boneWeights = weights.ToArray();
                    mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
                    var triangles = new List<int>();
                    for (int band = 0; band < 7; band++)
                        for (int edge = 0; edge < 4; edge++)
                        {
                            int a = band * 4 + edge, b = band * 4 + (edge + 1) % 4;
                            triangles.AddRange(new[] { a, b, a + 4, b, b + 4, a + 4 });
                        }
                    triangles.AddRange(new[] { aboveArmpitStart, aboveArmpitStart + 1, aboveArmpitStart + 2,
                        aboveArmpitStart + 3, aboveArmpitStart + 4, aboveArmpitStart + 5 });
                    mesh.triangles = triangles.ToArray();
                    mesh.RecalculateBounds();
                    var skin = rig.Root.AddComponent<SkinnedMeshRenderer>();
                    skin.bones = bones; skin.rootBone = root; skin.sharedMesh = mesh;
                    string before = JsonUtility.ToJson(rig.Definition);
                    var report = ArmClearanceCalibrator.Calibrate(rig.Root, rig.Definition);
                    Assert.That(report.Success, Is.True, string.Join("; ", report.Warnings));
                    Assert.That(JsonUtility.ToJson(rig.Definition), Is.EqualTo(before));
                    var measurements = HumanoidMeasurements.Capture(rig.Binding);
                    Assert.That(report.Left.BandHeights[0], Is.EqualTo(1.5f - .15f * measurements.LeftArm.Reach).Within(1e-5f));
                    Assert.That(report.Right.BandHeights[0], Is.EqualTo(1.5f - .15f * measurements.RightArm.Reach).Within(1e-5f));
                    Assert.That(report.Left.Lateral[0], Is.EqualTo(halfWidth).Within(1e-4f), "Above-armpit chest patch must not enter the top band.");
                    Assert.That(report.Right.Lateral[0], Is.EqualTo(halfWidth).Within(1e-4f), "Above-armpit chest patch must not enter the top band.");
                    rig.Definition.SetArmClearance(report.Left, report.Right);
                    using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                    {
                        var source = new UHPAGaitMotionSource(baked, UHPAGaitSettings.Default);
                        source.SetInput(Input());
                        var pose = new UHPAPoseInput();
                        source.Fill(ref pose, 1f / 60f);
                        Check(source.Output.LeftHand, baked.Body.LeftArm, -1, halfWidth, attainable);
                        Check(source.Output.RightHand, baked.Body.RightArm, 1, halfWidth, attainable);
                        for (int i = 0; i < 32; i++) source.Fill(ref pose, 1f / 60f);
                        long beforeAllocation = GC.GetAllocatedBytesForCurrentThread();
                        for (int i = 0; i < 1000; i++) source.Fill(ref pose, 1f / 60f);
                        long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeAllocation;
                        Assert.That(allocated, Is.Zero, "Calibrated idle source must not allocate after warmup.");
                        foreach (var profile in new[] { baked.Body.LeftArmClearance, baked.Body.RightArmClearance })
                            Assert.That(profile.Sample(1.2f).x, Is.EqualTo(halfWidth).Within(1e-4f));
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
            }
        }

        [Test]
        public void UncalibratedArmsUseTheSegmentConstructionAndPassTheirActualElbowHint()
        {
            using (var rig = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            {
                var source = new UHPAGaitMotionSource(baked, UHPAGaitSettings.Default);
                source.SetInput(Input());
                var pose = new UHPAPoseInput();
                source.Fill(ref pose, 1f / 60f);
                foreach (bool left in new[] { true, false })
                {
                    var arm = left ? baked.Body.LeftArm : baked.Body.RightArm;
                    var hand = left ? source.Output.LeftHand : source.Output.RightHand;
                    var target = left ? pose.LeftArm : pose.RightArm;
                    CheckSegments(arm, hand.TargetInRoot, hand.ElbowInRoot, left ? -1 : 1,
                        hand.ShoulderRadians, hand.ElbowRadians);
                    Assert.That(math.distance(target.BendHint, hand.ElbowInRoot - arm.UpperReference), Is.LessThan(1e-6f));
                }
            }
        }

        [TestCase(15f, -35f)] [TestCase(15f, 0f)] [TestCase(15f, 35f)]
        [TestCase(85f, -35f)] [TestCase(85f, 0f)] [TestCase(85f, 35f)]
        public void SegmentConstructionPreservesLengthsAndNeverPullsTheForearmInward(float elbowDegrees, float swingDegrees)
        {
            foreach (float side in new[] { -1f, 1f })
            foreach (float width in new[] { 0f, .32f, .9f })
            {
                // Populate only metric data: this regression runs without a scene or Unity native calls.
                object boxed = default(UHPALimbData);
                void Set(string field, object value) => typeof(UHPALimbData).GetField(field).SetValue(boxed, value);
                Set(nameof(UHPALimbData.UpperLength), .35f);
                Set(nameof(UHPALimbData.LowerLength), .30f);
                Set(nameof(UHPALimbData.Reach), .65f);
                Set(nameof(UHPALimbData.UpperReference), new float3(side * .25f, 1.5f, 0));
                var arm = (UHPALimbData)boxed;
                UHPArmClearanceData profile = default;
                if (width > 0)
                    profile = new UHPArmClearanceData(new ArmClearanceProfile(
                        Enumerable.Range(0, 8).Select(i => 1.4f - i * .08f).ToArray(),
                        Enumerable.Repeat(width, 8).ToArray(), Enumerable.Repeat(.25f, 8).ToArray(), Enumerable.Repeat(-.25f, 8).ToArray()));
                ArmClearanceTargets.Resolve(arm, profile, side, 0, .29f,
                    math.radians(swingDegrees), math.radians(elbowDegrees), out var hand, out var elbow);
                CheckSegments(arm, hand, elbow, side, math.radians(swingDegrees), math.radians(elbowDegrees));
                float3 upper = elbow - arm.UpperReference;
                float angle = math.degrees(math.acos(math.clamp(-upper.y / math.length(upper), -1, 1)));
                if (swingDegrees == 0)
                    Assert.That(angle, Is.LessThan(35f));
                if (profile.IsCalibrated)
                    for (int point = 0; point <= 8; point++)
                    {
                        float3 sample = math.lerp(elbow, hand, point / 8f);
                        float3 bound = profile.Sample(sample.y);
                        float outside = math.max(0, math.max(sample.z - bound.y, bound.z - sample.z));
                        float gap = math.max(0, side * sample.x - bound.x);
                        float separation = math.length(new float2(gap, outside));
                        if (separation < .07f * arm.Reach - 1e-5f)
                            Assert.That(angle, Is.GreaterThanOrEqualTo(34.3f), "Only the anatomical cap may limit silhouette clearance.");
                        if (width == .32f && swingDegrees == 0)
                            Assert.That(separation, Is.GreaterThanOrEqualTo(.07f * arm.Reach - 1e-5f), "Attainable clearance must hold along the entire forearm.");
                    }
                if (swingDegrees == 35 && elbowDegrees == 85)
                    Assert.That(hand.z, Is.GreaterThan(arm.UpperReference.z), "The forward run peak must place the hand ahead of the shoulder.");
            }
        }

        [TestCase(.01f)] [TestCase(1f)] [TestCase(2.5f)]
        public void BakedPalmAxesPreserveNormalThumbAndMedialUnderImportedBoneRotations(float scale)
        {
            using (var fixture = new HumanoidTestRig(scale))
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
                foreach (bool left in new[] { true, false })
                {
                    float side = left ? -1 : 1;
                    var arm = left ? baked.Body.LeftArm : baked.Body.RightArm;
                    foreach (var axis in new[] { arm.PalmNormalLocal, arm.PalmThumbAxisLocal, arm.PalmInnerAxisLocal })
                        Assert.That(math.length(axis), Is.EqualTo(1).Within(1e-5f));
                    Assert.That(math.abs(math.dot(arm.PalmNormalLocal, arm.PalmThumbAxisLocal)), Is.LessThan(1e-5f));
                    float3 forearm = math.normalize(arm.EndReference - arm.MiddleReference);
                    float3 expectedNormal = math.normalize(new float3(0, -1, 0) - forearm * math.dot(new float3(0, -1, 0), forearm));
                    float3 normal = math.mul(arm.EndRotationInRoot, arm.PalmNormalLocal);
                    float3 thumb = math.mul(arm.EndRotationInRoot, arm.PalmThumbAxisLocal);
                    float3 inner = math.mul(arm.EndRotationInRoot, arm.PalmInnerAxisLocal);
                    Assert.That(math.distance(normal, expectedNormal), Is.LessThan(1e-5f));
                    Assert.That(math.distance(thumb, side * math.normalize(math.cross(normal, forearm))), Is.LessThan(1e-5f));
                    float3 medial = new float3(-side, 0, 0);
                    Assert.That(math.distance(inner, medial), Is.LessThan(1e-5f));
                }
        }

        [TestCase(0, .01f)] [TestCase(0, 1f)] [TestCase(0, 2.5f)]
        [TestCase(1, 1f)] [TestCase(2, 1f)] [TestCase(3, 1f)] [TestCase(4, 1f)]
        public void PalmBakeUsesDigitPlaneAndVolarSignRatherThanRootDown(int layout, float scale)
        {
            using (var fixture = new HumanoidTestRig(scale))
            {
                foreach (bool left in new[] { true, false })
                {
                    float side = left ? -1 : 1;
                    var hand = fixture.Binding[left ? BoneRole.LeftHand : BoneRole.RightHand];
                    var elbow = fixture.Binding[left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                    Vector3 finger = new Vector3(.9f, .3f, -.1f).normalized;
                    Vector3 lateral = Vector3.ProjectOnPlane(Vector3.forward, finger).normalized;
                    if (layout == 3)
                    {
                        finger = Vector3.up; // This fixture's unmapped hand primary is local Y.
                        if (Vector3.Dot(hand.TransformDirection(finger), hand.position - elbow.position) < 0) finger = -finger;
                        lateral = Vector3.forward;
                    }
                    Transform Add(string name, Vector3 offset, Transform parent = null)
                    {
                        var joint = new GameObject(name).transform;
                        joint.SetParent(parent == null ? hand : parent, false);
                        joint.localPosition = offset * .1f;
                        return joint;
                    }
                    // Thumb comes first, as it does on the real Mixamo hierarchy.
                    var thumb = Add(layout == 1 ? "pollex_01" : layout == 2 || layout == 4 ? "digit_A" : "mixamorig:LeftHandThumb1",
                        finger * .35f + lateral * .6f);
                    if (layout != 3)
                    {
                        Add(layout == 4 ? "digit_B" : "HandIndex1", finger + lateral * .2f);
                        Add(layout == 4 ? "digit_C" : "HandMiddle1", finger);
                        Add(layout == 4 ? "digit_D" : "HandRing1", finger - lateral * .2f);
                        // Distal offsets must not influence the palm plane at the wrist.
                        Add(layout == 1 ? "pollex_02" : layout == 2 || layout == 4 ? "digit_end" : "HandThumb2", new Vector3(4, -7, 3), thumb);
                    }
                    using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
                    {
                        var arm = left ? baked.Body.LeftArm : baked.Body.RightArm;
                        Vector3 expected = side * Vector3.Cross(finger, lateral).normalized;
                        // Unit vectors: 1e-3 is 0.06 deg; tiny-scale (0.01) rigs lose ~1e-4 to float rounding.
                        Assert.That(Vector3.Distance((Vector3)arm.PalmNormalLocal, expected), Is.LessThan(1e-3f));
                        Assert.That(Vector3.Distance((Vector3)arm.PalmThumbAxisLocal, lateral), Is.LessThan(1e-3f));
                    }
                }
            }
        }

        [TestCase(-1f)] [TestCase(1f)]
        public void FingersDownAndThumbForwardDefineAMedialVolarNormal(float side)
        {
            Vector3 normal = side * Vector3.Cross(Vector3.down, Vector3.forward);
            Assert.That(normal, Is.EqualTo(-side * Vector3.right));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void PalmTwistFacesMediallyWithoutChangingLongitudinalAxisUnderCarriedAndRootRotations(int frame)
        {
            quaternion carried = frame == 0 ? quaternion.identity : frame == 1
                ? quaternion.EulerXYZ(.15f, -.2f, .06f) : quaternion.EulerXYZ(-.1f, .18f, -.04f);
            quaternion root = quaternion.EulerXYZ(.3f, .7f, -.2f);
            foreach (float side in new[] { -1f, 1f })
            foreach (bool forwardForearm in new[] { false, true })
            {
                quaternion lowerBind = quaternion.EulerXYZ(.7f, -.6f, 1.2f);
                quaternion handBind = quaternion.EulerXYZ(-.3f, .8f, -.5f);
                float3 bindForearm = math.normalize(new float3(side * .35f, -.25f, .05f));
                float3 medial = new float3(-side, 0, 0);
                float3 bindNormal = math.normalize(new float3(0, -1, 0) - bindForearm * math.dot(new float3(0, -1, 0), bindForearm));
                if (math.dot(bindNormal, medial) < 0) bindNormal = -bindNormal;
                float3 bindThumb = side * math.normalize(math.cross(bindNormal, bindForearm));
                object boxed = default(UHPALimbData);
                void Set(string field, object value) => typeof(UHPALimbData).GetField(field).SetValue(boxed, value);
                Set(nameof(UHPALimbData.MiddleRotationInRoot), lowerBind);
                Set(nameof(UHPALimbData.EndRotationRelativeToMiddle), math.mul(math.inverse(lowerBind), handBind));
                Set(nameof(UHPALimbData.LowerAxisLocal), math.rotate(math.inverse(lowerBind), bindForearm));
                Set(nameof(UHPALimbData.PalmNormalLocal), math.rotate(math.inverse(handBind), bindNormal));
                Set(nameof(UHPALimbData.PalmThumbAxisLocal), math.rotate(math.inverse(handBind), bindThumb));
                Set(nameof(UHPALimbData.PalmInnerAxisLocal), math.rotate(math.inverse(handBind), medial));
                var arm = (UHPALimbData)boxed;
                float3 elbow = new float3(side * .04f, -.33f, .02f);
                float3 hand = elbow + (forwardForearm ? new float3(side * .05f, -.1f, .3f) : new float3(side * .05f, -.3f, .1f));
                quaternion relative = PalmOrientation.ToLowerRelative(arm, elbow, hand, carried, side);
                quaternion incomingLower = math.mul(carried, lowerBind);
                float3 axis = math.normalize(math.rotate(carried, hand - elbow));
                quaternion solvedLower = math.mul(BurstTwoSegmentSolver.FromToRotation(
                    math.rotate(incomingLower, arm.LowerAxisLocal), axis), incomingLower);
                quaternion solvedHand = math.mul(solvedLower, relative);
                float3 normal = math.rotate(solvedHand, arm.PalmNormalLocal);
                float3 desired = math.normalize(medial - axis * math.dot(medial, axis));
                Assert.That(math.distance(normal, desired), Is.LessThan(1e-5f), "Palm normal must face projected root-medial.");
                float3 localLongitudinal = math.rotate(math.inverse(handBind), bindForearm);
                Assert.That(math.distance(math.rotate(solvedHand, localLongitudinal), axis), Is.LessThan(1e-5f),
                    "Wrist twist must preserve the longitudinal hand axis.");
                float3 thumb = math.rotate(solvedHand, arm.PalmThumbAxisLocal);
                Assert.That(math.distance(thumb, side * math.normalize(math.cross(normal, axis))), Is.LessThan(1e-5f));
                if (forwardForearm)
                    Assert.That(thumb.y, Is.GreaterThan(.8f), "A forward forearm with medial palm must keep the thumb up.");
                float medialAngle = math.degrees(math.acos(math.clamp(math.dot(math.rotate(root, normal), math.rotate(root, medial)), -1, 1)));
                Assert.That(medialAngle, Is.LessThan(35f));
                for (int i = 0; i < 32; i++) relative = PalmOrientation.ToLowerRelative(arm, elbow, hand, carried, side);
                long beforeAllocation = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 1000; i++) relative = PalmOrientation.ToLowerRelative(arm, elbow, hand, carried, side);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeAllocation;
                Assert.That(allocated, Is.Zero, "Palm orientation must allocate nothing after warmup.");
                Assert.That(math.all(math.isfinite(relative.value)), Is.True);
            }
        }

        private static void CheckSegments(UHPALimbData arm, float3 hand, float3 elbow,
            float side, float swing, float requestedElbow)
        {
            float3 upper = elbow - arm.UpperReference;
            float3 lower = hand - elbow;
            Assert.That(math.length(upper), Is.EqualTo(arm.UpperLength).Within(1e-5f));
            Assert.That(math.length(lower), Is.EqualTo(arm.LowerLength).Within(1e-5f));
            Assert.That(math.abs(upper.x / arm.UpperLength - lower.x / arm.LowerLength), Is.LessThan(1e-5f),
                "Root-X elbow flexion preserves the segment directions' lateral component.");
            Assert.That(side * (hand.x - elbow.x), Is.GreaterThanOrEqualTo(-1e-6f), "The forearm must never point inward.");
            float upperPitch = math.atan2(upper.z, -upper.y);
            Assert.That(upperPitch, Is.EqualTo(math.radians(5) + swing).Within(1e-5f));
            float rotation = math.atan2(upper.z * lower.y - upper.y * lower.z, math.dot(upper.yz, lower.yz));
            Assert.That(rotation, Is.GreaterThanOrEqualTo(requestedElbow - 1e-5f));
            float requestedDistance = math.length(upper + math.mul(quaternion.RotateX(-requestedElbow), upper / arm.UpperLength) * arm.LowerLength);
            if (requestedDistance <= UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach + 1e-6f)
                Assert.That(rotation, Is.EqualTo(requestedElbow).Within(1e-5f), "Keep requested flexion whenever the reach reserve permits it.");
            else
                Assert.That(math.length(hand - arm.UpperReference), Is.EqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach).Within(1e-5f), "Increase flexion only enough to preserve the reach reserve.");
            Assert.That(math.length(hand - arm.UpperReference), Is.LessThanOrEqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach + 1e-6f));
        }

        private static void Check(UHPAHandGaitOutput hand, UHPALimbData arm, float side, float halfWidth, bool attainable)
        {
            float clearance = .07f * arm.Reach;
            if (attainable)
            {
                Assert.That(side * hand.TargetInRoot.x, Is.GreaterThanOrEqualTo(halfWidth + clearance - 1e-4f));
                Assert.That(side * hand.ElbowInRoot.x, Is.GreaterThanOrEqualTo(halfWidth + clearance - 1e-4f));
            }
            float3 upper = hand.ElbowInRoot - arm.UpperReference;
            float rootDownAngle = math.degrees(math.acos(math.clamp(-upper.y / math.length(upper), -1, 1)));
            Assert.That(rootDownAngle, Is.LessThan(35f));
            float3 line = hand.TargetInRoot - arm.UpperReference;
            float3 bend = upper - line * math.dot(upper, line) / math.lengthsq(line);
            Assert.That(bend.z, Is.LessThan(0), "The elbow must bend behind the shoulder-hand line.");
            Assert.That(side * (hand.TargetInRoot.x - hand.ElbowInRoot.x), Is.GreaterThanOrEqualTo(-1e-5f), "The forearm must never point inward.");
            if (!attainable)
                Assert.That(rootDownAngle, Is.GreaterThan(34.3f), "Impossible clothing clearance must stop at the pose cap.");
            Assert.That(math.distance(hand.TargetInRoot, arm.UpperReference), Is.LessThanOrEqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach + 1e-6f));
        }
        private static UHPAGaitInput Input() => new UHPAGaitInput
        {
            RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
            SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
            DeltaTime = 1f / 60f
        };
    }
}
