using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Castle
{
    public enum TutorialGateKind : byte
    {
        /// <summary>Between the meeting hall and the orb room: opens when the group dialogue is done (or none is required).</summary>
        Hall = 0,
        /// <summary>At the end of the equip area, before the way back to the hub: opens when every player actually received an item.</summary>
        Exit = 1,
    }

    /// <summary>
    /// Plain collider gate (a solid blocker on every peer, no visual of its own) that works without the hints system. When an
    /// external barrier takes over (<see cref="CastleTutorialController.UseExternalExitGate"/> / <see cref="CastleTutorialController.UseExternalHallGate"/>)
    /// the collider stays off so nothing is gated twice. The exit gate says why it is closed when the player stands near it.
    /// </summary>
    public sealed class TutorialGate : MonoBehaviour
    {
        [SerializeField] private GameObject blocker;
        [SerializeField] private TutorialGateKind kind = TutorialGateKind.Exit;
        [SerializeField, Min(1f)] private float reasonDistance = 8f;
        private GUIStyle style;

        public TutorialGateKind Kind => kind;
        public GameObject Blocker => blocker;

        private bool External
        {
            get
            {
                var c = CastleTutorialController.Instance;
                return c != null && c.IsSpawned && (kind == TutorialGateKind.Hall ? c.HallGateExternal : c.ExitGateExternal);
            }
        }

        private bool Open
        {
            get
            {
                var c = CastleTutorialController.Instance;
                return c != null && c.IsSpawned && (kind == TutorialGateKind.Hall ? c.HallGateOpen : c.GateOpen);
            }
        }

        private void Update()
        {
            if (blocker == null) return;
            bool open = External || Open;
            if (blocker.activeSelf == open) blocker.SetActive(!open);
        }

        private void OnGUI()
        {
            if (kind != TutorialGateKind.Exit || External || Open) return;
            var local = NetPlayer.Local;
            var controller = CastleTutorialController.Instance;
            if (local == null || controller == null || !controller.IsSpawned) return;
            if ((local.transform.position - transform.position).sqrMagnitude > reasonDistance * reasonDistance) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            string reason = controller.GateReason();
            if (!string.IsNullOrEmpty(reason)) GUI.Label(new Rect(Screen.width * .5f - 340f, Screen.height * .62f, 680f, 70f), reason, style);
        }
    }
}
