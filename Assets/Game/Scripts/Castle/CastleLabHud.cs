using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// On-screen Russian instruction and Host/Client buttons of the standalone castle test scene, so one person can run the whole loop
    /// (tutorial, orb, departure, checkpoint, wipe and restore, success) with one or several instances. It shows only numbers of the
    /// economy and the sortie, never a list of tasks.
    /// </summary>
    public sealed class CastleLabHud : MonoBehaviour
    {
        private string address = "127.0.0.1";
        private GUIStyle title, body, button;
        private bool showHelp = true;

        private const string Help =
            "ЛАБОРАТОРИЯ ЗАМКА\n" +
            "Хост запускает игру, остальные экземпляры подключаются как клиенты (до четырёх игроков).\n\n" +
            "Тропа: прыжок через ров, проход под балкой (Ctrl — присесть), камень (E — взять, E — поставить, E зажать — бросить), " +
            "тело разбирается на площадке (собери череп: WASD и пробел, E на тело), скрытность мимо дозорного (Ctrl).\n" +
            "Зал встречи — общий разговор. Шар: F. Купи предмет (Enter). R — осмотреть, Tab — надеть. Дальше — выход.\n\n" +
            "Площадка вылазки: вся команда на круг отправления — вылазка началась. Синий круг — контрольная точка, красный — смерть, зелёный — успех.\n" +
            "Enter — предложить возврат в замок, Backspace — отказаться. F9 (хост) — аварийная гибель команды. H — спрятать эту подсказку.";

        private void Awake() { Application.runInBackground = true; }

        private void Start()
        {
            var manager = NetworkManager.Singleton;
            if (manager != null) CastleSessionRuntime.For(manager);
        }

        private void OnGUI()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true };
                body = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
                button = new GUIStyle(GUI.skin.button) { fontSize = 18 };
            }
            var manager = NetworkManager.Singleton;
            if (manager == null) return;
            if (!manager.IsListening)
            {
                GUILayout.BeginArea(new Rect(Screen.width * .5f - 260f, Screen.height * .5f - 150f, 520f, 300f), GUI.skin.box);
                GUILayout.Label("Лаборатория замка", title);
                GUILayout.Label("Адрес хоста:", body);
                address = GUILayout.TextField(address, 40);
                if (GUILayout.Button("Играть: хост", button, GUILayout.Height(40f))) { Configure(manager); manager.StartHost(); Lock(); }
                if (GUILayout.Button("Играть: клиент", button, GUILayout.Height(40f))) { Configure(manager); manager.StartClient(); Lock(); }
                GUILayout.Label("Подробности — в docs/game-design/castle-tutorial-runtime.md", body);
                GUILayout.EndArea();
                return;
            }
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.hKey.wasPressedThisFrame) showHelp = !showHelp;
            var controller = CastleTutorialController.Instance;
            var runtime = CastleSessionRuntime.Find(manager);
            string status = manager.IsHost ? "Хост" : "Клиент";
            if (controller != null && controller.IsSpawned) status += $" · {controller.CurrencyName}: {controller.Balance(manager.LocalClientId)}";
            if (runtime != null && runtime.ViewInSortie) status += $" · вылазка {runtime.ViewSortie}: падений {runtime.ViewFalls}, возвращений {runtime.ViewReturns}, контрольных точек {runtime.ViewCheckpoints}";
            GUI.Label(new Rect(12f, Screen.height - 34f, Screen.width - 24f, 26f), status, body);
            if (showHelp) GUI.Box(new Rect(12f, 12f, Mathf.Min(560f, Screen.width - 24f), 330f), Help, body);
        }

        private void Configure(NetworkManager manager)
        {
            var transport = manager.GetComponent<UnityTransport>();
            if (transport != null) transport.SetConnectionData(address, 7796, "0.0.0.0");
        }

        private static void Lock() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }
}
