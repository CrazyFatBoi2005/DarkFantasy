using System;
using System.Collections.Generic;
using DarkFantasy.Wardrobe;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    public sealed class ItemMechanicsLab : MonoBehaviour
    {
        [SerializeField] private PlayerCharacteristics[] players = Array.Empty<PlayerCharacteristics>();
        [SerializeField] private ClassDefinition[] classes = Array.Empty<ClassDefinition>();
        [SerializeField] private WardrobeItem[] items = Array.Empty<WardrobeItem>();
        [SerializeField] private int difficulty = 12;
        private int selectedPlayer, statIndex = 3, contextIndex = 1;
        private int firstDie = 10, secondDie = 15;
        private Vector2 scroll;
        private string message = "Выберите класс и экипировку. Каждый персонаж независим.";
        private readonly List<string> breakdown = new List<string>();
        private static readonly string[] StatLabels = { "Сила", "Ловкость", "Телосложение", "Интеллект", "Мудрость", "Харизма" };
        private static readonly string[] ContextLabels = { "Общая", "Чтение", "Опознание", "Наблюдение", "Общение" };

        private void OnGUI()
        {
            float uiScale = Mathf.Clamp(Mathf.Min(Screen.width / 1280f, Screen.height / 900f), .65f, 2f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * uiScale);
            float width = Screen.width * .42f / uiScale - 24;
            GUILayout.BeginArea(new Rect(12, 12, width, Screen.height / uiScale - 24), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("МАСТЕРСКАЯ ПРЕДМЕТОВ · фиксированные слоты");
            if (players.Length == 0) { GUILayout.Label("Нет персонажей"); GUILayout.EndScrollView(); GUILayout.EndArea(); GUI.matrix = previousMatrix; return; }
            selectedPlayer = Mathf.Clamp(selectedPlayer, 0, players.Length - 1);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < players.Length; i++)
                if (GUILayout.Toggle(i == selectedPlayer, $"Игрок {i + 1}", GUI.skin.button) && selectedPlayer != i) { selectedPlayer = i; ClearResult(); }
            GUILayout.EndHorizontal();
            PlayerCharacteristics player = players[selectedPlayer];
            if (player == null) { GUILayout.EndScrollView(); GUILayout.EndArea(); GUI.matrix = previousMatrix; return; }
            GUILayout.Label("Класс: " + (player.CharacterClass != null ? player.CharacterClass.DisplayName : "не выбран"));
            GUILayout.BeginHorizontal();
            foreach (ClassDefinition definition in classes)
                if (definition != null && GUILayout.Button(definition.DisplayName)) { player.SetClass(definition); ClearResult(); }
            GUILayout.EndHorizontal();
            for (int i = 0; i < StatLabels.Length; i++)
            {
                var sources = new List<string>();
                int total = player.Get((Characteristic)i, sources);
                GUILayout.Label($"{StatLabels[i]}: {total:+0;-0;0}   ({string.Join("; ", sources)})");
            }
            GUILayout.Space(6);
            GUILayout.Label("Надеть / заменить в своём слоте:");
            foreach (WardrobeItem item in items)
            {
                if (item == null) continue;
                if (GUILayout.Button($"{item.DisplayName}  [{item.SlotId} / {item.ItemType}]"))
                {
                    bool ok = player.Equipment.Equip(item.Definition);
                    ClearResult();
                    message = ok ? "Надет: " + item.DisplayName : "Предмет не настроен или управляется сервером";
                }
            }
            for (int i = 0; i < EquipmentRules.SlotCount; i++)
            {
                var slot = (EquipmentSlot)i;
                var item = player.Equipment.State.GetItem(slot);
                if (item != null && GUILayout.Button("Снять: " + item.DisplayName)) { player.Equipment.Unequip(slot); ClearResult(); }
            }
            if (GUILayout.Button("Снять всё")) { player.Equipment.Clear(); ClearResult(); }
            GUILayout.Space(6);
            GUILayout.Label("Проверка — отладочный расчёт, не интерфейс знания");
            int newStat = GUILayout.SelectionGrid(statIndex, StatLabels, 3);
            int newContext = GUILayout.SelectionGrid(contextIndex, ContextLabels, 3);
            if (newStat != statIndex || newContext != contextIndex) ClearResult();
            statIndex = newStat; contextIndex = newContext;
            firstDie = Slider("Первый d20", firstDie, 1, 20);
            secondDie = Slider("Второй d20", secondDie, 1, 20);
            difficulty = Slider("Сложность", difficulty, 1, 30);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Проверить заданные кубы")) Roll(player);
            if (GUILayout.Button("Бросить случайно"))
            { firstDie = UnityEngine.Random.Range(1, 21); secondDie = UnityEngine.Random.Range(1, 21); Roll(player); }
            GUILayout.EndHorizontal();
            GUILayout.Label(message);
            foreach (string line in breakdown) GUILayout.Label(line);
            GUILayout.EndScrollView(); GUILayout.EndArea();
            GUI.matrix = previousMatrix;
        }

        private static int Slider(string label, int value, int min, int max)
        { GUILayout.Label($"{label}: {value}"); return Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max)); }

        private void ClearResult() { breakdown.Clear(); message = "Сборка изменена. Выполните новую проверку."; }

        private void Roll(PlayerCharacteristics player)
        {
            breakdown.Clear();
            DiceCheckResult result = player.Check((Characteristic)statIndex, (CheckContext)contextIndex,
                firstDie, secondDie, difficulty, breakdown);
            message = $"Игрок {selectedPlayer + 1}: d20 {result.Natural} + ({result.Modifier}) = {result.Total}; " +
                $"порог {result.Difficulty}: {(result.Success ? "успех" : "провал")}";
        }
    }
}
