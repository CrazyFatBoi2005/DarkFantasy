using System.Collections;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    // The context key (Space) on the real Watcher in WatcherTerrainLab: climb a ledge, vault a wall, jump in the open;
    // refused while crawling or with a leg missing; step-overs are crossed. Frame time is fixed at 1/60 s.
    public sealed class WatcherTraversalTests
    {
        // ---- pure rules -------------------------------------------------------------------------------------------

        [Test]
        public void RemoteMantleSamplesTheOwnersPlanAndReleasesAfterTheFinalContact()
        {
            var mantle = new DarkFantasy.Net.NetworkMantle { Started = 10 };
            mantle.Plan.Valid = 1;
            mantle.Plan.Duration = 2f;
            mantle.Plan.EdgePoint = new Unity.Mathematics.float3(3, 2, 1);

            Assert.That(mantle.Sample(9.99).Active, Is.Zero);
            var halfway = mantle.Sample(11);
            Assert.That(halfway.Active, Is.EqualTo(1));
            Assert.That(halfway.Time, Is.EqualTo(.5f));
            Assert.That(halfway.Plan.EdgePoint, Is.EqualTo(mantle.Plan.EdgePoint));
            Assert.That(mantle.Sample(12.01).Time, Is.EqualTo(1f));
            Assert.That(mantle.Sample(12.3).Active, Is.Zero);

            mantle.Plan.ReferencePoses.Length = 33;
            Assert.That(mantle.Sample(11).Active, Is.Zero);
        }

        [Test]
        public void TheContextKeyPrefersALedgeThenAWallThenAJump()
        {
            Assert.That(WatcherTraversal.Choose(true, true), Is.EqualTo(WatcherTraversal.Choice.Mantle));
            Assert.That(WatcherTraversal.Choose(true, false), Is.EqualTo(WatcherTraversal.Choice.Mantle));
            Assert.That(WatcherTraversal.Choose(false, true), Is.EqualTo(WatcherTraversal.Choice.Vault));
            Assert.That(WatcherTraversal.Choose(false, false), Is.EqualTo(WatcherTraversal.Choice.Jump));
        }

        [Test]
        public void LandingSecondsIsTheBallisticTimeToTheGround()
        {
            // Dropped from 1.2 m at rest under 9.81: sqrt(2 h / g).
            Assert.That(WatcherTraversal.LandingSeconds(0f, 1.2f, 9.81f), Is.EqualTo(Mathf.Sqrt(2f * 1.2f / 9.81f)).Within(1e-4f));
            // Thrown up at 4 m/s from the ground: up and down, 2 v / g.
            Assert.That(WatcherTraversal.LandingSeconds(4f, 0f, 9.81f), Is.EqualTo(2f * 4f / 9.81f).Within(1e-4f));
            Assert.That(WatcherTraversal.LandingSeconds(-2f, 0f, 9.81f), Is.EqualTo(0f).Within(1e-4f), "already down");
        }

        // The lab is built from the showcase's helpers: ledges, walls and obstacles carry the showcase heights of this rig.
        [Test]
        public void LabGeometryCarriesTheShowcaseDimensionsOfTheWatcher()
        {
            EditorSceneManager.OpenScene(WatcherTerrainLabSetup.ScenePath);
            var player = GameObject.Find("Player");
            var rig = WatcherTerrainLabSetup.Measure(player);
            try
            {
                var tower = new MantleTower(rig.Leg, rig.Height);
                string[] names = { "Ledge low", "Ledge mid", "Ledge high", "Ledge too high" };
                for (int k = 0; k < 4; k++)
                {
                    WatcherTerrainLabRun.Box(names[k], out _, out var size);
                    Assert.That(size.y, Is.EqualTo(tower.Rise(k)).Within(1e-4f), names[k]);
                }
                string[] walls = { "Knee wall", "Hip wall", "Chest wall" };
                for (int k = 0; k < 3; k++)
                {
                    WatcherTerrainLabRun.Box(walls[k], out _, out var size);
                    Assert.That(size.y, Is.EqualTo(WatcherTerrainLabSetup.VaultWallHeight(rig, k)).Within(1e-4f), walls[k]);
                }
                // The accepted step-over sizes in leg lengths.
                float[] boxes = { .2f, .35f, .5f };
                foreach (float fraction in boxes)
                {
                    WatcherTerrainLabRun.Box("Step-over box " + fraction + " L", out _, out var size);
                    Assert.That(size.y, Is.EqualTo(fraction * rig.Leg).Within(1e-4f));
                }
                Assert.That(GameObject.Find("Debris box 0.5L"), Is.Not.Null, "the showcase obstacle course is in the lab");
            }
            finally
            {
                UHPA.Baked.UHPARigDataRegistry.Release(typeof(WatcherTerrainLabSetup)
                    .GetField("rigData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null) as UHPA.Baked.UHPARigData);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            }
        }

        // ---- mantle -----------------------------------------------------------------------------------------------

        private static IEnumerator ClimbsOnto(string ledge, bool walking, float timeBound)
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            WatcherTerrainLabRun.Box(ledge, out var center, out var size);
            float face = center.z - size.z * .5f, top = center.y + size.y * .5f;
            yield return lab.Start(ledge, center.x, walking ? face - 3f : face - .45f);
            Assert.That(lab.Run.Uhpa.UhpaOwnsPose, Is.True, $"grounded={lab.Mover.IsGrounded} local={lab.Local} enabled={lab.Mover.enabled} dead={lab.Run.Ragdoll.Dead} ext={lab.Mover.ExternalMotion}");
            float began = Time.time;
            if (walking) lab.Run.Walk(true);
            while (walking && lab.Local.z < face - 1f) yield return null;
            lab.Press();
            if (walking) { yield return null; lab.Run.Walk(false); }
            float deadline = Time.time + timeBound + 2f;
            yield return null; yield return null;
            while (Time.time < deadline && !(lab.Traversal.Decisions > 0 && lab.Traversal.Current == WatcherTraversal.Stage.None)) yield return null;
            float took = Time.time - began - (walking ? 1.2f : 0f);
            Vector3 local = lab.Local;
            WatcherCrawlRun_Log($"{ledge} walking={walking}: choice={lab.Traversal.LastChoice} stage={lab.Traversal.Current} local={local} top={top:F3} seconds={Time.time - began:F2}");
            Assert.That(lab.Traversal.LastChoice, Is.EqualTo(WatcherTraversal.Choice.Mantle), "the ledge is climbed");
            Assert.That(lab.Traversal.Current, Is.EqualTo(WatcherTraversal.Stage.None), "the climb finished");
            Assert.That(Time.time - began, Is.LessThanOrEqualTo(timeBound + (walking ? 1.2f : 0f)), "within the time bound");
            Assert.That(local.y, Is.InRange(top - .02f, top + .15f), "the body stands on top");
            Assert.That(local.z, Is.InRange(face + .05f, center.z + size.z * .5f - .05f), "over the ledge, not past it");
            Assert.That(lab.Mover.IsGrounded, Is.True);
            Assert.That(lab.Mover.ExternalMotion, Is.False, "control is back");
            // Control really returned: walk on along the top for a moment without falling or sinking.
            lab.Run.Walk(true);
            yield return WatcherTerrainLabRun.Frames(.12f);
            lab.Run.Walk(false);
            Assert.That(lab.Local.y, Is.InRange(top - .02f, top + .15f), "still on top after walking on");
            Assert.That(lab.Local.z, Is.GreaterThan(local.z + .05f), "the player can move again");
            Assert.That(lab.Run.Uhpa.UhpaOwnsPose, Is.True);
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        private static void WatcherCrawlRun_Log(string text) => System.IO.File.AppendAllText("Library/traversal-tests.txt", text + "\n");

        [UnityTest] public IEnumerator SpaceAtTheLowLedgeClimbsOntoIt() => ClimbsOnto("Ledge low", false, 3f);
        [UnityTest] public IEnumerator SpaceAtTheMidLedgeClimbsOntoIt() => ClimbsOnto("Ledge mid", false, 3.5f);
        [UnityTest] public IEnumerator SpaceAtTheHighLedgeClimbsOntoIt() => ClimbsOnto("Ledge high", false, 4.5f);
        [UnityTest] public IEnumerator SpaceWhileWalkingUpToTheMidLedgeClimbsOntoIt() => ClimbsOnto("Ledge mid", true, 3.5f);

        [UnityTest]
        public IEnumerator SpaceAtALedgeTallerThanTheCapJumpsInstead()
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            WatcherTerrainLabRun.Box("Ledge too high", out var center, out var size);
            float face = center.z - size.z * .5f;
            yield return lab.Start("Ledge too high", center.x, face - .45f);
            lab.Press();
            yield return WatcherTerrainLabRun.Frames(.6f);
            Assert.That(lab.Traversal.LastMantle.Allowed, Is.Zero, "the over-cap ledge is refused");
            Assert.That(lab.Traversal.LastChoice, Is.EqualTo(WatcherTraversal.Choice.Jump));
            yield return WatcherTerrainLabRun.Frames(2.5f);
            Assert.That(lab.Local.y, Is.LessThan(.2f), "back on the floor, not on the ledge");
            Assert.That(lab.Mover.IsGrounded, Is.True);
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator SpaceInsideThePitClimbsOutOverItsWall()
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            WatcherTerrainLabRun.Box("Wide gap far bank", out var center, out var size);
            float face = center.z - size.z * .5f, top = center.y + size.y * .5f;
            yield return lab.Start("Wide gap far bank", 0f, face - .45f);
            lab.Press();
            yield return WatcherTerrainLabRun.Frames(4.5f);
            Assert.That(lab.Traversal.LastChoice, Is.EqualTo(WatcherTraversal.Choice.Mantle));
            Assert.That(lab.Local.y, Is.InRange(top - .02f, top + .15f), "out of the pit onto the bank");
            Assert.That(lab.Mover.IsGrounded && !lab.Mover.ExternalMotion, Is.True);
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        // ---- vault ------------------------------------------------------------------------------------------------

        private static IEnumerator Vaults(string wall, bool sprint, float pressDistance)
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            WatcherTerrainLabRun.Box(wall, out var center, out var size);
            float front = center.z - size.z * .5f, back = center.z + size.z * .5f;
            yield return lab.Start(wall, center.x, front - 8f);
            lab.Run.Mover.AutoSprint = sprint;
            lab.Run.Walk(true);
            while (lab.Local.z < front - pressDistance) yield return null;
            lab.Press();
            float began = Time.time;
            bool sawVault = false;
            while (Time.time - began < 5f && lab.Local.z < back + .5f)
            {
                yield return null;
                if (lab.Traversal == null) { WatcherCrawlRun_Log($"{wall}: traversal gone at z={lab.Local.z:F2} y={lab.Local.y:F2} grounded={lab.Mover.IsGrounded} owns={lab.Run.Uhpa.UhpaOwnsPose} ext={lab.Mover.ExternalMotion}"); break; }
                sawVault |= lab.Traversal.Current == WatcherTraversal.Stage.VaultRun;
            }
            lab.Run.Walk(false);
            lab.Run.Mover.AutoSprint = false;
            // A vault whose plan found no takeoff ends as a jump: let whatever is under way finish.
            float settleBy = Time.time + 3f;
            while (Time.time < settleBy && !(lab.Traversal != null && lab.Traversal.Current == WatcherTraversal.Stage.None && lab.Mover.IsGrounded)) yield return null;
            yield return WatcherTerrainLabRun.Frames(.3f);
            WatcherCrawlRun_Log($"{wall} sprint={sprint} press={pressDistance}: choice={lab.Traversal.LastChoice} vaulted={sawVault} mantle={lab.Traversal?.LastMantle.Reason}/{lab.Traversal?.LastMantle.Allowed}/fd={lab.Traversal?.LastMantle.FaceDistance:F2}/h={lab.Traversal?.LastMantle.Height:F2} vfd={lab.Traversal?.LastVault.FaceDistance:F2} vault={lab.Traversal?.LastVault.Reason}/{lab.Traversal?.LastVault.Allowed} local={lab.Local} seconds={Time.time - began:F2}");
            Assert.That(lab.Traversal.LastChoice, Is.EqualTo(WatcherTraversal.Choice.Vault), "the wall is vaulted");
            Assert.That(sawVault, Is.True);
            Assert.That(lab.Local.z, Is.GreaterThan(back + .3f), "on the far side of the wall");
            Assert.That(Time.time - began, Is.LessThan(5f), "within the time bound");
            Assert.That(lab.Local.y, Is.LessThan(.15f), "landed on the floor");
            Assert.That(lab.Mover.IsGrounded && !lab.Mover.ExternalMotion, Is.True);
            Assert.That(lab.Traversal.Current, Is.EqualTo(WatcherTraversal.Stage.None));
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        [UnityTest] public IEnumerator SpaceWalkingAtTheKneeWallVaultsIt() => Vaults("Knee wall", false, 3.6f);
        [UnityTest] public IEnumerator SpaceWalkingAtTheHipWallVaultsIt() => Vaults("Hip wall", false, 3.6f);
        [UnityTest] public IEnumerator SpaceWalkingAtTheChestWallVaultsIt() => Vaults("Chest wall", false, 3.6f);
        [UnityTest] public IEnumerator SpaceRunningAtTheHipWallVaultsIt() => Vaults("Hip wall", true, 5.4f);

        [UnityTest]
        public IEnumerator SpaceTooCloseToTheWallJumpsInsteadOfStickingAtIt()
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            WatcherTerrainLabRun.Box("Knee wall", out var center, out var size);
            float front = center.z - size.z * .5f;
            yield return lab.Start("Knee wall", center.x, front - 8f);
            lab.Run.Walk(true);
            while (lab.Local.z < front - 1.0f) yield return null;
            lab.Press();
            yield return WatcherTerrainLabRun.Frames(.5f);
            Assert.That(lab.Traversal.LastChoice, Is.EqualTo(WatcherTraversal.Choice.Jump), "no run-up left for the vault plan");
            lab.Run.Walk(false);
            yield return WatcherTerrainLabRun.Frames(3f);
            Assert.That(lab.Traversal.Current, Is.EqualTo(WatcherTraversal.Stage.None), "nothing is left half done");
            Assert.That(lab.Mover.ExternalMotion, Is.False);
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        // ---- jump -------------------------------------------------------------------------------------------------

        private static IEnumerator Jumps(bool running)
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            yield return lab.Start("1 ", 0f, 2f);
            Assert.That(lab.Run.Uhpa.UhpaOwnsPose, Is.True);
            lab.Run.Mover.AutoSprint = running;
            if (running) { lab.Run.Walk(true); yield return WatcherTerrainLabRun.Frames(.7f); }
            float groundY = lab.Local.y;
            lab.Press();
            float began = Time.time, apex = groundY, takeoff = float.PositiveInfinity;
            bool owned = true, wasAir = false;
            yield return null; yield return null;
            while (Time.time - began < 3f)
            {
                yield return null;
                apex = Mathf.Max(apex, lab.Local.y);
                if (!wasAir && !lab.Mover.IsGrounded)
                {
                    takeoff = Time.time - began;
                    wasAir = true;
                }
                if (wasAir) owned &= lab.Run.Uhpa.UhpaOwnsPose;
                if (wasAir && lab.Mover.IsGrounded && lab.Traversal.Current == WatcherTraversal.Stage.None) break;
            }
            lab.Run.Walk(false);
            yield return WatcherTerrainLabRun.Frames(.5f);
            WatcherCrawlRun_Log($"jump running={running}: apex={apex - groundY:F2} takeoff={takeoff:F3}s seconds={Time.time - began:F2} owned={owned}");
            Assert.That(lab.Traversal.LastChoice, Is.EqualTo(WatcherTraversal.Choice.Jump));
            Assert.That(wasAir, Is.True, "the body left the ground");
            Assert.That(takeoff, Is.LessThanOrEqualTo(.1f), "Space to physical takeoff, including obstacle checks");
            Assert.That(apex - groundY, Is.GreaterThan(.4f), "a real jump");
            Assert.That(owned, Is.True, "UHPA poses the whole flight");
            Assert.That(lab.Mover.IsGrounded, Is.True, "and lands");
            Assert.That(Time.time - began, Is.LessThan(3f), "within the time bound");
            Assert.That(lab.Traversal.Current, Is.EqualTo(WatcherTraversal.Stage.None));
            Assert.That(lab.Local.y, Is.EqualTo(groundY).Within(.1f));
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        [UnityTest] public IEnumerator SpaceInTheOpenJumpsAndLands() => Jumps(false);
        [UnityTest] public IEnumerator SpaceWhileRunningJumpsAndLands() => Jumps(true);

        [UnityTest]
        public IEnumerator APressOnTouchdownJumpsAgainBeforeTheLandingPoseSettles()
        {
            WatcherTerrainLabRun.Open();
            yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            yield return lab.Start("1 ", 0f, 2f);
            Assert.That(lab.Mover.IsGrounded && lab.Run.Uhpa.UhpaOwnsPose, Is.True);
            float floor = lab.Local.y;
            lab.Press();

            float deadline = Time.time + 2f;
            while (lab.Mover.IsGrounded && Time.time < deadline) yield return null;
            Assert.That(lab.Mover.IsGrounded, Is.False, "first jump took off");
            while (!lab.Mover.IsGrounded && Time.time < deadline) yield return null;
            Assert.That(lab.Mover.IsGrounded, Is.True, "first jump landed");
            lab.Press();

            bool crouched = false;
            for (int frame = 0; frame < 24; frame++)
            {
                yield return null;
                crouched |= lab.Run.Uhpa.GaitState.Jump.Phase == UHPAJumpPhase.Crouch;
            }
            Debug.Log($"[Jump repeat] 0.40 s after second press: decisions={lab.Traversal.Decisions}, height={lab.Local.y - floor:F3} m");
            Assert.That(lab.Traversal.Decisions, Is.EqualTo(2), "the single press on touchdown must be accepted");
            Assert.That(crouched, Is.True, "the second jump also plays its takeoff pose");
            Assert.That(lab.Local.y - floor, Is.GreaterThanOrEqualTo(.4f), "the second jump took off promptly");
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        // ---- refusals ---------------------------------------------------------------------------------------------

        // While crouched, or with a leg missing (the body then crawls), the key does nothing: no climb, no vault, no jump.
        private static IEnumerator RefusedAt(string at, float distance, bool legMissing)
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            for (int wait = 0; wait < 180 && GameObject.Find(at) == null; wait++) yield return null;
            WatcherTerrainLabRun.Box(at, out var center, out var size);
            float face = center.z - size.z * .5f;
            yield return lab.Start(at, center.x, face - distance);
            if (legMissing)
            {
                lab.Run.LegLoss.LoseLeg(LegSide.Left);
                float deadline = Time.time + 12f;
                while (Time.time < deadline && !(lab.Run.LegLoss.Stage == WatcherLegLoss.Phase.Crawling && !lab.Run.Ragdoll.Dead
                    && lab.Run.Uhpa.UhpaOwnsPose && lab.Run.Uhpa.CrawlWeight > .999f)) yield return null;
                Assert.That(lab.Run.LegLoss.LeftMissing, Is.True);
                lab.Place(center.x, face - distance);
            }
            else lab.Run.Crouch(true);
            yield return WatcherTerrainLabRun.Frames(1.5f);
            Assert.That(lab.Run.Capsule.IsLowered, Is.True, "low posture");
            Vector3 before = lab.Local;
            float maxUp = 0f;
            for (int i = 0; i < 3; i++)
            {
                lab.Press();
                for (int f = 0; f < 40; f++) { yield return null; maxUp = Mathf.Max(maxUp, lab.Local.y - before.y); }
            }
            Assert.That(lab.Traversal.Decisions, Is.Zero, "no decision was taken");
            Assert.That(lab.Traversal.Current, Is.EqualTo(WatcherTraversal.Stage.None));
            Assert.That(lab.Mover.ExternalMotion, Is.False);
            Assert.That(maxUp, Is.LessThan(.1f), "neither climbed nor jumped");
            Assert.That(Vector3.Distance(lab.Local, before), Is.LessThan(.1f), "stayed where it was");
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        [UnityTest] public IEnumerator CrouchingRefusesTheLedge() => RefusedAt("Ledge mid", .45f, false);
        [UnityTest] public IEnumerator CrouchingRefusesTheWallAndTheOpenGround() => RefusedAt("Knee wall", 1.5f, false);
        [UnityTest] public IEnumerator AMissingLegRefusesTheLedge() => RefusedAt("Ledge mid", .45f, true);
        [UnityTest] public IEnumerator AMissingLegRefusesTheWallAndTheOpenGround() => RefusedAt("Knee wall", 1.5f, true);

        // ---- step-over --------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator TheStepOverBoxesAreCrossedWithoutTheCapsuleGettingStuck([Values("0.2", "0.35", "0.5")] string fraction)
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            string name = "Step-over box " + fraction + " L";
            WatcherTerrainLabRun.Box(name, out var center, out var size);
            yield return lab.Start(name, center.x, center.z - 2.5f);
            lab.Run.Walk(true);
            int stalled = 0, worst = 0;
            float began = Time.time;
            while (Time.time - began < 6f && lab.Local.z < center.z + 1.5f)
            {
                Vector3 before = lab.Run.Player.transform.position;
                yield return null;
                float speed = (lab.Run.Player.transform.position - before).magnitude * 60f;
                stalled = speed < .5f ? stalled + 1 : 0;
                worst = Mathf.Max(worst, stalled);
            }
            lab.Run.Walk(false);
            WatcherCrawlRun_Log($"step-over {name}: z={lab.Local.z:F2} stalledWorst={worst} seconds={Time.time - began:F2}");
            Assert.That(lab.Local.z, Is.GreaterThanOrEqualTo(center.z + 1.5f), "across the box");
            Assert.That(worst, Is.LessThan(30), "never held up half a second");
            Assert.That(Time.time - began, Is.LessThan(5f));
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator TheShowcaseObstacleCourseIsCrossedAtAWalkAndAtARun([Values(false, true)] bool run)
        {
            WatcherTerrainLabRun.Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode(); yield return null;
            var lab = new WatcherTerrainLabRun();
            yield return lab.Start("Debris box 0.5L", 0f, -6.8f);
            lab.Run.Mover.AutoSprint = run;
            lab.Run.Walk(true);
            int stalled = 0, worst = 0;
            float began = Time.time;
            while (Time.time - began < 8f && lab.Local.z < 6.2f)
            {
                Vector3 before = lab.Run.Player.transform.position;
                yield return null;
                float speed = (lab.Run.Player.transform.position - before).magnitude * 60f;
                stalled = speed < .5f ? stalled + 1 : 0;
                worst = Mathf.Max(worst, stalled);
            }
            lab.Run.Walk(false);
            Assert.That(lab.Local.z, Is.GreaterThanOrEqualTo(6.2f), "past the curb, the log, the box and the wide low one");
            Assert.That(worst, Is.LessThan(30), "never held up half a second");
            lab.Release(); yield return new ExitPlayMode(); WatcherTerrainLabRun.CloseScene();
        }
    }
}
