using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class StoneImpactTests
    {
        private GameObject target;
        private ZombieRagdoll ragdoll;
        private ZombieImpactReceiver receiver;
        private CharacterController capsule;
        private Transform hand;
        private GameObject prop;
        private HeldItem held;
        private ThrownStone stone;
        private readonly Vector3 origin = new Vector3(8000f, 8000f, 8000f);

        private static void Set(object obj, string field, object value) => obj.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(obj, value);
        private static object Get(object obj, string field) => obj.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(obj);
        private static void Call(object obj, string method) => obj.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(obj, null);

        [SetUp]
        public void Setup()
        {
            target = new GameObject("Impact target");
            target.SetActive(false);
            target.transform.position = origin;
            capsule = target.AddComponent<CharacterController>();
            capsule.height = 1.8f;
            capsule.center = Vector3.up * .9f;
            capsule.radius = .2f;
            var mover = target.AddComponent<PlayerZombieMover>();
            var hands = target.AddComponent<ItemHands>();
            hand = new GameObject("Socket").transform;
            hand.SetParent(target.transform, false);
            hand.localPosition = Vector3.up;
            Set(hands, "rightSocket", hand);
            var hips = new GameObject("Visual hips").transform;
            hips.SetParent(target.transform, false);
            hips.localPosition = Vector3.up * .8f;
            var head = new GameObject("Visual head").transform;
            head.SetParent(target.transform, false);
            head.localPosition = Vector3.up * 1.4f;
            var physics = new GameObject("Physics rig");
            physics.transform.SetParent(target.transform, false);
            var hipBody = new GameObject("Phys_Hips").AddComponent<Rigidbody>();
            hipBody.transform.SetParent(physics.transform, false);
            hipBody.gameObject.AddComponent<BoxCollider>().size = Vector3.one * .2f;
            hipBody.isKinematic = true;
            var headBody = new GameObject("Phys_Head").AddComponent<Rigidbody>();
            headBody.transform.SetParent(physics.transform, false);
            var skull = headBody.gameObject.AddComponent<SphereCollider>();
            skull.center = Vector3.up * .22f;
            skull.radius = .22f;
            headBody.isKinematic = true;
            physics.SetActive(false);
            ragdoll = target.AddComponent<ZombieRagdoll>();
            Set(ragdoll, "physicsRoot", physics);
            Set(ragdoll, "physicsBones", new List<Rigidbody> { hipBody, headBody });
            Set(ragdoll, "visualBones", new List<Transform> { hips, head });
            Set(ragdoll, "head", head);
            Set(ragdoll, "mover", mover);
            Set(ragdoll, "capsule", capsule);
            target.SetActive(true);
            Call(ragdoll, "Awake");
            receiver = target.GetComponent<ZombieImpactReceiver>();
            Call(receiver, "Awake");
            prop = new GameObject("Test stone", typeof(SphereCollider), typeof(Rigidbody), typeof(HeldItem), typeof(ThrownStone));
            prop.transform.position = origin + Vector3.back * 2f;
            prop.GetComponent<SphereCollider>().radius = .09f;
            held = prop.GetComponent<HeldItem>();
            stone = prop.GetComponent<ThrownStone>();
            Call(stone, "OnEnable");
        }

        [TearDown]
        public void Cleanup()
        {
            if (prop != null) Object.DestroyImmediate(prop);
            if (target != null) Object.DestroyImmediate(target);
        }

        private void Launch(float speed = 12f) => held.Release(new ThrowLaunch(
            prop.transform.position, Vector3.forward * speed, Physics.gravity, 0f, .09f));

        [Test]
        public void StoneUsesSweepCcdInFlightAndSafeModeWhenPickedUpAgain()
        {
            held.Release(new ThrowLaunch(origin + Vector3.back * 2f, Vector3.forward * 12f, Vector3.zero, 0f, .09f));
            Assert.That(prop.GetComponent<Rigidbody>().collisionDetectionMode, Is.EqualTo(CollisionDetectionMode.ContinuousDynamic));
            held.AttachTo(hand);
            Assert.That(prop.GetComponent<Rigidbody>().isKinematic, Is.True);
            Assert.That(prop.GetComponent<Rigidbody>().collisionDetectionMode, Is.EqualTo(CollisionDetectionMode.ContinuousSpeculative));
        }

        [Test]
        public void UnthrownOrPlacedStoneCannotCauseImpact()
        {
            Assert.That(stone.TryImpact(capsule, origin + Vector3.up), Is.False);
            held.Release(Vector3.forward * 12f);
            Assert.That(stone.Armed, Is.False);
            Assert.That(stone.TryImpact(capsule, origin + Vector3.up), Is.False);
        }

        [Test]
        public void BodyHitPushesWithoutRagdollAndConsumesTheFlight()
        {
            Launch();
            Assert.That(stone.TryImpact(capsule, origin + Vector3.up * .6f), Is.True);
            Assert.That(ragdoll.Dead, Is.False);
            Assert.That(receiver.PushVelocity.z, Is.GreaterThan(0f));
            Vector3 pushed = receiver.PushVelocity;
            Assert.That(stone.TryImpact(capsule, origin + Vector3.up * .6f), Is.False);
            Assert.That(receiver.PushVelocity, Is.EqualTo(pushed));
        }

        [Test]
        public void HeadHitActivatesRagdollAndDisablesControls()
        {
            Launch();
            ragdoll.GetHeadSphere(out Vector3 centre, out _);
            Assert.That(stone.TryImpact(ragdoll.HeadHitCollider, centre), Is.True);
            Assert.That(ragdoll.KnockedDown, Is.True);
            Assert.That(ragdoll.Dead, Is.True);
            Assert.That(capsule.enabled, Is.False);
            Assert.That(target.GetComponent<PlayerZombieMover>().enabled, Is.False);
            Assert.That(target.GetComponent<ItemHands>().enabled, Is.False);
            Assert.That(ragdoll.HeadHitCollider.enabled, Is.False);
        }

        [Test]
        public void AlreadyDownHitsDoNotResetRecovery()
        {
            receiver.ApplyStoneHit(Vector3.forward * 12f, true);
            Set(ragdoll, "recoverAt", 77f);
            float deadline = (float)Get(ragdoll, "recoverAt");
            receiver.ApplyStoneHit(Vector3.forward * 30f, true);
            Assert.That((float)Get(ragdoll, "recoverAt"), Is.EqualTo(deadline));
        }

        [Test]
        public void PickingUpDisarmsAndOwnerContactDoesNotHit()
        {
            Launch();
            Assert.That(stone.Armed, Is.True);
            held.AttachTo(hand);
            Assert.That(stone.Armed, Is.False);
            Launch();
            Assert.That(stone.TryImpact(capsule, origin + Vector3.up * .6f), Is.False);
            Assert.That(ragdoll.Dead, Is.False);
            Assert.That(receiver.PushVelocity, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void GroundContactConsumesThrowAndSlowLaunchDoesNotArm()
        {
            Launch(.5f);
            Assert.That(stone.Armed, Is.False);
            Launch();
            var ground = new GameObject("Ground", typeof(BoxCollider));
            try
            {
                Assert.That(stone.TryImpact(ground.GetComponent<Collider>(), prop.transform.position), Is.False);
                Assert.That(stone.Armed, Is.False);
            }
            finally { Object.DestroyImmediate(ground); }
        }

        [Test]
        public void FasterBodyHitsPushMoreButAreBoundedAndPlanar()
        {
            receiver.ApplyStoneHit(new Vector3(0f, 5f, 6f), false);
            float slow = receiver.PushVelocity.magnitude;
            Set(receiver, "pushVelocity", Vector3.zero);
            receiver.ApplyStoneHit(new Vector3(0f, 20f, 12f), false);
            Assert.That(receiver.PushVelocity.magnitude, Is.GreaterThan(slow));
            Assert.That(receiver.PushVelocity.y, Is.Zero);
            receiver.ApplyStoneHit(Vector3.forward * 1000f, false);
            Assert.That(receiver.PushVelocity.magnitude, Is.LessThanOrEqualTo(6f));
        }

        [Test]
        public void LivingHeadZoneDoesNotInheritVisualSkullHidingScale()
        {
            Transform visual = (Transform)Get(ragdoll, "head");
            visual.localScale = Vector3.one * .0001f;
            ragdoll.RefreshHeadZone();
            Assert.That(ragdoll.GetHeadSphere(out Vector3 centre, out float radius), Is.True);
            Assert.That(receiver.IsHeadContact(centre, 0f), Is.True);
            Assert.That(radius, Is.EqualTo(.22f).Within(.001f));
            Assert.That(((SphereCollider)ragdoll.HeadHitCollider).radius, Is.EqualTo(.22f).Within(.001f));
        }
    }
}
