using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// On-screen key list of the Watcher terrain lab (F1 toggles it) with the state of the context action, so a tester
    /// sees why a mantle or a vault was refused. Debug aid only; it reads the player, never drives it.
    /// </summary>
    public sealed class WatcherTerrainLabHelp : MonoBehaviour
    {
        private const string Keys =
            "WASD  walk              Shift  run\n" +
            "Mouse  look             Space  jump / vault / climb (context)\n" +
            "Ctrl  crawl (hold)      E  take / drop item\n" +
            "K / L  lose left / right leg      F9  restore legs\n" +
            "F4  third-person view (cycles)    F3  body overlay      F1  this help\n" +
            "Space: a ledge ahead is climbed, else a low wall at a run is vaulted, else you jump.\n" +
            "Climb and vault are refused while crawling, with a leg missing, or with both hands full.";

        [SerializeField] private bool visible = true;
        private WatcherUhpaLocomotion watcher;
        private GUIStyle style, box;

        public bool Visible => visible;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) visible = !visible;
            if (watcher == null) watcher = FindFirstObjectByType<WatcherUhpaLocomotion>();
        }

        private void OnGUI()
        {
            if (!visible) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = false, wordWrap = false };
                style.normal.textColor = new Color(.95f, .92f, .8f);
                box = new GUIStyle(GUI.skin.box);
            }
            float width = 600f;
            Rect area = new Rect(Screen.width - width - 12f, 10f, width, 168f);
            GUI.Box(area, GUIContent.none, box);
            GUI.Label(new Rect(area.x + 8f, area.y + 4f, width - 16f, 140f), Keys, style);
            var traversal = watcher != null ? watcher.Traversal : null;
            string line = traversal == null
                ? "context action: UHPA not driving the body"
                : $"context action: {traversal.Current}   last: {traversal.LastChoice}   mantle: {Reason(traversal)}   vault: {VaultReason(traversal)}";
            GUI.Label(new Rect(area.x + 8f, area.y + area.height - 24f, width - 16f, 22f), line, style);
        }

        private static string Reason(WatcherTraversal traversal)
            => traversal.Decisions == 0 ? "-" : traversal.LastMantle.Allowed != 0 ? "accepted" : traversal.LastMantle.Reason.ToString();

        private static string VaultReason(WatcherTraversal traversal)
            => traversal.Decisions == 0 ? "-" : traversal.LastVault.Allowed != 0 ? "accepted" : traversal.LastVault.Reason.ToString();
    }
}
