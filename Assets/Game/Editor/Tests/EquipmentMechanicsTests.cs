using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Wardrobe;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public class EquipmentMechanicsTests
    {
        private readonly List<Object> cleanup = new List<Object>();
        private T Track<T>(T value) where T : Object { cleanup.Add(value); return value; }
        private GameObject Go(string name) => Track(new GameObject(name));
        private PlayerCharacteristics Player()
        {
            var go = Go("Player");
            foreach (string slot in new[] { "head", "waist", "left-hand", "right-hand", "torso", "body" })
            { var socket = new GameObject(slot); socket.transform.SetParent(go.transform); socket.AddComponent<WardrobeSocket>().SlotId = slot; }
            var wardrobe = go.AddComponent<CharacterWardrobe>(); wardrobe.ModelRoot = go.transform;
            var stats = go.AddComponent<PlayerCharacteristics>(); stats.BindWardrobe(wardrobe); return stats;
        }
        private ClassDefinition Class(int intelligence)
        {
            var definition = Track(ScriptableObject.CreateInstance<ClassDefinition>());
            var so = new SerializedObject(definition); so.FindProperty("modifiers").FindPropertyRelative("intelligence").intValue = intelligence;
            so.ApplyModifiedPropertiesWithoutUndo(); return definition;
        }
        private WardrobeItem Item(string slot, EquipmentType type, int intelligence, params EquipmentEffect[] effects)
        {
            var item = Track(ScriptableObject.CreateInstance<WardrobeItem>());
            item.SlotId = slot; item.Prefab = Go("Visual");
            var so = new SerializedObject(item); so.FindProperty("itemType").enumValueIndex = (int)type;
            so.FindProperty("modifiers").FindPropertyRelative("intelligence").intValue = intelligence;
            var array = so.FindProperty("effects"); array.arraySize = effects.Length;
            for (int i = 0; i < effects.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = effects[i];
            so.ApplyModifiedPropertiesWithoutUndo(); return item;
        }
        private EquipmentEffect Effect(CheckEffectKind kind, int amount = 0)
        {
            var effect = Track(ScriptableObject.CreateInstance<EquipmentEffect>());
            var so = new SerializedObject(effect); so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("amount").intValue = amount; so.ApplyModifiedPropertiesWithoutUndo(); return effect;
        }
        [TearDown] public void Clear()
        { for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]); cleanup.Clear(); }

        [TestCase("head", EquipmentType.Headwear, true)]
        [TestCase("head", EquipmentType.Gloves, false)]
        [TestCase("left-hand", EquipmentType.Gloves, true)]
        [TestCase("right-foot", EquipmentType.Footwear, true)]
        [TestCase("waist", EquipmentType.Belt, true)]
        [TestCase("torso", EquipmentType.Garment, true)]
        [TestCase("arbitrary", EquipmentType.Unspecified, false)]
        [TestCase("head", EquipmentType.Unspecified, true)]
        [TestCase("head", (EquipmentType)999, false)]
        public void SlotCompatibility(string slot, EquipmentType type, bool expected)
        { Assert.That(EquipmentRules.IsCompatible(slot, type), Is.EqualTo(expected)); }

        [Test] public void ReplacementRemovalAndClassChangesNeverAccumulate()
        {
            var player = Player(); player.SetClass(Class(3));
            var first = Item("head", EquipmentType.Headwear, 1);
            var second = Item("head", EquipmentType.Headwear, 2);
            Assert.That(player.Wardrobe.Equip(first), Is.True);
            Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(4));
            for (int i = 0; i < 4; i++) Assert.That(player.Wardrobe.Equip(second), Is.True);
            Assert.That(player.Wardrobe.GetEquippedItems().Count, Is.EqualTo(1));
            Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(5));
            player.SetClass(Class(1)); Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(3));
            Assert.That(player.Wardrobe.Unequip("head"), Is.True);
            Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(1));
        }
        [Test] public void InvalidTypeLeavesExistingVisualAndStatsIntact()
        {
            var player = Player(); player.Wardrobe.Equip(Item("head", EquipmentType.Headwear, 1));
            var old = player.Wardrobe.GetEquippedInstance("head");
            Assert.That(player.Wardrobe.Equip(Item("head", EquipmentType.Gloves, 99)), Is.False);
            Assert.That(player.Wardrobe.GetEquippedInstance("head"), Is.SameAs(old));
            Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(1));
        }
        [Test] public void SharedAssetsDoNotSharePlayerState()
        {
            var a = Player(); var b = Player(); var definition = Class(3);
            a.SetClass(definition); b.SetClass(definition);
            var hat = Item("head", EquipmentType.Headwear, 2);
            a.Wardrobe.Equip(hat); b.Wardrobe.Equip(hat); a.Wardrobe.UnequipAll();
            Assert.That(a.Get(Characteristic.Intelligence), Is.EqualTo(3));
            Assert.That(b.Get(Characteristic.Intelligence), Is.EqualTo(5));
            Assert.That(definition.Get(Characteristic.Intelligence), Is.EqualTo(3));
        }
        [Test] public void AliasesShareOneSlotAndDisabledWardrobeContributesNothing()
        {
            var player = Player(); player.Wardrobe.Equip(Item("body", EquipmentType.Garment, 1));
            player.Wardrobe.Equip(Item("torso", EquipmentType.Garment, 2));
            Assert.That(player.Wardrobe.GetEquippedItems().Count, Is.EqualTo(1));
            Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(2));
            player.Wardrobe.enabled = false; Assert.That(player.Get(Characteristic.Intelligence), Is.Zero);
            player.Wardrobe.enabled = true; Assert.That(player.Get(Characteristic.Intelligence), Is.EqualTo(2));
            player.Wardrobe.Unequip("body"); Assert.That(player.Get(Characteristic.Intelligence), Is.Zero);
        }
        [Test] public void ConditionalEffectsStackAcrossItemsButNotRepeatedReferences()
        {
            var player = Player(); var bonus = Effect(CheckEffectKind.Bonus, 2);
            player.Wardrobe.Equip(Item("head", EquipmentType.Headwear, 1, bonus, bonus));
            player.Wardrobe.Equip(Item("waist", EquipmentType.Belt, -1, bonus));
            Assert.That(player.Check(Characteristic.Intelligence, CheckContext.Reading, 10, 20, 12).Total, Is.EqualTo(14));
            Assert.That(player.Check(Characteristic.Intelligence, CheckContext.Identification, 10, 20, 12).Total, Is.EqualTo(10));
            Assert.That(player.Check(Characteristic.Wisdom, CheckContext.Reading, 10, 20, 12).Total, Is.EqualTo(10));
        }
        [Test] public void MultipleAdvantagesDoNotMultiplyAndDisadvantageCancels()
        {
            var player = Player(); var advantage = Effect(CheckEffectKind.Advantage);
            player.Wardrobe.Equip(Item("head", EquipmentType.Headwear, 0, advantage));
            player.Wardrobe.Equip(Item("left-hand", EquipmentType.Gloves, 0, advantage));
            Assert.That(player.Check(Characteristic.Intelligence, CheckContext.Reading, 4, 18, 12).Natural, Is.EqualTo(18));
            player.Wardrobe.Equip(Item("waist", EquipmentType.Belt, 0, Effect(CheckEffectKind.Disadvantage)));
            Assert.That(player.Check(Characteristic.Intelligence, CheckContext.Reading, 4, 18, 12).Natural, Is.EqualTo(4));
        }
        [Test] public void NaturalAndTotalStayDistinctAndThresholdIsInclusive()
        {
            var result = DiceCheck.Resolve(18, 1, false, false, 2, 20);
            Assert.That(result.Natural, Is.EqualTo(18)); Assert.That(result.Total, Is.EqualTo(20)); Assert.That(result.Success, Is.True);
            Assert.That(DiceCheck.Resolve(18, 1, false, true, 2, 20).Natural, Is.EqualTo(1));
        }
        [TestCase(0, 1)] [TestCase(21, 1)] [TestCase(1, 0)] [TestCase(1, 21)]
        public void InvalidDiceRejected(int first, int second)
        { Assert.Throws<ArgumentOutOfRangeException>(() => DiceCheck.Resolve(first, second, false, false, 0, 10)); }
    }
}
