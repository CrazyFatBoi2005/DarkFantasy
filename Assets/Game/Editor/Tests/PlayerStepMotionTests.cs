using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class PlayerStepMotionTests
    {
        private GameObject root;
        private readonly Vector3 origin = new Vector3(1200f, 0f, 1200f);
        [SetUp] public void Setup() { root = new GameObject("Step physics fixture") { hideFlags = HideFlags.HideAndDontSave }; }
        [TearDown] public void Cleanup() { Object.DestroyImmediate(root); }
        private void Box(Vector3 at, Vector3 size)
        {
            var go = new GameObject("Support"); go.transform.SetParent(root.transform);
            go.transform.position = origin + at;
            go.AddComponent<BoxCollider>().size = size;
        }
        private CharacterController Capsule(Vector3 at)
        {
            var go = new GameObject("Player capsule"); go.transform.SetParent(root.transform); go.transform.position = origin + at;
            var c = go.AddComponent<CharacterController>(); c.height = 1.746532f; c.radius = .3601031f;
            c.center = new Vector3(0f, .853266f, 0f); c.skinWidth = .02f; c.minMoveDistance = 0f;
            Physics.SyncTransforms(); return c;
        }
        [TestCase(.15f)] [TestCase(.3f)] [TestCase(.35f)]
        public void ClimbsLowLedgeWithoutJump(float height)
        {
            Box(new Vector3(0f, -.1f, 0f), new Vector3(10f, .2f, 10f));
            Box(new Vector3(0f, height * .5f, 1.5f), new Vector3(2f, height, 2f));
            var c = Capsule(new Vector3(0f, .02f, -1f)); bool grounded = true;
            for (int i = 0; i < 120; i++)
                grounded = PlayerControllerMotion.Move(c, new Vector3(0f, -.75f, 1.5f), 1f / 60f,
                    PlayerControllerMotion.StepHeight(.493244f, .75f, c.height), .08f, grounded).Grounded;
            Assert.That(c.transform.position.z - origin.z, Is.GreaterThan(1.5f));
        }
        [Test]
        public void TallWallStopsActualVelocityWithoutClimbing()
        {
            Box(new Vector3(0f, -.1f, 0f), new Vector3(10f, .2f, 10f));
            Box(new Vector3(0f, .5f, 1.5f), new Vector3(2f, 1f, 2f));
            var c = Capsule(new Vector3(0f, .02f, -1f)); bool grounded = true;
            PlayerControllerMotion.Result result = default;
            for (int i = 0; i < 150; i++)
            {
                result = PlayerControllerMotion.Move(c, new Vector3(0f, -.75f, 1.5f), 1f / 60f,
                    .37f, .08f, grounded); grounded = result.Grounded;
            }
            Assert.That(c.transform.position.y - origin.y, Is.LessThan(.1f));
            Assert.That(Mathf.Abs(result.Velocity.z), Is.LessThan(.05f));
        }
        [TestCase(.15f, true)]
        [TestCase(.5f, false)]
        public void WatcherDescentKeepsStairSupportButLeavesLedges(float drop, bool expectContinuous)
        {
            Box(new Vector3(0f,-.1f,-1f),new Vector3(4f,.2f,4f));
            Box(new Vector3(0f,-.1f-drop,3f),new Vector3(4f,.2f,4f));
            var c=Capsule(new Vector3(0f,.02f,0));bool grounded=true;int unsupported=0;
            for(int i=0;i<100;i++)
            {
                grounded=PlayerControllerMotion.Move(c,new Vector3(0,-.75f,1.5f),1f/60,.37f,.18f,grounded).Grounded;
                if(!grounded)unsupported++;
            }
            if(expectContinuous)Assert.That(unsupported,Is.Zero);
            else Assert.That(unsupported,Is.GreaterThan(0),"Large drops must remain airborne");
            var jump=PlayerControllerMotion.Move(c,Vector3.up*4,1f/60,.37f,.18f,true);
            Assert.That(jump.Grounded,Is.False);
        }

        [Test]
        public void SmallDownwardSeamKeepsSupportButUpwardJumpDoesNotSnap()
        {
            Box(new Vector3(0f, -.1f, -1f), new Vector3(4f, .2f, 4f));
            Box(new Vector3(0f, -.16f, 3f), new Vector3(4f, .2f, 4f));
            var c = Capsule(new Vector3(0f, .02f, 0f)); bool grounded = true; int unsupported = 0;
            for (int i = 0; i < 100; i++)
            {
                var motion = PlayerControllerMotion.Move(c, new Vector3(0f, -.75f, 1.5f), 1f / 60f, .37f, .08f, grounded);
                grounded = motion.Grounded; if (!grounded) unsupported++;
            }
            Assert.That(unsupported, Is.LessThan(4));
            var jump = PlayerControllerMotion.Move(c, Vector3.up * 4f, 1f / 30f, .37f, .08f, true);
            Assert.That(jump.Grounded, Is.False);
            Assert.That(c.stepOffset, Is.Zero, "Airborne motion must not auto-step up walls.");
        }
    }
}
