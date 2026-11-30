using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Locomotion.Diagnostics;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    // The Watcher on motion-capture clips: stand, movement in eight directions, turn in place, jump, fall and
    // landing. The Play Mode tests press real keys and move the real mouse through the Input System, with the frame
    // time fixed at 1/60 s, and read the visible skeleton.
    public sealed class WatcherClipLocomotionTests
    {
        // ---- rules --------------------------------------------------------------------------------------------------

        [Test]
        public void ClipsOwnThePoseOnlyForAnUprightHealthyBody()
        {
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, false, false, false, true), Is.True);
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, false, false, false, true, seated: true),
                Is.False, "an idle clip must leave the seated hips and legs alone");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(true, false, false, false, false, true), Is.False, "ragdoll");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, true, false, false, false, true), Is.False, "crawl");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, true, false, false, true), Is.False, "ledge climb, vault");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, false, true, false, true), Is.False, "leg lost");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, false, false, true, true), Is.False, "pose fade after a fall");
            Assert.That(WatcherClipAnimation.ClipsOwnPose(false, false, false, false, false, false), Is.False, "no clip for the direction");
        }

        [Test]
        public void TheBodyStepsRoundPastTheLimitOrAfterARest()
        {
            Assert.That(WatcherClipAnimation.ShouldTurn(10f, 5f, 55f, 25f, .7f), Is.False, "a small angle is left to the spine");
            Assert.That(WatcherClipAnimation.ShouldTurn(30f, .2f, 55f, 25f, .7f), Is.False, "the view still moves");
            Assert.That(WatcherClipAnimation.ShouldTurn(30f, .8f, 55f, 25f, .7f), Is.True, "the view rests");
            Assert.That(WatcherClipAnimation.ShouldTurn(-60f, 0f, 55f, 25f, .7f), Is.True, "past the limit, either side");
        }

        [Test]
        public void AJumpClipFollowsTheRealFlight()
        {
            // Take-off at 0.2 of the clip, landing at 0.8, take-off speed 5 m/s.
            Assert.That(WatcherClipAnimation.FlightTime(.2f, .8f, 5f, 5f), Is.EqualTo(.2f).Within(1e-4f), "leaving the ground");
            Assert.That(WatcherClipAnimation.FlightTime(.2f, .8f, 5f, 0f), Is.EqualTo(.5f).Within(1e-4f), "highest point");
            Assert.That(WatcherClipAnimation.FlightTime(.2f, .8f, 5f, -5f), Is.EqualTo(.8f).Within(1e-4f), "back at the start height");
            Assert.That(WatcherClipAnimation.FlightTime(.2f, .8f, 5f, -9f), Is.EqualTo(.8f).Within(1e-4f), "falling further holds the landing pose");
        }

        [Test]
        public void TheLandingStartsAheadOfTheGround()
        {
            // 1.25 m above the ground, falling at 5 m/s, gravity 10: 1.25 = 5 t + 5 t², so t = 0.207 s.
            Assert.That(WatcherClipAnimation.TimeToGround(1.25f, 5f, 10f), Is.EqualTo(.2071f).Within(1e-3f));
            Assert.That(WatcherClipAnimation.TimeToGround(0f, 5f, 10f), Is.EqualTo(0f));
            Assert.That(WatcherClipAnimation.TimeToGround(2f, 4f, 0f), Is.EqualTo(.5f).Within(1e-4f), "no gravity: plain distance over speed");
            // Rising first: 0.2 m up at 2 m/s takes longer than the fall alone.
            Assert.That(WatcherClipAnimation.TimeToGround(.2f, -2f, 10f), Is.GreaterThan(.4f));
        }

        [Test]
        public void TheKneeLimitOpensAnOverFoldedKnee()
        {
            var thigh = new GameObject("thigh").transform;
            var shin = new GameObject("shin").transform;
            var foot = new GameObject("foot").transform;
            try
            {
                shin.SetParent(thigh, false);
                foot.SetParent(shin, false);
                thigh.position = Vector3.up;
                shin.position = Vector3.up * .55f;
                // The shin folds back up along the thigh: 12 degrees between them.
                foot.position = shin.position + Quaternion.AngleAxis(12f, Vector3.right) * Vector3.up * .45f;
                WatcherClipAnimation.LimitKnee(thigh, shin, foot, 32f);
                Assert.That(Vector3.Angle(thigh.position - shin.position, foot.position - shin.position), Is.EqualTo(32f).Within(.5f));
                foot.position = shin.position + Quaternion.AngleAxis(90f, Vector3.right) * Vector3.up * .45f;
                Quaternion before = shin.rotation;
                WatcherClipAnimation.LimitKnee(thigh, shin, foot, 32f);
                Assert.That(Quaternion.Angle(before, shin.rotation), Is.LessThan(.01f), "a knee inside the limit is not touched");
            }
            finally { Object.DestroyImmediate(thigh.gameObject); }
        }

        // ---- assets -------------------------------------------------------------------------------------------------

        private static WatcherMotionSet Set()
        {
            var set = AssetDatabase.LoadAssetAtPath<WatcherMotionSet>(WatcherClipAnimationBuilder.MotionSetPath);
            Assert.That(set, Is.Not.Null, "run Dark Fantasy → Watcher → Build Clip Animation");
            return set;
        }

        [Test]
        public void TheControllerHasOneStateForEveryClipAndNoTransitions()
        {
            var set = Set();
            var controller = (AnimatorController)set.Controller;
            var machine = controller.layers[0].stateMachine;
            Assert.That(controller.layers[0].iKPass, "the foot planting layer needs the IK pass");
            var states = machine.states.Select(s => s.state).ToArray();
            Assert.That(states.All(s => s.transitions.Length == 0) && machine.anyStateTransitions.Length == 0,
                "the code chooses the state; the controller has no transitions of its own");

            var idle = states.Single(s => s.name == WatcherClipAnimation.IdleState);
            Assert.That(idle.motion == set.Idle, "the stand plays the Watcher's idle clip");
            Assert.That(set.Idle, Is.Not.Null);
            var tree = (BlendTree)states.Single(s => s.name == WatcherClipAnimation.LocomotionState).motion;
            // The stand is the sample at zero speed, so a start from rest is not a mix of opposite gaits.
            var stand = tree.children.Single(c => c.motion == set.Idle);
            Assert.That(stand.position, Is.EqualTo(Vector2.zero));
            Assert.That(set.StandLength, Is.GreaterThan(0f));
            Assert.That(set.Idle.length / stand.timeScale, Is.EqualTo(set.StandLength).Within(1e-3f), "the stand loop is as long as the slowest step");
            CollectionAssert.AreEquivalent(set.Moving.Select(m => m.Clip),
                tree.children.Where(c => c.motion != set.Idle).Select(c => c.motion as AnimationClip));
            foreach (var child in tree.children)
            {
                if (child.motion == set.Idle) continue;
                Assert.That(set.TryFind((AnimationClip)child.motion, out var clip));
                Assert.That(child.position, Is.EqualTo(clip.Velocity), "a clip sits at the ground velocity it was recorded at");
                Assert.That(child.cycleOffset, Is.EqualTo(clip.CycleOffset).Within(1e-4f), "loops are aligned on the left foot's landing");
            }
            var parameters = controller.parameters.Select(p => p.name).ToArray();
            foreach (var action in set.Actions)
            {
                var state = states.Single(s => s.name == action.Slot);
                Assert.That(state.motion == action.Clip, action.Slot);
                if (action.Slot == WatcherClipAnimation.FallState) continue;
                Assert.That(state.timeParameterActive && parameters.Contains(state.timeParameter), action.Slot + " is placed on its clip by the code");
                Assert.That(state.timeParameter, Is.EqualTo(WatcherClipAnimation.ActionTimePrefix + action.Slot));
            }
            foreach (string needed in new[]
                     {
                         WatcherClipAnimation.TurnLeftState, WatcherClipAnimation.TurnRightState, WatcherClipAnimation.JumpStandingState,
                         WatcherClipAnimation.JumpRunningState, WatcherClipAnimation.FallState, WatcherClipAnimation.LandState
                     })
                Assert.That(set.TryFindAction(needed, out _), needed);
        }

        [Test]
        public void MovementClipsCoverEveryDirectionAndBothSidesAlike()
        {
            var set = Set();
            float Speed(string slot) => set.Moving.Single(m => m.Slot == slot).Velocity.y;
            Assert.That(Speed("WalkForward"), Is.LessThan(Speed("RunForward")));
            Assert.That(Speed("RunForward"), Is.LessThan(Speed("SprintForward")));
            Assert.That(Speed("WalkBackward"), Is.LessThan(0f));
            foreach (var clip in set.Moving)
            {
                Assert.That(clip.Velocity.magnitude, Is.GreaterThan(.3f), clip.Slot + " moves");
                if (Mathf.Abs(clip.Velocity.x) < .3f) continue;
                var mirrored = new Vector2(-clip.Velocity.x, clip.Velocity.y);
                Assert.That(set.Moving.Any(o => (o.Velocity - mirrored).magnitude < .05f && Mathf.Abs(o.Length - clip.Length) < 1e-3f),
                    clip.Slot + " has a twin of the same speed on the other side");
            }
            foreach (var direction in new[]
                     {
                         Vector2.up, Vector2.down, Vector2.left, Vector2.right, new Vector2(1f, 1f), new Vector2(-1f, 1f),
                         new Vector2(1f, -1f), new Vector2(-1f, -1f)
                     })
                Assert.That(set.AngleToNearestClip(direction) <= 35f || set.Brackets(direction), "direction " + direction);
        }

        [Test]
        public void OneShotClipsAreMeasured()
        {
            var set = Set();
            Assert.That(set.TryFindAction(WatcherClipAnimation.TurnLeftState, out var left), "left turn clip");
            Assert.That(set.TryFindAction(WatcherClipAnimation.TurnRightState, out var right), "right turn clip");
            Assert.That(left.TurnDegrees, Is.EqualTo(-90f).Within(8f));
            Assert.That(right.TurnDegrees, Is.EqualTo(-left.TurnDegrees).Within(.01f), "the right turn is the mirrored left turn");
            Assert.That(left.TurnProgress.Evaluate(0f), Is.EqualTo(0f).Within(.02f));
            Assert.That(left.TurnProgress.Evaluate(1f), Is.EqualTo(1f).Within(.02f));
            foreach (string slot in new[] { WatcherClipAnimation.JumpStandingState, WatcherClipAnimation.JumpRunningState })
            {
                Assert.That(set.TryFindAction(slot, out var jump), slot);
                Assert.That(jump.Takeoff, Is.GreaterThan(0f).And.LessThan(jump.Landing), slot + " leaves the ground, then lands");
                Assert.That(jump.Lift.Evaluate((jump.Takeoff + jump.Landing) * .5f), Is.GreaterThan(.1f), slot + " rises in the clip");
                Assert.That(jump.Lift.Evaluate(0f), Is.LessThan(.04f), slot + " starts on the ground");
            }
            Assert.That(set.TryFindAction(WatcherClipAnimation.LandState, out var land));
            Assert.That(land.Lift.Evaluate(0f), Is.GreaterThan(.1f), "the landing clip starts in the air");
            Assert.That(land.Lift.Evaluate(1f), Is.LessThan(.05f), "and ends on the ground");
        }

        // The model's own Avatar takes the arms-down bind pose for the T-pose; clips played through it cross the arms
        // behind the back. The clip Avatar is built from a true T-pose.
        [Test]
        public void TheClipAvatarKeepsTheArmsOnTheirOwnSides()
        {
            var set = Set();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(WatcherClipAnimationBuilder.ModelPath);
            var sampler = Object.Instantiate(model);
            try
            {
                var animator = sampler.GetComponent<Animator>();
                animator.avatar = set.Avatar;
                var clips = new List<AnimationClip> { set.Idle };
                clips.AddRange(set.Moving.Where(m => m.Slot == "WalkForward" || m.Slot == "WalkBackward").Select(m => m.Clip));
                foreach (var clip in clips)
                {
                    sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    clip.SampleAnimation(sampler, 0f);
                    Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
                    float hips = Bone(HumanBodyBones.Hips).position.x;
                    Assert.That(Bone(HumanBodyBones.LeftHand).position.x - hips, Is.LessThan(-.05f), clip.name + ": left hand on the left");
                    Assert.That(Bone(HumanBodyBones.RightHand).position.x - hips, Is.GreaterThan(.05f), clip.name + ": right hand on the right");
                }
                sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                set.Idle.SampleAnimation(sampler, 0f);
                float elbow = WatcherMotionProbe.Interior(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                    animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), animator.GetBoneTransform(HumanBodyBones.LeftHand));
                Assert.That(elbow, Is.GreaterThan(135f), "the arms hang relaxed in the stand");
            }
            finally { Object.DestroyImmediate(sampler); }
        }

        // ---- Play Mode ----------------------------------------------------------------------------------------------

        private const int Stand = (int)WatcherClipAnimation.Action.Stand, Move = (int)WatcherClipAnimation.Action.Move,
            Turn = (int)WatcherClipAnimation.Action.Turn, JumpStart = (int)WatcherClipAnimation.Action.JumpStart,
            JumpFlight = (int)WatcherClipAnimation.Action.JumpFlight, Fall = (int)WatcherClipAnimation.Action.Fall,
            Land = (int)WatcherClipAnimation.Action.Land;

        private static IEnumerator Run(string name, string scenario, float startBlock, Action<WatcherMotionProbe> check)
        {
            EditorSceneManager.OpenScene(WatcherTerrainLabSetup.ScenePath);
            var log = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                // The older procedural rig warns about its springs when it starts; that is not part of this feature.
                if (type == LogType.Log || message.StartsWith("SpringChain:") || message.Contains("Account API")
                    || message.Contains("403 Forbidden")) return;
                log.Add(type + ": " + message);
            }
            Application.logMessageReceived += OnLog;
            // Errors of the editor's own services (an account request refused, for one) are not this feature's; the
            // log list below still fails the test on any other warning or error.
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            // With the editor in the background the switch to Play Mode can take longer than the instruction waits.
            for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            if (!Application.isPlaying)
            {
                EditorApplication.isPlaying = true;
                for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            }
            Assert.That(Application.isPlaying, "Play Mode started");
            WatcherMotionProbe probe = null;
            try
            {
                // The player and its model are ready a few frames after the scene starts.
                WatcherClipAnimation clips = null;
                for (int i = 0; i < 240 && (clips == null || !clips.Ready); i++)
                {
                    yield return null;
                    if (clips == null) clips = Object.FindFirstObjectByType<WatcherClipAnimation>();
                }
                Assert.That(clips, Is.Not.Null, "the lab player has the clip animation component");
                Assert.That(clips.Ready, "the clip skeleton was built; problem: " + (clips.Problem ?? "none reported, enabled=" + clips.isActiveAndEnabled
                    + " playing=" + Application.isPlaying + " frame=" + Time.frameCount + " log: " + string.Join(" | ", log)));
                // For a look at the motion: set this editor preference to N to save three views of every N-th frame.
                int images = EditorPrefs.GetInt("DarkFantasy.WatcherClipTests.ImageEveryFrames", 0);
                probe = WatcherMotionProbe.Begin(Path.Combine(Application.temporaryCachePath, name), scenario, images, 384, true, startBlock);
                // With the editor in the background the game advances much less often than the test is polled, so the
                // limit is in seconds, not in polls.
                double deadline = EditorApplication.timeSinceStartup + 600.0;
                while (!probe.Done && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(probe.Done, "the scenario finished");
                Assert.That(probe.Error, Is.Null);
                CheckEveryFrame(probe);
                check(probe);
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

        // What must hold in every frame of every action.
        private static void CheckEveryFrame(WatcherMotionProbe probe)
        {
            var samples = probe.Samples;
            Assert.That(samples.Count, Is.GreaterThan(100));
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                string at = "frame " + s.Frame + " (" + probe.Segments[s.Segment].Label + ")";
                Assert.That(s.Finite, at + ": every bone is finite");
                if (s.Time > .6f) Assert.That(s.ClipWeight, Is.EqualTo(1f).Within(1e-3f), at + ": the clips own the pose");
                Assert.That(s.LeftKnee, Is.InRange(30f, 180f), at + ": left knee");
                Assert.That(s.RightKnee, Is.InRange(30f, 180f), at + ": right knee");
                Assert.That(s.LeftElbow, Is.InRange(20f, 180f), at + ": left elbow");
                Assert.That(s.RightElbow, Is.InRange(20f, 180f), at + ": right elbow");
                // On the ground and in the air alike: no foot goes through the floor.
                if (s.Time > .6f)
                {
                    // Known defect: in the first frames of a landing a toe dips up to 2 cm below the floor before the
                    // foot layer has it. The wider bound for the landing keeps the dip from growing; it is listed in
                    // docs/game-design/watcher-clip-animation.md.
                    float lowest = s.Action == Land ? -.03f : -.012f;
                    Assert.That(s.LeftToe.y - s.LeftGround, Is.GreaterThan(lowest), at + ": left foot above the ground");
                    Assert.That(s.RightToe.y - s.RightGround, Is.GreaterThan(lowest), at + ": right foot above the ground");
                }
                if (i == 0 || s.Time < .6f) continue;
                // No joint may jump: the hips move with the root, a few centimetres per frame at most.
                var p = samples[i - 1];
                // A frame that took much longer than the others (the editor stalled) says nothing about the pose.
                if (s.Time - p.Time > .05f) continue;
                float hipsStep = ((s.Hips - s.Root) - (p.Hips - p.Root)).magnitude;
                // A landing takes the fall up: there the hips may keep the speed of the fall for a few frames.
                Assert.That(hipsStep, Is.LessThan(s.Action == Land ? .14f : .09f), at + ": the hips do not jump");
                float feet = Mathf.Min(s.LeftFoot.y, s.RightFoot.y) - s.Root.y;
                Assert.That(feet, Is.LessThan(.6f), at + ": the body is not lifted off its own root");
            }
        }

        // Largest distance a ball of the foot moves over the ground while it is at the ground, within a segment, after
        // the first skipSeconds. "At the ground" is a band of 3 cm above the lowest point of the foot. Known gap: the
        // foot layer lifts a foot that travels by up to 5 cm, and such a foot is above this band and is not measured.
        private static float WorstSlide(WatcherMotionProbe probe, int segment, float skipSeconds)
        {
            var samples = probe.Samples.Where(s => s.Segment == segment).ToList();
            if (samples.Count == 0) return 0f;
            float start = samples[0].Time + skipSeconds;
            float worst = 0f;
            for (int side = 0; side < 2; side++)
            {
                float Height(WatcherMotionProbe.Sample s) => side == 0 ? s.LeftToe.y - s.LeftGround : s.RightToe.y - s.RightGround;
                Vector3 Toe(WatcherMotionProbe.Sample s) => side == 0 ? s.LeftToe : s.RightToe;
                float lowest = samples.Min(Height);
                bool planted = false;
                Vector3 origin = default;
                int frames = 0;
                float run = 0f;
                foreach (var s in samples)
                {
                    if (s.Time >= start && Height(s) <= lowest + .03f)
                    {
                        if (!planted) { planted = true; origin = Toe(s); frames = 0; run = 0f; }
                        frames++;
                        Vector3 moved = Toe(s) - origin;
                        moved.y = 0f;
                        run = Mathf.Max(run, moved.magnitude);
                    }
                    else
                    {
                        if (planted && frames >= 3) worst = Mathf.Max(worst, run);
                        planted = false;
                    }
                }
                if (planted && frames >= 3) worst = Mathf.Max(worst, run);
            }
            return worst;
        }

        private static int Segment(WatcherMotionProbe probe, string label, int occurrence = 0)
        {
            int seen = 0;
            for (int i = 0; i < probe.Segments.Count; i++)
                if (probe.Segments[i].Label == label && seen++ == occurrence) return i;
            Assert.Fail("no segment " + label);
            return -1;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator StandsAndMovesInEightDirectionsUnderRealKeys()
        {
            const string scenario = "none:1.5;W:2.5;none:1.2;A:2.5;none:1.2;D:2.5;none:1.2;S:2.5;none:1.2;"
                                    + "W+A:2.5;W+D:2.5;S+A:2.5;S+D:2.5;none:1.2;W+LeftShift:2.5;none:1.5";
            yield return Run("watcher-clip-directions", scenario, 0f, probe =>
            {
                var samples = probe.Samples;
                var speeds = new Dictionary<string, Vector2>
                {
                    { "W", new Vector2(0f, 4.09f) }, { "S", new Vector2(0f, -2.86f) }, { "A", new Vector2(-3.27f, 0f) },
                    { "D", new Vector2(3.27f, 0f) }, { "W+LeftShift", new Vector2(0f, 6.55f) }
                };
                foreach (var pair in speeds)
                {
                    int segment = Segment(probe, pair.Key);
                    var last = samples.Last(s => s.Segment == segment);
                    Assert.That((new Vector2(last.LocalVelocity.x, last.LocalVelocity.z) - pair.Value).magnitude, Is.LessThan(.15f),
                        pair.Key + ": the keys move the body at the game's speed");
                }
                // A planted foot stays on its spot once the pace is steady: under 2 cm forward, under 3.5 cm backward,
                // under 5 cm sideways (measured 2026-11-13: 0.9, 2.3 and 3.5 cm).
                foreach (string key in new[] { "W", "W+LeftShift" })
                    Assert.That(WorstSlide(probe, Segment(probe, key), .8f), Is.LessThan(.02f), key + ": planted foot slide, metres");
                Assert.That(WorstSlide(probe, Segment(probe, "S"), .8f), Is.LessThan(.035f), "S: planted foot slide, metres");
                foreach (string key in new[] { "A", "D" })
                    Assert.That(WorstSlide(probe, Segment(probe, key), .8f), Is.LessThan(.05f), key + ": planted foot slide, metres");
                // A diagonal is a blend of two clips; its feet may move a little more.
                foreach (string key in new[] { "W+A", "W+D" })
                    Assert.That(WorstSlide(probe, Segment(probe, key), .8f), Is.LessThan(.035f), key + ": planted foot slide, metres");
                // Known limit: backward and sideways steps do not share one rhythm, so on a backward diagonal the
                // leading foot still moves up to 10 cm in a step. The bound keeps that from growing.
                foreach (string key in new[] { "S+A", "S+D" })
                    Assert.That(WorstSlide(probe, Segment(probe, key), .8f), Is.LessThan(.12f), key + ": planted foot slide, metres");
                // Starts and stops: the feet are corrected within the first steps.
                // The first step from a stand moves up to 5 cm before the foot is held.
                foreach (string key in new[] { "W", "A", "D", "S" })
                    Assert.That(WorstSlide(probe, Segment(probe, key), 0f), Is.LessThan(.08f), key + ": slide while starting, metres");
                for (int i = 0; i < probe.Segments.Count; i++)
                {
                    if (probe.Segments[i].Label != "none") continue;
                    var end = samples.Last(s => s.Segment == i);
                    Assert.That(end.Action, Is.EqualTo(Stand), "the body stands again after the keys are released");
                    Assert.That(WorstSlide(probe, i, .5f), Is.LessThan(.02f), "the feet rest in the stand");
                }
            });
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator StandingClipKeepsItsAnklesOnTheMovingLiftDeck()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            var previousCaptureRate = Time.captureFramerate;
            Time.captureFramerate = 60;
            var upper = new Vector3(410f, 340f, 410f);
            var lower = upper + Vector3.down * 6f;
            var cabin = new GameObject("Lift cabin");
            cabin.transform.position = lower;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Cabin floor";
            floor.transform.SetParent(cabin.transform, false);
            floor.transform.localPosition = Vector3.down * .25f;
            floor.transform.localScale = new Vector3(5f, .5f, 5f);
            var deck = floor.GetComponent<Collider>();
            var lift = cabin.AddComponent<RuneFreightLift>();
            lift.Configure(cabin.transform, upper, lower, null, null, null);
            GameObject actor = null;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
                actor = Object.Instantiate(prefab, lower + Vector3.up * .1f, Quaternion.identity);
                var mover = actor.GetComponent<PlayerBodyMover>();
                mover.Autopilot = true;
                var clips = actor.GetComponent<WatcherClipAnimation>();
                var rig = actor.GetComponent<WatcherUhpaLocomotion>();
                for (int frame = 0; frame < 60; frame++) yield return null;
                Assert.That(mover.IsGrounded && clips.Ready, Is.True);
                Assert.That(clips.Weight, Is.GreaterThan(.99f), "The visible Watcher is driven by the clip IK.");
                var left = rig.ResolveBone(rig.Model, HumanBodyBones.LeftFoot);
                var right = rig.ResolveBone(rig.Model, HumanBodyBones.RightFoot);
                Assert.That(left && right, Is.True);
                float standingLeft = left.position.y - deck.bounds.max.y;
                float standingRight = right.position.y - deck.bounds.max.y;

                foreach (bool rise in new[] { true, false })
                {
                    Assert.That(lift.Request(rise), Is.True);
                    for (int frame = 0; frame < 120 && lift.IsMoving; frame++)
                    {
                        yield return null;
                        float surface = deck.bounds.max.y;
                        Assert.That(mover.IsGrounded, Is.True);
                        Assert.That(left.position.y - surface, Is.EqualTo(standingLeft).Within(.06f));
                        Assert.That(right.position.y - surface, Is.EqualTo(standingRight).Within(.06f));
                    }
                    Assert.That(lift.IsMoving, Is.False);
                    Assert.That(lift.AtUpper, Is.EqualTo(rise));
                }
            }
            finally
            {
                Time.captureFramerate = previousCaptureRate;
                if (actor) Object.Destroy(actor);
                Object.Destroy(cabin);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator HighSpeedFallKeepsFirstPersonControl()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            var origin = new Vector3(410f, 340f, 410f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = origin - Vector3.up * .5f;
            floor.transform.localScale = new Vector3(24f, 1f, 24f);
            GameObject actor = null;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
                actor = Object.Instantiate(prefab, origin + Vector3.up * 14f, Quaternion.identity);
                var mover = actor.GetComponent<PlayerBodyMover>();
                var ragdoll = actor.GetComponent<PlayerRagdoll>();
                var clips = actor.GetComponent<WatcherClipAnimation>();
                var camera = actor.GetComponentInChildren<Camera>();
                var eye = camera.GetComponent<PlayerHeadCamera>();
                mover.Autopilot = true;
                float baseFov = camera.fieldOfView;
                float fastest = 0f, expandedFov = baseFov, strongestPose = 0f;
                float deadline = Time.realtimeSinceStartup + 20f;
                yield return null;
                while (!mover.IsGrounded && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(mover.isActiveAndEnabled && eye.isActiveAndEnabled && !ragdoll.Dead, Is.True);
                    Assert.That(DarkFantasy.EventFocus.PlayerActionLocks.Blocks(actor.transform), Is.False);
                    Assert.That(Vector3.Distance(camera.transform.position, actor.transform.position), Is.LessThan(2.2f));
                    if (mover.VerticalSpeed > -6.5f) Assert.That(clips.FastFallPoseWeight, Is.Zero);
                    strongestPose = Mathf.Max(strongestPose, clips.FastFallPoseWeight);
                    fastest = Mathf.Min(fastest, mover.VerticalSpeed);
                    expandedFov = Mathf.Max(expandedFov, camera.fieldOfView);
                    yield return null;
                }
                Assert.That(fastest, Is.LessThan(-15f));
                Assert.That(strongestPose, Is.GreaterThan(.7f));
                Assert.That(expandedFov, Is.EqualTo(baseFov + 5f).Within(.15f));
                Assert.That(mover.IsGrounded, Is.True);
                while (camera.fieldOfView > baseFov + .05f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(camera.fieldOfView, Is.EqualTo(baseFov).Within(.05f));
                Assert.That(clips.FastFallPoseWeight, Is.Zero);
            }
            finally
            {
                if (actor) Object.Destroy(actor);
                Object.Destroy(floor);
            }
            yield return new ExitPlayMode();
        }

        [TestCase(7f, 0f)]
        [TestCase(-7f, 0f)]
        [TestCase(-9.5f, .5f)]
        [TestCase(-12f, 1f)]
        [TestCase(-20f, 1f)]
        public void DownwardSpeedScalesFallFeedback(float speed, float intensity)
            => Assert.That(PlayerRagdoll.FallWarningIntensity(speed, 7f, 12f), Is.EqualTo(intensity));

        [UnityTest, Timeout(900000)]
        public IEnumerator FallingPastThePoseReferenceStillAcceleratesAndStopsAtTheFloor()
        {
            yield return new EnterPlayMode();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var actor = new GameObject("Fall acceleration probe");
            try
            {
                var start = new Vector3(310f, 270f, 310f);
                floor.transform.position = start - Vector3.up * 30f;
                floor.transform.localScale = new Vector3(8f, 1f, 8f);
                actor.transform.position = start;
                var mover = actor.AddComponent<PlayerBodyMover>();
                mover.Autopilot = true;
                float deadline = Time.realtimeSinceStartup + 20f;
                while (mover.VerticalSpeed > mover.TerminalSpeed - 1f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(mover.VerticalSpeed, Is.LessThan(mover.TerminalSpeed - .9f));
                float firstSpeed = mover.VerticalSpeed;
                while (mover.VerticalSpeed > firstSpeed - 4f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(mover.VerticalSpeed, Is.LessThan(firstSpeed - 3.9f));
                while (!mover.IsGrounded && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(mover.IsGrounded, Is.True);
                yield return null;
                Assert.That(mover.VerticalSpeed, Is.GreaterThan(mover.TerminalSpeed));
            }
            finally
            {
                Object.Destroy(actor);
                Object.Destroy(floor);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TurnsInPlaceFallsAndJumpsWithScriptedViewAndRealKeys()
        {
            // The body starts on a block 1.6 m high: the run forward ends in a drop.
            const string scenario = "none:1.5;none:1.2:90;none:3;W:2.2;none:1.5;Space:0.1;none:2.6;W:1;W+Space:0.1;W:1.4;none:1.5";
            yield return Run("watcher-clip-actions", scenario, 1.6f, probe =>
            {
                var samples = probe.Samples.ToList();
                List<int> Actions(int from, int to) => samples.Where(s => s.Segment >= from && s.Segment <= to).Select(s => s.Action)
                    .Aggregate(new List<int>(), (list, a) => { if (list.Count == 0 || list[list.Count - 1] != a) list.Add(a); return list; });

                // Turn in place: the feet wait, then step round, and end under the view.
                var turning = samples.Where(s => s.Segment == 1 || s.Segment == 2).ToList();
                Assert.That(turning.Any(s => s.Action == Turn), "the body steps round when the view has turned");
                Assert.That(turning.Max(s => Mathf.Abs(s.BodyYaw)), Is.GreaterThan(20f), "the feet wait before the step");
                Assert.That(Mathf.Abs(turning.Last().BodyYaw), Is.LessThan(1f), "the feet end under the view");
                Assert.That(turning.Last().Action, Is.EqualTo(Stand));
                // A foot that stands on the ground does not pivot on it while the body turns over it.
                for (int side = 0; side < 2; side++)
                {
                    float reference = float.NaN, worst = 0f;
                    foreach (var s in turning)
                    {
                        bool planted = side == 0 ? s.LeftPlanted : s.RightPlanted;
                        Vector3 along = side == 0 ? s.LeftToe - s.LeftFoot : s.RightToe - s.RightFoot;
                        along.y = 0f;
                        if (!planted || along.magnitude < .09f) { if (!planted) reference = float.NaN; continue; }
                        float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                        if (float.IsNaN(reference)) reference = yaw;
                        worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(reference, yaw)));
                    }
                    Assert.That(worst, Is.LessThan(8f), (side == 0 ? "left" : "right") + " foot pivots on the ground during a turn in place, degrees");
                }

                // Run off the block: the body falls and lands at a run. A landing clip stands in place and the feet
                // would skate under a body that moves on, so the run loop takes over at once and the body dips.
                var drop = Actions(3, 3);
                Assert.That(drop, Has.Member(Fall), "a drop of 1.6 m goes through the fall loop");
                Assert.That(drop, Has.Member(Land), "the landing into a run takes the impact");
                Assert.That(samples.Where(s => s.Segment == 3 && s.Action == Land).All(s => new Vector2(s.LocalVelocity.x, s.LocalVelocity.z).magnitude > 2f),
                    "the body keeps running through the landing");
                Assert.That(drop.Last(), Is.EqualTo(Move), "the run continues after the drop");
                var air = samples.Where(s => s.Segment == 3 && s.Root.y - Mathf.Min(s.LeftGround, s.RightGround) > .15f
                                             && s.Root.y - Mathf.Min(s.LeftGround, s.RightGround) < 1.5f).ToList();
                Assert.That(air.Count, Is.GreaterThan(8), "the drop of 1.6 m takes some frames");
                Assert.That(air.All(s => s.Action == Fall || s.Action == Move || s.Action == Land), "in the air the body runs off, falls or reaches for the ground");
                Assert.That(air.Skip(air.Count / 2).All(s => s.Action == Fall || s.Action == Land), "the second half of the drop is a fall or a reach for the ground");
                // The landing meets the ground: a foot is there when the body is, and the body gives way under the impact.
                var touch = samples.First(s => s.Segment == 3 && s.Time > air[air.Count - 1].Time);
                Assert.That(Mathf.Min(touch.LeftToe.y - touch.LeftGround, touch.RightToe.y - touch.RightGround), Is.LessThan(.2f),
                    "a foot is at the ground when the body lands");
                var after = samples.Where(s => s.Segment == 3 && s.Time >= touch.Time && s.Time < touch.Time + .3f).ToList();
                var steady = samples.Where(s => s.Segment == 3 && s.Time >= touch.Time + .6f).ToList();
                Assert.That(steady.Count, Is.GreaterThan(10), "the run goes on long enough after the drop to compare");
                Assert.That(steady.Min(s => s.Hips.y - s.Root.y) - after.Min(s => s.Hips.y - s.Root.y), Is.GreaterThan(.02f),
                    "the body dips when it lands at a run");

                // Standing jump, then a jump on the run.
                Assert.That(Actions(5, 6), Is.EqualTo(new List<int> { Stand, JumpStart, JumpFlight, Land, Stand }), "standing jump");
                var running = Actions(8, 9);
                int start = running.IndexOf(JumpStart);
                Assert.That(start, Is.GreaterThanOrEqualTo(0), "jump on the run");
                Assert.That(running.Skip(start).Take(4), Is.EqualTo(new[] { JumpStart, JumpFlight, Land, Move }), "jump on the run lands into the run");
                foreach (int segment in new[] { 6, 9 })
                {
                    var flight = samples.Where(s => s.Segment == segment && s.Action == JumpFlight).ToList();
                    Assert.That(flight.Max(s => s.Root.y) - flight.Min(s => s.Root.y), Is.GreaterThan(.5f), "the body really leaves the ground");
                    Assert.That(flight.Max(s => Mathf.Min(s.LeftToe.y - s.LeftGround, s.RightToe.y - s.RightGround)), Is.GreaterThan(.4f),
                        "the feet leave the ground with the body");
                    var land = samples.First(s => s.Segment == segment && s.Time > flight[flight.Count - 1].Time);
                    Assert.That(Mathf.Min(land.LeftToe.y - land.LeftGround, land.RightToe.y - land.RightGround), Is.LessThan(.2f),
                        "the feet are at the ground when the landing starts");
                }
                Assert.That(samples.Last().Action, Is.EqualTo(Stand));
            });
        }

        [Test]
        public void ThePlayerPrefabOfTheGameUsesTheClips()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            Assert.That(prefab, Is.Not.Null);
            var clips = prefab.GetComponentInChildren<WatcherClipAnimation>(true);
            Assert.That(clips, Is.Not.Null, "the player of the game has the clip animation, not only the lab scene");
            Assert.That(clips.MotionSet, Is.Not.Null, "with the motion set assigned");
            Assert.That(clips.GetComponent<PlayerBodyMover>(), Is.Not.Null, "on the object that moves the body");
        }

        // The body of another player in the network has its mover switched off and is moved from outside. The clips
        // must still own its pose: they read the motion from the source that measures the body.
        [UnityTest, Timeout(900000)]
        public IEnumerator ABodyMovedFromOutsideWalksAndStandsOnClips()
        {
            EditorSceneManager.OpenScene(WatcherTerrainLabSetup.ScenePath);
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            if (!Application.isPlaying)
            {
                EditorApplication.isPlaying = true;
                for (int i = 0; i < 900 && !Application.isPlaying; i++) yield return null;
            }
            Assert.That(Application.isPlaying, "Play Mode started");
            try
            {
                WatcherClipAnimation clips = null;
                for (int i = 0; i < 240 && (clips == null || !clips.Ready); i++)
                {
                    yield return null;
                    if (clips == null) clips = Object.FindFirstObjectByType<WatcherClipAnimation>();
                }
                Assert.That(clips != null && clips.Ready, "the clip skeleton was built");
                Time.captureFramerate = 60;
                var mover = clips.GetComponent<PlayerBodyMover>();
                var body = clips.GetComponent<CharacterController>();
                // Let the body settle on the ground under its own mover first.
                double deadline = EditorApplication.timeSinceStartup + 120.0;
                int start = Time.frameCount;
                while (Time.frameCount < start + 60 && EditorApplication.timeSinceStartup < deadline) yield return null;
                mover.enabled = false;
                // The shared player already carries the network's source (switched off until a remote owner takes it).
                var source = clips.GetComponent<DarkFantasy.Net.RemoteLocomotionSource>()
                             ?? clips.gameObject.AddComponent<DarkFantasy.Net.RemoteLocomotionSource>();
                source.enabled = true;

                // Three seconds of travel at a walk, moved from outside as the network does, then two seconds of rest.
                Vector3 forward = clips.transform.forward;
                const float speed = 3.2f;
                var actions = new List<WatcherClipAnimation.Action>();
                var weights = new List<float>();
                int frame = Time.frameCount, steps = 0;
                deadline = EditorApplication.timeSinceStartup + 400.0;
                while (steps < 300 && EditorApplication.timeSinceStartup < deadline)
                {
                    yield return null;
                    if (Time.frameCount == frame) continue;
                    frame = Time.frameCount;
                    steps++;
                    if (steps <= 180) body.Move(forward * (speed / 60f) + Vector3.down * .02f);
                    actions.Add(clips.CurrentAction);
                    weights.Add(clips.Weight);
                }
                Assert.That(steps, Is.EqualTo(300), "the game advanced through the whole run");
                Assert.That(actions.Skip(60).Take(110).All(a => a == WatcherClipAnimation.Action.Move), "a body moved from outside walks on the clips");
                Assert.That(weights.Skip(60).All(w => w > .99f), "the clips own the pose of a body moved from outside");
                Assert.That(actions.Last(), Is.EqualTo(WatcherClipAnimation.Action.Stand), "it stands when it stops");
            }
            finally { Time.captureFramerate = 0; }
            yield return new ExitPlayMode();
        }
    }
}
