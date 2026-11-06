using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Characters;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public class EquipmentMechanicsTests
    {
        private readonly List<Object> cleanup = new List<Object>();
        private T New<T>() where T : ScriptableObject { var value = ScriptableObject.CreateInstance<T>(); cleanup.Add(value); return value; }
        private ClassDefinition Class(int intelligence, int id = 1)
        {
            var value = New<ClassDefinition>(); var so = new SerializedObject(value);
            so.FindProperty("id").intValue = id; so.FindProperty("modifiers").FindPropertyRelative("intelligence").intValue = intelligence;
            so.ApplyModifiedPropertiesWithoutUndo(); return value;
        }
        private EquipmentDefinition Item(EquipmentSlot slot, int intelligence, int id = 1, params EquipmentEffect[] effects)
        {
            var value = New<EquipmentDefinition>(); var so = new SerializedObject(value);
            so.FindProperty("id").intValue = id; so.FindProperty("slot").enumValueIndex = (int)slot;
            so.FindProperty("itemType").enumValueIndex = (int)EquipmentRules.TypeForSlot(EquipmentRules.SlotName(slot));
            so.FindProperty("modifiers").FindPropertyRelative("intelligence").intValue = intelligence;
            var array = so.FindProperty("effects"); array.arraySize = effects.Length;
            for (int i = 0; i < effects.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = effects[i];
            so.ApplyModifiedPropertiesWithoutUndo(); return value;
        }
        private EquipmentEffect Effect(CheckEffectKind kind, int amount = 0)
        {
            var value = New<EquipmentEffect>(); var so = new SerializedObject(value);
            so.FindProperty("kind").enumValueIndex = (int)kind; so.FindProperty("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo(); return value;
        }
        private EquipmentCatalog Catalog(ClassDefinition cls, params EquipmentDefinition[] items)
        {
            var value = New<EquipmentCatalog>(); var so = new SerializedObject(value);
            var array = so.FindProperty("classes"); array.arraySize = 1; array.GetArrayElementAtIndex(0).objectReferenceValue = cls;
            array = so.FindProperty("items"); array.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo(); return value;
        }
        [TearDown] public void Clear()
        { for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]); cleanup.Clear(); }

        [TestCase("head", EquipmentType.Headwear, true)] [TestCase("head", EquipmentType.Gloves, false)]
        [TestCase("left-hand", EquipmentType.Gloves, true)] [TestCase("right-foot", EquipmentType.Footwear, true)]
        [TestCase("waist", EquipmentType.Belt, true)] [TestCase("torso", EquipmentType.Garment, true)]
        [TestCase("arbitrary", EquipmentType.Unspecified, false)] [TestCase("head", (EquipmentType)999, false)]
        public void SlotCompatibility(string slot, EquipmentType type, bool expected)
        { Assert.That(EquipmentRules.IsCompatible(slot,type), Is.EqualTo(expected)); }
        [Test] public void HeadlessReplacementRemovalAndClassChangesNeverAccumulate()
        {
            var state = new EquipmentState(); state.SetClass(Class(3));
            state.Equip(Item(EquipmentSlot.Head,1)); Assert.That(state.Get(Characteristic.Intelligence), Is.EqualTo(4));
            var next = Item(EquipmentSlot.Head,2,2);
            for (int i = 0; i < 10; i++) state.Equip(next);
            Assert.That(state.Get(Characteristic.Intelligence), Is.EqualTo(5));
            state.SetClass(Class(1,2)); Assert.That(state.Get(Characteristic.Intelligence), Is.EqualTo(3));
            state.Unequip(EquipmentSlot.Head); Assert.That(state.Get(Characteristic.Intelligence), Is.EqualTo(1));
        }
        [Test] public void SharedDefinitionsDoNotSharePlayerState()
        {
            var a = new EquipmentState(); var b = new EquipmentState(); var cls = Class(3); var hat = Item(EquipmentSlot.Head,2);
            a.SetClass(cls); b.SetClass(cls); a.Equip(hat); b.Equip(hat); a.Clear();
            Assert.That(a.Get(Characteristic.Intelligence), Is.EqualTo(3)); Assert.That(b.Get(Characteristic.Intelligence), Is.EqualTo(5));
        }
        [Test] public void ConditionalEffectsStackOnlyInMatchingContextAndDeduplicateReferences()
        {
            var state = new EquipmentState(); var bonus = Effect(CheckEffectKind.Bonus,2);
            state.Equip(Item(EquipmentSlot.Head,1,1,bonus,bonus)); state.Equip(Item(EquipmentSlot.Waist,-1,2,bonus));
            Assert.That(state.Check(Characteristic.Intelligence,CheckContext.Reading,10,20,12).Total, Is.EqualTo(14));
            Assert.That(state.Check(Characteristic.Intelligence,CheckContext.Identification,10,20,12).Total, Is.EqualTo(10));
            Assert.That(state.Check(Characteristic.Wisdom,CheckContext.Reading,10,20,12).Total, Is.EqualTo(10));
        }
        [Test] public void MultipleAdvantagesAndDisadvantageCancel()
        {
            var state = new EquipmentState(); var a = Effect(CheckEffectKind.Advantage);
            state.Equip(Item(EquipmentSlot.Head,0,1,a)); state.Equip(Item(EquipmentSlot.LeftHand,0,2,a));
            Assert.That(state.Check(Characteristic.Intelligence,CheckContext.Reading,4,18,12).Natural, Is.EqualTo(18));
            state.Equip(Item(EquipmentSlot.Waist,0,3,Effect(CheckEffectKind.Disadvantage)));
            Assert.That(state.Check(Characteristic.Intelligence,CheckContext.Reading,4,18,12).Natural, Is.EqualTo(4));
        }
        [Test] public void SnapshotValidationIsAtomicAndChecksOwnershipSlotVersionAndCatalog()
        {
            var cls = Class(3); var hat = Item(EquipmentSlot.Head,2); var catalog = Catalog(cls,hat); Assert.IsTrue(catalog.IsValid);
            var valid = new EquipmentSnapshot { Version=1,CatalogHash=catalog.Fingerprint,ClassId=1,Owned=1,Head=1 };
            var state = new EquipmentState(); Assert.IsTrue(state.Apply(valid,catalog));
            var invalid=valid; invalid.Owned=0; Assert.IsFalse(state.Apply(invalid,catalog));
            invalid=valid; invalid.Waist=1; Assert.IsFalse(state.Apply(invalid,catalog));
            invalid=valid; invalid.Version=byte.MaxValue; Assert.IsFalse(state.Apply(invalid,catalog));
            invalid=valid; invalid.CatalogHash++; Assert.IsFalse(state.Apply(invalid,catalog));
            invalid=valid; invalid.ClassId=63; Assert.IsFalse(state.Apply(invalid,catalog));
            Assert.That(state.Get(Characteristic.Intelligence), Is.EqualTo(5));
        }
        [Test] public void CatalogHashDetectsSameIdsWithDifferentStatsAndRejectsDuplicates()
        {
            var a=Catalog(Class(1),Item(EquipmentSlot.Head,1)); var b=Catalog(Class(2),Item(EquipmentSlot.Head,1));
            Assert.IsTrue(a.IsValid); Assert.IsTrue(b.IsValid); Assert.AreNotEqual(a.Fingerprint,b.Fingerprint);
            var hat=Item(EquipmentSlot.Head,1); Assert.IsFalse(Catalog(Class(1),hat,hat).IsValid);
        }
        [Test] public void SaveRoundTripValidatesSchemaCatalogAndLength()
        {
            var catalog=Catalog(Class(3),Item(EquipmentSlot.Head,1)); Assert.IsTrue(catalog.IsValid);
            var original=new EquipmentSnapshot { Version=1,CatalogHash=catalog.Fingerprint,ClassId=1,Owned=1,Head=1,Revision=9 };
            string json=EquipmentSaveCodec.Encode(original,catalog);
            Assert.IsTrue(EquipmentSaveCodec.TryDecode(json,catalog,out var decoded)); Assert.AreEqual(original,decoded);
            Assert.IsFalse(EquipmentSaveCodec.TryDecode("{}",catalog,out _));
            Assert.IsFalse(EquipmentSaveCodec.TryDecode(new string('x',4097),catalog,out _));
            Assert.IsFalse(EquipmentSaveCodec.TryDecode(json,Catalog(Class(4),Item(EquipmentSlot.Head,1)),out _));
        }
        [Test] public void ExtendedSlotsRoundTripAndLegacySchemaRejectsTheirContents()
        {
            var items = new[] { Item(EquipmentSlot.Shoulders,1,1), Item(EquipmentSlot.Neck,2,2),
                Item(EquipmentSlot.LeftForearm,3,3), Item(EquipmentSlot.RightForearm,4,4) };
            var catalog = Catalog(Class(3),items); Assert.IsTrue(catalog.IsValid,catalog.Error);
            var snapshot = new EquipmentSnapshot { Version=EquipmentSnapshot.CurrentVersion,
                CatalogHash=catalog.Fingerprint,ClassId=1,Owned=15,Shoulders=1,Neck=2,LeftForearm=3,RightForearm=4 };
            var state = new EquipmentState(); Assert.IsTrue(state.Apply(snapshot,catalog));
            Assert.AreEqual(13,state.Get(Characteristic.Intelligence));
            Assert.IsTrue(EquipmentSaveCodec.TryDecode(EquipmentSaveCodec.Encode(snapshot,catalog),catalog,out var restored));
            Assert.AreEqual(snapshot,restored);
            using (var writer = new Unity.Netcode.FastBufferWriter(128,Unity.Collections.Allocator.Temp))
            {
                writer.WriteNetworkSerializable(snapshot);
                using (var reader = new Unity.Netcode.FastBufferReader(writer,Unity.Collections.Allocator.Temp))
                { reader.ReadNetworkSerializable(out EquipmentSnapshot received); Assert.AreEqual(snapshot,received); }
            }
            snapshot.Version=1; Assert.IsFalse(snapshot.Validate(catalog));
            state.Unequip(EquipmentSlot.RightForearm); Assert.AreEqual(9,state.Get(Characteristic.Intelligence));
        }
        [Test] public void WarmReadsAndDiceResolutionAllocateZeroBytes()
        {
            var state=new EquipmentState(); state.SetClass(Class(3)); state.Equip(Item(EquipmentSlot.Head,1,1,Effect(CheckEffectKind.Bonus,2)));
            int sink=0;
            for(int i=0;i<100;i++) sink+=state.Get(Characteristic.Intelligence)+state.Check(Characteristic.Intelligence,CheckContext.Reading,4,18,12).Total;
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<10000;i++) sink+=state.Get(Characteristic.Intelligence)+state.Check(Characteristic.Intelligence,CheckContext.Reading,4,18,12).Total;
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            Assert.That(allocated,Is.Zero); Assert.That(sink,Is.GreaterThan(0));
        }
        [Test] public void MissingOrDisabledVisualsDoNotAffectStats()
        {
            var go=new GameObject("Headless player");cleanup.Add(go);
            var stats=go.AddComponent<PlayerCharacteristics>(); stats.SetClass(Class(3)); stats.Equipment.Equip(Item(EquipmentSlot.Head,2));
            var wardrobe=go.AddComponent<DarkFantasy.Wardrobe.CharacterWardrobe>(); wardrobe.enabled=false;
            Assert.That(stats.Get(Characteristic.Intelligence),Is.EqualTo(5));
            Object.DestroyImmediate(wardrobe); Assert.That(stats.Get(Characteristic.Intelligence),Is.EqualTo(5));
        }
        [Test] public void StrengthMapsAndClampsWithoutChangingStandaloneDefault()
        {
            Assert.That(HeroStats.ResolveStrength(1,3,.1f,.1f,3),Is.EqualTo(1.3f).Within(.0001));
            Assert.That(HeroStats.ResolveStrength(1,-20,.1f,.1f,3),Is.EqualTo(.1f));
            Assert.That(HeroStats.ResolveStrength(1,100,.1f,.1f,3),Is.EqualTo(3));
        }
        [Test] public void NaturalTotalAndThresholdStayDistinct()
        { var r=DiceCheck.Resolve(18,1,false,false,2,20);Assert.AreEqual(18,r.Natural);Assert.AreEqual(20,r.Total);Assert.IsTrue(r.Success); }
        [TestCase(0,1)] [TestCase(21,1)] [TestCase(1,0)] [TestCase(1,21)]
        public void InvalidDiceRejected(int a,int b)
        { Assert.Throws<ArgumentOutOfRangeException>(()=>DiceCheck.Resolve(a,b,false,false,0,10)); }
        [Test] public void NonfiniteOrDistantInteractionRejected()
        { Assert.IsFalse(EquipmentInteraction.InReach(Vector3.zero,new Vector3(float.NaN,0,0),3));Assert.IsFalse(EquipmentInteraction.InReach(Vector3.zero,Vector3.one*20,3)); }
    }
}
