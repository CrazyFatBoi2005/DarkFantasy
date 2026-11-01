using System.Text;
using DarkFantasy.Net;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>PC entry menu. Networking remains owned by the existing lobby services.</summary>
    [DisallowMultipleComponent]
    public sealed class AdaptiveMainMenu : MonoBehaviour
    {
        public enum Page { Main, Play, Room, Settings, Controls, Quit }
        public static bool IsOpen { get; private set; }
        Canvas canvas;
        RectTransform frame;
        RectTransform body;
        Text status;
        Text members;
        Button hostButton, joinButton, readyButton, startButton, backButton;
        Page page;
        bool relay = true;
        string playerName = "Player";
        string address = "127.0.0.1";
        string joinCode = "";
        bool wasVisible;
        bool preview;
        NetPlayer inputOwner;
        PlayerZombieMover blockedMover;
        ItemHands blockedHands;
        bool restoreMover, restoreHands;
        bool wasConnected;
        bool connecting;
        float connectionDeadline;
        string connectionMessage = "";
        public Canvas MenuCanvas => canvas;
        public ResponsiveMenuLayout Layout { get; private set; }

        void Update()
        {
            if (preview) return;
            bool visible = NetworkManager.Singleton != null &&
                SceneManager.GetActiveScene().name == "Lobby" &&
                (LobbyState.Instance == null || !LobbyState.Instance.Started);
            if (canvas == null && visible) Build();
            IsOpen = visible;
            BlockGameplayInput(visible);
            if (canvas == null) return;
            canvas.gameObject.SetActive(visible);
            if (!visible) { wasVisible = false; return; }
            if (!wasVisible)
            {
                MenuUi.EnsureEventSystem();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SelectFirst();
                wasVisible = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var lobby = LobbyState.Instance;
            bool connected = lobby != null && lobby.IsConnected &&
                NetworkManager.Singleton.IsConnectedClient;
            if (connected != wasConnected)
            {
                connecting = false;
                Show(connected ? Page.Room : Page.Play);
                wasConnected = connected;
            }
            if (relay && connecting && !RelayLauncher.Busy && float.IsPositiveInfinity(connectionDeadline))
            {
                if (NetworkManager.Singleton.IsListening) connectionDeadline = Time.unscaledTime + 15f;
                else connecting = false; // Allocation/sign-in failed; show RelayLauncher.Status.
            }
            if (connecting && !float.IsPositiveInfinity(connectionDeadline) && !NetworkManager.Singleton.IsListening)
            {
                connecting = false;
                connectionMessage = "Connection closed. Check the room and try again.";
            }
            if (connecting && Time.unscaledTime >= connectionDeadline)
            {
                LobbyState.Disconnect();
                connecting = false;
                connectionMessage = "Connection timed out. Check the address and try again.";
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && page != Page.Main && page != Page.Room)
            {
                if (page == Page.Play) CancelConnection();
                else Show(Page.Main);
            }
            UpdateSession(lobby);
        }

        void OnDestroy()
        {
            if (!preview)
            {
                IsOpen = false;
                BlockGameplayInput(false);
            }
        }

        void BlockGameplayInput(bool blocked)
        {
            var owner = blocked ? NetPlayer.Local : null;
            if (owner == inputOwner) return;
            if (blockedMover != null) blockedMover.enabled = restoreMover;
            if (blockedHands != null) blockedHands.enabled = restoreHands;
            inputOwner = owner;
            blockedMover = owner != null ? owner.GetComponent<PlayerZombieMover>() : null;
            blockedHands = owner != null ? owner.GetComponent<ItemHands>() : null;
            restoreMover = blockedMover != null && blockedMover.enabled;
            restoreHands = blockedHands != null && blockedHands.enabled;
            if (blockedMover != null) blockedMover.enabled = false;
            if (blockedHands != null) blockedHands.enabled = false;
        }

        public void Build(bool forPreview = false)
        {
            if (canvas != null) return;
            preview = forPreview;
            canvas = MenuUi.Canvas("Dark Fantasy Main Menu", transform, 80);
            var backdrop = MenuUi.Rect("Necromancer room", canvas.transform, Vector2.zero, Vector2.zero);
            MenuUi.Stretch(backdrop);
            var image = backdrop.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("UI/necromancer-menu-v1");
            image.color = Color.white;
            image.raycastTarget = false;
            var aspect = backdrop.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = image.texture != null ? (float)image.texture.width / image.texture.height : 16f / 9f;
            var dim = MenuUi.Panel(canvas.transform, "Backdrop shade", Vector2.zero, Vector2.zero,
                new Color(0.015f, 0.02f, 0.025f, 0.18f));
            MenuUi.Stretch(dim.rectTransform);
            // A full-screen raycast blocker prevents clicks reaching any scene UI behind the menu.
            dim.raycastTarget = true;
            var safe = MenuUi.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.zero);
            MenuUi.Stretch(safe);
            frame = MenuUi.Rect("Design frame 1460x820", safe, ResponsiveMenuLayout.DesignSize, Vector2.zero);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            Layout = canvas.gameObject.AddComponent<ResponsiveMenuLayout>();
            Layout.safeRoot = safe;
            Layout.frame = frame;
            MenuUi.Label(frame, "Edition", "D A R K   F A N T A S Y     /     P R O T O T Y P E", 14,
                new Vector2(850f, 30f), new Vector2(40f, -20f), MenuUi.Muted);
            MenuUi.Panel(frame, "Top rule", new Vector2(1380f, 1f), new Vector2(40f, -65f),
                new Color(0.53f, 0.43f, 0.29f, 0.5f));
            MenuUi.Label(frame, "Footer", "WASD  MOVE     /     MOUSE  LOOK     /     E  INTERACT", 14,
                new Vector2(900f, 25f), new Vector2(40f, -780f), MenuUi.Muted);
            var version = MenuUi.Label(frame, "Version", "EARLY DEVELOPMENT", 14,
                new Vector2(340f, 25f), new Vector2(1080f, -780f), MenuUi.Muted);
            version.alignment = TextAnchor.UpperRight;
            Show(Page.Main);
        }

        public void Show(Page next)
        {
            page = next;
            if (body != null)
            {
                body.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(body.gameObject);
                else DestroyImmediate(body.gameObject);
            }
            status = members = null;
            hostButton = joinButton = readyButton = startButton = backButton = null;
            body = MenuUi.Rect("Page " + page, frame, new Vector2(520f, 660f), new Vector2(40f, -90f));
            switch (page)
            {
                case Page.Main: MainPage(); break;
                case Page.Play: PlayPage(); break;
                case Page.Room: RoomPage(); break;
                case Page.Settings: SettingsPage(); break;
                case Page.Controls: ControlsPage(); break;
                case Page.Quit: QuitPage(); break;
            }
            if (!preview) SelectFirst();
        }

        void Heading(string kicker, string title, string subtitle)
        {
            MenuUi.Label(body, "Kicker", kicker, 14, new Vector2(500f, 24f), new Vector2(0f, -4f), MenuUi.Gold);
            var heading = MenuUi.Label(body, "Heading", title, 52, new Vector2(520f, 80f), new Vector2(-3f, -35f));
            heading.fontStyle = FontStyle.Bold;
            MenuUi.Label(body, "Subtitle", subtitle, 19, new Vector2(480f, 60f), new Vector2(0f, -116f), MenuUi.Muted);
        }

        void MainPage()
        {
            MenuUi.Label(body, "Kicker", "THE HOUSE OF THE NECROMANCER", 14,
                new Vector2(500f, 24f), new Vector2(0f, -25f), MenuUi.Gold);
            var title = MenuUi.Label(body, "Game title", "DARK\nFANTASY", 76,
                new Vector2(540f, 190f), new Vector2(-5f, -65f));
            title.fontStyle = FontStyle.Bold;
            MenuUi.Panel(body, "Title rule", new Vector2(70f, 2f), new Vector2(0f, -280f), MenuUi.Gold);
            MenuUi.Button(body, "Play", "Enter the game", -320f, () => Show(Page.Play));
            MenuUi.Button(body, "Settings", "Settings", -390f, () => Show(Page.Settings));
            MenuUi.Button(body, "Controls", "Controls", -460f, () => Show(Page.Controls));
            MenuUi.Button(body, "Quit", "Quit", -530f, () => Show(Page.Quit));
        }

        void PlayPage()
        {
            Heading("GATHER YOUR PARTY", "Enter the game", "Host a room or join your friends.");
            MenuUi.Input(body, "Player name", playerName, -180f, value =>
            {
                playerName = value;
                if (LobbyState.Instance != null) LobbyState.Instance.localName = value;
            });
            MenuUi.Button(body, "Transport", relay ? "Connection: Relay  >" : "Connection: Direct IP  >", -275f,
                () => { if (!RelayLauncher.Busy && !connecting) { relay = !relay; Show(Page.Play); } });
            MenuUi.Input(body, relay ? "Join code" : "Host address", relay ? joinCode : address, -350f,
                value => { if (relay) joinCode = value; else address = value; });
            hostButton = MenuUi.Button(body, "Host room", "Host room", -445f, () => Connect(true));
            joinButton = MenuUi.Button(body, "Join room", "Join room", -515f, () => Connect(false));
            status = MenuUi.Label(body, "Connection status", "", 16, new Vector2(700f, 42f), new Vector2(0f, -582f), MenuUi.Gold);
            backButton = MenuUi.Button(body, "Back", "<  Back", -630f, CancelConnection);
        }

        void CancelConnection()
        {
            if (RelayLauncher.Busy) return;
            if (connecting) LobbyState.Disconnect();
            connecting = false;
            connectionMessage = "";
            Show(Page.Main);
        }

        void Connect(bool host)
        {
            if (RelayLauncher.Busy || connecting) return;
            if (LobbyState.Instance != null) LobbyState.Instance.localName = playerName;
            connectionMessage = "";
            if (relay)
            {
                // Allocation/sign-in and the NGO handshake are different asynchronous steps.
                // Keep the menu busy until both finish; start the handshake timeout after allocation.
                connecting = true;
                connectionDeadline = float.PositiveInfinity;
                if (host) RelayLauncher.Host(); else RelayLauncher.Join(joinCode);
            }
            else
            {
                if (!host && string.IsNullOrWhiteSpace(address))
                {
                    connectionMessage = "Enter a host address.";
                    return;
                }
                connecting = true;
                connectionDeadline = Time.unscaledTime + 15f;
                if (host) LobbyState.StartHost(); else LobbyState.StartClient(address.Trim());
            }
        }

        void RoomPage()
        {
            Heading("PARTY", "The gathering", "Ready up. The host chooses where you go.");
            members = MenuUi.Label(body, "Party members", "Waiting for players...", 22,
                new Vector2(650f, 180f), new Vector2(0f, -180f));
            status = MenuUi.Label(body, "Room code", "", 18, new Vector2(700f, 50f), new Vector2(0f, -355f), MenuUi.Gold);
            MenuUi.Button(body, "Copy code", "Copy room code", -410f,
                () => GUIUtility.systemCopyBuffer = RelayLauncher.JoinCode);
            readyButton = MenuUi.Button(body, "Ready", "Ready", -480f, () =>
            {
                var lobby = LobbyState.Instance;
                if (lobby != null) lobby.SetLocalReady(!lobby.LocalReady);
            });
            startButton = MenuUi.Button(body, "Start game", "Start game", -550f, () => LobbyState.Instance?.StartGame());
            MenuUi.Button(body, "Disconnect", "<  Leave room", -630f, () =>
            {
                LobbyState.Disconnect();
                Show(Page.Play);
            });
            // Scene selection remains the same two existing playtest levels.
            var maze = MenuUi.Button(frame, "Choose scene", "Destination: Maze  >", -655f, () =>
            {
                var lobby = LobbyState.Instance;
                if (lobby != null && lobby.IsHost) lobby.gameScene = lobby.gameScene == "Maze" ? "Playground" : "Maze";
            });
            // Move this into the page so it is destroyed with the other room controls.
            maze.transform.SetParent(body, false);
            maze.GetComponent<RectTransform>().anchoredPosition = new Vector2(570f, -410f);
        }

        void SettingsPage()
        {
            Heading("PREFERENCES", "Settings", "Adjust your screen and sound.");
            MenuUi.Label(body, "Volume label", "MASTER VOLUME", 15, new Vector2(460f, 25f), new Vector2(0f, -200f), MenuUi.Muted);
            var track = MenuUi.Panel(body, "Volume", new Vector2(460f, 44f), new Vector2(0f, -245f),
                new Color(0.1f, 0.1f, 0.1f, 0.95f));
            track.raycastTarget = true;
            var slider = track.gameObject.AddComponent<Slider>();
            var handle = MenuUi.Panel(track.transform, "Handle", new Vector2(14f, 44f), Vector2.zero, MenuUi.Gold);
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = PlayerPrefs.GetFloat("DarkFantasy.MasterVolume", 1f);
            slider.onValueChanged.AddListener(value =>
            {
                AudioListener.volume = value;
                PlayerPrefs.SetFloat("DarkFantasy.MasterVolume", value);
            });
            bool fullscreenValue = Screen.fullScreen;
            var fullscreen = MenuUi.Button(body, "Fullscreen", "", -330f, () =>
            {
                fullscreenValue = !fullscreenValue;
                Screen.fullScreen = fullscreenValue;
                PlayerPrefs.SetInt("DarkFantasy.Fullscreen", fullscreenValue ? 1 : 0);
            });
            fullscreen.GetComponentInChildren<Text>().text = fullscreenValue ? "Fullscreen: On" : "Fullscreen: Off";
            fullscreen.onClick.AddListener(() => fullscreen.GetComponentInChildren<Text>().text =
                fullscreenValue ? "Fullscreen: On" : "Fullscreen: Off");
            MenuUi.Label(body, "Adaptive note", "The interface adjusts automatically to your window size and aspect ratio.",
                19, new Vector2(460f, 90f), new Vector2(0f, -430f), MenuUi.Muted);
            MenuUi.Button(body, "Back", "<  Back", -630f, () => { PlayerPrefs.Save(); Show(Page.Main); });
        }

        void ControlsPage()
        {
            Heading("HOW TO PLAY", "Controls", "Keyboard and mouse");
            MenuUi.Label(body, "Bindings", "W A S D       Move\n\nMOUSE         Look around\n\nSHIFT              Sprint\n\nSPACE             Jump\n\nE                       Pick up / use held item\n\nESC                  Release / lock cursor", 23,
                new Vector2(650f, 400f), new Vector2(0f, -190f));
            MenuUi.Button(body, "Back", "<  Back", -630f, () => Show(Page.Main));
        }

        void QuitPage()
        {
            Heading("LEAVING SO SOON?", "Quit the game?", "Your party will have to wait.");
            MenuUi.Button(body, "Confirm quit", "Quit to desktop", -300f, () => Application.Quit());
            MenuUi.Button(body, "Cancel quit", "<  Stay here", -380f, () => Show(Page.Main));
        }

        void UpdateSession(LobbyState lobby)
        {
            if (page == Page.Play)
            {
                bool busy = RelayLauncher.Busy || connecting;
                if (hostButton != null) hostButton.interactable = !busy;
                if (joinButton != null) joinButton.interactable = !busy && (!relay || !string.IsNullOrWhiteSpace(joinCode));
                if (backButton != null)
                {
                    backButton.interactable = !RelayLauncher.Busy;
                    backButton.GetComponentInChildren<Text>().text = connecting ? "<  Cancel connection" : "<  Back";
                }
                if (status != null) status.text = RelayLauncher.Busy ? RelayLauncher.Status : connecting ? "Connecting..." :
                    !string.IsNullOrEmpty(connectionMessage) ? connectionMessage : relay ? RelayLauncher.Status : "";
            }
            if (page != Page.Room || lobby == null) return;
            var text = new StringBuilder();
            for (int i = 0; i < lobby.Members.Count; i++)
            {
                var member = lobby.Members[i];
                // Disable rich text on externally supplied player names.
                text.Append(member.Ready ? "+  " : "-  ").Append(member.Name).AppendLine(member.Ready ? "  / READY" : "  / WAITING");
            }
            members.supportRichText = false;
            members.text = text.ToString();
            status.text = string.IsNullOrEmpty(RelayLauncher.JoinCode) ? "Direct connection" : "ROOM CODE   " + RelayLauncher.JoinCode;
            readyButton.GetComponentInChildren<Text>().text = lobby.LocalReady ? "Ready  /  cancel" : "Ready up";
            startButton.gameObject.SetActive(lobby.IsHost);
            startButton.interactable = lobby.EveryoneReady && !lobby.Started;
            var sceneButton = body.Find("Choose scene").GetComponent<Button>();
            sceneButton.interactable = lobby.IsHost;
            sceneButton.GetComponentInChildren<Text>().text = "Destination: " + (string.IsNullOrEmpty(lobby.gameScene) ? "Maze" : lobby.gameScene) + "  >";
        }

        void SelectFirst()
        {
            if (EventSystem.current == null || body == null) return;
            var first = body.GetComponentInChildren<Selectable>();
            if (first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RestorePreferences()
        {
            IsOpen = false;
            AudioListener.volume = PlayerPrefs.GetFloat("DarkFantasy.MasterVolume", 1f);
            if (PlayerPrefs.HasKey("DarkFantasy.Fullscreen"))
                Screen.fullScreen = PlayerPrefs.GetInt("DarkFantasy.Fullscreen") != 0;
        }
    }
}
