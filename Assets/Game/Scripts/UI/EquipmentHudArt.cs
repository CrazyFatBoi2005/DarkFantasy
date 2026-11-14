using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.UI
{
    public static class EquipmentHudArt
    {
        public const string ResourcePath = "UI/AshenEquipmentAtlas";
        private static Dictionary<string, Sprite> icons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => icons = null;

        public static Sprite Icon(string name)
        {
            if (icons == null)
            {
                icons = new Dictionary<string, Sprite>();
                foreach (var sprite in Resources.LoadAll<Sprite>(ResourcePath)) icons[sprite.name] = sprite;
            }
            return icons.TryGetValue(name, out var result) ? result : null;
        }

        public static Sprite Empty(EquipmentHudCell cell)
        {
            switch (cell)
            {
                case EquipmentHudCell.Head: return Icon("Hood");
                case EquipmentHudCell.Torso: return Icon("Coat");
                case EquipmentHudCell.Bracers: return Icon("Bracers");
                case EquipmentHudCell.Pants: return Icon("Trousers");
                case EquipmentHudCell.Amulet: return Icon("Amulet");
                case EquipmentHudCell.HandPrimary:
                case EquipmentHudCell.HandReserve: return Icon("Hand");
                default: return null;
            }
        }
    }
}