using System.Reflection;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Skeleton;
using NUnit.Framework;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmPartyCheckpointTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void AJoiningParticipantRestoresAtTheirAssignedLowerSlot(bool recordBeforeEnrollment)
        {
            var host = new GameObject("Host");
            var guest = new GameObject("Late guest");
            try
            {
                var party = new FarmPartyCheckpoint<string>();
                var slot = new Pose(new Vector3(.25f, -23.9f, 93.96f), Quaternion.Euler(0, 30, 0));
                party.Register(host.transform);
                party.Capture(FarmCheckpoint.LowerLanding, () => "lower");
                const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                void Record() => typeof(FarmPartyCheckpoint<string>).GetMethod("RecordJoiningSpawn", fields)
                    .Invoke(party, new object[]{guest.transform, slot});
                if (recordBeforeEnrollment) Record();
                typeof(FarmPartyCheckpoint<string>).GetMethod("Enroll", fields).Invoke(party, new object[]{guest.transform});
                if (!recordBeforeEnrollment) Record();
                Pose restored = Pose.identity;
                party.Restore(host.transform, _ => {}, (member, pose) => { if (member == guest.transform) restored = pose; });
                Assert.That(restored.position, Is.EqualTo(slot.position));
                Assert.That(restored.rotation, Is.EqualTo(slot.rotation));
            }
            finally
            {
                Object.DestroyImmediate(guest);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void OneRegisteredDefeatRestoresBothMembersAndLastWorldOnce()
        {
            var a = new GameObject("A").transform;
            var b = new GameObject("B").transform;
            var outsider = new GameObject("Unregistered").transform;
            try
            {
                var party = new FarmPartyCheckpoint<string>();
                Assert.That(party.Register(a), Is.True);
                Assert.That(party.Register(b), Is.True);
                Assert.That(party.Capture(FarmCheckpoint.Arrival, () => "arrived"), Is.True);
                a.position = new Vector3(1,2,3);
                b.position = new Vector3(3,2,1);
                Assert.That(party.Capture(FarmCheckpoint.YardDone, () => "yard complete"), Is.True);
                Assert.That(party.Capture(FarmCheckpoint.HouseEntered, () => "wrong"), Is.False);
                a.position += Vector3.up*20;
                b.position += Vector3.left*30;

                string restored = null;
                int restoredWorldCount = 0;
                void Place(Transform actor, Pose pose) => actor.SetPositionAndRotation(pose.position, pose.rotation);
                Assert.That(party.Restore(outsider, _ => Assert.Fail(), Place), Is.False);
                Assert.That(party.Restore(b, world =>
                {
                    restored = world;
                    restoredWorldCount++;
                    Assert.That(party.Restore(a, _ => Assert.Fail(), Place), Is.False,
                        "A second death during the first rollback must not nest a restore.");
                }, Place), Is.True);

                Assert.That(restored, Is.EqualTo("yard complete"));
                Assert.That(restoredWorldCount, Is.EqualTo(1));
                Assert.That(a.position, Is.EqualTo(new Vector3(1,2,3)));
                Assert.That(b.position, Is.EqualTo(new Vector3(3,2,1)));
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
                Object.DestroyImmediate(outsider.gameObject);
            }
        }

        [Test]
        public void JoiningPlayerRestoresToAuthoredSpawnEvenBeforeTheirPositionReplicates()
        {
            var host = new GameObject("Host").transform;
            var remote = new GameObject("Joining player at network origin").transform;
            try
            {
                var party = new FarmPartyCheckpoint<string>();
                party.Register(host);
                party.Capture(FarmCheckpoint.Arrival, () => "arrival");
                const BindingFlags nonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(FarmPartyCheckpoint<string>).GetMethod("Enroll", nonPublic)
                    .Invoke(party, new object[] { remote });
                var spawn = new Pose(new Vector3(-4, -6, -102), Quaternion.Euler(0, 90, 0));
                typeof(FarmPartyCheckpoint<string>).GetMethod("RecordArrivalSpawn", nonPublic)
                    .Invoke(party, new object[] { remote, spawn });
                Assert.That(remote.position, Is.EqualTo(Vector3.zero));
                Assert.That(party.Restore(remote, _ => {}, (actor, pose) =>
                    actor.SetPositionAndRotation(pose.position, pose.rotation)), Is.True);
                Assert.That(remote.position, Is.EqualTo(spawn.position));
                Assert.That(Quaternion.Angle(remote.rotation, spawn.rotation), Is.LessThan(.01f));
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Object.DestroyImmediate(remote.gameObject);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void LastDeathRestoresWorldAndAllBodies(int partySize)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Expedition checkpoint");
            SceneManager.MoveGameObjectToScene(root, scene);
            var world = root.AddComponent<SkeletonWorld>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            try
            {
                var bodies = new SkeletonBody[partySize];
                var initial = new Vector3[partySize];
                for (int i = 0; i < bodies.Length; i++)
                {
                    var actor = new GameObject("Player " + i);
                    actor.transform.SetParent(root.transform);
                    initial[i] = actor.transform.position = Vector3.right * (i + 1);
                    var skeleton = actor.AddComponent<SkeletonBody>();
                    var parts = new SkeletonBody.PartBinding[3];
                    for (int slot = 0; slot < parts.Length; slot++)
                    {
                        var socket = new GameObject("Socket " + slot).transform;
                        socket.SetParent(actor.transform, false);
                        parts[slot] = new SkeletonBody.PartBinding();
                        typeof(SkeletonBody.PartBinding).GetField("socket", fields).SetValue(parts[slot], socket);
                    }
                    typeof(SkeletonBody).GetField("parts", fields).SetValue(skeleton, parts);
                    world.Register(skeleton);
                    bodies[i] = skeleton;
                }

                var key = new GameObject("Farm key");
                key.transform.SetParent(root.transform);
                var level = root.AddComponent<ConveyorLevel>();
                level.Configure(null, bodies[0].transform, null, null, null, null, key, null, null, null, null, null, null, null);
                foreach (var body in bodies)
                    Assert.That(level.RegisterCheckpointMember(body.transform), Is.True);
                typeof(ConveyorLevel).GetMethod("StartCheckpoints", fields).Invoke(level, null);
                typeof(ConveyorLevel).GetField("phase", fields).SetValue(level, ConveyorPhase.Escape);
                level.Interact(FarmAction.Key);
                Assert.That(level.HasKey, Is.True);
                for (int i = 0; i < bodies.Length; i++)
                {
                    bodies[i].transform.position += Vector3.up * 30;
                    Assert.That(bodies[i].TryDie(), Is.True);
                    typeof(ConveyorLevel).GetMethod("FixedUpdate", fields).Invoke(level, null);
                    if (i < partySize - 1) Assert.That(level.HasKey, Is.True);
                }

                Assert.That(level.HasKey, Is.True, "World stays intact until blackout");
                var finish = typeof(ConveyorLevel).GetMethod("FinishPartyRollback", fields);
                finish.Invoke(level, null);
                Assert.That(key.activeSelf, Is.True);
                Assert.That(level.HasKey, Is.False);
                Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.Arrival));
                typeof(ConveyorLevel).GetField("phase", fields).SetValue(level, ConveyorPhase.Escape);
                finish.Invoke(level, null);
                Assert.That(level.Phase, Is.EqualTo(ConveyorPhase.Escape), "The same wipe cannot rewind twice");
                for (int i = 0; i < bodies.Length; i++)
                {
                    Assert.That(bodies[i].AshDead, Is.False);
                    Assert.That(bodies[i].Health, Is.EqualTo(100));
                    Assert.That(bodies[i].transform.position, Is.EqualTo(initial[i]));
                    Assert.That(world.Part(bodies[i].BodyId * 3).Location, Is.EqualTo(PartLocation.Installed));
                }
            }
            finally
            {
                foreach (var part in world.Parts) if (part) Object.DestroyImmediate(part.gameObject);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void DefeatRollsBackHouseKeyAndReturnsWholeLocalPartyWithOneSheep()
        {
            var sky = RenderSettings.skybox;
            var ambient = RenderSettings.ambientSkyColor;
            var equator = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Checkpoint smoke");
            SceneManager.MoveGameObjectToScene(root,scene);
            try
            {
                Transform Make(string name)
                {
                    var child = new GameObject(name).transform;
                    child.SetParent(root.transform,false);
                    return child;
                }
                var a=Make("A");
                var b=Make("B");
                var held=Make("Hands");
                held.SetParent(a,false);
                var door=Make("Door").gameObject;
                var key=Make("Key").gameObject;
                var frank=Make("Frank").gameObject;
                var warning=Make("Window").gameObject.AddComponent<Light>();
                var sun=Make("Sun").gameObject.AddComponent<Light>();
                var jar=Make("Jar").gameObject;
                var platform=Make("Platform");
                var dock=Make("Dock");
                var sorting=root.AddComponent<ConveyorSorting>();
                var entries=new ConveyorAnimal[8];
                for (int i=0;i<entries.Length;i++)
                    entries[i]=new ConveyorAnimal{name="Animal "+i,pen=0,visual=Make("Cargo "+i).gameObject};
                sorting.Configure(entries,platform,new[] {dock},new[] {dock},null);
                var level=root.AddComponent<ConveyorLevel>();
                level.Configure(sorting,a,held,null,null,door,key,frank,warning,sun,sky,sky,jar,null);
                Assert.That(level.RegisterCheckpointMember(b), Is.True);
                void Tick(string method) => typeof(ConveyorLevel)
                    .GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(level,null);

                Tick("Start");
                level.Interact(FarmAction.Feed);
                level.Interact(FarmAction.Pump);
                level.Interact(FarmAction.Brush);
                Tick("Update");
                Assert.That(level.LastCheckpoint,Is.EqualTo(FarmCheckpoint.YardDone));
                level.Interact(FarmAction.StartDelivery);
                for (int i=0;i<5;i++) { sorting.Species(i); Assert.That(sorting.Submit(),Is.True); }
                Tick("Update");
                Assert.That(level.LastCheckpoint,Is.EqualTo(FarmCheckpoint.DayBatchDone));
                level.Interact(FarmAction.Rest);
                for (int i=5;i<7;i++) { sorting.Species(i); Assert.That(sorting.Submit(),Is.True); }
                level.Interact(FarmAction.Release);
                var safeA=new Vector3(0,.1f,22);
                var safeB=new Vector3(2,.1f,22);
                a.position=safeA;
                b.position=safeB;
                Tick("Update");
                Assert.That(level.LastCheckpoint,Is.EqualTo(FarmCheckpoint.BeforeEscapeHouse));
                level.Interact(FarmAction.Key);
                level.Interact(FarmAction.Exit);
                a.position=new Vector3(0,.1f,-9);
                b.position=new Vector3(0,.1f,-8);
                var reset = typeof(ConveyorLevel).GetMethod("ResetCaughtParty", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(reset.Invoke(level, new object[] { b }), Is.True);

                Assert.That(level.Phase,Is.EqualTo(ConveyorPhase.Escape));
                Assert.That(level.HasKey,Is.False);
                Assert.That(door.activeSelf,Is.True);
                Assert.That(key.activeSelf,Is.True);
                Assert.That(frank.activeSelf,Is.False);
                Assert.That(warning.enabled,Is.False);
                Assert.That(a.position,Is.EqualTo(safeA));
                Assert.That(b.position,Is.EqualTo(safeB));
                var carries = a.GetComponents<RescuedSheepCarry>();
                Assert.That(carries, Has.Length.EqualTo(1));
                var holds = typeof(ConveyorLevel).GetMethod("HoldsRescuedSheep", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(holds.Invoke(level, new object[] { a, entries[7].visual.transform }), Is.True);
                Assert.That(entries[7].visual.activeSelf, Is.True);
                Tick("Update");
                Assert.That(level.Phase,Is.EqualTo(ConveyorPhase.Escape));
            }
            finally
            {
                if (root) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(scene);
                RenderSettings.skybox=sky;
                RenderSettings.ambientSkyColor=ambient;
                RenderSettings.ambientEquatorColor=equator;
                RenderSettings.ambientGroundColor=ground;
            }
        }

        [Test]
        public void CargoRestoresOriginalObjectAfterRelease()
        {
            var root = new GameObject("Farm");
            var cargo = new GameObject("Unique sheep");
            try
            {
                Transform Make(string name)
                {
                    var child = new GameObject(name).transform;
                    child.SetParent(root.transform);
                    return child;
                }
                var platform = Make("Wagon");
                var dock = Make("Dock");
                var pen = Make("Pen");
                var gate = Make("Gate");
                var carrier = Make("Carrier");
                var sorting = root.AddComponent<ConveyorSorting>();
                sorting.Configure(new[] {new ConveyorAnimal {name="Sheep", visual=cargo}}, platform,
                    new[] {dock}, new[] {pen}, new[] {gate});
                sorting.StartBatch(0,1);
                var snapshot = sorting.CaptureCheckpoint();
                Assert.That(sorting.TakeCurrent(), Is.SameAs(cargo));
                cargo.transform.SetParent(carrier);
                gate.localRotation = Quaternion.Euler(0,85,0);
                sorting.RestoreCheckpoint(snapshot);

                Assert.That(sorting.Active, Is.True);
                Assert.That(sorting.Index, Is.Zero);
                Assert.That(cargo.transform.parent, Is.SameAs(platform));
                Assert.That(carrier.childCount, Is.Zero);
                Assert.That(platform.childCount, Is.EqualTo(1));
                Assert.That(cargo.activeSelf, Is.True);
                Assert.That(gate.localRotation, Is.EqualTo(Quaternion.identity));
                Assert.That(sorting.TakeCurrent(), Is.SameAs(cargo));
            }
            finally
            {
                Object.DestroyImmediate(cargo);
                Object.DestroyImmediate(root);
            }
        }
    }
}
