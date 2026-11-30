using Bindings = DarkFantasy.UI.ControlBindings;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Map;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Equipment
{
    [DefaultExecutionOrder(-7000), DisallowMultipleComponent]
    public sealed class PlayerEquipmentPanel : MonoBehaviour, IUiWindow
    {
        [Header("Window updates")]
        [SerializeField, Min(.02f)] private float refreshInterval = .1f;
        [Tooltip("UI wait only; timeout never changes authoritative equipment.")]
        [SerializeField, Min(.1f)] private float confirmationTimeout = 5f;
        [Header("Existing world interaction")]
        [SerializeField, Min(.1f)] private float interactionReach = 3f;
        private NetworkEquipment network;
        private EquipmentWindowBinding binding;
        private EquipmentWindowView view;
        private EquipmentWorldView worldView;
        private HandItemLoadout handLoadout;
        private bool open, dirty;
        private double nextRefresh;
        private EquipmentWindowData last;
        public bool IsOpen => open;
        public Component AimedTarget { get; private set; }
        public bool HintStripSuppressed { get; set; }

        private void Awake()
        {
            network = GetComponent<NetworkEquipment>();
            if (GetComponent<ItemHands>() != null)
            {
                handLoadout = GetComponent<HandItemLoadout>();
                if (handLoadout == null) handLoadout = gameObject.AddComponent<HandItemLoadout>();
                handLoadout.Changed += HandChanged;
            }
            binding = new EquipmentWindowBinding(network, GetComponent<PlayerCharacteristics>(), handLoadout);
            if (network != null) network.CheckCompleted += CheckCompleted;
        }

        private void HandChanged() { dirty = true; }

        private void CheckCompleted(DiceCheckResult value) { binding.SetCheckResult(value); dirty = true; }

        public bool OpenWindow()
        {
            if (open || !isActiveAndEnabled || !CanUseWindow() || WindowRouter.HasOpenWindows || GameplayInputGate.IsBlocked)
                return false;
            if (view == null)
            {
                var root = new GameObject("Equipment Presentation");
                root.transform.SetParent(transform, false);
                view = root.AddComponent<EquipmentWindowView>();
                view.Build(CloseWindow);
            }
            if (worldView == null) worldView = gameObject.AddComponent<EquipmentWorldView>();
            view.Show(true);
            open = true;
            dirty = true;
            WindowRouter.Open(this, this);
            Refresh();
            return true;
        }

        private bool CanUseWindow()
        {
            if (binding == null || !binding.IsLocal || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this)) return false;
            var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton && skeleton.Controls && (!skeleton.Local || !skeleton.Controls.CanAct(skeleton))) return false;
            var player = GetComponent<DarkFantasy.Net.NetPlayer>();
            var body = GetComponentInChildren<PlayerRagdoll>();
            return (player == null || (!player.Caught && !player.Escaped))
                && (body == null || (!body.Dead && !body.KnockedDown && !body.Rising));
        }

        private void Update()
        {
            AimedTarget = null;
            if (!CanUseWindow()) { CloseWindow(); return; }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[Bindings.KeyFor(Bindings.Action.Equipment, Key.Tab)].wasPressedThisFrame)
            {
                if (open && WindowRouter.IsTop(this)) CloseWindow();
                else if (!open) OpenWindow();
            }
            if (open)
            {
                if (worldView != null && view != null)
                {
                    worldView.SetSubjectViewport(view.SubjectViewportX, view.SubjectViewportWidth);
                    worldView.SetPortraitViewport(view.PortraitLogicalSize);
                    worldView.SetFocus(view.CameraFocus);
                }
                if (dirty || Time.unscaledTimeAsDouble >= nextRefresh) Refresh();
                return;
            }
            if (!network || !network.IsSpawned || !network.Ready
                || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this)
                || GameplayInputGate.Blocks(this) || !GameplayCursor.Locked) return;
            var camera = GetComponentInChildren<Camera>();
            if (!camera || !camera.isActiveAndEnabled
                || !InteractionAim.TryHit(camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f)),
                    interactionReach, transform, collider => !collider.isTrigger && (collider.GetComponentInParent<EquipmentPickup>()
                        || collider.GetComponentInParent<NetworkCheckTarget>()), out var hit)) return;
            var pickup = hit.collider.GetComponentInParent<EquipmentPickup>();
            var target = hit.collider.GetComponentInParent<NetworkCheckTarget>();
            if (pickup && pickup.CanPreview(network)) AimedTarget = pickup;
            else if (target && target.CanPreview(network)) AimedTarget = target;
            if (keyboard == null || !keyboard[Bindings.KeyFor(Bindings.Action.Take, Key.F)].wasPressedThisFrame)
                return;
            if (AimedTarget is EquipmentPickup item && network.RequestPickup(item)
                || AimedTarget is NetworkCheckTarget check && network.RequestCheck(check))
                GetComponent<ItemHands>()?.ConsumeInteractionPress();
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTimeAsDouble + refreshInterval;
            var data = binding.Read(Time.unscaledTimeAsDouble);
            if (dirty || last == null || data.Revision != last.Revision || data.Ready != last.Ready ||
                data.Pending != last.Pending || EquipmentHudLayout.HandsChanged(last, data) ||
                data.Error != last.Error || data.Result != last.Result)
            {
                view.Render(data, id => Equip(id), slot => Unequip(slot), index => ActivateHand(index), binding.Icon, binding.HandIcon);
                if (worldView != null) worldView.Reframe();
                last = data;
                dirty = false;
            }
        }
        public bool ActivateHand(int index)
        {
            if (!open || !WindowRouter.IsTop(this)) return false;
            bool changed = binding.ActivateHand(index);
            if (changed) UiAudio.Play(UiCue.Equip, .27f);
            dirty = true;
            return changed;
        }
        public bool Equip(ushort id)
        {
            if (!open || !WindowRouter.IsTop(this)) return false;
            bool sent = binding.Equip(id, Time.unscaledTimeAsDouble, confirmationTimeout);
            dirty = true; return sent;
        }
        public bool Unequip(EquipmentSlot slot)
        {
            if (!open || !WindowRouter.IsTop(this)) return false;
            bool sent = binding.Unequip(slot, Time.unscaledTimeAsDouble, confirmationTimeout);
            dirty = true; return sent;
        }
        public void SetWindowFocus(bool focused)
        {
            if (view != null) view.SetFocused(focused);
            if (worldView == null) return;
            if (!focused || !open) { worldView.Close(); return; }
            var hands = GetComponent<ItemHands>();
            var eye = hands != null ? hands.OwnerViewCamera : GetComponentInChildren<Camera>();
            worldView.SetSubjectViewport(view.SubjectViewportX, view.SubjectViewportWidth);
            worldView.SetPortraitViewport(view.PortraitLogicalSize);
            worldView.Open(transform, eye, texture => { if (view != null) view.SetWorldTexture(texture); }, CloseWindow, texture => { if (view != null) view.SetPortraitTexture(texture); });
        }
        public void HandleBack() { if (view == null || !view.Back()) CloseWindow(); }
        public void CloseForMenu() => CloseWindow();
        public void CloseWindow()
        {
            if (!open) return;
            open = false;
            if (worldView != null) worldView.Close();
            if (view != null) view.Show(false);
            binding?.ReleasePreviews();
            WindowRouter.Close(this);
        }
        private void OnDisable() { AimedTarget = null; prefabUi?.Hide(); CloseWindow(); }
        private void OnDestroy()
        {prefabUi?.Dispose();
            CloseWindow();
            binding?.Dispose();
            if (network != null) network.CheckCompleted -= CheckCompleted;
            if (handLoadout != null) handLoadout.Changed -= HandChanged;
        }
        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("PlayerEquipmentPanel",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            if (HintStripSuppressed || open || binding == null || !binding.IsLocal || GameplayInputGate.Blocks(this)) return;
            if (PlayerMapView.Blocks(this)) return;
            var hands = GetComponent<DarkFantasy.Items.ItemHands>();
            if (hands != null && hands.HudPresentationOwner != null) return;
            string equip=Bindings.Name(Bindings.KeyFor(Bindings.Action.Equipment,Key.Tab));
            string take=Bindings.Name(Bindings.KeyFor(Bindings.Action.Take,Key.F));
            prefabUi.Label("line-1",new Rect(18, uiHeight - 45, 650, 30),network.HasClass
                ? equip+UiLanguage.Text(" — персонаж и экипировка · "," — character and equipment · ")+take+UiLanguage.Text(" — осмотреть / подобрать"," — inspect / pick up")
                : UiLanguage.Text("Класс назначается перед входом · ","Class is assigned before entering the hub · ")+equip+UiLanguage.Text(" — экипировка"," — equipment"),"Hud",false);

            }
            finally{prefabUi.End();}
        }
    }
}
