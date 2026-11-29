using System;
using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Stealth;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Adds the real systems the tutorial teaches to a networked player body that does not carry them yet, on every
    /// peer, at runtime: <see cref="StealthTarget"/> (which brings the real <see cref="CrawlCapsule"/> crouch and makes the
    /// body visible to <see cref="NpcVision"/>) and, on the owner, the real item inspection (<see cref="ItemInspectionInput"/>).
    /// It also reports the owner's sneaking state to the server, because the server copy of a remote body has no input
    /// (see <see cref="StealthTarget.SetRemoteSneaking"/>). A body that already has these components is left alone.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CastlePlayerKit : MonoBehaviour
    {
        private const float SneakResendSeconds = .5f;
        private const float RemoteSneakExpirySeconds = 1.5f;

        private NetPlayer net;
        private StealthTarget target;
        private ItemInspectionInput inspection;
        private QuestSheetViewer viewer;
        private PlayerEquipmentPanel panel;
        private bool inspectionReady, lastSent, lastViewerOpen, listenerChecked;
        private CastleTutorialController cursorCapturedFor;
        private PlayerRagdoll ragdoll;
        private float nextSend, remoteUntil;

        /// <summary>Owner side: the inspection screen was opened while looking at this item (or holding it).</summary>
        public static event Action<InspectableItem> LocalInspected;

        public static CastlePlayerKit Install(NetPlayer player)
        {
            if (player == null) return null;
            var kit = player.GetComponent<CastlePlayerKit>();
            return kit != null ? kit : player.gameObject.AddComponent<CastlePlayerKit>();
        }

        private void Awake()
        {
            net = GetComponent<NetPlayer>();
            ragdoll = GetComponent<PlayerRagdoll>();
            target = GetComponent<StealthTarget>();
            if (target == null) target = gameObject.AddComponent<StealthTarget>();
        }

        /// <summary>Server: the owner's reported sneaking state for this body.</summary>
        public void ApplyRemoteSneak(bool sneaking)
        {
            if (target == null) return;
            target.SetRemoteSneaking(sneaking);
            remoteUntil = Time.unscaledTime + RemoteSneakExpirySeconds;
        }

        private void Update()
        {
            if (net == null || !net.IsSpawned || target == null) return;
            if (net.IsOwner) OwnerTick();
            else if (remoteUntil > 0f && Time.unscaledTime > remoteUntil)
            {
                // No report for a while (owner paused or lagging): assume not sneaking rather than a stale "hidden".
                target.SetRemoteSneaking(false); remoteUntil = 0f;
            }
        }

        private void OwnerTick()
        {
            CaptureGameplayCursor();
            if (!inspectionReady) PrepareInspection();
            EnsureListener();
            NameHeldItem();
            UpdateEquipStrip();
            UpdateHandHint();
            if (viewer != null)
            {
                bool open = viewer.IsOpen;
                if (open && !lastViewerOpen && inspection != null)
                {
                    var item = inspection.LastOpened != null ? inspection.LastOpened : inspection.Target();
                    if (item != null) LocalInspected?.Invoke(item);
                }
                lastViewerOpen = open;
            }
            var manager = Unity.Netcode.NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.IsServer) return;
            bool sneaking = target.IsSneaking;
            if (sneaking == lastSent && Time.unscaledTime < nextSend) return;
            lastSent = sneaking; nextSend = Time.unscaledTime + SneakResendSeconds;
            CastleSessionRuntime.Find(manager)?.SendSneak(sneaking);
        }

        private void CaptureGameplayCursor()
        {
            var controller = CastleTutorialController.Instance;
            if (!Application.isFocused || controller == null || !controller.IsSpawned || net.Caught || net.Escaped
                || GameplayInputGate.Blocks(this) || (ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)))
                return;

            bool clicked = Mouse.current?.leftButton.wasPressedThisFrame == true;
            // The network player survives the trip out of the castle and back.
            if (Cursor.lockState != CursorLockMode.Locked && (cursorCapturedFor != controller || clicked))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (Cursor.lockState == CursorLockMode.Locked) cursorCapturedFor = controller;
        }

        /// <summary>A body whose camera has no AudioListener (the composed lab player) would leave the scene deaf and spam a warning every frame.</summary>
        private void EnsureListener()
        {
            if (listenerChecked) return;
            listenerChecked = true;
            var cameraInBody = GetComponentInChildren<Camera>(true);
            if (cameraInBody != null && GetComponentInChildren<AudioListener>(true) == null) cameraInBody.gameObject.AddComponent<AudioListener>();
        }

        /// <summary>
        /// In the castle the necromancer names what the player holds: the knowledge system would show the starting torch as "Неизвестный предмет"
        /// (an unidentified item), which would only confuse the first lesson.
        /// </summary>
        private void NameHeldItem()
        {
            var hands = GetComponent<ItemHands>();
            var held = hands != null ? hands.Held : null;
            var identity = held != null ? held.GetComponent<DarkFantasy.Knowledge.ItemIdentity>() : null;
            if (identity == null || identity.IsKnown) return;
            if (!string.IsNullOrEmpty(identity.ItemId)) DarkFantasy.Knowledge.KnowledgeRegistry.Instance.MarkKnown(identity.ItemId);
            if (!identity.IsKnown) identity.SetKnown(true);
        }

        /// <summary>
        /// The hub's equipment panel draws its own key strip ("TAB - ... · F - ...", or "choose a class before leaving: TAB") in the bottom left
        /// corner. In the corridors it would contradict the lessons (F is the dialogue key there, the class is taught inside the equip lesson), so it
        /// is hidden while the player owns a corridor, until the equip lesson starts (the first item is bought and the player has left the orb).
        /// </summary>
        private void UpdateEquipStrip()
        {
            if (panel == null) panel = GetComponent<PlayerEquipmentPanel>();
            if (panel == null) return;
            var manager = Unity.Netcode.NetworkManager.Singleton;
            var controller = CastleTutorialController.Instance;
            bool live = manager != null && manager.IsListening && controller != null && controller.IsSpawned;
            if (!live) { panel.HintStripSuppressed = false; return; }
            ulong id = manager.LocalClientId;
            bool lessonStarted = controller.HasFirstPick(id) && !controller.OrbContains(id);
            panel.HintStripSuppressed = controller.CorridorOf(id) >= 0 && !lessonStarted;
        }

        /// <summary>
        /// Near the stone, with the hand holding something else (the starting torch), says how to free the hand. Shown only while the hand really is
        /// occupied: the server cannot see a remote hand, so this is the owner's own check against its own <see cref="ItemHands"/>.
        /// </summary>
        private void UpdateHandHint()
        {
            var controller = CastleTutorialController.Instance;
            var manager = Unity.Netcode.NetworkManager.Singleton;
            if (controller == null || !controller.IsSpawned || manager == null || !manager.IsListening) return;
            ulong id = manager.LocalClientId;
            int corridor = controller.CorridorOf(id);
            if (corridor < 0 || controller.StepDone(id, TutorialStep.PickupThrow)) return;
            var hands = GetComponent<ItemHands>();
            var held = hands != null ? hands.Held : null;
            if (held == null || held.GetComponentInParent<TutorialStoneTracker>() != null) return;       // empty hand, or it already holds the stone
            var obstacle = controller.FindObstacle(corridor, TutorialStep.PickupThrow) as PickupThrowObstacle;
            var stone = obstacle != null && obstacle.Tracker != null ? obstacle.Tracker.transform : null;
            if (stone == null) return;
            Vector3 d = transform.position - stone.position;
            if (new Vector2(d.x, d.z).sqrMagnitude > HandHintRadius * HandHintRadius) return;
            CastleHud.ShowContext(CastleHintLines.HandBusy(CastleControls.Current()));
        }

        private const float HandHintRadius = 4.5f;

        private void PrepareInspection()
        {
            inspectionReady = true;
            var hands = GetComponent<ItemHands>();
            if (hands == null || GetComponent<PlayerCharacteristics>() == null) return;
            inspection = GetComponent<ItemInspectionInput>();
            viewer = GetComponent<QuestSheetViewer>();
            if (inspection != null) { if (viewer == null) viewer = GetComponent<QuestSheetViewer>(); return; } // the body already has it, configured
            inspection = gameObject.AddComponent<ItemInspectionInput>();   // RequireComponent adds the viewer
            viewer = GetComponent<QuestSheetViewer>();
            if (viewer != null) viewer.Configure(GetComponent<PlayerBodyMover>(), hands);
        }
    }
}
