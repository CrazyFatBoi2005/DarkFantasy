#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Contacts.Batched;
using UHPA.Contacts;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    /// <summary>The station's actual host and collider course, including all three rigs and the loop seam.</summary>
    public sealed class JumpDropShowcaseTests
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
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            Assert.That(temporaryScene.path, Is.Empty);
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                var director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director == null) continue;
                director.ConfigureWatcherOnly(false);
                director.ManualStepping = true;
                director.Initialize();
                return director;
            }
            Assert.Fail("Missing terrain showcase director");
            return null;
        }

        private static float3 PelvisWorld(GaitShowcaseLoop body, in UHPAGaitOutput output, in UHPAGaitInput input)
            => input.RootPosition + math.mul(input.RootRotation, body.Character.RigData.Body.HipsReference + output.PelvisOffsetInRoot);

        private static void CheckDropAnatomy(GaitShowcaseLoop body, PhysicsScene physics,
            in UHPAGaitOutput previousOutput, float3 previousPelvis, float time)
        {
            var data = body.Character.RigData.Body;
            var settings = body.GaitSettings;
            var output = body.GaitSource.Output;
            var input = body.GaitSource.State.PreviousInput;
            string where = body.name + " drop " + body.JumpDropIndex + " at " + time
                + " phase " + body.GaitSource.State.Jump.Phase;
            // Reuse the existing body-relative discontinuity boundary as a gross pose-pop guard, not
            // a human speed or force limit. This catches the former >1m pre-edge pelvis correction.
            float discontinuity = settings.RootJumpFraction * body.LegReach;
            Assert.That(math.distance(previousPelvis, PelvisWorld(body, output, input)), Is.LessThan(discontinuity),
                where + " pelvis pose pop");
            quaternion inverseRoot = math.inverse(input.RootRotation);
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? data.LeftLeg : data.RightLeg;
                var foot = side == 0 ? output.LeftFoot : output.RightFoot;
                var previousFoot = side == 0 ? previousOutput.LeftFoot : previousOutput.RightFoot;
                var support = side == 0 ? body.GaitSource.State.LeftFoot : body.GaitSource.State.RightFoot;
                Assert.That(math.distance(previousFoot.Position, foot.Position), Is.LessThan(discontinuity),
                    where + " foot pose pop, side " + side + " from " + previousFoot.Position + " to " + foot.Position
                        + " planted " + support.Planted + " progress " + support.SwingProgress
                        + " contact " + support.ContactPosition + " liftoff " + support.LiftoffPoint
                        + " target " + support.LandingTarget + " tread " + support.LiftoffTreadEnd + "/" + support.LandingTreadStart
                        + " held lift " + support.HeldLift + " roll " + support.RollRadians);
                float3 hip = data.HipsReference + output.PelvisOffsetInRoot
                    + math.mul(output.PelvisRotation, leg.UpperReference - data.HipsReference);
                float3 ankle = math.mul(inverseRoot, foot.Position - input.RootPosition);
                float3 knee = MantleCycle.KneePoint(leg, hip, ankle, MantleCycle.KneeBend(leg, ankle - hip, output.PelvisRotation));
                if (body.GaitSource.State.Jump.Phase != UHPAJumpPhase.None)
                {
                    float dorsiflexion = math.degrees(UHPA.Gait.GaitMath.AnkleDorsiflexion(leg, hip, ankle,
                        math.mul(inverseRoot, foot.Rotation), MantleCycle.KneeBend(leg, ankle - hip, output.PelvisRotation)));
                    Assert.That(dorsiflexion, Is.LessThanOrEqualTo(settings.AnkleDorsiflexionDegrees + 1f),
                        where + " posed ankle limit, side " + side);
                }
                Assert.That(MantleCycle.HipFlexion(leg, knee - hip, output.PelvisRotation), Is.LessThanOrEqualTo(120f),
                    where + " hip flexion, side " + side);
                quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                for (int corner = 0; corner < 4; corner++)
                {
                    float3 point = foot.Position + math.mul(sole,
                        FootClearance.SoleOffset(leg, settings.FootLengthHeightFraction * data.Height, corner));
                    Vector3 ray = (Vector3)point + Vector3.up * body.BodyHeight;
                    Assert.That(physics.Raycast(ray, Vector3.down, out var hit, 2f * body.BodyHeight), Is.True,
                        where + " sole landmark has no physical course beneath it, side " + side + " landmark " + corner);
                    string queryDetail = "";
                    if (point.y - hit.point.y < -.003f * body.LegReach)
                    {
                        using var diagnostic = new UHPASurfaceQueryBatch(physics, 1);
                        int owner = diagnostic.RegisterOwner(body.GetComponentsInChildren<Collider>(true));
                        int slot = diagnostic.Add(owner, new SupportProbeRequest(body.Rig[BoneRole.Hips].position,
                            point, body.transform.rotation, Vector3.zero, Vector3.up,
                            body.BodyHeight, 2f * body.BodyHeight, 0, 4f * body.BodyHeight, 60));
                        diagnostic.Schedule(); diagnostic.Complete();
                        queryDetail = " direct batch " + diagnostic.GetResult(slot).Failure;
                    }
                    Assert.That(point.y - hit.point.y, Is.GreaterThanOrEqualTo(-.003f * body.LegReach),
                        where + queryDetail + " sole intersects real course, side " + side + " landmark " + corner
                            + " world sole y " + point.y + " surface y " + hit.point.y
                            + " planted " + support.Planted
                            + " toe hit " + (side == 0 ? input.LeftToeHit.Valid : input.RightToeHit.Valid)
                            + " at " + (side == 0 ? input.LeftToeHit.Point : input.RightToeHit.Point)
                            + " normal " + (side == 0 ? input.LeftToeHit.Normal : input.RightToeHit.Normal));
                }
            }
        }

        [UnityTest]
        public IEnumerator ThreeLedgesAreRealWalkOffsAndEveryBodyClosesItsRouteWithoutReset()
        {
            var director = Build();
            Assert.That(director.Bodies.Length, Is.EqualTo(GaitShowcaseDirector.TerrainStationCount * 3), "drop cases reuse the existing actors (all terrain stations x 3 bodies)");
            var bodies = new List<GaitShowcaseLoop>();
            foreach (var body in director.Bodies)
                if (body.StationIndex == GaitShowcaseDirector.JumpStation) bodies.Add(body);
            Assert.That(bodies.Count, Is.EqualTo(3));
            const float dt = 1f / 60f, routeDt = 1f / 240f;
            float duration = 0f;
            var initial = new Vector3[bodies.Count];
            var previous = new Vector3[bodies.Count];
            var previousOutput = new UHPAGaitOutput[bodies.Count];
            var previousPelvis = new float3[bodies.Count];
            var previousGrounded = new bool[bodies.Count];
            var previousVy = new float[bodies.Count];
            var previousFrequency = new float[bodies.Count];
            var fallStart = new float[bodies.Count];
            var takeoffs = new int[bodies.Count, 3];
            var landings = new int[bodies.Count, 3];
            var airSeen = new bool[bodies.Count, 3];
            var physics = temporaryScene.GetPhysicsScene();

            for (int i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                Assert.That(body.Failure, Is.Null, body.name);
                initial[i] = previous[i] = body.transform.position;
                previousOutput[i] = body.GaitSource.Output;
                previousPelvis[i] = PelvisWorld(body, previousOutput[i], body.GaitSource.State.PreviousInput);
                previousGrounded[i] = true;
                previousFrequency[i] = body.GaitSource.State.Frequency;
                duration = Mathf.Max(duration, body.JumpRouteSeconds);
                var course = body.DropCourse;
                var start = course.At(0);
                var end = course.At(course.Duration);
                Assert.That(Vector3.Distance(start.Position, end.Position), Is.LessThan(1e-5f * body.LegReach));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(start.Yaw, end.Yaw)), Is.LessThan(.001f));
                Assert.That(start.Grounded && end.Grounded, Is.True);
                for (int drop = 0; drop < 3; drop++)
                {
                    float h = (drop + 1) * .5f * body.LegReach;
                    float leave = course.TakeoffSeconds[drop], touch = course.TouchdownSeconds[drop];
                    Assert.That(leave, Is.GreaterThan(0f));
                    Assert.That(touch - leave + routeDt, Is.EqualTo(Mathf.Sqrt(2f * h / 9.81f)).Within(2f * routeDt));
                    var support = course.At(leave - 2f * routeDt);
                    var flying = course.At(leave + routeDt);
                    Assert.That(support.Grounded, Is.True);
                    Assert.That(flying.Grounded, Is.False);
                    Assert.That(support.Position.y, Is.EqualTo(h).Within(1e-4f * body.LegReach));
                    Assert.That(course.At(touch + routeDt).Position.y, Is.EqualTo(0f).Within(1e-4f * body.LegReach));
                    Vector3 ray = body.LaneOrigin + support.Position + Vector3.up * body.BodyHeight;
                    Assert.That(physics.Raycast(ray, Vector3.down, out var hit, body.BodyHeight * 2f), Is.True,
                        body.name + " missing physical ledge " + (drop + 1));
                    Assert.That(hit.point.y - body.LaneOrigin.y, Is.EqualTo(h).Within(.001f * body.LegReach),
                        body.name + " collider does not match drop height " + (drop + 1));
                }
            }

            // Only station 11 advances, but it uses the director's same batched physics sequence. This
            // covers the slow actor's complete circuit without re-running unrelated stations for a minute.
            using var batch = new UHPASurfaceQueryBatch(physics, bodies.Count * UHPATerrainProbes.MaximumProbes);
            int frames = Mathf.CeilToInt(duration / dt) + 2;
            for (int frame = 0; frame < frames; frame++)
            {
                float time = (frame + 1) * dt;
                foreach (var body in bodies)
                    if (time <= body.JumpRouteSeconds + 2f * dt) body.MoveTerrain(dt);
                UnityEngine.Physics.SyncTransforms();
                batch.Clear();
                foreach (var body in bodies)
                    if (time <= body.JumpRouteSeconds + 2f * dt) body.CollectTerrain(batch);
                batch.Schedule(); batch.Complete();
                for (int i = 0; i < bodies.Count; i++)
                {
                    var body = bodies[i];
                    if (time > body.JumpRouteSeconds + 2f * dt) continue;
                    body.FeedTerrain(batch, dt);
                    var state = body.GaitSource.State;
                    var input = state.PreviousInput;
                    Assert.That(state.ResetCount, Is.Zero, body.name + " reset at " + time);
                    Assert.That(state.NonFiniteInputCount, Is.Zero, body.name + " non-finite at " + time);
                    Assert.That(Vector3.Distance(previous[i], body.transform.position), Is.LessThan(.5f * body.LegReach),
                        body.name + " discontinuous host path at " + time);
                    bool supported = input.Grounded != 0;
                    int drop = body.JumpDropIndex - 1;
                    if (drop >= 0)
                    {
                        Assert.That(state.StairTread, Is.Zero,
                            body.name + " isolated drop lip must not create a stair cadence at " + time);
                        // Includes the approach before the host falls: a grounded unsupported swing
                        // previously collapsed the pelvis, which flight-only tests could not see.
                        CheckDropAnatomy(body, physics, previousOutput[i], previousPelvis[i], time);
                        Assert.That(input.JumpRequested, Is.Zero, "walking off must not synthesize a jump press");
                        Assert.That(state.Jump.Phase, Is.Not.EqualTo(UHPAJumpPhase.Crouch));
                        if (state.Jump.Phase == UHPAJumpPhase.Air) airSeen[i, drop] = true;
                        if (previousGrounded[i] && !supported)
                        {
                            takeoffs[i, drop]++;
                            fallStart[i] = previous[i].y;
                        }
                        if (!previousGrounded[i] && supported)
                        {
                            landings[i, drop]++;
                            // Stale airborne swing chords once became a false stair on this very
                            // contact frame and multiplied cadence by 3.8 before the next probe.
                            Assert.That(state.Frequency, Is.LessThanOrEqualTo(previousFrequency[i] * 1.1f),
                                body.name + " drop " + (drop + 1) + " first-contact cadence at " + time
                                    + " last airborne frequency " + previousFrequency[i]);
                            float h = (drop + 1) * .5f * body.LegReach;
                            Assert.That(fallStart[i] - body.transform.position.y, Is.EqualTo(h).Within(.003f * body.LegReach),
                                body.name + " wrong fall height " + (drop + 1));
                            Assert.That(-previousVy[i], Is.EqualTo(Mathf.Sqrt(2f * 9.81f * h)).Within(2f * 9.81f * dt),
                                body.name + " impact speed must follow the actual ledge height");
                        }
                    }
                    previousGrounded[i] = supported;
                    previousVy[i] = input.VerticalVelocity;
                    previousFrequency[i] = state.Frequency;
                    previous[i] = body.transform.position;
                    previousOutput[i] = body.GaitSource.Output;
                    previousPelvis[i] = PelvisWorld(body, previousOutput[i], input);
                }
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                for (int drop = 0; drop < 3; drop++)
                {
                    Assert.That(takeoffs[i, drop], Is.EqualTo(1), bodies[i].name + " takeoff count " + (drop + 1));
                    Assert.That(landings[i, drop], Is.EqualTo(1), bodies[i].name + " landing count " + (drop + 1));
                    Assert.That(airSeen[i, drop], Is.True, bodies[i].name + " missed fall animation " + (drop + 1));
                }
                Assert.That(Vector3.Distance(initial[i], bodies[i].transform.position), Is.LessThan(1e-4f * bodies[i].LegReach),
                    bodies[i].name + " full route did not return continuously to its start");
            }
            yield return null;
        }
    }
}
#endif
