using DarkFantasy.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// The standalone castle test scene's own UI: a Host/Client start screen, and a lab help that starts COLLAPSED to one small line and,
    /// when opened, explains only lab mechanics (host and client, the sortie pads, the debug keys). It deliberately says nothing about the
    /// tutorial itself: the teaching is what is being tested. The help is solid uGUI in the project's font (not IMGUI), and it steps aside
    /// whenever gameplay UI is on screen (the orb menu, a dialogue, the return vote). The balance is shown by the castle HUD, not here.
    /// </summary>
    public sealed class CastleLabHud : MonoBehaviour
    {
        private static readonly Color Solid = new Color(.02f, .018f, .025f, 1f);
        private string address = "127.0.0.1";
        private GUIStyle title, body, button, box;
        private bool expanded;
        private GameObject helpRoot, collapsed, open;
        private Text collapsedText;
        private Texture2D whitePanel;
        [SerializeField] private Camera previewCamera;

        private static string HelpText() =>
            "ЛАБОРАТОРИЯ ЗАМКА\n" +
            "Хост — первый запущенный экземпляр. Остальные запускаются клиентами по адресу хоста (порт 7796), до четырёх игроков.\n\n" +
            "Площадка вылазки справа от выхода. Вся команда на круге отправления — вылазка началась.\n" +
            "Синий круг — контрольная точка. Красный — смерть. Зелёный — успех вылазки.\n\n" +
            $"{CastleControls.Name(CastleControls.VoteYesKey)} — предложить возврат в замок, {CastleControls.Name(CastleControls.VoteNoKey)} — отказаться. F9 (хост) — аварийная гибель команды.\n" +
            $"{CastleControls.Name(CastleControls.LabHelpKey)} — свернуть.";

        private void Awake() { Application.runInBackground = true; }

        private void Start()
        {
            var manager = NetworkManager.Singleton;
            if (manager != null) CastleSessionRuntime.For(manager);
        }

        private void OnDestroy() { if (whitePanel != null) Destroy(whitePanel); }

        private void BuildHelp()
        {
            var canvas = MenuUi.Canvas("Castle Lab Help", transform, 160);
            helpRoot = canvas.gameObject;
            collapsed = MenuUi.Panel(canvas.transform, "Collapsed panel", new Vector2(330f, 30f), new Vector2(12f, -12f), Solid).gameObject;
            collapsedText = CastleUi.Label(collapsed.transform, "Collapsed text", $"{CastleControls.Name(CastleControls.LabHelpKey)} — справка лаборатории", 18, new Vector2(318f, 28f), new Vector2(8f, -3f));
            open = MenuUi.Panel(canvas.transform, "Help panel", new Vector2(560f, 300f), new Vector2(12f, -12f), Solid).gameObject;
            CastleUi.Label(open.transform, "Help text", HelpText(), 18, new Vector2(536f, 280f), new Vector2(12f, -10f));
            CastleUiFont.Apply(helpRoot);
        }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            // The offline preview camera (and its listener) steps aside as soon as the local body brings its own camera.
            if (previewCamera != null) { bool want = DarkFantasy.Net.NetPlayer.Local == null; if (previewCamera.gameObject.activeSelf != want) previewCamera.gameObject.SetActive(want); }
            if (manager == null || !manager.IsListening) { if (helpRoot != null) helpRoot.SetActive(false); return; }
            if (helpRoot == null) BuildHelp();
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current[CastleControls.LabHelpKey].wasPressedThisFrame) expanded = !expanded;
            var controller = CastleTutorialController.Instance;
            var runtime = CastleSessionRuntime.Find(manager);
            var local = DarkFantasy.Net.NetPlayer.Local;
            bool uiUp = (controller != null && controller.IsSpawned && controller.OrbContains(manager.LocalClientId))
                || (local != null && DarkFantasy.EventFocus.PlayerActionLocks.Blocks(local))
                || (runtime != null && runtime.ViewVote != VoteStatus.Idle);
            if (!helpRoot.activeSelf) helpRoot.SetActive(true);
            collapsed.SetActive(!expanded && !uiUp);
            open.SetActive(expanded && !uiUp);
        }

        private static void DrawPanel(Rect rect)
        {
            var old = GUI.color;
            GUI.color = Solid;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // The start screen is IMGUI (the scene has no other UI before the session starts).
        private void OnGUI()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsListening) return;
            float s = Mathf.Clamp(Screen.height / 900f, .8f, 2.2f);
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true };
                body = new GUIStyle(GUI.skin.label) { wordWrap = true };
                button = new GUIStyle(GUI.skin.button);
                box = new GUIStyle(GUI.skin.label) { wordWrap = true, padding = new RectOffset(10, 10, 8, 8) };
            }
            title.fontSize = Mathf.RoundToInt(22 * s); body.fontSize = Mathf.RoundToInt(16 * s); button.fontSize = Mathf.RoundToInt(20 * s);
            title.normal.textColor = body.normal.textColor = new Color(.92f, .88f, .76f);
            float w = Mathf.Min(Screen.width - 20f, 560f * s), h = 300f * s;
            var rect = new Rect((Screen.width - w) * .5f, (Screen.height - h) * .5f, w, h);
            DrawPanel(rect);
            GUILayout.BeginArea(rect, box);
            GUILayout.Label("Лаборатория замка", title);
            GUILayout.Label("Адрес хоста:", body);
            address = GUILayout.TextField(address, 40, GUILayout.Height(30f * s));
            if (GUILayout.Button("Играть: хост", button, GUILayout.Height(44f * s))) { Configure(manager); manager.StartHost(); Lock(); }
            if (GUILayout.Button("Играть: клиент", button, GUILayout.Height(44f * s))) { Configure(manager); manager.StartClient(); Lock(); }
            GUILayout.EndArea();
        }

        private void Configure(NetworkManager manager)
        {
            var transport = manager.GetComponent<UnityTransport>();
            if (transport != null) transport.SetConnectionData(address, 7796, "0.0.0.0");
        }

        private static void Lock() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }
}
