using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Throwaway IMGUI panel for the lobby: no canvas, no prefab, no scene object to maintain.
    /// Draws nothing until a NetworkManager exists, so it stays invisible in single-player scenes.
    /// Replace with real UI once the lobby flow itself is settled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyHud : MonoBehaviour
    {
        const float Width = 280f;

        /// <summary>Height the layout below is sized for; taller screens scale up from here.</summary>
        const float DesignHeight = 900f;

        static readonly string[] ModeNames = { "Relay", "Direct" };

        /// <summary>Playable scenes, by build-settings name. Must match what
        /// <c>Dark Fantasy/Minigames/Build All</c> writes.</summary>
        public static readonly string[] SceneNames = { "Maze", "Playground" };

        static int SceneIndex(string name)
        {
            for (int i = 0; i < SceneNames.Length; i++)
            {
                if (SceneNames[i] == name) return i;
            }

            return 0;
        }

        int mode;
        string address = "127.0.0.1";
        string joinCode = "";
        bool visible;

        bool IsRelay => mode == 0;

        void Update()
        {
            // Project runs on the Input System package only, so UnityEngine.Input would throw.
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) visible = !visible;
        }

        void OnGUI()
        {
            if (!visible || DarkFantasy.UI.AdaptiveMainMenu.IsOpen) return;

            var lobby = LobbyState.Instance;
            if (lobby == null || NetworkManager.Singleton == null) return;

            // IMGUI is measured in raw pixels, so on a 1440p or 4K screen this panel would come out
            // unreadably small. Never scale below 1 — small screens keep the design size.
            float scale = Mathf.Max(1f, Screen.height / DesignHeight);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(12f, 12f, Width, 460f), GUI.skin.box);

            if (!lobby.IsConnected) DrawLauncher(lobby);
            else DrawRoom(lobby);

            GUILayout.EndArea();

            GUI.matrix = previous;
        }

        void DrawLauncher(LobbyState lobby)
        {
            GUILayout.Label("Lobby");
            mode = GUILayout.Toolbar(mode, ModeNames);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", GUILayout.Width(58f));
            lobby.localName = GUILayout.TextField(lobby.localName);
            GUILayout.EndHorizontal();

            if (IsRelay) DrawRelayLauncher();
            else DrawDirectLauncher();
        }

        void DrawRelayLauncher()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Code", GUILayout.Width(58f));
            joinCode = RoomPrivacy.Enabled ? GUILayout.PasswordField(joinCode, '*') : GUILayout.TextField(joinCode);
            GUILayout.EndHorizontal();

            GUI.enabled = !SessionLauncher.Busy;
            // Developer panel: hosts an unlisted room, so it never shows up in players' lists.
            if (GUILayout.Button("Host")) SessionLauncher.Host(SessionEntryPoint.Hub, "", LobbyState.Instance.localName, false);
            if (GUILayout.Button("Join")) { SessionLauncher.UseEntry(SessionEntryPoint.Hub); SessionLauncher.JoinByCode(joinCode); }
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(SessionLauncher.Status))
            {
                GUILayout.Label(RoomPrivacy.Redact(SessionLauncher.Status, RoomPrivacy.Enabled, SessionLauncher.JoinCode, joinCode));
            }
        }

        void DrawDirectLauncher()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host", GUILayout.Width(58f));
            address = GUILayout.TextField(address);
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Host")) LobbyState.StartHost();
            if (GUILayout.Button("Join")) LobbyState.StartClient(address);
        }

        void DrawRoom(LobbyState lobby)
        {
            GUILayout.Label(lobby.IsHost ? "Lobby — host" : "Lobby — client");

            if (!string.IsNullOrEmpty(SessionLauncher.JoinCode))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Code  " + RoomPrivacy.Display(SessionLauncher.JoinCode, RoomPrivacy.Enabled));
                if (GUILayout.Button("Copy", GUILayout.Width(50f)))
                {
                    GUIUtility.systemCopyBuffer = SessionLauncher.JoinCode;
                }

                GUILayout.EndHorizontal();
            }

            var members = lobby.Members;
            for (int i = 0; i < members.Count; i++)
            {
                var member = members[i];
                GUILayout.Label($"{(member.Ready ? "[x]" : "[ ]")} {member.Name}  #{member.ClientId}");
            }

            if (members.Count == 0) GUILayout.Label("waiting for the host…");

            GUILayout.Space(6f);

            bool ready = GUILayout.Toggle(lobby.LocalReady, "Ready");
            if (ready != lobby.LocalReady) lobby.SetLocalReady(ready);

            if (lobby.IsHost)
            {
                // Which mini-game the host is about to load. Two entries, so a toolbar rather than
                // a dropdown — IMGUI has no dropdown worth the code anyway.
                GUILayout.Label("Scene");
                int next = GUILayout.Toolbar(SceneIndex(lobby.gameScene), SceneNames);
                lobby.gameScene = SceneNames[Mathf.Clamp(next, 0, SceneNames.Length - 1)];

                GUI.enabled = lobby.EveryoneReady && !lobby.Started;
                if (GUILayout.Button("Start")) lobby.StartGame();
                GUI.enabled = true;
            }
            else if (lobby.Started)
            {
                GUILayout.Label("started");
            }

            if (GUILayout.Button("Disconnect")) LobbyState.Disconnect();
        }
    }
}
