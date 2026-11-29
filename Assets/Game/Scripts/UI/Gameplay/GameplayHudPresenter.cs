using Bindings = DarkFantasy.UI.ControlBindings;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using DarkFantasy.Inspection;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Stealth;
using UnityEngine;

namespace DarkFantasy.UI
{
    [DefaultExecutionOrder(400), DisallowMultipleComponent, RequireComponent(typeof(GameplayHudView))]
    public sealed class GameplayHudPresenter : MonoBehaviour
    {
        [SerializeField, Tooltip("Optional explicit local player; otherwise resolves local network player or MainCamera owner.")]
        private ItemHands player;
        private ItemHands bound;
        private PlayerRagdoll ragdoll;
        private CrawlCapsule crawl;
        private NetPlayer net;
        private ConveyorPlayerInteraction conveyorPlayer;
        private ItemInspectionInput inspection;
        private GameplayHudView view;
        private EquipmentItemPreviewCache preview;
        private HeldItem previewItem;
        private Sprite previewSprite;
        public bool ShowsPickupReticle => view != null && view.ShowsPickupReticle;
        private void Awake() { view = GetComponent<GameplayHudView>(); }
        private void Release()
        {
            if (bound != null && bound.HudPresentationOwner == this) bound.HudPresentationOwner = null;
            ReleasePreview();
            bound = null;
        }
        private void Bind(ItemHands candidate)
        {
            if (candidate == bound) return;
            Release(); bound = candidate;
            ragdoll = bound ? bound.GetComponentInChildren<PlayerRagdoll>() : null;
            crawl = bound ? bound.GetComponent<CrawlCapsule>() : null;
            net = bound ? bound.GetComponent<NetPlayer>() : null;
            conveyorPlayer = bound ? bound.GetComponent<ConveyorPlayerInteraction>() : null;
            inspection = bound ? bound.GetComponent<ItemInspectionInput>() : null;
        }
        private void LateUpdate() => Refresh(DarkFantasy.UI.GameplayCursor.Locked);
        private void Refresh(bool gameplayInputActive)
        {
            var candidate = player;
            if (candidate == null && NetPlayer.Local != null) candidate = NetPlayer.Local.GetComponent<ItemHands>();
            if (candidate == null && Camera.main != null) candidate = Camera.main.GetComponentInParent<ItemHands>();
            Bind(candidate);
            Camera camera = bound ? bound.OwnerViewCamera : null;
            bool visible = view.isActiveAndEnabled && bound != null && camera != null && camera.isActiveAndEnabled
                && camera.transform.IsChildOf(bound.transform) && (net == null || !net.IsSpawned || net.IsOwner)
                && !AdaptiveMainMenu.IsOpen && !GameplayInputGate.Blocks(bound) && gameplayInputActive;
            if (!visible || (bound.HudPresentationOwner != null && bound.HudPresentationOwner != this))
            {
                if (bound != null && bound.HudPresentationOwner == this) bound.HudPresentationOwner = null;
                view.Present(default); return;
            }
            bound.HudPresentationOwner = this;
            var skeleton = bound.GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            var body = GameplayHudModel.ResolveBody((ragdoll != null && ragdoll.Dead) || (skeleton != null && skeleton.AshDead),
                net != null && net.Caught, net != null && net.Escaped, ragdoll != null && ragdoll.Rising,
                ragdoll != null && ragdoll.KnockedDown, crawl != null && crawl.Posture == LowPosture.Crawl,
                crawl != null && crawl.Posture == LowPosture.Crouch);
            bool canAct = bound.isActiveAndEnabled && Time.timeScale > 0f && DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(bound)
                && (body == HudBodyState.Standing || body == HudBodyState.Crawling || body == HudBodyState.Crouching);
            HeldItem held = bound.Held;
            HeldItem target = canAct ? bound.HudPickupTarget : null;
            // The shared skeleton uses R for its skull; the legacy inspection shortcut only listens without that router.
            var inspect = canAct && inspection != null && (skeleton == null || skeleton.Controls == null)
                && (held == null || held.HandCount == 1) ? inspection.HudTarget : null;
            string key = Bindings.Name(bound.InteractionKey);
            string throwKey = bound.ThrowKey == UnityEngine.InputSystem.Key.None ? key : Bindings.Name(bound.ThrowKey);
            var inspectHeld = inspect ? inspect.GetComponent<HeldItem>() : null;
            var map = bound.GetComponent<DarkFantasy.Map.PlayerMapView>();
            var model = new GameplayHudModel
            {
                Visible = true, Body = body, CanPickup = target != null, HeldIcon = PreviewFor(held),
                MapAction = map && map.CanShowHint ? Bindings.Name(map.ToggleKey) + " — Map" : "",
                Target = GameplayHudModel.SafeItemName(target ? target : inspectHeld),
                PrimaryKey = target ? key : inspect != null ? Bindings.Name(Bindings.KeyFor(Bindings.Action.Inspect, UnityEngine.InputSystem.Key.R)) : "",
                PrimaryVerb = target ? "take" : inspect != null ? "inspect" : "",
                SecondaryKey = target != null && inspect != null ? Bindings.Name(Bindings.KeyFor(Bindings.Action.Inspect, UnityEngine.InputSystem.Key.R)) : "",
                SecondaryVerb = target != null && inspect != null ? "inspect" : "",
                Held = held ? GameplayHudModel.SafeItemName(held) : "",
                HeldKey = !canAct || !held ? "" : (bound.IsChargingThrow || held.IsBulkyThrowable ? throwKey : key),
                HeldVerb = !canAct || !held ? "" : bound.IsChargingThrow
                    ? "release to throw" : held.IsBulkyThrowable ? "release" : "put down",
                Message = canAct ? bound.HudMessage : ""
            };
            var level = conveyorPlayer ? conveyorPlayer.Level : null;
            if (level && !level.PartyFailurePlaying && !WindowRouter.HasOpenWindows && level.ShowsMicrophoneHint(bound.transform))
            {
                model.MicrophoneMuted = !level.MicrophoneActive;
                model.MicrophoneAction = model.MicrophoneMuted ? "Off" : "On";
                model.MicrophoneKey = Bindings.Name(Bindings.KeyFor(Bindings.Action.Microphone, UnityEngine.InputSystem.Key.P));
                model.MicrophoneLevel = level.MicrophoneLevel;
                model.MicrophoneThreshold = level.MicrophoneThreshold;
            }
            if (crawl != null && crawl.StandBlocked) model.Message = "Not enough room to stand up";
            view.Present(model);
        }
        private Sprite PreviewFor(HeldItem item)
        {
            if (!GameplayHudModel.CanPreview(item)) { ReleasePreview(); return null; }
            if (previewItem == item) return previewSprite;
            ReleasePreview();
            // A HUD needs only the current object; do not retain every item picked up during a session.
            preview = new EquipmentItemPreviewCache();
            previewItem = item;
            previewSprite = preview.Get(item.gameObject);
            return previewSprite;
        }
        private void ReleasePreview()
        {
            preview?.Dispose(); preview = null; previewItem = null; previewSprite = null;
        }
        private void OnDisable() { Release(); if (view != null) view.Present(default); }
        private void OnDestroy() { Release(); }
    }
}
