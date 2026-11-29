using Bindings = DarkFantasy.UI.ControlBindings;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Inspection
{
    [DefaultExecutionOrder(-7900)]
    [RequireComponent(typeof(QuestSheetViewer), typeof(PlayerCharacteristics), typeof(ItemHands))]
    public sealed class ItemInspectionInput : MonoBehaviour
    {
        [SerializeField, Min(.1f)] private float inspectReach = 2.5f;
        private readonly Dictionary<InspectableItem, QuestCopy> personalThoughts = new Dictionary<InspectableItem, QuestCopy>();
        private DarkFantasy.Locomotion.PlayerRagdoll ragdoll;
        private ItemHands hands; private QuestSheetViewer viewer; private PlayerCharacteristics stats;
        private void Awake() { ragdoll = GetComponentInChildren<DarkFantasy.Locomotion.PlayerRagdoll>(); hands = GetComponent<ItemHands>(); viewer = GetComponent<QuestSheetViewer>(); stats = GetComponent<PlayerCharacteristics>(); }
        /// <summary>The item the inspection screen was last opened for. Listeners read this rather than aiming again: once the screen is open the view no longer points at the item.</summary>
        public InspectableItem LastOpened { get; private set; }
        public InspectableItem HudTarget => isActiveAndEnabled && viewer != null && !viewer.IsOpen && CanInspect() ? Target() : null;
        public InspectableItem Target()
        {
            if (hands == null) return null;
            if (hands.Held != null) return hands.Held.GetComponent<InspectableItem>();
            var camera = hands.OwnerViewCamera;
            if (camera && InteractionAim.TryHit(camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), inspectReach,
                transform, IsInspectableSurface, out var hit))
                return hit.collider.GetComponentInParent<InspectableItem>();
            return null;
        }
        private static bool IsInspectableSurface(Collider collider)
        {
            var item = collider.GetComponentInParent<InspectableItem>();
            return item && item.InteractionSurface == collider;
        }

        public bool TryInspect()
        {
            var item = Target(); if (item == null || viewer.IsOpen || !CanInspect()) return false;
            var id = item;
            if (!personalThoughts.TryGetValue(id, out var copy)) { copy = new QuestCopy(); copy.Issue(); }
            string thought = copy.Read(stats.Get(Characteristic.Intelligence), item.Thought);
            if (!viewer.Open(item, thought)) return false;
            personalThoughts[id] = copy; LastOpened = item; return true;
        }
        private bool CanInspect() => DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this) && !DarkFantasy.UI.GameplayInputGate.Blocks(this) && hands != null && hands.OwnerViewCamera != null && (hands.OwnerViewCamera.isActiveAndEnabled || GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.Controls != null) && DarkFantasy.UI.GameplayCursor.Locked && Time.timeScale > 0 && (ragdoll == null || (!ragdoll.Dead && !ragdoll.KnockedDown && !ragdoll.Rising));
        private void Update()
        {
            if (viewer.IsOpen && ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) viewer.RequestClose();
            if (!(GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.Controls) && !viewer.IsOpen && Keyboard.current != null && Keyboard.current[Bindings.KeyFor(Bindings.Action.Inspect, Key.R)].wasPressedThisFrame) TryInspect();
        }
    }
}
