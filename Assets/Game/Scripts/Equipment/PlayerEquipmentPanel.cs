using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Equipment
{
    [DisallowMultipleComponent]
    public sealed class PlayerEquipmentPanel : MonoBehaviour
    {
        private NetworkEquipment network;
        private PlayerCharacteristics stats;
        private PlayerBodyMover mover;
        private ItemHands hands;
        private bool open, restoreMover, restoreHands;
        private CursorLockMode previousLock;
        private bool previousVisible;
        private Vector2 scroll;
        private string result;
        /// <summary>Hides only the key-hint strip in the bottom left corner while true (a tutorial that teaches the keys itself sets it). Tab keeps working.</summary>
        public bool HintStripSuppressed { get; set; }
        private static readonly string[] Names = { "Сила", "Ловкость", "Телосложение", "Интеллект", "Мудрость", "Харизма" };
        private void Awake()
        {
            network = GetComponent<NetworkEquipment>(); stats = GetComponent<PlayerCharacteristics>();
            mover = GetComponent<PlayerBodyMover>(); hands = GetComponent<ItemHands>();
            network.CheckCompleted += CheckCompleted;
        }
        private void CheckCompleted(DiceCheckResult value) => result = $"d20 {value.Natural} + {value.Modifier} = {value.Total}: {(value.Success ? "успех" : "провал")}";
        private void Update()
        {
            if (!network.IsSpawned || !network.IsOwner) { Close(false); return; }
            var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton && skeleton.Controls && (!skeleton.Local || !skeleton.Controls.CanAct(skeleton))) { Close(true); return; }
            if (AdaptiveMainMenu.IsOpen) { Close(false); return; }
            if (DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this)) { Close(true); return; }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                if (open) Close(true);
                else
                {
                    open = true; previousLock = Cursor.lockState; previousVisible = Cursor.visible;
                    restoreMover = mover != null && mover.enabled; restoreHands = hands != null && hands.enabled;
                    if (mover != null) mover.enabled = false;
                    if (hands != null) hands.enabled = false;
                    Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                }
            }
            if (!open && DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this) && keyboard.fKey.wasPressedThisFrame)
            {
                var camera = hands != null ? hands.OwnerViewCamera : GetComponentInChildren<Camera>();
                if (camera != null && Physics.Raycast(camera.ViewportPointToRay(new Vector3(.5f,.5f,0)), out var hit, 3f))
                {
                    var pickup = hit.collider.GetComponentInParent<EquipmentPickup>();
                    var target = hit.collider.GetComponentInParent<NetworkCheckTarget>();
                    if (pickup != null) network.RequestPickup(pickup);
                    else if (target != null) network.RequestCheck(target);
                }
            }
        }
        public void CloseForMenu() => Close(true);
        private void Close(bool cursor)
        {
            if (!open) return; open = false;
            var player = GetComponent<DarkFantasy.Net.NetPlayer>();
            var ragdoll = GetComponent<PlayerRagdoll>();
            if (mover != null && restoreMover && (player == null || !player.Caught) && (ragdoll == null || !ragdoll.Dead)) mover.enabled = true;
            if (hands != null && restoreHands) hands.enabled = true;
            if (cursor) { Cursor.lockState = previousLock; Cursor.visible = previousVisible; }
        }
        private void OnDisable() => Close(true);
        private void OnDestroy() { if (network != null) network.CheckCompleted -= CheckCompleted; }
        private void OnGUI()
        {
            if (network == null || !network.IsSpawned || !network.IsOwner || AdaptiveMainMenu.IsOpen) return;
            var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton && skeleton.Controls && !skeleton.Local) return;
            if (!open)
            { if (!HintStripSuppressed) GUI.Label(new Rect(18, Screen.height-45, 650, 30), network.HasClass ? "TAB — персонаж и экипировка · F — изучить / подобрать" : "Выберите класс перед выходом: TAB"); return; }
            GUILayout.BeginArea(new Rect(20,20,Mathf.Min(620,Screen.width-40),Screen.height-40), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("ПЕРСОНАЖ И ЭКИПИРОВКА · TAB — закрыть");
            if (!network.Ready) GUILayout.Label(network.LastError ?? "Получаем состояние от хоста…");
            else
            {
                GUILayout.Label("Класс: " + (stats.CharacterClass != null ? stats.CharacterClass.DisplayName : "не выбран"));
                if (network.CanChooseClass)
                {
                    GUILayout.BeginHorizontal();
                    for (int i = 0; i < network.Catalog.ClassCount; i++)
                    { var c = network.Catalog.ClassAt(i); if (GUILayout.Button(c.DisplayName)) network.RequestClass(c.Id); }
                    GUILayout.EndHorizontal();
                }
                for (int i = 0; i < 6; i++) GUILayout.Label($"{Names[i]}: {stats.Get((Characteristic)i):+0;-0;0}");
                GUILayout.Label("Доступные предметы:");
                bool any = false;
                for (int i = 0; i < network.Catalog.ItemCount; i++)
                {
                    var item = network.Catalog.ItemAt(i); if (!network.Snapshot.Owns(item.Id)) continue;
                    any = true;
                    bool equipped = network.Snapshot.Get(item.Slot) == item.Id;
                    if (GUILayout.Button((equipped ? "Снять: " : "Надеть: ") + item.DisplayName))
                    { if (equipped) network.RequestUnequip(item.Slot); else network.RequestEquip(item.Id); }
                }
                if (!any) GUILayout.Label("Пока нет найденных предметов.");
                if (network.LastError != null) GUILayout.Label(network.LastError);
                if (result != null) GUILayout.Label(result);
            }
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }
    }
}
