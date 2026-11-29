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

        [Test]
        public void JoiningDuringTravelCanReconstructTheCarriageFromOnePacket()
        {
            sorting.StartBatch();
            sorting.MoveDock(1);
            var moving = sorting.Snapshot;
            using var writer = new Unity.Netcode.FastBufferWriter(128, Unity.Collections.Allocator.Temp);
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
