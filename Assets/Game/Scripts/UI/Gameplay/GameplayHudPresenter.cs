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
        private ItemInspectionInput inspection;
        private GameplayHudView view;
        private void Awake() { view = GetComponent<GameplayHudView>(); }
        private void Release()
        {
            if (bound != null && bound.HudPresentationOwner == this) bound.HudPresentationOwner = null;
            bound = null;
        }
        private void Bind(ItemHands candidate)
        {
            if (candidate == bound) return;
            Release(); bound = candidate;
            ragdoll = bound ? bound.GetComponentInChildren<PlayerRagdoll>() : null;
            crawl = bound ? bound.GetComponent<CrawlCapsule>() : null;
            net = bound ? bound.GetComponent<NetPlayer>() : null;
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
                && !AdaptiveMainMenu.IsOpen && gameplayInputActive;
            if (!visible || (bound.HudPresentationOwner != null && bound.HudPresentationOwner != this))
            {
                if (bound != null && bound.HudPresentationOwner == this) bound.HudPresentationOwner = null;
                view.Present(default); return;
            }
            bound.HudPresentationOwner = this;
            var body = GameplayHudModel.ResolveBody(ragdoll != null && ragdoll.Dead,
                net != null && net.Caught, net != null && net.Escaped, ragdoll != null && ragdoll.Rising,
                ragdoll != null && ragdoll.KnockedDown, crawl != null && crawl.IsLowered);
            bool canAct = bound.isActiveAndEnabled && Time.timeScale > 0f
                && (body == HudBodyState.Standing || body == HudBodyState.Crawling);
            HeldItem held = bound.Held;
            HeldItem target = canAct ? bound.HudPickupTarget : null;
            var inspect = canAct && inspection != null && (held == null || held.HandCount == 1) ? inspection.HudTarget : null;
            string key = bound.InteractionKey.ToString();
            string throwKey = bound.ThrowKey == UnityEngine.InputSystem.Key.None ? key : bound.ThrowKey.ToString();
            string action = target ? key + " — взять" : "";
            if (inspect != null) action += (action.Length > 0 ? " · " : "") + "R — осмотреть";
            var inspectHeld = inspect ? inspect.GetComponent<HeldItem>() : null;
            var model = new GameplayHudModel
            {
                Visible = true, Body = body,
                Target = GameplayHudModel.SafeItemName(target ? target : inspectHeld), Action = action,
                Held = held ? GameplayHudModel.SafeItemName(held) : "Пусто",
                Hands = held && held.HandCount == 2 ? "ОБЕ РУКИ" : "ПРАВАЯ РУКА",
                HeldAction = !canAct || !held ? "" : held.IsBulkyThrowable
                    ? (bound.IsChargingThrow ? "Отпустить " + throwKey + " — бросить" : throwKey + " — отпустить · удерживать " + throwKey + " — бросить")
                    : held.UsesHeavyPlacement
                    ? key + " — поставить\nКолесо — поворот · R — наклон"
                    : bound.IsChargingThrow ? "Отпустить " + throwKey + " — бросить"
                    : bound.ThrowKey != UnityEngine.InputSystem.Key.None ? throwKey + " — бросить · Ctrl — ползать"
                    : key + " — положить\nУдерживать " + key + " — бросить",
                Message = canAct ? bound.HudMessage : ""
            };
            if (crawl != null && crawl.StandBlocked) model.Message = "Недостаточно места, чтобы встать";
            view.Present(model);
        }
        private void OnDisable() { Release(); if (view != null) view.Present(default); }
        private void OnDestroy() { Release(); }
    }
}
