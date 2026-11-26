using DarkFantasy.Items;
using DarkFantasy.EventFocus;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    public interface IArtifactInputReceiver
    {
        void BeginUse(ArtifactUseMode mode, Ray aim);
        void ContinueUse(Ray aim);
        void EndUse();
        string Status { get; }
    }

    [DefaultExecutionOrder(170), DisallowMultipleComponent]
    public sealed class ArtifactInput : MonoBehaviour
    {
        [SerializeField, Tooltip("Separate self-use binding; None leaves it unbound.")]
        private Key selfUseKey = Key.None;
        [SerializeField, Tooltip("Keyboard alternative to the primary mouse binding.")]
        private Key primaryKey = Key.None;
        [SerializeField, Tooltip("Allow left mouse for ordinary use.")]
        private bool primaryMouse = true;
        [SerializeField] private bool showStatus = true;
        private ItemHands hands;
        private IArtifactInputReceiver active;
        private HeldItem activeItem;
        private ArtifactUseMode mode;
        public Key SelfUseKey { get => selfUseKey; set => selfUseKey = value; }
        private void Awake() => hands = GetComponent<ItemHands>();
        public static bool Allowed(bool handsEnabled, bool localOwner, bool locked, bool cursorLocked, bool running)
            => handsEnabled && localOwner && !locked && cursorLocked && running;
        private bool CanUse()
        {
            var network = GetComponent<NetworkObject>();
            return DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this) && Allowed(hands && hands.isActiveAndEnabled, !network || !network.IsSpawned || network.IsOwner,
                PlayerActionLocks.Blocks(this), DarkFantasy.UI.GameplayCursor.Locked, Time.timeScale > 0f);
        }
        // Read the rendered gaze after PlayerHeadCamera (150), before hand release (175).
        private bool UsesRoutedInput => GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.Controls != null;
        private void LateUpdate()
        {
            if (!UsesRoutedInput) ProcessInput();
        }
        public void ProcessRoutedLateUpdate()
        {
            if (isActiveAndEnabled && UsesRoutedInput) ProcessInput();
        }
        public void CancelForControlRoute() => Cancel();
        private void ProcessInput()
        {
            if (!CanUse() || (active != null && (!activeItem || !hands || hands.Held != activeItem))) { Cancel(); return; }
            var keyboard = Keyboard.current;
            // Carry commands take priority for the whole frame, including their release edge.
            if (hands.ArtifactCarryInputPending) { Cancel(); return; }
            var camera = hands.OwnerViewCamera;
            if (!camera) { Cancel(); return; }
            Ray aim = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            bool selfPressed = selfUseKey != Key.None && keyboard != null && keyboard[selfUseKey].wasPressedThisFrame;
            bool primaryPressed = (primaryMouse && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                || (primaryKey != Key.None && keyboard != null && keyboard[primaryKey].wasPressedThisFrame);
            if (active == null && hands.Held && (selfPressed || primaryPressed))
            {
                active = hands.Held.GetComponent<IArtifactInputReceiver>();
                if (active != null)
                {
                    activeItem = hands.Held; mode = selfPressed ? ArtifactUseMode.Self : ArtifactUseMode.Primary;
                    hands.SuppressCarryForArtifact();
                    active.BeginUse(mode, aim);
                }
            }
            if (active == null) return;
            bool held = mode == ArtifactUseMode.Self
                ? selfUseKey != Key.None && keyboard != null && keyboard[selfUseKey].isPressed
                : (primaryMouse && Mouse.current != null && Mouse.current.leftButton.isPressed)
                  || (primaryKey != Key.None && keyboard != null && keyboard[primaryKey].isPressed);
            if (held) active.ContinueUse(aim); else Cancel();
        }
        private void Cancel()
        {
            var previous = active; active = null; activeItem = null;
            if (previous is Object obj && !obj) return;
            previous?.EndUse();
        }
        private void OnDisable() {prefabUi?.Hide(); Cancel();}
        private void OnApplicationFocus(bool focus) { if (!focus) Cancel(); }
        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("ArtifactInput",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            if (!showStatus || !CanUse() || !hands.Held) return;
            var receiver = hands.Held.GetComponent<IArtifactInputReceiver>();
            if (receiver == null) return;
            prefabUi.Label("line-1",new Rect(24, uiHeight - 76, 700, 52),"ЛКМ — применить · Самоиспользование: " + (selfUseKey == Key.None ? "не назначено" : selfUseKey.ToString()) + "\n" + receiver.Status,"Body18",false);

            }
            finally{prefabUi.End();}
        }
        private void OnDestroy(){prefabUi?.Dispose();}

    }
}
