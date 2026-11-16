#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class WallShowcaseTests
    {
        private Scene scene;

        public static GaitShowcaseDirector Build(out Scene temporaryScene, bool watcherOnly = false)
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            temporaryScene = (Scene)setup.GetMethod("BuildTerrainScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            GaitShowcaseDirector director = null;
            foreach (var root in temporaryScene.GetRootGameObjects())
            {
                director = root.GetComponentInChildren<GaitShowcaseDirector>();
                if (director != null) break;
            }
            Assert.That(director, Is.Not.Null);
            director.ConfigureWatcherOnly(watcherOnly);
            director.ManualStepping = true;
            director.Initialize();
            return director;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (scene.IsValid() && scene.isLoaded)
            {
                var unloading = SceneManager.UnloadSceneAsync(scene);
                if (unloading != null) yield return unloading;
            }
        }

        /// <summary>Distances use evaluated bone transforms after a rendered frame, not planned IK targets.</summary>
        public static void Measure(GaitShowcaseLoop body, out float sole, out float leftWrist,
            out float rightWrist, out float leftPalm, out float rightPalm)
        {
            sole = float.PositiveInfinity;
            leftWrist = rightWrist = leftPalm = rightPalm = float.PositiveInfinity;
            var data = body.Character.RigData.Body;
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? data.LeftLeg : data.RightLeg;
                var ankle = body.Rig[(BoneRole)leg.EndRole];
                quaternion soleRotation = math.mul((quaternion)ankle.rotation, math.inverse(leg.EndRotationInRoot));
                for (int point = 0; point < 4; point++)
                {
                    float3 world = (float3)ankle.position + math.mul(soleRotation,
                        FootClearance.SoleOffset(leg, body.GaitSettings.FootLengthHeightFraction * data.Height, point));
                    sole = Mathf.Min(sole, body.Walls.Clearance((Vector3)world - body.LaneOrigin));
                }
                var arm = side == 0 ? data.LeftArm : data.RightArm;
                var hand = body.Rig[(BoneRole)arm.EndRole];
                float wrist = body.Walls.Clearance(hand.position - body.LaneOrigin);
                Vector3 palm = hand.position + hand.rotation * (Vector3)(arm.PalmNormalLocal
                    * CrawlContact.PalmDepth(arm, data, body.GaitSettings));
                float palmClearance = body.Walls.Clearance(palm - body.LaneOrigin);
                if (side == 0) { leftWrist = wrist; leftPalm = palmClearance; }
                else { rightWrist = wrist; rightPalm = palmClearance; }
            }
        }

        [UnityTest]
        public IEnumerator ThreeBodiesPassWallsAndStopWithEvaluatedLimbsOutsideGeometry()
        {
            var director = Build(out scene);
            var bodies = Array.FindAll(director.Bodies, body => body.IsWalls);
            Assert.That(bodies.Length, Is.EqualTo(3));
            float duration = 0f;
            foreach (var body in bodies)
            {
                Assert.That(body.Failure, Is.Null, body.name);
                Assert.That(body.Walls.WallCount, Is.EqualTo(4));
                Assert.That(body.Walls.CorridorWidth, Is.EqualTo(1.4f * body.Walls.ShoulderWidth).Within(.0001f));
                duration = Mathf.Max(duration, body.WallStopSeconds + 2f);
            }
            var minimumSole = new float[3];
            var minimumWrist = new float[3];
            var minimumPalm = new float[3];
            var braceSeen = new bool[3];
            var plantedSeconds = new float[3];
            var maximumPalmPlaneError = new float[3];
            var minimumPalmNormalDot = new float[3];
            var peakHandStep = new float[3];
            var previousHands = new Vector3[3, 2];
            for (int i = 0; i < 3; i++)
            {
                minimumSole[i] = minimumWrist[i] = minimumPalm[i] = float.PositiveInfinity;
                minimumPalmNormalDot[i] = 1f;
            }
            for (int frame = 0; frame < Mathf.CeilToInt(duration * 60f); frame++)
            {
                director.Tick(1f / 60f);
                yield return null;
                for (int i = 0; i < bodies.Length; i++)
                {
                    var body = bodies[i];
                    Measure(body, out float sole, out float lw, out float rw, out float lp, out float rp);
                    minimumSole[i] = Mathf.Min(minimumSole[i], sole / body.LegReach);
                    minimumWrist[i] = Mathf.Min(minimumWrist[i], Mathf.Min(lw, rw) / body.LegReach);
                    minimumPalm[i] = Mathf.Min(minimumPalm[i], Mathf.Min(lp, rp) / body.LegReach);
                    var data = body.Character.RigData.Body;
                    var brace = body.GaitSource.State.WallBrace;
                    braceSeen[i] |= brace.Active != 0;
                    for (int side = 0; side < 2; side++)
                    {
                        var hand = body.Rig[side == 0 ? BoneRole.LeftHand : BoneRole.RightHand];
                        // Exclude initial binding/evaluation; measure actual world travel per 60 Hz frame.
                        if (frame > 60)
                            peakHandStep[i] = Mathf.Max(peakHandStep[i],
                                Vector3.Distance(hand.position, previousHands[i, side]) / body.LegReach);
                        previousHands[i, side] = hand.position;
                    }
                    if (brace.Active != 0 && brace.Weight >= 1f - 1e-5f)
                    {
                        plantedSeconds[i] += 1f / 60f;
                        var arm = brace.Left != 0 ? data.LeftArm : data.RightArm;
                        var hand = body.Rig[(BoneRole)arm.EndRole];
                        Vector3 normal = ((Vector3)brace.Normal).normalized;
                        Vector3 volar = hand.rotation * (Vector3)arm.PalmNormalLocal;
                        Vector3 palm = hand.position + volar * CrawlContact.PalmDepth(arm, data, body.GaitSettings);
                        float planeError = Mathf.Abs(Vector3.Dot(palm - (Vector3)brace.Palm, normal)) / body.LegReach;
                        maximumPalmPlaneError[i] = Mathf.Max(maximumPalmPlaneError[i], planeError);
                        minimumPalmNormalDot[i] = Mathf.Min(minimumPalmNormalDot[i], Vector3.Dot(volar.normalized, -normal));
                    }
                }
            }
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                Debug.Log($"[Walls] {body.name}: evaluated sole {minimumSole[i]:F5} L, wrist {minimumWrist[i]:F5} L, palm {minimumPalm[i]:F5} L; brace {braceSeen[i]}, planted {plantedSeconds[i]:F3} s, palm plane error {maximumPalmPlaneError[i]:F5} L, volar dot {minimumPalmNormalDot[i]:F5}, peak hand step {peakHandStep[i]:F5} L/frame");
                Assert.That(body.GaitSource.Output.ResetCount, Is.Zero, body.name);
                Assert.That(body.GaitSource.Output.NonFiniteInputCount, Is.Zero, body.name);
                Assert.That(body.transform.position.z - body.LaneOrigin.z, Is.EqualTo(body.Walls.StopZ).Within(.001f));
                Assert.That(minimumSole[i], Is.GreaterThanOrEqualTo(-.003f), body.name + " evaluated sole in wall");
                Assert.That(minimumWrist[i], Is.GreaterThanOrEqualTo(.015f), body.name + " evaluated wrist clearance");
                Assert.That(minimumPalm[i], Is.GreaterThanOrEqualTo(-.003f), body.name + " evaluated palm in wall");
                Assert.That(peakHandStep[i], Is.LessThanOrEqualTo(.25f), body.name + " evaluated hand pose jump at 60 Hz");
                if (body.BodyIndex == 2)
                {
                    Assert.That(braceSeen[i], Is.False, body.name + " slow approach must not brace");
                    Assert.That(plantedSeconds[i], Is.Zero, body.name + " slow approach planted a brace");
                }
                else
                {
                    Assert.That(braceSeen[i], Is.True, body.name + " hard walk stop never braced");
                    Assert.That(plantedSeconds[i], Is.GreaterThanOrEqualTo(.3f), body.name + " palm contact too short");
                    Assert.That(maximumPalmPlaneError[i], Is.LessThanOrEqualTo(.01f), body.name + " evaluated palm left the planted wall plane");
                    Assert.That(minimumPalmNormalDot[i], Is.GreaterThan(.98f), body.name + " evaluated palm is not flat against the wall");
                    Assert.That(body.GaitSource.State.WallBrace.Active, Is.Zero, body.name + " brace did not release");
                }
            }
        }
    }
}
#endif
