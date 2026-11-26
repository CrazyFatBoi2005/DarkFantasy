using DarkFantasy.Stealth;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UHPA.Anatomy;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    // Leg loss on the real Watcher in ReadablePixelLab: item released first, ragdoll fall, hand-over into the UHPA
    // crawl, crawl 3 m, heal. Frame time is fixed at 1/60 s; measurements are written to Library/legloss-*.txt.
    public sealed class WatcherLegLossTests
    {
        // Bounds. SettleSeconds: the component's own cap is 5 s. Crawl: fall + hand-over + 0.7 s fade, with margin.
        private const float SettleBound = 5.2f, CrawlBound = 7f, CrawlDistance = 3f;

        private enum Approach { Standing, Walking, Running }

        private static void Flush(string name, string text) => File.AppendAllText("Library/legloss-" + name + ".txt", text + "\n");

        private static IEnumerator Frames(float seconds) { for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) yield return null; }

        private static IEnumerator Chain(WatcherCrawlRun run, LegSide side, Approach approach)
        {
            yield return run.Bind(false);
            Time.captureFramerate = 60;
            Assert.That(run.Hands.Held, Is.Not.Null, "the scene starts with the torch in hand");
            yield return Frames(.4f);
            if (approach != Approach.Standing)
            {
                run.Mover.AutoSprint = approach == Approach.Running;
                run.Walk(true);
                yield return Frames(approach == Approach.Running ? .6f : 1.0f);
            }
            var item = run.Hands.Held;
            Vector3 velocityAtLoss = run.Mover.WorldVelocity;
            float lossTime = Time.time;
            run.LegLoss.LoseLeg(side);
            // Same frame: the item is released first, then the body is in the ragdoll.
            Assert.That(run.Hands.Held, Is.Null, "item released in the same frame");
            Assert.That(item.IsHeld, Is.False);
            Assert.That(run.Ragdoll.Dead, Is.True, "ragdoll entered in the same frame");
            var body = item.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
                Assert.That((body.linearVelocity - run.Mover.WorldVelocity).magnitude, Is.LessThan(.25f + .1f * velocityAtLoss.magnitude), "the item inherits the hand velocity");
            run.Walk(false);
            run.Mover.AutoSprint = false;

            var log = new StringBuilder();
            log.AppendLine($"approach={approach} side={side} speedAtLoss={velocityAtLoss.magnitude:F2} itemRigidbody={(body != null ? (body.isKinematic ? "kinematic" : "dynamic") : "none")}");
            var steps = new List<float>();
            Vector3 previous = run.View.transform.position;
            int handoverFrame = -1, frame = 0;
            bool crawling = false;
            float deadline = Time.time + 12f;
            while (Time.time < deadline && !crawling)
            {
                yield return null;
                frame++;
                var camera = run.View.transform.position;
                float step = (camera - previous).magnitude;
                previous = camera;
                steps.Add(step);
                if (frame % 30 == 0 && run.Ragdoll.Dead) { run.Ragdoll.MaxBoneSpeeds(out float lin, out float ang); log.AppendLine($"fall t={frame / 60f:F1}s maxLinear={lin:F2} maxAngular={ang:F2}"); }
                if (handoverFrame < 0 && !run.Ragdoll.Dead) handoverFrame = frame;
                crawling = run.Uhpa.UhpaOwnsPose && run.Uhpa.CrawlWeight > .999f && handoverFrame >= 0;
            }
            Flush($"{approach}-{side}", log.ToString());
            Assert.That(handoverFrame, Is.GreaterThan(0), "the ragdoll hands over");
            Assert.That(run.LegLoss.SecondsToSettle, Is.GreaterThan(0f).And.LessThanOrEqualTo(SettleBound), "settles within a bounded time");
            Assert.That(crawling, Is.True, "UHPA owns a fully blended crawl");
            float toCrawl = Time.time - lossTime;
            Assert.That(toCrawl, Is.LessThanOrEqualTo(CrawlBound), "crawl owned by UHPA within the bound");
            Assert.That(run.Capsule.IsLowered, Is.True, "capsule at crawl height");
            Assert.That(run.Body.height, Is.EqualTo(1.7f * .5f).Within(.02f));
            var output = run.Uhpa.GaitOutput;
            Assert.That(side == LegSide.Left ? output.LeftKnee.Weight : output.RightKnee.Weight, Is.Zero, "no support from the lost leg");
            Assert.That(side == LegSide.Left ? output.RightKnee.Weight : output.LeftKnee.Weight, Is.GreaterThan(0f));
            Assert.That(run.Hands.Held, Is.Null, "nothing in hand");
            Assert.That(item.IsHeld, Is.False);
            Assert.That(item.transform.IsChildOf(run.Player.transform), Is.False, "the item is not on the body");

            // Camera: world step per frame through the fall and the recovery.
            float fallMax = steps.Take(handoverFrame - 1).DefaultIfEmpty(0f).Max();
            int from = Mathf.Max(0, handoverFrame - 3), to = Mathf.Min(steps.Count, handoverFrame + Mathf.RoundToInt(.8f * 60f));
            float recoveryMax = steps.Skip(from).Take(to - from).Max();
            float afterMax = steps.Skip(handoverFrame + Mathf.RoundToInt(.8f * 60f)).DefaultIfEmpty(0f).Max();
            log.AppendLine($"settle={run.LegLoss.SecondsToSettle:F2}s crawl={run.LegLoss.SecondsToCrawl:F2}s(component) toCrawl={toCrawl:F2}s fallCameraStepMax={fallMax:F4} recoveryCameraStepMax={recoveryMax:F4} afterRecoveryMax={afterMax:F4}");
            Assert.That(recoveryMax, Is.LessThanOrEqualTo(Mathf.Max(fallMax * 1.25f, .06f)), "camera continuous through the hand-over");
            Assert.That(afterMax, Is.LessThanOrEqualTo(.03f), "camera calm once crawling");

            // Crawl 3 m on a clear test platform (the area around the start is stairs and ledges); Ctrl does nothing,
            // jump is disabled.
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.transform.position = new Vector3(700f, 49.5f, 700f);
            platform.transform.localScale = new Vector3(30f, 1f, 30f);
            run.Body.enabled = false;
            run.Player.transform.position = new Vector3(700f, 50.02f, 692f);
            run.Body.enabled = true;
            Physics.SyncTransforms();
            yield return Frames(.5f);
            Vector3 start = run.Player.transform.position;
            float startY = start.y, maxRise = 0f, maxSpeed = 0f, cap = run.Uhpa.CrawlSpeedCap;
            float began = Time.time;
            run.Walk(true);
            run.Crawl(false);
            run.Mover.AutoJump = true;
            bool arrived = false;
            float nextLog = 0f;
            while (Time.time - began < 25f && !arrived)
            {
                yield return null;
                run.Mover.AutoJump = true;
                maxRise = Mathf.Max(maxRise, run.Mover.VerticalSpeed);
                if (Time.time - began >= nextLog)
                {
                    nextLog += 1f;
                    Flush($"{approach}-{side}", $"t={Time.time - began:F1} pos={run.Player.transform.position} speed={run.Mover.WorldVelocity.magnitude:F2} cap={run.Uhpa.CrawlSpeedCap:F2} crawl={run.Uhpa.CrawlWeight:F2} owns={run.Uhpa.UhpaOwnsPose} grounded={run.Mover.IsGrounded} mover={run.Mover.enabled}");
                }
                maxSpeed = Mathf.Max(maxSpeed, Vector3.ProjectOnPlane(run.Mover.WorldVelocity, Vector3.up).magnitude);
                cap = run.Uhpa.CrawlSpeedCap;
                arrived = Vector3.ProjectOnPlane(run.Player.transform.position - start, Vector3.up).magnitude >= CrawlDistance;
                Assert.That(run.Uhpa.UhpaOwnsPose, Is.True, "UHPA keeps the crawl");
                Assert.That(run.Capsule.IsLowered, Is.True, "cannot stand");
            }
            float crawlSeconds = Time.time - began;
            log.AppendLine($"vertical speed max shown as maxRise; crawl {CrawlDistance} m in {crawlSeconds:F1}s avg={CrawlDistance / crawlSeconds:F3} m/s max={maxSpeed:F3} cap={cap:F3} maxRise={maxRise:F3}");
            Assert.That(arrived, Is.True, "crawls 3 m");
            Assert.That(maxSpeed, Is.LessThanOrEqualTo(cap + .03f), "speed obeys the cap");
            Assert.That(maxRise, Is.LessThan(.3f), "jump disabled (no upward velocity)");
            run.Walk(false);

            // Heal: stands again and walks.
            run.Mover.AutoJump = false;
            run.LegLoss.RestoreLegs();
            run.Walk(true);
            yield return Frames(2f);
            float speed = Vector3.ProjectOnPlane(run.Mover.WorldVelocity, Vector3.up).magnitude;
            log.AppendLine($"after heal: lowered={run.Capsule.IsLowered} crawlWeight={run.Uhpa.CrawlWeight:F3} speed={speed:F2}");
            Assert.That(run.Capsule.IsLowered, Is.False, "stands again");
            Assert.That(run.Uhpa.CrawlWeight, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(speed, Is.GreaterThan(1.5f), "walks at the healthy speed");
            var shin = run.Uhpa.RigBone(side == LegSide.Left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg);
            var other = run.Uhpa.RigBone(side == LegSide.Left ? BoneRole.RightLowerLeg : BoneRole.LeftLowerLeg);
            Assert.That(shin.localScale.x, Is.EqualTo(other.localScale.x).Within(1e-4f), $"the leg is shown again: stage={run.LegLoss.Stage} left={run.LegLoss.LeftMissing} right={run.LegLoss.RightMissing} dead={run.Ragdoll.Dead} shin={shin.localScale} other={other.localScale} shinName={shin.name} {run.LegLoss.ScaleInfo} same={ReferenceEquals(run.LegLoss.ShinOf(side == LegSide.Left), shin)} cachedScale={run.LegLoss.ShinOf(side == LegSide.Left)?.localScale} enabled={run.LegLoss.enabled} active={run.LegLoss.gameObject.activeInHierarchy}");
            run.Walk(false);
            Object.Destroy(platform);
            File.AppendAllText($"Library/legloss-{approach}-{side}.txt", log.ToString());
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator LeftLegFromStanding()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return Chain(new WatcherCrawlRun(), LegSide.Left, Approach.Standing);
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator RightLegFromWalkingUpTheStartStairs()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return Chain(new WatcherCrawlRun(), LegSide.Right, Approach.Walking);
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator LeftLegFromRunning()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return Chain(new WatcherCrawlRun(), LegSide.Left, Approach.Running);
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator RightLegFromRunning()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return Chain(new WatcherCrawlRun(), LegSide.Right, Approach.Running);
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator HealingDuringTheFallGetsTheBodyUpTheOrdinaryWay()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Left);
            yield return Frames(.3f);
            Assert.That(run.Ragdoll.Dead, Is.True);
            run.LegLoss.RestoreLegs();
            float deadline = Time.time + 10f;
            while (Time.time < deadline && (run.Ragdoll.Dead || !run.Uhpa.UhpaOwnsPose)) yield return null;
            yield return Frames(.8f);
            Assert.That(run.Ragdoll.Dead, Is.False, "the ordinary get-up ran");
            Assert.That(run.Capsule.IsLowered, Is.False);
            Assert.That(run.Uhpa.CrawlWeight, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(run.LegLoss.AnyMissing, Is.False);
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        // Regression: the legacy K key (or a knock-down) ragdolls the body again while it already crawls one-legged.
        // The component used to stay in its crawl stage, so nothing handed the settled ragdoll back and R is blocked.
        [UnityTest]
        public IEnumerator RagdollAgainWhileCrawlingOneLeggedHandsBackToTheCrawl()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Left);
            float deadline = Time.time + 12f;
            while (Time.time < deadline && !(run.LegLoss.Stage == WatcherLegLoss.Phase.Crawling && !run.Ragdoll.Dead
                && run.Uhpa.UhpaOwnsPose && run.Uhpa.CrawlWeight > .999f)) yield return null;
            Assert.That(run.Ragdoll.Dead, Is.False, "first fall handed over");
            run.Ragdoll.Enter();
            Assert.That(run.Ragdoll.Dead, Is.True);
            deadline = Time.time + 12f;
            while (Time.time < deadline && (run.Ragdoll.Dead || !run.Uhpa.UhpaOwnsPose || run.Uhpa.CrawlWeight < .999f)) yield return null;
            Assert.That(run.Ragdoll.Dead, Is.False, "the second fall is handed over too");
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Crawling));
            Assert.That(run.Capsule.IsLowered, Is.True);
            Assert.That(run.Uhpa.CrawlWeight, Is.GreaterThan(.999f));
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator StairsDescendFeetFirstWithoutGettingStuck()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            // A clear test staircase high above the scene: platform, six steps down, floor.
            const float rise = .22f, tread = .4f, top = 50f;
            var root = new GameObject("Slice stairs").transform;
            void Block(float z0, float z1, float y) // top at y, solid down to y - 10
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(root, false);
                cube.transform.position = new Vector3(600f, y - 5f, (z0 + z1) * .5f + 600f);
                cube.transform.localScale = new Vector3(8f, 10f, z1 - z0);
            }
            Block(-40f, 5f, top);
            for (int i = 0; i < 6; i++) Block(5f + tread * i, 5f + tread * (i + 1), top - rise * (i + 1));
            Block(5f + tread * 6, 50f, top - rise * 6);
            run.Body.enabled = false;
            run.Player.transform.SetPositionAndRotation(new Vector3(600f, top + .02f, 602.2f), Quaternion.identity);
            run.Body.enabled = true;
            Physics.SyncTransforms();
            run.Mover.ResetMotionAfterRecovery();
            yield return Frames(.8f);
            run.Crawl(true);
            run.Walk(true);
            float bottomY = top - rise * 6, began = Time.time;
            int zeroCapFrames = 0, worstZeroRun = 0, run0 = 0;
            bool everFeetFirst = false, arrived = false;
            float minForwardDot = 1f;
            int sf = 0;
            while (Time.time - began < 40f && !arrived)
            {
                yield return null;
                sf++;
                if (sf % 30 == 0)
                    Flush("stairs", $"t={Time.time - began:F1} pos={run.Player.transform.position} yaw={run.Player.transform.eulerAngles.y:F0} speed={run.Mover.WorldVelocity.magnitude:F2} cap={run.Uhpa.CrawlSpeedCap:F2} crawl={run.Uhpa.CrawlWeight:F2} feetFirst={run.Uhpa.FeetFirstDescent} owns={run.Uhpa.UhpaOwnsPose} desc={run.Uhpa.CrawlTurnAroundRequested}");
                everFeetFirst |= run.Uhpa.FeetFirstDescent;
                if (run.Uhpa.FeetFirstDescent) minForwardDot = Mathf.Min(minForwardDot, Vector3.Dot(run.Player.transform.forward, Vector3.forward));
                bool stuck = run.Uhpa.UhpaOwnsPose && run.Uhpa.CrawlSpeedCap < .01f;
                run0 = stuck ? run0 + 1 : 0;
                worstZeroRun = Mathf.Max(worstZeroRun, run0);
                zeroCapFrames += stuck ? 1 : 0;
                arrived = run.Player.transform.position.y < bottomY + .15f && run.Player.transform.position.z > 600f + 5f + tread * 6 + .5f;
            }
            File.AppendAllText("Library/legloss-stairs.txt", $"arrived={arrived} seconds={Time.time - began:F1} everFeetFirst={everFeetFirst} minForwardDot={minForwardDot:F2} zeroCapFrames={zeroCapFrames} worstZeroRun={worstZeroRun}");
            Assert.That(arrived, Is.True, "reaches the bottom of the flight");
            Assert.That(everFeetFirst, Is.True, "the descent was feet first");
            Assert.That(minForwardDot, Is.LessThan(-.5f), "the body turned to face uphill");
            Assert.That(worstZeroRun, Is.LessThan(90), "never stuck at speed cap 0 for 1.5 s");
            run.Walk(false);
            yield return Frames(2.5f);
            Assert.That(run.Uhpa.FeetFirstDescent, Is.False, "turns back at the bottom");
            Assert.That(Mathf.Abs(run.Mover.LookYaw), Is.LessThan(20f));
            Time.captureFramerate = 0;
            Object.Destroy(root.gameObject);
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        // ---- Review fixes ----

        private static IEnumerator UntilCrawling(WatcherCrawlRun run)
        {
            float deadline = Time.time + 12f;
            while (Time.time < deadline && !(run.LegLoss.Stage == WatcherLegLoss.Phase.Crawling && !run.Ragdoll.Dead
                && run.Uhpa.UhpaOwnsPose && run.Uhpa.CrawlWeight > .999f)) yield return null;
        }

        private static Transform Shin(WatcherCrawlRun run, bool left) => run.Uhpa.RigBone(left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg);

        [Test]
        public void DebugKeysNeedTheEditorOrADevelopmentBuildAndTheToggle()
        {
            Assert.That(WatcherLegLoss.DebugKeysAllowed(true, true, false), Is.True);
            Assert.That(WatcherLegLoss.DebugKeysAllowed(true, false, true), Is.True);
            Assert.That(WatcherLegLoss.DebugKeysAllowed(true, false, false), Is.False, "release build");
            Assert.That(WatcherLegLoss.DebugKeysAllowed(false, true, true), Is.False, "toggle off");
        }

        [UnityTest]
        public IEnumerator LosingALegWhileCrouchedStillFallsAndRecovers()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.Crouch(true);
            float deadline = Time.time + 6f;
            while (Time.time < deadline && run.Uhpa.CrouchWeight < .999f) yield return null;
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Crouch));
            Assert.That(run.Uhpa.CrouchWeight, Is.GreaterThan(.999f));
            run.LegLoss.LoseLeg(LegSide.Right);
            yield return UntilCrawling(run);
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Crawling));
            Assert.That(run.Ragdoll.Dead, Is.False);
            Assert.That(run.Capsule.IsLowered, Is.True);
            Assert.That(run.Uhpa.CrawlWeight, Is.GreaterThan(.999f));
            Assert.That(run.Uhpa.GaitOutput.RightKnee.Weight, Is.Zero);
            Assert.That(Shin(run, false).localScale.x, Is.LessThan(Shin(run, true).localScale.x * .01f), "lost shin collapsed");
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator RestoreDuringThePoseFadeCancelsTheFadeAndStands()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Left);
            float deadline = Time.time + 12f;
            while (Time.time < deadline && !(!run.Ragdoll.Dead && run.Uhpa.PoseFading)) yield return null;
            Assert.That(run.Uhpa.PoseFading, Is.True, "caught inside the crawl pose fade");
            run.LegLoss.RestoreLegs();
            Assert.That(run.Uhpa.PoseFading, Is.False, "the fade is cancelled");
            run.Walk(true);
            yield return Frames(2f);
            Assert.That(run.Ragdoll.Dead, Is.False);
            Assert.That(run.Capsule.IsLowered, Is.False, "stands");
            Assert.That(run.Uhpa.CrawlWeight, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Healthy));
            Assert.That(Shin(run, true).localScale.x, Is.EqualTo(Shin(run, false).localScale.x).Within(1e-4f));
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator PoseFadeStartedBeforeUhpaHadTheRigSurvivesAndASkippedFrame()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            // The state of a loss in the very first frames: UHPA has not bound the rig yet.
            typeof(WatcherUhpaLocomotion).GetField("rigBinding", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(run.Uhpa, null);
            run.Uhpa.BeginPoseFade(.7f);
            Assert.That(run.Uhpa.PoseFading, Is.True, "a fade starts even without a rig binding");
            // A frame without a floor releases the rig; the captured pose must stay for the frames that follow.
            typeof(WatcherUhpaLocomotion).GetMethod("Release", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(run.Uhpa, null);
            Assert.That(run.Uhpa.PoseFading, Is.True, "the fade survives Release");
            run.LegLoss.RestoreLegs();
            Assert.That(run.Uhpa.PoseFading, Is.False);
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator DisablingTheComponentMidLossFreesTheBody()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Left);
            Assert.That(run.Stealth.ForcedCrawl && run.Ragdoll.BlockManualRise, Is.True);
            yield return UntilCrawling(run);
            run.LegLoss.enabled = false;
            Assert.That(run.Stealth.ForcedCrawl, Is.False, "crawl no longer forced");
            Assert.That(run.Ragdoll.BlockManualRise, Is.False, "get-up no longer blocked");
            Assert.That(run.LegLoss.AnyMissing, Is.False);
            yield return Frames(.2f);
            Assert.That(Shin(run, true).localScale.x, Is.EqualTo(Shin(run, false).localScale.x).Within(1e-4f), "shin shown again");
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator DestroyingTheComponentMidFallFreesTheBody()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Right);
            yield return Frames(.2f);
            Object.Destroy(run.LegLoss);
            yield return null;
            Assert.That(run.Stealth.ForcedCrawl, Is.False);
            Assert.That(run.Ragdoll.BlockManualRise, Is.False, "R can stand the body up");
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator CrawlingWithAMissingLegButNoUhpaPoseShowsTheShin()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Left);
            yield return UntilCrawling(run);
            Assert.That(Shin(run, true).localScale.x, Is.LessThan(Shin(run, false).localScale.x * .01f), "collapsed while UHPA poses the crawl");
            run.Uhpa.enabled = false; // UHPA no longer owns the pose (the legacy rig, air)
            yield return Frames(.1f);
            Assert.That(run.Uhpa.UhpaOwnsPose, Is.False);
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Crawling));
            Assert.That(Shin(run, true).localScale.x, Is.EqualTo(Shin(run, false).localScale.x).Within(1e-4f), "shin not left collapsed under another pose owner");
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator RestoreWithADeadRagdollWhileTheStageIsCrawlingStandsTheBodyUp()
        {
            WatcherCrawlRun.OpenScene(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;
            run.LegLoss.LoseLeg(LegSide.Left);
            yield return UntilCrawling(run);
            run.Ragdoll.Enter(); // knocked down again, and F9 in the same frame: the stage still says Crawling
            Assert.That(run.Ragdoll.Dead, Is.True);
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Crawling));
            run.LegLoss.RestoreLegs();
            float deadline = Time.time + 10f;
            while (Time.time < deadline && (run.Ragdoll.Dead || !run.Uhpa.UhpaOwnsPose)) yield return null;
            yield return Frames(.8f);
            Assert.That(run.Ragdoll.Dead, Is.False, "the body got up");
            Assert.That(run.Capsule.IsLowered, Is.False);
            Assert.That(run.LegLoss.Stage, Is.EqualTo(WatcherLegLoss.Phase.Healthy));
            Time.captureFramerate = 0;
            yield return new ExitPlayMode(); WatcherCrawlRun.CloseScene();
        }
    }
}
