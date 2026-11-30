using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using DarkFantasy.FranksConveyor;

namespace DarkFantasy.EditorTests
{
    public sealed class RuneFreightLiftCargoTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private RuneFreightLift lift;
        private Transform cabin;
        private GameObject Create(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        [SetUp] public void Setup()
        {
            lift = Create("Cargo test lift").AddComponent<RuneFreightLift>();
            cabin = Create("Room").transform;
            var floor = Create("Cabin floor"); floor.transform.SetParent(cabin, false);
            floor.transform.localPosition = Vector3.down * .15f;
            floor.AddComponent<BoxCollider>().size = new Vector3(5.8f,.3f,6);
            lift.Configure(cabin, Vector3.zero, Vector3.down*26, null, null, null);
        }
        [TearDown] public void Cleanup()
        {
            // Restore cargo physics before destroying the test objects.
            if(lift != null) lift.CancelTrip();
            foreach(var go in objects) if(go != null) Object.DestroyImmediate(go);
            objects.Clear();
        }
        private CharacterController Actor(Vector3 position, bool enabled = true)
        {
            var cc=Create("Passenger").AddComponent<CharacterController>();
            cc.transform.position=position;cc.enabled=enabled;return cc;
        }
        private Rigidbody Cargo(Vector3 position, bool kinematic)
        {
            var body=Create("Sheep cargo proxy").AddComponent<Rigidbody>();
            body.transform.position=position;body.isKinematic=kinematic;body.useGravity=false;return body;
        }
        private void Finish(){for(int i=0;i<300;i++)lift.Tick(.02f);}

        private CharacterController WatcherAt(Vector3 position)
        {
            var controller = Actor(position);
            controller.height = 1.7f;
            controller.radius = .36f;
            controller.center = Vector3.up * .83f;
            controller.skinWidth = .02f;
            return controller;
        }

        private bool StandingOnDeck(CharacterController controller)
            => (bool)typeof(RuneFreightLift).GetMethod("IsStandingOnDeck", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(lift, new object[] { controller });

        [Test]
        public void DeckSupportFollowsTheActualFloorThroughBothDirectionsAndClearsOnJump()
        {
            var upper = new Vector3(345f, 120f, 269f);
            var lower = upper + Vector3.down * 18f;
            cabin.position = upper;
            var floor = cabin.Find("Cabin floor").GetComponent<BoxCollider>();
            floor.transform.localPosition += Vector3.up * .25f;
            lift.Configure(cabin, upper, lower, null, null, null);
            var passenger = WatcherAt(upper + new Vector3(.7f, .29f, .4f));
            Physics.SyncTransforms();

            Assert.That(StandingOnDeck(passenger), Is.True, "Standing at the upper stop.");
            Assert.That(lift.Request(false), Is.True);
            lift.Tick(.1f);
            Assert.That(StandingOnDeck(passenger), Is.True, "Standing while descending.");
            lift.Tick(10f);
            Assert.That(StandingOnDeck(passenger), Is.True, "Standing at the lower stop.");
            Assert.That(lift.Request(true), Is.True);
            lift.Tick(.1f);
            Assert.That(StandingOnDeck(passenger), Is.True, "Standing while ascending.");
            Assert.That(passenger.transform.position.y - floor.bounds.max.y, Is.EqualTo(.04f).Within(.001f));

            passenger.Move(Vector3.up * .2f);
            Assert.That(passenger.transform.position.y - floor.bounds.max.y, Is.GreaterThan(.15f));
            Assert.That(lift.ContainsPlayer(passenger.transform.position), Is.True);
            Assert.That(StandingOnDeck(passenger), Is.False, "A jumping passenger is inside the cabin and clear of its floor.");
        }

        [Test]
        public void DeckSupportUsesTheCircularMeshAndRejectsAnotherSurfaceInsideItsBounds()
        {
            var upper = new Vector3(345f, 120f, 269f);
            cabin.position = upper;
            var floor = cabin.Find("Cabin floor");
            floor.localPosition = Vector3.zero;
            Object.DestroyImmediate(floor.GetComponent<BoxCollider>());
            var mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Game/Art/StoneLiftManual/PassengerDisk56.asset");
            Assert.That(mesh, Is.Not.Null);
            floor.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
            lift.Configure(cabin, upper, upper + Vector3.down * 18f, null, null, null);

            var passenger = WatcherAt(upper + new Vector3(.7f, .04f, .4f));
            Physics.SyncTransforms();
            Assert.That(StandingOnDeck(passenger), Is.True);

            var step = Create("Stationary support overlapping the deck").AddComponent<BoxCollider>();
            step.size = new Vector3(.3f, .02f, .3f);
            step.transform.position = upper + new Vector3(.7f, .005f, .4f);
            passenger.transform.position += Vector3.up * .01f;
            Physics.SyncTransforms();
            Assert.That(StandingOnDeck(passenger), Is.False, "The higher surface supports the capsule.");

            step.transform.position = upper + new Vector3(2.2f, .005f, 2.2f);
            passenger.transform.position = upper + new Vector3(2.2f, .05f, 2.2f);
            Physics.SyncTransforms();
            Assert.That(lift.ContainsPlayer(passenger.transform.position), Is.True);
            Assert.That(StandingOnDeck(passenger), Is.False, "The landing is inside the mesh bounds and outside the deck.");
            passenger.Move(Vector3.down * .12f);
            Assert.That(passenger.isGrounded, Is.True);
            float landingHeight = passenger.transform.position.y;
            Assert.That(lift.Request(false), Is.True);
            Finish();
            Assert.That(passenger.transform.position.y, Is.EqualTo(landingHeight).Within(.001f),
                "A grounded player on the fixed walkway stays at the landing when the lift departs.");
        }

        [Test] public void InteriorEdgesTravelButRoofAndOutsideStay()
        {
            var left=Actor(new Vector3(-2.5f,.1f,0));var rear=Actor(new Vector3(0,.1f,2.5f));
            var roof=Actor(new Vector3(0,3.85f,0));var outside=Actor(new Vector3(3.2f,.1f,0));
            Assert.IsTrue(lift.Request(false));Finish();
            Assert.AreEqual(-25.9f,left.transform.position.y,.001f);
            Assert.AreEqual(-25.9f,rear.transform.position.y,.001f);
            Assert.AreEqual(3.85f,roof.transform.position.y,.001f);
            Assert.AreEqual(.1f,outside.transform.position.y,.001f);
            Assert.IsTrue(lift.Request(true));Finish();
            Assert.AreEqual(.1f,left.transform.position.y,.001f);
            Assert.AreEqual(.1f,rear.transform.position.y,.001f);
        }
        [Test] public void LooseKinematicCargoMakesRoundTripAndRetainsState()
        {
            var sheep=Cargo(new Vector3(1,.6f,1),true);var original=sheep.transform.position;
            lift.Request(false);Finish();Assert.AreEqual(original.y-26,sheep.transform.position.y,.001f);
            Assert.IsTrue(sheep.isKinematic);Assert.IsFalse(sheep.useGravity);
            lift.Request(true);Finish();Assert.Less(Vector3.Distance(original,sheep.transform.position),.001f);
        }
        [TestCase(false)] [TestCase(true)] public void DynamicVelocityRestoredOnCompleteOrCancel(bool cancel)
        {
            var body=Cargo(Vector3.up*.6f,false);
            var velocity=new Vector3(.3f,.2f,-.1f);var angular=new Vector3(.1f,.4f,.2f);
            body.linearVelocity=velocity;body.angularVelocity=angular;
            lift.Request(false);Assert.IsTrue(body.isKinematic);lift.Tick(.2f);
            if(cancel)lift.CancelTrip();else Finish();
            Assert.IsFalse(body.isKinematic);
            Assert.Less(Vector3.Distance(velocity,body.linearVelocity),.0001f);
            Assert.Less(Vector3.Distance(angular,body.angularVelocity),.0001f);
        }
        [Test] public void CarriedCargoMovesOnceAndKeepsParentAndLocalPose()
        {
            var cc=Actor(Vector3.up*.1f);var sheep=Cargo(Vector3.zero,true);
            sheep.transform.SetParent(cc.transform,false);sheep.transform.localPosition=new Vector3(0,1,3.1f);
            var local=sheep.transform.localPosition;
            lift.Request(false);Finish();
            Assert.AreSame(cc.transform,sheep.transform.parent);
            Assert.Less(Vector3.Distance(local,sheep.transform.localPosition),.0001f);
            Assert.AreEqual(-24.9f,sheep.transform.position.y,.001f);
        }
        [Test] public void DisablePreservesOriginallyDisabledControllerAndRestoresDynamicCargo()
        {
            var cc=Actor(Vector3.up*.1f,false);var body=Cargo(Vector3.up*.5f,false);
            body.linearVelocity=Vector3.right;
            Assert.IsTrue(lift.Request(false));lift.Tick(.1f);
            Assert.IsTrue(body.isKinematic, "Cargo must be frozen before disable cleanup is tested.");
            Assert.IsFalse(cc.enabled, "The lift must not take ownership of disabled controllers.");
            lift.enabled=false;
            // This component intentionally does not ExecuteAlways: EditMode does not dispatch
            // its runtime lifecycle. Exercise the actual OnDisable entry point explicitly.
            typeof(RuneFreightLift).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(lift, null);
            Assert.IsFalse(cc.enabled, "Originally disabled controller must stay disabled.");
            Assert.IsFalse(body.isKinematic, "Disable must restore dynamic cargo.");
            Assert.AreEqual(Vector3.right,body.linearVelocity);
            Assert.IsFalse(lift.IsMoving);Assert.IsTrue(lift.AtUpper);
        }
        [Test] public void ExternallyRelocatedPassengerIsNotPulledBackByLift()
        {
            var passenger = Actor(Vector3.up * .1f);
            Assert.IsTrue(lift.Request(false));
            lift.Tick(.1f);
            var checkpoint = new Vector3(16, 3, 4);
            passenger.transform.position = checkpoint;
            Finish();
            Assert.That(passenger.transform.position, Is.EqualTo(checkpoint));
            Assert.That(passenger.enabled, Is.True);
        }
        [Test] public void OutsideLooseCargoDoesNotBoard()
        {
            var body=Cargo(new Vector3(3.2f,.6f,0),false);
            lift.Request(false);Assert.IsFalse(body.isKinematic);Finish();
            Assert.AreEqual(.6f,body.transform.position.y,.001f);
        }
    }
}
