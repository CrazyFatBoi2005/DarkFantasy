using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Online rooms through Unity Multiplayer Services sessions: a host publishes a room that other
    /// players find in a list, or hands out its code. The connection itself still runs through Relay,
    /// so nobody forwards a port. Replaces the earlier code-only RelayLauncher; the direct-IP path in
    /// <see cref="LobbyState"/> stays as a hidden developer option.
    /// </summary>
    public static class SessionLauncher
    {
        public const string StatusSigningIn = "signing in…";
        public const string StatusCreating = "creating…";
        public const string StatusJoining = "joining…";
        public const string StatusHosting = "hosting";
        public const string StatusJoined = "joined";
        public const string StatusNeedCode = "enter a join code";
        public const string StatusAlreadyConnected = "already connected";
        public const string StatusUnavailable = "room unavailable";
        public const string StatusMismatch = "room belongs to another place or build";
        public const string StatusNotLinked = "UGS not linked: Project Settings ▸ Services";

        public enum BrowseState { Idle, Loading, Ready, Failed }

        /// <summary>Room code of the current session, for host and clients. Empty otherwise.</summary>
        public static string JoinCode { get; private set; } = "";

        static string status = "";
        /// <summary>Last thing that happened, for the menu. Also carries the failure text.</summary>
        public static string Status
        {
            get => RoomPrivacy.Enabled ? RoomPrivacy.SafeStatus(status) : status;
            private set => status = value;
        }

        /// <summary>True while signing in, creating or joining.</summary>
        public static bool Busy { get; private set; }

        public static ISession Current { get; private set; }

        public static BrowseState Browse { get; private set; }
        /// <summary>Incremented whenever <see cref="Rooms"/> or <see cref="Browse"/> changes, so screens redraw once.</summary>
        public static int BrowseRevision { get; private set; }
        static readonly List<SessionEntry> rooms = new List<SessionEntry>();
        public static IReadOnlyList<SessionEntry> Rooms => rooms;

        static SessionEntryPoint currentEntry;
        static NetworkManager watched;

        /// <summary>Fast play mode keeps statics alive between sessions — see LobbyState.Bootstrap.</summary>
        internal static void ResetStatics()
        {
            Unwatch();
            JoinCode = "";
            Status = "";
            Busy = false;
            Current = null;
            Browse = BrowseState.Idle;
            rooms.Clear();
            BrowseRevision++;
        }

        // ---------------------------------------------------------------- host and join

        // async void because these are button handlers with nothing to await them; every path is
        // wrapped so no exception escapes into the UI loop.
        public static async void Host(SessionEntryPoint entry, string roomName, string hostName, bool listed)
        {
            if (!TryBegin(out var manager)) return;
            try
            {
                Status = StatusSigningIn;
                await SignIn();

                Status = StatusCreating;
                string host = SessionCatalog.CleanRoomName(hostName, "Player");
                var options = new SessionOptions
                {
                    Name = SessionCatalog.CleanRoomName(roomName, host),
                    MaxPlayers = SessionCatalog.MaxPlayers,
                    IsPrivate = !listed,
                    SessionProperties = new Dictionary<string, SessionProperty>
                    {
                        [SessionCatalog.EntryKey] = new SessionProperty(SessionCatalog.EntryValue(entry), VisibilityPropertyOptions.Public, PropertyIndex.String1),
                        [SessionCatalog.VersionKey] = new SessionProperty(SessionCatalog.VersionValue, VisibilityPropertyOptions.Public, PropertyIndex.String2),
                        [SessionCatalog.HostKey] = new SessionProperty(host),
                        [SessionCatalog.PlaceKey] = new SessionProperty(SessionCatalog.PlaceFor(SceneManager.GetActiveScene().name, entry)),
                    }
                }.WithNetworkHandler(new GameSessionNetwork()).WithRelayNetwork();

                var session = await MultiplayerService.Instance.CreateSessionAsync(options);
                Adopt(session, manager, entry);
                Status = StatusHosting;
            }
            catch (Exception e)
            {
                Fail(e);
            }
            finally
            {
                Busy = false;
            }
        }

        public static async void Join(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId)) return;
            if (!TryBegin(out var manager)) return;
            try
            {
                Status = StatusSigningIn;
                await SignIn();

                Status = StatusJoining;
                var session = await MultiplayerService.Instance.JoinSessionByIdAsync(sessionId,
                    new JoinSessionOptions().WithNetworkHandler(new GameSessionNetwork()));
                Adopt(session, manager, currentEntry);
                Status = StatusJoined;
            }
            catch (Exception e)
            {
                Fail(e);
            }
            finally
            {
                Busy = false;
            }
        }

        public static async void JoinByCode(string joinCode)
        {
            joinCode = Normalize(joinCode);
            if (string.IsNullOrEmpty(joinCode))
            {
                Status = StatusNeedCode;
                return;
            }

            if (!TryBegin(out var manager)) return;
            try
            {
                Status = StatusSigningIn;
                await SignIn();

                Status = StatusJoining;
                var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(joinCode,
                    new JoinSessionOptions().WithNetworkHandler(new GameSessionNetwork()));
                Adopt(session, manager, currentEntry);
                // A code skips the list's filter: refuse a farm room from the menu, or another build.
                if (!Matches(session.Properties, currentEntry))
                {
                    Leave();
                    if (manager.IsListening && !manager.ShutdownInProgress) manager.Shutdown();
                    Status = StatusMismatch;
                    return;
                }
                Status = StatusJoined;
            }
            catch (Exception e)
            {
                Fail(e);
            }
            finally
            {
                Busy = false;
            }
        }

        public static string Normalize(string joinCode) =>
            string.IsNullOrWhiteSpace(joinCode) ? "" : joinCode.Trim().ToUpperInvariant();

        // ---------------------------------------------------------------- room list

        /// <summary>Queries listed rooms for this entry point and build. Results land in <see cref="Rooms"/>.</summary>
        public static async void Refresh(SessionEntryPoint entry)
        {
            currentEntry = entry;
            if (Browse == BrowseState.Loading) return;
            Browse = BrowseState.Loading;
            BrowseRevision++;
            try
            {
                await SignIn();
                var query = new QuerySessionsOptions
                {
                    Count = SessionCatalog.QueryCount,
                    FilterOptions = new List<FilterOption>
                    {
                        new FilterOption(FilterField.StringIndex1, SessionCatalog.EntryValue(entry), FilterOperation.Equal),
                        new FilterOption(FilterField.StringIndex2, SessionCatalog.VersionValue, FilterOperation.Equal),
                    },
                    SortOptions = new List<SortOption> { new SortOption(SortOrder.Descending, SortField.CreationTime) }
                };
                var result = await MultiplayerService.Instance.QuerySessionsAsync(query);

                rooms.Clear();
                var own = Current != null ? Current.Id : null;
                foreach (var info in result.Sessions)
                {
                    if (info == null || info.Id == own) continue;
                    rooms.Add(SessionCatalog.Entry(info.Id, info.Name, info.MaxPlayers, info.AvailableSlots,
                        info.IsLocked, info.Created, Values(info.Properties)));
                }
                SessionCatalog.Sort(rooms);
                Browse = BrowseState.Ready;
            }
            catch (Exception e)
            {
                rooms.Clear();
                Browse = BrowseState.Failed;
                if (e is ServicesInitializationException) Status = StatusNotLinked;
                if (RoomPrivacy.Enabled) Debug.LogWarning("[Sessions] Room list failed (streamer mode).");
                else Debug.LogWarning("[Sessions] Room list failed: " + e.Message);
            }
            finally
            {
                BrowseRevision++;
            }
        }

        /// <summary>Selects which entry point Join and JoinByCode belong to, before the list was ever refreshed.</summary>
        public static void UseEntry(SessionEntryPoint entry) => currentEntry = entry;

        static Dictionary<string, string> Values(IReadOnlyDictionary<string, SessionProperty> properties)
        {
            var values = new Dictionary<string, string>();
            if (properties == null) return values;
            foreach (var pair in properties)
            {
                if (pair.Value != null) values[pair.Key] = pair.Value.Value;
            }
            return values;
        }

        // ---------------------------------------------------------------- host-side room state

        /// <summary>Host only. Shows the room as closed once the expedition commits, or reopens it after a failed load.</summary>
        public static void SetLocked(bool locked)
        {
            var session = Current;
            if (session == null || !session.IsHost || session.IsLocked == locked) return;
            session.AsHost().IsLocked = locked;
            Save(session);
        }

        static void OnActiveSceneChanged(Scene previous, Scene next)
        {
            var session = Current;
            if (session == null || !session.IsHost) return;
            string place = SessionCatalog.PlaceFor(next.name, currentEntry);
            if (session.Properties.TryGetValue(SessionCatalog.PlaceKey, out var current) && current?.Value == place) return;
            session.AsHost().SetProperty(SessionCatalog.PlaceKey, new SessionProperty(place));
            Save(session);
        }

        static async void Save(ISession session)
        {
            try
            {
                await session.AsHost().SavePropertiesAsync();
            }
            catch (Exception e)
            {
                // Cosmetic for the list only; the game keeps running.
                if (!RoomPrivacy.Enabled) Debug.LogWarning("[Sessions] Could not update the room: " + e.Message);
            }
        }

        // ---------------------------------------------------------------- lifecycle

        static void Adopt(ISession session, NetworkManager manager, SessionEntryPoint entry)
        {
            Current = session;
            currentEntry = entry;
            JoinCode = session.Code ?? "";
            Watch(manager);
            // A client can be rejected before the join task even returns; do not keep that seat.
            if (manager == null || !manager.IsListening) Leave();
        }

        /// <summary>Every way the game ends a connection goes through NGO shutdown, so leave the room there.</summary>
        static void Watch(NetworkManager manager)
        {
            Unwatch();
            watched = manager;
            if (watched == null) return;
            watched.OnServerStopped += OnStopped;
            watched.OnClientStopped += OnStopped;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        static void Unwatch()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            if (watched == null) return;
            watched.OnServerStopped -= OnStopped;
            watched.OnClientStopped -= OnStopped;
            watched = null;
        }

        static void OnStopped(bool _) => Leave();

        /// <summary>Leaves the current room; the host deletes it so it vanishes from every list.</summary>
        public static async void Leave()
        {
            var session = Current;
            Unwatch();
            Current = null;
            JoinCode = "";
            if (session == null) return;
            try
            {
                if (session.IsHost) await session.AsHost().DeleteAsync();
                else await session.LeaveAsync();
            }
            catch (Exception e)
            {
                // The service also drops rooms whose members stop sending heartbeats.
                if (!RoomPrivacy.Enabled) Debug.LogWarning("[Sessions] Leaving the room failed: " + e.Message);
            }
        }

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        static bool TryBegin(out NetworkManager manager)
        {
            manager = NetworkManager.Singleton;
            if (Busy) return false;

            if (manager == null)
            {
                Status = "no NetworkManager in the scene";
                return false;
            }

            if (manager.IsListening || Current != null)
            {
                Status = StatusAlreadyConnected;
                return false;
            }

            Busy = true;
            return true;
        }

        static void Fail(Exception e)
        {
            // The first failure on a fresh machine is almost always an unlinked project, and the
            // raw exception text does not say where to fix it.
            if (e is ServicesInitializationException) Status = StatusNotLinked;
            else if (e is SessionException session && IsUnavailable(session.Error)) Status = StatusUnavailable;
            else Status = RoomPrivacy.Enabled ? "connection failed" : e.Message;

            JoinCode = "";
            if (Current != null) Leave();
            if (RoomPrivacy.Enabled) Debug.LogError("[Sessions] Connection failed (streamer mode).");
            else Debug.LogException(e);
        }

        internal static bool Matches(IReadOnlyDictionary<string, SessionProperty> properties, SessionEntryPoint entry)
        {
            var values = Values(properties);
            return SessionCatalog.Matches(values, entry, SessionCatalog.VersionValue);
        }

        public static bool IsUnavailable(SessionError error) =>
            error == SessionError.SessionNotFound || error == SessionError.SessionDeleted || error == SessionError.Forbidden;
    }
}
