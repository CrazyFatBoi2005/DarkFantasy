using UnityEngine;

namespace DarkFantasy.Items
{
    public enum ItemCategory
    {
        [InspectorName("Unspecified")] Unspecified = 0,
        [InspectorName("Other")] Miscellaneous = 1,
        [InspectorName("Material")] Material = 2,
        [InspectorName("Light source")] LightSource = 3,
        [InspectorName("Document")] Document = 4,
        [InspectorName("Quest item")] QuestItem = 5,
        [InspectorName("Weapon")] Weapon = 6,
        [InspectorName("Tool")] Tool = 7,
        [InspectorName("Container")] Container = 8
    }

    public static class ItemMetadata
    {
        public static string DefaultName(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Material: return "Material";
                case ItemCategory.LightSource: return "Light source";
                case ItemCategory.Document: return "Document";
                case ItemCategory.QuestItem: return "Quest item";
                case ItemCategory.Weapon: return "Weapon";
                case ItemCategory.Tool: return "Tool";
                case ItemCategory.Container: return "Container";
                default: return "Item";
            }
        }
    }
}
