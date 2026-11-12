using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Keeps the tutorial exit closed (a solid blocker on every peer) and says why, near the gate.</summary>
    public sealed class TutorialGate : MonoBehaviour
    {
        [SerializeField] private GameObject blocker;
        [SerializeField, Min(1f)] private float reasonDistance = 8f;
        private GUIStyle style;

        private bool Open
        {
            get { var c = CastleTutorialController.Instance; return c != null && c.IsSpawned && c.GateOpen; }
        }

        private void Update()
        {
            if (blocker != null && blocker.activeSelf == Open) blocker.SetActive(!Open);
        }

        private void OnGUI()
        {
            var local = NetPlayer.Local;
            var controller = CastleTutorialController.Instance;
            if (Open || local == null || controller == null || !controller.IsSpawned) return;
            if ((local.transform.position - transform.position).sqrMagnitude > reasonDistance * reasonDistance) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            string reason = controller.GateReason();
            GUI.Label(new Rect(Screen.width * .5f - 340f, Screen.height * .62f, 680f, 70f), string.IsNullOrEmpty(reason) ? "Выход закрыт." : reason, style);
        }
    }
}
