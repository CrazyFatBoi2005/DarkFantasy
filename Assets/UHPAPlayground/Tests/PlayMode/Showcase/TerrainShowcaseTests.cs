#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    /// <summary>
    /// Terrain showcase (spec terrain §8/§9) with the real rigs and batched physics probes: every body
    /// walks its slope or flight up and down without a gait reset, its sole landmarks stay out of the
    /// course, and its ankles stay in range.
    /// </summary>
    public sealed class TerrainShowcaseTests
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

        private GaitShowcaseDirector Build(bool watcherOnly = false)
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
            Assert.That(director.Terrain, Is.True);
            director.ConfigureWatcherOnly(watcherOnly);
            director.ManualStepping = true;
            director.Initialize();
            return director;
        }

        [UnityTest]
        public IEnumerator WatcherOnlyKeepsEveryStationAndCameraNavigation()
        {
            var director = Build(true);
            Assert.That(GaitShowcaseDirector.TerrainStationCount, Is.EqualTo(17));
            Assert.That(director.Bodies.Length, Is.EqualTo(GaitShowcaseDirector.TerrainStationCount));
            var camera = director.GetComponentInChildren<GaitShowcaseCamera>();
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var select = typeof(GaitShowcaseCamera).GetMethod("SelectStation", flags);
            var follow = typeof(GaitShowcaseCamera).GetMethod("CycleFollow", flags);
            var step = typeof(GaitShowcaseCamera).GetMethod("StepStation", flags);
            var stationField = typeof(GaitShowcaseCamera).GetField("station", flags);
            var followedField = typeof(GaitShowcaseCamera).GetField("followed", flags);
            for (int station = 0; station < director.Bodies.Length; station++)
            {
                var body = director.Bodies[station];
                Assert.That(body.StationIndex, Is.EqualTo(station));
                Assert.That(body.BodyIndex, Is.Zero);
                Assert.That(body.BodyName, Is.EqualTo("Watcher"));
                Assert.That(body.Failure, Is.Null, body.name);
                Assert.That(body.LaneOrigin.x, Is.EqualTo(body.StationCenter.x).Within(.001f));
                select.Invoke(camera, new object[] { station });
                follow.Invoke(camera, null);
                follow.Invoke(camera, null);
                Assert.That(followedField.GetValue(camera), Is.EqualTo(0));
                step.Invoke(camera, new object[] { 1 });
                Assert.That(stationField.GetValue(camera), Is.EqualTo((station + 1) % director.Bodies.Length));
            }
            // The same handlers back 0 (overview) and [ (wrap to the last station).
            typeof(GaitShowcaseCamera).GetMethod("Overview", flags).Invoke(camera, new object[] { false });
            step.Invoke(camera, new object[] { -1 });
            Assert.That(stationField.GetValue(camera), Is.EqualTo(director.Bodies.Length - 1));
            for (int frame = 0; frame < 60; frame++) director.Tick(1f / 60);
            yield return null;
        }

        // Step level (height step) under a world point: the course height over the rise.
        private static int Level(GaitShowcaseLoop body, float3 point)
            => Mathf.RoundToInt(body.Course.Height(point.x - body.LaneOrigin.x, point.z - body.LaneOrigin.z) / body.Course.Rise);

        // Width of the sole across the foot (inner to outer edge), the wider foot.
        private static float SoleWidth(GaitShowcaseLoop body)
        {
            var data = body.Character.RigData.Body;
            float length = UHPAGaitSettings.Default.FootLengthHeightFraction * data.Height;
            float Width(in UHPA.Baked.UHPALimbData leg)
                => Mathf.Abs(FootClearance.SoleOffset(leg, length, 2).x - FootClearance.SoleOffset(leg, length, 3).x);
            return Mathf.Max(Width(data.LeftLeg), Width(data.RightLeg));
        }

        [UnityTest]
        public IEnumerator EveryBodyClimbsAndDescendsItsCourseCleanly()
        {
            var director = Build();
            var bodies = director.Bodies;
            // Every station has Watcher, mannequin and slow Watcher; specialized courses have their own tests.
            Assert.That(bodies.Length, Is.EqualTo(3 * GaitShowcaseDirector.TerrainStationCount));
            var lowest = new float[bodies.Length];
            var maxDorsi = new float[bodies.Length];
            var topReached = new bool[bodies.Length];
            var resets = new int[bodies.Length];
            // Foot target acceleration at 60 Hz, outside stops (the stop step has its own known snap).
            var footPrevious = new Vector3[bodies.Length, 2];
            var footVelocity = new Vector3[bodies.Length, 2];
            var footPeak = new float[bodies.Length];
            var hipsPrevious = new Vector3[bodies.Length];
            var hipsVelocity = new Vector3[bodies.Length];
            var hipsPeak = new float[bodies.Length];
            var nonFinite = new int[bodies.Length];
            var skips = new int[bodies.Length];
            var wasPlanted = new bool[bodies.Length, 2];
            var settings = UHPAGaitSettings.Default;
            foreach (var body in bodies)
            {
                Assert.That(body.Failure, Is.Null, body.name);
                Assert.That(body.IsTerrain, Is.True, body.name);
            }
            const float dt = 1f / 60;
            // Long enough for the slowest body to walk up and turn: (course + 5 legs) / (0.6 walk) + turn.
            for (int frame = 0; frame < 1500; frame++)
            {
                director.Tick(dt);
                for (int i = 0; i < bodies.Length; i++)
                {
                    var body = bodies[i];
                    var output = body.GaitSource.Output;
                    var state = body.GaitSource.State;
                    nonFinite[i] = output.NonFiniteInputCount;
                    bool stopping = state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling;
                    {
                        var hips = body.Rig[UHPA.Anatomy.BoneRole.Hips].position;
                        var velocity = (hips - hipsPrevious[i]) / dt;
                        if (frame > 60) hipsPeak[i] = Mathf.Max(hipsPeak[i], (velocity - hipsVelocity[i]).magnitude / dt / 9.81f);
                        hipsPrevious[i] = hips;
                        hipsVelocity[i] = velocity;
                    }
                    for (int side = 0; side < 2; side++)
                    {
                        var position = (Vector3)(side == 0 ? output.LeftFoot.Position : output.RightFoot.Position);
                        var velocity = (position - footPrevious[i, side]) / dt;
                        if (frame > 60 && !stopping)
                            footPeak[i] = Mathf.Max(footPeak[i], (velocity - footVelocity[i, side]).magnitude / dt / 9.81f);
                        footPrevious[i, side] = position;
                        footVelocity[i, side] = velocity;
                    }
                    resets[i] = state.ResetCount;
                    // Terrain §5, one tread per step: a stair landing is at most one step level (height
                    // step) from the other foot. The user saw feet skip treads on stations 4 and 5.
                    for (int side = 0; side < 2; side++)
                    {
                        var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                        var other = side == 0 ? state.RightFoot : state.LeftFoot;
                        if (body.Course.IsStairs && frame > 0 && foot.Planted != 0 && !wasPlanted[i, side]
                            && Mathf.Abs(Level(body, foot.ContactPosition) - Level(body, other.ContactPosition)) >= 2)
                            skips[i]++;
                        wasPlanted[i, side] = foot.Planted != 0;
                    }
                    var data = body.Character.RigData.Body;
                    float footLength = settings.FootLengthHeightFraction * data.Height;
                    var course = body.Course;
                    if (body.transform.position.y >= body.LaneOrigin.y + course.RootHeight(course.Run) - 1e-3f) topReached[i] = true;
                    for (int side = 0; side < 2; side++)
                    {
                        var foot = side == 0 ? output.LeftFoot : output.RightFoot;
                        var limb = side == 0 ? data.LeftLeg : data.RightLeg;
                        quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
                        for (int point = 0; point < 4; point++)
                        {
                            Vector3 world = (Vector3)(foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, footLength, point)));
                            float z = world.z - body.LaneOrigin.z;
                            float above = world.y - body.LaneOrigin.y - course.Height(world.x - body.LaneOrigin.x, z);
                            // Only points over the course itself (lanes are separate, the floor is flat).
                            lowest[i] = Mathf.Min(lowest[i], above);
                        }
                        if ((side == 0 ? state.LeftFoot : state.RightFoot).Planted == 0 || frame < 60) continue;
                        quaternion toRoot = math.inverse(body.Character.transform.rotation);
                        float3 rootPosition = body.Character.transform.position;
                        float3 hip = data.HipsReference + output.PelvisOffsetInRoot
                            + math.mul(output.PelvisRotation, limb.UpperReference - data.HipsReference);
                        float dorsi = math.degrees(GaitMath.AnkleDorsiflexion(limb, hip,
                            math.mul(toRoot, foot.Position - rootPosition), math.mul(toRoot, foot.Rotation)));
                        maxDorsi[i] = Mathf.Max(maxDorsi[i], dorsi);
                    }
                }
            }
            for (int i = 0; i < bodies.Length; i++)
                Debug.Log($"[TerrainShowcase] {bodies[i].name}: tread skips {skips[i]}, lowest sole {lowest[i] / bodies[i].LegReach:F4} L, ankle max {maxDorsi[i]:F1} deg, top {topReached[i]}, resets {resets[i]}, foot peak {footPeak[i]:F0} g, hips peak {hipsPeak[i]:F1} g");
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                float leg = body.LegReach;
                Assert.That(nonFinite[i], Is.Zero, body.name);
                Assert.That(resets[i], Is.Zero, body.name + " gait reset");
                // Station 7 (backward on the low stairs) is held to the forward acceptance since backward walking
                // rolls toe contact to heel off (was: ankle 48.8 deg, Watcher sole -0.024 L, mannequin -0.11 L).
                // Stations 8-9 (sideways on the low stairs and the 20 deg slope) are held to it since sideways
                // stair walking steps-to on known treads (was: 2-15 tread skips per body, soles down to
                // -0.24 L). Stations 10–12 (mantle, jumps, vaults) are held to no resets and finite input here; they have
                // their own tests (MantleShowcaseTests, JumpGaitTests, VaultShowcaseTests).
                if (body.StationIndex >= GaitShowcaseDirector.MantleStation) continue;
                // Sideways, one tread per step needs both soles side by side on one tread (the feet do not
                // cross). The mannequin's soles are 0.21 m wide (0.42 m for two) on the 0.34 m treads sized for
                // the Watcher, so its leading foot must reach two treads past the trailing one.
                if (!(body.StationIndex == 7 && 2f * SoleWidth(body) > body.Course.Tread))
                    Assert.That(skips[i], Is.Zero, body.name + " skipped a tread");
                Assert.That(topReached[i], Is.True, body.name + " never reached the top");
                Assert.That(lowest[i], Is.GreaterThanOrEqualTo(-.003f * leg), body.name + " sole below the course");
                // One-frame catch-up lag of the heel rise (worst 45.0 deg at the concave foot of the 30 deg slope).
                Assert.That(maxDorsi[i], Is.LessThanOrEqualTo(settings.AnkleDorsiflexionDegrees + 6f), body.name + " ankle range");
                // Regression guard, not a quality target: landing-plane clamping and frame-sized edge switches
                // produced up to 450 g; now at most 113 g (the remaining peak is the instant lift when a riser
                // stands right before the toe at liftoff).
                Assert.That(footPeak[i], Is.LessThanOrEqualTo(150f), body.name + " foot acceleration peak");
                // Regression guard: the unsmoothed pelvis target jumped with phase restarts and re-plans
                // (up to 38 g); with the pelvis spring at most 27 g (stairs, where leg reach caps it).
                Assert.That(hipsPeak[i], Is.LessThanOrEqualTo(35f), body.name + " hips acceleration peak");
            }
            yield return null;
        }
    }
}
#endif
