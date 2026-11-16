using System;
using UnityEngine;

namespace DarkFantasy.UI
{
    public static class EquipmentFocusFraming
    {
        private static readonly HumanBodyBones[] Head = { HumanBodyBones.Head, HumanBodyBones.Neck };
        private static readonly HumanBodyBones[] Torso = { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.Chest, HumanBodyBones.Hips };
        private static readonly HumanBodyBones[] Pants = { HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
        private static readonly HumanBodyBones[] Amulet = { HumanBodyBones.Neck, HumanBodyBones.UpperChest, HumanBodyBones.Chest };
        private static readonly HumanBodyBones[] LeftHand = { HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand };
        private static readonly HumanBodyBones[] RightHand = { HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };

        public static float Blend(float deltaTime, float response)
            => 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) / Mathf.Max(.01f, response));

        public static bool TryBounds(EquipmentHudCell cell, Func<HumanBodyBones, Vector3?> locate,
            float bodyHeight, bool leftHand, out Bounds bounds)
        {
            bounds = default;
            if (!EquipmentHudLayout.IsValid(cell) || locate == null) return false;
            var bones = cell == EquipmentHudCell.Head ? Head : cell == EquipmentHudCell.Torso ? Torso
                : cell == EquipmentHudCell.Pants ? Pants
                : cell == EquipmentHudCell.Amulet ? Amulet : leftHand ? LeftHand : RightHand;
            int count = 0;
            foreach (var bone in bones)
            {
                var point = locate(bone);
                if (!point.HasValue || !Finite(point.Value)) continue;
                if (count++ == 0) bounds = new Bounds(point.Value, Vector3.zero);
                else bounds.Encapsulate(point.Value);
            }
            if (count < 2) return false;
            float padding = Mathf.Max(.08f, bodyHeight * (cell == EquipmentHudCell.Head ? .065f : .045f));
            bounds.Expand(padding * 2);
            return true;
        }

        private static bool Finite(Vector3 point)
            => !float.IsNaN(point.x) && !float.IsInfinity(point.x) && !float.IsNaN(point.y)
                && !float.IsInfinity(point.y) && !float.IsNaN(point.z) && !float.IsInfinity(point.z);
    }
}
