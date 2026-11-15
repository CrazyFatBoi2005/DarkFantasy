using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.FranksConveyor
{
    public sealed class ConveyorPlayerInteraction : MonoBehaviour, IHoldActionSource
    {
        [SerializeField, Min(1f)] private float reach = 3.5f;
        [SerializeField, Min(.1f)] private float holdSeconds = 2.5f;
        private Camera view;
        private SkeletonBody skeleton;
        private ConveyorInteraction focus, previous;
        private GUIStyle style;
        private float progress;
        private bool usedUntilRelease, completionPending;
        private int completedId;
        public ConveyorInteraction Focus => focus;
        public Camera ViewCamera => view;
        public float HoldProgress => Mathf.Clamp01(progress / holdSeconds);

        private bool ViewAllowed => !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this) &&
            SkeletonBody.AllowsBodyInput(this) && (!skeleton || skeleton.Local);
        private bool InputAllowed => ViewAllowed && (!skeleton || !skeleton.IsReviving);

        private void Start()
        {
            skeleton = GetComponent<SkeletonBody>();
            view = GetComponentInChildren<Camera>();
            HoldActionIndicator.Register(this);
        }

        public static bool RequiresHold(FarmAction action) =>
            action == FarmAction.Feed || action == FarmAction.Pump || action == FarmAction.Brush;

        private void Update()
        {
            focus = null;
            if (!InputAllowed || Time.timeScale <= 0f || Keyboard.current == null)
            {
                ResetHold(); previous = null;
                return;
            }
            var actionView = skeleton && skeleton.Controls ? skeleton.ActionView : view;
            if (!actionView) { ResetHold(); previous = null; return; }
            if (Physics.Raycast(actionView.transform.position, actionView.transform.forward,
                out var hit, reach, ~0, QueryTriggerInteraction.Ignore))
                focus = hit.collider.GetComponentInParent<ConveyorInteraction>();
            if (focus != previous) { ResetHold(); previous = focus; }
            if (!focus) return;
            if (RequiresHold(focus.Action))
            {
                if (!Keyboard.current.fKey.isPressed) { ResetHold(); return; }
                if (usedUntilRelease) return;
                progress = Mathf.Min(holdSeconds, progress + Time.deltaTime);
                if (progress < holdSeconds) return;
                focus.Use();
                usedUntilRelease = completionPending = true;
                completedId = focus.GetEntityId().GetHashCode();
            }
            else if (Keyboard.current.fKey.wasPressedThisFrame) focus.Use();
        }

        public HoldActionState SampleHoldAction()
        {
            if (!InputAllowed || Time.timeScale <= 0f) { completionPending = false; return default; }
            if (completionPending)
            {
                completionPending = false;
                return new HoldActionState(completedId, 10, true, false, 1f, true);
            }
            if (!focus || !RequiresHold(focus.Action) || usedUntilRelease) return default;
            return new HoldActionState(focus.GetEntityId().GetHashCode(), 10, true, progress > 0f, HoldProgress);
        }

        private void ResetHold()
        {
            progress = 0f;
            usedUntilRelease = completionPending = false;
        }

        private void OnDisable() { focus = previous = null; ResetHold(); }

        private void OnGUI()
        {
            if (!ViewAllowed) return;
            if (style == null) style = new GUIStyle(GUI.skin.box)
                { fontSize = 18, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(Screen.width / 2 - 5, Screen.height / 2 - 8, 15, 20), "+");
            if (focus) GUI.Box(new Rect(Screen.width / 2 - 260, Screen.height - 106, 520, 65),
                "F — " + focus.Label + (RequiresHold(focus.Action) ? " · удерживать" : ""), style);
        }
    }
}
