using NUnit.Framework;
using UnityEngine;
using DarkFantasy.FranksConveyor;
namespace DarkFantasy.EditorTests
{
    public sealed class FranksConveyorTests
    {
        [Test]
        public void SkullThreadsKeepPullHorizontalAndDiagonalSpeedBounded()
        {
            Vector3 pull = DarkFantasy.Skeleton.SkeletonWorld.PlanarPull(new Vector3(1, 3, 1));
            Assert.That(pull.y, Is.Zero);
            Assert.That(pull.magnitude, Is.EqualTo(1).Within(.0001));
            Assert.That(pull.x, Is.EqualTo(pull.z));
            Assert.That(DarkFantasy.Skeleton.SkeletonWorld.PlanarPull(Vector3.up), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void ThreadReturnSelectsAnUnoccupiedStaticLanding()
        {
            var floor = new GameObject("Landing floor");
            var obstacle = new GameObject("Occupied landing");
            var center = new Vector3(170, 200, 170);
            var supportObject = new GameObject("Return support");
            try
            {
                floor.transform.position = center - Vector3.up * .2f;
                floor.AddComponent<BoxCollider>().size = new Vector3(3f, .4f, 2f);
                obstacle.transform.position = center + Vector3.up * .2f;
                obstacle.AddComponent<SphereCollider>().radius = .19f;
                supportObject.transform.position = center;
                var support = supportObject.AddComponent<DarkFantasy.Skeleton.ThreadReturnSupport>();
                var box = supportObject.GetComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(2f, 1f, 1f);
                foreach (float x in new[] { 0f, -.75f, .75f })
                {
                    var point = new GameObject("Landing").transform;
                    point.SetParent(supportObject.transform, false);
                    point.localPosition = Vector3.right * x;
                }
                Physics.SyncTransforms();

                Assert.That(support.TryLanding(out var landed), Is.True);
                Assert.That(landed.x, Is.LessThan(center.x - .4f), "The occupied center must not be used.");

                floor.AddComponent<Rigidbody>().isKinematic = true;
                Physics.SyncTransforms();
                Assert.That(support.TryLanding(out _), Is.False, "A moving platform is not a safe support.");
            }
            finally
            {
                Object.DestroyImmediate(supportObject);
                Object.DestroyImmediate(obstacle);
                Object.DestroyImmediate(floor);
            }
        }

        [Test]
        public void ThreadReturnSpreadsSameTickLandingsInsideSupport()
        {
            var floor = new GameObject("Return floor");
            var supportObject = new GameObject("Return support");
            try
            {
                var center = new Vector3(180, 200, 180);
                floor.transform.position = center - Vector3.up * .2f;
                floor.AddComponent<BoxCollider>().size = new Vector3(3f, .4f, 3f);
                supportObject.transform.position = center;
                var support = supportObject.AddComponent<DarkFantasy.Skeleton.ThreadReturnSupport>();
                var box = supportObject.GetComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = Vector3.one * 1.1f;
                var marker = new GameObject("One authored marker").transform;
                marker.SetParent(supportObject.transform, false);
                Physics.SyncTransforms();

                Assert.That(support.TryLanding(out var first), Is.True);
                Assert.That(support.TryLanding(out var second,
                    p => (p - first).sqrMagnitude < .4f * .4f), Is.True);
                Assert.That(Vector3.Distance(first, second), Is.GreaterThanOrEqualTo(.4f));
                Assert.That(DarkFantasy.Skeleton.ThreadReturnSupport.Contains(box, second), Is.True);

                box.size = Vector3.one * .5f;
                Assert.That(support.TryLanding(out _, p => (p - first).sqrMagnitude < .4f * .4f), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(supportObject);
                Object.DestroyImmediate(floor);
            }
        }

        [Test]
        public void FourDistinctReserveLandingsRemainAvailableWithTheWholeReserveCoveredByAnItem()
        {
            var root = new GameObject("Covered reserve fixture");
            try
            {
                var supportObject = new GameObject("Reserve");
                supportObject.transform.SetParent(root.transform);
                var centre = new Vector3(190, 200, 190);
                supportObject.transform.position = centre;
                var support = supportObject.AddComponent<DarkFantasy.Skeleton.ThreadReturnSupport>();
                var box = supportObject.GetComponent<BoxCollider>();
                box.size = new Vector3(2, 1, 2);
                box.isTrigger = true;
                var marker = new GameObject("Landing").transform;
                marker.SetParent(support.transform, false);

                BoxCollider Surface(string name, float y, float height)
                {
                    var surface = new GameObject(name);
                    surface.transform.SetParent(root.transform);
                    surface.transform.position = centre + Vector3.up * y;
                    var collider = surface.AddComponent<BoxCollider>();
                    collider.size = new Vector3(3, height, 3);
                    return collider;
                }

                Surface("Stationary floor", -.2f, .4f);
                var blocker = Surface("Moveable crate", .18f, .22f);
                var item = blocker.gameObject.AddComponent<DarkFantasy.Items.HeldItem>();
                Physics.SyncTransforms();
                Assert.That(support.TryLanding(out _), Is.False);
                var landings = new System.Collections.Generic.List<Vector3>();
                for (int i = 0; i < 4; i++)
                {
                    Assert.That(support.TryReserveLanding(p => landings.Exists(other => (p - other).sqrMagnitude < .16f),
                        out var position, out var overlaps), Is.True);
                    Assert.That(overlaps, Does.Contain(blocker));
                    Assert.That(DarkFantasy.Skeleton.ThreadReturnSupport.Contains(box, position), Is.True);
                    landings.Add(position);
                }
                Object.DestroyImmediate(item);
                Assert.That(support.TryReserveLanding(null, out _, out _), Is.False, "Permanent obstructions must never be ignored.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ThreadReturnVolumeFollowsSceneTransformAndBoxSize()
        {
            var zone = new GameObject("Edited return volume");
            try
            {
                zone.transform.SetPositionAndRotation(new Vector3(8, 3, 1), Quaternion.Euler(0, 45, 0));
                zone.transform.localScale = new Vector3(2, 1, .5f);
                var box = zone.AddComponent<BoxCollider>();
                box.center = Vector3.right;
                box.size = new Vector3(4, 2, 2);
                Assert.That(DarkFantasy.Skeleton.ThreadReturnSupport.Contains(box, zone.transform.TransformPoint(new Vector3(2.8f, 0, .9f))), Is.True);
                Assert.That(DarkFantasy.Skeleton.ThreadReturnSupport.Contains(box, zone.transform.TransformPoint(new Vector3(2f, 0, 1.1f))), Is.False);
            }
            finally { Object.DestroyImmediate(zone); }
        }

        [Test]
        public void FarmDoorUsesTheSameReachForAimAndUse()
        {
            var root = new GameObject("Interaction range test");
            var player = new GameObject("Player");
            player.transform.SetParent(root.transform);
            var actor = player.AddComponent<ConveyorPlayerInteraction>();
            var body = player.AddComponent<BoxCollider>();
            body.center = new Vector3(0, 1.2f, .5f);
            body.size = new Vector3(.4f, .4f, .2f);
            var door = new GameObject("Door");
            door.transform.SetParent(root.transform);
            var panel = door.AddComponent<BoxCollider>();
            panel.size = new Vector3(1, 2, .4f);
            var hinge = door.AddComponent<DoorInteract>();
            var control = door.AddComponent<ConveyorInteraction>();
            control.Configure(FarmAction.Door, "Door", null);
            var aim = new Ray(new Vector3(0, 1.2f, 0), Vector3.forward);
            try
            {
                door.transform.position = new Vector3(0, 1.2f, actor.Reach + .10f);
                Physics.SyncTransforms();
                Assert.AreSame(control, actor.PickTarget(aim), "Ignore the actor's own collider and use the near face inside reach.");
                actor.PickTarget(aim).Use(actor);
                Assert.AreEqual("закрыть дверь", hinge.Label);

                door.transform.position += Vector3.forward * .2f;
                Physics.SyncTransforms();
                Assert.IsNull(actor.PickTarget(aim));
                control.Use(actor);
                Assert.AreEqual("закрыть дверь", hinge.Label, "Outside reach must reject direct use too.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void StoryLockAndObstructionPreventBothDoorFocusAndUse()
        {
            var root = new GameObject("Interaction visibility test");
            var player = new GameObject("Player");
            player.transform.SetParent(root.transform);
            var actor = player.AddComponent<ConveyorPlayerInteraction>();
            var door = new GameObject("Door");
            door.transform.SetParent(root.transform);
            door.transform.position = new Vector3(0, 1.2f, 2.16f);
            door.AddComponent<BoxCollider>().size = new Vector3(1, 2, .25f);
            var hinge = door.AddComponent<DoorInteract>();
            var control = door.AddComponent<ConveyorInteraction>();
            control.Configure(FarmAction.Door, "Door", null);
            var wall = new GameObject("Low wall");
            wall.transform.position = new Vector3(0, .75f, 1.05f);
            wall.AddComponent<BoxCollider>().size = new Vector3(1, 1.5f, .3f);
            var aim = new Ray(new Vector3(0, 1.8f, 0), Vector3.forward);
            try
            {
                Physics.SyncTransforms();
                Assert.IsNull(actor.PickTarget(aim), "The camera can see over the wall, but the action path is blocked.");
                control.Use(actor);
                Assert.AreEqual("открыть дверь", hinge.Label);
                wall.SetActive(false);
                Physics.SyncTransforms();
                Assert.AreSame(control, actor.PickTarget(aim));
                hinge.Configure(100, controlledByStory: true);
                Assert.IsNull(actor.PickTarget(aim));
                control.Use(actor);
                Assert.AreEqual("открыть дверь", hinge.Label);
            }
            finally { Object.DestroyImmediate(wall); Object.DestroyImmediate(root); }
        }

        [TestCase(0,0,0,0,0,true,true)]
        [TestCase(0,0,1,0,0,true,false)]
        [TestCase(1,2,1,2,1,true,false)]
        [TestCase(1,2,1,2,2,false,false)]
        [TestCase(4,4,4,3,4,true,false)]
        public void ManifestRequiresSpeciesDestinationAndDock(int expected,int expectedPen,int species,int pen,int dock,bool stopped,bool result)
        {Assert.AreEqual(result,ConveyorSorting.ValidManifest(expected,expectedPen,species,pen,dock,stopped));}
        [Test] public void LiftExcludesOutsidePassengers()
        {
            var size=new Vector3(2.4f,2.8f,2.4f);
            Assert.IsTrue(RuneFreightLift.ContainsPassenger(new Vector3(0,.1f,0),size));
            Assert.IsFalse(RuneFreightLift.ContainsPassenger(new Vector3(3,.1f,0),size));
            Assert.IsFalse(RuneFreightLift.ContainsPassenger(new Vector3(0,-2,0),size));
            Assert.IsFalse(RuneFreightLift.ContainsPassenger(new Vector3(0,8,0),size));
        }
        [Test] public void LiftCompletesBothTripsAndRestoresLandingDoors()
        {
            var root=new GameObject("Lift test");
            try
            {
                var cabin=new GameObject("Cabin");cabin.transform.SetParent(root.transform);
                var upper=new GameObject("Upper gate");upper.transform.SetParent(root.transform);
                var lower=new GameObject("Lower gate");lower.transform.SetParent(root.transform);
                var door=new GameObject("Cabin gate");door.transform.SetParent(root.transform);
                var lift=root.AddComponent<RuneFreightLift>();lift.Configure(cabin.transform,Vector3.zero,Vector3.down*26,upper,lower,door);
                Assert.IsFalse(upper.activeSelf);Assert.IsTrue(lower.activeSelf);
                Assert.IsTrue(lift.Request(false));Assert.IsFalse(lift.Request(true));
                Assert.IsTrue(upper.activeSelf);Assert.IsTrue(lower.activeSelf);
                for(int i=0;i<400;i++)lift.Tick(.02f);
                Assert.IsFalse(lift.IsMoving);Assert.AreEqual(-26,cabin.transform.position.y,.001f);Assert.IsFalse(lower.activeSelf);
                Assert.IsTrue(lift.Request(true));for(int i=0;i<400;i++)lift.Tick(.02f);
                Assert.IsTrue(lift.AtUpper);Assert.IsFalse(upper.activeSelf);Assert.IsFalse(door.activeSelf);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test] public void LiftTransportsPassengerWithoutTakingController()
        {
            var root=new GameObject("Passenger lift");var actor=new GameObject("Passenger");
            try
            {
                var cabin=new GameObject("Room");cabin.transform.SetParent(root.transform);
                var cc=actor.AddComponent<CharacterController>();actor.transform.position=Vector3.up*.1f;
                var lift=root.AddComponent<RuneFreightLift>();lift.Configure(cabin.transform,Vector3.zero,Vector3.down*26,null,null,null);
                Assert.IsTrue(lift.Request(false));Assert.IsTrue(cc.enabled);
                lift.Tick(.2f);
                cc.Move(new Vector3(.7f,0,.35f));
                Assert.That(actor.transform.position.x,Is.EqualTo(.7f).Within(.001f));
                actor.transform.rotation=Quaternion.Euler(0,65,0);
                for(int i=0;i<400;i++)lift.Tick(.02f);
                Assert.AreEqual(-25.9f,actor.transform.position.y,.002f);Assert.IsTrue(cc.enabled);
                Assert.That(actor.transform.position.z,Is.EqualTo(.35f).Within(.001f));
                Assert.That(actor.transform.eulerAngles.y,Is.EqualTo(65f).Within(.001f));
                Assert.IsTrue(lift.Request(true));lift.Tick(.1f);lift.CancelTrip();Assert.IsTrue(cc.enabled);Assert.IsFalse(lift.IsMoving);Object.DestroyImmediate(root);
            }
            finally{if(root!=null)Object.DestroyImmediate(root);Object.DestroyImmediate(actor);}
        }
        [Test] public void FailedManifestRetainsAnimalAndSuccessfulBatchStopsAtFive()
        {
            var root=new GameObject("Sorting test");
            try
            {
                var platform=new GameObject("Platform").transform;platform.SetParent(root.transform);
                var dock=new GameObject("Dock").transform;dock.SetParent(root.transform);
                var entries=new ConveyorAnimal[8];for(int i=0;i<8;i++)entries[i]=new ConveyorAnimal{name="Animal "+i,features="test",pen=0};
                var sorting=root.AddComponent<ConveyorSorting>();sorting.Configure(entries,platform,new[]{dock},new[]{dock},null);sorting.StartBatch();
                Assert.IsNull(sorting.TakeCurrent());
                Assert.IsTrue(sorting.Active, "A missing visual must leave the current cargo available.");
                sorting.Species(1);Assert.IsFalse(sorting.Submit());Assert.AreEqual(0,sorting.Index);Assert.IsTrue(sorting.Active);sorting.Species(-1);
                for(int i=0;i<5;i++){for(int j=0;j<i;j++)sorting.Species(1);Assert.IsTrue(sorting.Submit());}
                Assert.IsFalse(sorting.Active);Assert.AreEqual(5,sorting.Index);
                sorting.StartBatch(5,8);Assert.IsTrue(sorting.Active);Assert.AreEqual(5,sorting.Index);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test] public void NoiseRequiresSustainedThreshold()
        {
            Assert.IsFalse(ConveyorLevel.NoiseExceeded(.1f,.15f,1,.65f));
            Assert.IsFalse(ConveyorLevel.NoiseExceeded(.8f,.15f,.1f,.65f));
            Assert.IsTrue(ConveyorLevel.NoiseExceeded(.8f,.15f,.7f,.65f));
        }
    }
}
