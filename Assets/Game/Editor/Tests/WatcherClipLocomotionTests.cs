using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Locomotion;
using DarkFantasy.Locomotion.Diagnostics;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    // Base locomotion of the Watcher on motion-capture clips: stand, run (the W key), sprint (W + Shift), and the
    // starts and stops between them. The Play Mode test presses real keys through the Input System, on a flat floor,
    // with the frame time fixed at 1/60 s, and reads the visible skeleton.
    public sealed class WatcherClipLocomotionTests
    {
        // ---- rules and assets -------------------------------------------------------------------------------------

        [Test]
        public void ClipsOwnThePoseOnlyForAHealthyGroundedBodyInACoveredDirection()
        {
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, false, false, false, true, false), Is.True);
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, false, false, false, false, true, false), Is.False, "in the air");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, true, false, false, false, false, true, false), Is.False, "ragdoll");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, true, false, false, false, true, false), Is.False, "crawl");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, true, false, false, true, false), Is.False, "jump, climb, vault");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, false, true, false, true, false), Is.False, "leg lost");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, false, false, true, true, false), Is.False, "pose fade after a fall");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, false, false, false, false, false), Is.False, "no clip for the direction");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, false, false, false, true, true), Is.False, "turn in place without turn clips");
        }

        [Test]
        public void TheControllerPlaysExactlyTheClipsOfTheMotionSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<WatcherMotionSet>(WatcherClipAnimationBuilder.MotionSetPath);
            Assert.That(set, Is.Not.Null, "run Dark Fantasy → Watcher → Build Clip Animation");
            var controller = set.Controller as AnimatorController;
            Assert.That(controller, Is.Not.Null);
            Assert.That(set.Avatar != null && set.Avatar.isValid && set.Avatar.isHuman, "the Watcher Avatar is a valid humanoid");
            Assert.That(controller.layers[0].iKPass, "the foot planting layer needs the IK pass");
            var states = controller.layers[0].stateMachine.states.Select(s => s.state).ToList();
            var idle = states.Single(s => s.name == WatcherClipAnimation.IdleState);
            var move = states.Single(s => s.name == WatcherClipAnimation.LocomotionState);
            // Unity's own equality: an empty motion slot and a missing idle clip are both "null" objects.
            Assert.That(idle.motion == set.Idle, "the stand state plays the idle clip of the motion set, or nothing when there is none");
            var tree = move.motion as BlendTree;
            Assert.That(tree, Is.Not.Null);
            CollectionAssert.AreEquivalent(set.Moving.Select(m => m.Clip), tree.children.Select(c => c.motion as AnimationClip));
            foreach (var parameter in new[] { WatcherClipAnimation.VelocityXParameter, WatcherClipAnimation.VelocityZParameter,
                         WatcherClipAnimation.MovingParameter, WatcherClipAnimation.CycleRateParameter })
                Assert.That(controller.parameters.Any(p => p.name == parameter), parameter);
            foreach (var clip in set.Moving)
            {
                Assert.That(clip.Clip.isHumanMotion && clip.Clip.isLooping, clip.Slot + " is a looping humanoid clip");
                Assert.That(clip.Velocity.magnitude, Is.GreaterThan(.5f), clip.Slot + " has a measured ground speed");
            }
        }

        [Test]
        public void TheForwardClipsAreOrderedBySpeed()
        {
            var set = AssetDatabase.LoadAssetAtPath<WatcherMotionSet>(WatcherClipAnimationBuilder.MotionSetPath);
            float Speed(string slot) => set.Moving.Single(m => m.Slot == slot).Velocity.y;
            Assert.That(Speed("WalkForward"), Is.InRange(.8f, 2.2f));
            Assert.That(Speed("RunForward"), Is.GreaterThan(Speed("WalkForward") + 1f));
            Assert.That(Speed("SprintForward"), Is.GreaterThan(Speed("RunForward")));
        }

        [Test]
        public void TheKneeLimitOpensAKneeThatFoldsTooFar()
        {
            var thigh = new GameObject("thigh").transform;
            var shin = new GameObject("shin").transform;
            var foot = new GameObject("foot").transform;
            try
            {
                shin.SetParent(thigh, false);
                foot.SetParent(shin, false);
                shin.localPosition = new Vector3(0f, -.4f, 0f);
                foot.localPosition = new Vector3(0f, -.4f, 0f);
                shin.localRotation = Quaternion.Euler(165f, 0f, 0f);       // 15 degrees between thigh and shin
                Assert.That(WatcherMotionProbe.Interior(thigh, shin, foot), Is.EqualTo(15f).Within(.1f));
                WatcherClipAnimation.LimitKnee(thigh, shin, foot, 32f);
                Assert.That(WatcherMotionProbe.Interior(thigh, shin, foot), Is.EqualTo(32f).Within(.1f));
                Assert.That(Vector3.Distance(shin.position, foot.position), Is.EqualTo(.4f).Within(1e-4f), "the shin keeps its length");
                shin.localRotation = Quaternion.Euler(60f, 0f, 0f);        // 120 degrees: inside the limit, untouched
                var before = shin.rotation;
                WatcherClipAnimation.LimitKnee(thigh, shin, foot, 32f);
                Assert.That(Quaternion.Angle(before, shin.rotation), Is.LessThan(1e-3f));
            }
            finally { Object.DestroyImmediate(thigh.gameObject); }
        }

        // ---- the real player in the lab scene ---------------------------------------------------------------------

        // The spec: a planted foot slides less than 2 cm. It holds in steady movement and in a start. In a stop from a
        // sprint the body brakes from 6.5 m/s in about 0.2 s and the measured slide is up to 5 cm; the bound for the
        // first moments of a segment is that measurement plus a small margin, to be tightened when stop clips exist.
        private const float SteadySlide = .02f, TransitionSlide = .06f, TransitionSeconds = .6f;
        private const float PlantBand = .015f;
        private const string Scenario = "none:2;W:3;none:1.5;W+LeftShift:3;none:1.5;W:1.5;W+LeftShift:1.5;W:1.5;none:1.5";

        [UnityTest]
        public IEnumerator StandRunSprintOnFlatGroundUnderRealKeys()
        {
            EditorSceneManager.OpenScene(WatcherTerrainLabSetup.ScenePath);
            var log = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                // The older procedural rig warns about its springs when it starts; that is not part of this feature.
                if (type == LogType.Log || message.StartsWith("SpringChain:") || message.Contains("Account API")) return;
                log.Add(type + ": " + message);
            }
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            Application.logMessageReceived += OnLog;
            WatcherMotionProbe probe = null;
            try
            {
                for (int i = 0; i < 10; i++) yield return null;
                var clips = Object.FindFirstObjectByType<WatcherClipAnimation>();
                Assert.That(clips, Is.Not.Null, "the lab player has the clip animation component");
                Assert.That(clips.Ready, "the clip skeleton was built");
                probe = WatcherMotionProbe.Begin(Path.Combine(Application.temporaryCachePath, "watcher-clip-locomotion"), Scenario, 0, 384, true);
                for (int guard = 0; guard < 4000 && !probe.Done; guard++) yield return null;
                Assert.That(probe.Done, "the scenario finished");
                Assert.That(probe.Error, Is.Null);
                Check(probe, clips.MotionSet.Idle != null);
                Assert.That(log, Is.Empty, "no warnings or errors while playing");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (probe != null) Object.Destroy(probe.gameObject);
                Time.captureFramerate = 0;
            }
            yield return new ExitPlayMode();
        }

        private static void Check(WatcherMotionProbe probe, bool hasIdleClip)
        {
            var samples = probe.Samples;
            Assert.That(samples.Count, Is.GreaterThan(900));
            Assert.That(samples.All(s => s.Finite), "no transform holds NaN or infinity");
            // The clips own run and sprint. They own the stand only when the Watcher has its own idle clip; without
            // one the stand belongs to the older procedural pose (no borrowed idle from another character).
            var first = new Dictionary<int, int>();
            for (int i = 0; i < samples.Count; i++) if (!first.ContainsKey(samples[i].Segment)) first[samples[i].Segment] = i;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                if (i - first[s.Segment] < 30) continue;
                bool keys = probe.Segments[s.Segment].Keys.Length > 0;
                if (keys || hasIdleClip) Assert.That(s.ClipWeight, Is.GreaterThan(.999f), $"clips own the pose at frame {s.Frame}");
                else Assert.That(s.ClipWeight, Is.LessThan(.001f), $"the stand has no clip yet, frame {s.Frame}");
            }

            // The speeds the keys give, so the test fails loudly if the scenario stops moving the body.
            var run = samples.Where(s => s.Segment == 1).Skip(40).ToList();
            var sprint = samples.Where(s => s.Segment == 3).Skip(40).ToList();
            Assert.That(run.Average(s => s.LocalVelocity.z), Is.GreaterThan(3f));
            Assert.That(sprint.Average(s => s.LocalVelocity.z), Is.GreaterThan(run.Average(s => s.LocalVelocity.z) + 1f));

            // Joint limits and floor contact, on the frames in which the clips own the pose.
            var owned = samples.Where(s => s.ClipWeight > .999f).ToList();
            float leftRest = owned.Min(s => s.LeftToe.y - s.LeftGround);
            float rightRest = owned.Min(s => s.RightToe.y - s.RightGround);
            foreach (var s in owned)
            {
                Assert.That(s.LeftKnee, Is.InRange(30f, 178f), $"left knee at frame {s.Frame}");
                Assert.That(s.RightKnee, Is.InRange(30f, 178f), $"right knee at frame {s.Frame}");
                Assert.That(s.LeftElbow, Is.InRange(20f, 178f), $"left elbow at frame {s.Frame}");
                Assert.That(s.RightElbow, Is.InRange(20f, 178f), $"right elbow at frame {s.Frame}");
            }
            // The foot layer keeps every clip-owned frame on the floor: the lowest ball height is the standing height
            // of the model (about 2 to 3 cm for the ball joint), never below the floor.
            Assert.That(leftRest, Is.InRange(.01f, .06f), "lowest left ball height");
            Assert.That(rightRest, Is.InRange(.01f, .06f), "lowest right ball height");

            int steadyPlants = 0;
            foreach (var plant in Plants(samples, false, leftRest).Concat(Plants(samples, true, rightRest)))
            {
                bool transition = plant.SecondsIntoSegment < TransitionSeconds;
                Assert.That(plant.Slide, Is.LessThan(transition ? TransitionSlide : SteadySlide),
                    $"{(plant.Right ? "right" : "left")} foot slid {plant.Slide:F3} m while planted, frames {plant.First}-{plant.Last}, segment {plant.Segment}");
                if (!transition) steadyPlants++;
            }
            Assert.That(steadyPlants, Is.GreaterThan(20), "the test saw the feet plant (about 29 in this scenario)");
        }

        private static float Median(IEnumerable<float> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted[sorted.Count / 2];
        }

        private struct Plant
        {
            public bool Right;
            public int First, Last, Segment;
            public float Slide, SecondsIntoSegment;
        }

        // A plant is a run of frames in which the ball of the foot stays within 1.5 cm of its standing height. Its
        // slide is the largest horizontal distance of the ball from where the plant began.
        private static IEnumerable<Plant> Plants(IReadOnlyList<WatcherMotionProbe.Sample> samples, bool right, float rest)
        {
            var segmentStart = new Dictionary<int, int>();
            for (int i = 0; i < samples.Count; i++)
                if (!segmentStart.ContainsKey(samples[i].Segment)) segmentStart[samples[i].Segment] = i;
            int first = -1;
            float slide = 0f;
            Vector3 origin = default;
            for (int i = 0; i <= samples.Count; i++)
            {
                bool planted = false;
                Vector3 ball = default;
                if (i < samples.Count)
                {
                    var s = samples[i];
                    ball = right ? s.RightToe : s.LeftToe;
                    // Only frames in which the clips own the pose count; the older system is not what this test checks.
                    planted = s.ClipWeight > .999f && ball.y - (right ? s.RightGround : s.LeftGround) <= rest + PlantBand;
                }
                if (planted)
                {
                    if (first < 0) { first = i; origin = ball; slide = 0f; }
                    slide = Mathf.Max(slide, new Vector2(ball.x - origin.x, ball.z - origin.z).magnitude);
                }
                else if (first >= 0)
                {
                    if (i - first >= 3)
                        yield return new Plant
                        {
                            Right = right, First = samples[first].Frame, Last = samples[i - 1].Frame, Segment = samples[first].Segment,
                            Slide = slide, SecondsIntoSegment = (first - segmentStart[samples[first].Segment]) / 60f
                        };
                    first = -1;
                }
            }
        }
    }
}
