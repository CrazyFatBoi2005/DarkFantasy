using DarkFantasy.Wardrobe;
using UnityEngine;

namespace DarkFantasy.WardrobeDemo
{
    /// <summary>Local fitting controls for the isolated native-base accessory scene.</summary>
    public sealed class ClassAccessoriesDemoController : MonoBehaviour
    {
        public CharacterWardrobe Wardrobe;
        public WardrobeItem Hat;
        public WardrobeItem LeftBoot;
        public WardrobeItem RightBoot;
        public WardrobeItem Belt;
        public Camera FittingCamera;
        public Transform Turntable;
        public Vector3 FullViewTarget = new Vector3(0, 1.05f, 0);
        public Vector3 HeadViewTarget = new Vector3(0, 1.65f, 0);
        public float FullViewSize = 1.35f;
        public float HeadViewSize = .68f;
        bool rotating;
        string status = "Вещи надеты. Снимайте по одной и проверяйте посадку со всех сторон.";

        public void ToggleHat() => Toggle(Hat);
        public void ToggleBelt() => Toggle(Belt);
        public void ToggleBoots()
        {
            if (Wardrobe == null) return;
            bool any = Wardrobe.GetEquippedInstance("left-foot") != null || Wardrobe.GetEquippedInstance("right-foot") != null;
            if (any) { Wardrobe.Unequip("left-foot"); Wardrobe.Unequip("right-foot"); status = "Пара ботинок снята."; }
            else { bool ok = Wardrobe.Equip(LeftBoot) && Wardrobe.Equip(RightBoot); status = ok ? "Пара классовых ботинок надета." : Wardrobe.LastError; }
        }
        void Toggle(WardrobeItem item)
        {
            if (Wardrobe == null || item == null) return;
            if (Wardrobe.GetEquippedInstance(item.SlotId) != null) { Wardrobe.Unequip(item.SlotId); status = "Предмет снят."; }
            else status = Wardrobe.Equip(item) ? "Предмет надет." : Wardrobe.LastError;
        }
        public void EquipAll()
        {
            if (Wardrobe == null) return;
            bool ok = true;
            foreach (var item in new[] { Hat, LeftBoot, RightBoot, Belt }) ok &= Wardrobe.Equip(item);
            status = ok ? "Все четыре крепления заняты: шляпа, два ботинка, пояс." : Wardrobe.LastError;
        }
        public void Clear()
        {
            if (Wardrobe != null) Wardrobe.UnequipAll();
            status = "Все вещи сняты. Базовая модель сохранена.";
        }
        public void Turn(float degrees)
        {
            if (Turntable != null) Turntable.Rotate(Vector3.up, degrees, Space.World);
        }
        public void SetHeadView(bool head)
        {
            if (FittingCamera == null) return;
            var target = head ? HeadViewTarget : FullViewTarget;
            FittingCamera.orthographicSize = head ? HeadViewSize : FullViewSize;
            FittingCamera.transform.position = target + new Vector3(2f, .35f, 4f);
            FittingCamera.transform.LookAt(target);
        }
        public void SetFeetView(bool side)
        {
            if (FittingCamera == null) return;
            var target = new Vector3(0, .14f, 0);
            FittingCamera.orthographicSize = .34f;
            FittingCamera.transform.position = target + (side ? new Vector3(4f, .08f, 0) : new Vector3(0, .08f, 4f));
            FittingCamera.transform.LookAt(target);
        }
        void Update() { if (rotating) Turn(30f * Time.deltaTime); }
        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 360, 410), GUI.skin.box);
            GUILayout.Label("Примерочная — Gloom Sprout");
            if (GUILayout.Button("Шляпа: надеть / снять")) ToggleHat();
            if (GUILayout.Button("Пара ботинок: надеть / снять")) ToggleBoots();
            if (GUILayout.Button("Пояс: надеть / снять")) ToggleBelt();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Надеть всё")) EquipAll();
            if (GUILayout.Button("Снять всё")) Clear();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("↶ 45°")) Turn(-45);
            if (GUILayout.Button("45° ↷")) Turn(45);
            GUILayout.EndHorizontal();
            rotating = GUILayout.Toggle(rotating, "Медленно вращать");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Весь персонаж")) SetHeadView(false);
            if (GUILayout.Button("Крупно голова")) SetHeadView(true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Обувь спереди")) SetFeetView(false);
            if (GUILayout.Button("Обувь сбоку")) SetFeetView(true);
            GUILayout.EndHorizontal();
            GUILayout.Space(8); GUILayout.Label(status);
            GUILayout.Label("Это примерка предметов разных классов, не готовый классовый комплект.");
            GUILayout.EndArea();
        }
    }
}
