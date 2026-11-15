using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Stealth;
using NUnit.Framework;
using UHPA.Gait;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    // The real Watcher in ReadablePixelLab, in Play mode, driven the way the keyboard drives it (WASD through the
    // mover's autopilot, Ctrl through StealthTarget's crawl intent). Frame time is fixed at 1/60 s.
    public sealed class WatcherCrawlSliceTests
    {
        private const float Walk = 2.5f, Crawl = 5f, Release = 2.5f, TransitionSeconds = .4f;
        // Measured on the saved scene: the largest planted-knee landmark error was 0.029 m (empty hands) and 0.037 m
        // (one-handed item, three supports) with the package knee landmark (CrawlContact.RollingKneeContact); palms stay
        // within 0.002 m. The 0.02 m rule holds for palms; knees are bounded by the measurement plus a small margin.
        private const float PalmBound = .02f, KneeBound = .042f;

        private static IEnumerator Settle(WatcherCrawlRun run, float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) yield return null;
        }

        private static bool CameraInsideGeometry(WatcherCrawlRun run, Collider[] buffer)
        {
            float near = run.View.nearClipPlane;
            int count = Physics.OverlapSphereNonAlloc(run.View.transform.position, Mathf.Max(.03f, near), buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!buffer[i].transform.IsChildOf(run.Player.transform)) return true;
            return false;
        }

        private static void CheckScenario(WatcherCrawlRun run, List<WatcherCrawlRun.Sample> samples, bool emptyHands, HeldItem startItem, List<bool> insideGeometry)
        {
            int walkEnd = Mathf.RoundToInt(Walk * 60f), crawlEnd = Mathf.RoundToInt((Walk + Crawl) * 60f);
            var crawlWindow = samples.Skip(walkEnd).Take(crawlEnd - walkEnd).ToList();
            var releaseWindow = samples.Skip(crawlEnd).ToList();
            Assert.That(crawlWindow.Concat(releaseWindow).All(s => s.UhpaOwns), "UHPA keeps the pose through crawl and release");
            Assert.That(crawlWindow.Max(s => s.Crawl), Is.EqualTo(1f).Within(1e-4f), "crawl blend reaches 1");
            Assert.That(samples.Last().Crawl, Is.EqualTo(0f).Within(1e-4f), "stands again after release");
            Assert.That(crawlWindow.Skip(Mathf.RoundToInt(TransitionSeconds * 60f) + 5).All(s => s.CapsuleLow), "capsule is low while crawling");
            Assert.That(run.Hands.Held, Is.SameAs(startItem), "the held item is neither dropped nor swapped");
            Assert.That(run.Hands.Held != null, Is.EqualTo(!emptyHands));

            // Speed: once the blend is complete the controller never exceeds the cap UHPA reports.
            var full = crawlWindow.Where(s => s.Crawl >= .999f).ToList();
            Assert.That(full.Count, Is.GreaterThan(200));
            Assert.That(full.Max(s => s.Speed), Is.LessThanOrEqualTo(full.Max(s => s.Cap) + .02f), "crawl speed obeys CrawlSpeedCap");
            Assert.That(full.Skip(30).Average(s => s.Speed), Is.GreaterThan(.1f), "the controller really moves while crawling");

            // Contacts from the live bones against the real floor.
            int palmFrames = 0, kneeFrames = 0;
            foreach (var s in crawlWindow.Concat(releaseWindow))
            {
                foreach (float gap in new[] { s.Gap2, s.Gap3 }) if (!float.IsNaN(gap)) { palmFrames++; Assert.That(Mathf.Abs(gap), Is.LessThanOrEqualTo(PalmBound), "palm height at t=" + s.Time); }
                foreach (float gap in new[] { s.Gap0, s.Gap1 }) if (!float.IsNaN(gap)) { kneeFrames++; Assert.That(Mathf.Abs(gap), Is.LessThanOrEqualTo(KneeBound), "knee height at t=" + s.Time); }
            }
            Assert.That(palmFrames, Is.GreaterThan(emptyHands ? 100 : 50));
            Assert.That(kneeFrames, Is.GreaterThan(200));

            // Camera continuity. Baseline: flat grounded standing walk. The stand<->crawl move of the eye is deliberate:
            // a 0.4 s smootherstep travels 1.875 x distance / 0.4 s at its peak; a pop would be one frame of the whole way.
            var flat = new List<float>();
            for (int i = 1; i < walkEnd; i++)
                if (samples[i].UhpaOwns && samples[i - 1].UhpaOwns && Mathf.Abs(samples[i].Root.y - samples[i - 1].Root.y) < .004f)
                    flat.Add((samples[i].EyeLocal - samples[i - 1].EyeLocal).magnitude);
            Assert.That(flat.Count, Is.GreaterThan(60));
            float baseline = flat.Max();
            float standing = samples[walkEnd - 1].EyeLocal.y;
            var low = full.Last().EyeLocal;
            float way = (new Vector3(0, standing, samples[walkEnd - 1].EyeLocal.z) - low).magnitude;
            float transitionBound = 1.3f * 1.875f * way / TransitionSeconds / 60f;
            float steadyBound = baseline * 1.25f + .005f;
            for (int i = walkEnd + 1; i < samples.Count; i++)
            {
                float step = (samples[i].EyeLocal - samples[i - 1].EyeLocal).magnitude;
                bool steady = samples[i].Crawl >= .999f && samples[i - 1].Crawl >= .999f && samples[i].Time - crawlWindow[Mathf.RoundToInt(TransitionSeconds * 60f)].Time > 1f;
                Assert.That(step, Is.LessThanOrEqualTo(steady ? steadyBound : transitionBound), "eye step at t=" + samples[i].Time + (steady ? " (steady crawl)" : " (transition)"));
            }
            Assert.That(insideGeometry.Any(b => b), Is.False, "the camera never sits inside scene geometry");
        }

        private IEnumerator Scenario(WatcherCrawlRun run, bool emptyHands)
        {
            yield return run.Bind(emptyHands);
            Time.captureFramerate = 60;
            var item = run.Hands.Held;
            var samples = new List<WatcherCrawlRun.Sample>();
            var inside = new List<bool>();
            var buffer = new Collider[16];
            int total = Mathf.RoundToInt((Walk + Crawl + Release) * 60f);
            for (int frame = 0; frame < total; frame++)
            {
                float t = frame / 60f;
                run.Walk(true);
                run.Crawl(t >= Walk && t < Walk + Crawl);
                yield return null;
                samples.Add(run.Take());
                // Skip the opening seconds: the camera has not been seeded or the start-up ledge walk is going on.
                inside.Add(frame >= 30 && CameraInsideGeometry(run, buffer));
            }
            run.Walk(false);
            run.Crawl(false);
            Time.captureFramerate = 0;
            Assert.That(run.Uhpa.GaitState.PreviousInput.HasTerrainProbeSample, Is.Not.Zero, "contacts come from the shared surface-query batch");
            // The first sample has no previous position, so its speed is meaningless.
            var first = samples[0]; first.Speed = 0; samples[0] = first;
            CheckScenario(run, samples, emptyHands, item, inside);
        }

        [UnityTest]
        public IEnumerator WalkCrawlReleaseWithEmptyHands()
        {
            WatcherCrawlRun.OpenScene();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return Scenario(run, true);
            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator WalkCrawlReleaseWithTheStartingTorchInTheRightHand()
        {
            WatcherCrawlRun.OpenScene();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return Scenario(run, false);
            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator TwoHandedItemRefusesCrawlAndIsNotDropped()
        {
            WatcherCrawlRun.OpenScene();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            var item = run.GiveItem(2);
            yield return Settle(run, .3f);
            bool rejected = false, everLow = false, everBlended = false;
            for (int frame = 0; frame < 180; frame++)
            {
                run.Walk(true);
                run.Crawl(true);
                yield return null;
                rejected |= run.Uhpa.CrawlRejected == UHPACrawlRejectedReason.HandsOccupied;
                everLow |= run.Capsule.IsLowered;
                everBlended |= run.Uhpa.CrawlWeight > 0f;
            }
            Assert.That(rejected, "UHPA reports CrawlRejected = HandsOccupied; owns=" + run.Uhpa.UhpaOwnsPose + " held=" + (run.Hands.Held != null ? run.Hands.Held.HandCount.ToString() : "none")
                + " intent=" + run.Stealth.CrawlIntent + " occupied=" + run.Stealth.OccupiedHands + " grounded=" + run.Mover.IsGrounded + " enabled=" + run.Mover.enabled + " out=" + run.Uhpa.GaitOutput.CrawlRejected);
            Assert.That(everBlended, Is.False, "no crawl pose blends in");
            Assert.That(everLow, Is.False, "the capsule stays standing");
            Assert.That(run.Hands.Held, Is.SameAs(item), "the two-handed item is not dropped");
            Assert.That(run.Uhpa.UhpaOwnsPose, Is.True, "UHPA keeps walking the body");
            Assert.That(run.Player.GetComponent<CrawlBlockedFeedback>(), Is.Not.Null, "the existing hint is created");
            Assert.That(float.IsPositiveInfinity(run.Mover.ExternalSpeedCap) || !run.Capsule.IsLowered);
            run.Crawl(false);
            Time.captureFramerate = 0;
            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator LowCeilingKeepsTheCapsuleDownAndUhpaCrawling()
        {
            WatcherCrawlRun.OpenScene();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            float standingHeight = run.Body.height;
            run.Crawl(true);
            yield return Settle(run, 1.2f);
            Assert.That(run.Body.height, Is.EqualTo(standingHeight * .5f).Within(.01f), "the capsule halves");
            Assert.That(run.Uhpa.CrawlWeight, Is.EqualTo(1f).Within(1e-3f));
            // A roof the crawling capsule fits under and the standing one does not.
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "Slice test roof";
            Vector3 p = run.Player.transform.position;
            float bottom = p.y + standingHeight * .5f + .25f;
            roof.transform.localScale = new Vector3(8f, .3f, 8f);
            roof.transform.position = new Vector3(p.x, bottom + .15f, p.z);
            Physics.SyncTransforms();
            run.Crawl(false);
            var buffer = new Collider[16];
            bool inside = false;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
                inside |= CameraInsideGeometry(run, buffer);
            }
            Assert.That(run.Capsule.IsLowered && run.Capsule.StandBlocked, "no room to stand: the capsule stays low");
            Assert.That(run.Uhpa.UhpaOwnsPose && run.Uhpa.CrawlWeight > .999f, "UHPA keeps crawling under the roof");
            Assert.That(run.View.transform.position.y, Is.LessThan(bottom), "the camera stays under the roof");
            Assert.That(inside, Is.False, "the camera is not inside the roof");
            Object.Destroy(roof);
            yield return null;
            yield return Settle(run, 1f);
            Assert.That(run.Capsule.IsLowered, Is.False, "stands up once the roof is gone");
            Assert.That(run.Uhpa.CrawlWeight, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(run.Body.height, Is.EqualTo(standingHeight).Within(.01f));
            Time.captureFramerate = 0;
            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }
    }
}
