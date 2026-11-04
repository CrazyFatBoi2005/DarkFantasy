using UnityEngine;

namespace DarkFantasy.Items
{
    public enum ItemCategory
    {
        [InspectorName("Не указан")] Unspecified = 0,
        [InspectorName("Прочее")] Miscellaneous = 1,
        [InspectorName("Материал")] Material = 2,
        [InspectorName("Источник света")] LightSource = 3,
        [InspectorName("Документ")] Document = 4,
        [InspectorName("Квестовый предмет")] QuestItem = 5,
        [InspectorName("Оружие")] Weapon = 6,
        [InspectorName("Инструмент")] Tool = 7,
        [InspectorName("Ёмкость")] Container = 8
    }

    public static class ItemMetadata
    {
        public static string DefaultName(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Material: return "Материал";
                case ItemCategory.LightSource: return "Источник света";
                case ItemCategory.Document: return "Документ";
                case ItemCategory.QuestItem: return "Квестовый предмет";
                case ItemCategory.Weapon: return "Оружие";
                case ItemCategory.Tool: return "Инструмент";
                case ItemCategory.Container: return "Ёмкость";
                default: return "Предмет";
            }
        }
    }
}
