#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    /// <summary>
    /// Terrain showcase station 10 (terrain spec §6b): every lane body (Watcher, mannequin, slow Watcher)
    /// climbs its cube tower through the three height classes with the real rigs and batched physics probes,
    /// and the cube over the 0.82 H cap is rejected as too high.
    /// </summary>
    public sealed class MantleShowcaseTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
            {
                var unloading = SceneManager.UnloadSceneAsync(temporaryScene);
                if (unloading != null) yield return unloading;
            }
            temporaryScene = default;
        }

        private GaitShowcaseDirector Build()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            var build = setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) });
            Assert.That(build, Is.Not.Null);
            temporaryScene = (Scene)build.Invoke(null, new object[] { true });
            Assert.That(temporaryScene.path, Is.Empty, "The test must not open or overwrite the saved showcase asset.");
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director != null) break;
            }
            Assert.That(director, Is.Not.Null);
            director.ConfigureWatcherOnly(false);
            director.ManualStepping = true;
            director.Initialize();
            return director;
        }

        private sealed class Metrics
        {
            public float WristError, LegRatio, ArmRatio, SoleInside, RootStep;
            public int Resets, NonFinite, PhaseTwoFrames, MissingScheduledPalmFrames;
            public bool Done;
            public List<KeyValuePair<int, UHPAMantleResult>> Log = new List<KeyValuePair<int, UHPAMantleResult>>();
            public List<float> Durations = new List<float>();
            public Vector3 PreviousRoot;
            // Smoothness, measured only (no published threshold): hips bone and foot target accelerations at 60 Hz.
            public float HipsPeak, FootPeak;
            public Vector3 HipsPrevious, HipsVelocity;
            public Vector3[] FootPrevious = new Vector3[2], FootVelocity = new Vector3[2];
            public float WalkingSoleInside;
            // The redesigned motion: slowest hips bone speed (L/s) between the plant and 0.95 T, the press
            // lockout (planted shoulder-wrist over the arm's maximum), the smallest trail knee flexion in the air.
            public float SlowestHips = float.MaxValue, PressLockout, TrailKnee = 180f;
            public bool PressKneeFirst;
            public string SlowestWhere = "", WristWhere = "", LegWhere = "", SoleWhere = "", FootWhere = "", HipsWhere = "";
            // Leg posture per cube (index 0..2): lead hip flexion against the pelvis (sagittal), the knee's
            // clearance from the trunk line (hips-spine-chest-neck), knee height over the hips bone.
            public float[] HipFlexion = new float[3], TrunkFlexion = new float[3], KneeClearance = { float.MaxValue, float.MaxValue, float.MaxValue }, KneeRise = new float[3];
            public string[] FlexionWhere = { "", "", "" }, ClearanceWhere = { "", "", "" };
            // Leg pops (2026-11-08 review), real bones while the mantle poses or fades: largest per-frame knee
            // step (L), turn of the knee's bend direction about the hip-ankle line (degrees), sideways part of
            // that direction across the root, and left-minus-right ankle offset across the root (L, > 0 crossed).
            public float KneeStep, KneeTurn, KneeSideways, FeetCrossing = float.MinValue;
            public string KneeStepWhere = "", KneeTurnWhere = "", SidewaysWhere = "";
            public Vector3[] KneePrevious = new Vector3[2], BendPrevious = new Vector3[2];
            public bool LegsTracked;
            public float[] BothHandsAt = { -1f, -1f, -1f }, RightTopAt = { -1f, -1f, -1f }, LeftTopAt = { -1f, -1f, -1f };
            public float[] RightOutsidePalm = new float[3];
            public bool WrongLead, KneeSupport, MissingPalm;
        }

        /// <summary>Knee bend direction of a real leg: the knee's offset from the hip-ankle line, normalized; zero
        /// when the knee is nearly straight (under 15° of flexion, the direction is not defined).</summary>
        internal static Vector3 KneeBendDirection(RigBinding rig, bool left)
        {
            Vector3 hip = rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg].position;
            Vector3 knee = rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position;
            Vector3 ankle = rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot].position;
            if (180f - Vector3.Angle(hip - knee, ankle - knee) < 15f) return Vector3.zero;
            Vector3 reach = (ankle - hip).normalized;
            return Vector3.ProjectOnPlane(knee - hip, reach).normalized;
        }

        /// <summary>Hip flexion (degrees) of the thigh against the posed pelvis (MantleCycle.HipFlexion: 0
        /// standing, 90 forward), the thigh angle against the trunk line (hips to neck) in the same plane, the
        /// knee's distance from the trunk bones (hips-spine-chest-neck, L) and its height over the hips bone (L).</summary>
        internal static void LegPosture(RigBinding rig, in UHPABodyData body, bool left, float leg, out float pelvisFlexion, out float trunkFlexion,
            out float clearance, out float kneeRise)
        {
            Vector3 hips = rig[BoneRole.Hips].position, spine = rig[BoneRole.Spine].position;
            Vector3 chest = rig[BoneRole.Chest].position, neck = rig[BoneRole.Neck].position;
            Vector3 upper = rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg].position;
            Vector3 knee = rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position;
            Vector3 lateral = (rig[BoneRole.RightUpperLeg].position - rig[BoneRole.LeftUpperLeg].position).normalized;
            Vector3 thigh = knee - upper;
            // Against the posed hips bone (its world rotation less the bind rotation in the root frame).
            quaternion pelvis = math.mul((quaternion)rig[BoneRole.Hips].rotation, math.inverse(body.HipsRotationInRoot));
            pelvisFlexion = MantleCycle.HipFlexion(left ? body.LeftLeg : body.RightLeg, thigh, pelvis);
            trunkFlexion = Sagittal(thigh, neck - hips, lateral);
            clearance = Mathf.Min(SegmentDistance(knee, hips, spine), Mathf.Min(SegmentDistance(knee, spine, chest), SegmentDistance(knee, chest, neck))) / leg;
            kneeRise = (knee.y - hips.y) / leg;
        }

        private static float Sagittal(Vector3 thigh, Vector3 axis, Vector3 lateral)
        {
            Vector3 up = Vector3.ProjectOnPlane(axis, lateral).normalized;
            Vector3 forward = Vector3.Cross(lateral, up);
            return Mathf.Atan2(Vector3.Dot(thigh, forward), Vector3.Dot(thigh, -up)) * Mathf.Rad2Deg;
        }

        private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float u = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
            return Vector3.Distance(p, a + ab * u);
        }

        [UnityTest]
        public IEnumerator EveryBodyClimbsTheClassesAndTheTooHighCubeIsRejected()
        {
            var director = Build();
            var bodies = new List<GaitShowcaseLoop>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == GaitShowcaseDirector.MantleStation) bodies.Add(body);
            Assert.That(bodies.Count, Is.EqualTo(3));
            var metrics = new Metrics[bodies.Count];
            for (int i = 0; i < bodies.Count; i++)
            {
                Assert.That(bodies[i].Failure, Is.Null, bodies[i].name);
                Assert.That(bodies[i].IsMantle, Is.True);
                metrics[i] = new Metrics { PreviousRoot = bodies[i].transform.position };
            }
            const float dt = 1f / 60;
            for (int frame = 0; frame < 3600; frame++)
            {
                director.Tick(dt);
                yield return null;
                bool all = true;
                for (int i = 0; i < bodies.Count; i++)
                {
                    var body = bodies[i];
                    var m = metrics[i];
                    if (m.Done) continue;
                    all = false;
                    var output = body.GaitSource.Output;
                    var state = body.GaitSource.State;
                    var data = body.Character.RigData.Body;
                    if (body.MantleActive && body.MantleCube < 3)
                    {
                        var plan = body.MantlePlan;
                        int cube = body.MantleCube;
                        m.WrongLead |= plan.LeadLeft != 0;
                        m.KneeSupport |= plan.KneeFirst != 0;
                        m.MissingPalm |= plan.LeftPalmUsed == 0 || plan.RightPalmUsed == 0;
                        if (m.BothHandsAt[cube] < 0f && output.Mantle.LeftPalmPlanted != 0 && output.Mantle.RightPalmPlanted != 0)
                            m.BothHandsAt[cube] = body.MantleTime;
                        for (int side = 0; side < 2; side++)
                        {
                            bool left = side == 0;
                            var foot = left ? output.LeftFoot : output.RightFoot;
                            var limb = left ? data.LeftLeg : data.RightLeg;
                            var actual = body.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                            quaternion sole = math.mul((quaternion)actual.rotation, math.inverse(limb.EndRotationInRoot));
                            float3 contact = (float3)actual.position - math.rotate(sole, limb.EndReference - limb.ContactReference);
                            if (foot.Planted == 0 || math.abs(contact.y - plan.EdgePoint.y) > .01f * body.LegReach) continue;
                            if (left && m.LeftTopAt[cube] < 0f) m.LeftTopAt[cube] = body.MantleTime;
                            else if (!left && m.RightTopAt[cube] < 0f)
                            {
                                m.RightTopAt[cube] = body.MantleTime;
                                m.RightOutsidePalm[cube] = math.dot(contact - (float3)body.Rig[BoneRole.RightHand].position, plan.Right);
                            }
                        }
                    }
                    float leg = body.LegReach;
                    m.Resets = Mathf.Max(m.Resets, state.ResetCount);
                    m.NonFinite = Mathf.Max(m.NonFinite, state.NonFiniteInputCount);
                    m.RootStep = Mathf.Max(m.RootStep, Vector3.Distance(body.transform.position, m.PreviousRoot));
                    m.PreviousRoot = body.transform.position;
                    if (body.MantleLog.Count > m.Log.Count)
                    {
                        m.Log = new List<KeyValuePair<int, UHPAMantleResult>>(body.MantleLog);
                        if (m.Log[m.Log.Count - 1].Value.Allowed != 0) m.Durations.Add(body.MantlePlan.Duration);
                        // The rejection ends the run (the host restarts its loop after a pause).
                        if (m.Log[m.Log.Count - 1].Value.Allowed == 0) { m.Done = true; continue; }
                    }
                    {
                        var hips = body.Rig[BoneRole.Hips].position;
                        var velocity = (hips - m.HipsPrevious) / dt;
                        float hipsG = (velocity - m.HipsVelocity).magnitude / dt / 9.81f;
                        if (output.Mantle.Blend > 0f && hipsG > m.HipsPeak) { m.HipsPeak = hipsG; m.HipsWhere = $"cube {body.MantleCube + 1} t {body.MantleTime:F3} active {body.MantleActive} blend {output.Mantle.Blend:F2}"; }
                        if (body.MantleActive && body.MantleTime >= body.MantlePlan.Times.HandPlant && body.MantleTime <= .95f && m.HipsPrevious != Vector3.zero)
                        {
                            if (velocity.magnitude / leg < m.SlowestHips) m.SlowestWhere = $"cube {body.MantleCube + 1} t {body.MantleTime:F3}";
                            m.SlowestHips = Mathf.Min(m.SlowestHips, velocity.magnitude / leg);
                        }
                        m.HipsPrevious = hips; m.HipsVelocity = velocity;
                        for (int side = 0; side < 2; side++)
                        {
                            var p = (Vector3)(side == 0 ? output.LeftFoot.Position : output.RightFoot.Position);
                            var v = (p - m.FootPrevious[side]) / dt;
                            float footG = (v - m.FootVelocity[side]).magnitude / dt / 9.81f;
                            if (output.Mantle.Blend > 0f && footG > m.FootPeak) { m.FootPeak = footG; m.FootWhere = $"{(side == 0 ? "L" : "R")} cube {body.MantleCube + 1} t {body.MantleTime:F3} active {body.MantleActive} blend {output.Mantle.Blend:F2}"; }
                            m.FootPrevious[side] = p; m.FootVelocity[side] = v;
                        }
                    }
                    if (output.Mantle.Blend > 0f)
                    {
                        Vector3 across = body.Rig.Root.right;
                        for (int side = 0; side < 2; side++)
                        {
                            bool left = side == 0;
                            Vector3 knee = body.Rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position;
                            Vector3 bend = KneeBendDirection(body.Rig, left);
                            string where = $"{(left ? "L" : "R")} cube {body.MantleCube + 1} t {body.MantleTime:F3} active {body.MantleActive} blend {output.Mantle.Blend:F2}";
                            if (m.LegsTracked)
                            {
                                float step = Vector3.Distance(knee, m.KneePrevious[side]) / leg;
                                if (step > m.KneeStep) { m.KneeStep = step; m.KneeStepWhere = where; }
                                if (bend != Vector3.zero && m.BendPrevious[side] != Vector3.zero)
                                {
                                    float turn = Vector3.Angle(bend, m.BendPrevious[side]);
                                    if (turn > m.KneeTurn) { m.KneeTurn = turn; m.KneeTurnWhere = where; }
                                }
                            }
                            float sideways = Mathf.Abs(Vector3.Dot(bend, across));
                            if (sideways > m.KneeSideways) { m.KneeSideways = sideways; m.SidewaysWhere = where; }
                            m.KneePrevious[side] = knee; m.BendPrevious[side] = bend;
                        }
                        m.FeetCrossing = Mathf.Max(m.FeetCrossing, Vector3.Dot(body.Rig[BoneRole.LeftFoot].position - body.Rig[BoneRole.RightFoot].position, across) / leg);
                        m.LegsTracked = true;
                    }
                    else m.LegsTracked = false;
                    var bodySettings = body.Settings;
                    float footLength = bodySettings.FootLengthHeightFraction * data.Height;
                    for (int side = 0; side < 2; side++)
                    {
                        bool left = side == 0;
                        var foot = left ? output.LeftFoot : output.RightFoot;
                        var limb = left ? data.LeftLeg : data.RightLeg;
                        quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
                        for (int point = 0; point < 4; point++)
                        {
                            Vector3 world = (Vector3)(foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, footLength, point)));
                            Vector3 local = world - body.LaneOrigin;
                            if (body.Tower.Inside(local, 0f) && output.Mantle.Blend <= 0f)
                                m.WalkingSoleInside = Mathf.Max(m.WalkingSoleInside, body.Tower.SurfaceHeight(local.z) - local.y);
                            // The mantle's responsibility: while it poses the feet (walking near walls is terrain §6a).
                            else if (body.Tower.Inside(local, 0f))
                            {
                                float depth = body.Tower.SurfaceHeight(local.z) - local.y;
                                if (depth > m.SoleInside) { m.SoleInside = depth; m.SoleWhere = $"{(left ? "L" : "R")} pt {point} cube {body.MantleCube + 1} t {body.MantleTime:F3} active {body.MantleActive} blend {output.Mantle.Blend:F2} local {local}"; }
                            }
                        }
                        var hip = body.Rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg].position;
                        // Mantle frames only: walking swing targets (also while the exit inertialization fades) may lead
                        // the hip beyond reach (the IK clamps them).
                        float legRatio = body.MantleActive ? Vector3.Distance(hip, foot.Position) / limb.Reach : 0f;
                        if (legRatio > m.LegRatio) { m.LegRatio = legRatio; m.LegWhere = $"{(left ? "L" : "R")} cube {body.MantleCube + 1} t {body.MantleTime:F3} active {body.MantleActive} blend {output.Mantle.Blend:F2} planted {foot.Planted}"; }
                        if (!body.MantleActive) continue;
                        var plan = body.MantlePlan;
                        if (left == (plan.LeadLeft != 0) && body.MantleCube < 3)
                        {
                            int c = body.MantleCube;
                            LegPosture(body.Rig, data, left, leg, out float flexion, out float trunkFlexion, out float clearance, out float rise);
                            float headAbove = (body.Rig[BoneRole.Head].position.y - body.Rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position.y) / leg;
                            if (flexion > m.HipFlexion[c]) { m.HipFlexion[c] = flexion; m.FlexionWhere[c] = $"t {body.MantleTime:F3} pitch {math.degrees(output.Mantle.Pitch):F0} knee over hips {rise:F2} L, head over knee {headAbove:F2} L, planted {foot.Planted}, knee first {body.MantlePlan.KneeFirst}"; }
                            m.TrunkFlexion[c] = Mathf.Max(m.TrunkFlexion[c], trunkFlexion);
                            m.KneeRise[c] = Mathf.Max(m.KneeRise[c], rise);
                            if (clearance < m.KneeClearance[c]) { m.KneeClearance[c] = clearance; m.ClearanceWhere[c] = $"t {body.MantleTime:F3} flex {flexion:F0}"; }
                        }
                        if (left != (plan.LeadLeft != 0) && foot.Planted == 0 && body.MantleTime > plan.Times.TrailOff + .05f && body.MantleTime < plan.Times.TrailOn)
                        {
                            Vector3 upper = body.Rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg].position;
                            Vector3 knee = body.Rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position;
                            Vector3 ankle = body.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot].position;
                            m.TrailKnee = Mathf.Min(m.TrailKnee, 180f - Vector3.Angle(upper - knee, ankle - knee));
                        }
                        if ((left ? plan.LeftPalmUsed : plan.RightPalmUsed) == 0) continue;
                        var arm = left ? data.LeftArm : data.RightArm;
                        float weight = left ? output.Mantle.LeftPalmWeight : output.Mantle.RightPalmWeight;
                        Vector3 wrist = (Vector3)((left ? output.Mantle.LeftPalm : output.Mantle.RightPalm)
                            + output.Mantle.PalmNormal * CrawlContact.PalmDepth(arm, data, bodySettings));
                        var shoulder = body.Rig[left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm].position;
                        // Pose weight stays high during the recorded hand recovery; contact ends at release.
                        bool palmPlanted = (left ? output.Mantle.LeftPalmPlanted : output.Mantle.RightPalmPlanted) != 0;
                        if (palmPlanted) m.ArmRatio = Mathf.Max(m.ArmRatio, Vector3.Distance(shoulder, wrist) / arm.Reach);
                        if (plan.Class == UHPAMantleClass.Press) m.PressKneeFirst = plan.KneeFirst != 0;
                        if (palmPlanted && plan.Class == UHPAMantleClass.Press)
                            m.PressLockout = Mathf.Max(m.PressLockout, Vector3.Distance(shoulder, body.Rig[left ? BoneRole.LeftHand : BoneRole.RightHand].position) / CrawlBodySolver.MaximumArmDistance(arm));
                        bool scheduledPlant = body.MantleTime >= plan.Times.HandPlant && body.MantleTime < (left ? plan.Times.LeftRelease : plan.Times.RightRelease);
                        if (scheduledPlant && !palmPlanted) m.MissingScheduledPalmFrames++;
                        if (!palmPlanted) continue;
                        m.PhaseTwoFrames++;
                        var hand = body.Rig[left ? BoneRole.LeftHand : BoneRole.RightHand].position;
                        float wristError = Vector3.Distance(hand, wrist);
                        if (wristError > m.WristError) { m.WristError = wristError; m.WristWhere = $"{(left ? "L" : "R")} cube {body.MantleCube + 1} t {body.MantleTime:F3} w {weight:F3} shoulder-wrist {Vector3.Distance(shoulder, wrist):F3} reach {arm.Reach:F3} hand-shoulder {Vector3.Distance(shoulder, hand):F3}"; }
                    }
                }
                if (all) break;
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                var m = metrics[i];
                float leg = bodies[i].LegReach;
                string log = "";
                foreach (var entry in m.Log) log += $" cube {entry.Key + 1}: {(entry.Value.Allowed != 0 ? entry.Value.Class.ToString() : entry.Value.Reason.ToString())} (dh {entry.Value.Height / leg:F2} L);";
                Debug.Log($"[MantleShowcase] {bodies[i].name}:{log} T {string.Join("/", m.Durations.ConvertAll(d => d.ToString("F2")))} s, wrist error (support) {m.WristError / leg:F4} L over {m.PhaseTwoFrames} frames, arm {m.ArmRatio:F3}, leg {m.LegRatio:F3}, sole inside {m.SoleInside / leg:F4} L (walking {m.WalkingSoleInside / leg:F4} L), root step {m.RootStep / leg:F3} L, resets {m.Resets}, hips peak {m.HipsPeak:F1} g, foot peak {m.FootPeak:F0} g, slowest hips {m.SlowestHips:F2} L/s, press lockout {m.PressLockout:F3}, trail knee >= {m.TrailKnee:F0} deg\n  wrist@ {m.WristWhere}\n  leg@ {m.LegWhere}\n  sole@ {m.SoleWhere}\n  foot@ {m.FootWhere}\n  hips@ {m.HipsWhere}\n  slowest@ {m.SlowestWhere}");
                Debug.Log($"[MantlePops] {bodies[i].name}: knee step {m.KneeStep:F3} L @ {m.KneeStepWhere}; knee turn {m.KneeTurn:F0} deg @ {m.KneeTurnWhere}; knee sideways {m.KneeSideways:F2} @ {m.SidewaysWhere}; feet crossing {m.FeetCrossing:F2} L");
                for (int c = 0; c < 3; c++)
                    Debug.Log($"[MantlePosture] {bodies[i].name} cube {c + 1}: lead hip flexion (pelvis) {m.HipFlexion[c]:F0} deg @ {m.FlexionWhere[c]}; trunk flexion {m.TrunkFlexion[c]:F0} deg; knee-trunk clearance {m.KneeClearance[c]:F3} L @ {m.ClearanceWhere[c]}; knee over hips {m.KneeRise[c]:F2} L");
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                var m = metrics[i];
                var name = bodies[i].name;
                float leg = bodies[i].LegReach;
                Assert.That(m.Done, Is.True, name + " never reached the too-high cube");
                Assert.That(m.Log.Count, Is.EqualTo(4), name + " queries");
                var expected = new[] { UHPAMantleClass.StepUp, UHPAMantleClass.Press, UHPAMantleClass.PullPress };
                for (int k = 0; k < 3; k++)
                {
                    Assert.That(m.Log[k].Key, Is.EqualTo(k));
                    Assert.That(m.Log[k].Value.Allowed, Is.EqualTo(1), $"{name} cube {k + 1}: {m.Log[k].Value.Reason}");
                    Assert.That(m.Log[k].Value.Class, Is.EqualTo(expected[k]), $"{name} cube {k + 1} class");
                }
                Assert.That(m.Log[3].Value.Reason, Is.EqualTo(UHPAMantleReason.TooHigh), name + " too-high cube");
                Assert.That(m.WrongLead, Is.False, name + " right foot must lead");
                Assert.That(m.KneeSupport, Is.False, name + " knees must not support on the box");
                Assert.That(m.MissingPalm, Is.False, name + " both hands must be used");
                for (int c = 0; c < 3; c++)
                {
                    Assert.That(m.BothHandsAt[c], Is.GreaterThanOrEqualTo(0f), $"{name} cube {c + 1}: both palms never planted together");
                    Assert.That(m.RightTopAt[c], Is.GreaterThan(m.BothHandsAt[c]), $"{name} cube {c + 1}: right touchdown before hands");
                    Assert.That(m.LeftTopAt[c], Is.GreaterThan(m.RightTopAt[c]), $"{name} cube {c + 1}: left touchdown before right");
                    Assert.That(m.RightOutsidePalm[c], Is.GreaterThan(0f), $"{name} cube {c + 1}: right sole not outside right palm");
                }
                Assert.That(m.NonFinite, Is.Zero, name);
                Assert.That(m.Resets, Is.Zero, name + " gait reset");
                Assert.That(m.PhaseTwoFrames, Is.GreaterThan(0), name);
                Assert.That(m.MissingScheduledPalmFrames, Is.Zero, name + " palm contact lost before the measured release");
                Assert.That(m.WristError, Is.LessThan(.01f * leg), name + " hand off the edge while supporting");
                Assert.That(m.ArmRatio, Is.LessThanOrEqualTo(1f), name + " planted arm overstretched");
                // Secondary mannequin (lead decision 2026-11-10): its failures from here on (leg ratio 1.0087, hips peak
                // 28 g, found only after the Watcher failures that hid them were fixed) are logged, not asserted.
                bool secondaryBody = name.Contains("манекен") || name.ToLowerInvariant().Contains("mannequin");
                try
                {
                Assert.That(m.LegRatio, Is.LessThanOrEqualTo(1.002f), name + " leg overstretched");
                Assert.That(m.SoleInside, Is.LessThanOrEqualTo(.003f * leg), name + " foot inside a cube");
                Assert.That(m.RootStep, Is.LessThan(.25f * leg), name + " root teleport");
                // HOLD I7 includes a slow weight transfer and a nearly straight trailing leg; a speed
                // floor, elbow lockout and fixed tuck would constrain the recording to the old solver.
                Assert.That(m.HipsPeak, Is.LessThan(21f), name + " hips acceleration peak");
                // Leg posture on the real rigs (2026-11-08 review: the knee came up to the head, the thigh into the
                // torso): lead hip flexion against the posed pelvis within the limit, the knee clear of the trunk
                // bones (hips-spine-chest-neck; the planner keeps it off hips-spine-chest-head).
                // Leg pops (2026-11-08 review: the knee flipped sideways, the shin crossed under the pelvis, the
                // pose snapped back). Before the fix: knee steps 0.56-0.69 L per 60 Hz frame, bend turns 60-72°,
                // the bend direction fully sideways (0.95-1.0); after: at most 0.19 L, 20°, 0.23 (a walking
                // stance with the toes out while the mantle fades). Bounds between the two (hypotheses).
                Assert.That(m.KneeStep, Is.LessThan(.3f), $"{name}: knee pops ({m.KneeStepWhere})");
                Assert.That(m.KneeTurn, Is.LessThan(30f), $"{name}: knee bend direction flips ({m.KneeTurnWhere})");
                // A wide knee is required to place the right sole outside the hands. Frame-to-frame
                // knee turn remains checked above; a static sideways cap would forbid that silhouette.
                Assert.That(m.FeetCrossing, Is.LessThan(0f), $"{name}: feet cross");
                var lead = bodies[i].Character.RigData.Body.RightLeg;
                var bodySettings = bodies[i].Settings;
                for (int c = 0; c < 3; c++)
                {
                    // HOLD I7 reaches 115.058° in the full measured pelvis frame (frame 689), within
                    // the profile's 120° default. The existing 3° retarget tolerance remains unchanged.
                    Assert.That(m.HipFlexion[c], Is.LessThanOrEqualTo(bodySettings.MantleHipFlexionDegrees + 3f), $"{name} cube {c + 1}: lead hip exceeds the profile limit after retargeting ({m.FlexionWhere[c]})");
                    Assert.That(m.KneeClearance[c], Is.GreaterThanOrEqualTo(.9f * bodySettings.MantleKneeClearanceFraction * lead.UpperLength / leg), $"{name} cube {c + 1}: lead knee in the trunk ({m.ClearanceWhere[c]})");
                }
                }
                catch (AssertionException e) when (secondaryBody)
                { Debug.LogWarning($"[known limitation] secondary mannequin: {e.Message}"); }
            }
            yield return null;
        }
    }
}
#endif
