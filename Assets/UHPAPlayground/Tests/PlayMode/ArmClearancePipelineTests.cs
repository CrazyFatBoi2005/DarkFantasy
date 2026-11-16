#if UNITY_EDITOR
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Baked;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    [PrebuildSetup("UHPA.Playground.Tests.ArmClearancePlayModeSetup")]
    [PostBuildCleanup("UHPA.Playground.Tests.ArmClearancePlayModeSetup")]
    public sealed class ArmClearancePipelineTests
    {
        [TestCase("GloomSprout", false)] [TestCase("GloomSprout", true)]
        [TestCase("zombie-rigged", false)] [TestCase("zombie-rigged", true)]
        [TestCase("IndependentMannequin", false)] [TestCase("IndependentMannequin", true)]
        public void WalkingAndRunningArmsKeepForearmsOutwardWithForwardRunPeak(string body, bool running)
        {
            string path = "Assets/UHPAPlayground/Tests/Generated/ArmClearance-" + body + "-Play.asset";
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab");
            Assert.That(definition, Is.Not.Null, "EditMode prebuild setup must prepare throwaway calibrated candidates.");
            Assert.That(prefab, Is.Not.Null);
            var actor = Object.Instantiate(prefab);
            try
            {
                actor.SetActive(false);
                var visual = actor.transform.Find("Visual");
                Assert.That(visual, Is.Not.Null);
                Assert.That(RigBinder.TryBind(visual, definition, out var binding, out _), Is.True);
                // Lab fixtures ship in reference pose. Binding before animation captures its bind frame.
                var palmReference = IndependentPalmMeasurement.CaptureDigitlessReference(binding);
                var character = visual.gameObject.AddComponent<UHPACharacter>();
                character.Initialize(definition);
                character.AutomaticUpdate = false;
                actor.SetActive(true);
                // RigData exists only after OnEnable binds the character.
                IndependentPalmMeasurement.ReportAxes(binding, character.RigData.Body.LeftArm, character.RigData.Body.RightArm, palmReference);
                Assert.That(character.Graph, Is.Not.Null);
                character.Graph.SetManualUpdate(true);
                var baked = character.RigData.Body;
                Assert.That(baked.LeftArmClearance.IsCalibrated, Is.True);
                Assert.That(baked.RightArmClearance.IsCalibrated, Is.True);
                var source = new UHPAGaitMotionSource(character.RigData, UHPAGaitSettings.Default);
                character.SetMotionSource(source);
                const float dt = 1f / 60f;
                var peakSwing = new[] { float.NegativeInfinity, float.NegativeInfinity };
                var forwardAtPeak = new float[2];
                var minimumForearmLateral = new[] { float.PositiveInfinity, float.PositiveInfinity };
                var minimumUpperPitch = new[] { float.PositiveInfinity, float.PositiveInfinity };
                var maximumUpperPitch = new[] { float.NegativeInfinity, float.NegativeInfinity };
                var maximumPalmAngle = new float[2];
                var minimumPlannedPitch = new[] { float.PositiveInfinity, float.PositiveInfinity };
                var maximumPlannedPitch = new[] { float.NegativeInfinity, float.NegativeInfinity };
                for (int frame = 0; frame < 180; frame++)
                {
                    float speed = math.sqrt((running ? .8f : .2f) * 9.81f * baked.MinimumLegReach);
                    visual.position += visual.forward * speed * dt;
                    var input = new UHPAGaitInput
                    {
                        RootPosition = visual.position, RootRotation = visual.rotation,
                        ActualVelocity = (float3)visual.forward * speed, DeltaTime = dt,
                        Running = running ? (byte)1 : (byte)0,
                        GroundPoint = new float3(visual.position.x, 0, visual.position.z),
                        GroundNormal = new float3(0, 1, 0), Grounded = 1, HasGroundedSample = 1,
                        SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity
                    };
                    source.SetInput(input);
                    character.Tick(dt);
                    character.Graph.Evaluate(dt);
                    foreach (bool left in new[] { true, false })
                    {
                        float side = left ? -1 : 1;
                        var arm = left ? baked.LeftArm : baked.RightArm;
                        var profile = left ? baked.LeftArmClearance : baked.RightArmClearance;
                        var shoulder = binding[left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm];
                        var elbow = binding[left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                        var hand = binding[left ? BoneRole.LeftHand : BoneRole.RightHand];
                        float midline = (baked.LeftArm.UpperReference.x + baked.RightArm.UpperReference.x) * .5f;
                        // Remove the evaluated shoulder translation and carried torso rotation: the
                        // silhouette and targets share the same bind-root body frame.
                        quaternion carried = math.mul(math.mul(quaternion.RotateY(source.Output.TorsoCounterYawRadians),
                            quaternion.RotateX(source.Output.TorsoLeanRadians)), source.Output.PelvisRotation);
                        var inverse = math.inverse(math.mul((quaternion)visual.rotation, carried));
                        float3 handLocal = arm.UpperReference + math.mul(inverse, (float3)(hand.position - shoulder.position));
                        float3 elbowLocal = arm.UpperReference + math.mul(inverse, (float3)(elbow.position - shoulder.position));
                        string sample = body + "/" + (left ? "L" : "R") + " frame=" + frame;
                        var planned = left ? source.Output.LeftHand : source.Output.RightHand;
                        int index = left ? 0 : 1;
                        if (!running)
                            maximumPalmAngle[index] = Mathf.Max(maximumPalmAngle[index], CheckPalmMedial(hand, visual, palmReference[left ? 0 : 1], side, sample));
                        if (frame >= 60)
                        {
                            Vector3 actualUpper = elbow.position - shoulder.position;
                            float foreAft = Mathf.Atan2(Vector3.Dot(actualUpper, visual.forward),
                                Vector3.Dot(actualUpper, -visual.up)) * Mathf.Rad2Deg;
                            minimumUpperPitch[index] = Mathf.Min(minimumUpperPitch[index], foreAft);
                            maximumUpperPitch[index] = Mathf.Max(maximumUpperPitch[index], foreAft);
                        }
                        float forearmLateral = side * Vector3.Dot(hand.position - elbow.position, visual.right);
                        minimumForearmLateral[index] = Mathf.Min(minimumForearmLateral[index], forearmLateral);
                        Assert.That(forearmLateral, Is.GreaterThanOrEqualTo(-.02f * arm.Reach),
                            sample + " actual forearm must not point inward toward the waist");
                        if (planned.ShoulderRadians > peakSwing[index])
                        {
                            peakSwing[index] = planned.ShoulderRadians;
                            forwardAtPeak[index] = Vector3.Dot(hand.position - shoulder.position, visual.forward);
                        }
                        float3 plannedUpper = planned.ElbowInRoot - arm.UpperReference;
                        if (frame >= 60)
                        {
                            float3 carriedUpper = math.rotate(carried, plannedUpper);
                            float foreAft = math.degrees(math.atan2(carriedUpper.z, -carriedUpper.y));
                            minimumPlannedPitch[index] = Mathf.Min(minimumPlannedPitch[index], foreAft);
                            maximumPlannedPitch[index] = Mathf.Max(maximumPlannedPitch[index], foreAft);
                        }
                        float plannedAngle = math.degrees(math.acos(math.clamp(-plannedUpper.y / math.length(plannedUpper), -1, 1)));
                        bool limitedByPose = plannedAngle >= 34.3f;
                        CheckBound(handLocal, profile, arm.Reach, midline, side, limitedByPose, sample + " hand");
                        CheckBound(elbowLocal, profile, arm.Reach, midline, side, limitedByPose, sample + " elbow");
                        // Also inspect the interior of the evaluated forearm, not just planner targets.
                        for (int point = 1; point < 4; point++)
                            CheckBound(math.lerp(elbowLocal, handLocal, point * .25f), profile,
                                arm.Reach, midline, side, limitedByPose, sample + " forearm");
                        Assert.That(Vector3.Distance(hand.position, shoulder.position),
                            Is.LessThanOrEqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach + 1e-4f), sample);
                    }
                    Assert.That(character.Diagnostics.ArmUnreachableCount, Is.Zero, body + " frame=" + frame);
                    Assert.That(character.Diagnostics.NonFiniteInputCount, Is.Zero);
                }
                Assert.That(character.Diagnostics.EvaluationCount, Is.GreaterThanOrEqualTo(180));
                Assert.That(source.State.Mode, Is.EqualTo(running ? UHPAGaitMode.Run : UHPAGaitMode.Walk));
                for (int index = 0; index < 2; index++)
                {
                    float foreAftRange = maximumUpperPitch[index] - minimumUpperPitch[index];
                    float plannedRange = maximumPlannedPitch[index] - minimumPlannedPitch[index];
                    TestContext.WriteLine(body + "/" + (running ? "run" : "walk") + "/" + (index == 0 ? "L" : "R")
                        + " minForearmLateral=" + minimumForearmLateral[index] + " m; forwardAtPeak=" + forwardAtPeak[index]
                        + " m; planned upperarm fore-aft min/max=" + minimumPlannedPitch[index] + "/" + maximumPlannedPitch[index]
                        + " degrees (range=" + plannedRange + "); actual min/max=" + minimumUpperPitch[index] + "/" + maximumUpperPitch[index]
                        + " degrees (range=" + foreAftRange + "); maxPalmMedialAngle=" + maximumPalmAngle[index] + " degrees");
                    Assert.That(plannedRange, Is.GreaterThanOrEqualTo(running ? 40f : 10f),
                        body + "/" + (running ? "run" : "walk") + " source upperarm fore-aft range");
                    Assert.That(foreAftRange, Is.GreaterThanOrEqualTo(running ? 40f : 10f),
                        body + "/" + (running ? "run" : "walk") + " actual upperarm fore-aft range");
                    if (running)
                    {
                        Assert.That(peakSwing[index], Is.GreaterThan(.1f), "The run must observe a forward arm swing peak.");
                        Assert.That(forwardAtPeak[index], Is.GreaterThan(0), "At forward run peak the evaluated hand must be ahead of the shoulder.");
                    }
                }
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [TestCase("GloomSprout")]
        [TestCase("zombie-rigged")]
        [TestCase("IndependentMannequin")]
        public void CalibratedIdleArmsHangBelowThirtyFiveDegreesAndElbowsBendBackward(string body)
        {
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(
                "Assets/UHPAPlayground/Tests/Generated/ArmClearance-" + body + "-Play.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab");
            Assert.That(definition, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            var actor = Object.Instantiate(prefab);
            try
            {
                actor.SetActive(false);
                var visual = actor.transform.Find("Visual");
                Assert.That(RigBinder.TryBind(visual, definition, out var binding, out _), Is.True);
                var palmReference = IndependentPalmMeasurement.CaptureDigitlessReference(binding);
                var character = visual.gameObject.AddComponent<UHPACharacter>();
                character.Initialize(definition);
                character.AutomaticUpdate = false;
                actor.SetActive(true);
                // RigData exists only after OnEnable binds the character.
                IndependentPalmMeasurement.ReportAxes(binding, character.RigData.Body.LeftArm, character.RigData.Body.RightArm, palmReference);
                Assert.That(character.Graph, Is.Not.Null);
                character.Graph.SetManualUpdate(true);
                var source = new UHPAGaitMotionSource(character.RigData, UHPAGaitSettings.Default);
                character.SetMotionSource(source);
                float maximumAngle = 0, maximumPalmAngle = 0;
                for (int frame = 0; frame < 60; frame++)
                {
                    source.SetInput(new UHPAGaitInput
                    {
                        RootPosition = visual.position, RootRotation = visual.rotation,
                        GroundPoint = new float3(visual.position.x, 0, visual.position.z),
                        GroundNormal = new float3(0, 1, 0), Grounded = 1, HasGroundedSample = 1,
                        SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                        DeltaTime = 1f / 60f
                    });
                    character.Tick(1f / 60f);
                    character.Graph.Evaluate(1f / 60f);
                    foreach (bool left in new[] { true, false })
                    {
                        var shoulder = binding[left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm];
                        var elbow = binding[left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                        var hand = binding[left ? BoneRole.LeftHand : BoneRole.RightHand];
                        Vector3 upper = elbow.position - shoulder.position;
                        Vector3 line = hand.position - shoulder.position;
                        float angle = Vector3.Angle(upper, -visual.up);
                        maximumAngle = Mathf.Max(maximumAngle, angle);
                        string sample = body + "/" + (left ? "L" : "R") + " idle frame=" + frame;
                        Assert.That(angle, Is.LessThan(35), sample);
                        Vector3 residual = upper - line * (Vector3.Dot(upper, line) / line.sqrMagnitude);
                        Assert.That(Vector3.Dot(residual, visual.forward), Is.LessThan(0),
                            sample + " elbow must bend behind the shoulder-hand line");
                        float side = left ? -1 : 1;
                        var arm = left ? character.RigData.Body.LeftArm : character.RigData.Body.RightArm;
                        float reach = arm.Reach;
                        maximumPalmAngle = Mathf.Max(maximumPalmAngle, CheckPalmMedial(hand, visual, palmReference[left ? 0 : 1], side, sample));
                        if (body == "GloomSprout")
                        {
                            IndependentPalmMeasurement.PosedNormal(hand, palmReference[left ? 0 : 1], side, out var thumb);
                            Assert.That(Vector3.Dot(thumb, visual.forward), Is.GreaterThan(.3f),
                                sample + " GloomSprout idle thumb must point forward");
                        }
                        Assert.That(side * Vector3.Dot(hand.position - elbow.position, visual.right), Is.GreaterThanOrEqualTo(-.02f * reach),
                            sample + " forearm must not point inward toward the waist");
                    }
                    Assert.That(character.Diagnostics.ArmUnreachableCount, Is.Zero);
                }
                TestContext.WriteLine(body + " maximum evaluated idle upperarm angle=" + maximumAngle
                    + " degrees; maxPalmMedialAngle=" + maximumPalmAngle + " degrees");
            }
            finally { Object.DestroyImmediate(actor); }
        }

        private static float CheckPalmMedial(Transform hand, Transform root, Vector3 digitlessReference, float side, string sample)
        {
            Vector3 normal = IndependentPalmMeasurement.PosedNormal(hand, digitlessReference, side, out _);
            Assert.That(normal.sqrMagnitude, Is.GreaterThan(.99f), sample + " requires a geometric unit palm normal");
            float angle = Vector3.Angle(normal, -side * root.right);
            Assert.That(angle, Is.LessThan(35f), sample + " palm normal must face medially");
            return angle;
        }

        private static void CheckBound(float3 point, UHPArmClearanceData profile, float reach,
            float midline, float side, bool limitedByPose, string sample)
        {
            float3 bound = profile.Sample(point.y);
            float outside = math.max(0, math.max(point.z - bound.y, bound.z - point.z));
            // Outside the front/back extent the arm may smoothly return toward the skeleton.
            // Distance to the extruded band remains separated even as lateral pressure relaxes.
            float lateralGap = math.max(0, side * (point.x - midline) - bound.x);
            float separation = math.length(new float2(lateralGap, outside));
            if (separation < .07f * reach - 2e-4f)
                Assert.That(limitedByPose, Is.True, sample + " must satisfy clearance whenever the anatomical pose cap permits it");
        }
    }
    // Deliberately uses posed joints, never the bake's geometry helper or PalmNormalLocal.
    internal static class IndependentPalmMeasurement
    {
        internal static Vector3[] CaptureDigitlessReference(RigBinding rig)
        {
            // LabHealthyDemo evaluates once during StartRun, so recover reference transforms
            // from the profile rather than capturing an already corrected wrist.
            Matrix4x4 BindMatrix(Transform joint)
            {
                if (joint == rig.Root) return rig.Root.localToWorldMatrix;
                Vector3 position = joint.localPosition;
                Quaternion rotation = joint.localRotation;
                foreach (var mapping in rig.Definition.Bones)
                    if (rig[mapping.Role] == joint) { position = mapping.RestPosition; rotation = mapping.RestRotation; break; }
                return BindMatrix(joint.parent) * Matrix4x4.TRS(position, rotation, joint.localScale);
            }
            Quaternion BindRotation(Transform joint)
            {
                if (joint == rig.Root) return rig.Root.rotation;
                Quaternion rotation = joint.localRotation;
                foreach (var mapping in rig.Definition.Bones)
                    if (rig[mapping.Role] == joint) { rotation = mapping.RestRotation; break; }
                return BindRotation(joint.parent) * rotation;
            }
            var result = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                var hand = rig[i == 0 ? BoneRole.LeftHand : BoneRole.RightHand];
                var elbow = rig[i == 0 ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                float side = i == 0 ? -1 : 1;
                var forearm = (BindMatrix(hand).MultiplyPoint3x4(Vector3.zero)
                    - BindMatrix(elbow).MultiplyPoint3x4(Vector3.zero)).normalized;
                var medial = -side * rig.Root.right;
                var normal = Vector3.ProjectOnPlane(-rig.Root.up, forearm);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.ProjectOnPlane(medial, forearm);
                normal.Normalize();
                if (Vector3.Dot(normal, medial) < -1e-5f) normal = -normal;
                result[i] = Quaternion.Inverse(BindRotation(hand)) * normal;
            }
            return result;
        }

        internal static void ReportAxes(RigBinding rig, UHPALimbData left, UHPALimbData right, Vector3[] reference)
        {
            for (int i = 0; i < 2; i++)
            {
                var hand = rig[i == 0 ? BoneRole.LeftHand : BoneRole.RightHand];
                var elbow = rig[i == 0 ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                float side = i == 0 ? -1 : 1;
                var oldNormal = hand.TransformDirection(reference[i]);
                var oldThumb = hand.InverseTransformDirection(side * Vector3.Cross(oldNormal, hand.position - elbow.position).normalized);
                var arm = i == 0 ? left : right;
                PosedNormal(hand, reference[i], side, out var thumb);
                TestContext.WriteLine(rig.Root.name + (i == 0 ? "/L" : "/R")
                    + " rule=" + (thumb.sqrMagnitude > 0 ? "finger/thumb geometry" : "digitless bind-pose fallback")
                    + " hand-local normal " + reference[i].ToString("F5") + " -> " + ((Vector3)arm.PalmNormalLocal).ToString("F5")
                    + "; thumb " + oldThumb.ToString("F5") + " -> " + ((Vector3)arm.PalmThumbAxisLocal).ToString("F5")
                    + "; inner=" + ((Vector3)arm.PalmInnerAxisLocal).ToString("F5"));
            }
        }

        internal static Vector3 PosedNormal(Transform hand, Vector3 digitlessReference, float side, out Vector3 thumbDirection)
        {
            Transform thumb = null;
            Vector3 fingerSum = Vector3.zero;
            int fingerCount = 0;
            foreach (var joint in hand.GetComponentsInChildren<Transform>(true))
            {
                if (joint == hand) continue;
                string name = joint.name.ToLowerInvariant();
                string parent = joint.parent == hand ? "" : joint.parent.name.ToLowerInvariant();
                bool IsThumb(string n) => n.Contains("thumb") || n.Contains("pollex");
                bool IsFinger(string n) => n.Contains("index") || n.Contains("middle")
                    || n.Contains("ring") || n.Contains("pinky") || n.Contains("little");
                if (IsThumb(name) && !IsThumb(parent)) thumb = joint;
                if (IsFinger(name) && !IsFinger(parent))
                {
                    fingerSum += joint.position - hand.position;
                    fingerCount++;
                }
            }
            thumbDirection = Vector3.zero;
            if (thumb == null && fingerCount == 0)
                return hand.TransformDirection(digitlessReference);
            Assert.That(thumb, Is.Not.Null, "A fingered test body must expose a thumb landmark");
            Assert.That(fingerCount, Is.GreaterThan(0), "A fingered test body must expose finger landmarks");
            var fingers = fingerSum.normalized;
            thumbDirection = Vector3.ProjectOnPlane(thumb.position - hand.position, fingers).normalized;
            var normal = side * Vector3.Cross(fingers, thumbDirection).normalized;
            Assert.That(normal.sqrMagnitude, Is.GreaterThan(.99f), "Posed digit landmarks must span the palm plane");
            return normal;
        }
    }

}
#endif
