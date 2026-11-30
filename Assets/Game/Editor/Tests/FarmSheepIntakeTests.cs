using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmSheepIntakeTests
    {
        [Test]
        public void FrankRequiresBothPlayersAndNeverFallsBackToSolo()
        {
            var graph = DialogueGraph.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Data/FarmFrankIntake.json").text);
            Assert.AreEqual(DialogueMode.Group, graph.Mode);
            var first = new PlayerPresence { ClientId = 0, HasBody = true, Alive = true, Distance = 2f };
            var other = new PlayerPresence { ClientId = 1, HasBody = true, Alive = true, Distance = 8f };
            Assert.AreEqual(StartRefusal.NeedTeam, GroupStartCheck.Evaluate(graph.Mode,false,0,new[]{first},6,null,false).Refusal);
            Assert.AreEqual(StartRefusal.TeamIncomplete, GroupStartCheck.Evaluate(graph.Mode,false,0,new[]{first,other},6,null,false).Refusal);
            other.Distance = 6f;
            Assert.IsTrue(GroupStartCheck.Evaluate(graph.Mode,false,0,new[]{first,other},6,null,false).Allowed);
        }

        [Test]
        public void InspectionGripStaysOnTheSameEarWhenTheHeadTurns()
        {
            var sheep = new GameObject("test sheep");
            try
            {
                var head = new GameObject("head").transform;
                head.SetParent(sheep.transform, false);
                head.localPosition = new Vector3(0f, .8f, .3f);
                var actor = sheep.AddComponent<FarmSheepActor>();
                actor.Configure(head, null, null, null, null);
                var shoulder = new Vector3(.3f, 1f, 1f);
                var original = actor.InspectionGrip(shoulder);
                var ear = head.InverseTransformPoint(original);
                Assert.Greater(ear.x, 0f);

                head.localRotation = Quaternion.Euler(15f, -42f, 0f);

                var turned = actor.InspectionGrip(shoulder);
                Assert.Greater(Vector3.Distance(turned, original), .05f);
                Assert.Less(Vector3.Distance(head.InverseTransformPoint(turned), ear), .001f);
            }
            finally { Object.DestroyImmediate(sheep); }
        }

        [Test]
        public void SlackDoesNotReelSheepInEveryTimePlayerTurns()
        {
            Assert.IsFalse(FarmSheepActor.ShouldFollow(1.7f,1.55f,.28f,false));
            Assert.IsTrue(FarmSheepActor.ShouldFollow(1.9f,1.55f,.28f,false));
            Assert.IsTrue(FarmSheepActor.ShouldFollow(1.7f,1.55f,.28f,true));
            Assert.IsFalse(FarmSheepActor.ShouldFollow(1.54f,1.55f,.28f,true));
        }

        [Test]
        public void CageInterlockUsesItsOpeningAndLiftUsesServerTime()
        {
            var cage = new GameObject("cage");
            try
            {
                cage.transform.rotation = Quaternion.Euler(0,85,0);
                Assert.IsTrue(FarmSheepRound.CageHasOccupant(cage.transform,cage.transform.TransformPoint(0,0,-1)));
                Assert.IsFalse(FarmSheepRound.CanUseCageFromOutside(cage.transform,cage.transform.TransformPoint(0,0,-1)));
                Assert.IsTrue(FarmSheepRound.CanUseCageFromOutside(cage.transform,cage.transform.TransformPoint(0,0,.7f)));
                Assert.IsFalse(FarmSheepRound.CageHasOccupant(cage.transform,cage.transform.TransformPoint(0,0,.7f)));
                Assert.AreEqual(.5f,FarmLiftNetwork.TripProgress(103,100,6));
                Assert.AreEqual(1f,FarmLiftNetwork.TripProgress(109,100,6));
            }
            finally { Object.DestroyImmediate(cage); }
        }

        [Test]
        public void CageProtectsTheWholeBodyAtTheThresholdAndCanReopenForSomeoneInside()
        {
            var cage = new GameObject("cage");
            try
            {
                cage.transform.SetPositionAndRotation(new Vector3(5f, 2f, -8f), Quaternion.Euler(0f, 90f, 0f));
                Bounds BodyAt(float z) => new Bounds(cage.transform.TransformPoint(0f, .9f, z), new Vector3(.72f, 1.8f, .72f));
                Assert.That(FarmSheepRound.CageOverlapsPlayer(cage.transform, BodyAt(-.43f), includeDoorway: false), Is.True);
                Assert.That(FarmSheepRound.CageOverlapsPlayer(cage.transform, BodyAt(.66f), includeDoorway: true), Is.True);
                Assert.That(FarmSheepRound.CageOverlapsPlayer(cage.transform, BodyAt(.66f), includeDoorway: false), Is.False);
                Assert.That(FarmSheepRound.CageOverlapsPlayer(cage.transform, BodyAt(.88f), includeDoorway: true), Is.False);
            }
            finally { Object.DestroyImmediate(cage); }
        }

        [Test]
        public void LeashedSheepClearsAnOverlappingGateTipWithoutCrossingItsLeaf()
        {
            var setup = new GameObject("gate tip repro");
            try
            {
                var ground = new GameObject("ground").AddComponent<BoxCollider>();
                ground.transform.SetParent(setup.transform);
                ground.center = Vector3.down * .5f;
                ground.size = new Vector3(20f, 1f, 20f);

                var leaf = new GameObject("right gate leaf").AddComponent<BoxCollider>();
                leaf.transform.SetParent(setup.transform);
                leaf.center = new Vector3(0f, .64f, .7725f);
                leaf.size = new Vector3(.15f, 1.28f, 1.545f);

                var sheep = new GameObject("sheep").AddComponent<FarmSheepActor>();
                sheep.transform.SetParent(setup.transform);
                sheep.transform.position = new Vector3(-.01f, .025f, -.26f);
                sheep.transform.rotation = Quaternion.LookRotation(new Vector3(-2f, 0f, .8f));
                var leader = new GameObject("leader").transform;
                leader.SetParent(setup.transform);
                leader.position = new Vector3(-2.05f, .025f, .55f);
                Physics.SyncTransforms();

                for (int i = 0; i < 180; i++)
                    sheep.Follow(leader, ground, 1f / 60f);

                Assert.That(sheep.transform.position.x, Is.LessThan(-.45f));
                Assert.That(Vector3.Distance(sheep.transform.position, leader.position), Is.LessThan(1.57f));
            }
            finally { Object.DestroyImmediate(setup); }
        }

        [Test]
        public void SheepStopsWhenRopeIsSlackAndHealthyDeliveryUsesPenVolume()
        {
            Assert.IsFalse(FarmSheepActor.HasTension(1.15f,1.15f));
            Assert.IsTrue(FarmSheepActor.HasTension(1.16f,1.15f));
            var root = new GameObject("test pen");
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(-20,-6,80),Quaternion.Euler(0,90,0));
                var box = root.AddComponent<BoxCollider>(); box.center = Vector3.up; box.size = new Vector3(2,2,4);
                Assert.IsTrue(FarmSheepRound.InsidePen(box,root.transform.TransformPoint(new Vector3(.9f,.3f,1.9f))));
                Assert.IsFalse(FarmSheepRound.InsidePen(box,root.transform.TransformPoint(new Vector3(.9f,.3f,2.1f))));
                Assert.IsFalse(FarmSheepRound.InsidePen(box,root.transform.TransformPoint(new Vector3(.9f,-.2f,1.9f))));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
