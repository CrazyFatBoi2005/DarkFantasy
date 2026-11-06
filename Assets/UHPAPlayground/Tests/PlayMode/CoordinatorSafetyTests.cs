#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UHPA.Body;
using UHPA.Transitions;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    public sealed class CoordinatorSafetyTests
    {
        private static LabRigFixture Fixture => UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(
            "Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset").Fixtures[0];

        [Test]
        public void RejectedInitializeCannotReplaceTheRunningFrozenPolicy()
        {
            var actor = Object.Instantiate(Fixture.Prefab);
            var limits = ScriptableObject.CreateInstance<UHPA.Diagnostics.RigQualityLimits>();
            try
            {
                var serialized = new UnityEditor.SerializedObject(limits);
                serialized.FindProperty("relativeContactError").floatValue = .006f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                var initial = new BodyState(LimbAvailability.All, HandMask.None, 0);
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial, limits);
                string signature = coordinator.Quality.Signature;
                Assert.Throws<System.InvalidOperationException>(() => coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial));
                Assert.That(coordinator.Quality.Signature, Is.EqualTo(signature));
                Assert.That(coordinator.Quality.RelativeContactError, Is.EqualTo(.006f));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(limits); }
        }
        [UnityTest]
        public IEnumerator ReinitializationClearsThePreviousFailedRun()
        {
            var floor = new GameObject("Owned failed-run reset floor");
            floor.transform.position = new Vector3(50, -.5f, 0);
            floor.AddComponent<BoxCollider>().size = new Vector3(20, 1, 20);
            var actor = Object.Instantiate(Fixture.Prefab, new Vector3(50, .01f, 0), Quaternion.identity);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.SpaceClear = false;
                var initial = new BodyState(LimbAvailability.All, HandMask.None, 0);
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial);
                coordinator.Damage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
                for (int i = 0; i < Mathf.CeilToInt(6 / Time.fixedDeltaTime) && coordinator.Mode != TransitionMode.SafePose; i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(coordinator.LastFailure, Is.Not.Empty);
                coordinator.enabled = false;
                yield return null;
                coordinator.SpaceClear = true;
                coordinator.enabled = true;
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial);
                Assert.That(coordinator.LastFailure, Is.Null.Or.Empty);
                Assert.That(coordinator.ContactError, Is.Zero);
                Assert.That(coordinator.DesiredVelocity, Is.EqualTo(Vector3.zero));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(floor); }
        }
        [UnityTest]
        public IEnumerator DisablingCoordinatorRemovesOnlyItsCreatedControllers()
        {
            var actor = Object.Instantiate(Fixture.Prefab);
            try
            {
                Assert.That(actor.GetComponent<CharacterController>(), Is.Null);
                Assert.That(actor.GetComponent<LabCharacterMotor>(), Is.Null);
                Assert.That(actor.GetComponent<LabHandInventory>(), Is.Null);
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile,
                    new BodyState(LimbAvailability.All, HandMask.None, 0));
                coordinator.enabled = false;
                yield return null;
                Assert.That(actor.GetComponent<LabCharacterMotor>(), Is.Null, "Stop leaked the lab-created motor.");
                Assert.That(actor.GetComponent<CharacterController>(), Is.Null, "Stop leaked the lab-created capsule.");
                Assert.That(actor.GetComponent<LabHandInventory>(), Is.Null, "Stop leaked the lab-created inventory.");
                Assert.That(coordinator.ActiveWriterCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [UnityTest]
        public IEnumerator ReinitializationWaitsForOwnedHelperRemoval()
        {
            var actor = Object.Instantiate(Fixture.Prefab);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                var initial = new BodyState(LimbAvailability.All, HandMask.None, 0);
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial);
                coordinator.enabled = false;
                coordinator.enabled = true;
                Assert.Throws<System.InvalidOperationException>(() => coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial));
                yield return null;
                Assert.DoesNotThrow(() => coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile, initial));
                Assert.That(coordinator.ActiveWriterCount, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test]
        public void DestroyedProxyCannotLeaveTheGlobalClockLeased()
        {
            float before = Time.fixedDeltaTime;
            var actor = Object.Instantiate(Fixture.Prefab);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile,
                    new BodyState(LimbAvailability.All, HandMask.None, 0));
                Object.DestroyImmediate(coordinator.Physical.Bodies[0].transform.parent.gameObject);
                coordinator.enabled = false;
                Assert.That(Time.fixedDeltaTime, Is.EqualTo(before));
                Assert.That(coordinator.Owner, Is.EqualTo(LabRootOwner.None));
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.DestroyImmediate(actor); Time.fixedDeltaTime = before; }
        }
        [Test]
        public void UnsupportedInitialStateCannotAcquireController()
        {
            var actor = Object.Instantiate(Fixture.Prefab);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                Assert.Throws<System.InvalidOperationException>(() => coordinator.Initialize(actor.transform.Find("Visual"),
                    Fixture.Profile, new BodyState(LimbAvailability.None, HandMask.None, 1)));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void DisablingCoordinatorRestoresBorrowedComponents()
        {
            var actor = Object.Instantiate(Fixture.Prefab);
            try
            {
                var capsule = actor.AddComponent<CharacterController>();
                capsule.height = 1.7f;
                capsule.radius = .22f;
                capsule.minMoveDistance = .003f;
                capsule.enabled = false;
                var motor = actor.AddComponent<LabCharacterMotor>();
                motor.enabled = false;
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile,
                    new BodyState(LimbAvailability.All, HandMask.None, 0));
                coordinator.Damage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
                coordinator.enabled = false;
                Assert.That(capsule.enabled, Is.False);
                Assert.That(motor.enabled, Is.False);
                Assert.That(capsule.height, Is.EqualTo(1.7f));
                Assert.That(capsule.radius, Is.EqualTo(.22f));
                Assert.That(capsule.minMoveDistance, Is.EqualTo(.003f));
                Assert.That(coordinator.Physical.WritingPhysicsPose, Is.False);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [UnityTest]
        public IEnumerator NewDamageDuringRecoveryReturnsToASinglePhysicsOwner()
        {
            var floor = new GameObject("Owned interrupted recovery floor");
            floor.transform.position = new Vector3(50, -.5f, 0);
            floor.AddComponent<BoxCollider>().size = new Vector3(20, 1, 20);
            var actor = Object.Instantiate(Fixture.Prefab, new Vector3(50, .01f, 0), Quaternion.identity);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile,
                    new BodyState(LimbAvailability.All, HandMask.None, 0));
                coordinator.Damage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
                for (int i = 0; i < Mathf.CeilToInt(6 / Time.fixedDeltaTime) && coordinator.Owner != LabRootOwner.Recovery; i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(coordinator.Owner, Is.EqualTo(LabRootOwner.Recovery));
                coordinator.Damage(new DamageEvent(2, 2, LimbAvailability.RightArm));
                Assert.That(coordinator.State.Revision, Is.EqualTo(2));
                Assert.That(coordinator.Owner, Is.EqualTo(LabRootOwner.Physics));
                Assert.That(actor.GetComponent<CharacterController>().enabled, Is.False);
                Assert.That(coordinator.ActiveWriterCount, Is.EqualTo(1));
                for (int i = 0; i < Mathf.CeilToInt(6 / Time.fixedDeltaTime) && coordinator.Mode != TransitionMode.Crawling; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(coordinator.ActiveWriterCount, Is.EqualTo(1));
                }
                Assert.That(coordinator.Mode, Is.EqualTo(TransitionMode.Crawling), coordinator.LastFailure);
                Assert.That((coordinator.State.Available & (LimbAvailability.LeftLeg | LimbAvailability.RightArm)), Is.EqualTo(LimbAvailability.None));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(floor); }
        }
        [UnityTest]
        public IEnumerator BlockedRecoveryKeepsTheStandingCapsuleDisabled()
        {
            var floor = new GameObject("Owned blocked recovery floor");
            floor.transform.position = new Vector3(50, -.5f, 0);
            floor.AddComponent<BoxCollider>().size = new Vector3(20, 1, 20);
            var actor = Object.Instantiate(Fixture.Prefab, new Vector3(50, .01f, 0), Quaternion.identity);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.SpaceClear = false;
                coordinator.Initialize(actor.transform.Find("Visual"), Fixture.Profile,
                    new BodyState(LimbAvailability.All, HandMask.None, 0));
                coordinator.Damage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
                for (int i = 0; i < Mathf.CeilToInt(6 / Time.fixedDeltaTime) && coordinator.Mode != TransitionMode.SafePose; i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(coordinator.Mode, Is.EqualTo(TransitionMode.SafePose));
                Assert.That(actor.GetComponent<CharacterController>().enabled, Is.False);
                Assert.That(coordinator.Owner, Is.EqualTo(LabRootOwner.Physics));
                Assert.That(coordinator.LastFailure, Is.Not.Empty);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(floor); }
        }
    }
}
#endif
