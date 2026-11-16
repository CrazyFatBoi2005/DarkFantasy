using System.Collections;
using System.IO;
using System.Text;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UHPA.Anatomy;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    // F9 after a leg loss, plain first person (no debug view, mouse not touched): once the body is upright again the
    // eye camera must sit on the head exactly as it did before the fall (the same offset from the head bone and from
    // the standing eye pose) and look where the mover's look says, not rolled and not far off the body's facing.
    // Numbers go to Library/legloss-camera.txt.
    public sealed class WatcherLegLossCameraTests
    {
        private static void Flush(string text) => File.AppendAllText("Library/legloss-camera.txt", text + "\n");

        private static IEnumerator Frames(float seconds) { for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) yield return null; }

        private struct EyeSample
        {
            public float ToHead, ToStandingEye, Roll, LookYaw, LookPitch, ForwardVsBody, ForwardVsLook;
        }

        private static EyeSample Measure(WatcherCrawlRun run, PlayerHeadCamera eye)
        {
            var head = run.Uhpa.RigBone(BoneRole.Head);
            var camera = run.View.transform;
            eye.TryGetStandingEyePose(out Vector3 standingPosition, out Quaternion standingRotation);
            Vector3 bodyForward = Vector3.ProjectOnPlane(run.Player.transform.forward, Vector3.up).normalized;
            Vector3 cameraFlat = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
            return new EyeSample
            {
                ToHead = Vector3.Distance(camera.position, head.position),
                ToStandingEye = Vector3.Distance(camera.position, standingPosition),
                Roll = Mathf.Abs(Vector3.Dot(camera.right, Vector3.up)),
                LookYaw = run.Mover.LookYaw,
                LookPitch = run.Mover.LookPitch,
                ForwardVsBody = Vector3.Angle(bodyForward, cameraFlat),
                ForwardVsLook = Quaternion.Angle(camera.rotation, standingRotation),
            };
        }

        private static string Describe(string label, EyeSample s)
            => $"{label}: toHead={s.ToHead:F3} toStandingEye={s.ToStandingEye:F3} rollSin={s.Roll:F3} lookYaw={s.LookYaw:F1} lookPitch={s.LookPitch:F1} cameraVsBodyYaw={s.ForwardVsBody:F1} cameraVsMoverLook={s.ForwardVsLook:F2}";

        // The start area is stairs and ledges; the flat platform is a clear floor high above the scene.
        private static GameObject platform;
        private static IEnumerator Setup(WatcherCrawlRun run, bool flat)
        {
            yield return run.Bind(true);
            // The mouse and keyboard are the real ones: no autopilot, so the recovery hands the look to the player.
            run.Mover.Autopilot = false;
            Time.captureFramerate = 60;
            if (flat)
            {
                platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                platform.transform.position = new Vector3(700f, 49.5f, 700f);
                platform.transform.localScale = new Vector3(30f, 1f, 30f);
                run.Body.enabled = false;
                run.Player.transform.position = new Vector3(700f, 50.02f, 692f);
                run.Body.enabled = true;
                Physics.SyncTransforms();
            }
            yield return Frames(1.5f);
        }

        private static void AssertUpright(bool handOver, WatcherCrawlRun run, PlayerHeadCamera eye, EyeSample before, EyeSample after, string label)
        {
            Flush(Describe(label + " before", before));
            Flush(Describe(label + " after ", after));
            Assert.That(run.Ragdoll.Dead, Is.False, label + ": the body is up");
            Assert.That(run.Capsule.IsLowered, Is.False, label + ": the capsule stands");
            Assert.That(run.Uhpa.CrawlWeight, Is.EqualTo(0f).Within(1e-3f), label + ": crawl blended out");
            Assert.That(after.ToStandingEye, Is.LessThan(.05f), label + ": the lens is on the standing eye point");
            Assert.That(Mathf.Abs(after.ToHead - before.ToHead), Is.LessThan(.08f), label + ": the lens sits on the head as before the fall");
            Assert.That(after.Roll, Is.LessThan(.02f), label + ": no roll");
            Assert.That(after.ForwardVsLook, Is.LessThan(1f), label + ": the lens looks where the mover's look says");
            Assert.That(Mathf.Abs(after.LookYaw), Is.LessThanOrEqualTo(60f), label + ": the gaze does not stay far off the body's facing");
            // The crawl hand-over confines the gaze to a view of the room; the ordinary get-up keeps the player's own
            // chosen pitch by design (docs/game-design/head-impact-gameplay.md), so only the first is asserted.
            if (handOver) Assert.That(after.LookPitch, Is.InRange(-30.01f, 60.01f), label + ": not staring at the ceiling or the floor");
        }

        [UnityTest]
        public IEnumerator F9WhileStillLyingAsARagdollLeavesTheEyeOnTheHead([Values(false, true)] bool flat)
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return Setup(run, flat);
            var eye = run.View.GetComponent<PlayerHeadCamera>();
            Assert.That(eye, Is.Not.Null);
            var before = Measure(run, eye);
            run.LegLoss.LoseLeg(LegSide.Left);
            yield return Frames(.6f);
            Assert.That(run.Ragdoll.Dead, Is.True, "still a ragdoll");
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Falling));
            run.LegLoss.RestoreLegs();
            float deadline = Time.time + 10f;
            while (Time.time < deadline && (run.Ragdoll.Dead || !run.Uhpa.UhpaOwnsPose)) yield return null;
            yield return Frames(1.5f);
            var after = Measure(run, eye);
            AssertUpright(false, run, eye, before, after, "F9 as ragdoll flat=" + flat);
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator F9AfterTheHandOverWhileCrawlingLeavesTheEyeOnTheHead([Values(false, true)] bool flat)
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return Setup(run, flat);
            var eye = run.View.GetComponent<PlayerHeadCamera>();
            var before = Measure(run, eye);
            run.LegLoss.LoseLeg(LegSide.Right);
            float deadline = Time.time + 12f;
            while (Time.time < deadline && !(run.LegLoss.Stage == WatcherLegLoss.Phase.Crawling && !run.Ragdoll.Dead
                && run.Uhpa.UhpaOwnsPose && run.Uhpa.CrawlWeight > .999f)) yield return null;
            yield return Frames(1.2f);
            Flush(Describe("crawling", Measure(run, eye)));
            run.LegLoss.RestoreLegs();
            for (int i = 0; i < 8; i++)
            {
                yield return Frames(.4f);
                Flush($"  t+{(i + 1) * .4f:F1}s owns={run.Uhpa.UhpaOwnsPose} crawl={run.Uhpa.CrawlWeight:F2} lowered={run.Capsule.IsLowered} mover={run.Mover.enabled} grounded={run.Mover.IsGrounded} headLocal={run.Player.transform.InverseTransformPoint(run.Uhpa.RigBone(BoneRole.Head).position)} eyeLocal={run.Player.transform.InverseTransformPoint(run.View.transform.position)} dead={run.Ragdoll.Dead}");
            }
            var after = Measure(run, eye);
            AssertUpright(true, run, eye, before, after, "F9 crawling flat=" + flat);
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }
    }
}
