#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Baked;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class VaultShowcaseTests
    {
        private Scene temporaryScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (temporaryScene.IsValid() && temporaryScene.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(temporaryScene);
                if (unload != null) yield return unload;
            }
            temporaryScene = default;
        }

        private GaitShowcaseDirector Build()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            Assert.That(temporaryScene.path, Is.Empty);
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
            public Vector3 Hips, Velocity, Root;
            public float LowPalmWeight, HighTakeoffRatio, MiddleTakeoffRatio = 1f, RecoveredRatio, LowHandWindow;
            public int HurdleFrames;
            public float Penetration, HipsPeakG, KneeTurn, FeetCrossing, HipFlexion, PalmError;
            public float TrunkTilt, TakeoffWristAboveHead = float.NegativeInfinity, TrailCrossingWindow, ContactDuration;
            public float FloorSolePenetration, AnkleDorsiflexion, AnklePlantarflexion, AnkleTargetError;
            public string Where, HipsWhere, KneeWhere, FlexionWhere, PalmWhere;
            public string FloorSoleWhere, AnkleDorsiWhere, AnklePlantarWhere, AnkleTargetWhere;
            public Vector3[] Bend = new Vector3[2];
            public int[] PlantFrames = new int[2 * GaitShowcaseLoop.VaultWallCount];
            public int[] LastPlantFrame = new int[2 * GaitShowcaseLoop.VaultWallCount];
            public int Completed, Missed, Resets, NonFinite;
            public bool OutboundDone, Done;
        }

        private static int NearestWall(GaitShowcaseLoop body, Vector3 point)
        {
            int nearest = 0;
            float distance = float.PositiveInfinity;
            for (int wall = 0; wall < GaitShowcaseLoop.VaultWallCount; wall++)
            {
                float candidate = Mathf.Abs(point.z - body.LaneOrigin.z - body.VaultWallFront(wall) - body.VaultWallDepth * .5f);
                if (candidate < distance) { distance = candidate; nearest = wall; }
            }
            return nearest;
        }

        // The same flat-sole basis as GaitMath.AnkleDorsiflexion, but use the evaluated knee
        // instead of reconstructing it from a bind-pose bend direction during the side tuck.
        private static float ActualAnkleDorsiflexion(RigBinding rig, in UHPABodyData body, bool left)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            var foot = rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
            var knee = rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
            quaternion sole = math.mul((quaternion)foot.rotation, math.inverse(leg.EndRotationInRoot));
            float3 shin = math.mul(math.inverse(sole), (float3)(knee.position - foot.position));
            return math.degrees(math.atan2(shin.z, shin.y));
        }

        // Independent finite-box check against real evaluated bones. Minimizing the convex signed distance
        // along a segment avoids gaps between the runtime clearance solver's point samples.
        private static float BoxDistance(Vector3 p, Vector3 half)
        {
            var q = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - half;
            return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f);
        }

        private static float CapsulePenetration(Vector3 a, Vector3 b, Vector3 centre, Vector3 half, float radius)
        {
            a -= centre; b -= centre;
            float low = 0f, high = 1f;
            for (int k = 0; k < 48; k++)
            {
                float t0 = (2f * low + high) / 3f, t1 = (low + 2f * high) / 3f;
                if (BoxDistance(Vector3.Lerp(a, b, t0), half) < BoxDistance(Vector3.Lerp(a, b, t1), half)) high = t1;
                else low = t0;
            }
            float distance = Mathf.Min(BoxDistance(a, half), Mathf.Min(BoxDistance(b, half), BoxDistance(Vector3.Lerp(a, b, (low + high) * .5f), half)));
            return Mathf.Max(0f, radius - distance);
        }

        [UnityTest]
        public IEnumerator EveryBodyClearsThinWallsWithoutSegmentPenetration()
        {
            var director = Build();
            var bodies = new List<GaitShowcaseLoop>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == GaitShowcaseDirector.VaultStation) bodies.Add(body);
            Assert.That(bodies.Count, Is.EqualTo(3));
            var metrics = new Metrics[bodies.Count];
            for (int k = 0; k < bodies.Count; k++)
            {
                Assert.That(bodies[k].Failure, Is.Null, bodies[k].name);
                Assert.That(bodies[k].IsVault, Is.True);
                metrics[k] = new Metrics { FeetCrossing = float.NegativeInfinity };
                for (int passage = 0; passage < metrics[k].LastPlantFrame.Length; passage++) metrics[k].LastPlantFrame[passage] = -1;
            }
            const float dt = 1f / 60f;
            for (int frame = 0; frame < 1800; frame++)
            {
                director.Tick(dt);
                yield return null;
                bool allDone = true;
                for (int k = 0; k < bodies.Count; k++)
                {
                    var body = bodies[k]; var m = metrics[k];
                    if (m.Done) continue;
                    allDone = false;
                    var state = body.GaitSource.State;
                    var output = body.GaitSource.Output;
                    var data = body.Character.RigData.Body;
                    var hips = body.Rig[BoneRole.Hips].position;
                    float runSpeed = Mathf.Sqrt((body.BodyIndex == 2 ? .8f : 1.25f) * body.Settings.Gravity * body.LegReach);
                    float rootSpeed = frame > 0 ? Vector3.Distance(body.transform.position, m.Root) / dt : 0f;
                    m.Root = body.transform.position;
                    bool active = output.Vault.Blend > 0f && state.Vault.Phase != UHPAVaultPhase.Armed;
                    if (active && state.Vault.Hurdle != 0)
                    {
                        m.HurdleFrames++;
                        m.LowHandWindow = Mathf.Max(m.LowHandWindow, Mathf.Abs(output.Vault.HandPlant) + Mathf.Abs(output.Vault.HandRelease));
                        m.LowPalmWeight = Mathf.Max(m.LowPalmWeight, Mathf.Max(output.Mantle.LeftPalmWeight, output.Mantle.RightPalmWeight));
                    }
                    if (state.Vault.Phase == UHPAVaultPhase.Takeoff)
                    {
                        if (Mathf.Abs(state.Vault.Obstacle.Height - body.VaultWallHeight(2)) < .01f * body.LegReach)
                            m.HighTakeoffRatio = Mathf.Max(m.HighTakeoffRatio, state.Vault.Speed / runSpeed);
                        if (Mathf.Abs(state.Vault.Obstacle.Height - body.VaultWallHeight(1)) < .01f * body.LegReach)
                            m.MiddleTakeoffRatio = Mathf.Min(m.MiddleTakeoffRatio, state.Vault.Speed / runSpeed);
                    }
                    float runoutZ = body.transform.position.z - body.LaneOrigin.z - body.VaultWallFront(2) - body.VaultWallDepth;
                    if (body.Rig.Root.forward.z > 0f && runoutZ > 2f * body.LegReach && runoutZ < 4f * body.LegReach)
                        m.RecoveredRatio = Mathf.Max(m.RecoveredRatio, rootSpeed / runSpeed);
                    bool returning = body.Rig.Root.forward.z < 0f;
                    string direction = returning ? "return" : "outbound";
                    string at = $"{direction}, wall {NearestWall(body, hips) + 1}, frame {frame}, {state.Vault.Phase}, t {state.Vault.Seconds:F3}, handLeft {state.Vault.TrailLeft}, weights {body.GaitSource.Output.Mantle.LeftPalmWeight:F2}/{body.GaitSource.Output.Mantle.RightPalmWeight:F2}, plant {state.Vault.HandPlant:F3}..{state.Vault.HandRelease:F3}";
                    if (state.Vault.Phase == UHPAVaultPhase.Flight)
                    {
                        m.TrunkTilt = Mathf.Max(m.TrunkTilt, Vector3.Angle(Vector3.up, body.Rig[BoneRole.Neck].position - hips));
                        m.TrailCrossingWindow = Mathf.Max(m.TrailCrossingWindow, state.Vault.CrossEnd - state.Vault.CrossStart);
                        if (state.Vault.HandUsed != 0) m.ContactDuration = Mathf.Max(m.ContactDuration, state.Vault.HandRelease - state.Vault.HandPlant);
                    }
                    if (state.Vault.Phase == UHPAVaultPhase.Takeoff)
                        m.TakeoffWristAboveHead = Mathf.Max(m.TakeoffWristAboveHead,
                            (Mathf.Max(body.Rig[BoneRole.LeftHand].position.y, body.Rig[BoneRole.RightHand].position.y) - body.Rig[BoneRole.Head].position.y) / body.LegReach);
                    var velocity = (hips - m.Hips) / dt;
                    if (frame > 1)
                    {
                        float acceleration = (velocity - m.Velocity).magnitude / dt / body.Settings.Gravity;
                        if (acceleration > m.HipsPeakG) { m.HipsPeakG = acceleration; m.HipsWhere = at; }
                    }
                    m.Hips = hips; m.Velocity = velocity;
                    m.Completed = state.Vault.Completed; m.Missed = state.Vault.Missed;
                    m.Resets = Mathf.Max(m.Resets, state.ResetCount);
                    m.NonFinite = Mathf.Max(m.NonFinite, state.NonFiniteInputCount);
                    for (int side = 0; side < 2; side++)
                    {
                        bool left = side == 0;
                        Vector3 bend = MantleShowcaseTests.KneeBendDirection(body.Rig, left);
                        if (bend != Vector3.zero && m.Bend[side] != Vector3.zero)
                        {
                            float turn = Vector3.Angle(bend, m.Bend[side]);
                            if (turn > m.KneeTurn) { m.KneeTurn = turn; m.KneeWhere = $"{(left ? "L" : "R")} {at}"; }
                        }
                        m.Bend[side] = bend;
                        MantleShowcaseTests.LegPosture(body.Rig, data, left, body.LegReach, out float flexion, out _, out _, out _);
                        if (flexion > m.HipFlexion) { m.HipFlexion = flexion; m.FlexionWhere = $"{(left ? "L" : "R")} {at}"; }
                        if (output.Vault.Blend > 0f)
                        {
                            string poseAt = $"{(left ? "L" : "R")} {at}, blend {output.Vault.Blend:F3}";
                            float ankle = ActualAnkleDorsiflexion(body.Rig, data, left);
                            if (ankle > m.AnkleDorsiflexion) { m.AnkleDorsiflexion = ankle; m.AnkleDorsiWhere = poseAt; }
                            if (-ankle > m.AnklePlantarflexion) { m.AnklePlantarflexion = -ankle; m.AnklePlantarWhere = poseAt; }
                            var leg = left ? data.LeftLeg : data.RightLeg;
                            var foot = body.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                            var target = left ? output.LeftFoot : output.RightFoot;
                            Vector3 upper = body.Rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg].position;
                            float ankleError = Vector3.Distance(foot.position, (Vector3)target.Position);
                            if (ankleError > m.AnkleTargetError) { m.AnkleTargetError = ankleError; m.AnkleTargetWhere = poseAt; }
                            quaternion sole = math.mul((quaternion)foot.rotation, math.inverse(leg.EndRotationInRoot));
                            // Station 12's collider top is LaneOrigin.y. The minimum of these four
                            // calibrated sole corners also bounds their edges against that flat floor.
                            for (int point = 0; point < 4; point++)
                            {
                                Vector3 world = foot.position + (Vector3)math.mul(sole,
                                    FootClearance.SoleOffset(leg, body.Settings.FootLengthHeightFraction * body.BodyHeight, point));
                                float penetration = body.LaneOrigin.y - world.y;
                                if (penetration > m.FloorSolePenetration)
                                {
                                    m.FloorSolePenetration = penetration;
                                    float requestedSpan = Vector3.Distance(upper, (Vector3)target.Position);
                                    float solvedSpan = Vector3.Distance(upper, foot.position);
                                    float minimum = math.sqrt(math.max(0f, leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                                        + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.y)));
                                    float maximum = math.sqrt(math.max(0f, leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                                        + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.x)));
                                    float3 targetSole = target.Position + math.mul(math.mul(target.Rotation, math.inverse(leg.EndRotationInRoot)),
                                        FootClearance.SoleOffset(leg, body.Settings.FootLengthHeightFraction * body.BodyHeight, point));
                                    m.FloorSoleWhere = $"sole point {point}, {poseAt}, targetY {targetSole.y:F5}, ankle error {ankleError / body.LegReach:F5} L, solved-target Y {(foot.position.y - target.Position.y) / body.LegReach:F5} L, span requested/solved {requestedSpan / body.LegReach:F5}/{solvedSpan / body.LegReach:F5} L, feasible {minimum / body.LegReach:F5}..{maximum / body.LegReach:F5} L, rotation error {Quaternion.Angle(foot.rotation, (Quaternion)target.Rotation):F2}, floor {state.Vault.Obstacle.BackFloorHeight:F5}";
                                }
                            }
                        }
                        bool planted = left ? output.Mantle.LeftPalmPlanted != 0 : output.Mantle.RightPalmPlanted != 0;
                        if (planted)
                        {
                            var arm = left ? data.LeftArm : data.RightArm;
                            var wrist = body.Rig[left ? BoneRole.LeftHand : BoneRole.RightHand];
                            Vector3 palm = wrist.position + (Vector3)CrawlContact.PalmOffset((quaternion)wrist.rotation,
                                arm.PalmNormalLocal, CrawlContact.PalmDepth(arm, data, body.Settings));
                            Vector3 target = left ? (Vector3)output.Mantle.LeftPalm : (Vector3)output.Mantle.RightPalm;
                            int wall = NearestWall(body, target);
                            int passage = wall + (returning ? GaitShowcaseLoop.VaultWallCount : 0);
                            if (m.LastPlantFrame[passage] != frame) { m.PlantFrames[passage]++; m.LastPlantFrame[passage] = frame; }
                            float error = Vector3.Distance(palm, target);
                            if (error > m.PalmError) { m.PalmError = error; m.PalmWhere = $"{(left ? "L" : "R")} wall {wall + 1}, {at}"; }
                        }
                    }
                    m.FeetCrossing = Mathf.Max(m.FeetCrossing, Vector3.Dot(body.Rig[BoneRole.LeftFoot].position - body.Rig[BoneRole.RightFoot].position, body.Rig.Root.right) / body.LegReach);
                    for (int wall = 0; wall < GaitShowcaseLoop.VaultWallCount; wall++)
                    {
                        float h = body.VaultWallHeight(wall);
                        var centre = body.LaneOrigin + new Vector3(0f, h * .5f, body.VaultWallFront(wall) + body.VaultWallDepth * .5f);
                        var half = new Vector3(body.BodyHeight * .5f, h * .5f, body.VaultWallDepth * .5f);
                        void CheckPoints(Vector3 a, Vector3 b, float radius, string part)
                        {
                            float penetration = CapsulePenetration(a, b, centre, half, radius);
                            if (penetration > m.Penetration)
                            {
                                m.Penetration = penetration;
                                m.Where = $"{direction}, wall {wall + 1}, frame {frame}, {part}, {state.Vault.Phase}, t {state.Vault.Seconds:F3}, handLeft {state.Vault.TrailLeft}, weights {body.GaitSource.Output.Mantle.LeftPalmWeight:F2}/{body.GaitSource.Output.Mantle.RightPalmWeight:F2}, plant {state.Vault.HandPlant:F3}..{state.Vault.HandRelease:F3}";
                            }
                        }
                        void Check(BoneRole a, BoneRole b, float radius)
                            => CheckPoints(body.Rig[a].position, body.Rig[b].position, radius, $"{a}–{b}");
                        Check(BoneRole.Hips, BoneRole.Hips, body.Settings.VaultPelvisRadiusFraction * body.BodyHeight);
                        Check(BoneRole.Hips, BoneRole.Spine, .07f * body.BodyHeight);
                        Check(BoneRole.Spine, BoneRole.Neck, .07f * body.BodyHeight);
                        // A head-joint sphere with radius half the measured neck-to-head spacing is a
                        // skeletal proxy, not a claim about the Watcher's floating skull mesh bounds.
                        Check(BoneRole.Head, BoneRole.Head, .5f * Vector3.Distance(body.Rig[BoneRole.Neck].position, body.Rig[BoneRole.Head].position));
                        for (int side = 0; side < 2; side++)
                        {
                            bool left = side == 0;
                            Check(left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg, left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg, body.Settings.VaultThighRadiusFraction * body.BodyHeight);
                            Check(left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg, left ? BoneRole.LeftFoot : BoneRole.RightFoot, body.Settings.VaultShinRadiusFraction * body.BodyHeight);
                            Check(left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm, left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm, .025f * body.BodyHeight);
                            Check(left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm, left ? BoneRole.LeftHand : BoneRole.RightHand, .02f * body.BodyHeight);
                            var arm = left ? data.LeftArm : data.RightArm;
                            var hand = left ? BoneRole.LeftHand : BoneRole.RightHand;
                            // The calibrated wrist-to-palm depth makes this sphere tangent to a correctly
                            // planted palm; a zero-length capsule still checks the hand's material thickness.
                            Check(hand, hand, CrawlContact.PalmDepth(arm, data, body.Settings));
                            var limb = left ? data.LeftLeg : data.RightLeg;
                            var foot = body.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                            var soleRotation = math.mul((quaternion)foot.rotation, math.inverse(limb.EndRotationInRoot));
                            Vector3 Sole(int index) => foot.position + (Vector3)math.mul(soleRotation,
                                FootClearance.SoleOffset(limb, body.Settings.FootLengthHeightFraction * body.BodyHeight, index));
                            // Extrude the measured heel-to-toe line through half the ankle-to-sole depth.
                            // The evaluated foot rotation carries both axis and radius above the sole plane.
                            float footRadius = .5f * Mathf.Abs(limb.EndReference.y - limb.ContactReference.y);
                            Vector3 footUp = (Vector3)math.rotate(soleRotation, new float3(0, 1, 0));
                            CheckPoints(Sole(0) + footUp * footRadius, Sole(1) + footUp * footRadius,
                                footRadius, (left ? "L" : "R") + " foot capsule");
                            // Heel–toe and inside–outside span the calibrated sole, including its centre.
                            for (int axis = 0; axis < 2; axis++)
                                CheckPoints(Sole(axis * 2), Sole(axis * 2 + 1), 0f, (left ? "L" : "R") + " sole");
                        }
                    }
                    float routeZ = body.transform.position.z - body.LaneOrigin.z;
                    if (!returning && routeZ > body.VaultWallFront(GaitShowcaseLoop.VaultWallCount - 1) + body.VaultWallDepth + 3f * body.LegReach)
                        m.OutboundDone = true;
                    if (m.OutboundDone && returning && routeZ < body.VaultWallFront(0) - 3f * body.LegReach)
                        m.Done = true;
                }
                if (allDone) break;
            }
            for (int k = 0; k < bodies.Count; k++)
            {
                var body = bodies[k]; var m = metrics[k];
                Debug.Log($"[Vault] {body.name}: completed {m.Completed}, missed {m.Missed}, resets {m.Resets}, nonfinite {m.NonFinite}, penetration {m.Penetration / body.LegReach:F5} L ({m.Where}), hips {m.HipsPeakG:F1} g ({m.HipsWhere}), knee turn {m.KneeTurn:F1}° ({m.KneeWhere}), hip flexion {m.HipFlexion:F1}° ({m.FlexionWhere}), crossing {m.FeetCrossing:F4} L, planted frames [outbound walls 1–3, return walls 1–3: {string.Join(", ", m.PlantFrames)}], actual palm error {m.PalmError / body.LegReach:F5} L ({m.PalmWhere})");
                Debug.Log($"[VaultApproach] {body.name}: high {m.HighTakeoffRatio:F4}, middle {m.MiddleTakeoffRatio:F4}, recovery {m.RecoveredRatio:F4}, hurdle frames {m.HurdleFrames}, low palm weight {m.LowPalmWeight:F4}");
                Debug.Log($"[VaultStyle] {body.name}: trunk tilt {m.TrunkTilt:F2} deg, takeoff wrist above head {m.TakeoffWristAboveHead:F4} L, trail crossing window {m.TrailCrossingWindow:F3} s, contact {m.ContactDuration:F3} s");
                Debug.Log($"[VaultFloorAnkle] {body.name}: floor sole penetration {m.FloorSolePenetration / body.LegReach:F5} L ({m.FloorSoleWhere}), actual ankle dorsiflexion {m.AnkleDorsiflexion:F1}° (profile limit {body.Settings.AnkleDorsiflexionDegrees:F1}°; {m.AnkleDorsiWhere}), plantarflexion {m.AnklePlantarflexion:F1}° ({m.AnklePlantarWhere}), requested-vs-solved ankle error {m.AnkleTargetError / body.LegReach:F5} L ({m.AnkleTargetWhere})");
            }
            // Log every body's diagnostics before assertions so a Watcher failure cannot hide the
            // mannequin and slower Watcher measurements from the same run.
            for (int k = 0; k < bodies.Count; k++)
            {
                var body = bodies[k]; var m = metrics[k];
                Assert.That(m.HurdleFrames, Is.GreaterThan(0), body.name + " never selected hurdle");
                Assert.That(m.LowHandWindow, Is.Zero, body.name + " hurdle reports a palm contact window");
                Assert.That(m.LowPalmWeight, Is.Zero, body.name + " low hurdle uses hand IK");
                Assert.That(m.HighTakeoffRatio, Is.LessThan(.98f), body.name + " high wall approach did not slow");
                Assert.That(m.MiddleTakeoffRatio, Is.GreaterThan(.99f), body.name + " middle vault lost running speed");
                Assert.That(m.RecoveredRatio, Is.GreaterThan(.99f), body.name + " did not recover running speed after landing");
                Assert.That(m.Done, Is.True, body.name + " did not complete the outbound and return route");
                Assert.That(m.Completed, Is.EqualTo(2 * GaitShowcaseLoop.VaultWallCount), body.name + " must traverse each wall in both directions");
                Assert.That(m.Penetration / body.LegReach, Is.LessThanOrEqualTo(.002f), body.name + " segment penetrates: " + m.Where);
                Assert.That(m.FloorSolePenetration / body.LegReach, Is.LessThanOrEqualTo(.002f), body.name + " sole penetrates the floor during vault: " + m.FloorSoleWhere);
                Assert.That(m.AnkleTargetError / body.LegReach, Is.LessThanOrEqualTo(.005f), body.name + " solved ankle misses its target: " + m.AnkleTargetWhere);
                Assert.That(m.HipFlexion, Is.LessThanOrEqualTo(120.01f), body.name + " hip flexion exceeds the task limit: " + m.FlexionWhere);
                Assert.That(m.FeetCrossing, Is.LessThan(0f), body.name + " feet cross");
                Assert.That(m.KneeTurn, Is.LessThan(30f), body.name + " knee bend direction flips: " + m.KneeWhere);
                // One reported decimal place of angle tolerance covers evaluated-bone measurement precision.
                const float ankleAngleTolerance = .1f;
                Assert.That(m.AnkleDorsiflexion, Is.LessThanOrEqualTo(body.Settings.AnkleDorsiflexionDegrees + ankleAngleTolerance),
                    body.name + " ankle dorsiflexion exceeds its profile limit: " + m.AnkleDorsiWhere);
                Assert.That(m.AnklePlantarflexion, Is.LessThanOrEqualTo(body.Settings.VaultPlantarflexionDegrees + ankleAngleTolerance),
                    body.name + " ankle plantarflexion exceeds its profile limit: " + m.AnklePlantarWhere);
                // Fixed reference regression envelope: SFU's ~50-degree maximum plus the primary
                // camera's ~10-degree landmark uncertainty; independent of tunable profile angles.
                Assert.That(m.TrunkTilt, Is.LessThanOrEqualTo(60f), body.name + " trunk exceeds the selected reference envelope");
                Assert.That(m.TakeoffWristAboveHead, Is.LessThanOrEqualTo(0f), body.name + " raises a wrist above the head before toe-off");
                Assert.That(m.HipsPeakG, Is.LessThanOrEqualTo(body.Settings.VaultLoadAccelerationG), body.name + " hips acceleration: " + m.HipsWhere);
                Assert.That(m.PalmError / body.LegReach, Is.LessThanOrEqualTo(.005f), body.name + " planted palm misses: " + m.PalmWhere);
                Assert.That(m.ContactDuration, Is.LessThanOrEqualTo(body.Settings.VaultHandContactSeconds + dt), body.name + " long contact hold");
                Assert.That(m.Resets, Is.Zero, body.name + " gait reset");
                Assert.That(m.NonFinite, Is.Zero, body.name + " non-finite gait input/output");
                for (int passage = 0; passage < m.PlantFrames.Length; passage++)
                {
                    // Knee-height walls use the running hurdle; only the hip/chest speed vaults plant.
                    int wall = passage % GaitShowcaseLoop.VaultWallCount;
                    if (wall == 0) Assert.That(m.PlantFrames[passage], Is.Zero, body.name + " low hurdle planted a palm");
                    else Assert.That(m.PlantFrames[passage], Is.GreaterThanOrEqualTo(1), body.name + $" wall {wall + 1} had no planted palm frame");
                }
            }
        }
    }
}
#endif
