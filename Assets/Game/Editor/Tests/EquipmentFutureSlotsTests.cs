using System.Collections.Generic;
using DarkFantasy.Equipment;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public class EquipmentFutureSlotsTests
    {
        private readonly List<Object> cleanup = new List<Object>();

        private T New<T>() where T : ScriptableObject
        {
            var value = ScriptableObject.CreateInstance<T>(); cleanup.Add(value); return value;
        }

        private EquipmentDefinition Item(EquipmentSlot slot, int id)
        {
            var value = New<EquipmentDefinition>(); var so = new SerializedObject(value);
            so.FindProperty("id").intValue = id;
            so.FindProperty("slot").enumValueIndex = (int)slot;
            so.FindProperty("itemType").enumValueIndex = (int)EquipmentRules.TypeForSlot(EquipmentRules.SlotName(slot));
            so.ApplyModifiedPropertiesWithoutUndo(); return value;
        }

        private EquipmentCatalog Catalog(params EquipmentDefinition[] items)
        {
            var value = New<EquipmentCatalog>(); var so = new SerializedObject(value);
            var array = so.FindProperty("items"); array.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo(); Assert.IsTrue(value.IsValid, value.Error); return value;
        }

        [TearDown]
        public void Clear()
        {
            for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
        }

        [TestCase(EquipmentSlot.Head, 0)] [TestCase(EquipmentSlot.Torso, 1)]
        [TestCase(EquipmentSlot.LeftHand, 2)] [TestCase(EquipmentSlot.RightHand, 3)]
        [TestCase(EquipmentSlot.LeftFoot, 4)] [TestCase(EquipmentSlot.RightFoot, 5)]
        [TestCase(EquipmentSlot.Waist, 6)] [TestCase(EquipmentSlot.Shoulders, 7)]
        [TestCase(EquipmentSlot.Neck, 8)] [TestCase(EquipmentSlot.LeftForearm, 9)]
        [TestCase(EquipmentSlot.RightForearm, 10)] [TestCase(EquipmentSlot.Bracers, 11)]
        [TestCase(EquipmentSlot.Pants, 12)] [TestCase(EquipmentSlot.Amulet, 13)]
        public void SerializedSlotIdsRemainStable(EquipmentSlot slot, int id)
        {
            Assert.AreEqual(id, (int)slot); Assert.AreEqual(14, EquipmentRules.SlotCount);
        }

        [TestCase("bracers", EquipmentSlot.Bracers, EquipmentType.Bracers)]
        [TestCase("pants", EquipmentSlot.Pants, EquipmentType.Trousers)]
        [TestCase("amulet", EquipmentSlot.Amulet, EquipmentType.Amulet)]
        public void FutureSlotsHaveDistinctNamesTypesAndStorage(string name, EquipmentSlot slot, EquipmentType type)
        {
            Assert.AreEqual(name, EquipmentRules.SlotName(slot));
            Assert.IsTrue(EquipmentRules.TrySlot(name, out var resolved)); Assert.AreEqual(slot, resolved);
            Assert.AreEqual(type, EquipmentRules.TypeForSlot(name));
            Assert.IsTrue(EquipmentRules.IsCompatible(name, type));
            Assert.IsFalse(EquipmentRules.IsCompatible(name, EquipmentType.Headwear));
            var snapshot = new EquipmentSnapshot(); snapshot.Set(slot, 7);
            for (int i = 0; i < EquipmentRules.SlotCount; i++)
                Assert.AreEqual((EquipmentSlot)i == slot ? 7 : 0, snapshot.Get((EquipmentSlot)i));
        }

        [TestCase(EquipmentSlot.Bracers)] [TestCase(EquipmentSlot.Pants)] [TestCase(EquipmentSlot.Amulet)]
        public void FutureSlotChangesParticipateInEqualityAndServerValidation(EquipmentSlot slot)
        {
            var catalog = Catalog(Item(slot, 1), Item(EquipmentSlot.Head, 2));
            var empty = new EquipmentSnapshot { Version = 3, CatalogHash = catalog.Fingerprint, Owned = 3 };
            var equipped = empty; equipped.Set(slot, 1);
            Assert.AreNotEqual(empty, equipped); Assert.IsTrue(equipped.Validate(catalog));
            var state = new EquipmentState(); Assert.IsTrue(state.Apply(equipped, catalog));
            var invalid = equipped; invalid.Owned = 0;
            Assert.IsFalse(state.Apply(invalid, catalog));
            invalid = equipped; invalid.Set(slot, 2);
            Assert.IsFalse(state.Apply(invalid, catalog));
            invalid = equipped; invalid.Set(slot, 63);
            Assert.IsFalse(state.Apply(invalid, catalog));
            for (byte version = 1; version <= 2; version++)
            {
                invalid = equipped; invalid.Version = version;
                Assert.IsFalse(state.Apply(invalid, catalog));
            }
            Assert.AreSame(catalog.Item(1), state.GetItem(slot));
        }

        [TestCase(0)] [TestCase(4)] [TestCase(255)]
        public void UnsupportedSnapshotVersionsAreRejected(int version)
        {
            var catalog = Catalog();
            var snapshot = new EquipmentSnapshot { Version = (byte)version, CatalogHash = catalog.Fingerprint };
            Assert.IsFalse(snapshot.Validate(catalog));
            Assert.IsFalse(EquipmentSaveCodec.TryDecode(JsonUtility.ToJson(snapshot), catalog, out _));
        }

        [TestCase(1)] [TestCase(2)]
        public void LegacySavesWithoutNewFieldsDecodeToEmptyFutureSlots(int version)
        {
            var catalog = Catalog(Item(EquipmentSlot.Head, 1));
            string json = "{\"Version\":" + version + ",\"CatalogHash\":" + catalog.Fingerprint +
                ",\"Owned\":1,\"Head\":1}";
            Assert.IsTrue(EquipmentSaveCodec.TryDecode(json, catalog, out var snapshot));
            Assert.AreEqual(1, snapshot.Head); Assert.AreEqual(version, snapshot.Version);
            Assert.AreEqual(0, snapshot.Bracers); Assert.AreEqual(0, snapshot.Pants); Assert.AreEqual(0, snapshot.Amulet);
        }

        [TestCase(1, 33)] [TestCase(2, 41)] [TestCase(3, 47)]
        public void EverySupportedVersionRoundTripsItsOriginalWireLayout(int version, int byteCount)
        {
            var catalog = Catalog(Item(EquipmentSlot.Head, 1), Item(EquipmentSlot.Shoulders, 2),
                Item(EquipmentSlot.Neck, 3), Item(EquipmentSlot.LeftForearm, 4), Item(EquipmentSlot.RightForearm, 5),
                Item(EquipmentSlot.Bracers, 6), Item(EquipmentSlot.Pants, 7), Item(EquipmentSlot.Amulet, 8));
            var original = new EquipmentSnapshot { Version = (byte)version, CatalogHash = catalog.Fingerprint,
                Revision = 9, Owned = 255, Head = 1 };
            if (version >= 2) { original.Shoulders = 2; original.Neck = 3; original.LeftForearm = 4; original.RightForearm = 5; }
            if (version >= 3) { original.Bracers = 6; original.Pants = 7; original.Amulet = 8; }
            Assert.IsTrue(original.Validate(catalog));
            Assert.IsTrue(EquipmentSaveCodec.TryDecode(EquipmentSaveCodec.Encode(original, catalog), catalog, out var saved));
            Assert.AreEqual(original, saved);
            using (var writer = new FastBufferWriter(128, Allocator.Temp))
            {
                writer.WriteNetworkSerializable(original); Assert.AreEqual(byteCount, writer.Length);
                using (var reader = new FastBufferReader(writer, Allocator.Temp))
                {
                    var received = new EquipmentSnapshot { Shoulders = 64, Neck = 64, LeftForearm = 64,
                        RightForearm = 64, Bracers = 64, Pants = 64, Amulet = 64 };
                    reader.ReadNetworkSerializableInPlace(ref received);
                    Assert.AreEqual(original, received); Assert.IsTrue(received.Validate(catalog));
                    Assert.AreEqual(reader.Length, reader.Position);
                }
            }
        }

        [Test]
        public void VersionOneRejectsEveryVersionTwoSlot()
        {
            var slots = new[] { EquipmentSlot.Shoulders, EquipmentSlot.Neck, EquipmentSlot.LeftForearm, EquipmentSlot.RightForearm };
            for (int i = 0; i < slots.Length; i++)
            {
                var catalog = Catalog(Item(slots[i], 1));
                var snapshot = new EquipmentSnapshot { Version = 2, CatalogHash = catalog.Fingerprint, Owned = 1 };
                snapshot.Set(slots[i], 1); Assert.IsTrue(snapshot.Validate(catalog));
                snapshot.Version = 1; Assert.IsFalse(snapshot.Validate(catalog));
            }
        }
    }
}
