using DarkFantasy.Equipment;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Checks
{
    [RequireComponent(typeof(ImmersiveDiceCheck), typeof(PlayerCharacteristics))]
    public sealed class DiceCheckDemo : MonoBehaviour
    {
        [SerializeField] private Characteristic characteristic = Characteristic.Charisma;
        [SerializeField] private CheckContext context = CheckContext.Social;
        [SerializeField, Range(1, 30)] private int difficulty = 12;
        private ImmersiveDiceCheck presentation;
        private PlayerCharacteristics stats;
        private DiceCheckResult last;
        private bool hasResult;
        private void Awake() { presentation = GetComponent<ImmersiveDiceCheck>(); stats = GetComponent<PlayerCharacteristics>(); }
        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) Roll();
        }
        public bool Roll()
        {
            if (presentation == null || presentation.IsPresenting) return false;
            // This lab explicitly owns local randomness. Gameplay must resolve on its authority first.
            last = stats.Check(characteristic, context, Random.Range(1, 21), Random.Range(1, 21), difficulty);
            hasResult = true;
            return presentation.TryPresent(characteristic, last);
        }
        private void OnGUI()
        {
            if (presentation == null || presentation.IsPresenting) return;
            GUILayout.BeginArea(new Rect(24, 24, 440, 260), GUI.skin.box);
            GUILayout.Label("ПРОВЕРКА — ВНУТРЕННИЙ ВЗГЛЯД");
            GUILayout.Label("Персонаж закрывает глаза и собирается с мыслями.");
            characteristic = (Characteristic)GUILayout.SelectionGrid((int)characteristic,
                new[] { "СИЛ", "ЛОВ", "ТЕЛ", "ИНТ", "МУД", "ХАР" }, 6);
            context = characteristic == Characteristic.Charisma ? CheckContext.Social : characteristic == Characteristic.Intelligence ? CheckContext.Reading : CheckContext.General;
            GUILayout.Label("Характеристика: " + stats.Get(characteristic) + "    Сложность: " + difficulty);
            if (GUILayout.Button("Закрыть глаза и бросить d20  [Пробел]")) Roll();
            if (hasResult) GUILayout.Label("Последний результат: " + last.Total + " / " + last.Difficulty + (last.Success ? " — успех" : " — неудача"));
            GUILayout.Label("Локальная лаборатория. Esc прерывает показ, но не меняет результат.");
            GUILayout.EndArea();
        }
    }
}
