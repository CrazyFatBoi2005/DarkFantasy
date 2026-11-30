using System.Linq;
using System.Reflection;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class ConveyorShiftTests
    {
        private GameObject root;
        private ConveyorSorting sorting;
        private Transform platform;
        private Transform[] docks, gates, pens, secondary;
        private ConveyorAnimal[] entries;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Straight dock fixture");
            sorting = root.AddComponent<ConveyorSorting>();
            platform = Marker("Platform", Vector3.zero);
            docks = new Transform[5];
            pens = new Transform[5];
            gates = new Transform[5];
            secondary = new Transform[5];
            var thresholds = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                var at = Vector3.right * (i * 4);
                docks[i] = Marker("Dock", at);
                pens[i] = Marker("Inside pen", at + Vector3.forward * 4 + Vector3.right);
                secondary[i] = Marker("Second occupant", at + Vector3.forward * 4 - Vector3.right);
                gates[i] = Marker("Gate", at + Vector3.forward * 2);
                gates[i].localRotation = Quaternion.Euler(0, -25, 0);
                thresholds[i] = Marker("Clear threshold", gates[i].position);
            }
            var serialized = new SerializedObject(sorting);
            void BindArray(string name, Transform[] points)
            {
                var property = serialized.FindProperty(name);
                property.arraySize = points.Length;
                for (int i = 0; i < points.Length; i++)
                    property.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            }
            BindArray("penThresholds", thresholds);
            BindArray("secondPenSlots", secondary);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            int[] species = { 0, 1, 2, 3, 4, 1, 3, 5 };
            entries = new ConveyorAnimal[8];
            for (int i = 0; i < entries.Length; i++)
                entries[i] = new ConveyorAnimal { name = "Species " + species[i], pen = species[i] % 5,
                    visual = Marker("Load " + i, Vector3.zero).gameObject };
            sorting.Configure(entries, platform, docks, pens, gates);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(root);

        private Transform Marker(string name, Vector3 position)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(root.transform);
            marker.position = position;
            return marker;
        }

        private ManifestResult Submit(CargoSnapshot ticket) =>
            sorting.TrySubmit(ticket.Generation, ticket.Species, ticket.Pen);

        [Test]
        public void MovingSubmissionAndWrongFieldsRetainTicketAndClosedGates()
        {
            sorting.StartBatch(1, 5);
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.WrongSpecies));
            sorting.Species(1);
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.WrongPen));
            sorting.Pen(1);
            var manifest = sorting.Snapshot;
            Assert.That(Submit(manifest), Is.EqualTo(ManifestResult.WrongDock));
            sorting.MoveDock(1);
            Assert.That(Submit(manifest), Is.EqualTo(ManifestResult.Moving));
            Assert.That(sorting.Index, Is.EqualTo(1));
            Assert.That(sorting.Snapshot.Pen, Is.EqualTo(1));
            Assert.That(gates[1].localRotation, Is.EqualTo(Quaternion.Euler(0, -25, 0)));
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(platform.position, Is.EqualTo(docks[1].position));
            Assert.That(Submit(manifest), Is.EqualTo(ManifestResult.Accepted));
            Assert.That(Submit(manifest), Is.EqualTo(ManifestResult.Busy));
            Assert.That(sorting.Index, Is.EqualTo(1));
            var unloading = sorting.Snapshot;
            sorting.Tick((unloading.Started + unloading.Ends) / 2);
            Assert.That(Vector3.Distance(entries[1].visual.transform.position, docks[1].position), Is.GreaterThan(.5));
            Assert.That(Quaternion.Angle(gates[1].localRotation, Quaternion.Euler(0, 60, 0)), Is.LessThan(.01));
            sorting.Tick(unloading.Ends);
            Assert.That(sorting.Index, Is.EqualTo(2));
            Assert.That(sorting.Snapshot.Released, Is.EqualTo(1 << 1));
            Assert.That(Submit(manifest), Is.EqualTo(ManifestResult.Stale));
        }

        [TestCase(0, true)]
        [TestCase(1, false)]
        public void OnlyTheSignerCanHandOverAndTheActualCompletedDockDeterminesTheOutcome(int dock, bool passed)
        {
            var data = new SerializedObject(sorting);
            data.FindProperty("inspectionStop").objectReferenceValue = Marker("Dedicated intake", Vector3.left * 4);
            data.ApplyModifiedPropertiesWithoutUndo();
            sorting.StartBatch();
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.Snapshot.AtInspection, Is.True);

            ManifestResult Command(string name, params object[] args) =>
                (ManifestResult)typeof(ConveyorSorting).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sorting, args);
            ManifestResult Edit(PaperManifestFields field, PaperManifestFields observed) =>
                Command("EditPaperManifest", field, 1, sorting.Snapshot.Species, sorting.Snapshot.Pen, observed);
            ManifestResult Stamp(ulong holder, bool reclaim = false) =>
                Command("StampPaperManifest", holder, sorting.Snapshot.Species, sorting.Snapshot.Pen, reclaim);
            ManifestResult Handoff(ulong signer) =>
                Command("HandOffPaperManifest", sorting.Snapshot.Generation, sorting.Snapshot.Species, sorting.Snapshot.Pen,
                    sorting.Snapshot.Dock, signer);

            Assert.That(Handoff(7), Is.EqualTo(ManifestResult.PaperUnstamped));
            Assert.That(Stamp(7), Is.EqualTo(ManifestResult.FieldsMissing));
            Assert.That(Edit(PaperManifestFields.Species, PaperManifestFields.None), Is.EqualTo(ManifestResult.Accepted));
            Assert.That(Edit(PaperManifestFields.Species, PaperManifestFields.None), Is.EqualTo(ManifestResult.Stale));
            Assert.That(Edit(PaperManifestFields.Pen, PaperManifestFields.None), Is.EqualTo(ManifestResult.Accepted));
            Assert.That(Stamp(7), Is.EqualTo(ManifestResult.Accepted));
            Assert.That(sorting.Snapshot.ManifestStage, Is.EqualTo(PaperManifestStage.Stamped));
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Docked));
            Assert.That(sorting.Snapshot.ManifestOutcomeMask, Is.Zero);
            Assert.That(Stamp(9), Is.EqualTo(ManifestResult.PaperOwned));
            Assert.That(Stamp(9, reclaim: true), Is.EqualTo(ManifestResult.Accepted));
            Assert.That(Handoff(7), Is.EqualTo(ManifestResult.PaperOwned));
            Assert.That(Handoff(9), Is.EqualTo(ManifestResult.IntakeOnly));
            Assert.That(Edit(PaperManifestFields.Pen, PaperManifestFields.Complete), Is.EqualTo(ManifestResult.PaperOwned));

            for (int index = -1; index < dock; index++)
            {
                sorting.MoveDock(1);
                sorting.Tick(sorting.Snapshot.Ends);
            }
            Assert.That(Handoff(9), Is.EqualTo(ManifestResult.Accepted));
            Assert.That(sorting.Snapshot.ManifestStage, Is.EqualTo(PaperManifestStage.Accepted));
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Unloading));
            Assert.That(sorting.Snapshot.ManifestOutcomeMask, Is.Zero, "Handing in the sheet does not earn currency.");
            Assert.That(Handoff(9), Is.Not.EqualTo(ManifestResult.Accepted));

            sorting.Tick(sorting.Snapshot.Ends);
            var released = sorting.Snapshot;
            Assert.That(released.ManifestOutcomeMask, Is.EqualTo(1));
            Assert.That(released.ManifestPassMask, Is.EqualTo(passed ? 1 : 0));
            Assert.That(released.ManifestCreditedMask, Is.Zero, "Only the level's wallet integration can confirm a deposit.");
            Assert.That(released.Released, Is.EqualTo(1));
            Assert.That(entries[0].visual.transform.position, Is.EqualTo(pens[dock].position));
            using var writer = new Unity.Netcode.FastBufferWriter(256, Unity.Collections.Allocator.Temp);
            writer.WriteNetworkSerializable(released);
            using var reader = new Unity.Netcode.FastBufferReader(writer, Unity.Collections.Allocator.Temp);
            reader.ReadNetworkSerializable(out CargoSnapshot lateJoin);
            Assert.That(lateJoin.Equals(released), Is.True);
            typeof(ConveyorSorting).GetMethod("Receive", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(sorting, new object[] { lateJoin });
            Assert.That(entries[0].visual.transform.position, Is.EqualTo(pens[dock].position));
        }

        [Test]
        public void AFullPenRosterRoundTripsSevenIndependentArrivalClocks()
        {
            var original = new CargoSnapshot { Index = 7, Released = 127, Motion = CargoMotion.Docked };
            for (int i = 0; i < 7; i++) original.PenArrivals.Add(36.5 + i * 15.75);
            using var writer = new Unity.Netcode.FastBufferWriter(256, Unity.Collections.Allocator.Temp);
            writer.WriteNetworkSerializable(original);
            using var reader = new Unity.Netcode.FastBufferReader(writer, Unity.Collections.Allocator.Temp);
            reader.ReadNetworkSerializable(out CargoSnapshot joined);
            Assert.That(joined.Equals(original), Is.True);
            for (int i = 0; i < 7; i++)
                Assert.That(joined.PenArrivals[i], Is.EqualTo(original.PenArrivals[i]));
            joined.PenArrivals[1] += .625;
            Assert.That(joined.Equals(original), Is.False);
        }

        [TestCase("BlinkDog")]
        [TestCase("NightBlinkHound")]
        public void EachDogBindsItsOwnFourBeatWalkAndDiagonalTrot(string name)
        {
            string path = "Assets/Game/Art/LowerConveyorCreatures/" + name;
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path + ".controller");
            Assert.That(controller, Is.Not.Null);
            var states = controller.layers[0].stateMachine.states;
            foreach (var (motion, frames) in new[] { ("Walk", 20), ("Trot", 16) })
            {
                var state = states.Single(entry => entry.state.name == motion).state;
                Assert.That(state.speedParameterActive, Is.True);
                Assert.That(state.speedParameter, Is.EqualTo(ConveyorCreaturePresentation.WalkRateParameter));
                var clip = state.motion as AnimationClip;
                Assert.That(clip, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(path + ".fbx"));
                Assert.That(clip.isLooping, Is.True);
                Assert.That(clip.length, Is.EqualTo(frames / 24f).Within(.003f));
            }
        }

        [Test]
        public void AllSevenResidentsVisitFrontAndBackAndKeepSeparateLanesAfterJoining()
        {
            var data = new SerializedObject(sorting);
            var thresholds = data.FindProperty("penThresholds");
            for (int i = 0; i < pens.Length; i++)
            {
                bool pair = i == 1 || i == 3;
                float x = i * 5.4f;
                var facing = Quaternion.Euler(0, 180, 0);
                pens[i].SetPositionAndRotation(new Vector3(x - (pair ? .85f : 0), 0, 34.15f), facing);
                secondary[i].SetPositionAndRotation(new Vector3(x + .85f, 0, 34.15f), facing);
                ((Transform)thresholds.GetArrayElementAtIndex(i).objectReferenceValue).position = new Vector3(x, 0, 37.88f);
            }
            foreach (var entry in entries) entry.visual.AddComponent<ConveyorCreaturePresentation>();
            sorting.Configure(entries, platform, docks, pens, gates);
            var arrived = new CargoSnapshot { Index = 8, End = 8, Released = 127, Motion = CargoMotion.Empty };
            for (int i = 0; i < 7; i++) arrived.PenArrivals.Add(80 + 3 * i);
            var receive = typeof(ConveyorSorting).GetMethod("Receive", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            receive.Invoke(sorting, new object[] { arrived });

            var front = new bool[7];
            var back = new bool[7];
            var previous = new Vector3[7];
            for (int frame = 0; frame <= 450; frame++)
            {
                sorting.Tick(100 + frame * .1);
                for (int i = 0; i < 7; i++)
                {
                    var body = entries[i].visual;
                    Assert.That(body.activeSelf, Is.True);
                    Vector3 at = body.transform.position;
                    Assert.That(at.y, Is.EqualTo(0).Within(.001f));
                    Assert.That(at.z, Is.InRange(32.50f, 36.51f), $"Delivery {i + 1} near a wall");
                    Assert.That(Mathf.Abs(at.x - entries[i].pen * 5.4f), Is.LessThan(1.35f));
                    if (frame > 0)
                    {
                        float frameLimit = i is 3 or 6 ? ConveyorCreaturePresentation.CanineTrotClipSpeed * .1f + .001f : .07f;
                        Assert.That(Vector3.Distance(at, previous[i]), Is.LessThan(frameLimit), "Discontinuous gait");
                    }
                    front[i] |= at.z >= 36;
                    back[i] |= at.z <= 32.89f;
                    previous[i] = at;
                }
                Assert.That(previous[5].x - previous[1].x, Is.GreaterThan(1.64f), "Birds crossed their shared pen");
                Assert.That(previous[6].x - previous[3].x, Is.GreaterThan(1.64f), "Dogs crossed their shared pen");
            }
            CollectionAssert.DoesNotContain(front, false);
            CollectionAssert.DoesNotContain(back, false);
            // Reconstruct the final frame directly from the same snapshot, as a late joiner would.
            receive.Invoke(sorting, new object[] { arrived });
            sorting.Tick(145);
            for (int i = 0; i < 7; i++)
                Assert.That(Vector3.Distance(entries[i].visual.transform.position, previous[i]), Is.LessThan(.001f));
        }

        [Test]
        public void JoiningDuringTravelCanReconstructTheCarriageFromOnePacket()
        {
            sorting.StartBatch();
            sorting.MoveDock(1);
            var moving = sorting.Snapshot;
            using var writer = new Unity.Netcode.FastBufferWriter(128, Unity.Collections.Allocator.Temp, 256);
            writer.WriteNetworkSerializable(moving);
            using var reader = new Unity.Netcode.FastBufferReader(writer, Unity.Collections.Allocator.Temp);
            reader.ReadNetworkSerializable(out CargoSnapshot received);
            Assert.That(received.Equals(moving), Is.True);

            // The newly connected station has no history of the earlier move.
            var replicaOwner = Marker("Joining scene", Vector3.zero).gameObject;
            var replica = replicaOwner.AddComponent<ConveyorSorting>();
            var secondCarriage = Marker("Joining carriage", docks[1].position);
            var cloneEntries = (ConveyorAnimal[])entries.Clone();
            for (int i = 0; i < cloneEntries.Length; i++) cloneEntries[i].visual = null;
            replica.Configure(cloneEntries, secondCarriage, docks, pens, null);
            typeof(ConveyorSorting).GetMethod("Receive",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(replica, new object[] { received });
            double midway = (received.Started + received.Ends) / 2;
            sorting.Tick(midway);
            replica.Tick(midway);
            Assert.That(secondCarriage.position, Is.EqualTo(platform.position));
            Assert.That(secondCarriage.position.x, Is.EqualTo(2f).Within(.001f));
            Assert.That(replica.Index, Is.EqualTo(sorting.Index));
            Assert.That(replica.Docked, Is.False);
        }

        [Test]
        public void RestoredGenerationRejectsInflightCommandForTheSameCargo()
        {
            sorting.StartBatch();
            var saved = sorting.CaptureCheckpoint();
            var old = sorting.Snapshot;
            sorting.MoveDock(1);
            sorting.RestoreCheckpoint(saved);
            Assert.That(sorting.Index, Is.Zero);
            Assert.That(sorting.Docked, Is.True);
            Assert.That(sorting.Dock, Is.Zero);
            Assert.That(Submit(old), Is.EqualTo(ManifestResult.Stale));
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.Accepted));
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.Snapshot.Released, Is.EqualTo(1));
            sorting.RestoreCheckpoint(saved);
            Assert.That(sorting.Snapshot.Released, Is.Zero);
            Assert.That(entries[0].visual.transform.parent, Is.EqualTo(platform));
            Assert.That(entries[1].visual.activeSelf, Is.False);
        }

        [Test]
        public void InspectionRequiresTheFirstDockAndOneDeliberateOpeningPerVisit()
        {
            sorting.StartBatch();
            Assert.That(sorting.Snapshot.InspectedAt, Is.Zero);
            Assert.That(sorting.MarkInspected(), Is.True);
            double opened = sorting.Snapshot.InspectedAt;
            Assert.That(opened, Is.Positive);
            Assert.That(sorting.MarkInspected(), Is.False);
            Assert.That(sorting.Snapshot.InspectedAt, Is.EqualTo(opened));
            sorting.MoveDock(1);
            Assert.That(sorting.Snapshot.InspectedAt, Is.Zero);
            Assert.That(sorting.MarkInspected(), Is.False);
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.MarkInspected(), Is.False);
            sorting.MoveDock(-1);
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.Snapshot.InspectedAt, Is.Zero);
            Assert.That(sorting.MarkInspected(), Is.True);
        }

        private Transform BindLoop(ConveyorSorting target, Transform rig)
        {
            var data = new SerializedObject(target);
            void Bind(string name, Transform marker) => data.FindProperty(name).objectReferenceValue = marker;
            Bind("inspectionStop", Marker("Inspection", new Vector3(-4, 0, 0)));
            Bind("incomingStart", Marker("Inlet", new Vector3(-4, 0, -6)));
            Bind("exitTurn", Marker("Exit turntable", new Vector3(20, 0, 0)));
            Bind("emptyExit", Marker("Back line", new Vector3(20, 0, -6)));
            var body = Marker("Cage", Vector3.zero);
            body.SetParent(rig, false);
            Bind("carriageBody", body);
            data.ApplyModifiedPropertiesWithoutUndo();
            return body;
        }

        [Test]
        public void SeparateIntakeEmptyExitAndIndependentBackLineSurviveALateJoin()
        {
            var first = BindLoop(sorting, platform);
            sorting.Configure(entries, platform, docks, pens, gates);
            int completed = 0;
            sorting.Completed += () => completed++;
            sorting.StartBatch(0, 2);
            Assert.That(sorting.Dock, Is.EqualTo(-1));
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Feeding));
            Assert.That(platform.position, Is.EqualTo(new Vector3(-4, 0, -6)));
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.MarkInspected(), Is.True);
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.WrongDock));
            sorting.MoveDock(1);
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.Dock, Is.Zero);
            Assert.That(sorting.MarkInspected(), Is.False, "Pen one has its own address.");
            var accepted = sorting.Snapshot;
            Assert.That(Submit(accepted), Is.EqualTo(ManifestResult.Accepted));
            sorting.Tick(sorting.Snapshot.Ends);
            var leaving = sorting.Snapshot;
            Assert.That(leaving.Motion, Is.EqualTo(CargoMotion.Departing));
            Assert.That(Submit(accepted), Is.EqualTo(ManifestResult.Departing));
            Assert.That(leaving.Released, Is.EqualTo(1));
            Assert.That(completed, Is.Zero);
            sorting.Tick(leaving.Started + 2);
            Assert.That(first.position.x, Is.EqualTo(10).Within(.001f));
            Assert.That(first.position.z, Is.Zero.Within(.001f));
            sorting.Tick(leaving.Ends - .3);
            Assert.That(first.position.x, Is.EqualTo(20).Within(.001f));
            Assert.That(first.position.z, Is.LessThan(-4));
            sorting.Tick(leaving.Ends);
            var incoming = sorting.Snapshot;
            Assert.That(incoming.Index, Is.EqualTo(1));
            Assert.That(incoming.Motion, Is.EqualTo(CargoMotion.Feeding));
            Assert.That(incoming.ReturningDelivery, Is.EqualTo(1));
            Assert.That(Submit(accepted), Is.EqualTo(ManifestResult.Stale));
            double live = incoming.Started + .78;
            sorting.Tick(live);
            var second = platform.Find("Cage B");
            Assert.That(first.gameObject.activeSelf && second.gameObject.activeSelf, Is.True);
            Assert.That(first.position.x, Is.GreaterThan(17).And.LessThan(20));
            Assert.That(first.position.z, Is.EqualTo(-6).Within(.001f));
            Assert.That(second.position.x, Is.EqualTo(-4).Within(.001f));
            Assert.That(second.position.z, Is.GreaterThan(-6).And.LessThan(0));
            Assert.That(entries[0].visual.transform.IsChildOf(platform), Is.False, "The first animal stayed in the pen.");

            var replica = Marker("Peer", Vector3.zero).gameObject.AddComponent<ConveyorSorting>();
            var rig = Marker("Peer track follower", Vector3.zero);
            var otherFirst = BindLoop(replica, rig);
            var roster = (ConveyorAnimal[])entries.Clone();
            for (int i = 0; i < roster.Length; i++) roster[i].visual = null;
            replica.Configure(roster, rig, docks, pens, null);
            using var writer = new Unity.Netcode.FastBufferWriter(128, Unity.Collections.Allocator.Temp, 256);
            writer.WriteNetworkSerializable(incoming);
            using var reader = new Unity.Netcode.FastBufferReader(writer, Unity.Collections.Allocator.Temp);
            reader.ReadNetworkSerializable(out CargoSnapshot joined);
            typeof(ConveyorSorting).GetMethod("Receive", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(replica, new object[] { joined });
            replica.Tick(live);
            Assert.That(otherFirst.position, Is.EqualTo(first.position));
            Assert.That(rig.Find("Cage B").position, Is.EqualTo(second.position));

            sorting.Tick(incoming.Ends);
            sorting.MoveDock(1);
            sorting.MoveDock(1);
            sorting.Tick(sorting.Snapshot.Ends);
            sorting.Species(1);
            sorting.Pen(1);
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.Accepted));
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Departing));
            Assert.That(completed, Is.Zero, "The last freight still has to clear the exit.");
            var checkpoint = sorting.CaptureCheckpoint();
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Empty));
            Assert.That(sorting.Snapshot.Released, Is.EqualTo(3));
            sorting.RestoreCheckpoint(checkpoint);
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Departing));
            Assert.That(sorting.Snapshot.Index, Is.EqualTo(1));
            Assert.That(sorting.Snapshot.Released, Is.EqualTo(3));
        }

        [Test]
        public void IncomingAnimalFacesItsOwnWindowWhilePreviousShellReturns()
        {
            var shell = BindLoop(sorting, platform);
            var seat = Marker("Cargo seat", Vector3.zero);
            seat.SetParent(platform, false);
            var shutter = Marker("Inspection shutter", Vector3.left * 1.5f);
            shutter.SetParent(shell, false);
            var fields = new SerializedObject(sorting);
            fields.FindProperty("cargoSeat").objectReferenceValue = seat;
            fields.FindProperty("inspectionShutter").objectReferenceValue = shutter;
            fields.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < 2; i++)
                entries[i].visual.AddComponent<ConveyorCreaturePresentation>();
            sorting.Configure(entries, platform, docks, pens, gates);

            void FacesWindow(int index, Transform activeShell)
            {
                var nose = entries[index].visual.transform.forward;
                var window = activeShell.Find("Inspection shutter").position - seat.position;
                Assert.That(Vector3.Angle(nose, Vector3.ProjectOnPlane(window, Vector3.up)), Is.LessThan(20f));
            }

            sorting.StartBatch(0, 2);
            sorting.Tick(sorting.Snapshot.Ends);
            FacesWindow(0, shell);
            sorting.MoveDock(1);
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.Accepted));
            sorting.Tick(sorting.Snapshot.Ends);
            sorting.Tick(sorting.Snapshot.Ends);
            var incoming = sorting.Snapshot;
            Assert.That(incoming.Motion, Is.EqualTo(CargoMotion.Feeding));
            sorting.Tick(incoming.Ends);
            var nextShell = platform.Find("Cage B");
            Assert.That(shell.gameObject.activeSelf && nextShell.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Distance(shell.position, seat.position), Is.GreaterThan(10f));
            FacesWindow(1, nextShell);
        }

        [Test]
        public void CarriedSheepAndEmptyShellFinishTheirJourneysIndependently()
        {
            var first = BindLoop(sorting, platform);
            sorting.Configure(entries, platform, docks, pens, gates);
            typeof(ConveyorSorting).GetMethod("PrepareTargetPreview",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(sorting, null);
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Feeding));
            Assert.That(sorting.Snapshot.Released, Is.EqualTo(127));
            sorting.Tick(sorting.Snapshot.Ends);
            Assert.That(sorting.MarkInspected(), Is.True);
            var sheep = sorting.TakeCurrent();
            Assert.That(sheep, Is.SameAs(entries[7].visual));
            sheep.transform.SetParent(root.transform);
            sheep.transform.position = Vector3.up * 2;
            var carried = sorting.Snapshot;
            var lastShell = platform.Find("Cage B");
            sorting.Tick(carried.Ends - .1);
            Assert.That(lastShell.position.x, Is.EqualTo(20).Within(.001f));
            sorting.Tick(carried.Ends + 1);
            Assert.That(lastShell.position.x, Is.LessThan(20));
            Assert.That(lastShell.position.z, Is.EqualTo(-6).Within(.001f));
            Assert.That(sheep.transform.position, Is.EqualTo(Vector3.up * 2));
            sorting.Tick(carried.Ends + 10);
            Assert.That(first.gameObject.activeSelf || lastShell.gameObject.activeSelf, Is.False);
            Assert.That(sorting.Snapshot.Motion, Is.EqualTo(CargoMotion.Carried));
        }

        [Test]
        public void TargetPreviewHasSeparatePenOccupantsAndCannotBeFiled()
        {
            typeof(ConveyorSorting).GetMethod("PrepareTargetPreview",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(sorting, null);
            Assert.That(sorting.Index, Is.EqualTo(7));
            Assert.That(sorting.Dock, Is.EqualTo(1));
            Assert.That(sorting.Docked, Is.True);
            Assert.That(sorting.Snapshot.Released, Is.EqualTo(127));
            Assert.That(Submit(sorting.Snapshot), Is.EqualTo(ManifestResult.ServiceLatch));
            Assert.That(Vector3.Distance(entries[1].visual.transform.position, pens[1].position), Is.LessThan(.31f));
            Assert.That(Vector3.Distance(entries[5].visual.transform.position, secondary[1].position), Is.LessThan(.31f));
            Assert.That(Vector3.Distance(entries[6].visual.transform.position, secondary[3].position), Is.LessThan(.31f));
            Assert.That(entries[7].visual.transform.parent, Is.EqualTo(platform));
        }
    }
}
