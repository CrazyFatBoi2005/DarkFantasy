using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Small IMGUI overlay: reward toasts, currency balance in the hub, and the sortie return vote.</summary>
    public sealed class CastleHud : MonoBehaviour
    {
        private const float ToastSeconds = 3.2f;
        private static string toast;
        private static float toastAt = -100f;
        private GUIStyle style;

        // Fast play mode keeps statics alive between sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { toast = null; toastAt = -100f; }

        public static void Show(string text) { toast = text; toastAt = Time.unscaledTime; }

        private void OnGUI()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            float y = 14f;
            var controller = CastleTutorialController.Instance;
            if (controller != null && controller.IsSpawned)
            {
                GUI.Label(new Rect(Screen.width - 380f, y, 366f, 26f),
                    $"{controller.CurrencyName}: {controller.Balance(manager.LocalClientId)}", style);
                y += 28f;
            }
            if (toast != null && Time.unscaledTime - toastAt < ToastSeconds)
                GUI.Label(new Rect(Screen.width * .5f - 260f, Screen.height * .18f, 520f, 60f), toast, style);

            var runtime = CastleSessionRuntime.Find(manager);
            if (runtime == null || !runtime.ViewInSortie) return;
            string line = "Вылазка. F10 — вернуться в замок (нужно согласие всех), F11 — отказаться.";
            if (runtime.ViewVote == VoteStatus.Pending)
                line = $"Возврат в замок: {runtime.ViewYes}/{runtime.ViewTotal} согласны" + (runtime.ViewVotedByMe ? " (ваш голос принят)." : ". F10 — да, F11 — нет.");
            else if (runtime.ViewVote == VoteStatus.Rejected) line = "Возврат отклонён, вылазка продолжается.";
            GUI.Label(new Rect(Screen.width * .5f - 360f, Screen.height - 70f, 720f, 50f), line, style);
        }
    }
}
