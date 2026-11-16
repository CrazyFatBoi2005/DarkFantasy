using System.Collections.Generic;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentFocusFramingTests
    {
        private static readonly Dictionary<HumanBodyBones, Vector3> Rig = new Dictionary<HumanBodyBones, Vector3>
        {
            { HumanBodyBones.Head, new Vector3(0, 1.8f, 0) }, { HumanBodyBones.Neck, new Vector3(0, 1.55f, 0) },
            { HumanBodyBones.LeftUpperArm, new Vector3(-.25f, 1.45f, 0) }, { HumanBodyBones.RightUpperArm, new Vector3(.25f, 1.45f, 0) },
            { HumanBodyBones.Chest, new Vector3(0, 1.3f, 0) }, { HumanBodyBones.UpperChest, new Vector3(0, 1.45f, 0) },
            { HumanBodyBones.Hips, new Vector3(0, .8f, 0) },
            { HumanBodyBones.LeftLowerArm, new Vector3(-.35f, 1.1f, 0) }, { HumanBodyBones.RightLowerArm, new Vector3(.35f, 1.1f, 0) },
            { HumanBodyBones.LeftHand, new Vector3(-.4f, .8f, .1f) }, { HumanBodyBones.RightHand, new Vector3(.4f, .8f, .1f) },
            { HumanBodyBones.LeftUpperLeg, new Vector3(-.1f, .7f, 0) }, { HumanBodyBones.RightUpperLeg, new Vector3(.1f, .7f, 0) },
            { HumanBodyBones.LeftFoot, new Vector3(-.1f, 0, .1f) }, { HumanBodyBones.RightFoot, new Vector3(.1f, 0, .1f) }
        };
        private static Vector3? Locate(HumanBodyBones bone) => Rig.TryGetValue(bone, out var point) ? point : (Vector3?)null;

        [Test] public void HeadTorsoAmuletAndLegFocusFollowTheirAnatomy()
        {
            Assert.That(EquipmentFocusFraming.TryBounds(EquipmentHudCell.Head, Locate, 2, false, out var head), Is.True);
            Assert.That(EquipmentFocusFraming.TryBounds(EquipmentHudCell.Torso, Locate, 2, false, out var torso), Is.True);
            Assert.That(EquipmentFocusFraming.TryBounds(EquipmentHudCell.Amulet, Locate, 2, false, out var amulet), Is.True);
            Assert.That(EquipmentFocusFraming.TryBounds(EquipmentHudCell.Pants, Locate, 2, false, out var pants), Is.True);
            Assert.That(head.center.y, Is.GreaterThan(amulet.center.y));
            Assert.That(amulet.center.y, Is.GreaterThan(torso.center.y));
            Assert.That(torso.center.y, Is.GreaterThan(pants.center.y));
            Assert.That(head.Contains(Rig[HumanBodyBones.Head]), Is.True);
            Assert.That(pants.Contains(Rig[HumanBodyBones.LeftFoot]), Is.True);
            Assert.That(head.Contains(Rig[HumanBodyBones.LeftFoot]), Is.False);
        }
        [TestCase(EquipmentHudCell.HandPrimary)] [TestCase(EquipmentHudCell.HandReserve)] [TestCase(EquipmentHudCell.Bracers)]
        public void HandAndBracersFocusUseTheActualUsableArm(EquipmentHudCell cell)
        {
            EquipmentFocusFraming.TryBounds(cell, Locate, 2, true, out var left);
            EquipmentFocusFraming.TryBounds(cell, Locate, 2, false, out var right);
            Assert.That(left.center.x, Is.LessThan(0)); Assert.That(right.center.x, Is.GreaterThan(0));
        }
        [Test] public void MissingOrInvalidAnatomyCannotCreateAPhantomCloseup()
        {
            Assert.That(EquipmentFocusFraming.TryBounds(EquipmentHudCell.Head, _ => null, 2, false, out _), Is.False);
            Assert.That(EquipmentFocusFraming.TryBounds(EquipmentHudCell.Head, _ => new Vector3(float.NaN, 0, 0), 2, false, out _), Is.False);
            Assert.That(EquipmentFocusFraming.TryBounds((EquipmentHudCell)99, Locate, 2, false, out _), Is.False);
        }
        [Test] public void FocusResponseDoesNotDependOnRenderFrameRate()
        {
            float one = EquipmentFocusFraming.Blend(1f / 30, .085f);
            float half = EquipmentFocusFraming.Blend(1f / 60, .085f);
            Assert.That(1 - (1 - half) * (1 - half), Is.EqualTo(one).Within(.000001f));
            Assert.That(EquipmentFocusFraming.Blend(0, .085f), Is.Zero);
        }
    }
}
