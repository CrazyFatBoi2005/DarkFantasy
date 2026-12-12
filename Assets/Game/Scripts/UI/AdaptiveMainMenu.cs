using Bindings = DarkFantasy.UI.ControlBindings;
using System.Text;
using DarkFantasy.Net;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using DarkFantasy.Voice;
using DarkFantasy.Audio;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>PC entry menu. Networking remains owned by the existing lobby services.</summary>
    [DefaultExecutionOrder(-9000), DisallowMultipleComponent]
    public sealed class AdaptiveMainMenu : MonoBehaviour, IUiWindow
    {
        public enum Page { Main, Play, Room, Settings, Controls, Quit, EntryClass, GameplayControls, HostSetup, Browse }
        public static bool IsOpen { get; private set; }
        Canvas canvas;
        RectTransform frame;
        RectTransform body;
        Text status;
        Text members;
        Text footer;
        PlayerPortrait portrait;
        public PlayerPortrait Portrait => portrait;
        string language;
        public string Language => language;
        public const string LanguagePreference = "DarkFantasy.Language";
        string T(string ru, string en) => !UiLanguage.UsesEnglishCastleCopy && language == "ru" ? ru : en;

        public void SetLanguage(string code, bool persist = true)
        {
            language = code == "ru" ? "ru" : "en";
            if (persist) { PlayerPrefs.SetString(LanguagePreference, language); PlayerPrefs.Save(); }
            if (canvas != null) { UpdateChrome(); Show(page); }
        }

        void UpdateChrome()
        {
            if (footer == null) return;
            if (portrait != null) portrait.SetLanguage(language);
            var lobby = LobbyState.Instance;
            int count = lobby != null ? lobby.Members.Count : 0;
            bool online = lobby != null && lobby.IsConnected;
            bool voice = VoiceRuntime.Instance != null && VoiceRuntime.Instance.Service != null && VoiceRuntime.Instance.Service.IsConnected;
            footer.text = T("игроков ", "players ") + count + "/4    " +
                T("сеть ", "network ") + (online ? "online" : "offline") + "    " +
                T("голос ", "voice ") + (voice ? T("подключён", "connected") : T("выкл", "off"));
            var hint = frame.Find("Prompt").GetComponent<Text>();
            string backKey = Bindings.Name(Bindings.Back);
            string navigate = Bindings.MenuNavigation;
            string confirm = Bindings.Name(Bindings.MenuConfirm);
            hint.text = T($"> _     {navigate}: ВЫБОР   {confirm}: ВОЙТИ   {backKey}: НАЗАД",
                $"> _     {navigate}: SELECT   {confirm}: OPEN   {backKey}: BACK");
            var privacy = frame.Find("Streamer privacy").GetComponentInChildren<Text>();
            privacy.text = RoomPrivacy.Enabled ? T("КОД СКРЫТ", "CODE HIDDEN") : T("КОД ВИДЕН", "CODE VISIBLE");
            privacy.color = RoomPrivacy.Enabled ? MenuUi.Gold : MenuUi.Muted;
            var ru = frame.Find("Language ru").GetComponentInChildren<Text>();
            var en = frame.Find("Language en").GetComponentInChildren<Text>();
            ru.text = language == "ru" ? "[RU]" : " ru ";
            en.text = language == "en" ? "[EN]" : " en ";
        }
        Button hostButton, joinButton, backButton, codeButton;
        SessionBrowser browser;
        bool sessionMenu;
        string lastScene = "";
        Page page;
        /// <summary>Online rooms (sessions over Relay). False only through the hidden direct-IP option.</summary>
        bool relay = true;
        string playerName = "Player";
        string address = "127.0.0.1";
        string joinCode = "";
        string roomName = "";
        bool roomListed = true;
        enum Pending { HostRoom, JoinListed, JoinCode, Direct }
        Pending pending;
        string pendingSessionId = "";
        Page entryReturn = Page.Play;

        /// <summary>
        /// Direct IP stays available to the team as a hidden option: in the editor and development
        /// builds, or when a player build starts with -direct-connect.
        /// </summary>
        static bool DirectOptionVisible =>
            Debug.isDebugBuild || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-direct-connect") >= 0;
        bool wasVisible;
        bool preview;
        bool wasConnected;
        bool connecting;
        bool pendingHost;
        float connectionDeadline;
        string connectionMessage = "";
        public Canvas MenuCanvas => canvas;
        public ResponsiveMenuLayout Layout { get; private set; }

        void Update()
        {
            if (preview) return;
            string activeScene = SceneManager.GetActiveScene().name;
            if (lastScene != activeScene)
            {
                if (sessionMenu) SetSessionMenu(false);
                lastScene = activeScene;
            }
            bool inLobby = activeScene == "Lobby";
            var keyboard = Keyboard.current;
            if (!inLobby && NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient &&
                keyboard != null && keyboard[Bindings.KeyFor(Bindings.Action.Back, Key.Escape)].wasPressedThisFrame && !WindowRouter.BackConsumedThisFrame
                && !WindowRouter.HasOpenWindows && !DarkFantasy.Dialogue.WorkerDialogueInteractor.ReservesEscape
                && !DarkFantasy.Dialogue.DialoguePresenter.ReservesEscape && !DarkFantasy.Dialogue.DialogueSpeech.ReservesEscape
                && !DarkFantasy.Map.PlayerMapView.ConsumesLocalEscape
                && !DarkFantasy.Castle.NecromancerOrb.ReservesEscape && !DarkFantasy.FranksConveyor.LowerShiftEvents.ReservesEscape)
                SetSessionMenu(true);
            if (inLobby) sessionMenu = false;
            bool visible = NetworkManager.Singleton != null && (inLobby || sessionMenu);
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
                ReplayText();
                wasVisible = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var lobby = LobbyState.Instance;
            bool connected = lobby != null && lobby.IsConnected &&
                NetworkManager.Singleton.IsConnectedClient;
            if (connected != wasConnected)
            {
                if (connecting && connected) UiAudio.Play(UiCue.Connected, .28f);
                connecting = false;
                Show(connected ? Page.Room : Page.Play);
                wasConnected = connected;
            }
            if (relay && connecting && !SessionLauncher.Busy && float.IsPositiveInfinity(connectionDeadline))
            {
                if (NetworkManager.Singleton.IsListening) connectionDeadline = Time.unscaledTime + 15f;
                else
                {
                    connecting = false;
                    UiAudio.Play(UiCue.Denied, .23f);
                }
            }
            if (connecting && !float.IsPositiveInfinity(connectionDeadline) && !NetworkManager.Singleton.IsListening)
            {
                connecting = false;
                connectionMessage = "Connection closed. Check the room and try again.";
                UiAudio.Play(UiCue.Denied, .23f);
            }
            if (connecting && Time.unscaledTime >= connectionDeadline)
            {
                LobbyState.Disconnect();
                connecting = false;
                connectionMessage = "Connection timed out. Check the address and try again.";
                UiAudio.Play(UiCue.Denied, .23f);
            }
            UpdateSession(lobby);
            UpdateChrome();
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
            if (blocked) WindowRouter.Open(this, this);
            else WindowRouter.Close(this);
        }

        public void SetWindowFocus(bool focused)
        {
            if (canvas == null) return;
            var group = canvas.GetComponent<CanvasGroup>();
            if (group == null) group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = focused;
            if (focused) SelectFirst();
        }

        public void HandleBack()
        {
            if (page == Page.Settings) GameAudioSettings.Save();
            if (page == Page.GameplayControls) { NavigateBack(Page.Controls); return; }
            if (sessionMenu)
            {
                if (page == Page.Settings) NavigateBack(Page.Room);
                else SetSessionMenu(false);
            }
            else if (page != Page.Main && page != Page.Room)
            {
                if (page == Page.Play) CancelConnection();
                else if (page == Page.HostSetup || page == Page.Browse) LeaveOnlinePage();
                else if (page == Page.EntryClass) NavigateBack(entryReturn);
                else NavigateBack(Page.Main);
            }
        }

        private void NavigateBack(Page next)
        {
            UiAudio.Play(UiCue.Back, .24f);
            Show(next);
        }

        public void CloseWindow() => SetSessionMenu(false);
        void OnDisable()
        {
            if (!preview && page == Page.Settings) GameAudioSettings.Save();
            if (preview) return;
            IsOpen = false;
            WindowRouter.Close(this);
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public void Build(bool forPreview = false)
        {
            if (canvas != null) return;
            preview = forPreview;
            canvas = MenuUi.Canvas("Dark Fantasy Main Menu", transform, 80);
            if (string.IsNullOrEmpty(language))
                language = PlayerPrefs.GetString(LanguagePreference, "en");
            var backdrop = MenuUi.Panel(canvas.transform, "Terminal background", Vector2.zero, Vector2.zero, MenuUi.Background);
            MenuUi.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            var safe = MenuUi.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.zero);
            MenuUi.Stretch(safe);
            frame = MenuUi.Rect("Design frame 1460x820", safe, ResponsiveMenuLayout.DesignSize, Vector2.zero);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            Layout = canvas.gameObject.AddComponent<ResponsiveMenuLayout>();
            Layout.safeRoot = safe;
            Layout.frame = frame;
            var border = new Color(0.17f, 0.145f, 0.105f);
            MenuUi.Panel(frame, "Border top", new Vector2(1460f, 1f), Vector2.zero, border);
            MenuUi.Panel(frame, "Border bottom", new Vector2(1460f, 1f), new Vector2(0f, -819f), border);
            MenuUi.Panel(frame, "Border left", new Vector2(1f, 820f), Vector2.zero, border);
            MenuUi.Panel(frame, "Border right", new Vector2(1f, 820f), new Vector2(1459f, 0f), border);
            MenuUi.Label(frame, "Edition", "DARKFANTASY  v" + Application.version, 22,
                new Vector2(1000f, 36f), new Vector2(66f, -28f));
            var privacy = MenuUi.Button(frame, "Streamer privacy", "", -24f, () =>
            {
                RoomPrivacy.Enabled = !RoomPrivacy.Enabled;
                UpdateChrome();
                Show(page);
            }, UiCue.Adjust);
            SizeButton(privacy, new Vector2(900f, -24f), 220f);
            var ru = MenuUi.Button(frame, "Language ru", "[RU]", -24f, () => SetLanguage("ru", !preview), UiCue.Adjust);
            SizeButton(ru, new Vector2(1190f, -24f), 90f);
            var en = MenuUi.Button(frame, "Language en", "[EN]", -24f, () => SetLanguage("en", !preview), UiCue.Adjust);
            SizeButton(en, new Vector2(1290f, -24f), 90f);
            footer = MenuUi.Label(frame, "Footer", "", 22,
                new Vector2(1320f, 36f), new Vector2(66f, -720f), MenuUi.Green);
            MenuUi.Label(frame, "Prompt", "", 22,
                new Vector2(1320f, 36f), new Vector2(66f, -770f));
            var portraitPanel = MenuUi.Rect("Player portrait", frame, new Vector2(490f, 620f), new Vector2(900f, -90f));
            portrait = portraitPanel.gameObject.AddComponent<PlayerPortrait>();
            portrait.Build();
            UpdateChrome();
            Show(Page.Main);
        }

        public void Show(Page next)
        {
            page = next;
            if (portrait != null) portrait.gameObject.SetActive(page == Page.Main);
            if (body != null)
            {
                body.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(body.gameObject);
                else DestroyImmediate(body.gameObject);
            }
            status = members = null;
            hostButton = joinButton = backButton = codeButton = null;
            browser = null;
            body = MenuUi.Rect("Page " + page, frame, new Vector2(1320f, 620f), new Vector2(66f, -90f));
            switch (page)
            {
                case Page.Main: MainPage(); break;
                case Page.Play: PlayPage(); break;
                case Page.Room: RoomPage(); break;
                case Page.Settings: SettingsPage(); break;
                case Page.Controls: ControlsPage(false); break;
                case Page.GameplayControls: ControlsPage(true); break;
                case Page.Quit: QuitPage(); break;
                case Page.EntryClass: EntryClassPage(); break;
                case Page.HostSetup: HostSetupPage(); break;
                case Page.Browse: BrowsePage(); break;
            }
            if (page == Page.Main)
            {
                foreach (var button in body.GetComponentsInChildren<Button>())
                    SizeButton(button, button.GetComponent<RectTransform>().anchoredPosition, 760f);
                body.Find("Boot log").GetComponent<RectTransform>().sizeDelta = new Vector2(760f, 160f);
            }
            if (page == Page.Room)
            {
                foreach (var button in body.GetComponentsInChildren<Button>())
                    SizeButton(button, button.GetComponent<RectTransform>().anchoredPosition, 630f);
                body.Find("Party members").GetComponent<RectTransform>().sizeDelta = new Vector2(760f, 180f);
            }
            if (page == Page.Room && LobbyState.Instance != null) UpdateSession(LobbyState.Instance);
            if (!preview) SelectFirst();
            ReplayText();
        }

        void ReplayText()
        {
            if (canvas == null) return;
            var labels = canvas.GetComponentsInChildren<TerminalText>();
            int longest = 0;
            foreach (var label in labels) longest = Mathf.Max(longest, TerminalText.VisibleGlyphCount(label.text));
            foreach (var label in labels) label.Replay(2.5f, longest);
        }

        static void SizeButton(Button button, Vector2 position, float width)
        {
            var rect = button.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, 44f);
            var label=button.GetComponentInChildren<Text>().rectTransform;
            MenuUi.Stretch(label);
            label.offsetMin=new Vector2(16,0);label.offsetMax=new Vector2(-16,0);
        }

        void Heading(string command, string title, string subtitle)
        {
            MenuUi.Label(body, "Kicker", command, 22, new Vector2(1320f, 30f), Vector2.zero, MenuUi.Gold);
            MenuUi.Label(body, "Heading", title, 33, new Vector2(1320f, 55f), new Vector2(0f, -38f));
            MenuUi.Label(body, "Subtitle", subtitle, 22, new Vector2(1320f, 40f), new Vector2(0f, -94f), MenuUi.Muted);
        }

        void MainPage()
        {
            MenuUi.Label(body, "Boot", "> boot", 22, new Vector2(1320f, 30f), Vector2.zero);
            MenuUi.Label(body, "Boot log", T(
                "память ................... ok\n\nтела ..................... ожидание игроков",
                "memory ................... ok\n\nbodies ................... waiting for players"),
                22, new Vector2(1280f, 160f), new Vector2(24f, -48f), MenuUi.Muted);
            MenuUi.Button(body, "Play", T("1  НОВАЯ СМЕНА", "1  NEW SHIFT"), -240f, () => Show(Page.Play));
            MenuUi.Button(body, "Join", T("2  ВОЙТИ                         join <комната>", "2  JOIN                          join <room>"), -288f, () => { relay = true; Show(Page.Browse); });
            MenuUi.Button(body, "Settings", T("3  НАСТРОЙКИ", "3  SETTINGS"), -336f, () => Show(Page.Settings));
            MenuUi.Button(body, "Controls", T("4  УПРАВЛЕНИЕ", "4  CONTROLS"), -384f, () => Show(Page.Controls));
            MenuUi.Button(body, "Quit", T("5  ВЫХОД", "5  QUIT"), -432f, () => Show(Page.Quit));
        }

        void PlayPage()
        {
            if (!DirectOptionVisible) relay = true;
            Heading("> party", T("СОБЕРИ КОМПАНИЮ", "GATHER YOUR PARTY"), "");
            hostButton = IllustratedChoice("Host room", "HOST", "Host", new Vector2(0f, -110f), () => ChooseHost());
            joinButton = IllustratedChoice("Join room", "JOIN", "Join", new Vector2(710f, -110f), () => ChooseJoin());
            var nameInput = MenuUi.Input(body, "Player name", playerName, -455f, value =>
            {
                playerName = value;
                if (LobbyState.Instance != null) LobbyState.Instance.localName = value;
            }, T("твоё имя", "your name"));
            PlaceInput(nameInput, 0f, -485f, 610f);
            if (!relay)
            {
                var addressInput = MenuUi.Input(body, "Connection target", address, -455f, value => address = value,
                    T("адрес хоста", "host address"));
                PlaceInput(addressInput, 710f, -485f, 610f);
            }
            status = MenuUi.Label(body, "Connection status", "", 18, new Vector2(1320f, 28f), new Vector2(0f, -530f), MenuUi.Gold);
            backButton = MenuUi.Button(body, "Back", T("<  НАЗАД", "<  BACK"), -560f, CancelConnection, null);
            SizeButton(backButton, new Vector2(0f, -560f), 610f);
            if (DirectOptionVisible)
            {
                // Developer-only switch; players always use online rooms.
                var transport = MenuUi.Button(body, "Transport", T(relay ? "ОНЛАЙН  >" : "НАПРЯМУЮ (DEV)  >", relay ? "ONLINE  >" : "DIRECT (DEV)  >"), -560f,
                    () =>
                    {
                        if (SessionLauncher.Busy || connecting) return;
                        relay = !relay;
                        UiAudio.Play(UiCue.Adjust, .2f);
                        Show(Page.Play);
                    }, null);
                SizeButton(transport, new Vector2(710f, -560f), 610f);
            }
        }

        void ChooseHost()
        {
            if (SessionLauncher.Busy || connecting) return;
            if (!relay) { BeginEntry(Pending.Direct, true, Page.Play); return; }
            if (string.IsNullOrWhiteSpace(roomName)) roomName = playerName;
            Show(Page.HostSetup);
        }

        void ChooseJoin()
        {
            if (SessionLauncher.Busy || connecting) return;
            if (!relay)
            {
                if (string.IsNullOrWhiteSpace(address))
                {
                    connectionMessage = "Enter a host address.";
                    UiAudio.Play(UiCue.Denied, .23f);
                    return;
                }
                BeginEntry(Pending.Direct, false, Page.Play);
                return;
            }
            Show(Page.Browse);
        }

        void HostSetupPage()
        {
            Heading("> host", T("НОВАЯ КОМНАТА", "NEW ROOM"),
                T("Назови комнату и выбери, кто сможет её найти.", "Name the room and choose who can find it."));
            var nameInput = MenuUi.Input(body, "Room name", roomName, -150f,
                value => roomName = value, T("название комнаты", "room name"));
            PlaceInput(nameInput, 0f, -190f, 900f);
            nameInput.characterLimit = SessionCatalog.MaxRoomNameChars;
            var visibility = MenuUi.Button(body, "Room visibility", "", -250f, () =>
            {
                roomListed = !roomListed;
                Show(Page.HostSetup);
            }, UiCue.Adjust);
            visibility.GetComponentInChildren<Text>().text = roomListed
                ? T("ВИДИМОСТЬ:  В СПИСКЕ КОМНАТ", "VISIBILITY:  LISTED")
                : T("ВИДИМОСТЬ:  ТОЛЬКО ПО КОДУ", "VISIBILITY:  CODE ONLY");
            SizeButton(visibility, new Vector2(0f, -250f), 900f);
            MenuUi.Label(body, "Visibility note", roomListed
                    ? T("Комнату увидят все в списке. Код тоже работает.", "Everyone sees the room in the list. The code works too.")
                    : T("Комнаты нет в списке. Войти можно только по коду.", "The room is not listed. Players join with its code."),
                22, new Vector2(1320f, 32f), new Vector2(0f, -302f), MenuUi.Muted);
            hostButton = MenuUi.Button(body, "Create room", T("СОЗДАТЬ КОМНАТУ  >", "CREATE ROOM  >"), -360f,
                () => BeginEntry(Pending.HostRoom, true, Page.HostSetup), null);
            SizeButton(hostButton, new Vector2(0f, -360f), 900f);
            status = MenuUi.Label(body, "Connection status", "", 18, new Vector2(1320f, 28f), new Vector2(0f, -530f), MenuUi.Gold);
            backButton = MenuUi.Button(body, "Back", T("<  НАЗАД", "<  BACK"), -560f, LeaveOnlinePage, null);
            SizeButton(backButton, new Vector2(0f, -560f), 610f);
        }

        void BrowsePage()
        {
            relay = true;
            Heading("> join", T("КОМНАТЫ", "ROOMS"),
                T("Выбери комнату из списка или войди по коду.", "Pick a room from the list or join with a code."));
            browser = SessionBrowser.Create(body, "Room list", new Vector2(1320f, 300f), new Vector2(0f, -140f),
                SessionEntryPoint.Hub, () => language == "ru" && !UiLanguage.UsesEnglishCastleCopy, entry =>
                {
                    pendingSessionId = entry.Id;
                    BeginEntry(Pending.JoinListed, false, Page.Browse);
                });
            var codeInput = MenuUi.Input(body, "Connection target", joinCode, -455f,
                value => joinCode = value, T("код комнаты", "room code"));
            PlaceInput(codeInput, 0f, -485f, 610f);
            if (RoomPrivacy.Enabled)
            {
                codeInput.contentType = InputField.ContentType.Password;
                codeInput.asteriskChar = '*';
                codeInput.ForceLabelUpdate();
            }
            codeButton = MenuUi.Button(body, "Join by code", T("ВОЙТИ ПО КОДУ  >", "JOIN WITH CODE  >"), -481f,
                () => BeginEntry(Pending.JoinCode, false, Page.Browse), null);
            SizeButton(codeButton, new Vector2(710f, -481f), 610f);
            status = MenuUi.Label(body, "Connection status", "", 18, new Vector2(1320f, 28f), new Vector2(0f, -530f), MenuUi.Gold);
            backButton = MenuUi.Button(body, "Back", T("<  НАЗАД", "<  BACK"), -560f, LeaveOnlinePage, null);
            SizeButton(backButton, new Vector2(0f, -560f), 610f);
            var refresh = MenuUi.Button(body, "Refresh rooms", T("ОБНОВИТЬ СПИСОК", "REFRESH LIST"), -560f,
                () => { if (browser != null) browser.Refresh(); }, UiCue.Adjust);
            SizeButton(refresh, new Vector2(710f, -560f), 610f);
        }

        void LeaveOnlinePage()
        {
            if (SessionLauncher.Busy) return;
            if (connecting) LobbyState.Disconnect();
            connecting = false;
            connectionMessage = "";
            NavigateBack(Page.Play);
        }

        static void PlaceInput(InputField input, float x, float y, float width)
        {
            var rect = input.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, 36f);
            MenuUi.Stretch(input.textComponent.rectTransform);
            input.textComponent.rectTransform.offsetMin=new Vector2(16,0);
            input.textComponent.rectTransform.offsetMax=new Vector2(-16,0);
            var label = rect.parent.Find(input.name + " label").GetComponent<RectTransform>();
            label.anchoredPosition = new Vector2(x, y + 30f);
            label.sizeDelta = new Vector2(width, 28f);
        }

        Button IllustratedChoice(string name, string title, string asset, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            var button = MenuUi.Button(body, name, title, position.y, action);
            var rect = button.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(610f, 335f);
            button.transition = Selectable.Transition.None;
            button.GetComponentInChildren<Text>().gameObject.SetActive(false);
            var label=UiLayout.Text("Terminal33",rect,"Title",title,new Vector2(610,42),new Vector2(0,-293));
            label.alignment=TextAnchor.MiddleCenter;
            AddCharacterArt(rect, asset, new Vector2(305f, -145f), new Vector2(530f, 290f), button.gameObject);
            return button;
        }

        static void AddCharacterArt(Transform parent, string asset, Vector2 center, Vector2 bounds, GameObject motionHost)
        {
            var texture = Resources.Load<Texture2D>("MenuArt/" + asset);
            if (texture == null) { Debug.LogError("Menu character missing: " + asset); return; }
            float fit = Mathf.Min(bounds.x / texture.width, bounds.y / texture.height);
            var rect = MenuUi.Rect("Character " + asset, parent, new Vector2(texture.width, texture.height) * fit, center);
            rect.pivot = new Vector2(0.5f, 0.5f);
            var image = UiPrefabLibrary.Instantiate("ModelViewport",rect).GetComponent<RawImage>();
            MenuUi.Stretch(image.rectTransform);
            image.texture = texture;
            image.raycastTarget = motionHost.GetComponent<Button>() == null;
            motionHost.AddComponent<MenuCharacterArt>().Bind(image);
        }

        void CancelConnection()
        {
            if (SessionLauncher.Busy) return;
            if (connecting) LobbyState.Disconnect();
            connecting = false;
            connectionMessage = "";
            NavigateBack(Page.Main);
        }

        void BeginEntry(Pending action, bool host, Page from)
        {
            if (SessionLauncher.Busy || connecting) return;
            if (action == Pending.JoinCode && string.IsNullOrWhiteSpace(joinCode))
            {
                connectionMessage = "Enter a room code.";
                UiAudio.Play(UiCue.Denied, .23f);
                return;
            }
            connectionMessage = "";
            pending = action;
            pendingHost = host;
            entryReturn = from;
            Show(Page.EntryClass);
        }

        void EntryClassPage()
        {
            Heading("> character", T("ПЕРСОНАЖ", "CHARACTER"),
                T("Выберите класс перед входом в хаб.", "Choose your class before entering the hub."));
            var manager = NetworkManager.Singleton;
            var prefab = manager != null ? manager.NetworkConfig.PlayerPrefab : null;
            var equipment = prefab != null ? prefab.GetComponent<DarkFantasy.Equipment.NetworkEquipment>() : null;
            var catalog = equipment != null ? equipment.Catalog : null;
            if (catalog == null || !catalog.EnsureReady())
                MenuUi.Label(body, "Class unavailable", T("Не удалось загрузить классы.", "Classes could not be loaded."),
                    22, new Vector2(1320, 60), new Vector2(0, -160), MenuUi.Muted);
            else
                for (int i = 0; i < catalog.ClassCount; i++)
                {
                    var definition = catalog.ClassAt(i);
                    ushort id = definition.Id;
                    MenuUi.Button(body, "Entry class " + id, definition.DisplayName, -160f - i * 60f, () =>
                    {
                        if (SessionLauncher.Busy || connecting || manager == null || manager.IsListening) return;
                        manager.NetworkConfig.ConnectionData = EntryClassPayload.Encode(id);
                        Show(entryReturn);
                        BeginConnection(pendingHost);
                    }, null);
                }
            MenuUi.Button(body, "Back", T("<  НАЗАД", "<  BACK"), -560, () => NavigateBack(entryReturn), null);
        }

        void BeginConnection(bool host)
        {
            if (SessionLauncher.Busy || connecting) return;
            if (LobbyState.Instance != null) LobbyState.Instance.localName = playerName;
            connectionMessage = "";
            if (pending == Pending.Direct && !host && string.IsNullOrWhiteSpace(address))
            {
                connectionMessage = "Enter a host address.";
                UiAudio.Play(UiCue.Denied, .23f);
                return;
            }
            UiAudio.Play(UiCue.Confirm, .24f);
            connecting = true;
            if (pending == Pending.Direct)
            {
                connectionDeadline = Time.unscaledTime + 15f;
                if (host) LobbyState.StartHost(); else LobbyState.StartClient(address.Trim());
                return;
            }
            // Sign-in, the room request and the NGO handshake are separate asynchronous steps.
            // Keep the menu busy until all finish; start the handshake timeout once the room is ready.
            connectionDeadline = float.PositiveInfinity;
            SessionLauncher.UseEntry(SessionEntryPoint.Hub);
            switch (pending)
            {
                case Pending.HostRoom: SessionLauncher.Host(SessionEntryPoint.Hub, roomName, playerName, roomListed); break;
                case Pending.JoinListed: SessionLauncher.Join(pendingSessionId); break;
                case Pending.JoinCode: SessionLauncher.JoinByCode(joinCode); break;
            }
        }

        void RoomPage()
        {
            bool hosting = LobbyState.Instance == null || LobbyState.Instance.IsHost;
            var roleArt = MenuUi.Rect("Room character", body, new Vector2(460f, 510f), new Vector2(850f, -70f));
            AddCharacterArt(roleArt, hosting ? "Host" : "Join", new Vector2(230f, -220f), new Vector2(420f, 430f), roleArt.gameObject);
            MenuUi.Label(roleArt, "Role", hosting ? "HOST" : "JOIN", 33, new Vector2(460f, 44f),
                new Vector2(0f, -463f), MenuUi.Gold).alignment = TextAnchor.MiddleCenter;
            Heading("> party", T("КОМАНДА", "PARTY"), T("Соберитесь у портала, чтобы начать вылазку.", "Gather inside the portal to begin the expedition."));
            members = MenuUi.Label(body, "Party members", "", 22,
                new Vector2(760f, 180f), new Vector2(0f, -140f));
            status = MenuUi.Label(body, "Room code", "", 22, new Vector2(760f, 40f), new Vector2(0f, -325f), MenuUi.Gold);
            MenuUi.Button(body, "Copy code", T("КОПИРОВАТЬ КОД", "COPY ROOM CODE"), -370f,
                () => GUIUtility.systemCopyBuffer = SessionLauncher.JoinCode, UiCue.Connected);
            MenuUi.Button(body, "Resume", T("ВЕРНУТЬСЯ В ИГРУ", "RESUME"), -418f, () => SetSessionMenu(false), null);
            MenuUi.Button(body, "Settings", T("НАСТРОЙКИ", "SETTINGS"), -466f, () => Show(Page.Settings));
            MenuUi.Button(body, "Disconnect", T("<  ПОКИНУТЬ КОМНАТУ", "<  LEAVE ROOM"), -560f,
                () => { sessionMenu = false; LobbyState.Disconnect(); }, UiCue.Back);
        }

        public void SetSessionMenu(bool open)
        {
            if (open && NetPlayer.Local != null) NetPlayer.Local.GetComponent<DarkFantasy.Equipment.PlayerEquipmentPanel>()?.CloseForMenu();
            sessionMenu = open;
            if (open) { if (canvas == null) Build(); Show(Page.Room); BlockGameplayInput(true); }
            else
            {
                IsOpen = false;
                BlockGameplayInput(false);
                if (canvas != null) canvas.gameObject.SetActive(false);
            }
        }

        void SettingsPage()
        {
            Heading("> settings", T("НАСТРОЙКИ", "SETTINGS"), T("Звук, экран и приватность.", "Sound, display and privacy."));
            VolumeSlider("Master volume", T("ОБЩАЯ ГРОМКОСТЬ", "MASTER VOLUME"), -148f, GameAudioSettings.MasterVolume, GameAudioSettings.SetMasterVolume);
            VolumeSlider("Music volume", T("МУЗЫКА", "MUSIC"), -220f, GameAudioSettings.MusicVolume, GameAudioSettings.SetMusicVolume);
            VolumeSlider("SFX volume", T("ЗВУКОВЫЕ ЭФФЕКТЫ", "SOUND EFFECTS"), -292f, GameAudioSettings.SfxVolume, GameAudioSettings.SetSfxVolume);
            bool fullscreenValue = Screen.fullScreen;
            var fullscreen = MenuUi.Button(body, "Fullscreen", "", -374f, () =>
            {
                fullscreenValue = !fullscreenValue;
                Screen.fullScreen = fullscreenValue;
                PlayerPrefs.SetInt("DarkFantasy.Fullscreen", fullscreenValue ? 1 : 0);
            }, UiCue.Adjust);
            System.Func<string> label = () => T("ПОЛНЫЙ ЭКРАН: ", "FULLSCREEN: ") + (fullscreenValue ? T("ВКЛ", "ON") : T("ВЫКЛ", "OFF"));
            fullscreen.GetComponentInChildren<Text>().text = label();
            fullscreen.onClick.AddListener(() => fullscreen.GetComponentInChildren<Text>().text = label());
            var streamer = MenuUi.Button(body, "Streamer mode", "", -424f, () => RoomPrivacy.Enabled = !RoomPrivacy.Enabled, UiCue.Adjust);
            System.Func<string> streamerLabel = () => T("РЕЖИМ СТРИМЕРА: ", "STREAMER MODE: ") +
                (RoomPrivacy.Enabled ? T("ВКЛ", "ON") : T("ВЫКЛ", "OFF"));
            streamer.GetComponentInChildren<Text>().text = streamerLabel();
            streamer.onClick.AddListener(() => streamer.GetComponentInChildren<Text>().text = streamerLabel());
            MenuUi.Label(body, "Adaptive note", T("Масштаб интерфейса подстраивается под окно.\nЯзык: [RU] [EN] в правом верхнем углу.",
                "The interface scales with your window.\nLanguage: [RU] [EN] at the top right."), 22,
                new Vector2(1320f, 70f), new Vector2(0f, -480f), MenuUi.Muted);
            MenuUi.Button(body, "Back", T("<  НАЗАД", "<  BACK"), -560f, () => { PlayerPrefs.Save(); NavigateBack(sessionMenu ? Page.Room : Page.Main); }, null);
        }

        void VolumeSlider(string name, string label, float y, float initial, UnityEngine.Events.UnityAction<float> apply)
        {
            MenuUi.Label(body, name + " label", label, 22, new Vector2(1320f, 30f), new Vector2(0f, y));
            var slider = UiLayout.At<UiSoundSlider>("Slider", body, name, new Vector2(600f, 30f), new Vector2(0f, y - 32f));
            slider.minValue = 0f; slider.maxValue = 1f; slider.wholeNumbers = false;
            slider.SetValueWithoutNotify(initial);
            var valueLabel = MenuUi.Label(body, name + " value", Mathf.RoundToInt(initial * 100f) + "%", 22,
                new Vector2(180f, 34f), new Vector2(640f, y - 32f), MenuUi.Gold);
            slider.onValueChanged.AddListener(value =>
            {
                apply(value);
                valueLabel.text = Mathf.RoundToInt(value * 100f) + "%";
            });
        }

        void ControlsPage(bool gameplay)
        {
            Heading("> controls", T("УПРАВЛЕНИЕ", "CONTROLS"), gameplay
                ? T("Карта, предметы и голос.", "Map, items and voice.")
                : T("Клавиатура и мышь.", "Keyboard and mouse."));
            var binds = DarkFantasy.Castle.CastleControls.Current();
            string[] keys = gameplay
                ? new[] { Bindings.Name(Bindings.KeyFor(Bindings.Action.Map, Key.M)), binds.Equipment, binds.Inspect, binds.Throw, binds.Skip,
                    Bindings.Name(Bindings.KeyFor(Bindings.Action.Microphone, Key.P)), Bindings.Name(Bindings.VoicePanel) }
                : new[] { binds.Move, "MOUSE", binds.Sprint, binds.Jump, binds.Take, Bindings.Name(Bindings.Back) };
            string[] values = gameplay
                ? new[] { T("Карта", "Map"), T("Экипировка", "Equipment"), T("Осмотреть предмет", "Inspect item"),
                    T("Бросить предмет", "Throw item"), T("Пропустить подсказку", "Skip hint"), T("Переключить микрофон", "Toggle microphone"), T("Настройки голоса", "Voice settings") }
                : new[] { T("Движение", "Move"), T("Осмотреться", "Look around"), T("Бег", "Sprint"), T("Прыжок", "Jump"),
                    T("Поднять / использовать предмет", "Pick up / use held item"), T("Освободить / захватить курсор", "Release / lock cursor") };
            for (int i = 0; i < keys.Length; i++)
            {
                MenuUi.Label(body, "Key " + i, keys[i], 22, new Vector2(240f, 40f), new Vector2(0f, -155f - i * 52f), MenuUi.Gold);
                MenuUi.Label(body, "Binding " + i, values[i], 22, new Vector2(1040f, 40f), new Vector2(260f, -155f - i * 52f));
            }
            if (!gameplay)
                MenuUi.Button(body, "Gameplay controls", T("КАРТА, ПРЕДМЕТЫ И ГОЛОС  >", "MAP, ITEMS AND VOICE  >"), -512f, () => Show(Page.GameplayControls));
            MenuUi.Button(body, "Back", T("<  НАЗАД", "<  BACK"), -564f, () => NavigateBack(gameplay ? Page.Controls : Page.Main), null);
        }

        void QuitPage()
        {
            Heading("> quit", T("ВЫЙТИ ИЗ ИГРЫ?", "QUIT THE GAME?"), T("Подтверди выход на рабочий стол.", "Confirm exit to desktop."));
            MenuUi.Button(body, "Confirm quit", T("1  ВЫЙТИ", "1  QUIT TO DESKTOP"), -220f, () => Application.Quit());
            MenuUi.Button(body, "Cancel quit", T("2  ОСТАТЬСЯ", "2  STAY HERE"), -268f, () => NavigateBack(Page.Main), null);
        }

        string ConnectionStatus()
        {
            if (connectionMessage.Contains("timed out")) return T("Время ожидания истекло. Проверьте комнату и сеть.", "Connection timed out. Check the room and network.");
            if (connectionMessage.Contains("closed")) return T("Соединение закрыто. Попробуйте ещё раз.", "Connection closed. Please try again.");
            if (connectionMessage.Contains("address")) return T("Введите адрес хоста.", "Enter a host address.");
            if (connectionMessage.Contains("room code")) return T("Введите код комнаты.", "Enter a room code.");
            string value = SessionLauncher.Status;
            if (!relay || string.IsNullOrEmpty(value)) return "";
            if (value == SessionLauncher.StatusSigningIn) return T("Авторизация...", "Signing in...");
            if (value == SessionLauncher.StatusCreating) return T("Создание комнаты...", "Creating room...");
            if (value == SessionLauncher.StatusJoining) return T("Подключение к комнате...", "Joining room...");
            if (value == SessionLauncher.StatusHosting || value == SessionLauncher.StatusJoined) return T("Сеанс готов.", "Session ready.");
            if (value == SessionLauncher.StatusNeedCode) return T("Введите код комнаты.", "Enter a room code.");
            if (value == SessionLauncher.StatusUnavailable) return T("Комната недоступна: заполнена, закрыта или удалена.", "Room unavailable: full, closed or gone.");
            if (value == SessionLauncher.StatusMismatch) return T("Это комната другой сцены или версии игры.", "That room is for another place or game version.");
            if (value == SessionLauncher.StatusNotLinked) return T("Онлайн-сервисы не настроены в этой сборке.", "Online services are not set up in this build.");
            return T("Не удалось подключиться. Проверьте сеть.", "Connection failed. Check the network.");
        }

        void UpdateSession(LobbyState lobby)
        {
            if (page == Page.Play || page == Page.HostSetup || page == Page.Browse)
            {
                bool busy = SessionLauncher.Busy || connecting;
                if (hostButton != null) hostButton.interactable = !busy;
                if (joinButton != null) joinButton.interactable = !busy;
                if (codeButton != null) codeButton.interactable = !busy && !string.IsNullOrWhiteSpace(joinCode);
                if (browser != null) browser.Interactable = !busy;
                if (backButton != null)
                {
                    backButton.interactable = !SessionLauncher.Busy;
                    backButton.GetComponentInChildren<Text>().text = connecting ? T("<  ОТМЕНИТЬ ПОДКЛЮЧЕНИЕ", "<  CANCEL CONNECTION") : T("<  НАЗАД", "<  BACK");
                }
                if (status != null) status.text = connecting && !SessionLauncher.Busy ? T("Подключение...", "Connecting...") : ConnectionStatus();
            }
            if (page != Page.Room || lobby == null) return;
            var text = new StringBuilder();
            for (int i = 0; i < lobby.Members.Count; i++)
            {
                var member = lobby.Members[i];
                // Disable rich text on externally supplied player names.
                text.Append(">  ").AppendLine(member.Name);
            }
            members.supportRichText = false;
            members.text = text.ToString();
            status.text = string.IsNullOrEmpty(SessionLauncher.JoinCode) ? T("Прямое соединение", "Direct connection") : T("КОД КОМНАТЫ   ", "ROOM CODE   ") + RoomPrivacy.Display(SessionLauncher.JoinCode, RoomPrivacy.Enabled);
            body.Find("Copy code").GetComponent<Button>().interactable = !string.IsNullOrEmpty(SessionLauncher.JoinCode);
        }

        void SelectFirst()
        {
            if (EventSystem.current == null || body == null) return;
            foreach (var candidate in body.GetComponentsInChildren<Selectable>())
            {
                if (!candidate.IsInteractable()) continue;
                EventSystem.current.SetSelectedGameObject(candidate.gameObject);
                break;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RestorePreferences()
        {
            IsOpen = false;
            AudioListener.volume = 1f;
            if (PlayerPrefs.HasKey("DarkFantasy.Fullscreen"))
                Screen.fullScreen = PlayerPrefs.GetInt("DarkFantasy.Fullscreen") != 0;
        }
    }
}
