using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEditor;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class StoneCannonTests
    {
        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(2f)]
        public void BallisticSolutionMatchesSharedDiscretePhysics(float damping)
        {
            Vector3 origin = new Vector3(100f, 3f, 100f);
            Vector3 head = origin + new Vector3(.4f, -.15f, 3.5f);
            Assert.That(StoneCannon.TrySolveLaunch(origin, head, Physics.gravity, damping, .02f, 12f, .09f,
                out ThrowLaunch launch, out int steps), Is.True);
            Vector3 position = launch.Origin, velocity = launch.Velocity;
            for (int i = 0; i < steps; i++) ThrowMath.Step(ref position, ref velocity, launch.Gravity, launch.Damping, .02f);
            Assert.That(Vector3.Distance(position, head), Is.LessThan(.0001f));
            Assert.That(steps * .02f, Is.LessThan(.6f), "Use a short low arc, not a high lob");
            Assert.That(launch.Velocity.magnitude, Is.InRange(10f, 14f));
        }

        [Test]
        public void UnreachableOrInvalidTargetsDoNotCreateExtremeLaunches()
        {
            Assert.That(StoneCannon.TrySolveLaunch(Vector3.zero, Vector3.forward * 1000f,
                Physics.gravity, 0f, .02f, 12f, .09f, out _, out _), Is.False);
            Assert.That(StoneCannon.TrySolveLaunch(Vector3.zero, new Vector3(float.NaN, 1f, 1f),
                Physics.gravity, 0f, .02f, 12f, .09f, out _, out _), Is.False);
            Assert.That(StoneCannon.TrySolveLaunch(Vector3.zero, Vector3.forward,
                Physics.gravity, 0f, 0f, 12f, .09f, out _, out _), Is.False);
        }

        private static void Set(object owner, string field, object value) => owner.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);

        [TestCase(false)]
        [TestCase(true)]
        public void OccupiedMuzzleAndWallPreventSpawning(bool occupiedMuzzle)
        {
            Vector3 origin = new Vector3(9100f, 9100f, 9100f);
            var root = new GameObject("Cannon blocker test");
            root.transform.position = origin;
            var cannon = root.AddComponent<StoneCannon>();
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            Set(cannon, "muzzle", muzzle);
            Set(cannon, "stonePrefab", AssetDatabase.LoadAssetAtPath<GameObject>(StoneItemSetupPath).GetComponent<HeldItem>());
            var targetObject = new GameObject("Head target");
            targetObject.SetActive(false);
            targetObject.transform.position = origin + Vector3.forward * 3.5f;
            var target = targetObject.AddComponent<ZombieRagdoll>();
            var head = new GameObject("Head").transform;
            head.SetParent(targetObject.transform, false);
            var physics = new GameObject("Physics");
            physics.transform.SetParent(targetObject.transform, false);
            var bone = physics.AddComponent<Rigidbody>();
            bone.isKinematic = true;
            Set(target, "head", head);
            Set(target, "physicsRoot", physics);
            Set(target, "physicsBones", new List<Rigidbody> { bone });
            // No Play Mode callbacks are required: RefreshHeadZone creates the target's real sphere.
            targetObject.SetActive(true);
            var wall = new GameObject("Blocking geometry", typeof(BoxCollider));
            wall.transform.position = origin + (occupiedMuzzle ? Vector3.zero : Vector3.forward * 1.5f);
            wall.GetComponent<BoxCollider>().size = new Vector3(2f, 3f, .2f);
            try
            {
                Assert.That(cannon.FireAt(target), Is.False);
                Assert.That(cannon.Status, Does.Contain("препятствием"));
                Assert.That(cannon.SpawnedStoneCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(targetObject);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void ReaimsPhysicalMuzzleAfterTargetMovesBehindAuthoringDirection()
        {
            Vector3 origin = new Vector3(9200f, 9200f, 9200f);
            var root = new GameObject("Wrong-way cannon");
            root.transform.position = origin;
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var cannon = root.AddComponent<StoneCannon>();
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = Vector3.forward * 1.05f;
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.transform.SetParent(root.transform, false);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(.36f, .48f, .36f);
            Set(cannon, "muzzle", muzzle);
            Set(cannon, "stonePrefab", AssetDatabase.LoadAssetAtPath<GameObject>(StoneItemSetupPath).GetComponent<HeldItem>());
            var targetObject = new GameObject("Relocated head target");
            targetObject.SetActive(false);
            targetObject.transform.position = origin + Vector3.forward * 3.5f;
            var target = targetObject.AddComponent<ZombieRagdoll>();
            var head = new GameObject("Head").transform;
            head.SetParent(targetObject.transform, false);
            var physics = new GameObject("Physics");
            physics.transform.SetParent(targetObject.transform, false);
            var bone = physics.AddComponent<Rigidbody>();
            bone.isKinematic = true;
            Set(target, "head", head);
            Set(target, "physicsRoot", physics);
            Set(target, "physicsBones", new List<Rigidbody> { bone });
            targetObject.SetActive(true);
            try
            {
                Assert.That(cannon.FireAt(target), Is.True, cannon.Status);
                Assert.That(Vector3.Dot(root.transform.forward, Vector3.forward), Is.GreaterThan(.99f));
                Assert.That(muzzle.position.z, Is.GreaterThan(origin.z + 1f));
                Assert.That(cannon.LastLaunchedStone.GetComponent<Rigidbody>().linearVelocity.z, Is.GreaterThan(10f));
                Assert.That(target.Dead, Is.False, "Aiming must never fabricate the impact");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(targetObject);
            }
        }

        [Test]
        public void PoolDoesNotReclaimMovingStoneAfterItsOldFlightDeadline()
        {
            var obj = new GameObject("Cannon old flight test");
            var cannon = obj.AddComponent<StoneCannon>();
            Set(cannon, "stonePrefab", AssetDatabase.LoadAssetAtPath<GameObject>(StoneItemSetupPath).GetComponent<HeldItem>());
            typeof(StoneCannon).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cannon, null);
            var acquire = typeof(StoneCannon).GetMethod("AvailableStone", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                object first = acquire.Invoke(cannon, null);
                var body = (Rigidbody)first.GetType().GetField("Body").GetValue(first);
                body.linearVelocity = Vector3.forward * 12f;
                first.GetType().GetField("ReusableAt").SetValue(first, Time.time - 10f);
                object second = acquire.Invoke(cannon, null);
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(cannon.SpawnedStoneCount, Is.EqualTo(2));
                Assert.That(body.linearVelocity.z, Is.EqualTo(12f), "Do not teleport or stop a flying stone");
            }
            finally { Object.DestroyImmediate(obj); }
        }

        [Test]
        public void PoolNeverReclaimsHeldStonesAndPreservesThemWhenCannonIsRemoved()
        {
            var obj = new GameObject("Cannon pool test");
            var socket = new GameObject("Holder socket");
            var cannon = obj.AddComponent<StoneCannon>();
            Set(cannon, "stonePrefab", AssetDatabase.LoadAssetAtPath<GameObject>(StoneItemSetupPath).GetComponent<HeldItem>());
            typeof(StoneCannon).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cannon, null);
            var acquire = typeof(StoneCannon).GetMethod("AvailableStone", BindingFlags.Instance | BindingFlags.NonPublic);
            var stones = new List<HeldItem>();
            try
            {
                for (int n = 0; n < 4; n++)
                {
                    object entry = acquire.Invoke(cannon, null);
                    Assert.That(entry, Is.Not.Null);
                    var item = (HeldItem)entry.GetType().GetField("Item").GetValue(entry);
                    item.AttachTo(socket.transform);
                    stones.Add(item);
                }
                Assert.That(acquire.Invoke(cannon, null), Is.Null, "Do not take a stone out of a hand or grow the pool");
                Assert.That(cannon.SpawnedStoneCount, Is.EqualTo(4));
                Object.DestroyImmediate(obj);
                foreach (var item in stones) Assert.That(item != null && item.IsHeld, Is.True);
            }
            finally
            {
                if (obj != null) Object.DestroyImmediate(obj);
                Object.DestroyImmediate(socket);
            }
        }

        private const string StoneItemSetupPath = "Assets/Game/Prefabs/Item_Stone.prefab";

        [Test]
        public void MissingTargetFailsWithoutSpawningAStone()
        {
            var obj = new GameObject("Cannon without target");
            var cannon = obj.AddComponent<StoneCannon>();
            Assert.That(cannon.FireAt(null), Is.False);
            Assert.That(cannon.SpawnedStoneCount, Is.Zero);
            Object.DestroyImmediate(obj);
        }
    }
}
