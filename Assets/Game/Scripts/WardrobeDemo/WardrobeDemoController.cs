using DarkFantasy.Wardrobe;
using UnityEngine;

namespace DarkFantasy.WardrobeDemo
{
    /// <summary>Only the isolated demo scene uses this fitting-panel control.</summary>
    public sealed class WardrobeDemoController : MonoBehaviour
    {
        public CharacterWardrobe ZombieWardrobe;
        public CharacterWardrobe GenericWardrobe;
        public WardrobeItem[] DefaultItems;
        public WardrobeItem AlternateHat;

        private Transform zombieModel;
        private Transform genericModel;
        private bool transferred;
        private bool alternate;
        private string status = "Один набор вещей подходит к двум разным наборам точек.";

        private void Awake()
        {
            zombieModel = ZombieWardrobe != null ? ZombieWardrobe.ModelRoot : null;
            genericModel = GenericWardrobe != null ? GenericWardrobe.ModelRoot : null;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12,12,420,260),GUI.skin.box);
            GUILayout.Label("Гардероб — проверка креплений");
            if (GUILayout.Button("Сменить шапку")) ToggleHat();
            if (GUILayout.Button("Снять все вещи")) Clear();
            if (GUILayout.Button("Надеть тестовый набор")) Restore();
            if (GUILayout.Button(transferred ? "Вернуть набор исходной модели" : "Перенести набор на манекен")) Transfer();
            GUILayout.Space(8);GUILayout.Label(status);
            GUILayout.EndArea();
        }

        public void ToggleHat()
        {
            if (ZombieWardrobe == null || AlternateHat == null) return;
            alternate = !alternate;
            WardrobeItem chosen = AlternateHat;
            if (!alternate && DefaultItems != null)
                foreach (var item in DefaultItems) if (item != null && item.SlotId == "head") { chosen = item; break; }
            bool ok = ZombieWardrobe.Equip(chosen);
            if (!transferred && GenericWardrobe != null) ok &= GenericWardrobe.Equip(chosen);
            status = ok ? "Шапка заменена; предыдущая снята." : "Не удалось сменить шапку: " + ZombieWardrobe.LastError;
        }

        public void Clear()
        {
            if (ZombieWardrobe != null) ZombieWardrobe.UnequipAll();
            if (GenericWardrobe != null) GenericWardrobe.UnequipAll();
            status = "Вещи сняты. Тело и кости не изменены.";
        }

        public void Restore()
        {
            if (ZombieWardrobe == null || GenericWardrobe == null) return;
            if (transferred && !ZombieWardrobe.Rebind(zombieModel)) { status = ZombieWardrobe.LastError; return; }
            transferred = false; alternate = false;
            ZombieWardrobe.UnequipAll();GenericWardrobe.UnequipAll();
            bool ok = true;
            if (DefaultItems != null)
                foreach (var item in DefaultItems)
                    if (item != null) { ok &= ZombieWardrobe.Equip(item); ok &= GenericWardrobe.Equip(item); }
            status = ok ? "Тестовый набор надет на обе базы." : "У одной из баз не хватает точки крепления.";
        }

        public void Transfer()
        {
            if (ZombieWardrobe == null || GenericWardrobe == null) return;
            if (!transferred) GenericWardrobe.UnequipAll();
            bool ok = ZombieWardrobe.Rebind(transferred ? zombieModel : genericModel);
            if (ok) transferred = !transferred;
            status = ok ? "Те же вещи перенесены на другие точки крепления." : "Перенос отменён: " + ZombieWardrobe.LastError;
        }
    }
}
