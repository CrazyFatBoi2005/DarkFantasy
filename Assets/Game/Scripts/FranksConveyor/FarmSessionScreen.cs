using DarkFantasy.Net;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.FranksConveyor
{
    /// <summary>
    /// Entry screen of Frank's Farm when it runs on its own: create a room, find one in the shared
    /// room list, join by code or play solo. Built from the same shared prefabs and terminal style as
    /// the main menu; <see cref="FarmSheepPlaytest"/> keeps owning approval, spawns and the session.
    /// The direct-IP launcher stays as a hidden developer option.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FarmSessionScreen : MonoBehaviour
    {
        enum Page { Main, Host, Browse }

        FarmSheepPlaytest farm;
        NetworkManager manager;
        Canvas canvas;
        RectTransform frame, body;
        Text status;
        Button[] actions = new Button[0];
        SessionBrowser browser;
        Page page;
        string roomName = "";
        string joinCode = "";
        string address = "127.0.0.1";
        bool roomListed = true;
        bool onlineAttempt;
        string message = "";

        static bool Russian => UiLanguage.Text("ru", "en") == "ru";
        static string T(string ru, string en) => UiLanguage.Text(ru, en);

        static bool DirectOptionVisible =>
            Debug.isDebugBuild || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-direct-connect") >= 0;

        public void Bind(FarmSheepPlaytest owner, NetworkManager network)
        {
            farm = owner;
            manager = network;
        }

        string PlayerName
        {
            get => LobbyState.Instance != null ? LobbyState.Instance.localName : "Player";
            set { if (LobbyState.Instance != null) LobbyState.Instance.localName = value; }
        }

        bool Busy => SessionLauncher.Busy || farm.Starting;

        void Update()
        {
            if (farm == null || manager == null) return;
            bool visible = !manager.IsConnectedClient && !DarkFantasy.UI.AdaptiveMainMenu.IsOpen;
            if (visible && canvas == null) Build();
            if (canvas == null) return;
            if (canvas.gameObject.activeSelf != visible)
            {
                canvas.gameObject.SetActive(visible);
                if (visible) { Show(Page.Main); MenuUi.EnsureEventSystem(); }
            }
            if (!visible) return;

            // An online attempt that ends without a running NetworkManager failed; let the farm undo
            // what it prepared so the next attempt starts clean.
            if (onlineAttempt && !SessionLauncher.Busy && !manager.IsListening)
            {
                onlineAttempt = false;
                farm.AbortLaunch();
            }

            bool busy = Busy || onlineAttempt && !manager.IsConnectedClient;
            foreach (var action in actions) if (action != null) action.interactable = !busy;
            if (browser != null) browser.Interactable = !busy;
            if (status != null) status.text = busy && !SessionLauncher.Busy ? T("Подключение...", "Connecting...") : StatusText();
        }

        void Build()
        {
            canvas = MenuUi.Canvas("Farm session screen", transform, 70);
            var backdrop = MenuUi.Panel(canvas.transform, "Backdrop", Vector2.zero, Vector2.zero,
                new Color(MenuUi.Background.r, MenuUi.Background.g, MenuUi.Background.b, .86f));
            MenuUi.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            var safe = MenuUi.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.zero);
            MenuUi.Stretch(safe);
            frame = MenuUi.Rect("Design frame 1460x820", safe, ResponsiveMenuLayout.DesignSize, Vector2.zero);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            var layout = canvas.gameObject.AddComponent<ResponsiveMenuLayout>();
            layout.safeRoot = safe;
            layout.frame = frame;
            var ru = MenuUi.Button(frame, "Language ru", "", -24f, () => SetLanguage("ru"), UiCue.Adjust);
            Size(ru, new Vector2(1190f, -24f), 90f);
            var en = MenuUi.Button(frame, "Language en", "", -24f, () => SetLanguage("en"), UiCue.Adjust);
            Size(en, new Vector2(1290f, -24f), 90f);
            MenuUi.EnsureEventSystem();
            Show(Page.Main);
        }

        void SetLanguage(string code)
        {
            PlayerPrefs.SetString(AdaptiveMainMenu.LanguagePreference, code);
            PlayerPrefs.Save();
            Show(page);
        }

        void Show(Page next)
        {
            page = next;
            if (body != null) Destroy(body.gameObject);
            status = null;
            browser = null;
            body = MenuUi.Rect("Page " + page, frame, new Vector2(1320f, 680f), new Vector2(66f, -80f));
            frame.Find("Language ru").GetComponentInChildren<Text>().text = Russian ? "[RU]" : " ru ";
            frame.Find("Language en").GetComponentInChildren<Text>().text = Russian ? " en " : "[EN]";
            switch (page)
            {
                case Page.Main: MainPage(); break;
                case Page.Host: HostPage(); break;
                case Page.Browse: BrowsePage(); break;
            }
            status = MenuUi.Label(body, "Connection status", "", 18, new Vector2(1320f, 28f), new Vector2(0f, -600f), MenuUi.Gold);
            Select();
        }

        void Heading(string command, string title, string subtitle)
        {
            MenuUi.Label(body, "Kicker", command, 22, new Vector2(1320f, 30f), Vector2.zero, MenuUi.Gold);
            MenuUi.Label(body, "Heading", title, 33, new Vector2(1320f, 55f), new Vector2(0f, -38f));
            MenuUi.Label(body, "Subtitle", subtitle, 22, new Vector2(1320f, 40f), new Vector2(0f, -94f), MenuUi.Muted);
        }

        void MainPage()
        {
            Heading("> farm", farm.LauncherTitle.ToUpperInvariant(),
                T("Собери группу онлайн или начни один.", "Gather a party online or start alone."));
            var name = Input("Player name", PlayerName, T("твоё имя", "your name"), 0f, -178f, 610f, value => PlayerName = value);
            name.characterLimit = LobbyCodec.MaxNameChars;
            var host = Choice("Host game", T("1  СОЗДАТЬ ИГРУ", "1  HOST GAME"), -240f, () =>
            {
                if (string.IsNullOrWhiteSpace(roomName)) roomName = PlayerName;
                Show(Page.Host);
            });
            var find = Choice("Find game", T("2  НАЙТИ ИГРУ", "2  FIND GAME"), -292f, () => Show(Page.Browse));
            var solo = Choice("Play solo", T("3  ИГРАТЬ ОДНОМУ", "3  PLAY SOLO"), -344f, () => StartDirect(true, true));
            actions = new[] { host, find, solo };
            if (DirectOptionVisible)
            {
                // Developer-only: the old address launcher, kept for local tests and LAN.
                Input("Direct address", address, T("адрес хоста (dev)", "host address (dev)"), 0f, -440f, 610f, value => address = value);
                var directHost = Choice("Direct host", T("НАПРЯМУЮ (DEV): СОЗДАТЬ", "DIRECT (DEV): HOST"), -500f, () => StartDirect(true, false));
                Size(directHost, new Vector2(0f, -500f), 610f);
                var directJoin = Choice("Direct join", T("НАПРЯМУЮ (DEV): ВОЙТИ", "DIRECT (DEV): JOIN"), -500f, () => StartDirect(false, false));
                Size(directJoin, new Vector2(710f, -500f), 610f);
                actions = new[] { host, find, solo, directHost, directJoin };
            }
        }

        void HostPage()
        {
            Heading("> host", T("НОВАЯ КОМНАТА", "NEW ROOM"),
                T("Назови комнату и выбери, кто сможет её найти.", "Name the room and choose who can find it."));
            var name = Input("Room name", roomName, T("название комнаты", "room name"), 0f, -190f, 900f, value => roomName = value);
            name.characterLimit = SessionCatalog.MaxRoomNameChars;
            var visibility = Choice("Room visibility", roomListed
                ? T("ВИДИМОСТЬ:  В СПИСКЕ КОМНАТ", "VISIBILITY:  LISTED")
                : T("ВИДИМОСТЬ:  ТОЛЬКО ПО КОДУ", "VISIBILITY:  CODE ONLY"), -250f, () =>
            {
                roomListed = !roomListed;
                Show(Page.Host);
            });
            Size(visibility, new Vector2(0f, -250f), 900f);
            MenuUi.Label(body, "Visibility note", roomListed
                    ? T("Комнату увидят все в списке. Код тоже работает.", "Everyone sees the room in the list. The code works too.")
                    : T("Комнаты нет в списке. Войти можно только по коду.", "The room is not listed. Players join with its code."),
                22, new Vector2(1320f, 32f), new Vector2(0f, -302f), MenuUi.Muted);
            var create = Choice("Create room", T("СОЗДАТЬ КОМНАТУ  >", "CREATE ROOM  >"), -360f, StartHost);
            Size(create, new Vector2(0f, -360f), 900f);
            var back = Choice("Back", T("<  НАЗАД", "<  BACK"), -630f, () => Show(Page.Main));
            Size(back, new Vector2(0f, -630f), 610f);
            actions = new[] { visibility, create, back };
        }

        void BrowsePage()
        {
            Heading("> join", T("КОМНАТЫ ФЕРМЫ", "FARM ROOMS"),
                T("Выбери комнату из списка или войди по коду.", "Pick a room from the list or join with a code."));
            browser = SessionBrowser.Create(body, "Room list", new Vector2(1320f, 340f), new Vector2(0f, -140f),
                SessionEntryPoint.Farm, () => Russian, entry => StartJoin(entry.Id, null));
            var code = Input("Room code", joinCode, T("код комнаты", "room code"), 0f, -540f, 610f, value => joinCode = value);
            if (RoomPrivacy.Enabled)
            {
                code.contentType = InputField.ContentType.Password;
                code.asteriskChar = '*';
                code.ForceLabelUpdate();
            }
            var byCode = Choice("Join by code", T("ВОЙТИ ПО КОДУ  >", "JOIN WITH CODE  >"), -536f, () => StartJoin(null, joinCode));
            Size(byCode, new Vector2(710f, -536f), 610f);
            var back = Choice("Back", T("<  НАЗАД", "<  BACK"), -630f, () => Show(Page.Main));
            Size(back, new Vector2(0f, -630f), 610f);
            var refresh = Choice("Refresh rooms", T("ОБНОВИТЬ СПИСОК", "REFRESH LIST"), -630f, () => browser?.Refresh());
            Size(refresh, new Vector2(710f, -630f), 610f);
            actions = new[] { byCode, back, refresh };
        }

        // ---------------------------------------------------------------- actions

        void StartHost()
        {
            if (Busy || !farm.PrepareLaunch(true, false)) return;
            message = "";
            onlineAttempt = true;
            SessionLauncher.Host(SessionEntryPoint.Farm, roomName, PlayerName, roomListed);
        }

        void StartJoin(string sessionId, string code)
        {
            if (Busy) return;
            if (sessionId == null && string.IsNullOrWhiteSpace(code))
            {
                message = "code";
                UiAudio.Play(UiCue.Denied, .23f);
                return;
            }
            if (!farm.PrepareLaunch(false, false)) return;
            message = "";
            onlineAttempt = true;
            SessionLauncher.UseEntry(SessionEntryPoint.Farm);
            if (sessionId != null) SessionLauncher.Join(sessionId);
            else SessionLauncher.JoinByCode(code);
        }

        void StartDirect(bool host, bool solo)
        {
            if (Busy) return;
            message = "";
            farm.Address = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            if (!farm.Launch(host, solo)) message = "failed";
        }

        string StatusText()
        {
            if (message == "code") return T("Введите код комнаты.", "Enter a room code.");
            if (message == "failed") return T("Не удалось начать игру.", "The game could not start.");
            string value = SessionLauncher.Status;
            if (string.IsNullOrEmpty(value)) return "";
            if (value == SessionLauncher.StatusSigningIn) return T("Авторизация...", "Signing in...");
            if (value == SessionLauncher.StatusCreating) return T("Создание комнаты...", "Creating room...");
            if (value == SessionLauncher.StatusJoining) return T("Подключение к комнате...", "Joining room...");
            if (value == SessionLauncher.StatusHosting || value == SessionLauncher.StatusJoined) return T("Сеанс готов.", "Session ready.");
            if (value == SessionLauncher.StatusUnavailable) return T("Комната недоступна: заполнена, закрыта или удалена.", "Room unavailable: full, closed or gone.");
            if (value == SessionLauncher.StatusMismatch) return T("Это комната другой сцены или версии игры.", "That room is for another place or game version.");
            if (value == SessionLauncher.StatusNotLinked) return T("Онлайн-сервисы не настроены в этой сборке.", "Online services are not set up in this build.");
            if (value == SessionLauncher.StatusNeedCode) return T("Введите код комнаты.", "Enter a room code.");
            return T("Не удалось подключиться. Проверьте сеть.", "Connection failed. Check the network.");
        }

        // ---------------------------------------------------------------- widgets

        Button Choice(string name, string label, float y, UnityEngine.Events.UnityAction action)
        {
            var button = MenuUi.Button(body, name, label, y, action, null);
            Size(button, new Vector2(0f, y), 760f);
            return button;
        }

        InputField Input(string name, string initial, string caption, float x, float y, float width, UnityEngine.Events.UnityAction<string> changed)
        {
            var input = MenuUi.Input(body, name, initial, y + 30f, changed, caption);
            var rect = input.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, 36f);
            MenuUi.Stretch(input.textComponent.rectTransform);
            input.textComponent.rectTransform.offsetMin = new Vector2(16, 0);
            input.textComponent.rectTransform.offsetMax = new Vector2(-16, 0);
            var label = body.Find(name + " label").GetComponent<RectTransform>();
            label.anchoredPosition = new Vector2(x, y + 30f);
            label.sizeDelta = new Vector2(width, 28f);
            return input;
        }

        static void Size(Button button, Vector2 position, float width)
        {
            var rect = button.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, 44f);
            var label = button.GetComponentInChildren<Text>().rectTransform;
            MenuUi.Stretch(label);
            label.offsetMin = new Vector2(16, 0);
            label.offsetMax = new Vector2(-16, 0);
        }

        void Select()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || body == null) return;
            foreach (var candidate in body.GetComponentsInChildren<Selectable>())
            {
                if (!candidate.IsInteractable()) continue;
                events.SetSelectedGameObject(candidate.gameObject);
                break;
            }
        }
    }
}
