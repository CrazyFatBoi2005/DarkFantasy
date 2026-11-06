using DarkFantasy.Equipment;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.Stealth
{
    public sealed class StealthLabControls : MonoBehaviour
    {
        [SerializeField] private StealthTarget player;
        [SerializeField] private PlayerCharacteristics characteristics;
        [SerializeField] private ClassDefinition strongman;
        [SerializeField] private ClassDefinition rogue;
        private int selectedClass;
        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame && characteristics != null)
            {
                selectedClass = (selectedClass + 1) % 3;
                characteristics.SetClass(selectedClass == 1 ? strongman : selectedClass == 2 ? rogue : null);
            }
        }
        private void OnGUI()
        {
            GUI.Box(new Rect(12, Screen.height - 116, 640, 104), "Лаборатория скрытности");
            GUI.Label(new Rect(24, Screen.height - 90, 620, 25), "Ctrl — красться | F6 — обычный / силач / воришка | F7 — повороты головы");
            GUI.Label(new Rect(24, Screen.height - 65, 620, 25), "F3 — диагностика | Укрытия перекрывают обзор. Красться ≠ быть незамеченным.");
            if (player != null) GUI.Label(new Rect(24, Screen.height - 40, 620, 25),
                (characteristics != null && characteristics.CharacterClass != null ? characteristics.CharacterClass.DisplayName : "Обычный")
                + " | скрытность " + player.Modifier.ToString("+0;-0;0")
                + " | " + (player.IsSneaking ? "крадётся" : "обычное движение"));
        }
    }

}
